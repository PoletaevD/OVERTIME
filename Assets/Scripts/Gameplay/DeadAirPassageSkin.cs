using System.Collections.Generic;
using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    // One blended profile: deep exterior duct, soft reveal, low cast shell sill.
    // The following magnetic plate remains the authoritative traversal collision.
    internal static class DeadAirPassageSkin
    {
        private static readonly float[] s_z = { 0f, .9f, 4f, 8f, 11f, 13.2f, 14.4f, 15.7f, 17.45f, 19.65f, 21.3f, 23.55f };

        // Dress only the existing duct and the authorized service lift. The cap, latch seam,
        // closing hatch and exposed reveal beyond z=14.4 keep their original silhouettes.
        internal static Material Dress(Transform lane, Transform service)
        {
            var shader = Resources.Load<Shader>("Meridian Structure");
            if (shader == null || !shader.isSupported) return null;
            var material = new Material(shader) { name = "MERIDIAN / insulated signal sleeve" };
            material.SetVector("_Extent", new Vector4(2.6f, 3.6f, 24f, -.26f));

            var copper = Pigment(0xae7753);
            var teal = Pigment(0x648d90);
            var leather = Pigment(0x514842);
            var mesh = new MeridianMesh();
            const int bays = 6;
            const float stride = 2.06f;
            for (var section = 0; section < bays; section++)
            {
                var z = 1.08f + section * stride;
                var roof = At(z, 1f, 3).y;
                var trace = section < 4 ? teal : Plum;
                mesh.Panel(new Vector3(0f, .010f, z), Vector3.right * 4.86f, Vector3.forward * (stride - .025f),
                    section % 2 == 0 ? Iron : Pigment(0x434d52));
                for (var side = -1; side <= 1; side += 2)
                {
                    var rail = new Vector3(side * 2.465f, roof * .49f, z);
                    var face = -side * Vector3.forward;
                    var metal = section % 3 == 0 ? Zinc : Alloy;
                    mesh.Shell(rail, new Vector3(.085f, roof * .79f, stride - .11f), .031f, metal, .021f);
                    mesh.Box(new Vector3(side * 2.415f, roof * .62f, z - .82f), new Vector3(.058f, roof * .53f, .12f), Iron);
                    mesh.Box(new Vector3(side * 2.394f, roof * .62f, z - .82f), new Vector3(.022f, roof * .47f, .043f), copper);
                    mesh.Panel(new Vector3(side * 2.417f, roof * .68f, z + .10f), face * 1.30f, Vector3.up * (roof * .22f), Ink);
                    for (var i = 0; i < 7; i++)
                    {
                        var vent = new Vector3(side * 2.411f, roof * .68f, z + .10f + (i - 3) * .17f);
                        mesh.Panel(vent, face * .065f, Vector3.up * (roof * .16f) + face * .070f, i == 5 ? copper : Iron);
                    }
                    // Raised copper tape with stamped teeth, not a clickable/status panel.
                    mesh.Panel(new Vector3(side * 2.411f, roof * .40f, z + .06f), face * 1.58f, Vector3.up * .148f, Graphite);
                    for (var i = 0; i < 8; i++)
                    {
                        var slot = new Vector3(side * 2.406f, roof * .40f, z + .06f + (i - 3.5f) * .172f);
                        mesh.Panel(slot, face * .041f, Vector3.up * .112f + face * .055f,
                            i % 4 == 0 ? trace : leather);
                    }
                    mesh.Panel(new Vector3(side * 2.24f, .017f, z), Vector3.right * .039f, Vector3.forward * (stride - .12f), copper);
                    mesh.Panel(new Vector3(side * 2.14f, .017f, z - .65f), Vector3.right * .071f, Vector3.forward * .23f, trace);

                    // Fixtures follow the compressed roof rather than floating below it.
                    var nose = At(z - .76f, side, 3);
                    var tail = At(z + .76f, side, 3);
                    var head = new Vector3(side * 1.42f, nose.y + .008f, nose.z);
                    var end = new Vector3(side * 1.42f, tail.y + .008f, tail.z);
                    mesh.Beam(head, end, .30f, .145f, Graphite);
                    var recess = (head + end) * .5f - Vector3.up * .080f;
                    mesh.Panel(recess, Vector3.right * .113f, -(end - head) * .75f,
                        section == bays - 1 ? Pigment(0xbab4d4) : Pearl, Surface.Luminous, section < 4 ? .72f : .52f);
                }
            }
            mesh.Bake(lane, "Signal sleeve skin", material);

            if (service != null && service.Find("Transfer Deck") != null)
            {
                // Relative to the moved prefab, never to the sphere itself. Dress the walls
                // after the sliding gate, and leave the existing rails and threshold stripe.
                var relief = new MeridianMesh();
                for (var side = -1; side <= 1; side += 2)
                {
                    for (var bay = 0; bay < 3; bay++)
                    {
                        var z = 1.65f + bay * 1.25f;
                        relief.Shell(new Vector3(side * 2.364f, 1.65f, z), new Vector3(.11f, 2.28f, 1.20f), .037f,
                            bay == 1 ? teal : Alloy, .023f);
                        var trim = new Vector3(side * 2.305f, 2.29f, z);
                        relief.Panel(trim, Vector3.forward * (-side * 1.08f), Vector3.up * .13f, Graphite);
                        relief.Panel(trim - Vector3.right * (side * .005f), Vector3.forward * (-side * .78f), Vector3.up * .022f, copper);
                        var sill = new Vector3(side * 2.301f, .67f, z);
                        relief.Panel(sill, Vector3.forward * (-side * 1.05f), Vector3.up * .035f, Zinc);
                        relief.Panel(new Vector3(side * 2.115f, .011f, z), Vector3.right * .075f, Vector3.forward * .34f, copper);
                    }
                }
                relief.Bake(service, "Transfer lining", material);
            }

            return material;
        }

        internal static Mesh Build()
        {
            var v = new List<Vector3>(s_z.Length * 24);
            var triangles = new[] { new List<int>(400), new List<int>(300), new List<int>(100) };
            for (var pair = 0; pair + 1 < s_z.Length; ++pair)
            {
                var a = s_z[pair];
                var b = s_z[pair + 1];
                foreach (var side in new[] { -1f, 1f })
                {
                    var lowerA = At(a, side, 0);
                    var lowerB = At(b, side, 0);
                    var midA = At(a, side, 1);
                    var midB = At(b, side, 1);
                    var upperA = At(a, side, 2);
                    var upperB = At(b, side, 2);
                    Quad(lowerA, lowerB, midB, midA, 0, side < 0f);
                    Quad(midA, midB, upperB, upperA, 1, side < 0f);
                    Quad(midA + Vector3.up * .016f, midB + Vector3.up * .016f,
                        midB - Vector3.up * .016f, midA - Vector3.up * .016f, 2, side < 0f);
                    if (b > 14.4f) continue;
                    var peakA = At(a, side, 3);
                    var peakB = At(b, side, 3);
                    Quad(upperA, upperB, peakB, peakA, 0, side < 0f);
                    Quad(peakA, peakB, new Vector3(0f, peakB.y + .05f, b),
                        new Vector3(0f, peakA.y + .05f, a), 1, side < 0f);
                }
            }

            var mesh = new Mesh { name = "DEAD AIR / lofted reveal shell", subMeshCount = 3 };
            mesh.SetVertices(v);
            for (var i = 0; i < 3; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int kind, bool invert)
            {
                var i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                var stream = triangles[kind];
                stream.Add(i); stream.Add(i + (invert ? 2 : 1)); stream.Add(i + (invert ? 1 : 2));
                stream.Add(i); stream.Add(i + (invert ? 3 : 2)); stream.Add(i + (invert ? 2 : 3));
            }
        }

        private static Vector3 At(float z, float side, int point)
        {
            var throat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 14.4f, z));
            var distal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(13f, 23.5f, z));
            var rz = z - DeadAirIngress.CenterZ;
            var curved = 19f - Mathf.Sqrt(Mathf.Max(0f, 19.031f * 19.031f - rz * rz - 2.56f * 2.56f));
            var crown = 3.08f - .86f * throat;
            var shoulder = z > 14.4f ? Mathf.Max(.14f, curved - .10f) : crown - .28f;
            var x = 2.43f + throat * .075f;
            var floor = Mathf.Max(0f, curved - .19f) * distal * .88f;
            return point switch
            {
                0 => new Vector3(side * (x + .06f), floor - .04f, z),
                1 => new Vector3(side * (x + .08f), Mathf.Lerp(1.02f, .17f + floor, distal), z),
                2 => new Vector3(side * (x + .17f), shoulder, z),
                _ => new Vector3(side * (x - .28f), crown, z)
            };
        }
    }
}
