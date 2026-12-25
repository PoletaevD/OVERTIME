using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private static string StaffGardenSpecimenKey()
        {
            if(catalog.ContainsKey("StaffGardenSpecimenIsland"))return "StaffGardenSpecimenIsland";
            if(catalog.ContainsKey("MeridianStaffGardenSpecimen"))return "MeridianStaffGardenSpecimen";
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianStaffGardenSpecimen"));
            if(catalog.ContainsKey("StaffGardenSpecimenIsland"))return "StaffGardenSpecimenIsland";
            return catalog.ContainsKey("MeridianStaffGardenSpecimen")?"MeridianStaffGardenSpecimen":null;
        }

        private string StaffGardenSpecimenVisual(DepartmentPlan plan,DepartmentProp prop,string key,string existing)
        {
            // One existing planted island; never replace the destructible seat,
            // change the lights, or put a new solid plane in the room.
            if(plan.Program is not { Deck:1, Number:16 } || key!="GardenIsland" || existing!=key)return existing;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns;
            if(x!=2||z!=2)return existing;
            return StaffGardenSpecimenKey()??existing;
        }
    }
}
