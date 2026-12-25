using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private static bool WatchCentreReady()
        {
            if(catalog.ContainsKey("WatchCentreWestConsole")&&catalog.ContainsKey("WatchCentreStatusWall"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianWatchCentre"));
            return catalog.ContainsKey("WatchCentreWestConsole")&&catalog.ContainsKey("WatchCentreStatusWall");
        }

        private string WatchCentreVisual(DepartmentPlan plan,DepartmentProp prop,string key,string existing)
        {
            if(plan.Program is not { Deck:2, Number:4 } || key!="SurveillanceConsole" || existing!=key || !WatchCentreReady()) return existing;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns;
            if(z==3&&x==2)return "WatchCentreWestConsole";
            if(z==3&&x==6)return "WatchCentreEastConsole";
            if(z==5&&x==4)return "WatchCentreIncidentConsole";
            return existing;
        }

        private void DressWatchCentreStation(string visual,Vector3 at,Quaternion rotation)
        {
            // Approved volume remains ProgrammeBoxes("SurveillanceConsole"). Information
            // plates live on the vertical desk bodies, never on a clear new approach.
            string label=visual switch
            {
                "WatchCentreWestConsole"=>"CAMERA BANK / WEST",
                "WatchCentreEastConsole"=>"CAMERA BANK / EAST",
                "WatchCentreIncidentConsole"=>"INCIDENT REVIEW",
                _=>null,
            };
            if(label==null)return;
            Sign(at+rotation*new Vector3(0,.923f,-.422f),rotation.eulerAngles.y,
                 "<color=#BFBDB1><size=43%>"+label+"</size></color>",1.68f);
            volumeFinDetail++;
        }

        private bool WatchCentreWall(MeridianRoomVariant plan,int face,int x,int z,int tier,Vector3 bottom,float yaw,float tierHeight,RoomKitPiece panel)
        {
            // This shoulder has no door notch and is only accepted after a real
            // backing ray. No preview overlays an authored transparent wall.
            if(plan.Deck!=2 || plan.Number!=4 || face!=0 || x!=6 || z!=10 ||
               tier!=0 || panel!=RoomKitPiece.WallA || !WatchCentreReady())return false;
            var q=Quaternion.Euler(0,yaw,0);
            var position=bottom+q*new Vector3(0,Mathf.Min(2.30f,tierHeight-.69f),-.070f);
            Place("WatchCentreStatusWall",position,yaw,Vector3.one);
            Sign(position+q*new Vector3(0,.419f,-.161f),yaw,
                "<color=#CECCBD><size=45%>WATCH CENTRE / SHIFT STATUS</size></color>",2.33f);
            volumeFinDetail++;
            return true;
        }
    }
}
