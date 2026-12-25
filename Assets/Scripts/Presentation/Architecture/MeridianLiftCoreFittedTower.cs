using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private const string FittedLiftLeft = "LiftFittedControlBay";
        private const string FittedLiftLower = "LiftFittedLowerExhaust";
        private const string FittedLiftUpper = "LiftFittedUpperExhaust";
        private const string FittedLiftRight = "LiftFittedFeederBay";
        private const string FittedLiftEast = "LiftFittedReturnBay";

        private static bool LiftFittedTowerReady()
        {
            if (LiftFittedTowerParts()) return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianLiftCoreFittedTower"));
            return LiftFittedTowerParts();
        }

        private static bool LiftFittedTowerParts()
            => catalog.ContainsKey(FittedLiftLeft) && catalog.ContainsKey(FittedLiftLower)
            && catalog.ContainsKey(FittedLiftUpper) && catalog.ContainsKey(FittedLiftRight)
            && catalog.ContainsKey(FittedLiftEast);

        // These five independent reveals register behind actual 4m stock piers.
        // No collider, traversal, animated door, optic, lamp, or room layout is replaced here.
        private bool LiftFittedTowerReveal(DepartmentPlan plan, int face, int x, int z, int tier,
            Vector3 bottom, float yaw, float height, RoomKitPiece piece)
        {
            if (plan.Program is not { Deck: 2, Number: 12 } || plan.Columns != 11 || plan.Rows != 10
                || Mathf.Abs(plan.Height - 8f) > .01f || Mathf.Abs(height - 4f) > .01f
                || piece != RoomKitPiece.WallA) return false;

            string key = null;
            if (face == 0 && z == 2)
            {
                if (tier == 0) key = x switch
                {
                    4 => FittedLiftLeft,
                    5 => FittedLiftLower,
                    6 => FittedLiftRight,
                    _ => null
                };
                if (tier == 1 && x == 5) key = FittedLiftUpper;
            }
            else if (face == 3 && x == 7 && z == 4 && tier == 0)
                key = FittedLiftEast;
            if (key == null || !LiftFittedTowerReady()) return false;
            Place(key, bottom, yaw, Vector3.one);

            // The symbols are small permanent equipment IDs on the individual actual panels.
            var turn = Quaternion.Euler(0, yaw, 0);
            if (key == FittedLiftLower)
                Sign(bottom + turn * new Vector3(0, 3.10f, -.108f), yaw,
                    "<size=106%>LIFT SERVICES</size>", 2.26f);
            else if (key == FittedLiftEast)
                Sign(bottom + turn * new Vector3(-.03f, 3.184f, -.108f), yaw,
                    "<size=86%>RETURN / 02</size>", 2.19f);
            return true;
        }
    }
}
