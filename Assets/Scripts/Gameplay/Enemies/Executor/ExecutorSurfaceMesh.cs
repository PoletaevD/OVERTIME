using UnityEngine;

namespace Overtime
{
    internal sealed class ExecutorSurfaceMesh
    {
        private const int CapRows = 14;
        private const int WallRows = 12;
        private const int Segments = ExecutorSurfaceField.Segments;
        private readonly Vector3[] _vertices = new Vector3[(2 * (CapRows + 1) + WallRows + 1) * Segments];
        private readonly ExecutorSurfaceField.Sample[] _samples;
        private readonly int[] _triangles = new int[(2 * CapRows + WallRows) * Segments * 6];

        internal ExecutorSurfaceMesh(ExecutorSurfaceField.Geometry geometry)
        {
            _samples = new ExecutorSurfaceField.Sample[_vertices.Length];
            var arena = geometry.Arena;
            var wallInset = ExecutorSurfaceField.WallEffectInset;
            const float floorOffset = .18f;
            const float ceilingOffset = .26f;
            var scale = (arena.Radius - wallInset) / arena.Radius;
            var sector = 0;
            var face = 0;
            FillCap(-1, floorOffset);
            FillCap(1, arena.Height - ceilingOffset);
            for (var row = 0; row <= WallRows; row++)
            {
                var fraction = row / (float)WallRows;
                var height = Mathf.Lerp(floorOffset, arena.Height - ceilingOffset, fraction);
                for (var index = 0; index < Segments; index++)
                {
                    var rim = geometry.Rim[index];
                    _vertices[sector + index] = new Vector3(rim.Flat.x * scale, height, rim.Flat.y * scale);
                    _samples[sector + index] = new ExecutorSurfaceField.Sample(0, default, new Vector2(rim.Wall.x, arena.Height * fraction));
                }
                if (row < WallRows) ConnectRow();
                sector += Segments;
            }

            void FillCap(int surface, float height)
            {
                for (var row = 0; row <= CapRows; row++)
                {
                    var fraction = row / (float)CapRows;
                    for (var index = 0; index < Segments; index++)
                    {
                        var flat = geometry.Rim[index].Flat * fraction;
                        _vertices[sector + index] = new Vector3(flat.x * scale, height, flat.y * scale);
                        _samples[sector + index] = new ExecutorSurfaceField.Sample(surface, flat, default);
                    }
                    if (row < CapRows) ConnectRow();
                    sector += Segments;
                }
            }

            void ConnectRow()
            {
                for (var index = 0; index < Segments; index++)
                {
                    var a = sector + index;
                    var b = sector + (index + 1) % Segments;
                    _triangles[face++] = a;
                    _triangles[face++] = b;
                    _triangles[face++] = a + Segments;
                    _triangles[face++] = b;
                    _triangles[face++] = b + Segments;
                    _triangles[face++] = a + Segments;
                }
            }
        }

        internal Mesh Create()
        {
            var mesh = new Mesh { name = "Containment surface shock", vertices = _vertices, triangles = _triangles };
            mesh.MarkDynamic();
            return mesh;
        }

        internal Vector2[] CreateUv() => new Vector2[_samples.Length];

        internal void Map(Mesh mesh, Vector2[] uv, ExecutorSurfaceField field)
        {
            for (var index = 0; index < _samples.Length; index++)
                uv[index].x = field.Distance(_samples[index]);
            mesh.SetUVs(0, uv);
        }
    }
}
