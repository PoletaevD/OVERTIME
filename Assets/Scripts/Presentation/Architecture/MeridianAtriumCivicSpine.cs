using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private const string AtriumSpine="AtriumCeilingSpine";
        private const string AtriumTerminus="AtriumSpinePortalAtlas";
        private const string AtriumShutter="AtriumQuietServiceReveal";

        private static bool CivicAtrium(DepartmentPlan plan)
            => plan.Program is { Deck:2, Number:2 } && plan.Columns==11 && plan.Rows==11 &&
               Mathf.Abs(plan.Height-10f)<.01f;

        private static bool CivicAtriumReady()
        {
            if(catalog.ContainsKey(AtriumSpine) && catalog.ContainsKey(AtriumTerminus) && catalog.ContainsKey(AtriumShutter))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianAtriumCivicSpine"));
            return catalog.ContainsKey(AtriumSpine) && catalog.ContainsKey(AtriumTerminus) && catalog.ContainsKey(AtriumShutter);
        }

        private void DressCivicAtrium(DepartmentPlan plan)
        {
            if(!CivicAtrium(plan)||!CivicAtriumReady())return;
            // Roof-mounted architecture. Continuous one-batch finish with a true wall terminus.
            // At x +-2.087m it passes BETWEEN the original -4/0/4 louver grid (even rotated),
            // not over it; keep the original analytical light positions and the entire gallery.
            const float length=35.985f;
            var edge=plan.Length-.020f;
            Place(AtriumSpine,new Vector3(0,plan.Height,edge-length*.5f+.015f),0,Vector3.one);
            Place(AtriumTerminus,new Vector3(0,plan.Height-3.326f,edge),0,Vector3.one);
            // Real exit below, the glass/walkable gallery is not covered.
            // Static existing TMP style, not an alarm or another marker.
            Sign(new Vector3(0,plan.Height-3.326f+.623f,edge-.124f),0,"<size=308%>02   /   OPERATIONS</size>",8.35f);
        }

        private bool CivicAtriumReveal(DepartmentPlan plan,int face,int z,int tier,Vector3 bottom,float yaw,float height,RoomKitPiece piece)
        {
            // Window pattern tier 01 z=6 backs onto the original full 0.30m perimeter shell.
            // Do not cap the play-side glass or substitute a new collision for the solid skin.
            if(!CivicAtrium(plan)||piece!=RoomKitPiece.WallA||tier!=1||(face&1)==0||z!=6||!CivicAtriumReady())return false;
            Place(AtriumShutter,bottom+Vector3.up*(height-3.04f),yaw,Vector3.one);
            return true;
        }
    }
}
