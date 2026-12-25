using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private Material glass;
        internal bool ProgramReady=>catalog!=null&&catalog.ContainsKey("WaitBench")&&catalog.ContainsKey("BoardTable");
        internal int Groups {get;private set;}
        internal int CoverBoxes {get;private set;}
        private readonly Dictionary<string,int> used = new();
        private static bool Reception(DepartmentPlan p)=>(p.Seed&1)==0;
        private void Glaze(Vector3 pos,Quaternion rot,Vector3 sc)
        {
            if(glass==null){var s=Resources.Load<Shader>("MeridianOfficeGlass");if(!s||!s.isSupported)return;glass=new Material(s){name="MERIDIAN • clear wired glass / non-ballistic"};}
            var part=catalog["GlassInfills"];var g=new GameObject("Clear glass / non-ballistic").transform;g.SetParent(transform,false);
            var mesh=new Mesh{name="Meridian glass pair"};mesh.CombineMeshes(new[]{new CombineInstance{mesh=part.mesh,transform=Matrix4x4.TRS(pos,rot,sc)*part.toKit}},true,true);owned.Add(mesh);
            g.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=glass;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        }
        // Physical collision follows only the frame and the opaque base. Above it the unreinforced
        // office glazing is deliberately penetrable. This is a route partition, not bulletproof glass.
        internal bool Screen(DepartmentFamily family,Vector3 at,int q,Bounds envelope,Transform solids)
        {
            if(!ProgramReady||family is not(DepartmentFamily.Workfloor or DepartmentFamily.Boardroom))return false;
            var rot=Quaternion.Euler(0,q*90,0);
            float width=Mathf.Min(3.96f,envelope.size.x);
            var p=at+rot*new Vector3(envelope.center.x,0,envelope.center.z);
            var scale=new Vector3(width/3.46f,1,1);
            Place("GlassScreen",p,q*90,scale);Glaze(p,rot,scale);
            var marker=Group(solids,"Glazed meeting screen",p,rot);
            BoundsBox(marker,new Vector3(0,.52f,0),new Vector3(width,1.04f,.36f));
            for(int j=-1;j<2;j++)BoundsBox(marker,new Vector3(j*1.68f*scale.x,1.59f,0),new Vector3(.034f,1.06f,.103f));
            BoundsBox(marker,new Vector3(0,2.13f,0),new Vector3(width,.042f,.103f));return true;
        }
        private Transform Group(Transform solids,string label,Vector3 p,Quaternion rot)
        {
            var g=new GameObject("Office station / "+label).transform;g.SetParent(solids,false);g.localPosition=p;g.localRotation=rot;g.gameObject.layer=solids.gameObject.layer;Groups++;return g;
        }
        private void BoundsBox(Transform t,Vector3 center,Vector3 size)
        {
            var b=t.gameObject.AddComponent<BoxCollider>();b.center=center;b.size=size;CoverBoxes++;
        }
        internal bool Furnish(DepartmentPlan plan,DepartmentProp prop,Transform solids)
        {
            if(!ProgramReady)return false;
            if(ConferenceGroup(plan,prop,solids))return true;
            string key;
            var f=plan.Family;var piece=prop.Piece;
            key=plan.Program!=null?Model(plan.Program,plan.Program.PropAt(prop.Cell%plan.Columns,prop.Cell/plan.Columns)):f switch
            {
                DepartmentFamily.Boardroom=>piece==RoomKitPiece.AnchorA?"BoardTable":piece==RoomKitPiece.AnchorB?"Credenza":
                    piece==RoomKitPiece.Service?"WaitBench":"RecordsBank",
                DepartmentFamily.Workfloor when Reception(plan)=>piece==RoomKitPiece.AnchorA&&(!used.ContainsKey("ReceptionCounter"))?"ReceptionCounter":
                    piece==RoomKitPiece.AnchorA||piece==RoomKitPiece.Service?"WaitBench":piece==RoomKitPiece.AnchorB?"RecordsBank":"Credenza",
                DepartmentFamily.Workfloor=>piece==RoomKitPiece.AnchorA?"PairedDesks":piece==RoomKitPiece.AnchorB?"RecordsBank":piece==RoomKitPiece.Service?"Credenza":"DispatchCart",
                DepartmentFamily.Dispatch=>piece==RoomKitPiece.AnchorA?"DispatchCart":piece==RoomKitPiece.AnchorB?"ReceptionCounter":piece==RoomKitPiece.AnchorC?"Credenza":"RelayConsole",
                DepartmentFamily.TapeArchive=>piece==RoomKitPiece.AnchorA?"RecordsBank":piece==RoomKitPiece.AnchorB?"RelayConsole":piece==RoomKitPiece.Service?"DispatchCart":"Credenza",
                DepartmentFamily.Relay=>piece==RoomKitPiece.AnchorA?"RelayConsole":piece==RoomKitPiece.AnchorB?"RecordsBank":piece==RoomKitPiece.Service?"DispatchCart":"Credenza",
                _=>piece==RoomKitPiece.AnchorA?"RelayConsole":piece==RoomKitPiece.AnchorB?"RecordsBank":piece==RoomKitPiece.Service?"DispatchCart":"Credenza"
            };
            if(key=="ReceptionCounter"&&plan.Program!=null&&plan.Program.Number==1&&used.ContainsKey("ReceptionCounter"))key="StraightDesk";
            // All program groups are authored at human scale inside one pre-reserved 4m bay.
            // Never stretch a chair, drawer, tape reel or table to an old HVAC actor's bounding box.
            var p=new Vector3(plan.X(prop.Cell),0,plan.Z(prop.Cell));var q=Quaternion.Euler(0,90*prop.Quarter,0);
            int behind=plan.Neighbor(prop.Cell,(prop.Quarter+2)&3);
            // Shift wall furniture in its own reserved bay, never into another spawn/patrol seat.
            if(plan.Program==null&&!plan.IsOpen(prop.Cell,behind)&&key is "RecordsBank" or "Credenza" or "RelayConsole" or "WaitBench")p-=q*Vector3.forward*.83f;
            // Low stepped rostra follow the classroom rows, not world gravity or random seeds.
            if(key=="LectureBank"){
                float y=.105f+.105f*(prop.Cell/plan.Columns/2);var basePos=p+Vector3.up*y;
                Fit("WalkwayDeck",p+new Vector3(0,y*.5f,0),prop.Quarter*90,new Vector3(3.43f,y,1.98f));
                var riser=Group(solids,"Training rostrum",p,q);BoundsBox(riser,new Vector3(0,y*.5f,0),new Vector3(3.43f,y,1.98f));
                p=basePos;
            }
            var marker=Group(solids,key,p,q);
            var visual=StaffLockerVentVisual(plan,key,FitoutVisual(plan,prop,key));
            if(OptionalFractureProp(plan,key,visual,marker)){
                used.TryGetValue(key,out var optionalCount);used[key]=optionalCount+1;return true;
            }
            Place(visual,p,prop.Quarter*90,Vector3.one);
            if(plan.Program!=null)DressStation(plan,prop,key,p,q,visual);
            void Box(float x,float y,float z,float w,float h,float d)=>BoundsBox(marker,new Vector3(x,y,z),new Vector3(w,h,d));
            // Match the visible upholstery on PairedDesks and BoardTable; the lower gap is air.
            // Same two primitive kinds; no change to the desk, supports, or outside route.
            void Seat(float x,float z,int s){Box(x,.479f,z,.51f,.112f,.50f);Box(x,.79f,z+s*.252f,.49f,.376f,.061f);}
            used.TryGetValue(key,out var num);used[key]=num+1;
            if(key=="GardenIsland"&&visual==key){
                // Only the stone planter collides. Broad-leaf plants are separate meshes, never a wall.
                var rot=q;foreach(float x in new[]{-.69f,.54f})Place("Planter",p+rot*new Vector3(x,.81f-.39f,0),prop.Quarter*90+11*x,new Vector3(.69f,.68f,.69f));
            }
            if((visual!=key&&FitoutOpaqueBoxes(visual,marker))||ProgrammeBoxes(key,marker))
                return BindFurnitureChips(plan,visual,marker);
            switch(key){
                case "ReceptionCounter":Box(0,.566f,.57f,3.57f,1.132f,.77f);Box(-1.395f,.566f,-.5f,.78f,1.132f,1.46f);break;
                case "WaitBench":
                    Box(0,.474f,0,2.63f,.19f,.66f);Box(0,.801f,.296f,2.62f,.60f,.10f);
                    for(int i=-1;i<=1;i+=2)Box(.93f*i,.18f,0,.15f,.35f,.48f);break;
                case "PairedDesks":
                    Box(0,.79f,0,3.35f,.081f,1.79f);Box(0,.48f,0,3.18f,.89f,.153f);
                    for(int i=-1;i<=1;i+=2){Box(i*1.53f,.61f,0,.36f,1.22f,1.74f);
                       for(int j=-1;j<=1;j+=2)Seat(j*.68f,i*1.14f,i);}break;
                case "BoardTable":
                    Box(0,.95f,0,3.53f,.104f,1.415f);
                    for(int i=-1;i<=1;i+=2){Box(i*.93f,.453f,0,.43f,.89f,.89f);for(int j=-1;j<=1;j+=2)Seat(i*.93f,j*1.065f,j);}break;
                case "RecordsBank":Box(0,1.11f,0,3.20f,2.22f,.73f);break;
                case "RelayConsole":Box(0,.734f,0,3.01f,1.47f,.88f);break;
                case "DispatchCart":Box(0,.48f,0,2.17f,.17f,.89f);Box(0,.77f,0,1.70f,.55f,.74f);break;
                default:Box(0,.509f,0,2.80f,1.018f,.755f);break;
            }
            return BindFurnitureChips(plan,visual,marker);
        }
        internal void LobbyFinish(Transform fixtures) {
            if(!ProgramReady)return;
            // Keep the original 3 bench colliders and their positions; the footwork, practice
            // seal, time-desk clock plinth and actual departure transform remain untouched.
            foreach(var b in fixtures.GetComponentsInChildren<BoxCollider>(false)){
                if(b.name!="Concourse / bench")continue;
                var c=transform.InverseTransformPoint(b.transform.TransformPoint(b.center));
                Fit("WaitBench",c+Vector3.up*.193f,0,new Vector3(b.size.x,.85f,b.size.z));
            }
        }
    }
}
