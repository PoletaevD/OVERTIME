using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private static bool ConservatoryServiceReady()
        {
            if(catalog.ContainsKey("ConservatoryPropagationFront")&&catalog.ContainsKey("ConservatoryPottingBay"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("ConservatoryServiceArchitecture"));
            return catalog.ContainsKey("ConservatoryPropagationFront")&&catalog.ContainsKey("ConservatoryPottingBay");
        }

        private string ConservatoryServiceVisual(DepartmentPlan plan,DepartmentProp prop,string key,string existing)
        {
            if(plan.Program is not { Deck: 2,Number: 16 } || key!="GardenIsland" || !ConservatoryServiceReady())return existing;
            int x=prop.Cell%plan.Columns,z=prop.Cell/plan.Columns;
            if(x==3 && z==3 && existing=="GardenIsland")return "ConservatoryPottingBay";
            if(x==4 && z==4 && existing=="AnnexGreenhouseClump")return "ConservatoryPropagationFront";
            return existing;
        }

        private bool ConservatoryServiceBoxes(string visual,Transform marker)
        {
            void B(float x,float y,float z,float w,float h,float d)=>BoundsBox(marker,new Vector3(x,y,z),new Vector3(w,h,d));
            // Opaque envelope statements reflect exact preferred normalized reservations. Glass and thin
            // harness details are not pretend bullet blockers, and the rib is intentionally not a deck.
            switch(visual)
            {
                case "ConservatoryPottingBay":
                    B(-.085f,.505f,-.86f,3.07f,1.01f,.72f);
                    B(-1.50f,1.93f,-.86f,.24f,1.84f,.72f);
                    B(1.33f,1.93f,-.86f,.24f,1.84f,.72f);
                    B(-.085f,2.945f,-.915f,3.07f,.19f,1.05f);
                    return true;
                case "ConservatoryPropagationFront":
                    B(-.03f,.575f,.375f,2.86f,1.15f,.65f);
                    B(-1.35f,1.675f,.55f,.14f,1.05f,.18f);
                    B(1.29f,1.675f,.55f,.14f,1.05f,.18f);
                    B(-.03f,2.25f,.55f,2.86f,.10f,.18f);
                    return true;
                default:
                    return false;
            }
        }

        private void DressConservatoryService(string visual,Vector3 at,Quaternion rot)
        {
            float yaw=rot.eulerAngles.y;
            void Name(Vector3 shift,string caption,float width)
                =>Sign(at+rot*shift,yaw,"<color=#D3C8B2><size=57%>"+caption+"</size></color>",width);
            switch(visual)
            {
                case "ConservatoryPottingBay":
                    Name(new Vector3(-.085f,2.939f,-1.456f),"HORTICULTURE SERVICE",2.06f);
                    break;
                default:
                    return;
            }
            volumeFinDetail++;
        }

        private void DressConservatoryServiceConduit(DepartmentPlan plan)
        {
            if(plan.Program is not { Deck: 2,Number: 16 } ||
               !ConservatoryServiceReady()||
               !catalog.ContainsKey("ConservatoryServiceConduit"))return;
            // Purely visual cable bundle along the proven upper safe line. No collider, trigger,
            // platform or gravity attach target is put across the traversable floor underneath.
            Place("ConservatoryServiceConduit",new Vector3(-8.63f,4.467f,15.10f),0,new Vector3(1,.94f,1.80f));
            Place("ConservatoryServiceConduit",new Vector3(-6.545f,4.467f,16.12f),90,new Vector3(1,.94f,4.41f));
            volumeFinDetail+=2;
        }
    }
}
