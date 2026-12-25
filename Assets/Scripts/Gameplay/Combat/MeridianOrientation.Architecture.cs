using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal sealed partial class MeridianOrientation : MonoBehaviour
    {
        private Material BuildOrientationArt(RoomRuntime room)
        {
            var shader = Resources.Load<Shader>("Meridian Structure");
            var deck = room.transform.Find("Architecture/Room Deck");
            var ceiling = room.transform.Find("Architecture/Room Ceiling");
            if (shader == null) return null;

            var host = new GameObject("MERIDIAN / Orientation architecture").transform;
            host.SetParent(room.transform, false);
            var material = new Material(shader) { name = "MERIDIAN / Orientation enamel" };
            host.gameObject.AddComponent<OrientationArtMaterial>().Material = material;
            if (!shader.isSupported || deck == null || ceiling == null) return material;

            var art = new MeridianMesh();
            var width = room.Encounter.CombatZone.size.x * .5f;
            var length = deck.localScale.z;
            var roof = ceiling.localPosition.y - .35f;
            var floor = deck.localPosition.y + deck.localScale.y * .5f;
            material.SetVector("_Extent", new Vector4(width, roof, length, .32f));
            material.SetFloat("_DeckProfile", 1f);

            var paper = Pigment(0xe4e0d4);
            var brass = Pigment(0x817d76);
            // Preserve the tutorial's original red guide and interaction locations. In the new
            // office the route is a low burgundy runner with restrained stationery-coloured edges.
            art.Box(new Vector3(0,floor+.024f,length*.52f),new Vector3(1.46f,.012f,Mathf.Max(1f,length-3.45f)),Pigment(0x533c3a));
            for(int edge=-1;edge<=1;edge+=2)art.Box(new Vector3(edge*.704f,floor+.032f,length*.52f),new Vector3(.021f,.005f,Mathf.Max(1f,length-3.5f)),brass);
            var x = -width + .36f;
            // Keep the guided route to the left; graphics sit flush with walkable surfaces.
            for (float z = 4f; z < length - 3f; z += 1.12f)
            {
                art.Box(new Vector3(-2.04f, floor + .035f, z), new Vector3(.37f,.012f,.51f), Ink);
                art.Box(new Vector3(-2.04f, floor + .045f, z), new Vector3(.08f,.013f,.46f), paper, Surface.Luminous, .9f);
            }

            var departure = room.transform.InverseTransformPoint(room.Exit.position);
            var stations = new[] { 6f,12f,18f };
            var labels = new[] { "01   /   FOOTWORK", "02   /   RANGE", "MAGNETIC ROUTE" };
            for (int i = 0; i < stations.Length; i++)
            {
                var z = stations[i];
                if (z >= length - 3.8f) break;
                var band = new Vector3(i == 2 ? 2.4f : -3.1f, floor + .039f, i == 2 ? z - 1.5f : z);
                art.Shell(band, new Vector3(1.46f, .022f, 1.76f), .13f, brass, .004f);
                art.Shell(band + Vector3.up * .01f, new Vector3(1.42f, .014f, 1.72f), .115f, Ink, .003f);
                for (var edge = -1; edge <= 1; edge += 2)
                {
                    var corner = band + new Vector3(edge * .43f, .021f, -.44f);
                    art.Beam(corner, band + new Vector3(0, .021f, -.17f), .048f, .006f, paper, Surface.Luminous, .69f);
                }
                for (int notch = 0; notch <= i; notch++)
                {
                    var mark = band + new Vector3(-.125f * i + .25f * notch,.023f,.52f);
                    art.Box(mark,new Vector3(.14f,.02f,.30f),paper,Surface.Luminous,.96f);
                }
                var header = new Vector3(x,roof*.44f,z);
                art.Box(header,new Vector3(.06f,.62f,1.76f),Ink);
                art.Box(header+Vector3.right*.037f+Vector3.forward*.78f,new Vector3(.017f,.55f,.054f),paper,Surface.Luminous,1.14f);
                OrientationMark(host, header + new Vector3(.039f, 0, -.047f), labels[i], i == 1 ? .17f : .141f, paper, -90f, 1.54f);
            }
            // Paint climbs the left wall, turns the corner and continues overhead.
            var laneZ = Mathf.Min(length - 4.2f, 18f);
            for (float y = floor+1.24f; y < roof-.24f; y += .59f)
                art.Box(new Vector3(x,y,laneZ+.95f),new Vector3(.027f,.33f,.19f),paper,Surface.Luminous,1.08f);
            for (float across = x + .21f; across < -1f; across += .59f)
                art.Box(new Vector3(across,roof-.42f,laneZ+.95f),new Vector3(.33f,.027f,.19f),paper,Surface.Luminous,1.08f);

            var flat = Quaternion.Euler(90f,0f,0f);
            var medallion = new Vector3(0,roof-.41f,4.0f);
            var radius = Mathf.Min(1.85f,width*.35f);
            art.Arc(medallion,radius,.16f,.027f,0,360,brass,flat);
            art.Arc(medallion-Vector3.up*.015f,radius*.79f,.034f,.028f,0,360,paper,flat,Surface.Luminous,1.2f);
            for (int i=0;i<8;i++)
                art.Arc(medallion-Vector3.up*.028f,radius*.65f,.059f,.014f,i*45f+2,i*45f+31,brass,flat);
            OrientationMark(host,new Vector3(x+.08f,roof*.64f,3.8f),"MERIDIAN  /  ORIENTATION",.35f,paper,-90f,4f);

            var banner = new Vector3(departure.x, Mathf.Min(3.12f,roof-.7f), departure.z - .48f);
            art.Box(banner,new Vector3(2.94f,.42f,.058f),Ink);
            art.Box(banner+new Vector3(0,.23f,-.044f),new Vector3(2.96f,.029f,.019f),brass);
            OrientationMark(host,banner-Vector3.forward*.065f,"START SHIFT",.22f,PaperWhite(),0f,3f);
            art.Bake(host, "Orientation inlays", material);
            return material;
        }

        private static Color32 PaperWhite() => new Color32(239,255,247,255);

        private static void OrientationMark(Transform parent,Vector3 position,string text,float size,Color32 ink,float yaw,float span)
        {
            var label = new GameObject(text,typeof(RectTransform)).AddComponent<TextMeshPro>();
            label.transform.SetParent(parent,false);
            label.transform.localPosition = position;
            label.transform.localRotation = Quaternion.Euler(0,yaw,0);
            label.raycastTarget = false;
            label.text = text;
            label.fontSize = size * 10f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = ink;
            label.rectTransform.sizeDelta = new Vector2(span,.5f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            if (label.renderer != null) label.renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    // Front-facing XY inserts use one quad per step instead of extruding every printed ring.
    // The same tooling and enamel are shared by the range seal and the clock bank.
    internal static class OrientationInlay
    {
        private static readonly Quaternion s_face = Quaternion.Euler(90f, 0f, 0f);

        internal static void Plate(MeridianMesh mesh, Vector3 center, float width, float height, float depth, float cut, Color32 color)
        {
            mesh.Shell(center, new Vector3(width, depth, height), cut, color, depth * .23f, s_face);
        }

        internal static Vector3 Radial(float degrees)
        {
            var angle = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0);
        }

        internal static void Ring(MeridianMesh mesh, Vector3 center, float radius, float width, Color32 color, Surface finish = Surface.Shell, float power = 1f, float start = 0f, float span = 360f)
        {
            var steps = Mathf.CeilToInt(span / (radius > .2f ? 6f : 12f));
            var previous = Radial(start);
            for (var i = 1; i <= steps; i++)
            {
                var next = Radial(start + span * i / steps);
                mesh.Quad(center + previous * radius, center + next * radius, center + next * (radius - width),
                    center + previous * (radius - width), color, finish, power);
                previous = next;
            }
        }
    }

    internal sealed class OrientationArtMaterial : MonoBehaviour
    {
        internal Material Material;
        private void OnDestroy()
        {
            if (Material != null) Destroy(Material);
        }
    }
}
