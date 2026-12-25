using System;
using UnityEngine;

namespace Overtime
{
    internal sealed class EnforcerNavigation
    {
        private const float CellSize = 0.72f;
        private const int Radius = 12;
        private const int Width = Radius * 2 + 1;
        private const int Center = Radius * Width + Radius;
        private static readonly Vector2Int[] s_steps =
        {
            new(0, 1), new(1, 0), new(0, -1), new(-1, 0),
            new(1, 1), new(1, -1), new(-1, -1), new(-1, 1)
        };

        private readonly float[] _cost = new float[Width * Width];
        private readonly int[] _parent = new int[Width * Width];
        private readonly bool[] _closed = new bool[Width * Width];
        private readonly int[] _open = new int[Width * Width];

        internal Vector3 Waypoint(Vector3 origin, Vector3 target, float radius, int geometry,
            Func<Vector3, Vector3, bool> canFire = null, Func<Vector3, Vector3, bool> supportedCross = null) =>
            Search(origin, target, radius, geometry, canFire, supportedCross, out _, out _);

        internal bool TryFiringRoute(Vector3 origin, Vector3 target, float radius, int geometry,
            Func<Vector3, Vector3, bool> canFire, Func<Vector3, Vector3, bool> supportedCross,
            out Vector3 waypoint, out float distance)
        {
            waypoint = Search(origin, target, radius, geometry, canFire, supportedCross, out var reachesLine, out distance);
            return reachesLine && (waypoint - origin).sqrMagnitude > .0025f;
        }

        private Vector3 Search(Vector3 origin, Vector3 target, float radius, int geometry,
            Func<Vector3, Vector3, bool> canFire, Func<Vector3, Vector3, bool> supportedCross,
            out bool reachesLine, out float distanceMeters)
        {
            reachesLine = false;
            distanceMeters = float.PositiveInfinity;
            // Replan from the current snapshot, including the current position of doors and other moving geometry.
            Array.Fill(_cost, float.PositiveInfinity);
            Array.Clear(_closed, 0, _closed.Length);
            _cost[Center] = 0f;
            _parent[Center] = Center;
            _open[0] = Center;
            var count = 1;
            var best = Center;
            var goal = new Vector2(target.x - origin.x, target.z - origin.z) / CellSize;
            goal *= Mathf.Min(1f, (Radius - 0.1f) / Mathf.Max(Mathf.Abs(goal.x), Mathf.Abs(goal.y), 0.001f));
            var bestDistance = goal.magnitude;
            bool Cross(Vector3 from, Vector3 to) =>
                supportedCross?.Invoke(from, to) ?? CanCross(from, to, radius, geometry);

            for (var expanded = 0; count > 0 && expanded < 260; expanded++)
            {
                var next = 0;
                var priority = float.PositiveInfinity;
                for (var index = 0; index < count; index++)
                {
                    var slot = _open[index];
                    var score = _cost[slot] + Vector2.Distance(Cell(slot), goal) * 1.15f;
                    if (score < priority)
                    {
                        next = index;
                        priority = score;
                    }
                }

                var current = _open[next];
                _open[next] = _open[--count];
                _closed[current] = true;
                var cell = Cell(current);
                var distance = Vector2.Distance(cell, goal);
                if (distance < bestDistance)
                {
                    best = current;
                    bestDistance = distance;
                }
                if (canFire == null ? distance <= 0.74f : current != Center && canFire(World(origin, cell), target))
                {
                    if (canFire != null)
                    {
                        best = current;
                        reachesLine = true;
                        distanceMeters = _cost[current] * CellSize;
                    }
                    break;
                }

                var from = World(origin, cell);
                foreach (var direction in s_steps)
                {
                    var to = cell + direction;
                    if (Mathf.Abs(to.x) > Radius || Mathf.Abs(to.y) > Radius)
                    {
                        continue;
                    }

                    var slot = Center + to.y * Width + to.x;
                    var cost = _cost[current] + (direction.x != 0 && direction.y != 0 ? 1.414214f : 1f);
                    if (_closed[slot] || cost >= _cost[slot] || !Cross(from, World(origin, to)))
                    {
                        continue;
                    }

                    if (float.IsPositiveInfinity(_cost[slot]))
                    {
                        _open[count++] = slot;
                    }
                    _cost[slot] = cost;
                    _parent[slot] = current;
                }
            }

            while (best != Center)
            {
                var point = World(origin, Cell(best));
                if (Cross(origin, point))
                {
                    return point;
                }
                best = _parent[best];
            }

            return origin;
        }

        private static Vector2Int Cell(int index) => new(index % Width - Radius, index / Width - Radius);
        private static Vector3 World(Vector3 origin, Vector2Int cell) => origin + new Vector3(cell.x * CellSize, 0f, cell.y * CellSize);

        private static bool CanCross(Vector3 from, Vector3 to, float radius, int geometry)
        {
            var delta = to - from;
            var half = Vector3.up * 0.40f;
            return !Physics.CapsuleCast(from - half, from + half, radius, delta.normalized, delta.magnitude + 0.03f, geometry, QueryTriggerInteraction.Ignore)
                && !Physics.CheckCapsule(to - half, to + half, radius - 0.025f, geometry, QueryTriggerInteraction.Ignore);
        }
    }
}
