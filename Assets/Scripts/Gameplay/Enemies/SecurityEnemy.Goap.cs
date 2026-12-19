using UnityEngine;

namespace Overtime
{
    internal sealed partial class SecurityEnemy
    {
        private const float GoapContactSeconds = 4f;
        private const float SurfaceCommitPenalty = .65f;

        // Only this temporal state, plus the existing Escalation rail, survives a saved frame.
        internal struct GoapMemory
        {
            internal float ContactRemaining;
            internal Vector3 LastContact;
            internal float Replan;
            internal Vector3 FloorWaypoint;
            internal SecurityIntent Intent;
        }

        private bool UsesGoap => _director.UsesSecurityGoap && Duty == AnnexDuty.None &&
            Kind is SecurityEnemyKind.Guard or SecurityEnemyKind.Enforcer;

        private void RememberGoapContact(Vector3 target)
        {
            _state.Goap.ContactRemaining = GoapContactSeconds;
            _state.Goap.LastContact = target;
        }

        private bool ExecuteGoapMovement(Vector3 target, Vector3 playerUp, float step)
        {
            ref var plan = ref _state.Goap;
            if (_state.SeesPlayer && _director.HasLivingPlayer)
            {
                RememberGoapContact(target);
            }
            else
            {
                plan.ContactRemaining = Mathf.Max(0f, plan.ContactRemaining - step);
            }

            if (_state.Escalation.MagneticRail != null)
            {
                return AdvanceMagneticRail(step);
            }

            // Do not cancel a committed bash or shot burst for a better route.
            var busy = _state.EnforcerBash || _state.State == SecurityEnemyState.Attacking &&
                (_state.PhaseRemaining > 0f || _state.ShotsRemaining > 0);
            if (busy || !_director.HasLivingPlayer || _state.DispatchLeft > 0f) return false;

            var mounted = IsMagneticallyMounted;
            if (plan.ContactRemaining <= 0f && !mounted)
            {
                plan.Intent = SecurityIntent.None;
                return false; // Preserve ordinary idle/patrol until the enemy knows where to look.
            }

            var here = new Pose(transform.position, transform.rotation);
            var shotHere = _state.SeesPlayer && CanFireFromPose(here, target);
            var loaded = _enforcer != null || _state.Magazine > 0 && _state.ReloadRemaining <= 0f;
            plan.Replan = Mathf.Max(0f, plan.Replan - step);
            // Do not schedule needless planner jobs for agents whose plan is still executing.
            if (plan.Intent == SecurityIntent.Fire && shotHere && loaded) return false;
            if (plan.Intent == SecurityIntent.Reload && !loaded && shotHere) return true;
            if (shotHere && plan.Intent is not (SecurityIntent.Fire or SecurityIntent.Reload) ||
                plan.Replan <= 0f || plan.Intent == SecurityIntent.Fire ||
                plan.Intent == SecurityIntent.Reload && loaded)
            {
                var known = plan.ContactRemaining > 0f ? plan.LastContact : DeploymentPosition;
                var floorEta = float.PositiveInfinity;
                var surfaceEta = float.PositiveInfinity;
                var waypoint = here.position;
                AnnexRail surface = null;
                if (!shotHere)
                {
                    var ground = _enforcer != null ? _enforcerNavigation : _guardNavigation;
                    if (!mounted && ground != null && ground.TryFiringRoute(here.position, known, _moveRadius,
                        _geometry, HasGroundFiringLine, CanCrossGround, out waypoint, out var length))
                    {
                        floorEta = length / Mathf.Max(.1f, _moveSpeed);
                    }
                    if (_magneticLocomotion && _state.Escalation.Replan <= 0f)
                    {
                        surface = FindMagneticRail(known, _state.SeesPlayer ? playerUp : Vector3.up,
                            holdCurrentFace: mounted, tactical: true);
                        if (surface == null && mounted)
                        {
                            surface = FindMagneticRail(known, Vector3.up, holdCurrentFace: false);
                        }
                        if (surface != null)
                        {
                            var ending = surface[surface.Count - 1].Pose;
                            surfaceEta = surface.Length / Mathf.Max(.1f, 1.15f * _moveSpeed) +
                                (mounted ? 0f : SurfaceCommitPenalty) +
                                TacticalRangePenalty(Vector3.Distance(known, ending.position));
                        }
                        else
                        {
                            _state.Escalation.Replan = .62f;
                        }
                    }
                }

                plan.Intent = _director.SecurityGoap.Resolve(loaded, shotHere, Mathf.Max(.15f, _state.ReloadRemaining),
                    floorEta, surfaceEta);
                plan.Replan = .25f + (_rewardId & 7) * .028f;
                plan.FloorWaypoint = waypoint;
                if (plan.Intent == SecurityIntent.SurfaceLine)
                {
                    _state.Escalation.MagneticRail = surface;
                    _state.Escalation.RailRun = 0f;
                    _state.Escalation.RailRetreat = false;
                    return AdvanceMagneticRail(step);
                }
            }

            if (plan.Intent == SecurityIntent.Reload)
            {
                _state.State = SecurityEnemyState.Reloading;
                return true; // AdvanceGuardReload remains the one magazine/timing owner.
            }
            if (plan.Intent != SecurityIntent.FloorLine) return false;
            var delta = plan.FloorWaypoint - transform.position;
            if (delta.sqrMagnitude <= .0025f || !TryMove(delta, step))
            {
                plan.Replan = 0f;
                return false;
            }

            TurnToward(delta, step);
            _state.State = SecurityEnemyState.Moving;
            return true;
        }

        private bool HasGroundFiringLine(Vector3 position, Vector3 target)
        {
            var heading = Vector3.ProjectOnPlane(target - position, Vector3.up);
            if (heading.sqrMagnitude < .04f) return false;
            return CanFireFromPose(new Pose(position, Quaternion.LookRotation(heading, Vector3.up)), target);
        }

        private bool CanFireFromPose(Pose pose, Vector3 target) =>
            _enforcer == null ? GuardCanFireAtRailPose(pose, target) : EnforcerCanFireFromPose(pose, target);

        private bool EnforcerCanFireFromPose(Pose pose, Vector3 target)
        {
            // Held shield stays in front of the enforcer, so an angle the port cannot reach is
            // not a firing opportunity. Losing the shield opens the weapon's normal pitch range.
            var origin = pose.position + pose.rotation * Vector3.Scale(_attackOrigin, transform.lossyScale);
            var toTarget = target - origin;
            var run = Vector3.ProjectOnPlane(toTarget, pose.up).magnitude;
            var lift = Vector3.Dot(toTarget, pose.up);
            var pitch = Mathf.Atan2(lift, run) * Mathf.Rad2Deg;
            var range = _stagedEncounter ? 1.35f * _detectionRange : _detectionRange;
            return run > .1f && toTarget.sqrMagnitude <= range * range &&
                (_state.EnforcerShieldDropped || Mathf.Abs(pitch) <= 21f) &&
                !Physics.Linecast(origin, target, _geometry, QueryTriggerInteraction.Ignore);
        }

        private bool CanCrossGround(Vector3 from, Vector3 to)
        {
            var path = to - from;
            if (path.sqrMagnitude < .0001f) return false;
            var half = Vector3.up * .40f;
            if (Physics.CapsuleCast(from - half, from + half, _moveRadius, path.normalized, out _,
                    path.magnitude + .03f, _geometry, QueryTriggerInteraction.Ignore) ||
                Physics.CheckCapsule(to - half, to + half, _moveRadius - .025f, _geometry,
                    QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            // Prevent the A* shortcut from crossing an unsupported gap between platforms.
            var samples = Mathf.Max(1, Mathf.CeilToInt(path.magnitude / .55f));
            for (var i = 1; i <= samples; i++)
            {
                var origin = Vector3.Lerp(from, to, i / (float)samples);
                if (!Physics.Raycast(origin, Vector3.down, out var ground, .40f + _moveRadius + .30f,
                        _geometry, QueryTriggerInteraction.Ignore) || ground.normal.y < .65f)
                {
                    return false;
                }
            }
            return true;
        }

        private float TacticalRangePenalty(float distance) => Mathf.Abs(distance - _preferredRange) * .08f;
    }
}
