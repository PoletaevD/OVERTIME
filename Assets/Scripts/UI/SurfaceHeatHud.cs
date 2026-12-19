using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // One scoped danger card for whichever provider owns a hazard. No timer
    // runs in UI, and it never edits the combat reticle.
    internal sealed class SurfaceHeatHud
    {
        private readonly RectTransform _root, _bar, _arrow;
        private readonly Image _chip, _accent, _progress;
        private readonly TMP_Text _title, _timer, _mark;

        internal SurfaceHeatHud(Transform canvas, TMP_FontAsset font, float topOffset = -104f)
        {
            _root = Rect("Surface hazard / countdown", canvas, new Vector2(.5f, 1f), new Vector2(0f, topOffset), new Vector2(372f, 46f));
            Fill(_root, new Color(.032f, .039f, .049f, .96f));
            _accent = Fill(Rect("Heat stage edge", _root, new Vector2(0f,.5f), new Vector2(3f,0f), new Vector2(5f,46f)), Color.white);
            var chip = Rect("Phase shape", _root, new Vector2(0f,.5f), new Vector2(25f,1f), new Vector2(31f,31f));
            _chip = Fill(chip, Color.white);
            _mark = Label("Phase", chip, font, new Vector2(.5f,.5f), Vector2.zero, new Vector2(29f,29f), 25f, TextAlignmentOptions.Center);
            _mark.color = new Color(.05f,.04f,.04f);
            _title = Label("Locked surface", _root, font, new Vector2(0f,.5f), new Vector2(170f,2f), new Vector2(240f,28f),
                18f, TextAlignmentOptions.Left);
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 14f;
            _title.fontSizeMax = 18f;
            _title.overflowMode = TextOverflowModes.Truncate;
            _timer = Label("Seconds", _root, font, new Vector2(1f,.5f), new Vector2(-54f,2f), new Vector2(43f,28f),
                21f, TextAlignmentOptions.Center);
            _arrow = Rect("Direction to hazard", _root, new Vector2(1f,.5f), new Vector2(-22f,2f), new Vector2(24f,24f));
            for (var side = -1; side <= 1; side += 2)
            {
                var stroke = Rect("Chevron", _arrow, new Vector2(.5f,.5f), new Vector2(4.5f*side, 2f), new Vector2(3f,12f));
                stroke.localRotation = Quaternion.Euler(0f,0f,side*46f);
                Fill(stroke, Color.white);
            }
            Fill(Rect("Countdown track", _root, new Vector2(0f,0f), new Vector2(186f,2f), new Vector2(358f,4f)),
                new Color(.16f,.18f,.21f));
            _bar = Rect("Countdown fill", _root, new Vector2(0f,0f), new Vector2(7f,2f), new Vector2(358f,4f));
            _bar.pivot = new Vector2(0f,.5f);
            _progress = Fill(_bar, Color.white);
            Hide();
        }

        internal void Present(string surface, SurfaceHeatPhase phase, float secondsLeft, float remaining01,
            Camera camera, Vector3 source, Vector3 towardSurface, bool onSurface)
        {
            if (phase == SurfaceHeatPhase.Off) { Hide(); return; }
            _root.gameObject.SetActive(true);
            var warning = phase == SurfaceHeatPhase.Warning;
            var cooling = phase == SurfaceHeatPhase.Cooling;
            var color = warning ? new Color(1f,.80f,.37f) : cooling ? new Color(.56f,.76f,.81f) : new Color(1f,.39f,.30f);
            _chip.color = _accent.color = _progress.color = _timer.color = color;
            _mark.text = warning ? "!" : cooling ? "-" : "X";
            _title.text = surface + (warning ? (onSurface ? "  /  MOVE" : "  /  PURGE") :
                cooling ? "  /  COOLING" : (onSurface ? "  /  MOVE NOW" : "  /  KEEP OFF"));
            _timer.text = (Mathf.Ceil(Mathf.Max(0f, secondsLeft) * 10f) * .1f).ToString("0.0");
            _bar.sizeDelta = new Vector2(Mathf.Clamp01(remaining01) * 358f, 4f);
            _arrow.gameObject.SetActive(camera != null);
            if (camera != null)
            {
                var local = camera.transform.InverseTransformPoint(source);
                if (onSurface || local.x * local.x + local.y * local.y < .015f)
                    local = camera.transform.InverseTransformDirection(towardSurface);
                var direction = new Vector2(local.x, local.y);
                if (direction.sqrMagnitude < .01f) direction = local.z < 0f ? Vector2.down : Vector2.up;
                _arrow.localRotation = Quaternion.Euler(0f,0f,Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg-90f);
            }
        }

        internal void Hide() { if (_root != null) _root.gameObject.SetActive(false); }
        internal void Dispose() { if (_root != null) Object.Destroy(_root.gameObject); }

        private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Fill(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, Vector2 anchor, Vector2 position,
            Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            var text = Rect(name,parent,anchor,position,size).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.raycastTarget = false;
            text.alignment = align;
            text.fontSize = fontSize;
            text.fontStyle = FontStyles.Bold;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = Color.white;
            return text;
        }
    }
}
