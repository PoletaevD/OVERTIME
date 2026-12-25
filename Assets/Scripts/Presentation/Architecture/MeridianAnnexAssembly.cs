using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private static bool AssemblyLibraryReady()
        {
            if(catalog.ContainsKey("AnnexReceivingCassetteRack")&&catalog.ContainsKey("AnnexPrototypeInspectionBench"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianAnnexAssembly"));
            return catalog.ContainsKey("AnnexReceivingCassetteRack")&&catalog.ContainsKey("AnnexPrototypeInspectionBench");
        }

        private string AssemblyVisual(DepartmentPlan plan,DepartmentProp prop,string key,string existing)
        {
            if(plan.Program is not { Deck: 2 } v || v.Number is not (11 or 14) ||
               !AssemblyLibraryReady())return existing;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns;
            if(v.Number==11)return key switch
            {
                "SupplyRack"=>(z&1)==0?"AnnexReceivingCassetteRack":"AnnexReceivingReturnsRack",
                "DispatchCart" when z is 5 or 8=>"AnnexReceivingRollingStillage",
                _=>existing
            };
            if(key!="PrototypingBench")return existing;
            return x==2 && z==2?"AnnexPrototypeInspectionBench":
                z<=5 || (x+z)%2==0?"AnnexPrototypePartsBench":existing;
        }

        private void DressAssembly(DepartmentPlan plan,DepartmentProp prop,string visual,Vector3 at,Quaternion rot)
        {
            int z=prop.Cell/plan.Columns;
            float yaw=rot.eulerAngles.y;
            // Small instructional markings on already opaque equipment. No new interactions or colliders.
            if(visual=="AnnexPrototypeInspectionBench"){
                Sign(at+rot*new Vector3(-.306f,1.854f,.10f),yaw,"<color=#393632><size=57%>CALIBRATION</size></color>",1.49f);
            }else if(visual=="AnnexReceivingRollingStillage"&&z==5){
                Sign(at+rot*new Vector3(.081f,.814f,-.412f),yaw,"<size=51%>RECEIVING / A</size>",.56f);
            }else return;
            volumeFinDetail++;
        }
    }
}
