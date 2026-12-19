using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // Edge-only instrument. Uses physical aperture/source locations; it doesn't
    // own aim, score, FOV, line-of-fire, or the player's rhythm HUD.
    internal sealed class DeadAirStageMarkers
    {
        private static readonly Color32 s_danger = new(255, 170, 104, 248);
        private static readonly Color32 s_cover = new(143, 251, 228, 249);
        private readonly Transform _root;
        private readonly Marker[] _markers = new Marker[2];
        private readonly DeadAirStageMarkerSprites _sprites;
        private Camera _camera;

        internal DeadAirStageMarkers(Transform home)
        {
            _root = Make("DEAD AIR / stage direction plates", home);
            var canvas = _root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 15969;
            var scaler = _root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            _sprites = _root.gameObject.AddComponent<DeadAirStageMarkerSprites>();
            _sprites.Build();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (var k = 0; k < _markers.Length; k++) _markers[k] = MakeMarker(_root, font);
            Hide();
        }

        internal void Hide()
        {
            foreach (var m in _markers)
                if (m.Root.gameObject.activeSelf) m.Root.gameObject.SetActive(false);
        }

        internal void Show(in DeadAirStageFrame f, bool forecast, byte silenced, Vector3 center, float radius,
            Vector3 bossCore, Vector3 feet, bool enabled)
        {
            if (!enabled || f.Kind == DeadAirStageMove.None ||
                !forecast && f.Age > DeadAirStageShape.DamageEnd(f.Kind))
            {
                Hide();
                return;
            }
            if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            if (_camera == null)
            {
                Hide();
                return;
            }

            var n = 0;
            switch (f.Kind)
            {
                case DeadAirStageMove.Scrape:
                    // Wind-up is at the boss, live contact is at the actual scraping
                    // surface. A card indicates bearing, never draws a proposed path.
                    Put(n++, forecast ? bossCore : center + DeadAirStageShape.ScrapeDirection(f, f.Age) * radius,
                        null, false);
                    break;
                case DeadAirStageMove.Amps:
                    for (var lane = 0; lane < 2; lane++)
                        if ((silenced & (1 << lane)) == 0)
                            Put(n++, center + DeadAirStageShape.AmpPosition(f, lane), null, false);
                    break;
                case DeadAirStageMove.Shelter:
                    var radial = (feet - center).normalized;
                    if (!DeadAirStageShape.Protected(f, radial))
                    {
                        var a = DeadAirStageShape.Shelter(f, 0);
                        var b = DeadAirStageShape.Shelter(f, 1);
                        var local = Vector3.Dot(a, radial) >= Vector3.Dot(b, radial) ? a : b;
                        // This points toward relief and is never drawn as danger.
                        Put(n++, center + local * (radius - .085f), null, true);
                    }
                    break;
            }
            for (var i = n; i < _markers.Length; i++)
                if (_markers[i].Root.gameObject.activeSelf) _markers[i].Root.gameObject.SetActive(false);
        }

        private void Put(int index, Vector3 world, string label, bool safe)
        {
            var item = _markers[index];
            var local = _camera.transform.InverseTransformPoint(world);
            var p = Edge(local, Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad * .5f), _camera.aspect, out var arrow);
            if (index > 0)
            {
                var old = _markers[0].Root.anchorMin;
                if (Vector2.Distance(old, p) < .053f)
                {
                    if (Mathf.Abs(arrow.x) > .6f) p.y = Mathf.Clamp(old.y + (old.y > .72f ? -.048f : .048f), .152f, .892f);
                    else p.x = Mathf.Clamp(old.x + (old.x > .7f ? -.06f : .06f), .072f, .928f);
                }
            }

            var tint = safe ? s_cover : s_danger;
            item.Root.anchorMin = item.Root.anchorMax = p;
            item.Root.gameObject.SetActive(true);
            var hasCaption = !string.IsNullOrEmpty(label);
            item.Root.sizeDelta = new Vector2(hasCaption ? 132f : 34f, 29f);
            item.Icon.rectTransform.anchorMin = item.Icon.rectTransform.anchorMax = new Vector2(hasCaption ? .15f : .50f, .5f);
            item.Label.enabled = hasCaption;
            item.Label.text = label ?? string.Empty;
            item.Label.color = tint;
            item.Icon.color = tint;
            item.Icon.sprite = safe ? _sprites.Cover : _sprites.Danger;
            item.Icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, arrow));
        }

        internal static Vector2 Edge(Vector3 eyeSpace, float tangent, float aspect, out Vector2 arrow)
        {
            tangent = Mathf.Max(.20f, tangent);
            aspect = Mathf.Max(.45f, aspect);
            var a = new Vector2(eyeSpace.x / (tangent * aspect), eyeSpace.y / tangent);
            // Do not divide by signed depth: it reverses the side when behind.
            if (a.sqrMagnitude < 1e-5f) a = Vector2.down;
            arrow = a.normalized;
            var x = .428f / Mathf.Max(.0005f, Mathf.Abs(arrow.x));
            var y = (arrow.y >= 0f ? .392f : .348f) / Mathf.Max(.0005f, Mathf.Abs(arrow.y));
            return Vector2.one * .5f + arrow * Mathf.Min(x, y);
        }

        private static Marker MakeMarker(Transform parent, Font font)
        {
            var plate = Make("Directional warning plate", parent);
            plate.pivot = new Vector2(.5f, .5f);
            plate.sizeDelta = new Vector2(132f, 29f);
            var background = plate.gameObject.AddComponent<Image>();
            background.color = new Color32(9, 15, 23, 222);
            background.raycastTarget = false;
            var graphic = Make("Directional shape", plate);
            graphic.anchorMin = graphic.anchorMax = new Vector2(.15f, .5f);
            graphic.sizeDelta = new Vector2(20f, 19f);
            graphic.anchoredPosition = Vector2.zero;
            var glyph = graphic.gameObject.AddComponent<Image>();
            glyph.type = Image.Type.Simple;
            glyph.preserveAspect = true;
            glyph.raycastTarget = false;
            var txt = Make("Directional word", plate);
            txt.anchorMin = new Vector2(.29f, 0f);
            txt.anchorMax = Vector2.one;
            txt.offsetMin = Vector2.zero; txt.offsetMax = new Vector2(-4f, 0f);
            var label = txt.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = 14;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleLeft;
            label.raycastTarget = false;
            return new Marker(plate, glyph, label);
        }

        private static RectTransform Make(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private readonly struct Marker
        {
            internal readonly RectTransform Root;
            internal readonly Image Icon;
            internal readonly Text Label;
            internal Marker(RectTransform root, Image icon, Text label) { Root = root; Icon = icon; Label = label; }
        }
    }

    // Ordinary UGUI Images share these two explicit alpha glyphs for this
    // encounter. Own the native textures even when the whole canvas is retired.
    internal sealed class DeadAirStageMarkerSprites : MonoBehaviour
    {
        private const int Size = 40;
        internal Sprite Danger { get; private set; }
        internal Sprite Cover { get; private set; }

        internal void Build()
        {
            Danger = Create(false);
            Cover = Create(true);
        }

        private static Sprite Create(bool safe)
        {
            var name = safe ? "Hollow directional cover" : "Filled directional danger";
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, false) {
                name = name, hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[Size * Size];
            for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var covered = 0;
                    for (var b = 0; b < 2; b++)
                        for (var a = 0; a < 2; a++)
                        {
                            var q = new Vector2((x + .25f + a * .5f) / Size, (y + .25f + b * .5f) / Size) * 2f - Vector2.one;
                            var yes = safe ? Outline(q) : q.x >= -.66f && q.x <= .79f &&
                                Mathf.Abs(q.y) < (.79f - q.x) * .54f;
                            if (yes) covered++;
                        }
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(covered * 255 / 4));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), Vector2.one * .5f, Size, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private static bool Outline(Vector2 p) =>
            Near(p, new Vector2(-.69f, -.64f), new Vector2(.42f, -.64f)) ||
            Near(p, new Vector2(.42f, -.64f), new Vector2(.42f, .64f)) ||
            Near(p, new Vector2(.42f, .64f), new Vector2(-.69f, .64f)) ||
            Near(p, new Vector2(-.15f, -.33f), new Vector2(.26f, 0f)) ||
            Near(p, new Vector2(.26f, 0f), new Vector2(-.15f, .33f));

        private static bool Near(Vector2 p, Vector2 a, Vector2 b)
        {
            var d = b - a;
            var sample = a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
            return (p - sample).sqrMagnitude <= .011025f;
        }

        private void OnDestroy()
        {
            Free(Danger);
            Free(Cover);
        }

        private static void Free(Sprite sprite)
        {
            if (sprite == null) return;
            var tex = sprite.texture;
            Destroy(sprite);
            if (tex != null) Destroy(tex);
        }
    }
}
