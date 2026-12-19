using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One instance of each authored mesh and two shared finishes for the whole field collection.
    // The compact MRD2 layout is written by ArtSource/ArcField/field_shapes.py.
    internal static class FieldMesh
    {
        internal enum Role : byte { Body, Shutter, Cell, Halo, Glass }

        internal readonly struct Section
        {
            internal readonly Role Kind;
            internal readonly Mesh Shape;

            internal Section(Role kind, Mesh shape)
            {
                Kind = kind;
                Shape = shape;
            }
        }

        private static readonly string[] s_partNames = { "Ceramic shell", "Response shutter", "Light cell", "Phase rotor", "Chrono film" };
        private static readonly int[] s_paint =
        {
            0x101419, 0x22272B, 0x333C44, 0x525E69, 0x97A6AE, 0xE6E2DA, 0xF5EFE1, 0xEF6D23, 0xFC963C, 0xFF8124,
            0x69E9ED, 0x459FFE, 0xFFEAC1, 0xFFA534, 0x63D6E4, 0xFFAF4C, 0x8BBFFF, 0xFFCF64, 0xC8C5BE, 0xB3CED9
        };
        private static readonly Dictionary<string, Section[]> s_data = new();
        private static Color32[] s_palette;
        private static Material s_ceramic;
        private static Material s_optical;

        private static Color32[] Palette()
        {
            var palette = new Color32[s_paint.Length];
            var linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (var i = 0; i < palette.Length; i++)
            {
                var rgb = s_paint[i];
                Color c = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                palette[i] = linear ? c.linear : c;
                palette[i].a = (byte)i;
            }
            return palette;
        }

        internal static Material Finish(bool transparent)
        {
            if (s_ceramic == null || s_optical == null)
            {
                var shader = Resources.Load<Shader>("MERIDIAN Field Issue");
                if (shader == null || !shader.isSupported)
                {
                    throw new InvalidDataException("MERIDIAN Field Issue is missing or unsupported.");
                }

                s_ceramic = new Material(shader) { name = "MERIDIAN / ceramic" };
                s_optical = new Material(shader) { name = "MERIDIAN / film", renderQueue = (int)RenderQueue.Transparent };
                s_optical.SetOverrideTag("RenderType", "Transparent");
                s_optical.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                s_optical.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                s_optical.SetFloat("_DepthWrite", 0f);
            }

            return transparent ? s_optical : s_ceramic;
        }

        internal static Section[] Read(string name)
        {
            if (s_data.TryGetValue(name, out var cached) && cached[0].Shape != null)
            {
                return cached;
            }

            var data = Resources.Load<TextAsset>("ArcField/" + name);
            if (data == null)
            {
                throw new InvalidDataException("Missing ArcField/" + name);
            }

            using var stream = new MemoryStream(data.bytes, false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadUInt32() != 0x3244524D)
            {
                throw new InvalidDataException("Unrecognised ARC art file: " + name);
            }

            s_palette ??= Palette();
            var count = reader.ReadByte();
            if (count < 1 || count > 5)
            {
                throw new InvalidDataException("Invalid section count: " + name);
            }

            var sections = new Section[count];
            for (var i = 0; i < count; i++)
            {
                var role = (Role)reader.ReadByte();
                var vertices = reader.ReadInt32();
                var indices = reader.ReadInt32();
                if ((byte)role > (byte)Role.Glass || vertices < 3 || vertices > ushort.MaxValue || indices < 3 || indices % 3 != 0 ||
                    vertices * 10L + indices * 2L > stream.Length - stream.Position)
                {
                    throw new InvalidDataException("Malformed ARC section: " + name);
                }

                var points = new Vector3[vertices];
                var normals = new Vector3[vertices];
                var colors = new Color32[vertices];
                var triangles = new int[indices];
                for (var j = 0; j < vertices; j++)
                {
                    points[j] = new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) * (1f / 32000f);
                    normals[j] = new Vector3(reader.ReadSByte(), reader.ReadSByte(), reader.ReadSByte()) * (1f / 127f);
                    colors[j] = s_palette[reader.ReadByte()];
                }

                for (var j = 0; j < indices; j++)
                {
                    triangles[j] = reader.ReadUInt16();
                }

                var mesh = new Mesh
                {
                    name = name + " / " + s_partNames[(int)role],
                    vertices = points,
                    normals = normals,
                    colors32 = colors,
                    triangles = triangles
                };
                if (role == Role.Halo)
                {
                    var bounds = mesh.bounds;
                    bounds.Expand(0.02f);
                    mesh.bounds = bounds;
                }
                mesh.UploadMeshData(true);
                sections[i] = new Section(role, mesh);
            }

            return s_data[name] = sections;
        }

        internal static Transform Child(Transform host, string label)
        {
            var child = new GameObject(label) { layer = host.gameObject.layer }.transform;
            child.SetParent(host, false);
            return child;
        }

        internal static MeshRenderer Draw(Transform host, Section section, MaterialPropertyBlock ink)
        {
            var part = Child(host, s_partNames[(int)section.Kind]);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = section.Shape;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Finish(section.Kind == Role.Glass);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.SetPropertyBlock(ink);
            return renderer;
        }
    }
}
