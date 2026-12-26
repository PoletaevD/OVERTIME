using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // A readable silhouette and caption, not a hue swap. Normal depth test, no through-wall markers.
    internal sealed class FieldOrderBadge : MonoBehaviour
    {
        private Camera _view;
        private TextMeshPro _stamp;
        private float _height;
        private FieldOrder _order;
        private int _status = -1;

        internal static FieldOrderBadge Create(Transform host, FieldOrder order, float height)
        {
            var child = new GameObject("MERIDIAN / " + order, typeof(RectTransform));
            child.transform.SetParent(host, false);
            var badge = child.AddComponent<FieldOrderBadge>();
            badge._height = height;
            badge._order = order;
            var stamp = badge._stamp = child.AddComponent<TextMeshPro>();
            stamp.alignment = TextAlignmentOptions.Center;
            stamp.fontSize = order == FieldOrder.Commander ? 3.4f : 2.2f;
            stamp.fontStyle = FontStyles.Bold;
            stamp.text = Label(order, 0);
            if (order == FieldOrder.Commander) AddCrown(child.transform);
            stamp.color = order switch
            {
                FieldOrder.Commander => new Color32(255, 116, 210, 255),
                FieldOrder.Armored => new Color32(255, 225, 168, 255),
                FieldOrder.Suppressive => new Color32(255, 154, 122, 255),
                FieldOrder.HotSwap => new Color32(191, 170, 255, 255),
                FieldOrder.SelfRepair => new Color32(164, 250, 140, 255),
                _ => new Color32(135, 252, 238, 255)
            };
            stamp.outlineWidth = .24f;
            stamp.outlineColor = new Color32(7, 13, 20, 255);
            stamp.renderer.shadowCastingMode = ShadowCastingMode.Off;
            stamp.renderer.receiveShadows = false;
            stamp.rectTransform.sizeDelta = new Vector2(4f, 1f);
            child.SetActive(false);
            return badge;
        }

        private static void AddCrown(Transform badge)
        {
            var crown = new GameObject("Command crown").AddComponent<LineRenderer>();
            crown.transform.SetParent(badge, false);
            crown.useWorldSpace = false;
            crown.loop = true;
            crown.startWidth = crown.endWidth = .10f;
            crown.numCornerVertices = 2;
            crown.shadowCastingMode = ShadowCastingMode.Off;
            crown.receiveShadows = false;
            crown.sharedMaterial = Resources.Load<Material>("Projectile Forms/Flight Tracer");
            var ink = new MaterialPropertyBlock();
            ink.SetVector("_Tint", new Vector4(2.2f, .16f, .92f, 1f));
            crown.SetPropertyBlock(ink);
            var points = new[] { new Vector3(-.57f,.22f), new Vector3(-.72f,.73f), new Vector3(-.32f,.48f),
                new Vector3(0f,.87f), new Vector3(.32f,.48f), new Vector3(.72f,.73f), new Vector3(.57f,.22f) };
            crown.positionCount = points.Length;
            crown.SetPositions(points);
        }

        private static string Label(FieldOrder order, int status) => order switch
        {
            FieldOrder.Commander => "COMMANDER",
            FieldOrder.Armored => "[ ARMOR ]",
            FieldOrder.Rapid => ">> RAPID",
            FieldOrder.Suppressive => ">>> BURST",
            FieldOrder.HotSwap => status == 1 ? ">> SWAPPING" : ">> HOT SWAP",
            FieldOrder.SelfRepair => status switch
            {
                1 => "+ REPAIRING",
                2 => "x REPAIR USED",
                _ => "+ SELF REPAIR"
            },
            _ => string.Empty
        };

        // Literal word + icon; no flashing or wall overlay (including Reduced Motion).
        internal void PresentStatus(int status)
        {
            if (_status == status) return;
            _status = status;
            _stamp.text = Label(_order, status);
        }

        private void LateUpdate()
        {
            if (_view == null || !_view.isActiveAndEnabled) _view = Camera.main;
            var up = _view == null ? Vector3.up : _view.transform.up;
            transform.position = transform.parent.position + up * _height;
            if (_view != null)
            {
                transform.rotation = _view.transform.rotation;
                float z = _view.transform.InverseTransformPoint(transform.position).z;
                _stamp.enabled = z > 1f && z < 32f;
                transform.localScale = Vector3.one * Mathf.Clamp(z * .065f, .23f, 1.55f);
            }
        }
    }
}