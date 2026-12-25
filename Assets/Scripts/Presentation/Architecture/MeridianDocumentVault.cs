using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private static bool DocumentCustodyReady()
        {
            if(catalog.ContainsKey("VaultSealedSecurityFiles")&&catalog.ContainsKey("VaultCustodyRack"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianDocumentVault"));
            return catalog.ContainsKey("VaultSealedSecurityFiles")&&catalog.ContainsKey("VaultCustodyRack");
        }

        private string DocumentCustodyVisual(DepartmentPlan plan,DepartmentProp prop,string key,string existing)
        {
            // Fixed occupied cabinets only. This avoids touching the actual
            // SecurityBooth, SupplyRack incl shared style, or any encounter route.
            if(plan.Program is not { Deck:2, Number:15 } || key!="PersonnelFile" || existing!=key || !DocumentCustodyReady())return existing;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns;
            if(x==2&&z==2)return "VaultSealedSecurityFiles";
            if(x==4&&z==4)return "VaultCustodyRack";
            return existing;
        }

        private void DressDocumentCustody(string visual,Vector3 at,Quaternion rotation)
        {
            string label=visual switch
            {
                "VaultSealedSecurityFiles"=>"CUSTODY / A-C",
                "VaultCustodyRack"=>"RETAINED FILES",
                _=>null,
            };
            if(label==null)return;
            Sign(at+rotation*new Vector3(0,1.988f,-.440f),rotation.eulerAngles.y,
                 "<color=#CCC5B6><size=39%>"+label+"</size></color>",1.49f);
            volumeFinDetail++;
        }
    }
}
