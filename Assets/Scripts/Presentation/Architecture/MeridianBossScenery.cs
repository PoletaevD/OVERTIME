using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    // Non-colliding trim remains within the depth of ordinary surface detailing. Tell layers
    // own the floor and walls; accents here belong to the chamber, not live hazards.
    internal sealed class MeridianBossScenery : MonoBehaviour
    {
        private const string ExecutorName = "MERIDIAN / Instrument well";
        private const string RegistrarName = "MERIDIAN / Registry carriage";
        private Material _material;

        internal static void Install(ExecutorArena arena)
        {
            if (!arena || !arena.Center) return;
            var origin = Create(arena.Center, Vector3.zero, ExecutorName);
            if (!origin) return;
            var radius = arena.Radius;
            var top = arena.Height - .245f;
            var mesh = new MeridianMesh();
            var flat = Quaternion.Euler(90f, 0f, 0f);
            var gray = Pigment(0x575e6b);
            var porcelain = Pigment(0xe7d6ba);

            // A huge, segmented service instrument, distinct from the moving hands below it.
            for (int panel = 0; panel < 12; panel++)
            {
                var angle = panel * 30f;
                var q = Quaternion.Euler(0, angle, 0);
                var v = q * Vector3.forward;
                var t = q * Vector3.right;
                var roof = Vector3.up * top;
                mesh.Arc(roof, radius*.66f, .095f, .08f, angle+1f, angle+29f, gray, flat);
                mesh.Arc(roof - Vector3.up*.035f, radius*.59f, .41f, .10f, angle+2f, angle+28f, panel%3==0 ? porcelain : Zinc, flat);
                mesh.Arc(roof - Vector3.up*.068f, radius*.55f, .085f, .065f, angle+5f, angle+25f,
                    panel%3==0 ? Pearl : Alloy, flat, Surface.Luminous, panel%3==0 ? .86f : .21f);
                mesh.Box(roof + v*radius*.43f, new Vector3(.32f,.18f,radius*.32f), Graphite, rotation:q);
                mesh.Box(roof + v*radius*.43f+t*.22f, new Vector3(.055f,.11f,radius*.27f), Zinc, rotation:q);
                for (int index=0;index<5;index++)
                    mesh.Box(roof + v*radius*.645f + t*(index-2)*.29f, new Vector3(.11f,.13f,.30f),
                        index==2 ? porcelain : gray, rotation:q);
            }

            // Quiet room seal outside the boss footprint and outside the central attack lane.
            for (int quarter=0;quarter<4;quarter++)
            {
                float a=quarter*90f;
                mesh.Arc(Vector3.up*.067f,radius*.82f,.065f,.012f,a+34,a+55,Alloy,flat);
                mesh.Arc(Vector3.up*.067f,radius*.80f,.035f,.012f,a+39,a+51,Iron,flat);
            }
            mesh.Bake(origin.transform,"Twelve instrument sectors",origin._material);
        }

        internal static void InstallRegistrar(RoomRuntime room)
        {
            if (!room || !room.Encounter || !room.Encounter.CombatZone) return;
            var zone=room.Encounter.CombatZone;
            var middle=room.transform.InverseTransformPoint(zone.transform.TransformPoint(zone.center));
            var width=zone.size.x*.5f;
            var length=zone.size.z*.5f;
            if (width < 3 || length < 4 || zone.size.y < 3.8f) return;
            float ceiling=FindCeiling(room,middle,zone.size.y*.5f);
            middle.y=0f;
            var origin=Create(room.transform,middle,RegistrarName);
            if (!origin) return;
            var mesh=new MeridianMesh();
            var slate=Pigment(0x545663);
            var bronze=Pigment(0x927655);
            float height=ceiling-.24f;
            // Linear transport from the ledger stacks to the platen. All thick assemblies are
            // on the soffit, not in the path of fire, dash, or magnetic lift.
            for (int side=-1;side<=1;side+=2)
            {
                float x=side*width*.47f;
                mesh.Box(new Vector3(x,height,0),new Vector3(.73f,.20f,length*1.76f),Graphite);
                mesh.Box(new Vector3(x+side*.42f,height+.015f,0),new Vector3(.095f,.14f,length*1.70f),bronze);
                for (int index=0;index<9;index++)
                {
                    float z=length*(index-4)/5.7f;
                    mesh.Box(new Vector3(x,height-.105f,z),new Vector3(.99f,.12f,.24f),index%4==0 ? bronze : Ivory);
                    mesh.Box(new Vector3(x,height-.169f,z),new Vector3(.68f,.02f,.072f),
                        index%4==0 ? Pearl : Zinc,Surface.Luminous,index%4==0 ? .85f : .16f);
                }
            }
            for (int index=0; index<3; index++)
            {
                float z=(index-1)*length*.43f;
                mesh.Shell(new Vector3(0,height-.02f,z),new Vector3(width*1.52f,.20f,.50f),.13f,slate);
                for (int strip=-3;strip<=3;strip++)
                    mesh.Box(new Vector3(strip*width*.15f,height-.13f,z),new Vector3(width*.113f,.028f,.115f),
                        strip==0 ? Pearl : Ivory,Surface.Luminous,strip==0 ? .92f : .18f);
            }

            // Serial index blocks on the peripheral floor. Muted pigment gives footing scale
            // without imitating either the ring tell or the ceiling band's marked hazard.
            for (int side=-1;side<=1;side+=2)
            for (int index=0;index<7;index++)
            {
                float z=length*(index-3)/4.12f;
                float x=side*width*.79f;
                mesh.Panel(new Vector3(x,.007f,z),Vector3.right*.56f,Vector3.forward*.10f,Alloy);
                if (index%3==0) mesh.Panel(new Vector3(x,.007f,z+.16f),Vector3.right*.34f,Vector3.forward*.045f,slate);
            }
            mesh.Bake(origin.transform,"Registry overhead guideways",origin._material);
        }

        private static float FindCeiling(RoomRuntime room,Vector3 middle,float half)
        {
            // Environment only: many room variants have thin overhead architecture well
            // above the combat trigger. Avoid using the trigger top as an implied ceiling.
            var ray=new Ray(room.transform.TransformPoint(middle),room.transform.up);
            if (Physics.Raycast(ray,out var hit,Mathf.Max(18f,half*2f),1,QueryTriggerInteraction.Ignore)
                && hit.collider.transform.IsChildOf(room.transform))
                return room.transform.InverseTransformPoint(hit.point).y;
            return middle.y+half-.25f;
        }

        private static MeridianBossScenery Create(Transform parent,Vector3 offset,string name)
        {
            if (parent.Find(name)) return null;
            var shader=Resources.Load<Shader>("Meridian Structure");
            if (!shader || !shader.isSupported) return null;
            var root=new GameObject(name);
            root.transform.SetParent(parent,false);
            root.transform.localPosition=offset;
            var plate=root.AddComponent<MeridianBossScenery>();
            plate._material=new Material(shader) { name = name };
            return plate;
        }

        private void OnDestroy()
        {
            if (_material) Destroy(_material);
        }
    }
}
