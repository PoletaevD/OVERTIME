using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    // One static, inward-facing surface for projectiles, decals and contact queries.
    // The motor follows the analytic sphere, never this mesh's faceted hit normals.
    internal static class DeadAirHull
    {
        private const int Sides = 144;
        private const int Rows = Sides / 2;

        internal static Mesh Build(float radius, bool openThroat = false)
        {
            // Share the wrap seam and both poles. A single triangle closes each cap sector.
            var vertices = new Vector3[(Rows - 1) * Sides + 2];
            var all = new List<int>((Rows - 1) * Sides * 6);
            vertices[0] = Vector3.down * radius;
            var north = vertices.Length - 1;
            vertices[north] = Vector3.up * radius;
            for (var row = 1; row < Rows; row++)
            {
                var angle = Mathf.PI * row / Rows;
                var r = Mathf.Sin(angle) * radius;
                var y = -Mathf.Cos(angle) * radius;
                var ring = 1 + (row - 1) * Sides;
                for (var side = 0; side < Sides; side++)
                {
                    var azimuth = Mathf.PI * 2f * side / Sides;
                    var a = ring + side;
                    var b = ring + (side + 1) % Sides;
                    vertices[a] = new Vector3(r * Mathf.Cos(azimuth), y, r * Mathf.Sin(azimuth));
                    if (row == 1) Face(a, 0, b);
                    else
                    {
                        Face(a - Sides, b - Sides, a);
                        Face(a, b - Sides, b);
                    }
                    if (row == Rows - 1) Face(a, b, north);
                }
            }

            var indices = new List<int>(all.Count);
            for (var i = 0; i < all.Count; i += 3)
            {
                var a = all[i];
                var b = all[i + 1];
                var c = all[i + 2];
                var mean = (vertices[a] + vertices[b] + vertices[c]) / 3f;
                // Bias the polygonal cut outward; aperture architecture is the exact
                // physical guide. No tessellated corner catches a walking shoulder.
                if (openThroat && mean.y < 0f && Mathf.Abs(mean.x) < DeadAirIngress.CutHalfWidth + .20f &&
                    mean.z > -DeadAirIngress.CutBehind - .25f && mean.z < DeadAirIngress.CutAhead + .25f) continue;
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }
            return new Mesh
            {
                name = "DEAD AIR | Inner hull",
                vertices = vertices,
                triangles = indices.ToArray()
            };

            void Face(int a, int b, int c)
            {
                all.Add(a);
                all.Add(b);
                all.Add(c);
            }
        }
    }
}
