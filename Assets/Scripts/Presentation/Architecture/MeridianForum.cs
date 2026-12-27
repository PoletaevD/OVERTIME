using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private void IdentifyLargeWing(DepartmentPlan plan)
        {
            material.EnableKeyword("_MERIDIAN_COLD");
            if(!catalog.ContainsKey("ForumWayfinding"))
                RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianForumKit"));
            if(!catalog.ContainsKey("ForumWayfinding"))return;
            if(plan.Program is {Deck:1,Number:5}){
                // The north face of the solid stage block is visible from both audience aisles.
                var face=new Vector3(plan.X(10),4.3f,DepartmentPlan.Pitch*11+.19f);
                Place("ForumWayfinding",face,180f,new Vector3(1.6f,1.3f,1));
                Sign(face+Vector3.forward*.22f,180f,"<size=230%>05   /   THEATRE</size>\n<size=85%>MERIDIAN    LEARNING    SERVICES</size>",8.5f);
            }else if(plan.Program is {Deck:2}){
                // Fascia follows either bridge axis (Dispatch is longitudinal; Archive transverse).
                var u=plan.Program.Upper;int cell=u.StartZ*plan.Columns+u.StartX;
                var begin=new Vector3(plan.X(cell),u.Height,plan.Z(cell));
                int end=u.EndZ*plan.Columns+u.EndX;
                var axis=new Vector3(plan.X(end)-begin.x,0,plan.Z(end)-begin.z);
                float span=axis.magnitude-1.36f;axis.Normalize();
                var sideAxis=Vector3.Cross(Vector3.up,axis);
                int n=Mathf.CeilToInt(span/4f);float bay=span/n;
                for(int i=0;i<n;i++)foreach(int side in new[]{-1,1})
                    Place("ForumGalleryFascia",begin+axis*(.68f+(i+.5f)*bay)+sideAxis*(side*.84f),
                        Quaternion.LookRotation(-side*sideAxis).eulerAngles.y,new Vector3(bay/4f,.70f,.45f));
            }
        }

        // A shared porcelain/ink finish on every first-floor programme. All art is
        // attached to the solid shell, leaving the full skyline, floor and route collars alone.
        private void DressFirstFloor(DepartmentPlan plan)
        {
            var v=plan.Program;
            if(v?.Deck!=1 || v.Number==1)return;
            material.EnableKeyword("_MERIDIAN_COLD");
            if(!catalog.ContainsKey("ForumRibbon"))RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianForumKit"));
            if(!catalog.ContainsKey("V03ProjectPinboard"))RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianFloorOneKit"));
            if(!catalog.ContainsKey("ForumRibbon") || !catalog.ContainsKey("V03ProjectPinboard"))return;

            var windows=MeridianHall.DepartmentVistaSides(plan);
            bool dining=v.Number is 6 or 7;
            bool meeting=v.Number is 5 or 12 or 13;
            string panel=dining?"V03CanteenMenu":meeting?"V03ConferenceScreen":"V03ProjectPinboard";
            Vector3 best=default;float bestAngle=0,bestScore=float.NegativeInfinity;
            for(int z=2; z<plan.Rows-2;z++)for(int x=0;x<plan.Columns;x++){
                int cell=z*plan.Columns+x;if(!plan.Inside(cell))continue;
                for(int d=0;d<4;d++){
                    if(plan.Inside(plan.Neighbor(cell,d))||MeridianHall.IsDepartmentVistaWall(plan,windows,cell,d))continue;
                    var outward=DepartmentRoom.Direction(d);
                    var edge=new Vector3(plan.X(cell),0,plan.Z(cell))+outward*2;
                    float yaw=d*90f;
                    Place("ForumRibbon",edge+Vector3.up*plan.Height,yaw,Vector3.one);
                    // The face of each solid service core now reads as a place to stop:
                    // a fitted plaque and the benches/planting below share a reserved floor bay.
                    if(d==0 && (v.Number==2&&x==9&&z==5 || v.Number==6&&x==12&&z==6 || v.Number==7&&x==7&&z==3)){
                        var fascia=edge-outward*.16f+Vector3.up*3.4f;
                        Place("ForumWayfinding",fascia,yaw,new Vector3(.66f,.78f,1));
                        string caption=v.Number==2?"PROJECT STUDIOS":v.Number==6?"DINING HALL":"COFFEE COMMONS";
                        Sign(fascia-outward*.20f,yaw,"<size=152%>"+caption+"</size>",3.3f);
                        continue;
                    }
                    // Select a real inward-facing wall close to its function, rather than a free-floating sign.
                    float score=(d==0?4f:d==2?-2f:0f)-Mathf.Abs(z-plan.Rows*(meeting?.70f:.34f))*.34f;
                    char tag=v.PropAt(x,z);
                    if(dining && (tag=='d'||tag=='k') || meeting && tag=='b' || !dining&&!meeting && tag=='d')score+=4;
                    if(score<=bestScore)continue;
                    bestScore=score;best=edge-outward*.22f+Vector3.up*(meeting?3.28f:2.72f);bestAngle=yaw;
                }
            }
            if(float.IsNegativeInfinity(bestScore))return;
            Place(panel,best,bestAngle,meeting?new Vector3(1.10f,1.20f,1):Vector3.one);
        }

        private void DressForum(DepartmentPlan plan, Transform solids)
        {
            material.EnableKeyword("_MERIDIAN_FORUM");
            material.SetFloat("_ForumHalfWidth",plan.Width*.5f);
            if(!catalog.ContainsKey("ForumRibbon"))
                RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianForumKit"));
            if(!catalog.ContainsKey("ForumRibbon")) return;

            // Both the stepped east facade and the continuous west facade follow the floor mask.
            // Art doesn't redefine the doors, cover, landings, or the skyline's collider.
            for(int z=0;z<plan.Rows;z++)
            {
                foreach(int dir in new[]{3,1})
                {
                    int c=MeridianHall.DepartmentVistaOuterCell(plan,z,dir);
                    int side=dir==3?-1:1;
                    float yaw=side*90f;
                    var edge=new Vector3(plan.X(c)+side*2,0,plan.Z(c));
                    var turn=Quaternion.Euler(0,yaw,0);
                    Place("ForumRibbon",edge+Vector3.up*plan.Height,yaw,Vector3.one);
                    if(side<0) Place("ForumSkyMullion",edge+Vector3.up*3.55f,yaw,Vector3.one);

                    // Each second transom is a full structural pier. Keep the 4m traffic lane clear.
                    if(z%2!=1) continue;
                    var foot=edge+Vector3.back*2f;
                    Place("ForumPortalPier",foot,yaw,new Vector3(1,plan.Height/4f,1));
                    var hit=solids.gameObject.AddComponent<BoxCollider>();
                    hit.center=foot+Vector3.up*(plan.Height*.5f)+turn*Vector3.back*.05f;
                    hit.size=new Vector3(.35f,plan.Height,.82f);
                }
            }

            // The canopies lower the perceived ceiling only over the islands. The main public
            // lane, gallery ramps and view along the glazed wall stay at full height.
            void Canopy(Vector3 at, float width, float depth, string label)
            {
                Place("ForumConciergeRaft",at,0,new Vector3(width/6.8f,1,depth/8.2f));
                foreach(int sx in new[]{-1,1})
                    foreach(int sz in new[]{-1,1})
                        Place("PendantWire",at+new Vector3(sx*width*.36f,.16f,sz*depth*.39f),0,
                            new Vector3(2f,plan.Height-at.y-.16f,2f));
                var soffit=Group(solids,"Suspended island canopy",at,Quaternion.identity);
                BoundsBox(soffit,new Vector3(0,-.055f,0),new Vector3(width-.35f,.48f,depth-.35f));
                Sign(at+new Vector3(0,-.01f,-depth*.5f-.028f),0,
                    "<color=#E4EDF6><size=120%>"+label+"</size></color>",width-.5f);
            }
            Canopy(new Vector3(plan.X(4),3.12f,12f),6.8f,8.2f,"01    /    RECEPTION");
            Canopy(new Vector3(plan.X(7),3.76f,12f),4.3f,7.65f,"VISITOR CHECK");
            Canopy(new Vector3((plan.X(9)+plan.X(10))*.5f,3.55f,26f),8.35f,4.0f,"BUSINESS LOUNGE");

            var upper=plan.Program.Upper;
            float left=plan.X(upper.StartX)+.68f, right=plan.X(upper.EndX)-.68f;
            float galleryZ=plan.Z(upper.StartZ*plan.Columns);
            int bays=Mathf.CeilToInt((right-left)/4f);
            float bay=(right-left)/bays;
            for(int j=0;j<bays;j++)
            {
                var center=new Vector3(left+(j+.5f)*bay,upper.Height,galleryZ);
                foreach(int side in new[]{-1,1})
                    Place("ForumGalleryFascia",center+Vector3.forward*side*1.1f,side<0?0:180,new Vector3(bay/4f,1,1));
            }
            foreach(var p in plan.Props)
            {
                int cell=p.Cell;
                if(plan.Program.PropAt(cell%plan.Columns,cell/plan.Columns)!='p')continue;
                // Two glazed-hall colonnades frame the cross aisle. Their plinths occupy
                // existing planter sockets; nothing narrows an authored walk or spawn cell.
                int row=cell/plan.Columns;
                if(row==6 || row==9)
                {
                    var foot=new Vector3(plan.X(cell),0,plan.Z(cell));
                    var column=Group(solids,"Forum colonnade",foot,Quaternion.identity);
                    Fit("ForumPortalPier",foot+Vector3.up*(plan.Height*.5f),0,new Vector3(1.0f,plan.Height,.82f));
                    BoundsBox(column,Vector3.up*(plan.Height*.5f),new Vector3(.94f,plan.Height,.77f));
                    Fit("ForumGalleryFascia",foot+Vector3.up*3.48f+Vector3.back*.425f,0,new Vector3(1.05f,.28f,.10f));
                    continue;
                }
                Place("ForumPalm",new Vector3(plan.X(cell),.58f,plan.Z(cell)),cell%4*90,Vector3.one*1.44f);
            }

            // The reception plaques sit above back-of-house blind heads, not across the exit.
            int east=MeridianHall.DepartmentVistaOuterCell(plan,3,1);
            var artAt=new Vector3(plan.X(east)+1.85f,4.35f,plan.Z(east));
            Place("ForumWayfinding",artAt,90f,Vector3.one);
            Sign(artAt+Vector3.left*.20f,90f,"<size=165%>MERIDIAN</size>\n<size=75%>01    /    RECEPTION</size>",4.55f);
        }
    }
}
