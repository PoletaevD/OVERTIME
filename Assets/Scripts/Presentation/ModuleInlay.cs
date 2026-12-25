using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // One die per protocol. The 3D enamel and its flat print on the comparison slip share the same paths.
    internal sealed class ModuleInlay
    {
        private enum Ink { Gasket, Graphite, Steel, Ivory, Grade, Pigment, Lamp }

        private readonly struct Face
        {
            internal readonly Vector2[] Path;
            internal readonly Ink Finish;
            internal readonly float Depth;

            internal Face(Vector2[] path, Ink finish, float depth)
            {
                Path = path;
                Finish = finish;
                Depth = depth;
            }
        }

        private static readonly ModuleInlay[] s_dies = new ModuleInlay[System.Enum.GetValues(typeof(WeaponModifier)).Length];
        private readonly List<Face> _faces = new(18);
        private readonly WeaponModifier _kind;
        private Mesh _mesh;

        internal Color Accent { get; }
        internal string Title { get; }
        internal Mesh Relief => _mesh != null ? _mesh : _mesh = Stamp();

        internal static ModuleInlay For(WeaponModifier kind) => s_dies[(int)kind] ??= new ModuleInlay(kind);

        internal static Color Grade(WeaponRarity rarity) => rarity switch
        {
            WeaponRarity.Legendary => new Color32(255, 212, 126, 255),
            WeaponRarity.Epic => new Color32(205, 169, 255, 255),
            WeaponRarity.Rare => new Color32(133, 195, 249, 255),
            WeaponRarity.Uncommon => new Color32(128, 225, 190, 255),
            _ => new Color32(173, 187, 190, 255)
        };

        private ModuleInlay(WeaponModifier kind)
        {
            _kind = kind;
            Title = WeaponModCatalog.Name(kind);
            Accent = kind switch
            {
                WeaponModifier.BurstModule => new Color32(255, 208, 112, 255),
                WeaponModifier.SlugConversion => new Color32(255, 182, 104, 255),
                WeaponModifier.Splitter => new Color32(194, 162, 255, 255),
                WeaponModifier.ExplosiveCore => new Color32(255, 123, 58, 255),
                WeaponModifier.RicochetChamber => new Color32(148, 231, 184, 255),
                WeaponModifier.CryoPayload => new Color32(112, 218, 255, 255),
                WeaponModifier.FanOutput => new Color32(255, 207, 135, 255),
                WeaponModifier.GyroscopicStabilizer => new Color32(113, 236, 232, 255),
                WeaponModifier.PhaseAccelerator => new Color32(185, 157, 255, 255),
                WeaponModifier.OverloadCell => new Color32(255, 146, 84, 255),
                WeaponModifier.ReflexSight => new Color32(105, 242, 249, 255),
                WeaponModifier.PrismSight => new Color32(255, 203, 108, 255),
                WeaponModifier.ScopeSight => new Color32(190, 219, 255, 255),
                WeaponModifier.VaneSight => new Color32(147, 255, 215, 255),
                WeaponModifier.OrbitSight => new Color32(255, 156, 74, 255),
                WeaponModifier.IndexSight => new Color32(143, 193, 255, 255),
                WeaponModifier.Detonation => new Color32(255, 141, 65, 255),
                WeaponModifier.Kickback => new Color32(116, 225, 228, 255),
                WeaponModifier.MagneticRounds => new Color32(179, 143, 252, 255),
                _ => WeaponModCatalog.Color(WeaponModCatalog.Payload(kind))
            };

            var rim = Outline(kind);
            _faces.Add(new Face(rim, Ink.Gasket, 18f));
            _faces.Add(new Face(Scaled(rim, 0.96f), Ink.Grade, 20f));
            _faces.Add(new Face(Scaled(rim, 0.90f), Ink.Ivory, 22f));
            _faces.Add(new Face(Scaled(rim, 0.81f), Ink.Steel, 23f));
            _faces.Add(new Face(Scaled(rim, 0.77f), Ink.Graphite, 24f));
            // An asymmetric index makes orientation legible without printing more tiny text.
            Stroke(-9f, -23f, 9f, -23f, 3f, Ink.Pigment);
            Mark(kind);
        }

        private static Vector2[] Outline(WeaponModifier kind)
        {
            return kind switch
            {
                WeaponModifier.ReflexSight => new Vector2[] { new(-46, -27), new(-38, -36), new(38, -36), new(46, -27), new(39, 20), new(27, 35), new(-27, 35), new(-39, 20) },
                WeaponModifier.PrismSight => Polygon(8, 41f, 42f, 22.5f),
                WeaponModifier.ScopeSight => Polygon(16, 41f, 41f, 11.25f),
                WeaponModifier.VaneSight => new Vector2[] { new(-49, 28), new(-25, -36), new(25, -36), new(49, 28), new(43, 35), new(-43, 35) },
                WeaponModifier.OrbitSight => Polygon(24, 42f, 42f, 0f),
                WeaponModifier.IndexSight => new Vector2[] { new(-37,-31), new(-31,-39), new(31,-39), new(37,-31), new(37,31), new(31,39), new(-31,39), new(-37,31) },
                WeaponModifier.ThermicRounds => Polygon(6, 43f, 42f, 30f),
                WeaponModifier.StasisRounds => Polygon(8, 41f, 41f, 0f),
                WeaponModifier.ArcRounds => Polygon(6, 48f, 39f, 0f),
                WeaponModifier.PhaseRounds => new Vector2[] { new(-46, -28), new(-27, -39), new(29, -39), new(46, -12), new(46, 28), new(27, 39), new(-29, 39), new(-46, 12) },
                WeaponModifier.EchoRounds => Polygon(16, 45f, 37f, 11.25f),
                WeaponModifier.CryoPayload => Polygon(6, 43f, 39f, 0f),
                WeaponModifier.Detonation => Polygon(8, 41f, 41f, 0f),
                WeaponModifier.Kickback => Polygon(4, 45f, 38f, 0f),
                WeaponModifier.MagneticRounds => Polygon(6, 43f, 39f, 30f),
                WeaponModifier.ExplosiveCore => Polygon(8, 41f, 41f, 22.5f),
                WeaponModifier.GyroscopicStabilizer => Polygon(16, 39f, 39f, 11.25f),
                WeaponModifier.SlugConversion => Polygon(6, 47f, 35f, 0f),
                WeaponModifier.FanOutput => new Vector2[] { new(-48, -12), new(-25, -34), new(22, -34), new(44, -15), new(44, 18), new(24, 34), new(-25, 34), new(-48, 12) },
                WeaponModifier.OverloadCell => new Vector2[] { new(-38, -20), new(-20, -40), new(21, -40), new(38, -23), new(38, 21), new(23, 40), new(-20, 40), new(-38, 22) },
                WeaponModifier.Splitter => new Vector2[] { new(-46, -17), new(-12, -36), new(31, -36), new(45, -19), new(45, 19), new(31, 36), new(-12, 36), new(-46, 17) },
                WeaponModifier.RicochetChamber => new Vector2[] { new(-44, 0), new(-20, -35), new(20, -35), new(44, 0), new(30, 35), new(-30, 35) },
                WeaponModifier.PhaseAccelerator => new Vector2[] { new(-44, -33), new(20, -33), new(48, 0), new(20, 33), new(-44, 33) },
                _ => new Vector2[] { new(-48, -28), new(-41, -33), new(20, -33), new(48, 28), new(41, 33), new(-20, 33) }
            };
        }

        private void Mark(WeaponModifier kind)
        {
            switch (kind)
            {
                case WeaponModifier.MagneticRounds:
                    Stroke(-21f, 17f, -21f, -8f, 5f, Ink.Pigment);
                    Stroke(-21f, -8f, -12f, -20f, 5f, Ink.Pigment);
                    Stroke(-12f, -20f, 12f, -20f, 5f, Ink.Pigment);
                    Stroke(12f, -20f, 21f, -8f, 5f, Ink.Pigment);
                    Stroke(21f, -8f, 21f, 17f, 5f, Ink.Pigment);
                    Stroke(0f, 15f, 0f, 3f, 4f, Ink.Pigment);
                    break;
                case WeaponModifier.Detonation:
                    for (var index = 0; index < 8; index++)
                    {
                        var angle = index * Mathf.PI * .25f;
                        var x = Mathf.Cos(angle);
                        var y = Mathf.Sin(angle);
                        Stroke(x * 9f, y * 9f, x * 24f, y * 24f, 4f, Ink.Pigment);
                    }
                    break;
                case WeaponModifier.Kickback:
                    Stroke(-3f, 16f, -23f, 0f, 4f, Ink.Pigment);
                    Stroke(-23f, 0f, -3f, -16f, 4f, Ink.Pigment);
                    Stroke(3f, 16f, 23f, 0f, 4f, Ink.Pigment);
                    Stroke(23f, 0f, 3f, -16f, 4f, Ink.Pigment);
                    break;
                case WeaponModifier.ReflexSight:
                    foreach (var side in new[] { -1, 1 })
                    {
                        Stroke(side * 10, 14, side * 17, 7, 4);
                        Stroke(side * 17, 7, side * 17, -7, 4);
                        Stroke(side * 17, -7, side * 10, -14, 4);
                    }
                    _faces.Add(new Face(Polygon(8, 5, 5, 0), Ink.Lamp, 26f));
                    break;
                case WeaponModifier.PrismSight:
                    Stroke(-21, 0, -13, 0, 4, Ink.Pigment);
                    Stroke(13, 0, 21, 0, 4, Ink.Pigment);
                    Stroke(-12, -6, 1, 7, 5);
                    Stroke(12, -6, -1, 7, 5);
                    Stroke(0, -7, 0, -15, 5);
                    break;
                case WeaponModifier.VaneSight:
                    foreach (var side in new[] { -1, 1 })
                    {
                        Stroke(side * 20, 10, side * 8, -2, 4);
                        Stroke(side * 8, -2, side * 8, -9, 4, Ink.Pigment);
                    }
                    _faces.Add(new Face(Polygon(8, 3, 3, 0), Ink.Lamp, 26f));
                    break;
                case WeaponModifier.OrbitSight:
                    for (var k = 0; k < 16; k++)
                    {
                        if (k % 8 == 0) continue;
                        var angle = k * Mathf.PI / 8;
                        Stroke(new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * 16,
                            new Vector2(Mathf.Sin(angle + Mathf.PI / 8), Mathf.Cos(angle + Mathf.PI / 8)) * 16, 4);
                    }
                    _faces.Add(new Face(Polygon(8, 4, 4, 0), Ink.Lamp, 26f));
                    break;
                case WeaponModifier.IndexSight:
                    foreach (var side in new[] { -1, 1 })
                    {
                        Stroke(side * 15, -12, side * 15, 12, 4);
                        Stroke(side * 15, 12, side * 8, 12, 4);
                        Stroke(side * 15, -12, side * 8, -12, 4);
                    }
                    Stroke(0, -6, 0, 6, 3, Ink.Pigment);
                    break;
                case WeaponModifier.ScopeSight:
                    _faces.Add(new Face(Polygon(16, 17, 17, 0), Ink.Pigment, 25f));
                    _faces.Add(new Face(Polygon(16, 12, 12, 0), Ink.Graphite, 25.5f));
                    for (var i = 0; i < 4; i++)
                    {
                        var arm = new Vector2(Mathf.Sin(i * Mathf.PI / 2), Mathf.Cos(i * Mathf.PI / 2));
                        Stroke(arm * 7f, arm * 21f, 4);
                    }
                    break;
                case WeaponModifier.ThermicRounds:
                    for (var i = -1; i <= 1; i++)
                    {
                        var start = i * 12;
                        Stroke(start - 2, -15, start + 2, -4, 5);
                        Stroke(start + 2, -4, start - 2, 6, 5);
                        Stroke(start - 2, 6, start + 2, 16, 5);
                    }
                    break;
                case WeaponModifier.StasisRounds:
                    Stroke(-16, 15, 16, 15, 4);
                    Stroke(-16, -15, 16, -15, 4);
                    Stroke(-13, 13, 13, -13, 5);
                    Stroke(-13, -13, 13, 13, 5);
                    break;
                case WeaponModifier.ArcRounds:
                    Stroke(-17, -5, -1, 10, 4);
                    Stroke(0, 10, 17, -5, 4);
                    Stroke(-21, -11, -21, 1, 6);
                    Stroke(21, -11, 21, 1, 6);
                    Stroke(-4, 11, 4, 11, 7, Ink.Pigment);
                    break;
                case WeaponModifier.PhaseRounds:
                    Stroke(-8, -15, -8, 15, 5, Ink.Pigment);
                    Stroke(0, -15, 0, 15, 5, Ink.Pigment);
                    Stroke(-20, 0, 20, 0, 5);
                    Stroke(10, -11, 21, 1, 5);
                    Stroke(10, 11, 21, -1, 5);
                    break;
                case WeaponModifier.EchoRounds:
                    foreach (var side in new[] { -1, 1 })
                    {
                        Stroke(side * 11, 15, side * 21, 0, 5, Ink.Pigment);
                        Stroke(side * 21, 0, side * 11, -15, 5, Ink.Pigment);
                        Stroke(side * 4, 9, side * 10, 0, 4);
                        Stroke(side * 10, 0, side * 4, -9, 4);
                    }
                    break;
                case WeaponModifier.BurstModule:
                    for (var i = -1; i <= 1; i++)
                    {
                        Stroke(i * 12 - 6, -13, i * 12 + 6, 13, 6, i == 0 ? Ink.Lamp : Ink.Pigment);
                    }
                    break;
                case WeaponModifier.SlugConversion:
                    _faces.Add(new Face(Polygon(6, 21, 14, 0), Ink.Pigment, 25f));
                    Stroke(-9, 0, 9, 0, 6, Ink.Lamp);
                    break;
                case WeaponModifier.Splitter:
                    Stroke(-21, 0, -6, 0, 6);
                    Stroke(-6, 0, 12, 14, 5);
                    Stroke(-6, 0, 12, -14, 5);
                    Stroke(11, 14, 22, 14, 5);
                    Stroke(11, -14, 22, -14, 5);
                    break;
                case WeaponModifier.ExplosiveCore:
                    _faces.Add(new Face(Polygon(8, 20, 20, 22.5f), Ink.Pigment, 25f));
                    _faces.Add(new Face(Polygon(8, 14, 14, 22.5f), Ink.Gasket, 25.5f));
                    _faces.Add(new Face(Polygon(4, 9, 9, 0), Ink.Lamp, 26f));
                    break;
                case WeaponModifier.RicochetChamber:
                    Stroke(-21, 12, 0, -10, 5);
                    Stroke(0, -10, 18, 12, 5);
                    Stroke(6, 12, 21, 12, 5);
                    Stroke(18, -1, 18, 14, 5);
                    Stroke(-10, -16, 10, -16, 3, Ink.Pigment);
                    break;
                case WeaponModifier.CryoPayload:
                    for (var i = 0; i < 3; i++)
                    {
                        var arm = new Vector2(Mathf.Sin(i * Mathf.PI / 3), Mathf.Cos(i * Mathf.PI / 3)) * 18f;
                        Stroke(-arm.x, -arm.y, arm.x, arm.y, 4);
                        foreach (var sign in new[] { -1, 1 })
                        {
                            var tip = arm * sign;
                            var cross = new Vector2(-tip.y, tip.x) * 0.31f;
                            Stroke(tip * 0.55f, tip * 0.86f + cross, 2.4f);
                            Stroke(tip * 0.55f, tip * 0.86f - cross, 2.4f);
                        }
                    }
                    break;
                case WeaponModifier.FanOutput:
                    Stroke(-18, 0, 17, -15, 5, Ink.Pigment);
                    Stroke(-18, 0, 23, 0, 5);
                    Stroke(-18, 0, 17, 15, 5, Ink.Pigment);
                    break;
                case WeaponModifier.GyroscopicStabilizer:
                    _faces.Add(new Face(Polygon(16, 18, 18, 0), Ink.Pigment, 25f));
                    _faces.Add(new Face(Polygon(16, 13, 13, 0), Ink.Graphite, 25.5f));
                    Stroke(-23, 0, 23, 0, 4);
                    Stroke(0, -7, 0, 7, 4);
                    break;
                case WeaponModifier.PhaseAccelerator:
                    for (var i = -1; i <= 1; i += 2)
                    {
                        Stroke(i * 8 - 7, -13, i * 8 + 5, 1, 6, i < 0 ? Ink.Pigment : Ink.Lamp);
                        Stroke(i * 8 + 5, -1, i * 8 - 7, 13, 6, i < 0 ? Ink.Pigment : Ink.Lamp);
                    }
                    break;
                case WeaponModifier.OverloadCell:
                    Stroke(5, 18, -10, -1, 7);
                    Stroke(-12, 0, 12, 0, 6);
                    Stroke(10, 1, -5, -18, 7);
                    break;
            }
        }

        private void Stroke(float ax, float ay, float bx, float by, float width, Ink ink = Ink.Lamp)
        {
            Stroke(new Vector2(ax, ay), new Vector2(bx, by), width, ink);
        }

        private void Stroke(Vector2 a, Vector2 b, float width, Ink ink = Ink.Lamp)
        {
            var edge = Vector2.Perpendicular(b - a).normalized * (0.5f * width);
            _faces.Add(new Face(new[] { a - edge, b - edge, b + edge, a + edge }, ink, ink == Ink.Pigment ? 25.2f : 26f));
        }

        private static Vector2[] Polygon(int count, float width, float height, float offset)
        {
            var path = new Vector2[count];
            for (var i = 0; i < count; i++)
            {
                var angle = (offset + 360f * i / count) * Mathf.Deg2Rad;
                path[i] = new Vector2(width * Mathf.Cos(angle), height * Mathf.Sin(angle));
            }
            return path;
        }

        private static Vector2[] Scaled(Vector2[] source, float scale)
        {
            var path = new Vector2[source.Length];
            for (var i = 0; i < source.Length; i++)
            {
                path[i] = source[i] * scale;
            }
            return path;
        }

        private Color Paint(Ink finish, Color grade) => finish switch
        {
            Ink.Gasket => new Color32(22, 27, 31, 255),
            Ink.Graphite => new Color32(34, 41, 46, 255),
            Ink.Steel => new Color32(87, 100, 109, 255),
            Ink.Ivory => new Color32(230, 226, 218, 255),
            Ink.Grade => grade,
            Ink.Pigment => Accent * 0.79f,
            _ => Accent
        };

        internal void Print(VertexHelper output, Rect rect, Color grade)
        {
            var scale = Mathf.Min(rect.width, rect.height) * 0.01f;
            foreach (var face in _faces)
            {
                var color = Paint(face.Finish, grade);
                color.a = 1f;
                var start = output.currentVertCount;
                foreach (var p in face.Path)
                {
                    output.AddVert(rect.center + scale * p, color, Vector2.zero);
                }
                for (var i = 2; i < face.Path.Length; i++)
                {
                    output.AddTriangle(start, start + i, start + i - 1);
                }
            }
        }

        private Mesh Stamp()
        {
            // x/y are the printed design. Tilt only the face toward the viewer; keep the backing flush.
            static Vector3 Emboss(Vector2 p, float depth) => new Vector3(
                depth < 0f ? -depth : p.x * 0.23f + p.y * 0.24f - depth, p.y, -p.x) * 0.01f;
            var vertices = new List<Vector3>(400);
            var triangles = new List<int>(600);
            var colors = new List<Color32>(400);
            var previous = -18f;
            foreach (var face in _faces)
            {
                var start = vertices.Count;
                var path = face.Path;
                var paint = Paint(face.Finish, Color.white);
                if (QualitySettings.activeColorSpace == ColorSpace.Linear)
                {
                    paint = paint.linear;
                }
                // Alpha is a surface code in 3D. Share one shader and mesh among every copy of a die.
                paint.a = face.Finish == Ink.Grade ? 0.5f : face.Finish == Ink.Lamp ? 1f : 0f;
                foreach (var p in path)
                {
                    vertices.Add(Emboss(p, face.Depth));
                    colors.Add(paint);
                }
                for (var i = 2; i < path.Length; i++)
                {
                    triangles.Add(start);
                    triangles.Add(start + i);
                    triangles.Add(start + i - 1);
                }

                for (var i = 0; i < path.Length; i++)
                {
                    var a = path[i];
                    var b = path[(i + 1) % path.Length];
                    var offset = vertices.Count;
                    vertices.Add(Emboss(a, previous));
                    vertices.Add(Emboss(a, face.Depth));
                    vertices.Add(Emboss(b, face.Depth));
                    vertices.Add(Emboss(b, previous));
                    for (var corner = 0; corner < 4; corner++)
                    {
                        colors.Add(paint);
                    }
                    triangles.Add(offset);
                    triangles.Add(offset + 1);
                    triangles.Add(offset + 2);
                    triangles.Add(offset);
                    triangles.Add(offset + 2);
                    triangles.Add(offset + 3);
                }
                previous = Mathf.Min(24f, face.Depth);
            }

            var mesh = new Mesh { name = "MERIDIAN / " + _kind };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
