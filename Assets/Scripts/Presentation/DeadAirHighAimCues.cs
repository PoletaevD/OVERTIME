using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    internal enum DeadAirHighMark { None, Echo, Sector, Fold, Returning }

    internal readonly struct DeadAirInkInView
    {
        internal readonly int Visible, Total;
        internal readonly Vector2 Extent;
        internal DeadAirInkInView(int visible, int total, Vector2 extent)
        { Visible = visible; Total = total; Extent = extent; }
    }

    internal interface IDeadAirCueInk
    {
        DeadAirInkInView Projection(Camera camera);
    }

    internal static class DeadAirHighAimLayout
    {
        internal static readonly Vector2 EdgeMin = new(.054f, .145f);
        internal static readonly Vector2 EdgeMax = new(.946f, .913f);

        internal static bool ShellReadable(in DeadAirInkInView view, bool wasReadable)
        {
            // A corner grazing the frame is not a readable hazard. Use area/density together
            // and a small deadband on camera pans rather than an on/off flash at the exact edge.
            var needed = wasReadable ? .028f : .042f;
            var span = wasReadable ? .034f : .043f;
            return view.Total > 0 && view.Visible >= 4 &&
                view.Visible / (float)view.Total >= needed &&
                Mathf.Max(view.Extent.x, view.Extent.y) >= span;
        }

        internal static Vector2 Edge(Vector3 cameraLocal, float tanHalfVertical, float aspect, out Vector2 direction)
        {
            var height = Mathf.Max(.12f, tanHalfVertical);
            var width = Mathf.Max(.12f, aspect) * height;
            direction = new Vector2(cameraLocal.x / width, cameraLocal.y / height);
            direction = direction.sqrMagnitude > .0004f ? direction.normalized : Vector2.down;
            var limit = new Vector2(direction.x >= 0f ? EdgeMax.x - .5f : .5f - EdgeMin.x,
                direction.y >= 0f ? EdgeMax.y - .5f : .5f - EdgeMin.y);
            var x = limit.x / Mathf.Max(.0001f, Mathf.Abs(direction.x));
            var y = limit.y / Mathf.Max(.0001f, Mathf.Abs(direction.y));
            return Vector2.one * .5f + direction * Mathf.Min(x, y);
        }

        internal static DeadAirHighMark Shape(DeadAirThreat kind, bool returning) => kind switch
        {
            DeadAirThreat.Echo => DeadAirHighMark.Echo,
            DeadAirThreat.Sector => DeadAirHighMark.Sector,
            DeadAirThreat.Reverse => returning ? DeadAirHighMark.Returning : DeadAirHighMark.Fold,
            _ => DeadAirHighMark.None
        };

        internal static Vector3 DangerPoint(in DeadAirThreatFrame frame, Vector3 center, float radius,
            Vector3 eye, bool warning)
        {
            if (frame.Kind == DeadAirThreat.Echo) return LookOrEscape(frame, center, radius, eye, warning);
            var radial = (eye - center).normalized;
            var pole = frame.Pole;
            var body = DeadAirThreatRules.RadiusOf(frame);
            var basis = frame.Kind == DeadAirThreat.Sector && warning
                ? DeadAirCounterplay.GapAt(frame, DeadAirCounterplay.SectorStart)
                : DeadAirCounterplay.GapAt(frame, warning ? 0f : frame.Age);
            var side = Vector3.Cross(frame.Pole, basis);
            var flat = GravityFrame.Tangent(radial, frame.Pole);
            var yaw = Mathf.Atan2(Vector3.Dot(flat, side), Vector3.Dot(flat, basis)) * Mathf.Rad2Deg;
            var theta = Mathf.Acos(Mathf.Clamp(Vector3.Dot(radial, frame.Pole), -1f, 1f));
            var opening = (DeadAirThreatRules.GapHalfAngle + 2.5f) * Mathf.Deg2Rad;
            var sector = frame.Kind == DeadAirThreat.Sector;
            var near = (DeadAirThreatInkLayout.SectorNear + .10f) / body;
            var far = (DeadAirThreatInkLayout.SectorFar - .10f) / body;
            var fold = warning ? DeadAirThreatRules.AimAngle(frame) : DeadAirThreatRules.RingAngle(frame);
            var best = Vector3.zero;
            var closest = -2f;
            for (var k = 0; k < 2; k++)
            {
                var mid = Mathf.PI * (.5f + k);
                var from = mid - (Mathf.PI * .5f - opening);
                var to = mid + (Mathf.PI * .5f - opening);
                var on = Mathf.Clamp(mid + Mathf.DeltaAngle(mid * Mathf.Rad2Deg, yaw) * Mathf.Deg2Rad, from, to);
                void Consider(float y, float x)
                {
                    var candidate = DeadAirThreatRules.OnRing(pole, basis, y, x);
                    var score = Vector3.Dot(candidate, radial);
                    if (score <= closest) return;
                    closest = score;
                    best = candidate;
                }
                if (!sector) { Consider(fold, on); continue; }
                var byPlayer = Mathf.Clamp(theta, near, far);
                Consider(near, on);
                Consider(far, on);
                Consider(byPlayer, from);
                Consider(byPlayer, to);
            }
            return center + best * (radius - .18f);
        }

        internal static Vector3 LookOrEscape(in DeadAirThreatFrame frame, Vector3 center, float radius,
            Vector3 eye, bool warning)
        {
            var radial = (eye - center).normalized;
            if (frame.Kind == DeadAirThreat.Echo)
            {
                var place = !warning && frame.Echo.sqrMagnitude > .5f ? frame.Echo : (frame.Target - center).normalized;
                return center + (place.sqrMagnitude > .5f ? place : radial) * (radius - .18f);
            }

            var body = DeadAirThreatRules.RadiusOf(frame);
            var basis = warning ? frame.Gap : DeadAirCounterplay.GapAt(frame, frame.Age);
            var inset = DeadAirThreatInkLayout.SafePaintInset + 7f;
            var half = (DeadAirThreatInkLayout.GapDegrees(frame.Kind, warning) - inset) * Mathf.Deg2Rad;
            var theta = frame.Kind == DeadAirThreat.Sector
                ? Mathf.Clamp(Mathf.Acos(Mathf.Clamp(Vector3.Dot(radial, frame.Pole), -1f, 1f)),
                    (DeadAirThreatInkLayout.SectorNear + .55f) / body, (DeadAirThreatInkLayout.SectorFar - .55f) / body)
                : warning ? DeadAirThreatRules.AimAngle(frame) : DeadAirThreatRules.RingAngle(frame);
            var flat = GravityFrame.Tangent(radial, frame.Pole);
            var side = Vector3.Cross(frame.Pole, basis);
            var at = Mathf.Atan2(Vector3.Dot(flat, side), Vector3.Dot(flat, basis));
            var a = Mathf.Clamp(Mathf.DeltaAngle(0f, at * Mathf.Rad2Deg) * Mathf.Deg2Rad, -half, half);
            var b = Mathf.PI + Mathf.Clamp(Mathf.DeltaAngle(180f, at * Mathf.Rad2Deg) * Mathf.Deg2Rad, -half, half);
            var left = DeadAirThreatRules.OnRing(frame.Pole, basis, theta, a);
            var right = DeadAirThreatRules.OnRing(frame.Pole, basis, theta, b);
            var best = Vector3.Dot(radial, left) >= Vector3.Dot(radial, right) ? left : right;
            return center + best * (radius - .18f);
        }
    }

    // One world-space source instrument and one optional pixel-sized locator; never an aiming ray.
    [DefaultExecutionOrder(180)]
    internal sealed class DeadAirHighAimCues : MonoBehaviour
    {
        private struct Held
        {
            internal DeadAirThreatFrame Frame;
            internal Vector3 Center;
            internal float Radius, Progress;
        }

        private IDeadAirCueInk _warningInk, _activeInk;
        private DeadAirEncounter _encounter;
        private Transform _leftMount, _rightMount, _physical;
        private Canvas _worldCanvas, _edgeCanvas;
        private DeadAirCueGlyph _worldInk, _edgeInk;
        private Camera _view;
        private Held _warning, _active;
        private bool _shellWasReadable;
        private DeadAirThreat _previous;
        private long _previousToken = long.MinValue;
        private bool _previousWasWarning;
        private bool _usingLeftMount;
        internal bool PhysicalVisible => _worldCanvas != null && _worldCanvas.enabled;
        internal bool LocatorVisible => _edgeCanvas != null && _edgeCanvas.enabled;
        internal Vector2 LastLocator { get; private set; }
        internal Vector3 LastDangerPosition { get; private set; }
        internal DeadAirHighMark LastShape { get; private set; }
        internal DeadAirInkInView LastProjection { get; private set; }

        internal static DeadAirHighAimCues Attach(Transform parent, IDeadAirCueInk warning, IDeadAirCueInk active)
        {
            var go = new GameObject("DEAD AIR shoulder annunciator");
            go.transform.SetParent(parent, false);
            var cue = go.AddComponent<DeadAirHighAimCues>();
            cue._warningInk = warning;
            cue._activeInk = active;
            cue._encounter = parent.GetComponentInParent<DeadAirEncounter>();
            if (cue._encounter != null)
            {
                var rig = cue._encounter.GetComponentInChildren<DeadAirMotion>(true);
                if (rig != null)
                {
                    cue._leftMount = Find(rig.transform, "Shoulder_L") ?? Find(rig.transform, "Deck_L");
                    cue._rightMount = Find(rig.transform, "Shoulder_R") ?? Find(rig.transform, "Deck_R");
                }
            }
            return cue;
        }

        private static Transform Find(Transform parent, string literal)
        {
            if (parent.name == literal) return parent;
            foreach (Transform child in parent)
            {
                var found = Find(child, literal);
                if (found != null) return found;
            }
            return null;
        }

        internal void Warn(in DeadAirThreatFrame frame, Vector3 center, float radius, float progress) =>
            _warning = new Held { Frame = frame, Center = center, Radius = radius, Progress = progress };

        internal void Attack(in DeadAirThreatFrame frame, Vector3 center, float radius) =>
            _active = new Held { Frame = frame, Center = center, Radius = radius };

        internal void ClearWarning()
        {
            _warning = default;
            if (_active.Frame.Kind == DeadAirThreat.None) Hide();
        }

        internal void ClearAttack()
        {
            _active = default;
            if (_warning.Frame.Kind == DeadAirThreat.None) Hide();
        }

        internal bool TryWarningPosition(DeadAirThreat kind, out Vector3 position)
        {
            position = default;
            if (_warning.Frame.Kind != kind || DeadAirHighAimLayout.Shape(kind,false) == DeadAirHighMark.None)
                return false;
            var eye = _view != null ? _view.transform.position : Camera.main != null
                ? Camera.main.transform.position : _warning.Frame.Target;
            position = DeadAirHighAimLayout.DangerPoint(_warning.Frame, _warning.Center, _warning.Radius, eye, true);
            return (position - _warning.Center).sqrMagnitude > 1f;
        }

        private bool LiveActive(in DeadAirThreatFrame frame) => frame.Kind switch
        {
            DeadAirThreat.Echo => frame.Echo.sqrMagnitude > .5f && frame.Age >= DeadAirCounterplay.EchoObserve &&
                frame.Age < DeadAirCounterplay.EchoStrike,
            DeadAirThreat.Sector => frame.Age >= 0f && frame.Age <= DeadAirCounterplay.SectorEnd,
            DeadAirThreat.Reverse => frame.Age > DeadAirCounterplay.ReverseOut && frame.Age < DeadAirCounterplay.ReverseFinish,
            _ => false
        };

        private void LateUpdate()
        {
            if (_encounter == null || !_encounter.AttackDamageAllowed) { Hide(); return; }
            if (_view == null || !_view.isActiveAndEnabled) _view = Camera.main;
            if (_view == null) { Hide(); return; }
            var preview = _warning.Frame.Kind != DeadAirThreat.None;
            var show = preview ? _warning : _active;
            var frame = show.Frame;
            if (!preview && !LiveActive(frame)) { Hide(); return; }
            var shape = DeadAirHighAimLayout.Shape(frame.Kind, !preview && frame.Kind == DeadAirThreat.Reverse);
            if (shape == DeadAirHighMark.None) { Hide(); return; }

            if (frame.Kind != _previous || frame.Token != _previousToken || preview != _previousWasWarning)
            {
                _previous = frame.Kind;
                _previousToken = frame.Token;
                _previousWasWarning = preview;
                _shellWasReadable = false;
                _usingLeftMount = false;
            }
            LastShape = shape;
            var ink = preview ? _warningInk : _activeInk;
            LastProjection = ink.Projection(_view);
            _shellWasReadable = DeadAirHighAimLayout.ShellReadable(LastProjection, _shellWasReadable);
            var turnTell = !preview && frame.Kind == DeadAirThreat.Reverse &&
                frame.Age < DeadAirCounterplay.ReverseOut + DeadAirCounterplay.ReverseHold + .095f;
            var edgeAlpha = preview ? Mathf.Lerp(.66f, .89f, Mathf.Clamp01(show.Progress)) : .79f;
            LastDangerPosition = DeadAirHighAimLayout.DangerPoint(frame, show.Center, show.Radius,
                _view.transform.position, preview);
            if (!_shellWasReadable) EdgePoint(_view, LastDangerPosition, shape, edgeAlpha);
            else if (_edgeCanvas != null) _edgeCanvas.enabled = false;

            if ((preview || turnTell) && TryMount(_view, frame.Origin, out var anchor))
            {
                if (_worldCanvas == null) BuildWorld();
                _worldCanvas.worldCamera = _view;
                _physical.SetPositionAndRotation(anchor, _view.transform.rotation);
                _worldInk.Paint(shape, Vector2.zero, edgeAlpha, pointer: false);
                _worldCanvas.enabled = true;
            }
            else if (_worldCanvas != null) _worldCanvas.enabled = false;
        }

        private bool TryMount(Camera cam, Vector3 origin, out Vector3 anchor)
        {
            anchor = default;
            var center = cam.WorldToViewportPoint(origin);
            if (center.z <= 1f || center.x < .04f || center.x > .96f || center.y < .04f || center.y > .96f) return false;
            var view = cam.transform;
            // Put a short, depth-tested instrument on a real art shoulder, not on the beat core.
            var eyeSide = (view.position - origin).normalized;
            var right = _rightMount == null ? origin + view.right * 1.15f : _rightMount.position;
            var left = _leftMount == null ? origin - view.right * 1.15f : _leftMount.position;
            right += view.up * .24f + eyeSide * .35f;
            left += view.up * .24f + eyeSide * .35f;
            var r = PlaqueFits(cam, right, center);
            var l = PlaqueFits(cam, left, center);
            if (!_usingLeftMount && r || !l && r) { _usingLeftMount = false; anchor = right; return true; }
            if (l) { _usingLeftMount = true; anchor = left; return true; }
            var sign = center.x < .71f ? 1f : -1f;
            // Far fallback hangs just over a distinct side of the source; never place it over the reticle.
            var offset = Mathf.Clamp(center.z * .065f, .90f, 2.10f);
            anchor = origin + view.right * (offset * sign) + view.up * .19f + eyeSide * .37f;
            return PlaqueFits(cam, anchor, center);
        }

        private static bool PlaqueFits(Camera cam, Vector3 sample, Vector3 core)
        {
            var p = cam.WorldToViewportPoint(sample);
            return p.z > .5f && p.x >= .05f && p.x <= .95f && p.y >= .08f && p.y <= .92f &&
                new Vector2(p.x - core.x, p.y - core.y).sqrMagnitude >= .00122f &&
                new Vector2(p.x - .5f, p.y - .5f).sqrMagnitude > .00105f;
        }

        private void EdgePoint(Camera cam, Vector3 point, DeadAirHighMark shape, float alpha)
        {
            if (_edgeCanvas == null) BuildEdge();
            var local = cam.transform.InverseTransformPoint(point);
            var screen = DeadAirHighAimLayout.Edge(local, Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f),
                cam.aspect, out var direction);
            LastLocator = screen;
            _edgeInk.rectTransform.anchorMin = _edgeInk.rectTransform.anchorMax = screen;
            _edgeInk.Paint(shape, direction, alpha, pointer: true);
            _edgeCanvas.enabled = true;
        }

        private void BuildWorld()
        {
            var go = new GameObject("Source flank badge", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            _worldCanvas = go.GetComponent<Canvas>();
            _worldCanvas.renderMode = RenderMode.WorldSpace;
            _physical = go.transform;
            _physical.localScale = Vector3.one * .020f;
            var rt = (RectTransform)_physical;
            rt.sizeDelta = new Vector2(32f, 32f);
            _worldInk = MakeGlyph(go.transform, 31f);
        }

        private void BuildEdge()
        {
            var go = new GameObject("Peripheral hazard locator", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            _edgeCanvas = go.GetComponent<Canvas>();
            _edgeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _edgeCanvas.overrideSorting = true;
            _edgeCanvas.sortingOrder = 15970; // Below the rhythm curtain and its clean center rails.
            var scale = go.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1920f, 1080f);
            scale.matchWidthOrHeight = .5f;
            _edgeInk = MakeGlyph(go.transform, 43f);
        }

        private static DeadAirCueGlyph MakeGlyph(Transform parent, float size)
        {
            var item = new GameObject("Acoustic stamp", typeof(RectTransform), typeof(CanvasRenderer));
            var target = (RectTransform)item.transform;
            target.SetParent(parent, false);
            target.anchorMin = target.anchorMax = Vector2.one * .5f;
            target.anchoredPosition = Vector2.zero;
            target.sizeDelta = Vector2.one * size;
            var paint = item.AddComponent<DeadAirCueGlyph>();
            paint.raycastTarget = false;
            return paint;
        }

        private void Hide()
        {
            LastShape = DeadAirHighMark.None;
            LastProjection = default;
            if (_worldCanvas != null) _worldCanvas.enabled = false;
            if (_edgeCanvas != null) _edgeCanvas.enabled = false;
        }

        private void OnDisable() => Hide();
    }

    internal sealed class DeadAirCueGlyph : MaskableGraphic
    {
        private DeadAirHighMark _shape;
        private Vector2 _direction;
        private float _alpha;
        private bool _pointer;

        internal void Paint(DeadAirHighMark shape, Vector2 direction, float opacity, bool pointer)
        {
            if (_shape == shape && Vector2.SqrMagnitude(direction - _direction) < .0015f &&
                Mathf.Abs(_alpha - opacity) < .026f && pointer == _pointer) return;
            _shape = shape; _direction = direction; _alpha = opacity; _pointer = pointer;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_shape == DeadAirHighMark.None) return;
            var warm = _shape == DeadAirHighMark.Sector ? new Color(1f, .77f, .52f) :
                _shape == DeadAirHighMark.Fold ? new Color(.99f, .56f, .65f) : new Color(.94f, .81f, 1f);
            var dark = _pointer ? new Color(.091f, .042f, .021f, _alpha * .98f) : new Color(.047f, .041f, .071f, _alpha * .94f);
            var danger = new Color(1f, .66f, .25f, _alpha);
            warm.a = _alpha;
            var ivory = new Color(.99f, .94f, .87f, _alpha * .93f);
            var x = Vector2.right;
            var y = Vector2.up;
            // Instrument plate: sparse outline, no text and never a full HUD panel.
            var w = rectTransform.rect.width * .42f;
            var h = rectTransform.rect.height * .37f;
            Quad(mesh, new(-w,-h), new(w,-h), new(w,h), new(-w,h), dark);
            Stroke(mesh, new(-w,-h), new(-w,-h + 4f), 1.15f, warm);
            Stroke(mesh, new(w,h), new(w,h - 4f), 1.15f, warm);
            if (_pointer)
            {
                Stroke(mesh, new(-w,-h), new(-w+9f,-h), 2.1f, danger);
                Stroke(mesh, new(w,h), new(w-9f,h), 2.1f, danger);
                Stroke(mesh, new(-w,+h), new(-w,+h-6f), 1.7f, danger);
                Stroke(mesh, new(w,-h), new(w,-h+6f), 1.7f, danger);
            }
            if (_shape == DeadAirHighMark.Echo)
            {
                Diamond(mesh, -3f * x, 6.4f, warm);
                Diamond(mesh, 4.7f * x, 4.4f, ivory);
            }
            else if (_shape == DeadAirHighMark.Sector)
            {
                for (var i = -1; i <= 1; i++)
                    Stroke(mesh, new Vector2(i * 5.3f - 3.1f, -5.7f), new Vector2(i * 5.3f + 3.1f, 5.7f),
                        i == 0 ? 2.55f : 1.90f, i == 0 ? ivory : warm);
            }
            else if (_shape == DeadAirHighMark.Returning)
            {
                Stroke(mesh, new(-8.1f, 5.4f), new(-2.2f, .1f), 2f, warm);
                Stroke(mesh, new(-8.1f, -5.4f), new(-2.2f, .1f), 2f, warm);
                Stroke(mesh, new(8.1f, 5.4f), new(2.2f, .1f), 2f, ivory);
                Stroke(mesh, new(8.1f, -5.4f), new(2.2f, .1f), 2f, ivory);
            }
            else
            {
                var block = 4.1f;
                Quad(mesh, -8.1f*x - block*y, -2f*x - block*y, -2f*x + block*y, -8.1f*x + block*y, warm);
                Quad(mesh, 2f*x - block*y, 8.1f*x - block*y, 8.1f*x + block*y, 2f*x + block*y, ivory);
            }
            if (!_pointer) return;
            var d = _direction.sqrMagnitude > .5f ? _direction : Vector2.down;
            var s = new Vector2(-d.y, d.x);
            // EX-01's existing danger language: a localized amber pointing head, visually
            // distinct from the soft cyan open-bracket meaning on the actual shell.
            var head = d * 29.5f;
            var back = d * 20.5f;
            Stroke(mesh, back + s * 6.8f, head, 2.6f, danger);
            Stroke(mesh, back - s * 6.8f, head, 2.6f, danger);
            Stroke(mesh, d * 16.9f + s * 4.9f, d * 22.4f, 1.45f, ivory);
            Stroke(mesh, d * 16.9f - s * 4.9f, d * 22.4f, 1.45f, ivory);
        }

        private static void Diamond(VertexHelper mesh, Vector2 center, float radius, Color color)
        {
            Stroke(mesh, center + radius * Vector2.up, center + radius * Vector2.right, 1.42f, color);
            Stroke(mesh, center + radius * Vector2.right, center - radius * Vector2.up, 1.42f, color);
            Stroke(mesh, center - radius * Vector2.up, center - radius * Vector2.right, 1.42f, color);
            Stroke(mesh, center - radius * Vector2.right, center + radius * Vector2.up, 1.42f, color);
        }

        private static void Stroke(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color color)
        {
            var side = new Vector2(a.y - b.y, b.x - a.x).normalized * (width * .5f);
            Quad(mesh, a-side,b-side,b+side,a+side,color);
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
        {
            var i = mesh.currentVertCount;
            mesh.AddVert(a, color, Vector2.zero); mesh.AddVert(b, color, Vector2.zero);
            mesh.AddVert(c, color, Vector2.zero); mesh.AddVert(d, color, Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2); mesh.AddTriangle(i,i+2,i+3);
        }
    }
}

