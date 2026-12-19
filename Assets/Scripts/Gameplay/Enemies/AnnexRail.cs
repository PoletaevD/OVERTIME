using UnityEngine;

namespace Overtime
{
    // One immutable route is shared by all snapshots of a commitment. The
    // renderer and the carriage sample these same spans; never chase a moving aim.
    internal sealed class AnnexRail
    {
        internal readonly struct Knot
        {
            internal readonly Pose Pose;
            internal readonly float Run;
            internal readonly Vector3 Stripe;

            internal Knot(Pose pose, float run, Vector3 stripe)
            {
                Pose = pose;
                Run = run;
                Stripe = stripe;
            }
        }

        private readonly Knot[] _keys;
        internal int Count => _keys.Length;
        internal float Length => _keys[Count - 1].Run;
        internal bool Banked { get; }
        internal Knot this[int index] => _keys[index];

        private AnnexRail(Knot[] scratch, int used)
        {
            _keys = new Knot[used];
            System.Array.Copy(scratch, _keys, used);
            for (var i = 1; i < used; ++i)
                if (Vector3.Dot(_keys[i].Pose.up, _keys[0].Pose.up) < .98f)
                {
                    Banked = true;
                    break;
                }
        }

        internal int Span(float distance)
        {
            var a = 0;
            var b = Count - 1;
            while (b - a > 1)
            {
                var j = (a + b) / 2;
                if (distance < _keys[j].Run) b = j;
                else a = j;
            }
            return a;
        }

        internal Pose At(float distance)
        {
            var i = Span(distance);
            var u = Mathf.InverseLerp(_keys[i].Run, _keys[i + 1].Run, distance);
            var a = _keys[i].Pose;
            var b = _keys[i + 1].Pose;
            return new Pose(Vector3.Lerp(a.position, b.position, u), Quaternion.Slerp(a.rotation, b.rotation, u));
        }

        internal sealed class Probe
        {
            private readonly float _seat;
            private readonly float _bankLift;
            private readonly System.Func<Pose, bool> _extraClearance;
            private const float Radius = .89f;
            private const float Spacing = .37f;
            private const int Corners = 3;
            private readonly Knot[] _keys = new Knot[124];
            private readonly BoxCollider _box;
            private readonly Transform _room;
            private readonly int _mask;
            private int _count;
            private int _stable;
            private Vector3 Half => .5f * _box.size - new Vector3(.01f,.025f,.01f);

            internal Probe(SecurityEnemy actor, float seat = SecurityEnemy.AxleSeat,
                System.Func<Pose, bool> extraClearance = null, float bankLift = .145f)
            {
                _seat = seat;
                _extraClearance = extraClearance;
                _bankLift = bankLift;
                _box = (BoxCollider)actor.Body;
                _room = actor.transform.parent;
                _mask = actor.GeometryMask;
            }

            internal bool Valid(Pose next, bool bend)
            {
                return Foot(next, bend, out _) && (_extraClearance == null || _extraClearance(next)) &&
                    !Physics.CheckBox(next.position + next.rotation * _box.center, Half, next.rotation, _mask, QueryTriggerInteraction.Ignore);
            }

            private bool Foot(Pose pose, bool bend, out RaycastHit point)
            {
                var normal = pose.rotation * Vector3.up;
                var reach = bend ? _seat + 1.02f + (_bankLift - .145f) * 1.5f : _seat + .06f;
                return Physics.Raycast(pose.position, -normal, out point, reach, _mask, QueryTriggerInteraction.Ignore)
                    && point.transform.IsChildOf(_room) && Vector3.Dot(point.normal, normal) > (bend ? .61f : .98f)
                    && point.distance > _seat - .04f;
            }

            private bool Add(Pose next, bool bend)
            {
                if (_count >= _keys.Length || !Foot(next, bend, out var support) || _extraClearance != null && !_extraClearance(next))
                {
                    return false;
                }
                var run = 0f;
                if (_count != 0)
                {
                    var previous = _keys[_count - 1];
                    var delta = next.position - previous.Pose.position;
                    if (delta.sqrMagnitude < .000001f) return true;
                    // Do not sweep a frozen, unrotated box through a bank. A
                    // subspan checks the actual interpolated support and chassis.
                    if (Quaternion.Angle(previous.Pose.rotation, next.rotation) > .01f)
                    {
                        if (!Valid(new Pose(Vector3.Lerp(previous.Pose.position, next.position, .5f),
                            Quaternion.Slerp(previous.Pose.rotation, next.rotation, .5f)), true)) return false;
                    }
                    else if (Physics.BoxCast(previous.Pose.position + previous.Pose.rotation * _box.center, Half,
                        delta.normalized, previous.Pose.rotation, delta.magnitude, _mask, QueryTriggerInteraction.Ignore) ||
                        _extraClearance != null && !_extraClearance(new Pose(Vector3.Lerp(previous.Pose.position, next.position, .5f), next.rotation)))
                    {
                        return false;
                    }
                    run = previous.Run + delta.magnitude;
                }
                if (Physics.CheckBox(next.position + next.rotation * _box.center, Half, next.rotation, _mask,
                    QueryTriggerInteraction.Ignore)) return false;
                _keys[_count++] = new Knot(next, run, support.point + support.normal * .046f);
                if (!bend) _stable = _count;
                return true;
            }

            private bool Bend(Pose from, RaycastHit wall, float incidence)
            {
                var up = from.rotation * Vector3.up;
                var ahead = from.rotation * Vector3.forward;
                var start = from.position + ahead * (wall.distance - (_seat + Radius) / incidence);
                if (Vector3.Dot(start - from.position, ahead) < -.002f ||
                    !Add(new Pose(start, from.rotation), false)) return false;
                // A constant-radius fillet, with tangential velocity conserved
                // along the crease. All points stay seated on one of the two faces.
                var center = start + up * Radius;
                var bank = Quaternion.FromToRotation(up, wall.normal);
                var along = Vector3.ProjectOnPlane(ahead, wall.normal) * (.5f * Mathf.PI * Radius / incidence);
                for (var j = 1; j <= 12; ++j)
                {
                    var u = j / 12f;
                    var turn = Quaternion.Slerp(Quaternion.identity, bank, u);
                    // Lift the front axle before the underside meets the seam.
                    // A point-sized fillet clips a rectangular body near either end.
                    var lift = _bankLift * Mathf.Min(1f, 2.7f * Mathf.Sin(Mathf.PI * u));
                    var next = new Pose(center - turn * up * (Radius - lift) + along * u, turn * from.rotation);
                    if (!Add(next, j != 12)) return false;
                }
                return true;
            }

            internal float Scan(Pose start, float limit) => ScanRoute(start, limit, true);
            internal float ScanFlat(Pose start, float limit) => ScanRoute(start, limit, false);

            private float ScanRoute(Pose start, float limit, bool banks)
            {
                _count = _stable = 0;
                if (!Add(start, false)) return 0f;
                var corners = 0;
                while (_count < _keys.Length)
                {
                    var prev = _keys[_count - 1];
                    var left = limit - prev.Run;
                    if (left < .02f) break;
                    var dir = prev.Pose.rotation * Vector3.forward;
                    var step = Mathf.Min(Spacing, left);
                    if (banks && Physics.Raycast(prev.Pose.position, dir, out var wall, 2.85f, _mask, QueryTriggerInteraction.Ignore))
                    {
                        var incidence = Vector3.Dot(-dir, wall.normal);
                        var perpendicular = Mathf.Abs(Vector3.Dot(prev.Pose.rotation * Vector3.up, wall.normal)) < .018f;
                        if (perpendicular && incidence >= .79f && wall.distance <= (_seat + Radius) / incidence + step)
                        {
                            if (++corners > Corners || left < 2.35f || !wall.transform.IsChildOf(_room) ||
                                !Bend(prev.Pose, wall, incidence)) break;
                            continue;
                        }
                    }
                    var next = new Pose(prev.Pose.position + dir * step, prev.Pose.rotation);
                    if (!Foot(new Pose(prev.Pose.position + dir * (.5f * step), prev.Pose.rotation), false, out _) ||
                        !Add(next, false)) break;
                }
                // Failed partial turns are not traversable or advertised.
                _count = _stable;
                return _count > 1 ? _keys[_count - 1].Run : 0f;
            }

            internal AnnexRail Keep() => _count > 1 ? new AnnexRail(_keys, _count) : null;

            // Prefer a supported approach rather than a straight-line chase
            // into a wall. End on a flat span, never balancing mid-corner.
            internal float Nearest(Vector3 target, out int used)
            {
                used = 0;
                var best = float.PositiveInfinity;
                for (var n = 1; n < _count; ++n)
                {
                    var point = _keys[n];
                    var gap = Vector3.Distance(target, point.Pose.position);
                    var score = Mathf.Max(0f, gap - 2.25f) + .065f * point.Run;
                    if (score >= best || !Foot(point.Pose, false, out _)) continue;
                    if (Physics.Linecast(point.Pose.position, target, _mask, QueryTriggerInteraction.Ignore)) score += 1.65f;
                    if (score >= best) continue;
                    best = score;
                    used = n + 1;
                }
                return best;
            }

            internal int FirstStance(System.Func<Pose, bool> accept, float before)
            {
                for (var n = 1; n < _count && _keys[n].Run < before; ++n)
                    if (Foot(_keys[n].Pose, false, out _) && accept(_keys[n].Pose))
                        return n + 1;
                return 0;
            }

            internal bool CanTurn(Pose from, Quaternion to)
            {
                var steps = Mathf.Max(1, Mathf.CeilToInt(Quaternion.Angle(from.rotation, to) / 16f));
                for (var i = 1; i <= steps; ++i)
                    if (!Valid(new Pose(from.position, Quaternion.Slerp(from.rotation, to, i / (float)steps)), false))
                        return false;
                return true;
            }

            internal bool CanCrossFloor(Vector3 from, Vector3 to)
            {
                var delta = to - from;
                if (delta.sqrMagnitude < .00001f) return false;
                var rotation = Quaternion.LookRotation(delta, Vector3.up);
                var distance = delta.magnitude;
                if (!Valid(new Pose(from, rotation), false) || !Valid(new Pose(to, rotation), false) ||
                    Physics.BoxCast(from + rotation * _box.center, Half, delta / distance, rotation, distance,
                        _mask, QueryTriggerInteraction.Ignore))
                    return false;
                var steps = Mathf.CeilToInt(distance / Spacing);
                for (var i = 1; i < steps; ++i)
                    if (!Foot(new Pose(Vector3.Lerp(from, to, i / (float)steps), rotation), false, out _))
                        return false;
                return true;
            }

            internal AnnexRail Keep(int count) => count > 1 && count <= _count ? new AnnexRail(_keys, count) : null;
        }
    }
}
