using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private static bool SignalCheckpointArtReady()
        {
            if(catalog.ContainsKey("BroadcastStudioA") && catalog.ContainsKey("CheckpointPassDesk"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianSignalCheckpoint"));
            return catalog.ContainsKey("BroadcastStudioA") && catalog.ContainsKey("CheckpointPassDesk");
        }

        private string SignalCheckpointVisual(DepartmentPlan plan,DepartmentProp prop,string key,string existing)
        {
            if(plan.Program is not { } style ||
               !(style.Deck==1 && style.Number==4 || style.Deck==2 && style.Number==13) ||
               !SignalCheckpointArtReady())return existing;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns;
            if(style.Deck==1)return key switch
            {
                "SecurityBooth"=>z==3?"CheckpointPassDesk":"CheckpointControlDesk",
                "RadioTreated"=>"CheckpointLaneMarker",
                _=>existing
            };
            return key switch
            {
                "RadioTreated" when z==2 && x==2=>"BroadcastStudioA",
                "RadioTreated" when z==2 && x==3=>"BroadcastStudioB",
                "RadioTreated"=>"BroadcastReturnBaffle",
                "RelayConsole"=>"BroadcastMixDesk",
                _=>existing
            };
        }

        private void DressSignalCheckpoint(DepartmentPlan plan,DepartmentProp prop,string visual,Vector3 at,Quaternion rot)
        {
            // Fixed asset lettering, not an interactable or a misleading opening.
            // There are no new route markers, colliders, trigger scripts or lighting changes.
            float yaw=rot.eulerAngles.y;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns;
            void Label(Vector3 p,string message,float width,bool back=false,bool dark=false)
            {
                string color=dark?"#343530":"#D7C8AA";
                Sign(at+rot*p,yaw+(back?180:0),"<color="+color+"><size=57%>"+message+"</size></color>",width);
            }
            switch(visual)
            {
                case "BroadcastStudioA":
                    Label(new Vector3(0,1.680f,-.399f),"A   /   ON AIR",1.58f);
                    Label(new Vector3(0,1.751f,.366f),"STUDIO A   /   PATCH",1.05f,true);
                    break;
                case "BroadcastStudioB":
                    Label(new Vector3(0,1.680f,-.399f),"B   /   MONITOR",1.55f);
                    break;
                case "BroadcastMixDesk":
                    Label(new Vector3(0,1.060f,-.49f),"SIGNAL MIX",.65f,false,true);
                    Label(new Vector3(0,1.059f,.491f),"SIGNAL ROUTING",.76f,true,true);
                    break;
                case "CheckpointPassDesk":
                    Label(new Vector3(0,2.284f,.096f),"VISITOR CHECK",1.70f);
                    break;
                case "CheckpointControlDesk":
                    Label(new Vector3(0,2.284f,.096f),"SECURITY CONTROL",1.91f);
                    Label(new Vector3(0,2.283f,.823f),"SECURITY CONTROL",1.91f,true);
                    break;
                case "CheckpointLaneMarker":
                    string lane=z==2?(x<plan.Columns/2?"VISITORS":"STAFF"):"CHECKPOINT";
                    Label(new Vector3(0,1.318f,-.393f),lane,1.41f);
                    Label(new Vector3(0,1.318f,.393f),lane,1.41f,true);
                    break;
                default:
                    return;
            }
            volumeFinDetail++;
        }
    }
}
