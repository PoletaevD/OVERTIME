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

        internal static FieldOrderBadge Create(Transform host, FieldOrder order, float height)
        {
            var child = new GameObject("MERIDIAN / " + order, typeof(RectTransform));
            child.transform.SetParent(host, false);
            var badge = child.AddComponent<FieldOrderBadge>();
            badge._height = height;
            var stamp = badge._stamp = child.AddComponent<TextMeshPro>();
            stamp.alignment = TextAlignmentOptions.Center;
            stamp.fontSize = 2.2f;
            stamp.fontStyle = FontStyles.Bold;
            stamp.text = order == FieldOrder.Armored ? "[ ARMOR ]" : ">> RAPID";
            stamp.color = order == FieldOrder.Armored ? new Color32(255, 225, 168, 255) : new Color32(135, 252, 238, 255);
            stamp.outlineWidth = .24f;
            stamp.outlineColor = new Color32(7, 13, 20, 255);
            stamp.renderer.shadowCastingMode = ShadowCastingMode.Off;
            stamp.renderer.receiveShadows = false;
            stamp.rectTransform.sizeDelta = new Vector2(4f, 1f);
            child.SetActive(false);
            return badge;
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