using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // One untextured, non-interactive graphic. The mark follows the displayed axis rather than
    // an arbitrary fixed point in the middle of the screen.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ArcSightMark : MaskableGraphic
    {
        private static readonly Color32 s_dark = new(7, 15, 20, 217);
        private static readonly Color32 s_cyan = new(105, 242, 249, 255);
        private static readonly Color32 s_warm = new(255, 202, 103, 255);
        private WeaponOptic _optic;

        internal static float Present(ref ArcSightMark mark, Transform host, CombatWeapon weapon,
            WeaponPresentation display, float blend)
        {
            var full = weapon?.AimProfile.Fullscreen == true;
            var visible = !full && display != null && display.FieldSight && blend > 0.48f;
            if (visible && mark == null)
            {
                var root = new GameObject("Field optical mark", typeof(RectTransform), typeof(CanvasRenderer))
                    { layer = host.gameObject.layer };
                root.transform.SetParent(host, false);
                mark = root.AddComponent<ArcSightMark>();
                mark.raycastTarget = false;
                mark.rectTransform.sizeDelta = new Vector2(76f, 76f);
                mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = Vector2.one * 0.5f;
            }

            if (mark != null && mark.enabled != visible)
            {
                mark.enabled = visible;
            }
            if (visible)
            {
                var optic = weapon.Instance(weapon.ActiveSlot)?.Optic ?? WeaponOptic.Standard;
                if (optic != mark._optic)
                {
                    mark._optic = optic;
                    mark.SetVerticesDirty();
                }

                var size = ((RectTransform)host).rect.size;
                mark.rectTransform.anchoredPosition = Vector2.Scale(display.ScopeAimOffset, size);
                mark.rectTransform.localScale = Vector3.one * Mathf.Clamp(Mathf.Min(size.x, size.y) / 920f, 0.88f, 1.7f);
                mark.canvasRenderer.SetAlpha(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 0.89f, blend)));
            }

            return full ? DeadlineScope.Blend(blend) : 0f;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Draw(vh, true);
            Draw(vh, false);
        }

        private void Draw(VertexHelper vh, bool outline)
        {
            var tint = outline ? s_dark : _optic switch
            {
                WeaponOptic.Reflex => s_cyan,
                WeaponOptic.Vane => new Color32(147, 255, 215, 255),
                WeaponOptic.Orbit => new Color32(255, 156, 74, 255),
                WeaponOptic.Index => new Color32(143, 193, 255, 255),
                _ => s_warm
            };
            var thickness = outline ? 4.25f : 1.9f;
            if (_optic == WeaponOptic.Prism)
            {
                Stroke(vh, new Vector2(-9, -6), new Vector2(0, 0), thickness, tint);
                Stroke(vh, new Vector2(0, 0), new Vector2(9, -6), thickness, tint);
                Stroke(vh, new Vector2(-24, 0), new Vector2(-14, 0), thickness, tint);
                Stroke(vh, new Vector2(14, 0), new Vector2(24, 0), thickness, tint);
                Stroke(vh, new Vector2(0, -11), new Vector2(0, -19), thickness, tint);
                return;
            }

            var radius = outline ? 3f : 1.75f;
            Stroke(vh, new Vector2(-radius, 0f), new Vector2(radius, 0f), 2f * radius, tint);
            if (_optic == WeaponOptic.Vane)
            {
                for (var sign = -1; sign <= 1; sign += 2)
                {
                    Stroke(vh, new Vector2(sign * 20, 8), new Vector2(sign * 9, -3), thickness, tint);
                    Stroke(vh, new Vector2(sign * 9, -3), new Vector2(sign * 9, -9), thickness, tint);
                }
                return;
            }
            if (_optic == WeaponOptic.Orbit)
            {
                for (var i = 0; i < 36; i++)
                {
                    if (i % 9 < 2) continue;
                    var a = (i - 1) * 10 * Mathf.Deg2Rad;
                    var b = a + 10 * Mathf.Deg2Rad;
                    Stroke(vh, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 20,
                        new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 20, thickness, tint);
                }
                return;
            }
            if (_optic == WeaponOptic.Index)
            {
                for (var sign = -1; sign <= 1; sign += 2)
                {
                    Stroke(vh, new Vector2(sign * 14, -10), new Vector2(sign * 14, 10), thickness, tint);
                    Stroke(vh, new Vector2(sign * 14, -10), new Vector2(sign * 8, -10), thickness, tint);
                    Stroke(vh, new Vector2(sign * 14, 10), new Vector2(sign * 8, 10), thickness, tint);
                    Stroke(vh, new Vector2(sign * 19, 0), new Vector2(sign * 28, 0), thickness, tint);
                }
                return;
            }
            if (_optic != WeaponOptic.Reflex)
            {
                return;
            }
            for (var side = 0; side < 2; side++)
            {
                for (var i = 0; i < 10; i++)
                {
                    var a = (side * 180 + i * 11 - 55) * Mathf.Deg2Rad;
                    var b = a + 11 * Mathf.Deg2Rad;
                    Stroke(vh, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 14,
                        new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 14, thickness, tint);
                }
            }
        }

        private static void Stroke(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color32 tint)
        {
            var i = vh.currentVertCount;
            var offset = Vector2.Perpendicular((b - a).normalized) * (thickness * 0.5f);
            vh.AddVert(a - offset, tint, Vector2.zero);
            vh.AddVert(a + offset, tint, Vector2.zero);
            vh.AddVert(b + offset, tint, Vector2.zero);
            vh.AddVert(b - offset, tint, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
