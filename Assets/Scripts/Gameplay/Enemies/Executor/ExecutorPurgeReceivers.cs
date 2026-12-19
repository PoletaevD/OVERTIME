using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // Recover actual baked receiver triangles instead of drawing another invisible
    // wall behind the porcelain. Retain physical depth and the panel bevels.
    internal sealed class ExecutorPurgeReceivers
    {
        private const float SurfaceBias = .006f;
        private const float Seam = .022f;
        private const float WallBand = .66f;
        private const float CapBand = .255f;
        private readonly ExecutorArena _arena;
        private readonly List<Triangle> _source = new();
        private readonly List<Vector3> _a = new(9), _b = new(9);

        internal int SourceTriangleCount => _source.Count;

        internal ExecutorPurgeReceivers(ExecutorArena arena)
        {
            _arena = arena;
            var architecture = arena.transform.Find("Architecture");
            var renderers = new List<MeshRenderer>();
            if (architecture != null) architecture.GetComponentsInChildren(false, renderers);
            arena.WallPanels?.AddStationaryHeatCovers(renderers);
            foreach (var renderer in renderers)
            {
                if (!renderer || !renderer.enabled || !renderer.TryGetComponent<MeshFilter>(out var filter)) continue;
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                var transform = arena.Center.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var vertices = mesh.vertices;
                var indices = mesh.triangles;
                for (var i = 0; i < vertices.Length; ++i)
                    vertices[i] = transform.MultiplyPoint3x4(vertices[i]);
                for (var i = 0; i < indices.Length; i += 3)
                {
                    var a = vertices[indices[i]];
                    var b = vertices[indices[i + 1]];
                    var c = vertices[indices[i + 2]];
                    var normal = Vector3.Cross(b - a, c - a).normalized;
                    if (normal != Vector3.zero) _source.Add(new Triangle(a, b, c, normal));
                }
            }
        }

        internal Mesh Create(ExecutorSurface surface, int facet)
        {
            var wall = surface == ExecutorSurface.Wall;
            var ceiling = surface == ExecutorSurface.Ceiling;
            var bearing = _arena.Angle(facet);
            var outward = wall ? new Vector3(Mathf.Sin(bearing), 0f, Mathf.Cos(bearing)) :
                ceiling ? Vector3.up : Vector3.down;
            var tangent = wall ? Vector3.Cross(Vector3.up, outward) : Vector3.right;
            var extent = wall ? _arena.Radius : ceiling ? _arena.Height : 0f;
            var tan = Mathf.Tan(Mathf.PI / ExecutorArena.Sides);
            var vertices = new List<Vector3>(wall ? 512 : 4096);
            var uv = new List<Vector2>(vertices.Capacity);
            var indices = new List<int>(vertices.Capacity);
            foreach (var triangle in _source)
            {
                // No reverse/back face tint: in particular don't paint the outside
                // of an oblique neighboring sector or the vertical wall from a cap.
                var facing = Vector3.Dot(triangle.Normal, -outward);
                if (facing < (wall ? -.001f : .17f)) continue;

                var low = extent - (wall ? WallBand : CapBand);
                if (Outside(triangle, outward, low) || Outside(triangle, -outward, -extent - .025f)) continue;
                _a.Clear(); _b.Clear();
                _a.Add(triangle.A); _a.Add(triangle.B); _a.Add(triangle.C);
                var polygon = _a; var other = _b;

                Clip(ref polygon, ref other, outward, low);
                Clip(ref polygon, ref other, -outward, -extent - .025f);
                // Wedge edges meet the actual adjacent wall at its seam. Don't use
                // fixed-width lateral bounds in front of protruding wall ornaments.
                if (wall)
                {
                    Clip(ref polygon, ref other, outward * tan - tangent, Seam);
                    Clip(ref polygon, ref other, outward * tan + tangent, Seam);
                    Clip(ref polygon, ref other, Vector3.up, .035f);
                    Clip(ref polygon, ref other, Vector3.down, -_arena.Height + .035f);
                }

                if (polygon.Count < 3) continue;
                var first = vertices.Count;
                // A normal-offset all of 6 mm avoids z-fighting without hiding
                // the texture, occluding a target or showing through scenery.
                var bias = triangle.Normal * SurfaceBias;
                for (var j = 0; j < polygon.Count; ++j)
                {
                    var p = polygon[j];
                    vertices.Add(p + bias);
                    uv.Add(wall ? new Vector2(Vector3.Dot(p, tangent), p.y) : new Vector2(p.x, p.z));
                }
                for (var i = 2; i < polygon.Count; ++i)
                {
                    if (Vector3.Cross(polygon[i - 1] - polygon[0], polygon[i] - polygon[0]).sqrMagnitude < .000000001f)
                        continue;
                    indices.Add(first); indices.Add(first + i - 1); indices.Add(first + i);
                }
            }

            var result = new Mesh { name = wall ? $"EX-01 purge: wall receiver {facet + 1:00}" : $"EX-01 purge: {surface} receivers" };
            if (vertices.Count > 65535) result.indexFormat = IndexFormat.UInt32;
            result.SetVertices(vertices);
            result.SetUVs(0, uv);
            result.SetTriangles(indices, 0);
            return result;
        }

        private static bool Outside(in Triangle t, Vector3 normal, float minimum) =>
            Vector3.Dot(t.A, normal) < minimum && Vector3.Dot(t.B, normal) < minimum &&
            Vector3.Dot(t.C, normal) < minimum;

        private static void Clip(ref List<Vector3> polygon, ref List<Vector3> other, Vector3 normal, float d)
        {
            if (polygon.Count == 0) return;
            other.Clear();
            var previous = polygon[polygon.Count - 1];
            var before = Vector3.Dot(previous, normal) - d;
            foreach (var p in polygon)
            {
                var after = Vector3.Dot(p, normal) - d;
                if ((before >= 0f) != (after >= 0f))
                    other.Add(Vector3.LerpUnclamped(previous, p, before / (before - after)));
                if (after >= 0f) other.Add(p);
                previous = p;
                before = after;
            }
            (polygon, other) = (other, polygon);
        }

        private readonly struct Triangle
        {
            internal readonly Vector3 A, B, C, Normal;
            internal Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal) { A = a; B = b; C = c; Normal = normal; }
        }
    }
}
