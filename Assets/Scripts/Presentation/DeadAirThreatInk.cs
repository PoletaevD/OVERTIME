using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Overtime
{
    // Geometry only; hazard windows and contact shapes live in DeadAirCounterplay.
    // Separate forecast and active buffers prevent Show(None) from erasing a live forecast.
    internal static class DeadAirThreatInkLayout
    {
        internal enum Fold { Out, Hold, In, Residue }
        internal const float SectorNear = 1.65f;
        internal const float SectorFar = 9.15f;
        internal const float FoldHalfWidth = .42f;
        internal const float ForecastSectorGap = DeadAirThreatRules.GapHalfAngle - DeadAirCounterplay.SectorTurn;
        internal const float ForecastFoldGap = DeadAirThreatRules.GapHalfAngle - DeadAirCounterplay.ReverseTurn;
        internal const float SafePaintInset = 4f;

        internal static float GapDegrees(DeadAirThreat kind, bool warning)
        {
            if (!warning) return DeadAirThreatRules.GapHalfAngle;
            return kind == DeadAirThreat.Sector ? ForecastSectorGap : ForecastFoldGap;
        }

        internal static Fold FoldAt(float age)
        {
            if (age <= DeadAirCounterplay.ReverseOut) return Fold.Out;
            if (age < DeadAirCounterplay.ReverseOut + DeadAirCounterplay.ReverseHold) return Fold.Hold;
            return age <= DeadAirCounterplay.ReverseFinish ? Fold.In : Fold.Residue;
        }

        internal static float EchoAngle(float body) => DeadAirCounterplay.EchoRadius / body;

        internal static float EchoContract(float age, float body)
        {
            var progress = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(DeadAirCounterplay.EchoObserve, DeadAirCounterplay.EchoStrike, age));
            return Mathf.Lerp(EchoAngle(body) * .79f, .27f / body, progress);
        }

        internal static bool IsInk(DeadAirThreat kind) =>
            kind is DeadAirThreat.Sector or DeadAirThreat.Reverse or DeadAirThreat.Echo;
    }

    internal sealed class DeadAirThreatInk : IDisposable
    {
        private const float Inset = .14f;
        private const float ShellLift = 1.64f;
        private const int MeshBudget = 5800;
        private static readonly Color s_edge = new(.035f, .012f, .024f, .92f);
        private static readonly Color s_sector = new(1.70f, .69f, .22f, .89f);
        private static readonly Color s_fold = new(1.61f, .31f, .60f, .86f);
        private static readonly Color s_back = new(1.31f, .66f, 1.70f, .87f);
        private static readonly Color s_hold = new(.62f, .56f, .77f, .68f);
        private static readonly Color s_echo = new(1.49f, .76f, 1.53f, .92f);
        private static readonly Color s_open = new(.39f, 1.07f, .98f, .75f);
        private readonly Material _material;
        private readonly Film _forecast, _active;
        private readonly DeadAirHighAimCues _highAim;
        internal bool ForecastVisible => _forecast != null && _forecast.Visible;
        internal bool ActiveVisible => _active != null && _active.Visible;

        internal bool TryWarningPosition(DeadAirThreat kind, out Vector3 world)
        {
            world = default;
            return _highAim != null && _highAim.TryWarningPosition(kind, out world);
        }

        internal DeadAirThreatInk(Transform parent)
        {
            var shader = Resources.Load<Shader>("DeadAir/DA_HazardInk");
            if (shader == null || !shader.isSupported) return;
            _material = new Material(shader) { hideFlags = HideFlags.DontSave, name = "DEAD AIR / contrast ink" };
            _forecast = new Film(parent, _material, "Hazard ink / prefire");
            _active = new Film(parent, _material, "Hazard ink / front");
            _highAim = DeadAirHighAimCues.Attach(parent, _forecast, _active);
        }

        internal bool Warn(in DeadAirThreatFrame frame, Vector3 center, float radius, float progress)
        {
            if (_forecast == null || !DeadAirThreatInkLayout.IsInk(frame.Kind)) { HideWarning(); return false; }
            var eyeHint = (frame.Target - center).normalized;
            var worker = _forecast;
            worker.Begin(center, radius);
            switch (frame.Kind)
            {
                case DeadAirThreat.Sector:
                    Sector(worker, frame, eyeHint, true, progress);
                    break;
                case DeadAirThreat.Reverse:
                    Foldback(worker, frame, eyeHint, true, progress);
                    break;
                case DeadAirThreat.Echo:
                    EchoFirst(worker, frame, center, progress);
                    break;
            }
            worker.Submit();
            if (worker.Visible) _highAim.Warn(frame, center, radius, progress);
            return worker.Visible;
        }

        internal bool Show(in DeadAirThreatFrame frame, Vector3 center, float radius, Vector3 eye)
        {
            if (_active == null || !DeadAirThreatInkLayout.IsInk(frame.Kind)) { HideActive(); return false; }
            var eyeRadial = (eye - center).normalized;
            var worker = _active;
            worker.Begin(center, radius);
            switch (frame.Kind)
            {
                case DeadAirThreat.Sector:
                    Sector(worker, frame, eyeRadial, false, 1f);
                    break;
                case DeadAirThreat.Reverse:
                    Foldback(worker, frame, eyeRadial, false, 1f);
                    break;
                case DeadAirThreat.Echo:
                    EchoSecond(worker, frame);
                    break;
            }
            worker.Submit();
            _highAim.Attack(frame, center, radius);
            return true;
        }

        private static void Sector(Film film, in DeadAirThreatFrame frame, Vector3 eye, bool warning, float progress)
        {
            var body = DeadAirThreatRules.RadiusOf(frame);
            var first = DeadAirThreatInkLayout.SectorNear / body;
            var last = DeadAirThreatInkLayout.SectorFar / body;
            var open = DeadAirThreatInkLayout.GapDegrees(frame.Kind, warning) * Mathf.Deg2Rad;
            var basis = warning ? frame.Gap : DeadAirCounterplay.GapAt(frame, frame.Age);
            var page = warning ? Mathf.Lerp(.66f, 1f, progress) :
                1f - Mathf.InverseLerp(DeadAirCounterplay.SectorEnd, DeadAirCounterplay.SectorEnd + .16f, frame.Age);
            var dangerous = !warning && frame.Age >= DeadAirCounterplay.SectorStart && frame.Age <= DeadAirCounterplay.SectorEnd;
            var sign = frame.Token % 2 == 0 ? 1f : -1f;
            var sweepAngle = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(DeadAirCounterplay.SectorStart, DeadAirCounterplay.SectorEnd, frame.Age));
            film.ArcFrame(frame.Pole, basis, body);
            for (var side = 0; side < 2; side++)
            {
                var min = side * Mathf.PI + open;
                var max = (side + 1) * Mathf.PI - open;
                var edge = Opacity(s_sector, page);
                film.Arc(first, last, min, max, Opacity(new Color(.41f, .11f, .09f, dangerous ? .58f : .38f), page), 30);
                film.Rail(first, min, max, .30f, edge, 30);
                film.Rail(last, min, max, .39f, edge, 30);
                film.Gate(first, last, min, max, .40f, edge);
                // Interrupted slanted bars inside the real danger footprint, not a tracing line.
                for (var j = 0; j < 5; j++)
                {
                    var x = Mathf.Lerp(min, max, (j + .5f) / 5f);
                    var y = Mathf.Lerp(first, last, .47f);
                    var along = sign * .085f;
                    var width = (j == Mathf.Clamp(Mathf.FloorToInt((sign > 0f ? sweepAngle : 1f - sweepAngle) * 5), 0, 4) && dangerous ? .44f : .28f) /
                        Mathf.Max(1f, body * Mathf.Sin(y));
                    film.Square(y, x, .63f / body, width, along, Opacity(edge, j % 2 == 0 ? .79f : .53f));
                }
                film.Beacons(last, min, max, eye, edge, false);
            }
            film.Openings(first, last, open, Opacity(s_open, page * .76f));
        }

        private static void Foldback(Film film, in DeadAirThreatFrame frame, Vector3 eye, bool warning, float progress)
        {
            var body = DeadAirThreatRules.RadiusOf(frame);
            var stage = DeadAirThreatInkLayout.FoldAt(frame.Age);
            var returning = !warning && stage == DeadAirThreatInkLayout.Fold.In;
            var held = !warning && stage is DeadAirThreatInkLayout.Fold.Hold or DeadAirThreatInkLayout.Fold.Residue;
            var y = warning ? DeadAirThreatRules.AimAngle(frame) : DeadAirThreatRules.RingAngle(frame);
            var band = (warning ? .60f : DeadAirThreatInkLayout.FoldHalfWidth) / body;
            var open = DeadAirThreatInkLayout.GapDegrees(frame.Kind, warning) * Mathf.Deg2Rad;
            var basis = warning ? frame.Gap : DeadAirCounterplay.GapAt(frame, frame.Age);
            var color = returning ? s_back : held ? s_hold : s_fold;
            var power = warning ? Mathf.Lerp(.58f, .85f, progress) : stage == DeadAirThreatInkLayout.Fold.Residue ?
                .50f * (1f - Mathf.InverseLerp(DeadAirCounterplay.ReverseFinish, DeadAirThreatRules.Duration(frame), frame.Age)) :
                stage == DeadAirThreatInkLayout.Fold.Hold ? .66f : 1f;
            var contour = Opacity(color, power);
            film.ArcFrame(frame.Pole, basis, body);
            for (var side = 0; side < 2; side++)
            {
                var from = side * Mathf.PI + open;
                var to = (side + 1) * Mathf.PI - open;
                if (!held) film.Arc(y - band, y + band, from, to, Opacity(color, power * .47f), 26);
                if (!held)
                {
                    film.Rail(y - band, from, to, .19f, contour, 26);
                    film.Rail(y + band, from, to, .26f, contour, 26);
                }
                var marks = Mathf.Clamp(Mathf.FloorToInt((to - from) * film.ShellRadius * Mathf.Sin(y) / .86f), 3, 17);
                for (var index = 0; index < marks; ++index)
                {
                    var x = Mathf.Lerp(from, to, (index + .5f) / marks);
                    var w = (to - from) / marks * .28f;
                    if (returning)
                        film.Chevron(y, x, w, band * .82f, -1, contour);
                    else
                        film.Square(y, x, held ? band * .24f : band * .79f, w, 0f, contour);
                }
                if (!held) film.Beacons(y, from, to, eye, contour, returning);
            }
            film.Openings(y - band - .16f / body, y + band + .16f / body, open, Opacity(s_open, power * .68f));
        }

        private static void EchoFirst(Film film, in DeadAirThreatFrame frame, Vector3 center, float progress)
        {
            // The first location is captured by the encounter. Do not draw the delayed target
            // until the second position actually exists, and never connect either to the boss.
            var point = (frame.Target - center).normalized;
            if (point.sqrMagnitude < .5f) return;
            var body = DeadAirThreatRules.RadiusOf(frame);
            film.ArcFrame(point, GravityFrame.Tangent(Vector3.right, point), body);
            var radius = 1.05f / body;
            var edge = Opacity(s_sector, Mathf.Lerp(.52f, .77f, progress));
            for (var i = 0; i < 4; i++)
            {
                var at = i * Mathf.PI * .5f;
                film.Rail(radius, at + .10f, at + 1.22f, .18f, edge, 10);
                film.Square(radius, at, .30f / body, .12f, 0f, edge);
            }
        }

        private static void EchoSecond(Film film, in DeadAirThreatFrame frame)
        {
            if (frame.Age < DeadAirCounterplay.EchoObserve || frame.Echo.sqrMagnitude < .5f) return;
            var body = DeadAirThreatRules.RadiusOf(frame);
            var clean = DeadAirThreatInkLayout.EchoAngle(body);
            var after = Mathf.InverseLerp(DeadAirCounterplay.EchoStrike,
                DeadAirCounterplay.EchoStrike + DeadAirCounterplay.EchoRecovery, frame.Age);
            if (after >= .998f) return;
            film.ArcFrame(frame.Echo, GravityFrame.Tangent(Vector3.right, frame.Echo), body);
            if (after > 0f)
            {
                var ink = Opacity(s_echo, (1f - after) * (1f - after));
                var radius = Mathf.Lerp(clean, clean + .54f / body, after);
                for (var i = 0; i < 6; i++)
                    film.Rail(radius, i * Mathf.PI / 3f + .07f, (i + 1) * Mathf.PI / 3f - .07f, .20f, ink, 10);
                return;
            }
            var rim = Opacity(s_echo, .93f);
            var contract = DeadAirThreatInkLayout.EchoContract(frame.Age, body);
            film.Arc(.006f, clean, 0f, Mathf.PI * 2f, new Color(.19f, .060f, .19f, .42f), 48);
            for (var i = 0; i < 8; i++)
            {
                var a = i * Mathf.PI * .25f;
                film.Rail(clean, a + .055f, a + .72f, .32f, rim, 10);
                film.Rail(contract, a + .10f, a + .66f, .17f, Opacity(s_echo, .80f), 8);
                if (i % 2 == 0)
                    film.Riser(clean, a + .10f, .56f, .54f, rim, true);
            }
        }

        private static Color Opacity(Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            return color;
        }

        internal void HideWarning()
        {
            _forecast?.Hide();
            _highAim?.ClearWarning();
        }

        internal void HideActive()
        {
            _active?.Hide();
            _highAim?.ClearAttack();
        }

        public void Dispose()
        {
            if (_highAim != null) Object.Destroy(_highAim.gameObject);
            _forecast?.Dispose();
            _active?.Dispose();
            if (_material != null) Object.Destroy(_material);
        }

        private sealed class Film : IDisposable, IDeadAirCueInk
        {
            private readonly Mesh _mesh;
            private readonly MeshRenderer _draw;
            private readonly int[] _index = new int[MeshBudget];
            private readonly Vector3[] _vertex = new Vector3[MeshBudget];
            private readonly Color[] _ink = new Color[MeshBudget];
            private Vector3 _axis, _basis, _side;
            private float _body;
            private int _count;
            private Bounds _bounds;
            internal bool Visible => _draw.enabled;
            internal float ShellRadius { get; private set; }

            internal Film(Transform parent, Material material, string label)
            {
                var item = new GameObject(label);
                item.transform.SetParent(parent, false);
                _mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave };
                _mesh.MarkDynamic();
                item.AddComponent<MeshFilter>().sharedMesh = _mesh;
                _draw = item.AddComponent<MeshRenderer>();
                _draw.sharedMaterial = material;
                _draw.shadowCastingMode = ShadowCastingMode.Off;
                _draw.receiveShadows = false;
                _draw.lightProbeUsage = LightProbeUsage.Off;
                _draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _draw.allowOcclusionWhenDynamic = false;
                _draw.enabled = false;
                for (var i = 0; i < _index.Length; ++i) _index[i] = i;
            }

            internal void Begin(Vector3 center, float radius)
            {
                _draw.transform.SetPositionAndRotation(center, Quaternion.identity);
                ShellRadius = radius - Inset;
                _bounds = new Bounds(Vector3.zero, Vector3.one * radius * 2.03f);
                _count = 0;
            }

            internal void ArcFrame(Vector3 axis, Vector3 basis, float body)
            {
                _axis = axis.normalized;
                _basis = GravityFrame.Tangent(basis, _axis);
                _side = Vector3.Cross(_axis, _basis);
                _body = body;
            }

            private Vector3 Point(float y, float x, float lift)
            {
                var t = Mathf.Max(.0008f, y);
                return (_axis * Mathf.Cos(t) + (_basis * Mathf.Cos(x) + _side * Mathf.Sin(x)) * Mathf.Sin(t)) * (ShellRadius - lift);
            }

            internal void Arc(float near, float far, float a, float b, Color color, int steps, float lift = 0f)
            {
                if (color.a < .012f || b <= a || far <= near) return;
                // Keep both axes curved; a radial chord across a 7.5m sector would hover
                // nearly 40cm off the wall and obscure the ground when sighted tangentially.
                var radial = Mathf.Max(1, Mathf.CeilToInt((far - near) / .084f));
                for (var j = 0; j < radial; j++)
                {
                    var y0 = Mathf.Lerp(near, far, j / (float)radial);
                    var y1 = Mathf.Lerp(near, far, (j + 1) / (float)radial);
                    for (var i = 0; i < steps; i++)
                    {
                        var x = Mathf.Lerp(a, b, i / (float)steps);
                        var nx = Mathf.Lerp(a, b, (i + 1) / (float)steps);
                        Quad(Point(y0, x, lift), Point(y1, x, lift), Point(y1, nx, lift), Point(y0, nx, lift), color);
                    }
                }
            }

            internal void Rail(float y, float a, float b, float metres, Color color, int steps)
            {
                var t = metres / _body * .5f;
                Arc(y - t * 1.63f, y + t * 1.63f, a, b, Opacity(s_edge, color.a), steps, .015f);
                Arc(y - t, y + t, a, b, color, steps, .032f);
            }

            internal void Gate(float first, float last, float min, float max, float width, Color color)
            {
                var half = width / Mathf.Max(1f, _body * Mathf.Sin((first + last) * .5f));
                Arc(first, last, min, min + half, Opacity(s_edge, color.a), 1, .014f);
                Arc(first, last, max - half, max, Opacity(s_edge, color.a), 1, .014f);
                Arc(first, last, min, min + half * .61f, color, 1, .029f);
                Arc(first, last, max - half * .61f, max, color, 1, .029f);
            }

            internal void Square(float y, float x, float rise, float width, float slip, Color color)
            {
                Quad(Point(y - rise, x - width, .038f), Point(y + rise, x - width + slip, .038f),
                    Point(y + rise, x + width + slip, .038f), Point(y - rise, x + width, .038f), color);
            }

            internal void Chevron(float y, float x, float w, float depth, int direction, Color color)
            {
                var tip = Point(y + direction * depth, x, .041f);
                var cut = Point(y + direction * depth * .17f, x, .042f);
                var tail = y - direction * depth;
                Quad(Point(tail, x - w, .040f), tip, cut, Point(tail, x - w * .62f, .041f), color);
                Quad(tip, Point(tail, x + w, .040f), Point(tail, x + w * .62f, .041f), cut, color);
            }

            internal void Openings(float first, float last, float opening, Color color)
            {
                // Inset four degrees so the coral danger never shares a cyan tread.
                // Both openings remain entirely empty in the middle.
                var inset = DeadAirThreatInkLayout.SafePaintInset * Mathf.Deg2Rad;
                for (var i = 0; i < 2; i++)
                {
                    var mid = Mathf.PI * i;
                    var a = mid - opening + inset;
                    var b = mid + opening - inset;
                    Rail(last, a, a + .11f, .125f, color, 5);
                    Rail(last, b - .11f, b, .125f, color, 5);
                    Gate(first, last, a - .06f, b + .06f, .13f, color);
                }
            }

            internal void Beacons(float y, float a, float b, Vector3 playerRadial, Color color, bool fold)
            {
                // Raised, shell-attached pylons only beside the closest dangerous parts.
                // They make a forward-looking player see the threshold without a HUD arrow.
                var around = playerRadial - _axis * Vector3.Dot(playerRadial, _axis);
                if (around.sqrMagnitude < .00001f) return;
                var at = Mathf.Atan2(Vector3.Dot(around, _side), Vector3.Dot(around, _basis));
                if (at < 0f) at += Mathf.PI * 2f;
                if (at < (a + b) * .5f - Mathf.PI) at += Mathf.PI * 2f;
                var x = Mathf.Clamp(at, a + .10f, b - .10f);
                var closest = Point(y, x, 0f).normalized;
                if (Vector3.Dot(closest, playerRadial) < Mathf.Cos(7.7f / _body)) return;
                var span = Mathf.Clamp(.97f / (_body * Mathf.Max(.15f, Mathf.Sin(y))), .12f, .33f);
                var x0 = Mathf.Clamp(x - span, a + .055f, b - .055f);
                var x1 = Mathf.Clamp(x + span, a + .055f, b - .055f);
                Riser(y, x0, .39f, ShellLift, color, fold);
                if (x1 - x0 > .10f) Riser(y, x1, .33f, ShellLift * .81f, Opacity(color, .79f), fold);
            }

            internal void Riser(float y, float x, float metres, float lift, Color color, bool split)
            {
                var w = Mathf.Min(.15f, metres / (_body * Mathf.Max(.055f, Mathf.Sin(y))) * .5f);
                var baseA = Point(y, x - w, .043f);
                var baseB = Point(y, x + w, .043f);
                var edge = Opacity(s_edge, color.a * .89f);
                var topA = Point(y, x - w, lift);
                var topB = Point(y, x + w, lift * (split ? .76f : 1f));
                Quad(baseA, baseB, topB, topA, edge);
                Quad(Point(y, x - w * .76f, lift * .40f), Point(y, x + w * .76f, lift * .40f),
                    Point(y, x + w * .76f, lift * (split ? .72f : .93f)), Point(y, x - w * .76f, lift * .93f), color);
                // A short white-hot top lip; the sides remain dark for contrast in the light show.
                Quad(topA, topB, Point(y, x + w, lift * (split ? .70f : .92f)),
                    Point(y, x - w, lift * .92f), Opacity(color, .93f));
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            {
                if (_count + 6 > _vertex.Length || color.a < .012f) return;
                var i = _count;
                _vertex[i] = a; _vertex[i+1] = b; _vertex[i+2] = c;
                _vertex[i+3] = a; _vertex[i+4] = c; _vertex[i+5] = d;
                for (var j = 0; j < 6; j++) _ink[i+j] = color;
                _count += 6;
            }

            internal void Submit()
            {
                if (_count == 0) { Hide(); return; }
                // Unity validates the previous index buffer during SetVertices; discard it
                // before shrinking. The reusable mesh, vertex layout and backing arrays stay.
                if (_count < _mesh.vertexCount)
                {
                    _mesh.Clear(keepVertexLayout: true);
                    _mesh.subMeshCount = 1;
                }
                _mesh.SetVertices(_vertex, 0, _count, MeshUpdateFlags.DontRecalculateBounds);
                _mesh.SetColors(_ink, 0, _count, MeshUpdateFlags.DontRecalculateBounds);
                _mesh.SetIndices(_index, 0, _count, MeshTopology.Triangles, 0, false);
                _mesh.bounds = _bounds;
                _draw.enabled = true;
            }

            public DeadAirInkInView Projection(Camera camera)
            {
                if (!_draw.enabled || _count < 6) return default;
                // Test the actual rendered geometry, not an arbitrary target center. Sampling
                // quad centroids caps work at 180 transforms without any per-frame allocations.
                var viewToClip = camera.projectionMatrix * camera.worldToCameraMatrix;
                var toClip = viewToClip * _draw.transform.localToWorldMatrix;
                var total = 0;
                var hits = 0;
                var lo = new Vector2(1f, 1f);
                var hi = Vector2.zero;
                var stride = 6 * Mathf.Max(1, Mathf.CeilToInt((_count / 6f) / 180f));
                for (var i = 0; i + 5 < _count; i += stride)
                {
                    var q = (_vertex[i] + _vertex[i+1] + _vertex[i+2] + _vertex[i+5]) * .25f;
                    var clip = toClip * new Vector4(q.x, q.y, q.z, 1f);
                    ++total;
                    if (clip.w <= .48f) continue;
                    var p = new Vector2(clip.x, clip.y) * (.5f / clip.w) + Vector2.one * .5f;
                    if (p.x < .037f || p.x > .963f || p.y < .057f || p.y > .934f) continue;
                    hits++;
                    lo = Vector2.Min(lo, p);
                    hi = Vector2.Max(hi, p);
                }
                return new DeadAirInkInView(hits, total, hits > 0 ? hi - lo : Vector2.zero);
            }

            internal void Hide() => _draw.enabled = false;

            public void Dispose()
            {
                if (_draw != null) Object.Destroy(_draw.gameObject);
                if (_mesh != null) Object.Destroy(_mesh);
            }
        }
    }
}

