using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private static bool TransitStructureReady()
        {
            if(catalog.ContainsKey("AnnexTransitStaffedBay")&&catalog.ContainsKey("AnnexTransitAsymmetricFascia"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianTransitStructure"));
            return catalog.ContainsKey("AnnexTransitStaffedBay")&&catalog.ContainsKey("AnnexTransitAsymmetricFascia");
        }

        private string TransitStructureVisual(DepartmentPlan plan,DepartmentProp prop,string key,string existing)
        {
            if(plan.Program is not { Deck: 2,Number: 10 } || key!="GardenIsland" ||
               prop.Cell%plan.Columns!=2 || prop.Cell/plan.Columns!=3 || !TransitStructureReady())return existing;
            return "AnnexTransitStaffedBay";
        }

        private bool TransitStructureOpaqueBoxes(string visual,Transform marker)
        {
            if(visual!="AnnexTransitStaffedBay")return false;
            // Measured three opaque pieces from the planner's preferred, existing-cell-only solution.
            // None spans into next floor cells and the right service access is not a collider.
            BoundsBox(marker,new Vector3(-.005f,.655f,-.495f),new Vector3(2.85f,1.31f,.87f));
            BoundsBox(marker,new Vector3(-.005f,1.845f,-.785f),new Vector3(2.85f,1.07f,.29f));
            BoundsBox(marker,new Vector3(-1.26f,1.10f,.52f),new Vector3(.34f,2.2f,1.16f));
            return true;
        }

        private void DressTransitStructure(string visual,Vector3 at,Quaternion rot)
        {
            if(visual!="AnnexTransitStaffedBay")return;
            Sign(at+rot*new Vector3(-.061f,2.286f,-.987f),rot.eulerAngles.y,
                "<color=#D3C8B2><size=59%>TRANSIT / RECORDS</size></color>",1.73f);
            Sign(at+rot*new Vector3(.012f,2.288f,-.574f),rot.eulerAngles.y+180,
                "<color=#D3C8B2><size=53%>CONCOURSE / RECORDS</size></color>",1.84f);
            volumeFinDetail++;
        }

        private bool TransitStructureTrim(MeridianRoomVariant v,int face,int x,int z,int tier,Vector3 bottom,float yaw,RoomKitPiece panel)
        {
            if(v.Deck!=2 || v.Number!=10 || tier!=0 || panel!=RoomKitPiece.WallA)return false;
            bool centre=face==0 && x==5 && z==3;
            bool side=z==4 && (face==1 && x==4 || face==3 && x==6);
            if(!(centre || side) || !TransitStructureReady())return false;
            if(centre)
            {
                // Replace, do not overlap, the old route apron. Behind is still uninterrupted core.
                // All new trims are shallow visual joinery on actual existing backing. No gate/unlock.
                Place("AnnexTransitAsymmetricFascia",bottom,yaw,Vector3.one);
                var q=Quaternion.Euler(0,yaw,0);
                Sign(bottom+q*new Vector3(-1.147f,1.382f,-.171f),yaw,"<color=#D6CDBA><size=46%>WEST / RECORDS</size></color>",.83f);
                Sign(bottom+q*new Vector3( 1.150f,1.119f,-.171f),yaw,"<color=#D6CDBA><size=46%>EAST / OPERATIONS</size></color>",.91f);
            }
            else
            {
                if(!catalog.ContainsKey("AnnexTransitSolidSideTrim"))return false;
                Place("AnnexTransitSolidSideTrim",bottom,yaw,Vector3.one);
            }
            volumeFinDetail++;
            return true;
        }
    }
}
