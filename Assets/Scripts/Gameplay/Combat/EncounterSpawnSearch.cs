using System;
using UnityEngine;

namespace Overtime
{
    // One staged actor owns the slot/reward/timeline; a blocked deployment changes
    // its pose, never its identity or the encounter roster.
    internal sealed class EncounterSpawnSearch
    {
        private const float SampleStep = 1.6f;
        private const int LocalSamples = 16;
        private readonly RoomRuntime _room;
        private readonly BoxCollider _zone;
        private readonly DepartmentRoom _generatedSpace;
        private readonly EnemySpawn[] _markers;
        private readonly int _seed;
        private readonly int _columns;
        private readonly int _rows;
        private readonly int[] _gridOrder;
        private readonly Collider[] _overlaps = new Collider[24];
        private readonly Vector3 _zoneCenter;
        private readonly Vector3 _zoneSize;

        internal EncounterSpawnSearch(RoomRuntime room, int seed)
        {
            _room = room;
            _zone = room.Encounter.CombatZone;
            _generatedSpace = room.GetComponent<DepartmentRoom>();
            _markers = room.Markers ?? Array.Empty<EnemySpawn>();
            _seed = seed;
            if (_zone == null) return;
            _zoneCenter = _zone.center;
            _zoneSize = _zone.size;
            _columns = Mathf.Clamp(Mathf.CeilToInt(_zoneSize.x / SampleStep), 1, 100);
            _rows = Mathf.Clamp(Mathf.CeilToInt(_zoneSize.z / SampleStep), 1, 100);
            _gridOrder = Shuffle(_columns * _rows, unchecked((uint)seed) ^ 0x9CC2D519u);
        }

        internal int CandidateCount(SecurityEnemy actor) => _markers.Length + LocalSamples +
            (_gridOrder?.Length ?? 0) * (actor.Kind == SecurityEnemyKind.Drone ? 3 : 1);

        internal bool OriginalIsClear(SecurityEnemy actor, CapsuleCollider player, out bool physicallyPossible)
        {
            physicallyPossible = false;
            if (actor.DeploymentBase is { } mount &&
                (!TurretSeat(actor, mount.position + actor.transform.up * .08f, -actor.transform.up, .16f, out var seated) ||
                 (seated.position - actor.transform.position).sqrMagnitude > .025f * .025f)) return false;
            return Clear(actor, new Pose(actor.transform.position, actor.transform.rotation), player, false, out physicallyPossible);
        }

        internal bool TryTurretDeployment(SecurityEnemy actor, SecurityEnemy[] slots, int slot, out Pose pose)
        {
            pose = default;
            if (actor.DeploymentBase == null || _zone == null) return false;
            var frame = _room.transform;
            var salt = Mix(unchecked((uint)_seed + 0x9E3779B9u * (uint)(slot + 1)));
            for (var face = 0; face < 3; face++)
            {
                var surface = (int)((salt % 3 + face) % 3);
                for (var k = 0; k < (surface == 2 ? 4 : 1); k++)
                {
                    var ray = surface == 0 ? -frame.up : surface == 1 ? frame.up :
                        Quaternion.AngleAxis(90f * (((int)(salt & 3) + k) % 4), frame.up) * frame.right;
                    var source = actor.transform.position + frame.up * (surface == 2 ? 1.65f : .45f);
                    if (!TurretSeat(actor, source, ray, _zoneSize.magnitude, out var candidate) ||
                        !Inside(candidate.position) || !Clear(actor, candidate, null, false, out _)) continue;
                    bool clear = true;
                    foreach (var other in slots)
                        if (other != actor && (other.transform.position - candidate.position).sqrMagnitude < 1.85f * 1.85f)
                        { clear = false; break; }
                    if (!clear) continue;
                    pose = candidate;
                    return true;
                }
            }
            return false;
        }

        private bool TurretSeat(SecurityEnemy actor, Vector3 source, Vector3 ray, float reach, out Pose pose)
        {
            if (!SurfaceSeat(actor, source, ray, reach, out pose)) return false;
            var localBase = Quaternion.Inverse(actor.transform.rotation) * (actor.DeploymentBase.position - actor.transform.position);
            pose.position -= pose.rotation * localBase;
            return true;
        }

        // All mount types use the turret's existing stable-wall, doorway and full-footprint checks.
        internal bool TryGeneratorMount(SecurityEnemy[] enemies, out Pose pose)
        {
            pose = default;
            if (_zone == null) return false;
            var frame = _room.transform;
            var salt = Mix(unchecked((uint)_seed ^ 0x97B2A31u));
            for (int face = 0; face < 3; face++)
            {
                var surface = (int)((salt % 3 + face) % 3);
                foreach (var actor in enemies)
                for (int side = 0; side < 4; side++)
                {
                    var lateral = Quaternion.AngleAxis(90f * side, frame.up) * frame.right;
                    var ray = surface == 0 ? -frame.up : surface == 1 ? frame.up : lateral;
                    var source = actor.transform.position + frame.up * 1.4f + lateral * (surface == 2 ? 0f : 2.4f);
                    if (!SurfaceSeat(actor, source, ray, _zoneSize.magnitude, out var seat)) continue;
                    var center = seat.position + seat.up * .32f;
                    if ((actor.transform.position - center).sqrMagnitude > ShieldGenerator.Range * ShieldGenerator.Range ||
                        Physics.CheckBox(center, new Vector3(.50f, .29f, .50f), seat.rotation, actor.GeometryMask, QueryTriggerInteraction.Ignore) ||
                        System.Array.Exists(enemies, other => (other.transform.position - center).sqrMagnitude < 2.25f)) continue;
                    pose = seat;
                    return true;
                }
            }
            return false;
        }

        private bool SurfaceSeat(SecurityEnemy actor, Vector3 source, Vector3 ray, float reach, out Pose pose)
        {
            pose = default;
            if (!Physics.Raycast(source, ray, out var hit, reach, actor.GeometryMask, QueryTriggerInteraction.Ignore) ||
                !MountFace(hit, -ray)) return false;
            var frame = _room.transform;
            var up = hit.normal;
            var point = hit.point;
            if (Vector3.ProjectOnPlane(point - _room.Entry.position, frame.up).sqrMagnitude < 9f ||
                Vector3.ProjectOnPlane(point - _room.Exit.position, frame.up).sqrMagnitude < 9f) return false;
            var forward = Vector3.ProjectOnPlane(actor.transform.forward, up);
            if (forward.sqrMagnitude < .04f) forward = Vector3.ProjectOnPlane(frame.forward, up);
            if (forward.sqrMagnitude < .04f) forward = Vector3.ProjectOnPlane(frame.right, up);
            var rotation = Quaternion.LookRotation(forward, up);
            // The whole plinth needs a continuous plane, not a single rail or the lip of an opening.
            for (var corner = 0; corner < 4; corner++)
            {
                var tap = point + rotation * new Vector3((corner & 1) == 0 ? -.48f : .48f, .08f, (corner & 2) == 0 ? -.48f : .48f);
                if (!Physics.Raycast(tap, -up, out var edge, .16f, actor.GeometryMask, QueryTriggerInteraction.Ignore) ||
                    Mathf.Abs(edge.distance - .08f) > .025f || !MountFace(edge, up)) return false;
            }
            pose = new Pose(point, rotation);
            return true;
        }

        private bool MountFace(RaycastHit hit, Vector3 normal)
        {
            var frame = _room.transform;
            if (Vector3.Dot(hit.normal, normal) < .96f || !hit.transform.IsChildOf(frame) ||
                !TemporalDestructionRoom.IsStationaryWorld(hit.collider, frame) || hit.rigidbody != null ||
                hit.collider.GetComponentInParent<TemporalBreakable>() is { Mode: not FractureMode.Decorative }) return false;
            var vertical = Vector3.Dot(normal, frame.up);
            var plan = _generatedSpace != null ? _generatedSpace.Plan : null;
            if (Mathf.Abs(vertical) < .15f) return DepartmentRoom.IsRoomWall(hit, frame, plan);
            if (hit.transform.name == "Solid department envelope" && plan != null)
                return Mathf.Abs(frame.InverseTransformPoint(hit.point).y - (vertical < 0f ? plan.Height : 0f)) < .07f;
            return hit.transform.parent == frame.Find("Architecture") &&
                hit.transform.name == (vertical < 0f ? "Room Ceiling" : "Room Deck");
        }

        internal bool TryCandidate(SecurityEnemy actor, CapsuleCollider player, int slot, int probe,
            out Pose result, out bool physicallyPossible)
        {
            result = default;
            physicallyPossible = false;
            if (_zone == null || probe < 0 || probe >= CandidateCount(actor)) return false;
            var salt = Mix(unchecked((uint)_seed + 0x9E3779B9u * (uint)(slot + 1)));
            var anchor = actor.transform;
            var flyer = actor.Kind == SecurityEnemyKind.Drone;
            var up = _room.transform.up;
            var alongSurface = (actor.DeploymentBase != null || actor.Kind == SecurityEnemyKind.WallCrawler || actor.HasMagneticLocomotion) &&
                Vector3.Dot(anchor.up, up) < .85f;
            Vector3 point;
            if (probe < LocalSamples)
            {
                var angle = (probe % 8 + salt % 8u) * (Mathf.PI * .25f);
                var radius = probe < 8 ? 1.25f : 2.45f;
                var right = alongSurface ? anchor.right : _room.transform.right;
                var forward = alongSurface ? anchor.forward : _room.transform.forward;
                point = anchor.position + radius * (Mathf.Cos(angle) * right + Mathf.Sin(angle) * forward);
                if (flyer) point += up * (probe < 8 ? .12f : -.39f);
            }
            else if (probe < LocalSamples + _markers.Length)
            {
                var index = (probe - LocalSamples + (int)(salt % (uint)_markers.Length)) % _markers.Length;
                var marker = _markers[index];
                if (marker?.Point == null || marker.Enemy == null || (marker.Enemy.Kind == SecurityEnemyKind.Drone) != flyer)
                    return false;
                point = marker.Point.position;
            }
            else
            {
                var offset = probe - LocalSamples - _markers.Length;
                var cell = _gridOrder[(offset + (int)(salt % (uint)_gridOrder.Length)) % _gridOrder.Length];
                var band = offset / _gridOrder.Length;
                var x = (cell % _columns + .5f) / _columns - .5f;
                var z = (cell / _columns + .5f) / _rows - .5f;
                var height = _zone.transform.InverseTransformPoint(anchor.position).y;
                if (flyer)
                    height = Mathf.Clamp(height + (band == 1 ? -1.05f : band == 2 ? 1.25f : 0f),
                        _zoneCenter.y - _zoneSize.y * .5f + .82f, _zoneCenter.y + _zoneSize.y * .5f - .82f);
                point = _zone.transform.TransformPoint(new Vector3(_zoneCenter.x + x * _zoneSize.x, height,
                    _zoneCenter.z + z * _zoneSize.z));
            }

            // Do not yield the same point in both canonical and alternative slots.
            if ((point - anchor.position).sqrMagnitude < .04f) return false;
            if (flyer)
            {
                result = new Pose(point, anchor.rotation);
            }
            else if (!(alongSurface && probe < LocalSamples && Seat(actor, point, anchor.up, out result)) &&
                !Seat(actor, point, up, out result))
            {
                return false;
            }

            if (!Inside(result.position) || !Clear(actor, result, player, true, out physicallyPossible))
                return false;
            return true;
        }

        private bool Clear(SecurityEnemy actor, Pose pose, CapsuleCollider player, bool alternative,
            out bool physicallyPossible)
        {
            physicallyPossible = false;
            if (actor.Body is not BoxCollider body) return false;
            Shape(actor.transform, body, pose, out var center, out var half, out var rotation);
            if (Physics.CheckBox(center, half, rotation, actor.GeometryMask, QueryTriggerInteraction.Ignore) &&
                Obstructed(center, half, rotation, actor.GeometryMask, actor, player, true)) return false;

            // Wide enforcers need room for the authored shield as well as the
            // torso. Clip the cosmetic shield's lower area below the body base.
            var shield = alternative ? actor.SpawnShield : null;
            if (shield is BoxCollider shieldBox && Vector3.Dot(pose.rotation * Vector3.up, _room.transform.up) > .85f)
            {
                Shape(actor.transform, shieldBox, pose, out var shieldCenter, out var shieldHalf, out var shieldRotation);
                var floor = center.y - half.y;
                var penetration = floor - (shieldCenter.y - shieldHalf.y);
                if (penetration > 0f)
                {
                    var cut = Mathf.Min(penetration * .5f, shieldHalf.y - .04f);
                    shieldCenter.y += cut;
                    shieldHalf.y -= cut;
                }
                if (Obstructed(shieldCenter, shieldHalf, shieldRotation, actor.GeometryMask, actor, player, true))
                    return false;
            }

            if (alternative && !ReachesArena(actor, pose, center, half, rotation, player))
                return false;
            physicallyPossible = true;
            if (player != null && Vector3.SqrMagnitude(player.transform.TransformPoint(player.center) - pose.position) < 2.3f * 2.3f)
                return false;
            return !Obstructed(center, half, rotation, 1 << body.gameObject.layer, actor, player, false);
        }

        private bool Obstructed(Vector3 center, Vector3 half, Quaternion rotation, int mask, SecurityEnemy actor,
            CapsuleCollider player, bool geometryOnly)
        {
            var count = Physics.OverlapBoxNonAlloc(center, half, _overlaps, rotation, mask, QueryTriggerInteraction.Ignore);
            if (count == _overlaps.Length) return true;
            for (var index = 0; index < count; index++)
            {
                var obstacle = _overlaps[index];
                if (obstacle == null || obstacle.transform.IsChildOf(actor.transform)) continue;
                if (obstacle == player || (player != null && obstacle.transform.IsChildOf(player.transform)))
                {
                    if (!geometryOnly) return true;
                    continue;
                }
                if (obstacle.GetComponentInParent<SecurityEnemy>() is { } other)
                {
                    if (!geometryOnly && other.EncounterReady && other.Health.Alive) return true;
                    continue;
                }
                if (geometryOnly) return true;
            }
            return false;
        }

        private bool Seat(SecurityEnemy actor, Vector3 wish, Vector3 up, out Pose pose)
        {
            pose = default;
            if (actor.DeploymentBase != null)
                return TurretSeat(actor, wish + up * .42f, -up, _zoneSize.y + 1f, out pose);
            var forward = Vector3.ProjectOnPlane(actor.transform.forward, up);
            if (forward.sqrMagnitude < .04f) forward = Vector3.ProjectOnPlane(_room.transform.forward, up);
            if (forward.sqrMagnitude < .04f || actor.Body is not BoxCollider body) return false;
            var rotation = Quaternion.LookRotation(forward, up);
            var zero = new Pose(Vector3.zero, rotation);
            Shape(actor.transform, body, zero, out var center, out var half, out var boxRotation);
            var seat = ProjectExtent(half, boxRotation, up) - Vector3.Dot(center, up) + .035f;
            if (actor.Kind == SecurityEnemyKind.WallCrawler)
                seat = Mathf.Max(seat, WallCrawlerNavigation.Clearance);

            // Never project through roofs or into an adjacent room. Different
            // height sockets are fine; for a small lateral re-seat stay near
            // the authored support plane and validate the body above it too.
            var origin = wish + up * .42f;
            if (!Physics.Raycast(origin, -up, out var support, Mathf.Max(1.7f, seat + 1.2f),
                    actor.GeometryMask, QueryTriggerInteraction.Ignore) ||
                !support.transform.IsChildOf(_room.transform) || Vector3.Dot(support.normal, up) < .88f)
                return false;
            // A lamp, shelf edge or prop top is not a dependable walkable seat.
            // Verify a useful contact patch at the candidate's actual elevation.
            var right = rotation * Vector3.right;
            var radius = Mathf.Clamp(half.x * .58f, .20f, .42f);
            if (!HasFooting(actor, support.point + right * radius, up) ||
                !HasFooting(actor, support.point - right * radius, up)) return false;
            pose = new Pose(support.point + up * seat, rotation);
            return true;
        }

        private bool HasFooting(SecurityEnemy actor, Vector3 surface, Vector3 up)
            => Physics.Raycast(surface + up * .22f, -up, out var hit, .43f, actor.GeometryMask,
                QueryTriggerInteraction.Ignore) && hit.transform.IsChildOf(_room.transform) &&
                Vector3.Dot(hit.normal, up) >= .88f;

        private bool Inside(Vector3 world)
        {
            // A physical annex ring or office alcove can leave voids inside the broad AABB.
            // Never seat an alternative grounded actor or flyer in one of those voids.
            if (_generatedSpace != null && !_generatedSpace.ContainsFootprint(world)) return false;
            var p = _zone.transform.InverseTransformPoint(world) - _zoneCenter;
            var size = _zoneSize * .5f;
            return Mathf.Abs(p.x) < size.x && Mathf.Abs(p.z) < size.z && p.y > -size.y - .20f && p.y < size.y;
        }

        private bool ReachesArena(SecurityEnemy actor, Pose pose, Vector3 center, Vector3 half,
            Quaternion rotation, CapsuleCollider player)
        {
            // Validate room-side access from the player, entry or authored
            // patrol/arrival lane. The start of a sweep must accommodate the
            // actual unit; a clear isolated pocket is not a valid placement.
            var flyer = actor.Kind == SecurityEnemyKind.Drone;
            var up = pose.rotation * Vector3.up;
            var relativeHeight = .2f;
            bool Connect(Vector3 anchor)
            {
                var offset = anchor - center;
                if (!flyer && actor.DeploymentBase == null) offset = Vector3.ProjectOnPlane(offset, up);
                var distance = offset.magnitude;
                if (distance < .8f) return false;
                var direction = offset / distance;
                if (!flyer && actor.DeploymentBase == null && actor.Kind != SecurityEnemyKind.WallCrawler)
                {
                    var r = ProjectExtent(half, rotation, up);
                    var floor = center - up * (r + .02f);
                    if (!HasFooting(actor, floor + direction * .65f, up) ||
                        !HasFooting(actor, floor + direction * Mathf.Min(1.35f, distance), up)) return false;
                }
                var origin = center + up * relativeHeight;
                var clearance = new Vector3(Mathf.Min(half.x, .60f), Mathf.Min(half.y, .52f), Mathf.Min(half.z, .60f));
                return !Physics.BoxCast(origin, clearance, offset / distance, rotation, Mathf.Min(distance, 8f),
                    actor.GeometryMask, QueryTriggerInteraction.Ignore) &&
                    (distance <= 8f || !Physics.Raycast(origin, offset / distance, distance, actor.GeometryMask,
                        QueryTriggerInteraction.Ignore));
            }

            var playerCenter = player != null ? player.transform.TransformPoint(player.center) : center;
            if (Connect(playerCenter) || (_room.Entry != null && Connect(_room.Entry.position))) return true;
            foreach (var marker in _markers)
            {
                if (marker?.Point == null || marker.Enemy == null || (marker.Enemy.Kind == SecurityEnemyKind.Drone) != flyer)
                    continue;
                if (Connect(marker.Point.position)) return true;
            }
            return false;
        }

        private static void Shape(Transform root, BoxCollider body, Pose pose, out Vector3 center, out Vector3 half,
            out Quaternion rotation)
        {
            var toLocal = Quaternion.Inverse(root.rotation);
            center = pose.position + pose.rotation * (toLocal * (body.transform.TransformPoint(body.center) - root.position));
            var scale = body.transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            half = Vector3.Max(Vector3.one * .028f, Vector3.Scale(body.size, scale) * .5f - Vector3.one * .026f);
            rotation = pose.rotation * toLocal * body.transform.rotation;
        }

        private static float ProjectExtent(Vector3 half, Quaternion rotation, Vector3 axis)
            => Mathf.Abs(Vector3.Dot(rotation * Vector3.right, axis)) * half.x +
               Mathf.Abs(Vector3.Dot(rotation * Vector3.up, axis)) * half.y +
               Mathf.Abs(Vector3.Dot(rotation * Vector3.forward, axis)) * half.z;

        private static int[] Shuffle(int length, uint seed)
        {
            var values = new int[length];
            for (var index = 0; index < length; index++) values[index] = index;
            for (var index = length - 1; index > 0; index--)
            {
                seed = Mix(seed + 0x9E3779B9u);
                var other = (int)(seed % (uint)(index + 1));
                (values[index], values[other]) = (values[other], values[index]);
            }
            return values;
        }

        private static uint Mix(uint value)
        {
            unchecked
            {
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                return value ^ (value >> 16);
            }
        }
    }
}

