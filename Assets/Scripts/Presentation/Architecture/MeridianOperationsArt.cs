using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private void DressOperationalFloor(DepartmentPlan plan,Transform solids)
        {
            if(plan.Program is not { Deck:2 } v)return;
            if(!catalog.ContainsKey("V04MimicBoard"))RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianOperationsKit"));
            if(!catalog.ContainsKey("ForumRibbon"))RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianForumKit"));
            if(!catalog.ContainsKey("ForumRibbon") || !catalog.ContainsKey("V04MimicBoard"))return;
            var sky=MeridianHall.DepartmentVistaSides(plan);
            int headerRow=v.Number switch {4=>5,5=>6,8=>5,10=>5,_=>-1};
            string zone=v.Number switch {
                1 or 2 or 4 or 9 or 13=>"SIGNAL CONTROL",
                3 or 5 or 11 or 15=>"RECORDS LOGISTICS",
                6 or 7 or 14=>"TECHNICAL SERVICES",
                8 or 12=>"POWER DISTRIBUTION",_=>"UPPER TRANSFER"
            };
            // The trussed roof spans the two real five-bay return wings, not the solid core.
            if(v.Number==10)foreach(int z in new[]{7,10})foreach(int start in new[]{0,10}){
                int first=z*v.Columns+start,last=first+4;
                var mid=new Vector3((plan.X(first)+plan.X(last))*.5f,6.65f,plan.Z(first));
                for(int k=0;k<5;k++)Place("V04TrussBay",mid+Vector3.right*(4*(k-2)),0,new Vector3(1.03f,1.05f,2.3f));
                Fit("ForumGalleryFascia",mid+Vector3.up*1.065f,0,new Vector3(20f,.22f,.33f));
                // Only the structural top chord is a continuous solid. Air between diagonals stays air.
                var beam=Group(solids,"Transfer roof chord",mid+Vector3.up*1.065f,Quaternion.identity);
                BoundsBox(beam,Vector3.zero,new Vector3(20f,.22f,.33f));
            }
            for(int z=0;z<v.Rows;z++)for(int x=0;x<v.Columns;x++){
                int cell=z*v.Columns+x;if(!plan.Inside(cell))continue;
                for(int d=0;d<4;d++){
                    if(plan.Inside(plan.Neighbor(cell,d)))continue;
                    float yaw=d*90f;var outward=DepartmentRoom.Direction(d);
                    var edge=new Vector3(plan.X(cell),0,plan.Z(cell))+outward*2;
                    if(MeridianHall.IsDepartmentVistaWall(plan,sky,cell,d)){
                        // Fixed to the glazing frame above head height, not free-standing glass props.
                        if(v.Number==10)Place("V04TrussBay",edge-outward*.115f+Vector3.up*3.1f,yaw,new Vector3(1,5.0f,1));
                        continue;
                    }
                    if(z<2||z>=v.Rows-2)continue;
                    Place("ForumRibbon",edge+Vector3.up*plan.Height,yaw,Vector3.one);
                    // The audience sees the bank, pump manifold or reels directly across the entry court.
                    if(d!=0 || z!=headerRow)continue;
                    int mid=v.Columns/2;var at=edge-outward*.22f;
                    if(v.Number==4)Place("V04MimicBoard",at+Vector3.up*4.22f,yaw,new Vector3(.99f,1.52f,1));
                    else if(v.Number==5)Place("V04TapeDeck",at+Vector3.up*2.15f,yaw,new Vector3(1.38f,1.70f,1));
                    else if(v.Number==8)Place("V04BusDuct",at+Vector3.up*2.65f,yaw,new Vector3(1.08f,1.85f,1));
                    if(x==mid){
                        var label=at+Vector3.up*(v.Number==4?6.85f:v.Number==10?3.60f:4.65f);
                        Place("ForumWayfinding",label,yaw,new Vector3(.66f,.88f,1));
                        Sign(label-outward*.20f,yaw,"<size=128%>"+zone+"</size>",3.3f);
                    }
                }
            }
        }
    }
}
