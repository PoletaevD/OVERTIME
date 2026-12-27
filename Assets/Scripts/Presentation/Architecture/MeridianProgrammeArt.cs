using System;
using UnityEngine;
namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        // Form, finish and measured solid pieces come from a third real Blender asset library.
        // Model selection does not change the route: it dresses a pre-validated program socket.
        private static string Model(MeridianRoomVariant v,char tag)
        {
            if(tag=='p')return "GardenIsland";
            if(v.Deck==1)switch(v.Number){
                case 1:return tag switch { 'd'=>"ReceptionCounter", 'k'=>"SecurityBooth", 't'=>"PairedDesks",
                    'w'=>"RadioTreated", 'f'=>"RecordsBank", _=>"WaitBench" };
                case 2:return tag=='d'?"PairedDesks":tag=='f'?"PersonnelFile":tag=='b'?"WaitBench":"Credenza";
                case 3:return tag=='d'?"PairedDesks":tag=='f'?"PersonnelFile":tag=='w'?"RadioTreated":"Credenza";
                case 4:return tag=='k'?"SecurityBooth":tag=='w'?"RadioTreated":"WaitBench";
                case 5:return tag=='t'?"PrototypingBench":"LectureBank";
                case 6:return tag=='d'?"CanteenLine":tag=='k'?"BreakStation":tag=='t'?"BoardTable":"WaitBench";
                case 7:return tag=='d'?"BreakStation":tag=='t'?"BoardTable":"WaitBench";
                case 8:return tag=='b'?"ClinicCouch":tag=='w'?"RadioTreated":"ServicePod";
                case 9:return tag=='k'?"CopyStation":"DispatchCart";
                case 10:return tag=='k'||tag=='f'?"MailSorter":tag=='t'?"PrototypingBench":tag=='w'?"RadioTreated":"DispatchCart";
                case 11:return tag=='d'?"PairedDesks":tag=='f'?"PersonnelFile":tag=='w'?"RadioTreated":"Credenza";
                case 12:return tag=='w'?"RadioTreated":"CollectionCase";
                case 13:return tag=='f'?"LibraryBay":"WaitBench";
                case 14:return tag=='f'?"CoatLockers":"WaitBench";
                case 15:return tag=='f'?"SupplyRack":"DispatchCart";
                default:return "WaitBench";
            }
            switch(v.Number){
                case 1:return tag=='t'?"BoardTable":tag=='w'?"RadioTreated":"Credenza";
                case 2:return tag=='b'?"WaitBench":"Credenza";
                case 3:return tag=='d'?"RelayConsole":"DispatchCart";
                case 4:return tag=='d'?"SurveillanceConsole":"RadioTreated";
                case 5:return tag=='f'?"RecordsBank":"DispatchCart";
                case 6:return tag=='k'||tag=='f'?"ServerBlade":"Credenza";
                case 7:return tag=='t'||tag=='d'?"LabIsland":"ServicePod";
                case 8:return tag=='k'?"TransformerBank":"ServicePod";
                case 9:return tag=='t'?"BoardTable":tag=='w'?"RadioTreated":"Credenza";
                case 10:return tag=='k'?"SecurityBooth":tag=='w'?"RadioTreated":"WaitBench";
                case 11:return tag=='k'?"SupplyRack":"DispatchCart";
                case 12:return tag=='k'||tag=='f'?"ServicePod":tag=='w'?"RadioTreated":"WaitBench";
                case 13:return tag=='w'?"RadioTreated":tag=='d'?"SurveillanceConsole":"RelayConsole";
                case 14:return tag=='t'||tag=='k'?"PrototypingBench":"DispatchCart";
                case 15:return tag=='f'?"SupplyRack":tag=='k'?"SecurityBooth":"PersonnelFile";
                default:return "WaitBench";
            }
        }
        private bool ConferenceGroup(DepartmentPlan plan,DepartmentProp prop,Transform solids){
            var v=plan.Program;if(v==null||v.Deck!=2||(v.Number!=1&&v.Number!=9))return false;
            int ix=prop.Cell%v.Columns,iz=prop.Cell/v.Columns;if(v.PropAt(ix,iz)!='t')return false;
            var at=new Vector3(plan.X(prop.Cell),0,plan.Z(prop.Cell));bool longZ=v.Number==1;
            var baseRot=Quaternion.Euler(0,longZ?90:0,0);var m=Group(solids,"ConferenceSlab",at,baseRot);
            Place("ConferenceSlab",at,longZ?90:0,Vector3.one);ProgrammeBoxes("ConferenceSlab",m);DressStation(plan,prop,"ConferenceSlab",at,baseRot);
            for(int d=0;d<4;d++){
                int cell=plan.Neighbor(prop.Cell,d);var dir=DepartmentRoom.Direction(d);
                bool neighbor=cell>=0&&v.PropAt(cell%v.Columns,cell/v.Columns)=='t';
                float reach=(d%2==0)==longZ?1.77f:.83f;
                if(neighbor){
                    if(d>=2)continue; // one shared, gapless union, not one full table for every cell
                    var centre=at+dir*2f;bool z=d==0;float across=reach>1.3f?1.59f:3.47f;
                    var size=new Vector3(z?across:4-reach*2+.01f,1,z?4-reach*2+.01f:across);
                    Place("ConferenceJoint",centre,0,size);var joint=Group(solids,"Joinery",centre,Quaternion.identity);
                    BoundsBox(joint,Vector3.up*.965f,new Vector3(size.x,.115f,size.z));continue;
                }
                // Place chairs exclusively on the perimeter; interior seams are not dining aisles.
                if(reach>1.3f)continue; // end seats would protrude outside the reserved 4m bay
                var side=Vector3.Cross(Vector3.up,dir);int num=2;
                for(int j=0;j<num;j++){var where=at+dir*(reach+.28f)+side*((j-(num-1)*.5f)*1.59f);
                    float yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
                    Place("ChairOne",where,yaw,Vector3.one);var chair=Group(solids,"Board chair",where,Quaternion.Euler(0,yaw,0));ProgrammeBoxes("ChairOne",chair);}
            }
            return true;
        }
        private void DressStation(DepartmentPlan plan,DepartmentProp prop,string key,Vector3 at,Quaternion rot,string visual=null)
        {
            // Task lighting hangs above program islands rather than increasing room-wide ambient.
            var v=plan.Program;float yaw=rot.eulerAngles.y;
            DressVolumeStation(plan,prop,key,at,rot);
            DressFitout(plan,prop,key,visual??key,at,rot);
            bool archive=v.Deck==2&&v.Number==5,canteen=v.Deck==1&&v.Number==6,library=v.Deck==1&&v.Number==13;
            if(archive&&key=="RecordsBank"){
                foreach(int side in new[]{-1,1}){
                    var tab=at+rot*new Vector3(-1.26f,2.25f,side*.347f);
                    Place("ShelfClassTab",tab,yaw+(side==1?180:0),Vector3.one);
                    string bin=(char)('A'+prop.Cell%16)+" / "+(10+prop.Cell%90);
                    Sign(tab+rot*new Vector3(0,.01f,side*.034f),yaw+(side==1?180:0),bin,.40f);
                }
            }
            if(canteen&&key=="CanteenLine"&&(visual==null||visual==key)){
                Place("CanteenHutch",at+rot*new Vector3(.70f,1.128f,.056f),yaw,Vector3.one);
            }else if(archive&&key=="Credenza"){
                Place("ArchiveReader",at+rot*new Vector3(.36f,1.03f,0),yaw,Vector3.one);
            }else if(library&&key=="LibraryBay"){
                var tab=at+rot*new Vector3(-.69f,2.02f,-.27f);Place("ShelfClassTab",tab,yaw,Vector3.one);
                Sign(tab+rot*new Vector3(0,.01f,-.030f),yaw,"INDEX "+(prop.Cell%19+1).ToString("00"),.44f);
            }
            bool hero=key is "CanteenLine" or "ConferenceSlab" or "ReceptionCounter" or "PairedDesks" or "ClinicCouch" or "LabIsland" or "CopyStation" or "SurveillanceConsole" or "PrototypingBench"
                      ||archive&&key=="RecordsBank"||library&&key=="LibraryBay";
            if(!hero||taskLights.Count>=8||volumeCanopies.Contains(prop.Cell))return;
            float offset=archive||library?.72f:0f;
            var center=at+rot*new Vector3(0,archive||library?3.07f:3.26f,-offset);
            foreach(var light in taskLights)if((new Vector2(light.x-center.x,light.z-center.z)).sqrMagnitude<39f)return;
            taskLights.Add(new Vector4(center.x,center.y-.1f,center.z,archive||library?6.2f:6.7f));
            Place("PendantCanopy",center,yaw,Vector3.one);
            foreach(int s in new[]{-1,1}) {
                var socket=center+rot*new Vector3(s*.97f,.068f,0);
                Place("PendantWire",socket,0,new Vector3(1,Mathf.Max(.12f,plan.Height-socket.y),1));
            }
        }
        private bool ProgrammeBoxes(string key,Transform marker)
        {
            var data=MeridianProgrammeBounds.Get(key);if(data==null)return false;
            for(int j=0;j<data.Length;j+=6)
                BoundsBox(marker,new Vector3(data[j],data[j+1],data[j+2]),new Vector3(data[j+3],data[j+4],data[j+5]));return true;
        }
        // One genuine rise, level route and second descent. No invisible climb or sphere-teleport:
        // the mesh top, physical incline and metal edging use exactly the same transform.
        internal void UpperWorkplace(DepartmentPlan plan,Transform solids)
        {
            if(plan.Program==null||plan.Program.Upper.Kind==MeridianUpperKind.None)return;
            var u=plan.Program.Upper;float width=u.Kind==MeridianUpperKind.Bridge?1.86f:2.20f;
            Vector3 PT(int x,int z,float h=0){int i=z*plan.Columns+x;return new Vector3(plan.X(i),h,plan.Z(i));}
            Vector3 a=PT(u.StartX,u.StartZ,u.Height),b=PT(u.EndX,u.EndZ,u.Height);
            Vector3 axis=(b-a).normalized;
            // Each ramp runs 5.3m: span full access-to-start (4m) plus 0.65m overrun at both ends.
            var lo1=PT(u.AccessX,u.AccessZ)-axis*.68f;var hi1=a+axis*.68f;
            var hi2=b-axis*.68f;var lo2=PT(u.AccessX2,u.AccessZ2)+axis*.68f;
            if(Vector3.Dot(hi2-hi1,axis)<1f)throw new InvalidOperationException("Invalid deck span "+plan.Program.Id);
            void Tile(Vector3 from,Vector3 to,bool ramp){
                var dir=to-from;float length=dir.magnitude;var rot=Quaternion.LookRotation(dir/length,Vector3.up);
                var center=(from+to)*.5f;var marker=Group(solids,"Upper / "+(ramp?"ramp":"deck"),center,rot);
                float thick=.142f;var topShift=Vector3.down*.013f;
                BoundsBox(marker,new Vector3(0,-thick*.5f,0),new Vector3(width,thick,length+.015f));
                AddRotated("WalkwayDeck",center+rot*topShift,rot,new Vector3(width,1,length));
                if(!ramp){
                   if(plan.Program.Deck==2&&plan.Program.Number==2&&catalog.ContainsKey("AnnexAtriumGalleryTrim")){
                       int joints=Mathf.Max(1,Mathf.CeilToInt(length/3.2f));
                       for(int i=0;i<joints;i++){
                           float period=length/joints;
                           var registry=rot*Vector3.forward*((i+.5f)*period-length*.5f);
                           AddRotated("AnnexAtriumGalleryTrim",center+registry,rot,new Vector3(width,1,period));
                       }
                   }
                   int bays=Math.Max(1,Mathf.CeilToInt(length/2.5f));
                   for(int n=0;n<bays;n++)for(int edge=-1;edge<=1;edge+=2){
                       float l=length/bays;float t=(n+.5f)/bays;
                       bool landingDoor=u.Kind==MeridianUpperKind.Terraces?
                          (edge==1&&Mathf.Abs(t-.26f)*length<2.10f || edge==-1&&Mathf.Abs(t-.74f)*length<2.10f):
                          edge==1&&(u.Kind==MeridianUpperKind.Ramp&&Mathf.Abs(t-.5f)*length<3.10f ||
                                    u.Kind==MeridianUpperKind.Gallery&&plan.Program.Number==2&&Mathf.Abs(t-.5f)*length<1.90f);
                       if(landingDoor)continue;
                       var local=new Vector3(edge*(width*.5f-.05f),0,l*(n+.5f)-length*.5f);
                       AddRotated("WalkwayRail",center+rot*local,rot,new Vector3(1,1,l));
                       BoundsBox(marker,local+new Vector3(0,.965f,0),new Vector3(.055f,.065f,l));
                   }
                }
            }
            Tile(lo1,hi1,true);Tile(hi1,hi2,false);Tile(hi2,lo2,true);
            // Receiving uses a raised loading lip; Operations Atrium a projecting overlook;
            // the conservatory has opposing terraces, not another thin interchangeable bridge.
            var side=Vector3.Cross(Vector3.up,axis);var landingRot=Quaternion.LookRotation(axis,Vector3.up);
            void Landing(float along,int sign,float length,float depth,bool greenery){
                var pos=Vector3.Lerp(hi1,hi2,along)+side*(sign*(width+depth)*.5f);
                var check=plan.At(pos.x,pos.z);if(!plan.Inside(check))return;
                var m=Group(solids,"Side overlook",pos,landingRot);
                BoundsBox(m,new Vector3(0,-.071f,0),new Vector3(depth,.142f,length));
                AddRotated("WalkwayDeck",pos+Vector3.down*.013f,landingRot,new Vector3(depth,1,length));
                // Leave the connection to the deck open (the main rail is interrupted there below).
                AddRotated("WalkwayRail",pos+side*(sign*(depth*.5f-.06f)),landingRot,new Vector3(1,1,length));
                BoundsBox(m,new Vector3(sign*(depth*.5f-.06f),.965f,0),new Vector3(.055f,.065f,length));
                if(greenery)for(int e=-1;e<=1;e+=2){
                    var pot=pos+axis*(e*(length*.5f-.49f))+side*(sign*(depth*.5f-.55f));Place("Planter",pot,0,Vector3.one);
                    BoundsBox(m,new Vector3(sign*(depth*.5f-.55f),.332f,e*(length*.5f-.49f)),new Vector3(.71f,.66f,.66f));
                }
            }
            if(u.Kind==MeridianUpperKind.Terraces){
                Landing(.26f,1,4.2f,2.4f,true);Landing(.74f,-1,4.2f,2.4f,true);
            }else if(u.Kind==MeridianUpperKind.Gallery&&plan.Program.Number==2){
                Landing(.50f,1,3.8f,1.9f,false);
            }else if(u.Kind==MeridianUpperKind.Ramp){
                Landing(.5f,1,6.2f,1.8f,false);
            }
            // Real metal piers, located at the outer edge, not over the lower path centreline.
            for(int j=0;j<2;j++){var pp=(j==0?hi1:hi2);var right=Vector3.Cross(Vector3.up,axis);
                foreach(int edge in new[]{-1,1}){
                    var local=pp+right*(edge*(width/2-.12f));local.y=u.Height/2-.09f;
                    var post=Group(solids,"Walkway bearing",local,Quaternion.identity);
                    BoundsBox(post,Vector3.zero,new Vector3(.15f,u.Height-.18f,.15f));
                    Fit("Pier",local,0,new Vector3(.15f,u.Height-.18f,.15f));
                }
            }
        }
        private void AddRotated(string key,Vector3 pos,Quaternion rot,Vector3 scale)
        {
            var part=catalog[key];var id=new Vector2Int(Mathf.FloorToInt(pos.x/12),Mathf.FloorToInt(pos.z/12));
            if(!batches.TryGetValue(id,out var items))batches[id]=items=new System.Collections.Generic.List<CombineInstance>();
            items.Add(new CombineInstance{mesh=part.mesh,subMeshIndex=0,transform=Matrix4x4.TRS(pos,rot,scale)*part.toKit});
            Placements++;counts[key]=Modules(key)+1;
        }
    }
}
