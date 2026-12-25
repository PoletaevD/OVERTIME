using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private const string StaffVentLockersAsset = "MeridianStaffVentLockers";

        private static string StaffLockerVentVisual(DepartmentPlan plan, string baseKey, string original)
        {
            // Geometry-only replacement of the eight identical existing L1 Staff Locker banks.
            // Marker, stock CoatLockers opaque bounds and all unrelated machinery remain untouched.
            if (plan.Program is not { Deck: 1, Number: 14 } || baseKey != "CoatLockers" || original != baseKey)
                return original;

            if (!catalog.ContainsKey(StaffVentLockersAsset))
                RegisterOptionalOfficeLibrary(Resources.Load<GameObject>(StaffVentLockersAsset));
            return catalog.ContainsKey(StaffVentLockersAsset) ? StaffVentLockersAsset : original;
        }
    }
}
