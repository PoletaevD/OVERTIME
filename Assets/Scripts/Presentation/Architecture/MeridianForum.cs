using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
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

            // The two service positions read as one concierge island, not two desks stranded in a hall.
            var island=new Vector3(plan.X(4),3.12f,12f);
            Place("ForumConciergeRaft",island,0,Vector3.one);
            foreach(float x in new[]{-2.45f,2.45f})
                foreach(float z in new[]{-3.18f,3.18f})
                    Place("PendantWire",island+new Vector3(x,.16f,z),0,new Vector3(2f,plan.Height-island.y-.16f,2f));
            Sign(island+new Vector3(0,-.01f,-4.125f),0,"<color=#E4EDF6><size=120%>01    /    RECEPTION</size></color>",6f);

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
