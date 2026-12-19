using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    // Two observation bays keep the service shelf and tram in view, but a
    // stationary industrial grille prevents access even with the pane gone.
    internal sealed class MeridianGallery : MonoBehaviour
    {
        internal const float Shelf=3.12f;
        internal const float Roof=3.37f;
        internal const int EntryBay=1;
        internal const int ReturnBay=2;
        internal const int Side=-1;
        internal const float GuardDepth=.31f;
        private const float FinThickness=.115f;
        private const float FinDepth=.28f;
        private const int FinIntervals=10;
        private Transform _room;
        private float _edge,_pitch,_width;
        internal float EntryDepth => (EntryBay+.5f)*_pitch;
        internal float ReturnDepth => (ReturnBay+.5f)*_pitch;
        internal float WindowWidth => _width;
        internal float InnerEdge => _edge;
        internal bool InBay(int side,int i) => side==Side&&(i==EntryBay||i==ReturnBay);
        internal Vector3 World(float sideDepth,float y,float z)=>_room.TransformPoint(new Vector3(_edge-sideDepth,y,z));

        internal static bool Supports(string id) => id is "atrium" or "annex-spool";

        internal static MeridianGallery Fit(RoomRuntime room,Transform shell,string id,float length,float width)
        {
            if(!Supports(id))return null;
            BoxCollider wall=null;
            foreach(var candidate in shell.GetComponentsInChildren<BoxCollider>(true))
            {
                if(candidate.name!="Room Load Wall")continue;
                if(room.transform.InverseTransformPoint(candidate.bounds.center).x>=0f)continue;
                wall=candidate;
                break;
            }
            if(wall==null)return null;
            var holder=new GameObject("SERVICE GALLERY / secured observation");
            holder.transform.SetParent(room.transform,false);
            var gallery=holder.AddComponent<MeridianGallery>();
            gallery._room=room.transform;
            gallery._edge=-width;
            gallery._pitch=length/Mathf.Max(4,Mathf.RoundToInt(length/4.65f));
            gallery._width=Mathf.Min(3.38f,gallery._pitch-.49f);
            gallery.Split(wall,length);
            return gallery;
        }

        private void Split(BoxCollider original,float length)
        {
            var p=_room.InverseTransformPoint(original.transform.TransformPoint(original.center));
            var bounds=original.size;
            var ext=original.transform.localScale;
            float dx=Mathf.Abs(bounds.x*ext.x);
            float fy=Mathf.Abs(bounds.y*ext.y);
            int layer=original.gameObject.layer;
            original.enabled=false;
            float half=_width*.5f;
            float a=EntryDepth-half,b=EntryDepth+half,c=ReturnDepth-half,d=ReturnDepth+half;
            Box("Load wall / entry arch",new Vector3(p.x,(fy+Roof)*.5f,EntryDepth),new Vector3(dx,fy-Roof,_width),layer);
            Box("Load wall / return arch",new Vector3(p.x,(fy+Roof)*.5f,ReturnDepth),new Vector3(dx,fy-Roof,_width),layer);
            void Whole(float begin,float end)
            {
                if(end<=begin)return;
                Box("Retained load wall",new Vector3(p.x,p.y,(begin+end)*.5f),new Vector3(dx,fy,end-begin),layer);
            }
            Whole(0,a);
            Whole(b,c);
            Whole(d,length);
            foreach(var mouth in new[]{EntryDepth,ReturnDepth})
                for(int i=0;i<=FinIntervals;i++)
                {
                    var fin=GuardFin(mouth,i);
                    Box("Permanent safety fin",fin,new Vector3(FinDepth,Roof+.18f,FinThickness),layer);
                }
            float from=a-.26f,until=d+.26f,span=until-from,center=(from+until)*.5f;
            Box("Nonslip service floor",new Vector3(_edge-Shelf*.5f+.06f,-.155f,center),new Vector3(Shelf+.12f,.31f,span),layer);
            Box("Outside fall protection pane",new Vector3(_edge-Shelf,Roof*.5f,center),new Vector3(.13f,Roof+.15f,span),layer);
            Box("Service roof",new Vector3(_edge-Shelf*.5f,Roof+.11f,center),new Vector3(Shelf,.22f,span),layer);
            Box("Service end stop",new Vector3(_edge-Shelf*.5f,Roof*.5f,from),new Vector3(Shelf,Roof,.15f),layer);
            Box("Service end stop",new Vector3(_edge-Shelf*.5f,Roof*.5f,until),new Vector3(Shelf,Roof,.15f),layer);
        }

        private Vector3 GuardFin(float center,int index) =>
            new Vector3(_edge-GuardDepth,Roof*.5f,center+_width*(index/(float)FinIntervals-.5f));

        private void Box(string label,Vector3 position,Vector3 size,int layer)
        {
            var item=new GameObject(label){layer=layer};
            item.transform.SetParent(transform,false);
            item.transform.localPosition=position;
            item.AddComponent<BoxCollider>().size=size;
        }

        internal void Draw(MeridianMesh mesh)
        {
            float from=EntryDepth-_width*.5f-.25f,until=ReturnDepth+_width*.5f+.25f;
            float z=(from+until)*.5f,len=until-from;
            var alloy=Pigment(0x587171);
            var insert=Pigment(0xe4c89e);
            var enamel=Pigment(0x687d81);
            var body=Pigment(0x3f515d);
            var route=Pigment(0xffbd70);
            mesh.Box(new Vector3(_edge-Shelf*.5f,-.107f,z),new Vector3(Shelf+.16f,.219f,len),alloy);
            mesh.Box(new Vector3(_edge-Shelf*.5f,Roof+.08f,z),new Vector3(Shelf,.19f,len),Graphite);
            mesh.Box(new Vector3(_edge-Shelf, .68f,z),new Vector3(.146f,1.36f,len),Ink);
            mesh.Box(new Vector3(_edge-Shelf+.045f,1.38f,z),new Vector3(.179f,.05f,len),insert);
            mesh.Box(new Vector3(_edge-Shelf+.047f,Roof-.14f,z),new Vector3(.136f,.19f,len),Ink);
            for(int i=0;i<9;i++)
            {
                float bay=from+len*i/8f;
                mesh.Box(new Vector3(_edge-Shelf,Roof*.5f,bay),new Vector3(.16f,Roof,.093f),alloy);
                if(i==0||i==8)
                {
                    mesh.Box(new Vector3(_edge-Shelf*.5f,Roof*.5f,bay),new Vector3(Shelf,Roof,.12f),body);
                    float inner = bay + (i==0 ? .086f : -.086f);
                    // A louvred service bulkhead, low impact rail and an offset task light.
                    var face=new Vector3(_edge-Shelf*.53f,1.64f,inner);
                    mesh.Box(face,new Vector3(1.86f,2.50f,.060f),alloy);
                    mesh.Box(face+Vector3.up*.29f,new Vector3(1.62f,1.15f,.101f),Ink);
                    for(int slat=0;slat<10;slat++)
                        mesh.Box(face+Vector3.up*(slat*.092f-.13f),new Vector3(1.48f,.041f,.137f),enamel);
                    mesh.Box(face+Vector3.up*.98f-Vector3.right*.61f,new Vector3(.35f,.036f,.15f),insert,Surface.Luminous,.97f);
                    mesh.Box(face-Vector3.up*1.11f,new Vector3(2.40f,.09f,.157f),Ink);
                }
            }
            for(int i=0;i<15;i++)
            {
                var slat=new Vector3(_edge-Shelf*.52f,.018f,from+len*(i+.5f)/15f);
                mesh.Box(slat,new Vector3(Shelf*.79f,.031f,.036f),Ink);
                mesh.Box(slat+Vector3.right*.77f,new Vector3(.05f,.015f,.16f),insert,Surface.Luminous,1.18f);
            }
            mesh.Box(new Vector3(_edge-Shelf*.22f,.01f,z),new Vector3(.043f,.018f,len-.46f),route);
            mesh.Box(new Vector3(_edge-Shelf*.76f,Roof-.029f,z),new Vector3(.14f,.042f,len-.42f),enamel);
            for(int i=0;i<4;i++)
            {
                var lamp=new Vector3(_edge-Shelf*.76f,Roof-.055f,from+len*(i+.48f)/4f);
                mesh.Box(lamp,new Vector3(.09f,.033f,.96f),insert,Surface.Luminous,1.18f);
            }
            for(int i=0;i<6;i++)
            {
                float at=EntryDepth+(ReturnDepth-EntryDepth)*(i+.35f)/6f;
                var toe=new Vector3(_edge-Shelf*.25f,.024f,at);
                mesh.Box(toe+Vector3.right*.068f,new Vector3(.055f,.015f,.187f),route,Surface.Luminous,.62f);
            }
            foreach(var mouth in new[]{EntryDepth,ReturnDepth})
            {
                var tag = new Vector3(_edge+.01f,Roof-.085f,mouth);
                mesh.Box(tag,new Vector3(.19f,.32f,_width+.28f),Ink);
                mesh.Box(tag+Vector3.right*.14f-Vector3.up*.116f,new Vector3(.054f,.034f,_width*.88f),insert,Surface.Luminous,1.27f);
                // The permanent obstruction is the modeled grille itself: each fin
                // occupies the same bounds as its baked shape, no invisible slab.
                for(int i=0;i<=FinIntervals;i++)
                {
                    var fin=GuardFin(mouth,i);
                    mesh.Box(fin,new Vector3(FinDepth,Roof+.18f,FinThickness),i%5==0?Iron:body);
                    mesh.Box(fin+Vector3.right*(FinDepth*.5f+.009f),new Vector3(.019f,Roof,.031f),enamel);
                }
                foreach(var railY in new[]{.66f,1.92f,3.10f})
                    mesh.Box(new Vector3(_edge-GuardDepth+.05f,railY,mouth),new Vector3(FinDepth,.073f,_width+.15f),Iron);
                var warning=new Vector3(_edge+.024f,.018f,mouth);
                mesh.Box(warning,new Vector3(.28f,.032f,_width),Ink);
                for(int i=0;i<8;i++)
                    mesh.Box(warning+Vector3.up*.021f+Vector3.forward*((i+.5f)*_width/8f-_width*.5f),new Vector3(.21f,.015f,.14f),route);
            }
        }
    }
}
