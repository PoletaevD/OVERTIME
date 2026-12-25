using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One world-space mesh derived from authoritative snapshot state; no
    // particles, animator/coroutines, extra lights, or per-target GameObjects.
    internal sealed class AmmoStatusInk : MonoBehaviour
    {
        internal const int MaximumOwners = 12;
        internal const int VerticesPerOwnerLimit = 272;
        private static readonly Color Ice = new(.34f,1.10f,2.52f), Glaze = new(.43f,1.30f,1.88f),
            Fire = new(2.43f,.42f,.093f), Ember = new(2.08f,.23f,.037f),
            Violet = new(1.05f,.37f,2.34f);
        private readonly List<Vector3> _verts = new(MaximumOwners*VerticesPerOwnerLimit);
        private readonly List<Color> _ink = new(MaximumOwners*VerticesPerOwnerLimit);
        private readonly List<int> _indices = new(MaximumOwners*VerticesPerOwnerLimit*2);
        private Mesh _mesh;
        private MeshRenderer _draw;
        private Material _material;
        private Vector3 _eye;
        private int _owners;
        private bool _missingShader;

        internal int VisibleOwners => _owners;
        internal int VertexCount => _verts.Count;

        internal static AmmoStatusInk Create(Transform owner)
        {
            var host = new GameObject("Payload status / world ink");
            host.transform.SetParent(owner, false);
            return host.AddComponent<AmmoStatusInk>();
        }

        internal void Begin(Ray view)
        {
            _eye = view.origin;
            _owners = 0;
            _verts.Clear();
            _ink.Clear();
            _indices.Clear();
        }

        internal bool Mark(Vector3 at, Vector3 up, float halfHeight, float width, int id,
            WeaponPayload chillKind, float chill, float burn, Ray view, bool reduced)
        {
            var q = at - view.origin;
            if (_owners>=MaximumOwners || q.sqrMagnitude>46f*46f ||
                Vector3.Dot(view.direction,q)<.75f || chill<=0f && burn<=0f) return false;
            _owners++;
            up = up.sqrMagnitude>.5f ? up.normalized : Vector3.up;
            var front=Vector3.ProjectOnPlane(-q,up).normalized;
            if(front.sqrMagnitude<.1f)front=Vector3.ProjectOnPlane(Vector3.forward,up).normalized;
            if(front.sqrMagnitude<.1f)front=Vector3.ProjectOnPlane(Vector3.right,up).normalized;
            var side=Vector3.Cross(up,front).normalized;
            var radius=Mathf.Clamp(width,.25f,.82f);
            var extent=Mathf.Clamp(halfHeight,.32f,1.45f);
            var basePlane=at-up*(extent-.052f);
            var countBaseline=_verts.Count;
            if(chill>0f)
            {
                if(chillKind==WeaponPayload.Stasis)Stasis(at,side,front,up,extent,radius,chill,reduced);
                else Frost(at,basePlane,side,front,up,extent,radius,id,chill,reduced);
            }
            if(burn>0f)Burn(at,basePlane,side,front,up,extent,radius,id,burn,reduced);
            Debug.Assert(_verts.Count-countBaseline<=VerticesPerOwnerLimit);
            return true;
        }

        private void Frost(Vector3 at,Vector3 floor,Vector3 side,Vector3 front,Vector3 up,float extent,
            float radius,int id,float timer,bool reduced)
        {
            var gain=Mathf.Clamp01(timer/.20f);
            float seed=(id&63)*.287f;
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI*.25f+seed;
                var dir=side*Mathf.Cos(a)+front*Mathf.Sin(a);
                var elbow=(dir+Vector3.Cross(up,dir)*Mathf.Sin((i+seed)*4.3f)*.21f).normalized;
                var p=floor+dir*radius*.32f;
                var joint=floor+elbow*radius*.91f;
                var tip=floor+dir*radius*(i%2==0?1.39f:1.75f);
                Stick(p,joint,.012f,Op(Glaze,gain*.48f),Op(Ice,gain*.61f));
                Stick(joint,tip,.010f,Op(Glaze,gain*.60f),Op(Ice,0f));
                if(!reduced)
                    Stick(joint,floor+(dir+Vector3.Cross(up,dir)*.38f)*radius*1.35f,.008f,Op(Ice,gain*.44f),Op(Ice,0f));
            }

            // Shards gather on the lower chassis, not a tinted copy of the actor.
            for(int i=0;i<6;i++)
            {
                float a=i*Mathf.PI/3f+seed;
                var dir=side*Mathf.Cos(a)+front*Mathf.Sin(a);
                var cheek=Vector3.Cross(up,dir);
                var g=at-up*(extent*(i%2==0?.70f:.45f))+dir*radius*.78f;
                var peak=g+up*(.17f+(i%3)*.035f)+dir*.035f;
                var low=g-up*.11f;
                Quad(low,g+cheek*.047f,peak,g-cheek*.072f,Op(Ice,.02f),Op(Glaze,.61f*gain),Op(Ice,.75f*gain),Op(Ice,.38f*gain));
            }
        }

        private void Burn(Vector3 at,Vector3 floor,Vector3 side,Vector3 front,Vector3 up,float extent,
            float radius,int id,float timer,bool reduced)
        {
            var gain=Mathf.Clamp01(timer/.15f);
            float phase=(id&31)*.353f;
            for(int i=0;i<9;i++)
            {
                float phi=i*2.399963f+phase;
                var dir=side*Mathf.Sin(phi)+front*Mathf.Cos(phi);
                var x=Vector3.Cross(up,dir);
                float rise=.12f+.21f*(1+Mathf.Sin(i*2.8f+timer*(reduced?2f:7.8f)))*.5f;
                var b=(i<4?floor:at-up*(extent*.77f*(i%3-1)))+dir*radius*.84f;
                var neck=b+up*rise*.56f;
                var tip=b+up*rise+dir*.074f;
                Quad(b-x*.041f,b+x*.046f,neck+x*.021f,neck-x*.026f,
                    Op(Fire,.36f*gain),Op(Ember,.25f*gain),Op(Fire,.75f*gain),Op(Ember,.60f*gain));
                Quad(neck-x*.025f,neck+x*.022f,tip,tip,
                    Op(Fire,.75f*gain),Op(Ember,.57f*gain),Op(Fire,0f),Op(Fire,0f));
                if(!reduced)
                {
                    float lift=Mathf.Repeat(i*.237f+timer*.89f,1f);
                    var e=tip+up*(lift*.31f+.03f)+dir*.056f;
                    Stick(e,e+up*.041f+dir*.023f,.012f,Op(Ember,gain*.44f*(1f-lift)),Op(Fire,0f));
                }
            }
        }

        private void Stasis(Vector3 at,Vector3 side,Vector3 front,Vector3 up,float extent,float radius,float timer,bool reduced)
        {
            float alpha=.52f*Mathf.Clamp01(timer/.23f);
            for(int i=0;i<8;i++)
            {
                Vector3 a=Corner(i),b=Corner(i+1);
                var p=at-up*extent+a;var q=at-up*extent+b;
                var r=at+up*extent*.93f+a*.64f;var s=at+up*extent*.93f+b*.64f;
                Stick(p,q,.021f,Op(Violet,alpha),Op(Violet,alpha));
                Stick(r,s,.019f,Op(Violet,alpha*.85f),Op(Violet,alpha*.85f));
                Stick(p,r,.012f,Op(Violet,alpha*.64f),Op(Violet,alpha*.48f));
                if(i%2==0) Quad(p,q,s,r,Op(Violet,alpha*.074f),Op(Violet,alpha*.074f),Op(Violet,0f),Op(Violet,0f));
            }
            int count=Mathf.Clamp(Mathf.CeilToInt(timer*5f),1,10);
            for(int i=0;i<count;i++)
            {
                float a=(i/10f-.5f)*Mathf.PI*1.45f;
                var dir=up*Mathf.Cos(a)+side*Mathf.Sin(a);
                var p=at+dir*(extent+.13f)+front*.09f;
                Stick(p,p+dir*(reduced?.062f:.092f),.024f,Op(Violet,alpha*.75f),Op(Violet,alpha));
            }
            Vector3 Corner(int i)=>radius*1.16f*(side*Mathf.Sin(i*Mathf.PI*.25f)+front*Mathf.Cos(i*Mathf.PI*.25f));
        }

        private void Stick(Vector3 a,Vector3 b,float width,Color head,Color tail)
        {
            var across=Vector3.Cross(b-a,_eye-(a+b)*.5f).normalized*width;
            if(across.sqrMagnitude<.00000003f)across=Vector3.Cross(b-a,Vector3.right).normalized*width;
            Quad(a+across,a-across,b-across,b+across,head,head,tail,tail);
        }

        private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color ca,Color cb,Color cc,Color cd)
        {
            var n=_verts.Count;
            _verts.Add(a);_verts.Add(b);_verts.Add(c);_verts.Add(d);
            _ink.Add(ca);_ink.Add(cb);_ink.Add(cc);_ink.Add(cd);
            _indices.Add(n);_indices.Add(n+1);_indices.Add(n+2);_indices.Add(n);_indices.Add(n+2);_indices.Add(n+3);
        }

        private static Color Op(Color ink,float alpha){ink.a=alpha;return ink;}

        internal void Commit()
        {
            if(_verts.Count==0)
            {
                if(_draw!=null)_draw.enabled=false;
                return;
            }
            if(_missingShader)return;
            if(_mesh==null)
            {
                var shader=Resources.Load<Shader>("Projectile Forms/Ammo Status Ink");
                if(shader==null){_missingShader=true;return;}
                _mesh=new Mesh{name="Ammo effects / snapshot ink"};
                _mesh.MarkDynamic();
                gameObject.AddComponent<MeshFilter>().sharedMesh=_mesh;
                _draw=gameObject.AddComponent<MeshRenderer>();
                _material=new Material(shader){hideFlags=HideFlags.DontSave};
                _draw.sharedMaterial=_material;
                _draw.shadowCastingMode=ShadowCastingMode.Off;
                _draw.receiveShadows=false;
                _draw.lightProbeUsage=LightProbeUsage.Off;
                _draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
                _draw.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            }
            var matrix=transform.worldToLocalMatrix;
            for(int i=0;i<_verts.Count;i++)_verts[i]=matrix.MultiplyPoint3x4(_verts[i]);
            _mesh.Clear(false);_mesh.SetVertices(_verts);_mesh.SetColors(_ink);_mesh.SetTriangles(_indices,0,false);
            _mesh.RecalculateBounds();
            _draw.enabled=true;
        }

        internal void Clear(){_owners=0;if(_draw!=null)_draw.enabled=false;}
        private void OnDestroy(){if(_mesh!=null)Destroy(_mesh);if(_material!=null)Destroy(_material);}
    }
}
