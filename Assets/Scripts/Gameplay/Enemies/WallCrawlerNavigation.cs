using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal sealed class WallCrawlerNavigation
    {
        internal const float Clearance = 0.46f;
        private const float BodyRadius = 0.38f;
        private const float Step = 0.72f;
        private const int SearchBudget = 520;
        private const float Arrival = 0.015f;

        private static readonly Vector3[] s_axes =
        {
            Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back
        };

        private readonly struct Surface
        {
            internal readonly Vector3 Position;
            internal readonly Vector3 Up;
            internal readonly bool IsCorner;

            internal Surface(Vector3 position, Vector3 up, bool isCorner = false)
            {
                Position = position;
                Up = up;
                IsCorner = isCorner;
            }

            internal Surface(RaycastHit hit) : this(hit.point + hit.normal * Clearance, hit.normal)
            {
            }
        }

        private struct Node
        {
            internal Surface Surface;
            internal Surface Corner;
            internal int Parent;
            internal int PreviousInCell;
            internal float Cost;
        }

        private readonly List<Surface> _route = new();
        private readonly List<Node> _nodes = new(SearchBudget * 2);
        private readonly Dictionary<Vector3Int, int> _cells = new();
        private readonly List<(int Index, float Score)> _open = new();
        private int _next;
        private bool _canReplan;
        private float _refresh;
        private Vector3 _plannedTarget;
        private Vector3 _plannedUp;
        private LayerMask _geometry;

        internal void Reset()
        {
            _route.Clear();
            _next = 0;
            _refresh = 0f;
            _canReplan = true;
        }

        internal float Advance(Transform body, ref Vector3 supportUp, Vector3 target, Vector3 targetUp, float speed, float turn, float dt, LayerMask geometry)
        {
            _geometry = geometry;
            _refresh -= dt;
            var finished = _next >= _route.Count;
            var targetChanged = (_plannedTarget - target).sqrMagnitude > Step * Step
                || Vector3.Dot(_plannedUp, targetUp) < 0.9f;
            if ((finished || (_canReplan && targetChanged)) && _refresh <= 0f)
            {
                if (!FindSupport(body.position, supportUp, 0.9f, out var start))
                {
                    _refresh = 0.35f;
                    return 0f;
                }

                supportUp = start.Up;
                body.position = start.Position;
                var goal = ProbeSupport(target, targetUp, 4f, out var playerSurface)
                    ? playerSurface : new Surface(target, targetUp);
                Plan(start, goal);
                _plannedTarget = target;
                _plannedUp = targetUp;
                _refresh = _route.Count > 0 ? 0.55f : 0.30f;
            }

            if (_next >= _route.Count)
            {
                return 0f;
            }

            var waypoint = _route[_next];
            var before = body.position;
            var direction = waypoint.Position - before;
            var move = Vector3.ClampMagnitude(direction, speed * dt);
            if (!ClearSegment(before, before + move))
            {
                Reset();
                _refresh = 0.12f;
                return 0f;
            }

            var up = Vector3.RotateTowards(body.up, waypoint.Up, dt * 12f, 0f);
            var heading = Vector3.ProjectOnPlane(direction, up);
            if (heading.sqrMagnitude < 0.0025f)
            {
                heading = Quaternion.FromToRotation(body.up, up) * body.forward;
            }

            var transported = Quaternion.FromToRotation(body.up, up) * body.rotation;
            var rotation = Quaternion.RotateTowards(transported, Quaternion.LookRotation(heading, up), turn * dt);
            body.SetPositionAndRotation(before + move, rotation);
            _canReplan = false;
            if ((waypoint.Position - body.position).sqrMagnitude <= Arrival * Arrival)
            {
                body.position = waypoint.Position;
                _canReplan = !waypoint.IsCorner;
                if (_canReplan)
                {
                    supportUp = waypoint.Up;
                }
                _next++;
            }

            return Vector3.Distance(before, body.position);
        }

        private bool FindSupport(Vector3 point, Vector3 up, float reach, out Surface support)
        {
            if (ProbeSupport(point, up, reach, out support) && ClearSegment(point, support.Position))
            {
                return true;
            }

            var best = float.PositiveInfinity;
            foreach (var axis in s_axes)
            {
                if (!ProbeSupport(point, axis, reach, out var sample))
                {
                    continue;
                }

                var dist = (sample.Position - point).sqrMagnitude;
                if (dist < best && ClearSegment(point, sample.Position))
                {
                    support = sample;
                    best = dist;
                }
            }

            return best < float.PositiveInfinity;
        }

        private bool ProbeSupport(Vector3 point, Vector3 up, float reach, out Surface support)
        {
            if (Ray(point, -up, reach, out var hit) && Vector3.Dot(hit.normal, up) > 0.48f)
            {
                support = new Surface(hit);
                return true;
            }

            support = default;
            return false;
        }

        private void Plan(Surface start, Surface goal)
        {
            _route.Clear();
            _nodes.Clear();
            _cells.Clear();
            _open.Clear();
            _next = 0;
            _canReplan = true;
            Add(start, default, -1, 0f, goal);
            var best = 0;
            var bestEstimate = Estimate(start, goal);

            // Expand in the tangent plane of each contact so wall and ceiling nodes
            // use the same search as floor nodes.
            for (var visited = 0; visited < SearchBudget && _open.Count > 0; visited++)
            {
                var index = Pop();
                var node = _nodes[index];
                var estimate = Estimate(node.Surface, goal);
                if (estimate < bestEstimate)
                {
                    bestEstimate = estimate;
                    best = index;
                }

                if (estimate < Step * 0.62f)
                {
                    break;
                }

                var up = node.Surface.Up;
                var ahead = Vector3.ProjectOnPlane(goal.Position - node.Surface.Position, up);
                if (ahead.sqrMagnitude < 0.0025f)
                {
                    ahead = Vector3.Cross(up, Mathf.Abs(up.y) > 0.8f ? Vector3.right : Vector3.up);
                }

                ahead.Normalize();
                var right = Vector3.Cross(up, ahead);
                for (var side = 0; side < 8; side++)
                {
                    var angle = side * (Mathf.PI / 4f);
                    var direction = ahead * Mathf.Cos(angle) + right * Mathf.Sin(angle);
                    if (!FindNeighbor(node.Surface, direction, out var next, out var corner))
                    {
                        continue;
                    }

                    var cost = node.Cost + Vector3.Distance(node.Surface.Position, next.Position);
                    if (corner.Up != Vector3.zero)
                    {
                        cost = node.Cost + Vector3.Distance(node.Surface.Position, corner.Position)
                            + Vector3.Distance(corner.Position, next.Position);
                    }

                    Add(next, corner, index, cost, goal);
                }
            }

            for (var index = best; index > 0; index = _nodes[index].Parent)
            {
                var node = _nodes[index];
                _route.Add(node.Surface);
                if (node.Corner.Up != Vector3.zero)
                {
                    _route.Add(node.Corner);
                }
            }

            _route.Reverse();
        }

        private bool FindNeighbor(Surface current, Vector3 direction, out Surface next, out Surface corner)
        {
            var point = current.Position;
            var up = current.Up;
            corner = default;
            next = default;
            if (Ray(point, direction, Step + Clearance, out var wall)
                && Vector3.Dot(wall.normal, direction) < -0.5f)
            {
                // Inside edge. Climb far enough above the original face to leave room for the chassis.
                var raised = wall.point + up * (Step * 0.80f) + wall.normal * (Clearance + 0.08f);
                if (ProbeSupport(raised, wall.normal, 0.72f, out next) && Reachable(point, next))
                {
                    return true;
                }
            }

            var ahead = point + direction * Step;
            if (ProbeSupport(ahead + up * 0.38f, up, 1.09f, out next) && Reachable(point, next)
                && ProbeSupport(Vector3.Lerp(point, ahead, 0.5f) + up * 0.38f, up, 1.09f, out _))
            {
                return true;
            }

            // Outside edge. Find the side below the lip, then go around the lip
            // via a clearance point instead of cutting through the solid corner.
            var below = ahead + direction * 0.25f - up * (Clearance + 0.30f);
            if (!Ray(below, -direction, Step + 0.3f, out var edge)
                || Vector3.Dot(edge.normal, direction) < 0.52f || Mathf.Abs(Vector3.Dot(edge.normal, up)) > 0.6f)
            {
                return false;
            }

            next = new Surface(edge);
            corner = new Surface(next.Position + up * (Clearance + 0.30f), (up + next.Up).normalized, true);
            return Reachable(point, corner) && Reachable(corner.Position, next);
        }

        private bool Reachable(Vector3 from, Surface to)
        {
            return (to.Position - from).sqrMagnitude > 0.12f * 0.12f
                && !Physics.CheckSphere(to.Position, BodyRadius, _geometry, QueryTriggerInteraction.Ignore)
                && ClearSegment(from, to.Position);
        }

        private bool ClearSegment(Vector3 from, Vector3 to)
        {
            var delta = to - from;
            var length = delta.magnitude;
            return length < 0.001f || !Physics.SphereCast(from, BodyRadius, delta / length, out _, length, _geometry, QueryTriggerInteraction.Ignore);
        }

        private bool Ray(Vector3 from, Vector3 direction, float distance, out RaycastHit hit)
        {
            return Physics.Raycast(from, direction, out hit, distance, _geometry, QueryTriggerInteraction.Ignore);
        }

        private static float Estimate(Surface sample, Surface goal)
        {
            return Vector3.Distance(sample.Position, goal.Position) + (1f - Vector3.Dot(sample.Up, goal.Up)) * 0.46f;
        }

        private void Add(Surface surface, Surface corner, int parent, float cost, Surface goal)
        {
            var coord = surface.Position * 2.5f;
            var key = new Vector3Int(Mathf.RoundToInt(coord.x), Mathf.RoundToInt(coord.y), Mathf.RoundToInt(coord.z));
            var previous = _cells.TryGetValue(key, out var head) ? head : -1;
            for (var index = previous; index >= 0; index = _nodes[index].PreviousInCell)
            {
                var node = _nodes[index];
                if (Vector3.Dot(node.Surface.Up, surface.Up) > 0.85f && node.Cost <= cost + 0.22f)
                {
                    return;
                }
            }

            var next = _nodes.Count;
            _cells[key] = next;
            _nodes.Add(new Node { Surface = surface, Corner = corner, Parent = parent, PreviousInCell = previous, Cost = cost });
            var score = cost + Estimate(surface, goal) * 1.70f;
            var slot = _open.Count;
            _open.Add((next, score));
            while (slot > 0 && _open[(slot - 1) / 2].Score > score)
            {
                _open[slot] = _open[(slot - 1) / 2];
                slot = (slot - 1) / 2;
            }

            _open[slot] = (next, score);
        }

        private int Pop()
        {
            var result = _open[0].Index;
            var last = _open[^1];
            _open.RemoveAt(_open.Count - 1);
            if (_open.Count == 0)
            {
                return result;
            }

            var slot = 0;
            for (var child = 1; child < _open.Count; child = slot * 2 + 1)
            {
                if (child + 1 < _open.Count && _open[child + 1].Score < _open[child].Score)
                {
                    child++;
                }

                if (_open[child].Score >= last.Score)
                {
                    break;
                }

                _open[slot] = _open[child];
                slot = child;
            }

            _open[slot] = last;
            return result;
        }
    }
}

