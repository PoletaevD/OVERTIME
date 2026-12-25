using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One world mesh for the two confirmed reload events. No impact is generated
    // here, and a completed reload is the only way to activate these records.
    internal sealed class ReloadPulseInk : MonoBehaviour
    {
        internal const int MaximumVertices = 768;
        private static readonly Color Fire = new(2.42f,.45f,.13f), Core = new(2.62f,.98f,.35f);
        private static readonly Color Air = new(.35f,1.08f,1.63f), AirEdge = new(.57f,1.33f,1.83f);
        private struct Stamp { internal ReloadPulseCue Cue; internal double At; internal bool Live; }
        private Stamp _fire, _air;
        private readonly List<Vector3> _points = new(MaximumVertices);
        private readonly List<Color> _ink = new(MaximumVertices);
        private readonly List<int> _quads = new(MaximumVertices*2);
        private Mesh _mesh;
        private MeshRenderer _render;
        private Material _material;

        internal static ReloadPulseInk Create(Transform parent)
        {
            var host=new GameObject("Completed reload / pressure rings");
            host.transform.SetParent(parent,false);
            return host.AddComponent<ReloadPulseInk>();
        }

        internal void Trigger(in ReloadPulseCue cue,double now)
        {
            var mark=new Stamp{Cue=cue,At=now,Live=true};
            if(cue.Kind==ReloadPulseKind.Detonation)_fire=mark;
            else _air=mark;
        }

        internal void Show(double clock,Vector3 eye,bool reduced)
        {
            Tick(ref _fire,clock, .47);
            Tick(ref _air,clock, .56);
            if(!_fire.Live && !_air.Live){if(_render!=null)_render.enabled=false;return;}
            _points.Clear();_ink.Clear();_quads.Clear();
            if(_fire.Live) Ring(_fire,(float)((clock-_fire.At)/.47d),eye,reduced,true);
            if(_air.Live) Ring(_air,(float)((clock-_air.At)/.56d),eye,reduced,false);
            if(_mesh==null)
            {
                var shade=Resources.Load<Shader>("Projectile Forms/Ammo Status Ink");
                if(shade==null)return;
                _mesh=new Mesh{name="Reload pulse rings"};
                _mesh.MarkDynamic();
                gameObject.AddComponent<MeshFilter>().sharedMesh=_mesh;
                _render=gameObject.AddComponent<MeshRenderer>();
                _material=new Material(shade){hideFlags=HideFlags.DontSave};
                _render.sharedMaterial=_material;
                _render.shadowCastingMode=ShadowCastingMode.Off;
                _render.receiveShadows=false;
                _render.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            }
            var matrix=transform.worldToLocalMatrix;
            for(int i=0;i<_points.Count;i++)_points[i]=matrix.MultiplyPoint3x4(_points[i]);
            _mesh.Clear(false);_mesh.SetVertices(_points);_mesh.SetColors(_ink);_mesh.SetTriangles(_quads,0,false);
            _mesh.RecalculateBounds();_render.enabled=true;
        }

        private static void Tick(ref Stamp stamp,double now,double life)
        {
            if(stamp.Live && (now<stamp.At || now-stamp.At>=life))stamp.Live=false;
        }

        internal void Clear(){_fire=_air=default;if(_render!=null)_render.enabled=false;}

        private void Ring(in Stamp stamp,float progress,Vector3 eye,bool reduced,bool flame)
        {
            var c=stamp.Cue;
            var up=c.Up.normalized;
            var x=Vector3.Cross(up,Mathf.Abs(up.y)<.8f?Vector3.up:Vector3.forward).normalized;
            var z=Vector3.Cross(x,up);
            float strength=(1-Mathf.SmoothStep(0f,1f,progress))*(reduced?.64f:1f);
            float arc=flame?1f-Mathf.Pow(1f-progress,2.1f):Mathf.SmoothStep(0f,1f,progress);
            float edge=Mathf.Lerp(reduced?.85f:.58f,c.Radius,arc);
            float floorDrop=Mathf.Min(.73f,Mathf.Max(.24f,Vector3.Dot(eye-c.Center,up)+.17f));
            var center=c.Center-up*floorDrop;
            int samples=reduced?24:40;
            for(int i=0;i<samples;i++)
            {
                float a=i*2f*Mathf.PI/samples;
                float b=(i+1)*2f*Mathf.PI/samples;
                var ra=x*Mathf.Cos(a)+z*Mathf.Sin(a);
                var rb=x*Mathf.Cos(b)+z*Mathf.Sin(b);
                var p=center+ra*edge;
                var q=center+rb*edge;
                var towardEye=Vector3.Dot((p+q)*.5f-eye,c.Up);
                float soft=(eye-p).sqrMagnitude<1.6f?.34f:1f;
                if(flame)
                {
                    float lift=(.065f+.21f*(.5f+.5f*Mathf.Sin(i*2.7f)))*(1f-progress);
                    var hi=up*lift;
                    Quad(p-ra*.10f,q-rb*.10f,q+hi,p+hi,Op(Fire,strength*.16f*soft),Op(Fire,strength*.16f*soft),
                        Op(Core,strength*.60f*soft),Op(Core,strength*.60f*soft));
                    if(!reduced && i%4==0)
                        Quad(p,p+ra*.12f+up*.043f,p+ra*.24f+up*.19f,p+ra*.24f+up*.17f,
                            Op(Fire,strength*.70f*soft),Op(Core,strength*.29f*soft),Op(Fire,0),Op(Fire,0));
                }
                else
                {
                    float lift=.10f+.12f*progress;
                    Quad(p,q,q+up*lift-rb*.11f,p+up*lift-ra*.11f,Op(AirEdge,strength*.59f*soft),
                        Op(AirEdge,strength*.59f*soft),Op(Air,0),Op(Air,0));
                    float inner=Mathf.Max(.05f,edge-.28f-.20f*progress);
                    if(!reduced && towardEye<1.1f)
                        Quad(center+ra*inner,center+rb*inner,q,p,Op(Air,0),Op(Air,0),
                            Op(Air,strength*.20f*soft),Op(Air,strength*.20f*soft));
                }
            }
        }

        private static Color Op(Color ink,float alpha){ink.a=alpha;return ink;}
        private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color ca,Color cb,Color cc,Color cd)
        {
            int n=_points.Count;
            _points.Add(a);_points.Add(b);_points.Add(c);_points.Add(d);
            _ink.Add(ca);_ink.Add(cb);_ink.Add(cc);_ink.Add(cd);
            _quads.Add(n);_quads.Add(n+1);_quads.Add(n+2);_quads.Add(n);_quads.Add(n+2);_quads.Add(n+3);
        }

        private void OnDestroy(){if(_mesh!=null)Destroy(_mesh);if(_material!=null)Destroy(_material);}
    }
}
