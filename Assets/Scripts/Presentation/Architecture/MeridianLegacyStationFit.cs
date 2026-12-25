using UnityEngine;

namespace Overtime
{
    internal sealed partial class MeridianOfficeInterior
    {
        private static bool LegacyStationsReady()
        {
            if(catalog.ContainsKey("MeridianLegacyCasePanel"))return true;
            RegisterOptionalOfficeLibrary(Resources.Load<GameObject>("MeridianLegacyStations"));
            return catalog.ContainsKey("MeridianLegacyCasePanel");
        }

        // Active authored encounter solids are already reserving these volumes for
        // cover, wall-walks, and mounts. A cache or stage isn't a stretched kitchen table.
        // Generated office desks are furnished independently by the programme system.
        private bool LegacyStationVisual(Transform holder,BoxCollider b, string legacy,Vector3 centre,Vector3 size,Quaternion rotation)
        {
            if(holder.name!="Arena Fixtures" || b.transform.parent!=holder ||
               legacy is not ("Workdesk" or "MeetingTable") || !LegacyStationsReady())return false;
            string authored=b.name switch
            {
                "Credential Turnstile"=>"MeridianCredentialGate",
                "Screening Console"=>"MeridianScreeningStation",
                "Auditor Podium"=>"MeridianAuditorDais",
                _=>null
            };
            var foot=centre-rotation*Vector3.up*(size.y*.5f);
            if(authored!=null&&catalog.TryGetValue(authored,out var exact))
            {
                var a=exact.box.size;
                if(Mathf.Abs(a.x-size.x)<.018f&&Mathf.Abs(a.y-size.y)<.018f&&Mathf.Abs(a.z-size.z)<.018f)
                {
                    AddRotated(authored,foot,rotation,Vector3.one);
                    return true;
                }
            }

            // All remaining old table-shaped proxies are opaque boxes authored as
            // casework, landings or equipment. A case body may fit its collision size;
            // it never contains scaled computers, lamps, handles, chairs or letters.
            // Treat a long low deck as a usable landing, not a row of little kiosks.
            if(size.z>size.x)
            {
                rotation*=Quaternion.Euler(0,90,0);
                size=new Vector3(size.z,size.y,size.x);
            }
            void FitRotated(string key,Vector3 local,Vector3 dims)
            {
                var part=catalog[key];
                var sc=new Vector3(dims.x/part.box.size.x,dims.y/part.box.size.y,dims.z/part.box.size.z);
                AddRotated(key,centre+rotation*(local-Vector3.Scale(part.box.center,sc)),rotation,sc);
            }
            var trim=Mathf.Min(.064f,size.y*.18f);
            bool facade=size.y>=.88f&&size.x>=1.35f&&size.x<=5.2f&&size.z<3.6f&&size.z>=.48f &&
               b.name is not ("Gallery Approach" or "West Viewing Platform" or "East Viewing Platform");
            FitRotated("MeridianLegacyCaseShell",new Vector3(0,-trim*.5f,0),
                new Vector3(size.x,size.y-trim,size.z-(facade?.058f:0)));
            FitRotated("MeridianLegacyCaseCap",new Vector3(0,(size.y-trim)*.5f,0),new Vector3(size.x,trim,size.z));
            // Millwork plates are wholly inside the original collider silhouette, split
            // up to fixed near-human scale instead of being stretched with each asset.
            if(facade)
            {
                int n=Mathf.Clamp(Mathf.FloorToInt(size.x/.95f),1,4);
                float y=Mathf.Clamp(size.y*.13f,.10f,.27f);
                for(int i=0;i<n;i++)
                {
                    float x=(i-(n-1)*.5f)*(size.x/n);
                    var panel=catalog["MeridianLegacyCasePanel"].box;
                    AddRotated("MeridianLegacyCasePanel",
                        centre+rotation*(new Vector3(x,y,-size.z*.5f+.001f+panel.extents.z)-panel.center),
                        rotation,Vector3.one);
                }
            }
            return true;
        }

        /// A visibly reachable concrete pot is solid. Leaves and the window
        /// diorama are not. Match the chamfer in the stock Blender plan using
        /// two interleaved box strips, keeping clear air at all four corners.
        internal void PlaceGroundedPlanter(Vector3 at,float yaw,Vector3 scale,int layer)
        {
            Place("Planter",at,yaw,scale);
            var solid=new GameObject("Office / concrete planter").transform;
            solid.SetParent(transform,false);
            solid.SetLocalPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
            solid.gameObject.layer=layer;
            void Shape(Vector3 center,Vector3 size)
            {
                var box=solid.gameObject.AddComponent<BoxCollider>();
                box.center=Vector3.Scale(center,scale);
                box.size=Vector3.Scale(size,scale);
            }
            Shape(new Vector3(0,.338f,0),new Vector3(.718f,.654f,.620f));
            Shape(new Vector3(0,.338f,0),new Vector3(.670f,.654f,.668f));
            Shape(new Vector3(0,.025f,0),new Vector3(.659f,.048f,.609f));
        }
    }
}
