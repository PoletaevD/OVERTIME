using UnityEngine;

namespace Overtime
{
    // Three bounded fixtures illuminate characters/ordinary URP materials. The baked
    // architectural shader handles the rest of the hanging light, no shadow atlas or
    // runtime probe refresh is required.
    internal static class MeridianPracticalLights
    {
        internal static void Install(RoomRuntime room, RouteNode node)
        {
            bool lounge = node.Room.Id == "orientation";
            if (node.Deck == 0 && !lounge) return;
            var arena = room.Encounter.CombatZone;
            var span = arena.size;
            var center = room.transform.InverseTransformPoint(arena.transform.TransformPoint(arena.center));
            float z = center.z;
            float h = Mathf.Clamp(center.y + span.y * .46f, 3.6f, 14f);
            float x = span.x * .27f;
            float reach = Mathf.Clamp(span.z * .42f, 7.5f, 16f);
            int side = ((node.Id ^ node.Variant) & 1)==0 ? 1 : -1;
            bool annex = node.Deck == 2;
            if (room.TryGetComponent<MeridianHall>(out var hall)) side = -hall.Orientation;
            var key = annex ? new Color(.64f,.83f,1f) : new Color(1f,.85f,.67f);
            var fill = annex ? new Color(.65f,.91f,.97f) : new Color(.73f,.87f,1f);
            var accent = lounge ? new Color(1f,.82f,.62f) : annex ? new Color(1f,.65f,.44f) : new Color(1f,.56f,.40f);
            if(node.Interior?.Program?.Deck==1){
                key=new Color(.90f,.94f,1f);fill=new Color(.70f,.82f,.97f);accent=new Color(.58f,.78f,.98f);
            }
            var night = room.GetComponent<AnnexNightLighting>();
            var mood = night != null ? night.Mood : 0f;
            // Keep a near-neutral working key on the combat lane. Only the peripheral wash goes blue.
            if (night != null)
            {
                key = Color.Lerp(key, AnnexNightLighting.CombatKey, mood * .4f);
                fill = Color.Lerp(fill, AnnexNightLighting.PerimeterKey, mood);
                accent = Color.Lerp(accent, AnnexNightLighting.EndKey, mood);
                night.TunePrefabBounce();
            }
            var rig = new GameObject("MERIDIAN practical sources").transform;
            rig.SetParent(room.transform,false);
            Spot(rig,"Overhead work lamp",new Vector3(-side*x,h,z-reach*.54f),new Vector3(0,1.2f,z-reach*.15f),
                key, (annex ? 20f : 17f) * Mathf.Lerp(1f, .77f, mood), annex ? 47f : 56f, reach + 10f);
            Spot(rig,"Wall contact wash",new Vector3(side*x,h*.79f,z-reach*.02f),new Vector3(side*x*1.45f,2f,z+reach*.23f),
                fill, (annex ? 14f : 12f) * Mathf.Lerp(1f, .60f, mood), annex ? 38f : 49f, reach + 6f);
            Spot(rig,"Far task light",new Vector3(-3.2f,h*.83f,z+reach*.71f),new Vector3(0,1.7f,z+reach*.32f),
                accent, (annex ? 14f : 15f) * Mathf.Lerp(1f, .73f, mood), annex ? 44f : 52f, reach + 6f);
        }

        private static void Spot(Transform root,string name,Vector3 from,Vector3 to,Color color,float power,float angle,float range)
        {
            var fixture = new GameObject(name);
            fixture.transform.SetParent(root,false);
            fixture.transform.localPosition=from;
            fixture.transform.localRotation=Quaternion.LookRotation(to-from,Vector3.up);
            var light=fixture.AddComponent<Light>();
            light.type=LightType.Spot;
            light.innerSpotAngle=angle*.69f;
            light.spotAngle=angle;
            light.range=range;
            light.color=color;
            light.intensity=power;
            light.shadows=LightShadows.None;
            light.renderMode=LightRenderMode.Auto;
        }
    }
}
