using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // Open clock dials sign each protocol. The highlighted positions encode the protocol ID,
    // not a false charge or progression bar. One UI mesh; only rebuilt on a new choice.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ProtocolSeal : MaskableGraphic
    {
        private Color _signal;
        private int _serial;

        internal void Stamp(UpgradeId id, Color signal)
        {
            _signal = signal;
            _serial = (int)id + 1;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var dim = Color.Lerp(new Color32(9, 12, 19, 255), _signal, .28f);
            var center = new Vector2(89f, 76f);
            for (int i = 0; i < 72; ++i)
            {
                var a = Direction(i);
                var b = Direction(i+1);
                if (i%18 < 15)
                    Face(mesh,center + a*58,center + a*60,center + b*60,center + b*58,dim);
                if (i%6!=0) continue;
                bool lit = (_serial & (1 << (i/6 % 6))) != 0;
                float start = lit ? 55f : 61f;
                Face(mesh,center + a*start,center + a*66,center + b*66,center + b*start,lit ? _signal : dim);
            }
        }

        private static Vector2 Direction(int step)
        {
            var angle = step * (Mathf.PI / 36f);
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        private static void Face(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            var start = mesh.currentVertCount;
            mesh.AddVert(a, tint, Vector2.zero);
            mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero);
            mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start + 2, start + 3, start);
        }
    }

    internal static class ProtocolInk
    {
        internal static readonly Color Paper = new Color32(238, 236, 229, 255);
        internal static readonly Color Chassis = new Color32(30, 39, 43, 255);
        internal static readonly Color Inset = new Color32(15, 23, 28, 255);
        internal static readonly Color Muted = new Color32(184, 201, 202, 255);
        internal static readonly Color Power = new Color32(105, 233, 237, 255);
        internal static readonly Color Seam = new Color32(71, 94, 99, 255);

        internal static string Numbers(RunUpgradeDefinition definition)
        {
            return definition.Numbers;
        }

        internal static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        internal static TMPro.TMP_Text Label(string name, Transform parent, TMPro.TMP_Text source)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
            label.rectTransform.SetParent(parent, false);
            label.font = source.font;
            return label;
        }

        internal static void Style(TMPro.TMP_Text label, float size, Color tint, TMPro.FontStyles style = TMPro.FontStyles.Normal, bool wrap = false, float minimum = 0f)
        {
            label.fontStyle = style;
            label.fontSize = size;
            label.enableAutoSizing = minimum > 0f;
            label.fontSizeMax = size;
            label.fontSizeMin = minimum > 0f ? minimum : size;
            label.color = tint;
            label.alignment = TMPro.TextAlignmentOptions.Left;
            label.textWrappingMode = wrap ? TMPro.TextWrappingModes.Normal : TMPro.TextWrappingModes.NoWrap;
            label.characterSpacing = 0f;
            label.raycastTarget = false;
        }
    }
}
