using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private static bool PowerServiceBankReady()
        {
            if(catalog.ContainsKey("PowerHallPrimaryInductionBank") && catalog.ContainsKey("PowerHallSwitchingDeck"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianPowerServiceBank"));
            return catalog.ContainsKey("PowerHallPrimaryInductionBank") && catalog.ContainsKey("PowerHallSwitchingDeck");
        }

        private string PowerServiceBankVisual(DepartmentPlan plan,DepartmentProp prop,string key,string existing)
        {
            if(plan.Program is not { Deck:2, Number:8 } || key!="TransformerBank" || existing!=key || !PowerServiceBankReady())return existing;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns;
            if(x==3&&z==3)return "PowerHallPrimaryInductionBank";
            if(x==7&&z==4)return "PowerHallSwitchingDeck";
            if((x==3 || x==11 || x==10) && catalog.ContainsKey("V04RotaryConverter"))return "V04RotaryConverter";
            return existing;
        }

        private void DressPowerServiceBank(string visual,Vector3 at,Quaternion orientation)
        {
            // Fixed asset lettering; visible opposite face remains equipment
            // panel, not the former duplicate fake developer-room entrance.
            string label=visual switch
            {
                "PowerHallPrimaryInductionBank"=>"INDUCTION / 01",
                "PowerHallSwitchingDeck"=>"SWITCH BANK / 02",
                _=>null,
            };
            if(label==null)return;
            Sign(at+orientation*new Vector3(0,1.314f,-.574f),orientation.eulerAngles.y,
                 "<color=#CCC5B6><size=42%>"+label+"</size></color>",1.54f);
            volumeFinDetail++;
        }
    }
}
