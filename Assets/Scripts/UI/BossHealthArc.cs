using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class BossHealthArc : MaskableGraphic
    {
        private static readonly Color32 s_track = new(22, 24, 32, 242);
        private static readonly Color32 s_left = new(231, 66, 75, 255);
        private static readonly Color32 s_right = new(255, 180, 95, 255);
        internal float Fraction { get; private set; }

        internal void Show(float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            if (fraction == Fraction) return;
            Fraction = fraction;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Stroke(mesh, 1f, 22f, 0f, s_track, s_track);
            if (Fraction > 0f) Stroke(mesh, Fraction, 17f, 2f, s_left, s_right);
        }

        private void Stroke(VertexHelper mesh, float end, float thickness, float inset, Color32 left, Color32 right)
        {
            var r = GetPixelAdjustedRect();
            const int segments = 48;
            int steps = Mathf.CeilToInt(segments * end);
            for (int i = 0; i <= steps; i++)
            {
                float t = Mathf.Min(i / (float)segments, end);
                float x = Mathf.Lerp(r.xMin + inset, r.xMax - inset, t);
                float bend = 2f * t - 1f;
                float y = r.yMin + 12f + (r.height - 24f) * bend * bend;
                var ink = Color32.Lerp(left, right, t);
                var edge = ink;
                edge.a = 0;
                int v = mesh.currentVertCount;
                float half = thickness * .5f;
                mesh.AddVert(new Vector2(x, y - half - .75f), edge, Vector2.zero);
                mesh.AddVert(new Vector2(x, y - half), ink, Vector2.zero);
                mesh.AddVert(new Vector2(x, y + half), ink, Vector2.zero);
                mesh.AddVert(new Vector2(x, y + half + .75f), edge, Vector2.zero);
                if (i == 0) continue;
                for (int j = v; j < v + 3; j++)
                {
                    mesh.AddTriangle(j - 4, j - 3, j);
                    mesh.AddTriangle(j, j - 3, j + 1);
                }
            }
        }
    }
}
