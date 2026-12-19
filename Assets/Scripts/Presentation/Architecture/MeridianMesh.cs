using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One procedural batch per rigid body, including insets, chamfers, emissive strips and lettering.
    // The tags keep the shading contract independent of the number of outfit pieces in the room.
    internal enum Surface { Shell, Luminous, Deck, Skyline, Interlock }

    internal static class MeridianPalette
    {
        internal static readonly Color32 Ivory = Pigment(0xe6e2da);
        internal static readonly Color32 Pearl = Pigment(0xfff8e8);
        internal static readonly Color32 Zinc = Pigment(0xa6b1b2);
        internal static readonly Color32 Alloy = Pigment(0x697881);
        internal static readonly Color32 Iron = Pigment(0x39464d);
        internal static readonly Color32 Graphite = Pigment(0x202528);
        internal static readonly Color32 Ink = Pigment(0x111b22);
        internal static readonly Color32 Cyan = Pigment(0x69e9ed);
        internal static readonly Color32 Amber = Pigment(0xff792b);
        internal static readonly Color32 Hot = Pigment(0xffce73);
        internal static readonly Color32 Plum = Pigment(0x897ece);

        internal static Color32 Pigment(int rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }

    internal sealed class MeridianMesh
    {
        private readonly List<Vector3> _points = new(2048);
        private readonly List<Vector3> _normals = new(2048);
        private readonly List<Color32> _colors = new(2048);
        private readonly List<Vector2> _modes = new(2048);
        private readonly List<int> _indices = new(3072);
        private readonly Vector3[] _ring = new Vector3[32];

        internal int TriangleCount => _indices.Count / 3;

        internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color, Surface mode = Surface.Shell, float power = 1f)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            var index = _points.Count;
            Point(a, n, color, mode, power);
            Point(b, n, color, mode, power);
            Point(c, n, color, mode, power);
            Point(d, n, color, mode, power);
            _indices.Add(index);
            _indices.Add(index + 1);
            _indices.Add(index + 2);
            _indices.Add(index);
            _indices.Add(index + 2);
            _indices.Add(index + 3);
        }

        private void Point(Vector3 p, Vector3 n, Color32 color, Surface mode, float power)
        {
            _points.Add(p);
            _normals.Add(n);
            _colors.Add(color);
            _modes.Add(new Vector2((float)mode, power));
        }

        // Emits a panel with front normal Cross(up, right), i.e. toward the entrance for XY panels.
        internal void Panel(Vector3 center, Vector3 right, Vector3 up, Color32 tint, Surface mode = Surface.Shell, float power = 1f)
        {
            var x = right * .5f;
            var y = up * .5f;
            Quad(center - x - y, center - x + y, center + x + y, center + x - y, tint, mode, power);
        }

        internal void Box(Vector3 center, Vector3 size, Color32 color, Surface mode = Surface.Shell, float power = 1f, Quaternion rotation = default)
        {
            if (size.x <= 0f || size.y <= 0f || size.z <= 0f) return;
            if (rotation == default) rotation = Quaternion.identity;
            var x = rotation * new Vector3(size.x, 0, 0);
            var y = rotation * new Vector3(0, size.y, 0);
            var z = rotation * new Vector3(0, 0, size.z);
            Panel(center - z * .5f, x, y, color, mode, power);
            Panel(center + z * .5f, -x, y, color, mode, power);
            Panel(center + x * .5f, z, y, color, mode, power);
            Panel(center - x * .5f, -z, y, color, mode, power);
            Panel(center + y * .5f, x, z, color, mode, power);
            Panel(center - y * .5f, x, -z, color, mode, power);
        }

        internal void Beam(Vector3 a, Vector3 b, float width, float height, Color32 color, Surface mode = Surface.Shell, float power = 1f)
        {
            var delta = b - a;
            if (delta.sqrMagnitude < .000001f) return;
            var up = Mathf.Abs(delta.normalized.y) > .999f ? Vector3.forward : Vector3.up;
            Box((a + b) * .5f, new Vector3(width, height, delta.magnitude), color, mode, power, Quaternion.LookRotation(delta, up));
        }

        internal void Shell(Vector3 center, Vector3 size, float cut, Color32 color, float bevel = .045f, Quaternion rotation = default)
        {
            if (rotation == default) rotation = Quaternion.identity;
            cut = Mathf.Min(Mathf.Min(size.x, size.z) * .46f, cut);
            bevel = Mathf.Min(bevel, Mathf.Min(size.y * .28f, cut * .55f));
            var h = size.y * .5f;
            Section(0, -h, bevel);
            Section(8, -h + bevel, 0);
            Section(16, h - bevel, 0);
            Section(24, h, bevel);
            for (var layer = 0; layer < 24; layer += 8)
            {
                for (var i = 0; i < 8; i++)
                {
                    var j = (i + 1) & 7;
                    Quad(_ring[layer + i], _ring[layer + i + 8], _ring[layer + j + 8], _ring[layer + j], color);
                }
            }

            // The ring winds clockwise from above. Draw the lid in reverse and the underside forward.
            for (var i = 1; i < 7; i++)
            {
                var j = i + 1;
                Triangle(_ring[0], _ring[i], _ring[j], color);
                Triangle(_ring[24], _ring[24 + j], _ring[24 + i], color);
            }

            void Section(int start, float y, float inset)
            {
                var x = size.x * .5f - inset;
                var z = size.z * .5f - inset;
                var s = cut - inset * .55f;
                _ring[start++] = center + rotation * new Vector3(-x + s, y, -z);
                _ring[start++] = center + rotation * new Vector3(x - s, y, -z);
                _ring[start++] = center + rotation * new Vector3(x, y, -z + s);
                _ring[start++] = center + rotation * new Vector3(x, y, z - s);
                _ring[start++] = center + rotation * new Vector3(x - s, y, z);
                _ring[start++] = center + rotation * new Vector3(-x + s, y, z);
                _ring[start++] = center + rotation * new Vector3(-x, y, z - s);
                _ring[start] = center + rotation * new Vector3(-x, y, -z + s);
            }
        }

        internal void Triangle(Vector3 a, Vector3 b, Vector3 c, Color32 color)
        {
            var normal = Vector3.Cross(b-a,c-a).normalized;
            var index = _points.Count;
            Point(a, normal, color, Surface.Shell, 1f);
            Point(b, normal, color, Surface.Shell, 1f);
            Point(c, normal, color, Surface.Shell, 1f);
            _indices.Add(index);
            _indices.Add(index + 1);
            _indices.Add(index + 2);
        }

        internal void Arc(Vector3 center, float radius, float width, float depth, float from, float to, Color32 color, Quaternion rotation, Surface mode = Surface.Shell, float power = 1f)
        {
            var z = rotation * Vector3.forward * (depth*.5f);
            var count = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(to - from) / 6f));
            Vector3 Direction(int i)
            {
                var a = Mathf.Lerp(from, to, i / (float)count) * Mathf.Deg2Rad;
                return rotation * new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
            }
            var prev = Direction(0);
            for (var i = 1; i <= count; i++)
            {
                var next = Direction(i);
                var a = center + prev * radius;
                var b = center + next * radius;
                var c = center + next * (radius - width);
                var d = center + prev * (radius - width);
                Quad(a-z,b-z,c-z,d-z,color,mode,power);
                Quad(a+z,d+z,c+z,b+z,color,mode,power);
                Quad(a-z,a+z,b+z,b-z,color,mode,power);
                Quad(d-z,c-z,c+z,d+z,color,mode,power);
                if (i == 1) Quad(a-z,d-z,d+z,a+z,color,mode,power);
                if (i == count) Quad(b-z,b+z,c+z,c-z,color,mode,power);
                prev = next;
            }
        }

        internal MeshRenderer Bake(Transform parent, string label, Material material, Vector3 origin = default)
        {
            var target = new GameObject(label);
            target.transform.SetParent(parent, false);
            target.transform.localPosition = origin;
            var mesh = new Mesh { name = label, indexFormat = _points.Count > 65534 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(_points);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _modes);
            mesh.SetTriangles(_indices, 0);
            mesh.UploadMeshData(true);
            target.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = target.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            target.AddComponent<MeridianGeometryOwner>().Mesh = mesh;
            return r;
        }
    }
}
