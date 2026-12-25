using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One shared shader and render-only submissions. Never replace/append a material on the source renderer.
    internal sealed class LegendarySkinRig : MonoBehaviour
    {
        private struct Plate
        {
            internal MeshRenderer Source;
            internal Mesh Mesh;
            internal int Slot;
            internal bool Field;
            internal Matrix4x4 Rest;
            internal Bounds Box;
            internal float Rank;
        }

        private static readonly int s_id=Shader.PropertyToID("_CoatProfile"), s_t=Shader.PropertyToID("_CoatTime"),
            s_drive=Shader.PropertyToID("_CoatDrive"), s_pulse=Shader.PropertyToID("_CoatPulse"),
            s_rest=Shader.PropertyToID("_FoilFromObject"), s_min=Shader.PropertyToID("_FoilMin"),
            s_inv=Shader.PropertyToID("_FoilInv"), s_field=Shader.PropertyToID("_FieldMask");
        private static Material s_finish;
        private static bool s_missing;
        private static event Action<int, WeaponSignature> s_witness;
        private static readonly string[] s_excludeNodes={ "muzzle","sight","optic","reticle","glyph","glass","drum","grip","hud","socket","screen","display","readout","rail light","laser","ammo counter","lens","affix","module fx","scope","trigger","timecell","indicator","finger","hands","decal","stencil","marking","emissive","emitter","_fx" };
        private static readonly string[] s_excludePaint={"sight","reticle","lens","glass","emiss","decal","marking","drum","grip","rubber","fastener","stencil","accent","emitter","display","occlusion","energy","indicator","particle","scope","cutout","transparent","readout","screen","holo"};

        private MaterialPropertyBlock _ink;
        private Plate[] _plates=Array.Empty<Plate>();
        private Transform _body;
        private WeaponInstance _item;
        private bool _held, _subscribed, _reducedPickup, _seen;
        private Vector3 _min, _inv;
        internal int PlateCount => _plates.Length;
        private int _profile=-1;
        private uint _shot;
        private float _pulse, _glide;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_witness=null;
            if(s_finish!=null) Destroy(s_finish);
            s_finish=null;s_missing=false;
        }

        internal static int Profile(WeaponSignature s) => s switch {
            WeaponSignature.UnlimitedAccess=>0, WeaponSignature.CompoundInterest=>1, WeaponSignature.Carryover=>2,
            WeaponSignature.Backdraft=>3, WeaponSignature.HeldOrder=>4, WeaponSignature.FloorManager=>5,
            WeaponSignature.RemoteApproval=>6, WeaponSignature.ChainOfCustody=>7, WeaponSignature.CutTheCorner=>8,
            WeaponSignature.Warrant=>9, _=>-1 };

        internal static Color32 Swatch(WeaponSignature s) => s switch {
            WeaponSignature.UnlimitedAccess=>new(73,228,244,255), WeaponSignature.CompoundInterest=>new(104,151,248,255),
            WeaponSignature.Carryover=>new(111,207,255,255), WeaponSignature.Backdraft=>new(255,87,98,255),
            WeaponSignature.HeldOrder=>new(207,227,255,255), WeaponSignature.FloorManager=>new(90,246,170,255),
            WeaponSignature.RemoteApproval=>new(255,136,135,255), WeaponSignature.ChainOfCustody=>new(174,151,251,255),
            WeaponSignature.CutTheCorner=>new(70,219,196,255), WeaponSignature.Warrant=>new(245,106,169,255),
            _=>new(255,255,255,255) };

        // Observes an already confirmed projectile presentation cue, never *causes* one.
        internal static void Witness(int instanceId, WeaponSignature kind)
        { if(instanceId!=0) s_witness?.Invoke(instanceId,kind); }
        private void Receive(int id,WeaponSignature kind)
        { if(_held && _item!=null && _item.InstanceId==id && _item.Signature==kind) _pulse=1f; }

        internal static void Pickup(Transform root, WeaponInstance item, bool reduced)
        {
            if(root==null || item==null || Profile(item.Signature)<0) return;
            Transform model=null;
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
                if(t.name=="World Model"){model=t;break;}
            if(model==null) return; // Procedural missing-resource pedestal isn't a weapon receiver.
            var rig=model.GetComponent<LegendarySkinRig>()??model.gameObject.AddComponent<LegendarySkinRig>();
            rig._reducedPickup=reduced;rig.Bind(model,item,false);
        }

        internal static void Held(ref LegendarySkinRig rig, Transform body, WeaponInstance item, CombatWeapon gun,
            Camera camera, double seconds, uint shots, bool reduced, bool visible)
        {
            if(body==null || item==null || Profile(item.Signature)<0) { Release(ref rig);return; }
            if(rig==null || rig._body!=body)
            {
                Release(ref rig);
                rig=body.GetComponent<LegendarySkinRig>()??body.gameObject.AddComponent<LegendarySkinRig>();
            }
            if(rig._item!=item || !rig._held) rig.Bind(body,item,true);
            if(!rig._subscribed){s_witness+=rig.Receive;rig._subscribed=true;}
            if(rig._seen && rig._shot!=shots && item.Signature!=WeaponSignature.Carryover) rig._pulse=1f;
            rig._seen=true;rig._shot=shots;
            float drive=gun==null?0f:item.Signature==WeaponSignature.CompoundInterest
                ? Mathf.Clamp01((float)(gun.State(gun.ActiveSlot).CompoundAcceptedSeconds/3d))
                : item.Signature==WeaponSignature.HeldOrder?gun.ChargeProgress:0f;
            if(camera!=null && visible) rig.Paint(camera,seconds,drive,reduced);
            else {rig._pulse=0;rig._glide=0;}
        }

        internal static void Release(ref LegendarySkinRig r)
        {
            if(r!=null){r.Unlisten();r._item=null;r._held=false;r._seen=false;r._pulse=0;r._glide=0;r.enabled=false;}
            r=null;
        }
        private void Unlisten(){if(_subscribed){s_witness-=Receive;_subscribed=false;}}
        private void OnDisable(){Unlisten();}
        private void LateUpdate()
        { if(!_held && _item!=null) Paint(null,Time.timeAsDouble,0f,_reducedPickup); }

        private static bool Contains(string s,string[] terms)
        { foreach(var t in terms) if(s.IndexOf(t,StringComparison.OrdinalIgnoreCase)>=0)return true;return false; }
        private static bool ProtectedPath(Transform t,Transform stop)
        {
            for(;t!=null && t!=stop;t=t.parent) if(Contains(t.name,s_excludeNodes))return true;
            return false;
        }
        private static bool SafePaint(Material m,bool mk,bool field)
        {
            if(m==null || m.shader==null || m.renderQueue>2450 || m.GetTag("RenderType",false,"Opaque")!="Opaque" ||
                (m.HasProperty("_Surface") && m.GetFloat("_Surface")>.5f) ||
                (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip")>.5f) || m.IsKeywordEnabled("_ALPHATEST_ON"))return false;
            if(m.shader.name=="MERIDIAN/Field Issue")return field;
            if(field)return false;
            if(mk) return m.name.StartsWith("S2_GraphiteCerakote",StringComparison.Ordinal) ||
                m.name.StartsWith("S2_IvoryCeramic",StringComparison.Ordinal) || m.name.StartsWith("S2_CeramicUndercut",StringComparison.Ordinal);
            return !Contains(m.name,s_excludePaint);
        }
        private static Bounds InFrame(Bounds b,Matrix4x4 m)
        {
            Vector3 e=b.extents; var x=m.MultiplyVector(new Vector3(e.x,0,0));var y=m.MultiplyVector(new Vector3(0,e.y,0));
            var z=m.MultiplyVector(new Vector3(0,0,e.z));return new Bounds(m.MultiplyPoint3x4(b.center),2f*new Vector3(
                Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z)));
        }
        private void Bind(Transform root,WeaponInstance item,bool held)
        {
            _ink ??= new MaterialPropertyBlock();
            _body=root;_item=item;_held=held;_profile=Profile(item.Signature);_seen=false;_pulse=_glide=0;enabled=true;
            bool mk=item.Signature==WeaponSignature.Warrant;
            var all=new List<Plate>(12);
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(ProtectedPath(r.transform,root)||!r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh)continue;
                var mesh=f.sharedMesh; var paints=r.sharedMaterials;
                bool field=r.name=="Ceramic shell";
                var rest=root.worldToLocalMatrix*r.localToWorldMatrix;
                for(int s=0;s<Mathf.Min(paints.Length,mesh.subMeshCount);s++)
                {
                    if(!SafePaint(paints[s],mk,field))continue;
                    var bound=InFrame(mesh.isReadable ? mesh.GetSubMesh(s).bounds : r.localBounds,rest); if(bound.size.sqrMagnitude<1e-10f)bound=InFrame(mesh.bounds,rest);
                    var v=bound.size;var rank=v.x*v.y+v.x*v.z+v.y*v.z;
                    all.Add(new Plate{Source=r,Mesh=mesh,Slot=s,Rest=rest,Field=field,Box=bound,Rank=rank});
                }
            }
            all.Sort((a,b)=>b.Rank.CompareTo(a.Rank));int cap=held?8:4;
            if(all.Count>cap)all.RemoveRange(cap,all.Count-cap);_plates=all.ToArray();
            if(_plates.Length==0)return;
            Bounds total=_plates[0].Box;foreach(var p in _plates)total.Encapsulate(p.Box);
            _min=total.min;var size=total.size;_inv=new Vector3(1f/Mathf.Max(.001f,size.x),1f/Mathf.Max(.001f,size.y),1f/Mathf.Max(.001f,size.z));
        }
        private void Paint(Camera cam,double seconds,float drive,bool reduced)
        {
            if(_plates.Length==0 || s_missing)return;
            if(s_finish==null)
            {
                var sh=Resources.Load<Shader>("MERIDIAN Signature Foil");
                if(sh==null || !sh.isSupported){s_missing=true;return;}
                s_finish=new Material(sh){name="MERIDIAN / signature foil (shared)",hideFlags=HideFlags.HideAndDontSave};
            }
            _pulse=Mathf.MoveTowards(_pulse,0,Time.unscaledDeltaTime*3.4f);
            _glide=Mathf.MoveTowards(_glide,_pulse,Time.unscaledDeltaTime*14f);
            _ink.SetFloat(s_id,_profile);_ink.SetFloat(s_t,reduced?0f:(float)(seconds%4096d));
            _ink.SetFloat(s_drive,drive);_ink.SetFloat(s_pulse,reduced?0:_glide);
            _ink.SetVector(s_min,_min);_ink.SetVector(s_inv,_inv);
            foreach(var p in _plates)
            {
                var r=p.Source;
                if(r==null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy || (!_held && !r.isVisible)) continue;
                _ink.SetMatrix(s_rest,p.Rest);_ink.SetFloat(s_field,p.Field?1:0);
                Graphics.DrawMesh(p.Mesh,r.localToWorldMatrix,s_finish,r.gameObject.layer,cam,p.Slot,_ink,
                    ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
            }
        }
    }
}
