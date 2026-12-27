using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ChronoReserveArc : MaskableGraphic
    {
        internal const float DockOffset = 111f;
        internal const float DockWidth = 244f;
        internal const float DockHeight = 16f;
        internal const float Rise = 8f;
        private const float Inset = 3.4f, EndPadding = 6f, RasterPadding = 2f;
        private const string StrokeResource = "MERIDIAN Chrono Reserve";

        private Material _stroke;
        private float _charge = -1;
        internal float Charge => _charge;

        internal static float Ratio(float current, float maximum) => maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;
        internal static Color Ink(float fraction) => Color.Lerp(new Color32(154, 244, 222, 255),
            new Color32(255, 202, 137, 255), 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.15f, .52f, fraction)));

        protected override void OnEnable()
        {
            base.OnEnable();
            if (_stroke != null) return;
            var shader = Resources.Load<Shader>(StrokeResource);
            if (shader == null) return;
            _stroke = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _stroke.SetFloat("_Rise", Rise);
            material = _stroke;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_stroke == null) return;
            if (Application.isPlaying) Destroy(_stroke);
            else DestroyImmediate(_stroke);
        }

        internal void Read(float current, float maximum)
        {
            float next = Ratio(current, maximum);
            if (_charge == next) return;
            _charge = next;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_charge < 0f || _stroke == null) return;

            // The one tightly bounded quad carries UI-space position, fill ratio and
            // radius inputs. Sampling is analytic, so resolution scaling introduces
            // no extra subdivisions, texture seams or jagged end caps.
            var rect = rectTransform.rect;
            float span = Mathf.Max(1f, rect.width * .5f - EndPadding);
            Add(mesh, rect.xMin, rect.yMin - RasterPadding, rect.center.x, rect.yMin + Inset, span);
            Add(mesh, rect.xMin, rect.yMax + RasterPadding, rect.center.x, rect.yMin + Inset, span);
            Add(mesh, rect.xMax, rect.yMax + RasterPadding, rect.center.x, rect.yMin + Inset, span);
            Add(mesh, rect.xMax, rect.yMin - RasterPadding, rect.center.x, rect.yMin + Inset, span);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);
        }

        private void Add(VertexHelper mesh, float x, float y, float center, float baseline, float span)
        {
            var vertex = UIVertex.simpleVert;
            vertex.position = new Vector3(x, y, 0f);
            vertex.color = color;
            vertex.uv0 = new Vector4(x - center, y - baseline, _charge, span);
            mesh.AddVert(vertex);
        }
    }
}
