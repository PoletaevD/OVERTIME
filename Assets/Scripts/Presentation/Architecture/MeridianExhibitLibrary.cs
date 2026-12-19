using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // Palette alpha encodes a finish id. Geometry is shared, never cloned per room or per window.
    internal static class MeridianExhibitLibrary
    {
        private const int Format = 0x3245584D; // MXE2, revision 2 of the exhibit art file.
        private const float Quantum = 1f / 8192f;
        private static readonly int[] s_colors =
        {
            0x161c23, 0x29343a, 0x4f5b60, 0x707c7d, 0x695644, 0xaf895c, 0x867057, 0xc7a77a,
            0xafae9e, 0xe1ded2, 0xece7d8, 0x88877c, 0xced3cd, 0xd7dece, 0xc9b694, 0xb5cbcb,
            0x718983, 0x9e6247, 0x70c8c4, 0x444c4d
        };
        private static readonly Dictionary<string, Part[]> s_models = new(3);
        private static readonly Mesh[] s_digits = new Mesh[10];
        private static Material s_finish;
        private static Color32[] s_paint;

        internal enum Motion : byte { Still, Turn, Witness, Index, Leaf }

        internal readonly struct Part
        {
            internal readonly Mesh Mesh;
            internal readonly Vector3 Origin;
            internal readonly Motion Move;

            internal Part(Mesh mesh, Vector3 origin, Motion move)
            {
                Mesh = mesh;
                Origin = origin;
                Move = move;
            }
        }

        private readonly struct Source
        {
            internal readonly Motion Mode;
            internal readonly Vector3 Origin;
            internal readonly Vector3[] Points;
            internal readonly Vector3[] Normals;
            internal readonly Color32[] Colors;
            internal readonly int[] Indices;

            internal Source(Motion mode, Vector3 origin, int nv, int ni)
            {
                Mode = mode;
                Origin = origin;
                Points = new Vector3[nv];
                Normals = new Vector3[nv];
                Colors = new Color32[nv];
                Indices = new int[ni];
            }
        }

        internal static Material Finish()
        {
            if (s_finish == null)
            {
                var shader = Resources.Load<Shader>("Meridian Exhibit");
                if (shader != null && shader.isSupported)
                {
                    s_finish = new Material(shader) { name = "MERIDIAN / recovered works" };
                }
            }
            return s_finish;
        }

        private static Color32[] Paint()
        {
            var palette = new Color32[s_colors.Length];
            var linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (var i = 0; i < palette.Length; i++)
            {
                var rgb = s_colors[i];
                Color swatch = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                palette[i] = linear ? swatch.linear : swatch;
                palette[i].a = (byte)i;
            }
            return palette;
        }

        internal static Part[] Read(string title)
        {
            if (s_models.TryGetValue(title, out var cached) && (cached == null || cached[0].Mesh != null))
            {
                return cached;
            }

            var file = Resources.Load<TextAsset>("MeridianObjects/" + title);
            if (file == null)
            {
                return s_models[title] = null;
            }

            try
            {
                return s_models[title] = Decode(file, title);
            }
            catch (System.Exception failure) when (failure is IOException or InvalidDataException)
            {
                Debug.LogWarning("MERIDIAN exhibit '" + title + "' skipped: " + failure.Message);
                return s_models[title] = null;
            }
        }

        private static Part[] Decode(TextAsset file, string title)
        {
            using var input = new MemoryStream(file.bytes, false);
            using var read = new BinaryReader(input);
            if (read.ReadUInt32() != Format)
            {
                throw new InvalidDataException("Unrecognised exhibit format.");
            }
            var count = read.ReadByte();
            if (count == 0 || count > 5)
            {
                throw new InvalidDataException("Invalid exhibit section count.");
            }
            var sources = new Source[count];
            var roleMask = 0;
            var triangles = 0;
            s_paint ??= Paint();
            for (var i = 0; i < count; i++)
            {
                var role = read.ReadByte();
                var pivot = new Vector3(read.ReadInt16(), read.ReadInt16(), read.ReadInt16()) * Quantum;
                var nv = read.ReadInt32();
                var ni = read.ReadInt32();
                if (role > (byte)Motion.Leaf || (roleMask & (1 << role)) != 0 ||
                    nv < 3 || nv > ushort.MaxValue || ni < 3 || ni % 3 != 0 ||
                    ni > 60000 || nv * 10L + ni * 2L > input.Length - input.Position)
                {
                    throw new InvalidDataException("Invalid exhibit section.");
                }
                roleMask |= 1 << role;
                triangles += ni / 3;
                var src = sources[i] = new Source((Motion)role, pivot, nv, ni);
                for (var j = 0; j < nv; j++)
                {
                    var p = new Vector3(read.ReadInt16(), read.ReadInt16(), read.ReadInt16()) * Quantum;
                    var n = new Vector3(read.ReadSByte(), read.ReadSByte(), read.ReadSByte());
                    var slot = read.ReadByte();
                    var whole = p + pivot;
                    if (slot >= s_paint.Length || Mathf.Abs(whole.x) > 1.62f ||
                        Mathf.Abs(whole.y) > 2.40f || Mathf.Abs(whole.z) > 1.31f ||
                        n.sqrMagnitude < 90f * 90f || n.sqrMagnitude > 140f * 140f)
                    {
                        throw new InvalidDataException("Exhibit outside paint or window bounds.");
                    }
                    src.Points[j] = p;
                    src.Normals[j] = n.normalized;
                    src.Colors[j] = s_paint[slot];
                }
                for (var j = 0; j < ni; j++)
                {
                    var index = read.ReadUInt16();
                    if (index >= nv)
                    {
                        throw new InvalidDataException("Exhibit index outside its layer.");
                    }
                    src.Indices[j] = index;
                }
            }
            if (input.Position != input.Length || (roleMask & 1) == 0 || triangles > 20000)
            {
                throw new InvalidDataException("Unexpected exhibit data.");
            }

            var parts = new Part[count];
            for (var i = 0; i < count; i++)
            {
                var src = sources[i];
                parts[i] = new Part(CreateMesh(title + " / " + src.Mode, src.Points, src.Normals, src.Colors, src.Indices),
                    src.Origin, src.Mode);
            }
            return parts;
        }

        private static Mesh CreateMesh(string name, Vector3[] vertices, Vector3[] normals, Color32[] paint, int[] indices)
        {
            var mesh = new Mesh { name = name, vertices = vertices, normals = normals, colors32 = paint, triangles = indices };
            mesh.UploadMeshData(true);
            return mesh;
        }

        internal static Mesh Digit(int number)
        {
            if (s_digits[number] != null)
            {
                return s_digits[number];
            }

            s_paint ??= Paint();
            const float b = .04f;
            const float z = -.351f; // Just ahead of the physical split flap, never through its hinge.
            var vertices = new List<Vector3>(44);
            var normals = new List<Vector3>(44);
            var paint = new List<Color32>(44);
            var indices = new List<int>(108);
            int[] pattern = { 0x3f, 0x06, 0x5b, 0x4f, 0x66, 0x6d, 0x7d, 0x07, 0x7f, 0x6f };
            Vector2[] tracks = { new(0f,.33f), new(.225f,.195f), new(.225f,-.195f), new(0f,-.33f),
                                  new(-.225f,-.195f), new(-.225f,.195f), new(0f,0f) };
            for (var i = 0; i < tracks.Length; i++)
            {
                if ((pattern[number] & (1 << i)) == 0)
                {
                    continue;
                }

                var upright = i is 1 or 2 or 4 or 5;
                var r = upright ? .112f : .158f;
                var origin = tracks[i];
                var first = vertices.Count;
                Vector2[] cut = { new(-r-b,0), new(-r,-b), new(r,-b), new(r+b,0), new(r,b), new(-r,b) };
                foreach (var p in cut)
                {
                    var f = origin + (upright ? new Vector2(p.y, -p.x) : p);
                    // Translate the lower stamped flaps away from the y=.34 mechanical division.
                    if (i == 6)
                    {
                        f.y += .027f;
                    }
                    vertices.Add(new Vector3(f.x, f.y + .34f, z));
                    normals.Add(Vector3.back);
                    paint.Add(s_paint[12]);
                }
                for (var j = 2; j < cut.Length; j++)
                {
                    indices.Add(first);
                    indices.Add(first + j);
                    indices.Add(first + j - 1);
                }
            }
            return s_digits[number] = CreateMesh("Register " + number, vertices.ToArray(), normals.ToArray(), paint.ToArray(), indices.ToArray());
        }
    }
}
