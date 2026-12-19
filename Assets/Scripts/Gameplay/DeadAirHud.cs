using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    internal static class DeadAirSettings
    {
        private const string Prefix = "Overtime.DeadAir.";
        internal static bool Assist { get; set; }
        internal static bool Guide { get; set; }
        internal static bool Haptics { get; set; }
        internal static int LatencyMilliseconds { get; set; }

        internal static void Load()
        {
            Assist = PlayerPrefs.GetInt(Prefix + "Assist", 0) != 0;
            Guide = PlayerPrefs.GetInt(Prefix + "Guide", 0) != 0;
            Haptics = PlayerPrefs.GetInt(Prefix + "Haptics", 0) != 0;
            LatencyMilliseconds = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Latency", 0), -200, 200);
        }

        internal static void Save()
        {
            PlayerPrefs.SetInt(Prefix + "Assist", Assist ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "Guide", Guide ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "Haptics", Haptics ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "Latency", LatencyMilliseconds);
            PlayerPrefs.Save();
        }
    }

    internal sealed class DeadAirHud : MonoBehaviour
    {
        // 1920x1080 reference units. Decorative energy always stays outside
        // the fixed central aperture and follows the exact same cue as each blade.
        private const float NormalStroke = 1.35f;
        internal const float GuideStroke = 2.75f;
        internal const float GuideTravel = 174f;
        internal const float AimInset = 11.5f;
        internal const float TargetStroke = .89f;
        internal const float BracketX = 16.65f;
        internal const float BracketStroke = 1.55f;
        internal const float LockStroke = 1.75f;
        internal const float TargetY = 7.3f;
        private const float BladeHalfFootprint = 8.25f;
        internal static Vector2 TargetSize => new(7.2f, 2.85f);
        internal static float TargetCenter => GuideInset(0d) + BladeHalfFootprint;
        private static readonly Color32 s_ivory = new(239, 251, 247, 255);
        private static readonly Color32 s_hollow = new(255, 202, 131, 255);
        private static readonly Color32 s_confirmed = new(108, 255, 196, 255);
        private static readonly Color32 s_silentConfirmed = new(249, 218, 145, 255);
        private static readonly Color32 s_error = new(255, 77, 95, 255);
        private static readonly Color32 s_aim = new(227, 196, 161, 255);
        private static readonly Color32 s_core = new(241, 252, 248, 255);
        private static readonly Color32 s_target = new(117, 207, 255, 255);
        private static readonly Color32 s_cyan = new(65, 225, 251, 255);
        private static readonly Color32 s_uv = new(168, 126, 255, 255);
        private static readonly Color32 s_warm = new(255, 125, 78, 255);
        private Canvas _canvas;
        private RectTransform _reticle;
        private Image[] _landings, _sockets, _rails;
        private Image[] _brackets, _lockingJaws;
        private PlaygroundPlayer _player;
        private Image[,] _guides, _glows;
        private Image[] _response, _tail, _fine;
        private Image _black;
        private float _dark;

        internal DeadAirCueFrame LastFrame { get; private set; }

        internal static DeadAirHud Create(PlaygroundPlayer player)
        {
            var root = new GameObject("DEAD AIR / rhythm instrument", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.transform.SetParent(player.transform, false);
            var view = root.AddComponent<DeadAirHud>();
            view._player = player;
            view.Build();
            return view;
        }

        private void Build()
        {
            _canvas = GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.overrideSorting = true;
            _canvas.sortingOrder = 16000;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;

            // The unmarked center remains clear for weapon geometry and the
            // actual point of aim, which can move with the physical GLYPH tracer.
            _reticle = Box("Meridian pulse calipers", transform, Vector2.one * .5f, Vector2.zero, Vector2.one);
            _reticle.gameObject.SetActive(false);
            _landings = new Image[4];
            _sockets = new Image[4];
            _rails = new Image[2];
            _guides = new Image[DeadAirGuideQueue.Limit, 4];
            _glows = new Image[DeadAirGuideQueue.Limit, 4];
            for (var i = 0; i < _rails.Length; ++i)
            {
                _rails[i] = Mark("Dressed timing lane", _reticle, 0f);
                _rails[i].enabled = false;
            }
            _fine = new Image[2];
            _response = new Image[4];
            _tail = new Image[4];
            for (var i = 0; i < _landings.Length; ++i)
            {
                var sign = i % 2 == 0 ? -1f : 1f;
                var top = i < 2;
                _sockets[i] = Mark("Timing socket radiance", _reticle, 0f);
                PlaceBounded(_sockets[i], AimInset + 1.35f, sign, top ? TargetY : -TargetY, new Vector2(18f, 4f),
                    (top ? -1f : 1f) * sign * 13f, 0f);
                _sockets[i].enabled = false;
                _landings[i] = Mark("Timing target / " + (top ? "upper" : "lower"), _reticle, TargetStroke);
                Place(_landings[i], new Vector2(sign * TargetCenter, top ? TargetY : -TargetY), TargetSize, 0f);
                _landings[i].enabled = false;
            }

            // Back-to-front: no ghost can draw over the active blade or feedback.
            for (var slot = DeadAirGuideQueue.Limit - 1; slot >= 0; --slot)
                for (var piece = 0; piece < 4; ++piece)
                {
                    _glows[slot, piece] = Mark("Pulse blade underglow", _reticle, 0f);
                    _guides[slot, piece] = Mark(slot == 0 ? piece < 2 ? "Approaching cue" : "Silent split"
                        : $"Queued beat {slot + 1} / {(piece < 2 ? "blade" : "split")}", _reticle, GuideStroke);
                }

            // The keyed receiver has a neutral resting silhouette. Its locking jaws sit
            // in front of the blades, so the exact actionable instant reads on a busy stage.
            _brackets = new Image[2];
            _lockingJaws = new Image[4];
            for (var i = 0; i < 4; i++)
            {
                if (i < _brackets.Length)
                {
                    _brackets[i] = Mark("Timing receiver / paired bracket", _reticle, BracketStroke);
                    _brackets[i].enabled = false;
                }
                _lockingJaws[i] = Mark("Timing receiver / open jaw", _reticle, LockStroke);
                _lockingJaws[i].enabled = false;
            }

            for (var i = 0; i < 4; ++i)
            {
                _response[i] = Mark("Beat response", _reticle);
                _tail[i] = Mark("Beat response flare", _reticle, i < 2 ? .65f : .45f);
                if (i < _fine.Length) _fine[i] = Mark("Caliper hot edge", _reticle, 0f);
            }

            var curtain = Box("South lock blackout", transform, Vector2.zero, Vector2.zero, Vector2.zero);
            curtain.anchorMax = Vector2.one;
            curtain.offsetMin = Vector2.zero;
            curtain.offsetMax = Vector2.zero;
            _black = curtain.gameObject.AddComponent<Image>();
            _black.raycastTarget = false;
            Dark(1f);
        }

        internal void SetVisible(bool visible)
        {
            if (_canvas.enabled != visible) _canvas.enabled = visible;
            if (!visible)
            {
                LastFrame = default;
                PaintTargets(false, default);
                _reticle.gameObject.SetActive(false);
            }
        }

        internal void Dark(float opacity)
        {
            _dark = opacity;
            _black.enabled = opacity > 0f;
            _black.color = new Color(0f, 0f, 0f, opacity);
        }

        internal void Present(in DeadAirCueFrame frame, bool returnCut)
        {
            LastFrame = frame;
            if (!returnCut && _dark > 0f) Dark(Mathf.MoveTowards(_dark, 0f, Time.unscaledDeltaTime * 4.5f));
            var show = _canvas.enabled && frame.Active && !frame.Transition && !returnCut && _dark < .36f;
            if (_reticle.gameObject.activeSelf != show) _reticle.gameObject.SetActive(show);
            PaintTargets(show, frame);
            PaintRails(show, frame);
            if (!show) return;

            var count = frame.Guides.Count;
            for (var slot = 0; slot < DeadAirGuideQueue.Limit; slot++)
                PaintGuide(slot, slot < count, slot < count ? frame.Guides[slot] : default, frame.Armed);
            PaintResponse(frame);
        }

        private void PaintTargets(bool show, in DeadAirCueFrame frame)
        {
            var alpha = show ? TargetOpacity(frame) : 0f;
            var ready = alpha > .001f;
            var open = ready && CanLockTiming(frame);
            var beat = ready ? frame.Guides[0] : default;
            var reduced = _player != null && _player.ReducedMotion;
            var strength = open ? LockStrength(beat.OffsetFromCue, beat.Window, reduced) : 0f;
            var lockInk = ReceiverInk(frame.Phase, beat.Silent);
            var dim = (Color32)Color.Lerp(s_target, s_ivory, .38f);
            var ink = open ? lockInk : dim;
            var thickness = open ? 3.55f : 2.75f;
            var height = open ? 23.8f : 13.8f;
            for (var i = 0; i < _landings.Length; ++i)
            {
                var landing = _landings[i];
                var socket = _sockets[i];
                socket.enabled = landing.enabled = ready;
                if (ready)
                {
                    landing.color = Ink(ink, open ? .72f + .28f * strength : alpha);
                    socket.color = Ink(i < 2 ? s_cyan : s_uv, alpha * .31f);
                }

                var sign = i % 2 == 0 ? -1f : 1f;
                if (i < _brackets.Length)
                {
                    var bracket = _brackets[i];
                    bracket.enabled = ready;
                    if (ready)
                    {
                        var y = open && !reduced ? height + strength * 2.6f : height;
                        Place(bracket, new Vector2(sign * BracketX, 0f), new Vector2(thickness, y), 0f);
                        bracket.color = Ink(ink, open ? .82f + .18f * strength : Mathf.Min(.84f, alpha + .24f));
                    }
                }

                var jaw = _lockingJaws[i];
                jaw.enabled = open;
                if (!open) continue;
                var sideY = i < 2 ? 1f : -1f;
                // Two squared shoulders for a played beat, two oblique cuts for a
                // valid silent beat. Both use shape, not just hue. No reticle at x=0.
                var gapY = beat.Silent ? 20.25f : 30.4f;
                if (!reduced) gapY += (beat.Silent ? 2.7f : 1.4f) * (1f - strength);
                var angle = beat.Silent ? sideY * sign * 27f : sideY * sign * -6f;
                // The normal jaw sits beyond the end of the blade, not as a white glint on it.
                var x = TargetCenter + (beat.Silent ? 2.5f : 6.35f);
                var size = beat.Silent ? new Vector2(9.3f, 3.6f) : new Vector2(13.6f, 4.8f);
                Place(jaw, new Vector2(sign * x, sideY * gapY), size, angle);
                jaw.color = Ink(lockInk, .73f + .27f * strength);
            }
        }

        internal static bool CanLockTiming(in DeadAirCueFrame frame) =>
            frame.Active && frame.Armed && !frame.Transition && frame.Guides.Count != 0 && frame.Guides[0].Open;

        internal static float LockStrength(double offset, double window, bool reduced)
        {
            var inside = window - System.Math.Abs(offset);
            if (inside < -1e-8d) return 0f;
            if (reduced) return 1f;
            // Precise one-shot geometry change for the actual open window. No repeats,
            // sine pulse, luminance wash or animation on a locked or incoming subdivision.
            return Mathf.Lerp(.57f, 1f, Mathf.SmoothStep(0f,1f,(float)(inside / .043d)));
        }

        internal static Color32 ReceiverInk(DeadAirPhase phase, bool silent) => silent ? s_hollow : phase switch
        {
            DeadAirPhase.Carrier => new Color32(222, 255, 254, 255),
            DeadAirPhase.Blackout => new Color32(244, 232, 255, 255),
            _ => new Color32(255, 236, 213, 255)
        };

        private void PaintRails(bool show, in DeadAirCueFrame frame)
        {
            var on = show && frame.Armed && frame.Guides.Count != 0;
            for (var i = 0; i < _rails.Length; i++)
            {
                var rail = _rails[i];
                rail.enabled = on;
                if (!on) continue;
                var cue = frame.Guides[0];
                var inward = GuideInset(cue.OffsetFromCue);
                var length = Mathf.Clamp(inward - AimInset + 16f, 13f, GuideTravel);
                var side = i == 0 ? -1f : 1f;
                PlaceBounded(rail, AimInset + 17f, side, cue.Silent ? 31f : 24f, new Vector2(length, 1.2f), 0f, 0f);
                rail.color = Ink(cue.Silent ? s_warm : s_uv, cue.Open ? .23f : .13f);
            }
        }

        internal static float TargetOpacity(in DeadAirCueFrame frame)
        {
            if (!frame.Active || !frame.Armed || frame.Transition || frame.Guides.Count == 0) return 0f;
            var next = frame.Guides[0].OffsetFromCue;
            var progress = 1f - Mathf.Clamp01((float)(System.Math.Abs(next) / .52d));
            return Mathf.Lerp(.45f,.61f,Mathf.SmoothStep(0f,1f,progress));
        }

        private void PaintGuide(int slot, bool available, in DeadAirGuideMark beat, bool armed)
        {
            var inward = GuideInset(beat.OffsetFromCue);
            var alpha = available ? GuideOpacity(beat.OffsetFromCue, beat.Open, armed, beat.Window) : 0f;
            var open = beat.Open && slot == 0;
            var near = 1f - Mathf.Clamp01((inward - AimInset) / (GuideTravel * .67f));
            var hue = beat.Silent ? (Color32)Color.Lerp(s_warm, s_hollow, near)
                : (Color32)Color.Lerp(s_uv, s_cyan, near);
            var cueColor = open && !beat.Silent ? (Color32)Color.Lerp(s_cyan, s_ivory, .38f) : hue;
            var style = GuideShape(beat.Silent, open);
            for (var i = 0; i < 2; i++)
            {
                var sign = i == 0 ? -1f : 1f;
                var blade = _guides[slot,i];
                var split = _guides[slot,i+2];
                blade.enabled = alpha > .010f;
                split.enabled = blade.enabled && beat.Silent;
                var glow = _glows[slot, i];
                var lower = _glows[slot, i + 2];
                glow.enabled = blade.enabled;
                lower.enabled = split.enabled;
                if (blade.enabled)
                {
                    var fringe = new Vector2(style.Size.x + 7f, style.Size.y + 7f);
                    glow.color = lower.color = Ink(hue, alpha * (open ? .32f : .17f));
                    PlaceBounded(glow, inward, sign, beat.Silent ? 16.3f : 0f, fringe, -style.Angle * sign, 0f);
                    if (split.enabled)
                        PlaceBounded(lower, inward, sign, -16.3f, fringe, style.Angle * sign, 0f);
                }
                if (blade.enabled)
                {
                    blade.color = split.color = Ink(cueColor, alpha);
                    PlaceBounded(blade, inward, sign, beat.Silent ? 16.3f : 0f, style.Size, -style.Angle * sign, GuideStroke);
                    if (split.enabled)
                        PlaceBounded(split, inward, sign, -16.3f, style.Size, style.Angle * sign, GuideStroke);
                }

                if (slot != 0) continue;
                // The bright edge is contained inside the existing blade, not a
                // third aim marker. Silent cuts stay hollow/split by silhouette.
                var core = _fine[i];
                core.enabled = open && !beat.Silent && blade.enabled;
                if (core.enabled)
                {
                    core.color = Ink(s_core, alpha * .79f);
                    Place(core, blade.rectTransform.anchoredPosition, new Vector2(1.55f, style.Size.y * .64f), -style.Angle * sign);
                }
            }
        }

        private void PaintResponse(in DeadAirCueFrame frame)
        {
            var kind = frame.GuideResult;
            // A judged hit can open the immediate auto-reload. Keep its confirmation;
            // reload/locked button presses themselves are never red feedback.
            if (!frame.Armed && kind is DeadAirGuideResult.Timing or DeadAirGuideResult.Aim)
                kind = DeadAirGuideResult.None;
            var strength = Mathf.SmoothStep(0f,1f,frame.FeedbackStrength);
            var leave = 1f - strength;
            var quiet = kind == DeadAirGuideResult.Aim;
            var good = kind == DeadAirGuideResult.Good;
            var silent = frame.Feedback == DeadAirFeedback.SilentPerfect;
            var color = ResultInk(kind,silent);
            for (var i = 0; i < 4; i++)
            {
                _response[i].enabled = false;
                _tail[i].enabled = false;
            }
            if (kind == DeadAirGuideResult.None || strength <= .005f) return;

            for (var i = 0; i < 2; i++)
            {
                var sign = i == 0 ? -1f : 1f;
                if (good)
                {
                    var pulseHeight = Mathf.Lerp(24f, 54f, strength);
                    Stamp(_response[i], AimInset + .4f, sign, silent ? 16f : 0f,
                        new Vector2(4.25f, silent ? pulseHeight * .42f : pulseHeight), 0f, color, strength);
                    if (silent)
                        Stamp(_response[i+2], AimInset + .4f, sign, -16f,
                            new Vector2(4.25f, pulseHeight * .42f), 0f, color, strength);
                    // The accent runs away from both the aim and upcoming queue;
                    // fins are on the top/bottom shoulders rather than a screen wash.
                    var outwards = 3.8f + leave * 20f;
                    var shoulder = pulseHeight * .40f + 2.1f + leave * 10f;
                    Stamp(_tail[i], AimInset + outwards, sign, shoulder, new Vector2(10.25f, 2.9f), -36f * sign, color, strength * .91f, .65f);
                    Stamp(_tail[i+2], AimInset + outwards, sign, -shoulder, new Vector2(10.25f, 2.9f), 36f * sign, color, strength * .91f, .45f);
                }
                else if (quiet)
                {
                    // Valid timing but wrong aim: two small, amber outward caps.
                    Stamp(_response[i], AimInset + 2f, sign, 26f, new Vector2(5.1f, 1.8f), -22f*sign, color,strength*.54f);
                }
                else
                {
                    // Early above, late below, wrong subdivision both. No red
                    // fill or light, and no collision with the tall guide blades.
                    var up = frame.Feedback != DeadAirFeedback.Late;
                    var down = frame.Feedback != DeadAirFeedback.Early;
                    var motion = _player != null && _player.ReducedMotion ? 0f : leave;
                    var y = 36.5f + 6f * motion;
                    var span = AimInset + 2f + motion * 5f;
                    if (up) Stamp(_response[i], span, sign, y, new Vector2(8.9f,2.95f), -26f*sign, color,strength*.93f);
                    if (down) Stamp(_response[i+2], span, sign, -y, new Vector2(8.9f,2.95f), 26f*sign, color,strength*.93f);
                }
            }
        }

        internal static Color32 ResultInk(DeadAirGuideResult kind, bool silent) => kind switch
        {
            DeadAirGuideResult.Good => silent ? s_silentConfirmed : s_confirmed,
            DeadAirGuideResult.Timing => s_error,
            DeadAirGuideResult.Aim => s_aim,
            _ => s_ivory
        };

        internal static float GuideInset(double offsetFromCue)
        {
            var t = Mathf.Clamp01((float)(-offsetFromCue / DeadAirGuideQueue.LeadSeconds));
            return AimInset + GuideTravel * (t + .34f * t * (1f - t));
        }

        internal static float GuideOpacity(double offset, bool open, bool armed, double window)
        {
            var ahead = (float)-offset;
            var entry = Mathf.SmoothStep(0f,1f,((float)DeadAirGuideQueue.LeadSeconds-ahead)/.36f);
            var finish = 1f - Mathf.SmoothStep(0f,1f,(float)(offset / System.Math.Max(.03d,window)));
            var near = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.27f, 1.77f, ahead));
            var alpha = Mathf.Lerp(.49f, open ? 1f : .90f, near);
            return entry * finish * alpha * (armed ? 1f : .46f);
        }

        internal static (Vector2 Size, float Angle) GuideShape(bool silent, bool open)
        {
            var width = silent ? 5.75f : 5.55f;
            var height = silent ? 21.3f : open ? 43f : 38f;
            var a = width * .5f + GuideStroke;
            var b = height * .5f + GuideStroke;
            // Keep every blade's projected center at the exact same landing
            // socket x, including Silent / Open shape changes. Inset still
            // anchors to the true stroked edge, not the sprite center.
            var angle = Mathf.Asin(Mathf.Clamp01(BladeHalfFootprint / Mathf.Sqrt(a*a + b*b))) - Mathf.Atan2(a,b);
            return (new Vector2(width,height),angle * Mathf.Rad2Deg);
        }

        private static Color Ink(Color32 color, float a)
        {
            Color output = color;
            output.a = a;
            return output;
        }

        private static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Mark(string name, Transform parent, float stroke = NormalStroke)
        {
            var rect = Box(name, parent, Vector2.one * .5f, Vector2.zero, Vector2.one);
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            if (stroke <= 0f) return image;
            var edge = rect.gameObject.AddComponent<Outline>();
            edge.effectDistance = Vector2.one * stroke;
            edge.effectColor = new Color32(9, 15, 24, 239);
            edge.useGraphicAlpha = true;
            return image;
        }

        private static void Stamp(Image image, float inner, float side, float y, Vector2 size, float angle,
            Color32 color, float alpha, float stroke = NormalStroke)
        {
            image.enabled = true;
            image.color = Ink(color,alpha);
            PlaceBounded(image, inner, side, y, size, angle, stroke);
        }

        internal static float HalfWidth(Vector2 size,float angle,float stroke)
        {
            var radians = angle * Mathf.Deg2Rad;
            return Mathf.Abs(Mathf.Cos(radians)) * (size.x * .5f + stroke)
                + Mathf.Abs(Mathf.Sin(radians)) * (size.y * .5f + stroke);
        }

        private static void PlaceBounded(Image image, float inner, float side, float y, Vector2 size, float angle, float stroke)
        {
            // Anchor to the projected inner edge, not to the sprite center.
            Place(image,new Vector2(side * (inner + HalfWidth(size,angle,stroke)),y),size,angle);
        }

        private static void Place(Image image, Vector2 center, Vector2 size, float angle)
        {
            var rect = image.rectTransform;
            rect.anchoredPosition = center;
            rect.sizeDelta = size;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
