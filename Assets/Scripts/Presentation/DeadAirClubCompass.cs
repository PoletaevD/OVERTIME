using System;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // Edge cue only if the instrument is outside the player's view. A second small
    // hazard chevron below the rhythm aperture means the current support is marked.
    // When the support is safe and the DJ visible there is no extra screen furniture.
    internal sealed class DeadAirClubCompass : IDisposable
    {
        private RectTransform _canvas,_edge,_feet;
        private Camera _camera;
        private readonly Image[] _ink=new Image[4];
        private static RectTransform Child(RectTransform parent,string label)
        {
            var t=new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();t.SetParent(parent,false);
            t.anchorMin=t.anchorMax=t.pivot=Vector2.one*.5f;t.sizeDelta=Vector2.zero;return t;
        }
        private static Image Stroke(RectTransform parent,string label,Vector2 at,float angle)
        {
            var t=Child(parent,label);t.anchoredPosition=at;t.sizeDelta=new Vector2(13f,3f);t.localRotation=Quaternion.Euler(0,0,angle);
            var i=t.gameObject.AddComponent<Image>();i.raycastTarget=false;return i;
        }
        private void Bind(PlaygroundPlayer p)
        {
            var hud=p.GetComponentInChildren<DeadAirHud>(true);if(!hud)return;
            _canvas=hud.GetComponent<RectTransform>();
            var brain=p.GetComponentInChildren<Unity.Cinemachine.CinemachineBrain>(true);
            _camera=brain?brain.GetComponent<Camera>():null; // owning world rig, never the stacked weapon camera
            _edge=Child(_canvas,"Offscreen / conductor bearing");_feet=Child(_canvas,"Marked support / leave the stamp");
            for(int i=0;i<2;i++){
                var host=i==0?_edge:_feet;
                _ink[i*2]=Stroke(host,"Outer left",new Vector2(-5,0),34f);
                _ink[i*2+1]=Stroke(host,"Outer right",new Vector2(5,0),-34f);
            }
            _feet.localRotation=Quaternion.Euler(0,0,180f);
            _feet.anchoredPosition=new Vector2(0f,-91f);
        }
        private static bool Outside(Vector3 view)=>view.z<=0f || view.x<.05f || view.x>.95f || view.y<.06f || view.y>.94f;
        internal static int Bearing(Camera world,Vector3 dj,Vector3 center,Vector3 support,in DeadAirThreatFrame f,byte mask,out Vector3 view)
        {
            view=world.WorldToViewportPoint(dj);
            if(f.Kind!=DeadAirThreat.AmpGate) return Outside(view)?2:-1;
            int live=f.Club.Speakers&mask;
            if(live==0)return -1;
            var point=f.Club.Metres((support-center).normalized);
            var picked=DeadAirClubScore.Footprint(f,point,mask);
            var left=world.WorldToViewportPoint(f.Club.PodA);var right=world.WorldToViewportPoint(f.Club.PodB);
            if(picked<0)
            {
                if(live==1)picked=0;
                else if(live==2)picked=1;
                else{
                    var a=Mathf.Abs(point.y-f.Club.Lane(0));
                    var b=Mathf.Abs(point.y-f.Club.Lane(1));
                    // In the middle, both are relevant. Point to the unseen one, not the already visible DJ.
                    picked=Mathf.Abs(a-b)<.32f && Outside(left)!=Outside(right)?(Outside(left)?0:1):(a<=b?0:1);
                }
            }
            view=picked==0?left:right;
            return Outside(view)?picked:-1;
        }
        internal void Show(PlaygroundPlayer p,Vector3 source,Vector3 center,in DeadAirThreatFrame f,byte mask,bool warning)
        {
            if(!_canvas)Bind(p);if(!_canvas || !_camera || f.Kind==DeadAirThreat.None ||
                f.Kind==DeadAirThreat.AmpGate && (f.Club.Speakers&mask)==0){Clear();return;}
            var bearing=Bearing(_camera,source,center,p.transform.position,f,mask,out var v);
            var off=bearing>=0;
            _edge.gameObject.SetActive(off);
            if(off)
            {
                var d=(Vector2)v-Vector2.one*.5f;if(v.z<0f)d=-d;if(d.sqrMagnitude<.0001f)d=Vector2.down;
                var lim=_canvas.rect.size*.44f;
                var t=1f/Mathf.Max(Mathf.Abs(d.x)/Mathf.Max(1,lim.x),Mathf.Abs(d.y)/Mathf.Max(1,lim.y));
                _edge.anchoredPosition=d*t;_edge.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg-90f);
            }
            var pos=p.transform.position-center;
            var support=f.Club.Metres(pos.normalized);
            bool movingTrack=f.Club.Highway && DeadAirHighway.InTransfer(f);
            bool feet=pos.magnitude>=f.Club.Radius-.85f && (movingTrack
                ? (DeadAirHighway.Escape(f,support,mask)-support).sqrMagnitude>.04f
                : DeadAirClubScore.Footprint(f,support,mask)>=0);
            bool hop=feet && f.Kind==DeadAirThreat.EqualizerJump && !warning &&
                DeadAirEqualizer.LipApproaching(f,support);
            _feet.gameObject.SetActive(feet);
            if(hop)_feet.localRotation=Quaternion.identity;
            else if(feet)
            {
                var point=f.Club.Metres(pos.normalized);
                var exit=DeadAirClubScore.FindExit(f,point,mask);
                var radial=(f.Club.Unit(exit.x,exit.y)-pos.normalized);
                var surf=Vector3.ProjectOnPlane(radial,pos.normalized);
                var screen=new Vector2(Vector3.Dot(_camera.transform.right,surf),Vector3.Dot(_camera.transform.up,surf));
                if(screen.sqrMagnitude>.0000001f)
                    _feet.localRotation=Quaternion.Euler(0f,0f,Mathf.Atan2(screen.y,screen.x)*Mathf.Rad2Deg-90f);
            }
            var ink=hop?new Color(1f,.32f,.78f,.96f):movingTrack?new Color(.31f,.96f,1f,.96f):warning?new Color(1f,.67f,.22f,.90f):new Color(1f,.28f,.58f,.94f);
            for(int i=0;i<4;i++) _ink[i].color=ink;
        }
        internal void Clear(){if(_edge)_edge.gameObject.SetActive(false);if(_feet)_feet.gameObject.SetActive(false);}
        public void Dispose(){if(_edge)UnityEngine.Object.Destroy(_edge.gameObject);if(_feet)UnityEngine.Object.Destroy(_feet.gameObject);}
    }
}
