using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private static bool WallUtilityLibraryReady()
        {
            if(catalog.ContainsKey("MeridianTrainingFascia"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianWallUtilities"));
            return catalog.ContainsKey("MeridianTrainingFascia");
        }

        private bool ProgrammeWallUtility(MeridianRoomVariant v,int face,int x,int z,int tier,Vector3 bottom,float yaw,float h,RoomKitPiece panel)
        {
            if(tier!=0 || panel!=RoomKitPiece.WallA)return false;
            string model=null;
            float elevation=0;
            if(v.Deck==1 && v.Number==5 && face==1 && z==2)
            {
                model="MeridianTrainingFascia"; elevation=2.90f;
            }
            else if(v.Deck==1 && v.Number==8)
            {
                // Opposite existing opaque side bays frame the approach. Keep the original DutyBoard at z3.
                if(face==1 && z==4){model="MeridianClinicCareMarker";elevation=1.94f;}
                else if(face==3 && z==4){model="MeridianClinicHygieneRail";elevation=1.32f;}
            }
            else if(v.Deck==2 && v.Number==5 && face==3 && z==4)
            {
                model="MeridianArchiveIndexPlate"; elevation=1.96f;
            }
            else if(v.Deck==2 && v.Number==8 && face==1)
            {
                if(z==2){model="MeridianPowerBusCover";elevation=2.82f;}
                else if(z==4){model="MeridianPowerMeterDeck";elevation=1.80f;}
            }
            if(model==null || !WallUtilityLibraryReady() || !catalog.ContainsKey(model))return false;
            var pivot=bottom+Quaternion.Euler(0,yaw,0)*new Vector3(0,Mathf.Min(elevation,h-.34f),-.060f);
            Place(model,pivot,yaw,Vector3.one);
            volumeFinDetail++;
            return true;
        }
    }
}
