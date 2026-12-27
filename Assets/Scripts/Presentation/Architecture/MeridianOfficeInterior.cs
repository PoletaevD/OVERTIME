using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;

namespace Overtime
{
    // One imported modular Blender library, reused by authored rooms, generated rooms and live route passages.
    // The existing game exclusively owns collision, the gate animation, sockets and branch selection.
    internal sealed partial class MeridianOfficeInterior : MonoBehaviour
    {
        private struct Part { internal Mesh mesh; internal Matrix4x4 toKit; internal Bounds box; }
        private static Dictionary<string, Part> catalog;
        private static Shader finish;
        private readonly Dictionary<Vector2Int,List<CombineInstance>> batches = new();
        private readonly List<Mesh> owned = new();
        private readonly List<Renderer> surfaces = new();
        private readonly List<Vector4> luminaires = new();
        private readonly List<Vector4> taskLights = new();
        private readonly List<Vector4> accents = new();
        private readonly List<Vector4> canopies = new(), finishes = new(), shades = new();
        private Material material;
        private Matrix4x4 previous;
        private bool annex;
        internal int Placements {get; private set;}
        internal int Modules(string key) => counts.TryGetValue(key,out var count)?count:0;
        private readonly Dictionary<string,int> counts = new();
        private static readonly Matrix4x4 Axes = Matrix4x4.Rotate(Quaternion.Euler(0,180,0));
        internal static bool Ready
        {
            get
            {
                if (catalog!=null) return catalog.ContainsKey("DoorPair") && finish && finish.isSupported;
                var go=Resources.Load<GameObject>("MeridianOfficeKit"); finish=Resources.Load<Shader>("MeridianOffice");
                if(!go || !finish || !finish.isSupported) return false;
                var parts=new Dictionary<string,Part>();
                foreach(var library in new[]{go,Resources.Load<GameObject>("MeridianOfficeFurniture"),Resources.Load<GameObject>("MeridianProgrammeProps"),Resources.Load<GameObject>("MeridianOfficeVolumes")}){
                if(!library)continue;
                foreach(var f in library.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!f.sharedMesh||!f.sharedMesh.isReadable) continue;
                    var m=Axes*Matrix4x4.TRS(library.transform.localPosition,library.transform.localRotation,library.transform.localScale)
                               *library.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    var raw=f.sharedMesh.bounds;var b=new Bounds(m.MultiplyPoint3x4(raw.center),Vector3.zero);
                    for(int i=0;i<8;i++) b.Encapsulate(m.MultiplyPoint3x4(raw.center+Vector3.Scale(raw.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
                    parts[f.name]=new Part{mesh=f.sharedMesh,toKit=m,box=b};
                }
                }
                if(parts.Count<13 || !parts.ContainsKey("WallBay") || !parts.ContainsKey("Planter")) return false;
                catalog=parts;return true;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear(){catalog=null;finish=null;}
        internal static MeridianOfficeInterior Begin(Transform frame,bool night)
        {
            if(!Ready) return null;
            var obj=new GameObject("MERIDIAN / OFFICE INTERIORS");obj.transform.SetParent(frame,false);
            var art=obj.AddComponent<MeridianOfficeInterior>();art.annex=night;
            art.material=new Material(finish){name="Meridian office / "+(night?"after hours":"day shift")};
            if(night)art.material.EnableKeyword("_MERIDIAN_COLD"); // Includes fixed intake, shaft and checksum architecture; boss arenas never call Begin.
            art.material.SetFloat("_RoomMood",night?1:0);return art;
        }
        internal void Place(string key,Vector3 at,float yaw,Vector3 scale)
        {
            var part=catalog[key];
            var cell=new Vector2Int(Mathf.FloorToInt(at.x/12),Mathf.FloorToInt(at.z/12));
            if(!batches.TryGetValue(cell,out var batch))batches[cell]=batch=new List<CombineInstance>();
            batch.Add(new CombineInstance{mesh=part.mesh,subMeshIndex=0,transform=Matrix4x4.TRS(at,Quaternion.Euler(0,yaw,0),scale)*part.toKit});
            Placements++; counts[key]=Modules(key)+1;
            if(key=="DoorSconce" && accents.Count<8)accents.Add(new Vector4(at.x,at.y,at.z,1));
            if(key=="Planter" || key=="Pier" || key=="Records" || key=="Workdesk" || key=="MeetingTable"){
                if(shades.Count<20){var p=part.box;var bound=Matrix4x4.TRS(at,Quaternion.Euler(0,yaw,0),scale).MultiplyPoint3x4(p.center);
                    shades.Add(new Vector4(bound.x,bound.z,Mathf.Clamp(Mathf.Max(p.extents.x*scale.x,p.extents.z*scale.z),.22f,2.4f),1));}}
            if(key=="WindowBay" && canopies.Count<28){
                var normal=Quaternion.Euler(0,yaw,0)*Vector3.back;canopies.Add(new Vector4(at.x,at.z,normal.x,normal.z));
                finishes.Add(new Vector4(at.y+.80f*scale.y,at.y+3.76f*scale.y,2f*scale.x,1));}
            if(key=="Louver"&&luminaires.Count<32)luminaires.Add(new Vector4(at.x,at.y-.08f,at.z,1));
        }
        internal void Fit(string key,Vector3 center,float yaw,Vector3 size)
        {
            var b=catalog[key].box;var s=new Vector3(size.x/b.size.x,size.y/b.size.y,size.z/b.size.z);
            Place(key,center-Quaternion.Euler(0,yaw,0)*Vector3.Scale(b.center,s),yaw,s);
        }
        internal void Finish()
        {
            foreach(var pair in batches){
                var mesh=new Mesh{name="Office finish "+pair.Key,indexFormat=IndexFormat.UInt32};
                mesh.CombineMeshes(pair.Value.ToArray(),true,true);mesh.RecalculateBounds();owned.Add(mesh);
                var g=new GameObject(mesh.name);g.transform.SetParent(transform,false);
                g.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;surfaces.Add(r);
                mesh.UploadMeshData(true);
            }
            batches.Clear();var lights=new Vector4[32];luminaires.CopyTo(lights);
            material.SetVectorArray("_OfficeLights",lights);material.SetFloat("_OfficeCount",luminaires.Count);
            var windows=new Vector4[28];var sizes=new Vector4[28];canopies.CopyTo(windows);finishes.CopyTo(sizes);
            material.SetVectorArray("_OfficeWindows",windows);material.SetVectorArray("_WindowSizes",sizes);material.SetFloat("_WindowCount",canopies.Count);
            var taskData=new Vector4[8];taskLights.CopyTo(taskData);material.SetVectorArray("_TaskLights",taskData);material.SetFloat("_TaskCount",taskLights.Count);
            var sconce=new Vector4[8];accents.CopyTo(sconce);material.SetVectorArray("_Sconces",sconce);material.SetFloat("_SconceCount",accents.Count);
            var contact=new Vector4[20];shades.CopyTo(contact);material.SetVectorArray("_Footprint",contact);material.SetFloat("_FootprintCount",shades.Count);
            previous=transform.worldToLocalMatrix;material.SetMatrix("_OfficeToLocal",previous);
        }
        private void LateUpdate()
        {
            var m=transform.worldToLocalMatrix;
            if (m!=previous){previous=m;material.SetMatrix("_OfficeToLocal",m);}
        }
        private void OnDestroy(){foreach(var mesh in owned)if(mesh)Destroy(mesh);if(material)Destroy(material);if(glass)Destroy(glass);}
        internal void Bay(Vector3 bottom,float yaw,float width,float height,bool window,bool pier,
            bool sealOfficeDisplay=false,int stockWindowOrdinal=0,int stockWallOrdinal=0)
        {
            int tiers=Mathf.Max(1,Mathf.RoundToInt(height/3.65f));float h=height/tiers;
            for(int j=0;j<tiers;j++){
                var p=bottom+Vector3.up*(j*h);
                Place(window&&!sealOfficeDisplay?"WindowBay":"WallBay",p,yaw,new Vector3(width/4,h/4,1));
                int wallIndex=stockWallOrdinal>0?stockWallOrdinal:Modules("WallBay");
                int windowIndex=stockWindowOrdinal>0?stockWindowOrdinal:Modules("WindowBay");
                if(!window && j==0 && bottom.y<.05f && width>2.7f && height>3.1f && wallIndex%13==2){
                    var turn=Quaternion.Euler(0,yaw,0);
                    Sign(p+turn*new Vector3(.27f,1.96f,-.091f),yaw,"//\nMERIDIAN\n<size=58%>I N D U S T R I E S</size>",Mathf.Min(width*.71f,2.7f));
                }
                if(window && !sealOfficeDisplay && j==0 && !annex && width>2.8f && Mathf.Abs(bottom.y)<.2f && windowIndex%6==1){
                    // Independent potted greenery in the room behind the blinds, outside playable space.
                    var local=Quaternion.Euler(0,yaw,0)*new Vector3(.9f,.83f,.48f);
                    Place("Planter",p+local,yaw,new Vector3(.57f,.86f,.57f));}
                if(pier)Place("Pier",p+Quaternion.Euler(0,yaw,0)*new Vector3(-width*.5f+.18f,0,-.045f),yaw,new Vector3(.82f,h/4,.48f));
            }
        }
        internal void Rect(float x,float z,float w,float d,float h,bool lights=true)
        {
            Place("FloorTile",new Vector3(x,.015f,z),0,new Vector3(w/4,1,d/4));
            Place("CeilingTile",new Vector3(x,h-.015f,z),0,new Vector3(w/4,1,d/4));
            if(!lights)return;
            int nx=Mathf.Max(1,Mathf.RoundToInt(w/5.3f)),nz=Mathf.Max(1,Mathf.RoundToInt(d/3.5f));
            for(int a=0;a<nx;a++)for(int b=0;b<nz;b++)
                Place("Louver",new Vector3(x+w*((a+.5f)/nx-.5f),h-.025f,z+d*((b+.5f)/nz-.5f)),0,Vector3.one);
        }
        internal void EndBay(float z,float yaw,float hw,float h,float aperture,float gateH)
        {
            var turn=Quaternion.Euler(0,yaw,0);float flank=hw-aperture*.5f;
            for(int side=-1;side<=1;side+=2){
                int seg=Mathf.Max(1,Mathf.RoundToInt(flank/3.6f));
                for(int a=0;a<seg;a++){float x=side*(aperture*.5f+flank*(a+.5f)/seg);
                    Bay(new Vector3(0,0,z)+turn*Vector3.right*x,yaw,flank/seg,h,a%3==2,true);}
                Place("DoorSconce",new Vector3(0,1.72f,z)+turn*new Vector3(side*(aperture*.5f+.31f),0,-.10f),yaw,Vector3.one);
            }
            if(flank>2)Sign(new Vector3(0,2.03f,z)+turn*new Vector3(aperture*.5f+flank*.49f,0,-.12f),yaw,"//\nMERIDIAN\n<size=58%>I N D U S T R I E S</size>",Mathf.Min(3.5f,flank));
            if(h>gateH+.02f)Bay(new Vector3(0,gateH,z),yaw,aperture,h-gateH,false,false);
            Place("DoorFrame",new Vector3(0,0,z)+turn*Vector3.back*.035f,yaw,new Vector3(aperture/2.39f,gateH/2.60f,1));
        }
        internal void Authored(float hw,float h,float d,float aperture,float gateH,MeridianGallery gallery,int plan)
        {
            Rect(0,d*.5f,hw*2,d,h);
            int bays=Mathf.Max(4,Mathf.RoundToInt(d/4.65f));float pitch=d/bays;
            for(int side=-1;side<=1;side+=2)for(int j=0;j<bays;j++){
                if(gallery!=null&&gallery.InBay(side,j))continue;
                bool window=side<0?(j+plan)%4!=3:(j+plan)%4==2;
                Bay(new Vector3(side*(hw-.015f),0,(j+.5f)*pitch),side*90,pitch,h,window,true);
            }
            EndBay(d-.27f,0,hw,h,aperture,gateH);EndBay(.27f,180,hw,h,aperture,gateH);
        }
        internal void DepartmentWall(Vector3 p,int turns,Vector3 scale,bool window)
            =>Bay(p,turns*90,scale.x*4,scale.y*4,window,true);
        internal void DepartmentDoor(Vector3 p,int turns,Vector2 size){
            Place("DoorFrame",p,turns*90,new Vector3(size.x/2.4f,size.y/2.6f,1));
        }
        internal bool Substitute(DepartmentFamily family,RoomKitPiece piece,Vector3 p,int turns,Vector3 scale,Vector2 opening)
        {
            switch(piece){
                case RoomKitPiece.Floor:case RoomKitPiece.FloorB: Place("FloorTile",p+Vector3.up*.015f,turns*90,scale);return true;
                case RoomKitPiece.Ceiling:case RoomKitPiece.CeilingB: Place("CeilingTile",p-Vector3.up*.015f,turns*90,scale);return true;
                case RoomKitPiece.Light:Place("Louver",p+Vector3.up*.105f,turns*90,Vector3.one);return true;
                case RoomKitPiece.WallA:case RoomKitPiece.WallB:DepartmentWall(p,(turns+2)%4,scale,piece==RoomKitPiece.WallB);return true;
                case RoomKitPiece.Portal:DepartmentDoor(p,turns,opening);return true;
            }
            if(!DepartmentKit.TryEnvelope(family,piece,out var b))return false;
            var q=Quaternion.Euler(0,turns*90,0);
            if(piece==RoomKitPiece.Divider){
                Fit("WallBay",p+q*b.center,turns*90,b.size);Fit("WallBay",p+q*b.center,(turns+2)*90,b.size);return true;
            }
            string key=piece switch{
                RoomKitPiece.Service => "Planter",
                RoomKitPiece.AnchorC => family==DepartmentFamily.TapeArchive?"Records":"Workdesk",
                _ when family==DepartmentFamily.Boardroom => "MeetingTable",
                _ when family is DepartmentFamily.TapeArchive or DepartmentFamily.Relay => "Records",
                _ => "Workdesk"
            };
            Fit(key,p+q*b.center,turns*90,b.size);return true;
        }
        // Keep the original barrier transform (and its animation). No decorative collision is ever added.
        internal void Door(Transform panel,float yaw,bool lateral)
        {
            if(!panel || !panel.TryGetComponent<Renderer>(out var original))return;
            foreach(var r in panel.GetComponentsInChildren<MeshRenderer>(true))r.enabled=false;
            var size=panel.localScale; float width=Mathf.Abs(lateral?size.z:size.x),height=Mathf.Abs(size.y),depth=Mathf.Abs(lateral?size.x:size.z);
            if(width<.1f||height<.1f)return;
            var local=transform.InverseTransformPoint(panel.position);
            var turn=Quaternion.Euler(0,yaw,0);
            var part=catalog["DoorPair"];
            for(int back=0;back<2;back++){
                var rot=Quaternion.Euler(0,yaw+back*180,0);
                var p=local-Vector3.up*(height*.5f)+rot*Vector3.back*(depth*.5f-.012f);
                var mat=Matrix4x4.TRS(p,rot,new Vector3(width/2.4f,height/2.6f,1))*part.toKit;
                var mesh=new Mesh{name="Office / animated twin doors"};mesh.CombineMeshes(new[]{new CombineInstance{mesh=part.mesh,subMeshIndex=0,transform=mat}},true,true);owned.Add(mesh);
                var g=new GameObject(mesh.name);g.transform.SetParent(transform,false);
                g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=material;
                g.transform.SetParent(panel,true);
            }
        }
        internal void RoomDoors(RoomRuntime room){
            Door(room.transform.Find("Architecture/Arrival Door"),180,false);
            if(room.Encounter.Gate){
                var gate=room.Encounter.Gate.transform;Door(gate.Find("Sliding Panel"),0,false);
                var module=gate.parent; if(module&&module!=room.transform)
                    foreach(Transform t in module) if(t!=gate && !t.GetComponentInChildren<Canvas>(true))
                        foreach(var r in t.GetComponentsInChildren<MeshRenderer>(true))r.enabled=false;
            }
        }
        // All old collision stays live. Re-skin only known solid fixture geometry, including elevated routes.
        internal void SolidArt(Transform holder)
        {
            if(!holder || !holder.gameObject.activeInHierarchy)return;
            foreach(var b in holder.GetComponentsInChildren<BoxCollider>(false)){
                if(b.isTrigger || b.GetComponentInParent<TemporalActor>() || ProgramReady && b.name=="Concourse / bench") continue;
                var t=b.transform;var m=transform.worldToLocalMatrix*t.localToWorldMatrix;var pos=m.MultiplyPoint3x4(b.center);
                var size=Vector3.Scale(b.size,m.lossyScale); size=new Vector3(Mathf.Abs(size.x),Mathf.Abs(size.y),Mathf.Abs(size.z));
                if(Mathf.Min(size.x,size.y,size.z)<.014f)continue;
                string key=size.y<.81f?"FloorTile":size.y>3.1f&&Mathf.Min(size.x,size.z)<2.65f?"Pier":
                     size.y>2.25f||t.name.Contains("Stack")||t.name.Contains("Bank")?"Records":
                     t.name.Contains("Table")?"MeetingTable":"Workdesk";
                if(t.name.Contains("grille",StringComparison.OrdinalIgnoreCase)||t.name.Contains("wall",StringComparison.OrdinalIgnoreCase)||
                     t.name.Contains("Partition")||size.y>2.1f&&Mathf.Min(size.x,size.z)<.5f)key="WallBay";
                Quaternion facing=m.rotation; if(key=="WallBay"&&size.z>size.x){facing*=Quaternion.Euler(0,90,0);size=new Vector3(size.z,size.y,size.x);}
                if(LegacyStationVisual(holder,b,key,pos,size,facing))continue;
                var p=catalog[key];var sc=new Vector3(size.x/p.box.size.x,size.y/p.box.size.y,size.z/p.box.size.z);
                var at=pos-facing*Vector3.Scale(p.box.center,sc);
                // General rotations matter for ramps; preserve the physical surface normal exactly.
                var cell=new Vector2Int(Mathf.FloorToInt(pos.x/12),Mathf.FloorToInt(pos.z/12));
                if(!batches.TryGetValue(cell,out var batch))batches[cell]=batch=new List<CombineInstance>();
                batch.Add(new CombineInstance{mesh=p.mesh,subMeshIndex=0,transform=Matrix4x4.TRS(at,facing,sc)*p.toKit});
                Placements++; counts[key]=Modules(key)+1;
                if(key=="WallBay"){
                    facing*=Quaternion.Euler(0,180,0);at=pos-facing*Vector3.Scale(p.box.center,sc);
                    batch.Add(new CombineInstance{mesh=p.mesh,subMeshIndex=0,transform=Matrix4x4.TRS(at,facing,sc)*p.toKit});}
            }
        }
        private void ApproachDoors(Vector3 at,int branch)
        {
            // Terminal doors only. These are not the route-choice interlocks or the
            // encounter gate. The jamb is fixed; only the two actual steel leaves swing.
            const float opening=3.0f, localWidth=4.8f, totalHeight=3.6f;
            const float artX=opening/2.4f, artY=1.32f;
            var part=catalog["DoorPair"];
            var t=new GameObject("Office / terminal hinged doors").transform;
            t.SetParent(transform,false);
            t.localPosition=at;
            var pivots=new Transform[2];
            var source=part.mesh;
            var vertices=source.vertices;
            var indices=source.triangles;
            float flank=(localWidth-opening)*.5f;
            for(int j=0;j<2;j++)
            {
                float side=j==0?-1f:1f;
                var pick=new List<int>();
                for(int k=0;k<indices.Length;k+=3)
                {
                    var center=(vertices[indices[k]]+vertices[indices[k+1]]+vertices[indices[k+2]])/3;
                    if(part.toKit.MultiplyPoint3x4(center).x*side>0)
                        pick.AddRange(new[]{indices[k],indices[k+1],indices[k+2]});
                }
                var src=Instantiate(source);
                src.triangles=pick.ToArray();
                var m=new Mesh{name="Meridian terminal steel leaf"};
                // Retain original authored closed pose of the atlas mesh; put its
                // renderer/collider under a pivot located at the outer leaf edge.
                m.CombineMeshes(new[]{new CombineInstance{mesh=src,
                    transform=Matrix4x4.Scale(new Vector3(artX,artY,1))*part.toKit}},true,true);
                Destroy(src);
                owned.Add(m);

                var hinge=new GameObject(j==0?"Left hinge":"Right hinge").transform;
                hinge.SetParent(t,false);
                hinge.localPosition=Vector3.right*(side*opening*.5f);
                var leaf=new GameObject(j==0?"Left leaf":"Right leaf").transform;
                leaf.SetParent(hinge,false);
                leaf.localPosition=-hinge.localPosition;
                leaf.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
                var visual=leaf.gameObject.AddComponent<MeshRenderer>();
                visual.sharedMaterial=material;
                var shape=leaf.gameObject.AddComponent<BoxCollider>();
                // Metal plate only. Decorative handle protrusions don't enlarge the aperture.
                shape.center=new Vector3(side*.603f*artX,1.295f*artY,-.011f);
                shape.size=new Vector3(1.19f*artX,2.59f*artY,.114f);
                pivots[j]=hinge;
                MeridianOfficeDoorSpec.Track(transform,material,source,part.toKit,visual,t,j,artX,artY,hinged:true);

                var flankLocal=new Vector3(side*(localWidth*.5f-flank*.5f),totalHeight*.5f,0);
                var flankSize=new Vector3(flank,totalHeight,.14f);
                Fit("WallBay",at+flankLocal,0,flankSize);
                var jamb=t.gameObject.AddComponent<BoxCollider>();
                jamb.center=flankLocal;
                jamb.size=flankSize;
            }

            Place("DoorFrame",at,0,new Vector3(localWidth/2.4f,totalHeight/2.6f,1));
            for(int s=-1;s<=1;s+=2)Place("DoorSconce",at+new Vector3(s*2.23f,1.82f,-.21f),0,Vector3.one);
            t.gameObject.AddComponent<OfficeApproachDoors>().Bind(pivots,GetComponentInParent<RoutePassage>(),branch);
        }
        internal void Sign(Vector3 at,float yaw,string name,float width)
        {
            var o=new GameObject("MERIDIAN / wall identity");o.transform.SetParent(transform,false);
            o.transform.SetLocalPositionAndRotation(at,Quaternion.Euler(0,yaw,0));var t=o.AddComponent<TextMeshPro>();
            t.text=name;t.fontSize=2.2f;t.lineSpacing=-12;t.characterSpacing=9;t.color=new Color32(55,57,56,255);t.alignment=TextAlignmentOptions.Center;t.rectTransform.sizeDelta=new Vector2(width,1.4f);t.textWrappingMode=TextWrappingModes.NoWrap;
        }
        private void ReuseTransferWordmarks()
        {
            // These are the two existing decorative office marks in this exact two-lane
            // Security assembly. Move each one, never manufacture another sign. The side
            // choice canvases, true pocket-door leaves and analytical pane tracker aren't touched.
            const string ink = "//\nMERIDIAN\n<size=58%>I N D U S T R I E S</size>";
            TextMeshPro left=null,right=null;
            foreach(Transform child in transform)
            {
                if(child.name!="MERIDIAN / wall identity"||!child.TryGetComponent<TextMeshPro>(out var text)||text.text!=ink)
                    continue;
                var at=child.localPosition;
                if(Mathf.Abs(at.z-6.709f)>.025f||Mathf.Abs(at.y-1.96f)>.025f)continue;
                if(Mathf.Abs(at.x-1.65f)<.025f)left=text;
                if(Mathf.Abs(at.x-7.32f)<.025f)right=text;
            }
            if(!left||!right) return;
            left.ForceMeshUpdate(false,true);
            right.ForceMeshUpdate(false,true);
            var ba=left.textBounds;
            var bb=right.textBounds;
            if(ba.size.x<=.01f||ba.size.y<=.01f||bb.size.x<=.01f||bb.size.y<=.01f) return;
            void RegisterPaint(TextMeshPro mark,Bounds local,Vector3 centre,float width,float height)
            {
                // Uniform fit of the original glyphs; mark lies only a few mm in front of
                // the render fascia and stays inside its uncluttered upper half-panel.
                var scale=Mathf.Min(width/local.size.x,height/local.size.y);
                var turn=Quaternion.Euler(0,90,0);
                mark.transform.localScale=Vector3.one*scale;
                mark.transform.SetLocalPositionAndRotation(centre-turn*(local.center*scale),turn);
            }
            RegisterPaint(left,ba,new Vector3(-8.661f,2.016f,8.879f),1.005f,.505f);
            RegisterPaint(right,bb,new Vector3(13.339f,2.016f,8.005f),.700f,.366f);
        }
        internal static bool Transfer(Transform frame,int lanes,bool night)
        {
            var a=Begin(frame,night);if(!a)return false;
            var children=new List<Transform>();foreach(Transform child in frame)children.Add(child);
            int i=0,stockWindows=0,stockWalls=0;
            // Two-choice Security passages only; fixed/single branches and Annex stay stock.
            bool asymmetric=lanes==2&&!night;
            foreach(var t in children){
                var p=t.localPosition;var s=t.localScale;
                if(t.name is "Transfer Deck" or "Transfer Ceiling"){
                    if(t.name=="Transfer Deck")a.Rect(p.x,p.z,s.x,s.z,3.6f);
                    if(t.TryGetComponent<Renderer>(out var r))r.enabled=false;
                }else if(t.name=="Transfer Bulkhead"){
                    if(t.TryGetComponent<Renderer>(out var r))r.enabled=false;
                    bool alongZ=s.x<s.z;float yaw=alongZ?(p.x>0?90:-90):(p.z<4?-180:0);
                    // Inner face of L-shaped return runs the other way.
                    if(alongZ && Mathf.Abs(p.x)>8 && Mathf.Abs(p.x)<10)yaw+=180;
                    if(!alongZ && p.z<2 && Mathf.Abs(p.x)>2)yaw=180;
                    float length=alongZ?s.z:s.x;int n=Mathf.Max(1,Mathf.RoundToInt(length/3.6f));var rot=Quaternion.Euler(0,yaw,0);
                    var basep=new Vector3(p.x,0,p.z)+rot*Vector3.back*((alongZ?s.x:s.z)*.5f);
                    for(int j=0;j<n;j++)
                    {
                        var at=basep+rot*Vector3.right*(length*((j+.5f)/n-.5f));
                        bool window=alongZ&&(j+i)%3!=0;
                        if(!asymmetric){a.Bay(at,yaw,length/n,3.6f,window,true);continue;}
                        if(window)stockWindows++;else stockWalls++;
                        // +X is the right side when looking forward into either real outlet.
                        // Both precise old glass-backed hulls are solid; only the cosmetic module changes.
                        bool rightReveal=window&&alongZ&&
                            ((Mathf.Abs(at.x+8.60f)<.025f&&Mathf.Abs(at.z-8.33333f)<.025f)||
                             (Mathf.Abs(at.x-13.40f)<.025f&&Mathf.Abs(at.z-7.025f)<.025f));
                        // Preserve original ordinals for already authored signs and office greenery.
                        a.Bay(at,yaw,length/n,3.6f,window,true,rightReveal,stockWindows,stockWalls);
                    }
                    i++;
                }else if(t.name=="Route Door Panel")a.Door(t,p.x<0?-90:90,true);
                else if(t.name=="Route Door Light"&&t.TryGetComponent<Renderer>(out var r))r.enabled=false;
            }
            if(asymmetric)a.ReuseTransferWordmarks();
            // Small point of interest sits just outside the clear central path.
            for(int j=0;j<lanes;j++){
                float sign=j==0?-1:1;
                a.ApproachDoors(new Vector3(sign*11,0,15.77f),j);
                // The same branded panel is placed on an actual solid Bay; do not put text behind a column.
                a.PlaceGroundedPlanter(new Vector3(sign*12.89f,0,9.3f),14*sign,
                    new Vector3(.83f,.92f,.83f),frame.gameObject.layer);
            }
            a.Finish();return true;
        }
    }
    internal sealed class OfficeApproachDoors : MonoBehaviour
    {
        private const float StartDepth=-7.65f;
        private const float BeforeSwingDepth=-1.52f;
        private const float OpenAngle=89.75f;
        private const float OpenRate=4.25f;
        private Transform[] hinges;
        private RoutePassage passage;
        private PlaygroundPlayer player;
        private int branch;
        private float phase;
        private bool opening;

        internal void Bind(Transform[] pair,RoutePassage owner,int index)
        {
            hinges=pair;
            passage=owner;
            branch=index;
            player=FindFirstObjectByType<PlaygroundPlayer>();
        }

        private void LateUpdate()
        {
            if(!player || !passage || phase>=1f)return;
            var delta=transform.InverseTransformPoint(player.transform.position);
            if(!opening)
            {
                if(passage.Selected!=branch || delta.z<=StartDepth || Mathf.Abs(delta.x)>3.10f)return;
                // A committed branch never closes on a player who stops or backtracks.
                // The old room/connector is disposed after an actual destination arrival.
                opening=true;
            }
            float next=player.ReducedMotion || delta.z>=BeforeSwingDepth
                ? 1f
                : Mathf.MoveTowards(phase,1f,Time.unscaledDeltaTime*OpenRate);
            if(next==phase)return;
            phase=next;
            float motion=Mathf.SmoothStep(0f,OpenAngle,phase);
            // Yaw opposite on each side so both leaves rotate away from the approaching player.
            hinges[0].localRotation=Quaternion.AngleAxis(-motion,Vector3.up);
            hinges[1].localRotation=Quaternion.AngleAxis(motion,Vector3.up);
            Physics.SyncTransforms();
        }
    }
}
