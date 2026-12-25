using UnityEngine;

namespace Overtime
{
    internal sealed partial class SecurityEnemy
    {
        private const float ReloadKickTime = .14f;
        internal bool HasReloadKickback => _state.ReloadKickRemaining > 0f;

        internal bool QueueReloadKickback(Vector3 away, float distance, WeaponModTier tier = WeaponModTier.I)
        {
            if (!_health.Alive || !_encounterReady || _deathCommitted || _kind == SecurityEnemyKind.Auditor ||
                distance <= 0f || _director == null || !_director.CanDamageWorld) return false;
            var up = ReloadKickUp();
            var direction = Vector3.ProjectOnPlane(away, up).normalized;
            if (direction.sqrMagnitude < .5f) return false;
            var displacement = Mathf.Clamp(distance, 0f, WeaponModTiers.KickbackCap(tier));
            if (_kind == SecurityEnemyKind.Drone && _plant == null) displacement *= .56f;
            if (_enforcer != null) displacement *= .74f;
            // Do not add a series of impulses into an unsafely long displacement.
            _state.ReloadKickDirection = direction;
            _state.ReloadKickDistance = displacement;
            _state.ReloadKickRemaining = ReloadKickTime;
            _director.InvalidateWorldFrame();
            return true;
        }

        private Vector3 ReloadKickUp() =>
            IsMagneticallyMounted || _plant != null || _kind == SecurityEnemyKind.WallCrawler ? transform.up : Vector3.up;

        private bool AdvanceReloadKickback(float step)
        {
            if (_state.ReloadKickRemaining <= .00001f || step <= 0f) return false;
            var time = Mathf.Min(step, _state.ReloadKickRemaining);
            var progress = 1f - _state.ReloadKickRemaining / ReloadKickTime;
            var next = 1f - (_state.ReloadKickRemaining - time) / ReloadKickTime;
            var distance = _state.ReloadKickDistance * (KickEase(next) - KickEase(progress));
            _state.ReloadKickRemaining -= time;

            var up = ReloadKickUp();
            var direction = Vector3.ProjectOnPlane(_state.ReloadKickDirection, up).normalized;
            var original = transform.position;
            var magnetic = IsMagneticallyMounted || _kind == SecurityEnemyKind.WallCrawler || _plant != null;
            var airborne = _kind == SecurityEnemyKind.Drone && !magnetic;
            for (var attempt = 0; attempt < 3; attempt++, distance *= .48f)
            {
                if (distance <= .003f) break;
                var delta = direction * distance;
                if (airborne) delta = LimitFlight(delta);
                if (delta.sqrMagnitude < .00001f || Vector3.Dot(delta, direction) <= 0f) continue;
                var at = original + delta;
                if (MovesIntoNeighbor(original, at)) continue;
                if (magnetic)
                {
                    if (!KickClearAlongFace(original, delta, up)) continue;
                    var sample = new Pose(at, transform.rotation);
                    if (_plant != null && (_railProbe == null || !_railProbe.Valid(sample, false))) continue;
                    if (_plant == null && _magneticProbe != null && !_magneticProbe.Valid(sample, false)) continue;
                    if (!KickHasSupport(at, up)) continue;
                }
                else
                {
                    if (!CanMove(delta) || !airborne && !KickHasSupport(at, up)) continue;
                }

                transform.position = at;
                if (airborne) _state.DroneVelocity *= .48f;
                _state.Escalation.MagneticRail = null;
                _state.Escalation.RailRun = 0f;
                _state.Escalation.RailRetreat = false;
                _state.Mill.Track = null;
                _state.Mill.Run = 0f;
                _state.Mill.ReturnRail = null;
                _state.Mill.ReturnRun = 0f;
                _state.GuardFollowingPath = false;
                _state.EnforcerFollowingPath = false;
                _crawlerNavigation?.Reset();
                if (_enforcer != null) _enforcer.PlaceShield(_state);
                return true; // one short collision-tested drift; no attack/patrol locomotion on top of it
            }

            _state.ReloadKickRemaining = 0f;
            return false;
        }

        private bool KickClearAlongFace(Vector3 point, Vector3 delta, Vector3 up)
        {
            var half = _kind is SecurityEnemyKind.Guard or SecurityEnemyKind.Enforcer ? up * .40f : Vector3.zero;
            var radius = _moveRadius * .90f;
            return half.sqrMagnitude > .0001f
                ? !Physics.CapsuleCast(point - half, point + half, radius, delta.normalized, delta.magnitude + .03f,
                    _geometry, QueryTriggerInteraction.Ignore)
                : !Physics.SphereCast(point, radius, delta.normalized, out _, delta.magnitude + .03f, _geometry,
                    QueryTriggerInteraction.Ignore);
        }

        private bool KickHasSupport(Vector3 point, Vector3 up)
        {
            var max = _moveRadius + (_kind is SecurityEnemyKind.Guard or SecurityEnemyKind.Enforcer ? .46f : .18f);
            return Physics.Raycast(point + up * .14f, -up, out var hit, max + .14f, _geometry, QueryTriggerInteraction.Ignore)
                   && Vector3.Dot(hit.normal, up) > .71f;
        }

        private static float KickEase(float fraction)
        {
            var x = 1f - Mathf.Clamp01(fraction);
            return 1f - x * x;
        }
    }
}
