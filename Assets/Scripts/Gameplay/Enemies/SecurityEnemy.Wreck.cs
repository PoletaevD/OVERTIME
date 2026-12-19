using UnityEngine;

namespace Overtime
{
    internal sealed partial class SecurityEnemy
    {
        // Stored with AiState; the vehicle's physical socket, health, reward ID,
        // and hitboxes remain the same actor for its entire history.
        internal enum AnnexWreckStatus : byte { None, Falling, Resting, Mounted, Stranded }
        internal struct AnnexWreckState
        {
            internal AnnexWreckStatus Status;
            internal Vector3 Center, Velocity, Spin, Normal, Surface, Preferred, HomeVisual;
            internal Quaternion Rotation, RestRotation, HomeRotation;
            internal float Age, ContactAge;
            internal byte Seed, Impacts;
            internal bool HasPreferred, VerifiedSupport, ClearService;
        }

        private Transform _wreckModel;
        private RaycastHit[] _wreckHits;
        private bool _wreckEnabled;
        private bool WreckComplete => !_wreckEnabled || _state.Wreck.Status == AnnexWreckStatus.None ||
            _state.Wreck.Status == AnnexWreckStatus.Resting && _state.Wreck.ContactAge >= AnnexWreckMotion.SettleSeconds ||
            _state.Wreck.Status is AnnexWreckStatus.Stranded or AnnexWreckStatus.Mounted && _state.Wreck.Age >= .38f;
        internal bool WreckSettled => _wreckEnabled && !_health.Alive && !_deathCommitted && WreckComplete &&
            _state.Wreck.VerifiedSupport && _state.Wreck.ClearService &&
            _state.Wreck.Status is AnnexWreckStatus.Mounted or AnnexWreckStatus.Resting;
        internal Vector3 ServicePoint => !_wreckEnabled || _health.Alive || _state.Wreck.Status == AnnexWreckStatus.None ?
            transform.position : _state.Wreck.Center;
        private Vector3 ServiceOrigin => _kind == SecurityEnemyKind.Drone && WreckSettled ?
            _state.Wreck.Surface + Vector3.up * AnnexWreckMotion.ServiceLift : transform.position;
        private Quaternion ServiceRotation => _kind == SecurityEnemyKind.Drone && WreckSettled ?
            AnnexWreckMotion.Yaw(_state.Wreck.RestRotation * Vector3.forward, Vector3.up) : transform.rotation;

        private void EnableWreck()
        {
            if (_wreckEnabled || !_stagedEncounter || _kind is not (SecurityEnemyKind.Drone or SecurityEnemyKind.Auditor) ||
                _presentation == null) return;
            // Both stock machines and the authored Carbon/Surety inserts use
            // this same body node. Do not spawn a second model or Rigidbody.
            _wreckModel = transform.Find("Model");
            if (_wreckModel == null) return;
            _wreckHits = new RaycastHit[24];
            _wreckEnabled = true;
        }

        private void BeginWreck()
        {
            if (!_wreckEnabled || _health.Alive || _state.Wreck.Status != AnnexWreckStatus.None) return;
            var start = _wreckModel.position;
            var initial = _wreckModel.rotation;
            var sign = (_rewardId & 1) == 0 ? 1f : -1f;
            var state = new AnnexWreckState
            {
                HomeVisual = start, HomeRotation = initial, Center = start, Rotation = initial,
                Normal = Vector3.up, Seed = (byte)(_rewardId & 3)
            };
            if (_kind == SecurityEnemyKind.Auditor)
            {
                var foot = _presentation.FixedBase;
                var up = transform.up;
                state.Status = AnnexWreckStatus.Mounted;
                state.RestRotation = Quaternion.AngleAxis(16f * sign, transform.forward) *
                    Quaternion.AngleAxis(-12f, transform.right) * initial;
                state.Normal = up;
                if (foot != null && TerrainRay(foot.position + up * .195f, -up, .46f, up, out var hit))
                {
                    state.Surface = hit.point;
                    state.VerifiedSupport = true;
                    state.ClearService = true; // existing fixed socket, not a new point
                }
            }
            else
            {
                state.Status = AnnexWreckStatus.Falling;
                var drift = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(_state.DroneVelocity, Vector3.up), 1.85f);
                var planar = Vector3.ProjectOnPlane(transform.right, Vector3.up);
                state.Velocity = drift * .78f + planar * (sign * .46f) + Vector3.down * .44f;
                state.Spin = new Vector3(148f + state.Seed * 14f, 46f * sign, 116f * -sign);
                if (FindSupport(start, .035f, 21f, out var near))
                {
                    state.Preferred = near.point;
                    state.HasPreferred = true;
                }
                else
                {
                    // Search within the defeated unit's footprint only. If all
                    // supports fail, leave an inert nonrepairable hull rather
                    // than placing a fake salvage socket through geometry.
                    for (var j = 0; j < 8; j++)
                    {
                        var direction = Quaternion.AngleAxis(j * 45f, Vector3.up) * Vector3.forward;
                        var spot = start + direction * .72f;
                        if (!FindSupport(spot, .035f, 21f, out near)) continue;
                        state.Preferred = near.point;
                        state.HasPreferred = true;
                        break;
                    }
                }
            }
            _state.Wreck = state;
        }

        private void AdvanceWreck(float step)
        {
            if (!_wreckEnabled || _health.Alive || step <= 0f || WreckComplete ||
                _deathCommitted && (Time.timeScale <= 0f || _director?.ControlledPlayer?.Suspended == true))
                return;
            ref var body = ref _state.Wreck;
            body.Age += step;
            if (body.Status == AnnexWreckStatus.Mounted)
            {
                var collapse = AnnexWreckMotion.Settle(body.Age / .38f);
                body.Center = body.HomeVisual - body.Normal * (.086f * collapse);
                body.Rotation = Quaternion.Slerp(body.HomeRotation, body.RestRotation, collapse);
                return;
            }
            if (body.Status == AnnexWreckStatus.Resting)
            {
                body.ContactAge = Mathf.Min(AnnexWreckMotion.SettleSeconds, body.ContactAge + step);
                body.Rotation = Quaternion.RotateTowards(body.Rotation, body.RestRotation, 430f * step);
                return;
            }
            if (body.Status != AnnexWreckStatus.Falling) return;

            if (body.HasPreferred)
            {
                var offset = Vector3.ProjectOnPlane(body.Preferred - body.Center, Vector3.up);
                if (!FindSupport(body.Center, .1f, 21f, out _) && offset.sqrMagnitude > .06f)
                    body.Velocity += Vector3.ClampMagnitude(offset * 1.35f, 1.9f) * step;
            }
            var moved = AnnexWreckMotion.TickVelocity(ref body.Velocity, step);
            body.Rotation = AnnexWreckMotion.Tumble(body.Rotation, body.Spin, step);
            var fly = moved.magnitude;
            if (fly > .00002f && WreckSweep(body.Center, moved / fly, fly + AnnexWreckMotion.Skin, out var surface))
            {
                body.Center += moved.normalized * Mathf.Clamp(surface.distance - AnnexWreckMotion.Skin, 0f, fly);
                body.Impacts++;
                var up = Vector3.Dot(surface.normal, Vector3.up);
                if (up >= AnnexWreckMotion.SlopeLimit && IsSupport(surface.collider))
                {
                    var impact = -Vector3.Dot(body.Velocity, surface.normal);
                    if (body.Impacts == 1 && impact > 3.2f)
                    {
                        body.Velocity = AnnexWreckMotion.Rebound(body.Velocity, surface.normal);
                        body.Spin *= .23f;
                        body.Center += surface.normal * .026f;
                    }
                    else SetWreckRest(ref body, surface);
                }
                else
                {
                    // Clips a wall, bracket or ceiling; lose lateral energy, but
                    // never treat a vertical surface as a floor or service socket.
                    body.Center += surface.normal * AnnexWreckMotion.Skin;
                    body.Velocity = Vector3.ProjectOnPlane(body.Velocity, surface.normal) * .61f;
                    body.Spin *= .71f;
                }
            }
            else body.Center += moved;

            if (body.Status == AnnexWreckStatus.Falling && body.Age >= .14f &&
                FindSupport(body.Center, .12f, AnnexWreckMotion.Radius + .20f, out var support) &&
                Vector3.Dot(body.Center - support.point, support.normal) <= AnnexWreckMotion.Radius + .017f &&
                Vector3.Dot(body.Velocity, support.normal) < 0f && body.Impacts > 0)
                SetWreckRest(ref body, support);

            // Only malformed sockets with no reachable supporting surface use the
            // terminal fallback. Never sink through a room or disappear for loot.
            if (body.Status == AnnexWreckStatus.Falling && (body.Age >= 3.15f ||
                body.Center.y < body.HomeVisual.y - (body.HasPreferred ? 21f : 1.6f)))
            {
                body.Velocity = body.Spin = Vector3.zero;
                body.Status = AnnexWreckStatus.Stranded;
                body.VerifiedSupport = body.ClearService = false;
            }
        }

        private void SetWreckRest(ref AnnexWreckState body, RaycastHit floor)
        {
            body.Status = AnnexWreckStatus.Resting;
            body.Surface = floor.point;
            body.Normal = floor.normal;
            // On a clean sphere hit retain the contact's tangent coordinate. This
            // produces a smooth stop even on sloping authored stone.
            var separation = Vector3.Dot(body.Center - floor.point, floor.normal);
            body.Center += floor.normal * (AnnexWreckMotion.Radius + AnnexWreckMotion.Skin - separation);
            body.RestRotation = AnnexWreckMotion.Rest(body.Rotation * Vector3.forward, floor.normal, body.Seed);
            body.Velocity = body.Spin = Vector3.zero;
            body.VerifiedSupport = true;
            var approach = body.Surface + Vector3.up * AnnexWreckMotion.ServiceLift;
            var start = body.Surface + Vector3.up * (AnnexWreckMotion.Radius + .10f);
            var travel = approach - start;
            body.ClearService = !WreckSweep(start, travel.normalized, travel.magnitude, out _);
        }

        private bool PresentWreck()
        {
            if (!_wreckEnabled || _health.Alive || _state.Wreck.Status == AnnexWreckStatus.None || _wreckModel == null)
                return false;
            ref var f = ref _state.Wreck;
            // Use the existing brief rupture/loosening and light shutdown, but
            // never reach its .42s render swap or 1.3s disappearance. The real
            // pooled body owns the entire period, including specialist art.
            var dormant = Mathf.Min(.405f, f.Age);
            _presentation.Present(Vector3.zero, dormant, transform.forward, transform.eulerAngles.y,
                AttackOrigin, 0f, dormant, SecurityEnemyState.Dead, false, false, 0f, false, 0f, false);
            _wreckModel.SetPositionAndRotation(f.Center, f.Rotation);
            return true;
        }

        private bool WreckSweep(Vector3 from, Vector3 direction, float range, out RaycastHit chosen)
        {
            var count = Physics.SphereCastNonAlloc(from, AnnexWreckMotion.Radius, direction, _wreckHits, range,
                _geometry, QueryTriggerInteraction.Ignore);
            return PickWreckHit(count, false, Vector3.up, out chosen);
        }

        private bool FindSupport(Vector3 point, float above, float distance, out RaycastHit floor)
            => TerrainRay(point + Vector3.up * above, Vector3.down, distance, Vector3.up, out floor);

        private bool TerrainRay(Vector3 from, Vector3 direction, float range, Vector3 up, out RaycastHit chosen)
        {
            var count = Physics.RaycastNonAlloc(from, direction, _wreckHits, range, _geometry, QueryTriggerInteraction.Ignore);
            return PickWreckHit(count, true, up, out chosen);
        }

        private bool PickWreckHit(int count, bool floorOnly, Vector3 up, out RaycastHit nearest)
        {
            nearest = default;
            var best = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var hit = _wreckHits[i];
                var collider = hit.collider;
                if (collider == null || hit.distance < .001f || hit.distance >= best ||
                    collider.transform.IsChildOf(transform) || collider.GetComponentInParent<SecurityEnemy>() != null ||
                    collider.GetComponentInParent<PlaygroundPlayer>() != null) continue;
                // A nearer obstruction counts even when it cannot support a
                // wreck; don't pretend that the room underneath is reachable.
                best = hit.distance;
                nearest = hit;
            }
            return nearest.collider != null && (!floorOnly || Vector3.Dot(up, nearest.normal) >= AnnexWreckMotion.SlopeLimit &&
                IsSupport(nearest.collider));
        }

        private static bool IsSupport(Collider collider) => collider != null && collider.attachedRigidbody == null &&
            collider.GetComponentInParent<ArenaMechanism>() == null && collider.GetComponentInParent<ArenaHazard>() == null;
    }

    internal static class AnnexWreckMotion
    {
        internal const float Radius = .31f, Skin = .014f, SlopeLimit = .64f, SettleSeconds = .32f, ServiceLift = 1.23f;
        internal static Vector3 TickVelocity(ref Vector3 velocity, float dt)
        {
            var previous = velocity;
            var slip = Mathf.Max(0f, 1f - .67f * dt);
            velocity = new Vector3(velocity.x * slip, Mathf.Max(-19f, velocity.y - 14.8f * dt), velocity.z * slip);
            return (previous + velocity) * (.5f * dt);
        }
        internal static Quaternion Tumble(Quaternion basis, Vector3 degrees, float dt) =>
            basis * Quaternion.Euler(degrees * dt);
        internal static float Settle(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        internal static Vector3 Rebound(Vector3 velocity, Vector3 normal) =>
            Vector3.ProjectOnPlane(velocity, normal) * .42f + normal * Mathf.Clamp(-Vector3.Dot(velocity, normal) * .17f, .28f, 1.75f);
        internal static Quaternion Yaw(Vector3 heading, Vector3 up)
            => Quaternion.LookRotation(GravityFrame.Tangent(heading, up), up);
        internal static Quaternion Rest(Vector3 heading, Vector3 up, int seed)
            => Yaw(heading, up) * Quaternion.Euler(7f + 2f * (seed & 1), 0f, (seed & 1) == 0 ? 16f : -16f);
    }
}
