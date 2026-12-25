using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private static bool PersonnelIdentityReady()
        {
            if(catalog.ContainsKey("PersonnelIntakePrivacy")&&catalog.ContainsKey("PersonnelCaseworkCredenza"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianPersonnelIdentity"));
            return catalog.ContainsKey("PersonnelIntakePrivacy")&&catalog.ContainsKey("PersonnelCaseworkCredenza");
        }

        private string PersonnelIdentityVisual(DepartmentPlan plan,DepartmentProp prop,string key,string existing)
        {
            if(plan.Program is not { Deck: 1,Number: 3 } || !PersonnelIdentityReady())return existing;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns;
            if(key=="RadioTreated" && x==5 && z==2)return "PersonnelIntakePrivacy";
            if(key=="RadioTreated" && x==5 && z==3)return "PersonnelInterviewPrivacy";
            if(key=="Credenza" && x==2 && z==2)return "PersonnelCaseworkCredenza";
            return existing;
        }

        private void DressPersonnelIdentity(string visual,Vector3 at,Quaternion q)
        {
            float yaw=q.eulerAngles.y;
            // Physical roles only; no new doors, dispensers, or permissions.
            if(visual=="PersonnelIntakePrivacy")
            {
                Sign(at+q*new Vector3(.509f,1.325f,-.399f),yaw,"<color=#393A37><size=66%>INTAKE</size></color>",1.07f);
                Sign(at+q*new Vector3(0,1.559f,.372f),yaw+180,"<color=#CCCAA9><size=52%>EMPLOYEE SERVICES</size></color>",1.62f);
                volumeFinDetail++;
            }
            else if(visual=="PersonnelInterviewPrivacy")
            {
                Sign(at+q*new Vector3(.040f,1.500f,-.401f),yaw,"<color=#CECCBD><size=49%>INTERVIEWS</size></color>",.99f);
                volumeFinDetail++;
            }
        }

        private void DressPersonnelEntranceAwning(Vector3 at,float yaw)
        {
            // Fixed shell-mounted legibility: same BoardCoffer, task lamp
            // and collider; only a subdued face caption, not a wayfinding HUD.
            var rot=Quaternion.Euler(0,yaw,0);
            Sign(at+rot*new Vector3(0,-.013f,-1.487f),yaw,
                "<color=#343633><size=67%>CHECK IN</size></color>",2.82f);
        }

        private bool PersonnelIdentityWall(MeridianRoomVariant v,int face,int x,int z,int tier,Vector3 bottom,float yaw,float tierHeight,RoomKitPiece panel)
        {
            if(v.Deck!=1 || v.Number!=3 || tier!=0 || face!=3 || x!=3 || z!=4 || panel!=RoomKitPiece.WallA ||
               !PersonnelIdentityReady()||!catalog.ContainsKey("PersonnelPrivateSuiteFascia"))return false;
            var q=Quaternion.Euler(0,yaw,0);
            var position=bottom+q*new Vector3(0,Mathf.Min(1.97f,tierHeight-.55f),-.060f);
            Place("PersonnelPrivateSuiteFascia",position,yaw,Vector3.one);
            Sign(position+q*new Vector3(.883f,.132f,-.159f),yaw,"<color=#3C3A32><size=47%>CASEWORK</size></color>",.61f);
            volumeFinDetail++;
            return true;
        }
    }
}
