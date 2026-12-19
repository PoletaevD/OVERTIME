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
            internal Vector3 RouteContact;
            internal AnnexRail ReturnRail;
            internal uint SurfaceChoices;
            internal uint SurfaceTraversals;
            internal uint SurfaceShots;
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
            ref var cover = ref _state.Cover;
            cover.Concern = Mathf.Max(0f, cover.Concern - step);
            cover.ProbeDelay = Mathf.Max(0f, cover.ProbeDelay - step);
            cover.RecentPressure = Mathf.Max(0f, cover.RecentPressure - step);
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
                // Commit through a bank. A newly seen target only interrupts travel from a
                // stable supported stance that already offers a real shot.
                if (!_state.Escalation.RailRetreat && _state.SeesPlayer &&
                    (target - plan.RouteContact).sqrMagnitude > 4f &&
                    _magneticProbe.Valid(new Pose(transform.position, transform.rotation), false) &&
                    CanFireFromPose(new Pose(transform.position, transform.rotation), target))
                {
                    _state.Escalation.MagneticRail = null;
                    _state.Escalation.Replan = .65f;
                    plan.Replan = 0f;
                }
                else return AdvanceMagneticRail(step);
            }

            if (RunCover(target, step)) return true;

            // Do not cancel a committed bash or shot burst for a better route.
            var busy = _state.EnforcerBash || _state.State == SecurityEnemyState.Attacking &&
                (_state.PhaseRemaining > 0f || _state.ShotsRemaining > 0);
            if (busy || !_director.HasLivingPlayer || _state.DispatchLeft > 0f) return false;

            var mounted = IsMagneticallyMounted;
            if (plan.ContactRemaining <= 0f && !mounted)
            {
                plan.Intent = SecurityIntent.None;
                _state.GuardPursuingPlayer = false;
                if (_enforcer == null) return false; // Allow ordinary guard patrol with no target.
                _state.State = SecurityEnemyState.Idle;
                return true;
            }

            var here = new Pose(transform.position, transform.rotation);
            var shotHere = _state.SeesPlayer && CanFireFromPose(here, target);
            var role = _tactics?.RoleFor(this) ?? SecurityRole.Alone;
            var wantsCover = _coverUpper != null && plan.ContactRemaining > 0f &&
                (cover.Concern > 0f || role == SecurityRole.Reposition) &&
                (plan.LastContact - here.position).sqrMagnitude > 2.45f * 2.45f;
            var loaded = _enforcer != null || _state.Magazine > 0 && _state.ReloadRemaining <= 0f;
            plan.Replan = Mathf.Max(0f, plan.Replan - step);
            // Do not schedule needless planner jobs for agents whose plan is still executing.
            if (plan.Intent == SecurityIntent.Fire && shotHere && loaded &&
                (!wantsCover || plan.Replan > 0f)) return false;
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

                var coverOption = wantsCover ? SenseCover(known, role) : default;
                var coverArrival = coverOption.Exists && (coverOption.Foot - here.position).sqrMagnitude <= CoverArrive * CoverArrive;
                var coverTime = coverOption.Exists ? coverOption.Seconds : float.PositiveInfinity;
                var exposedCost = coverOption.Exists ? (cover.Concern > 0f ? 3.0f : 1.65f) : 0f;
                plan.Intent = _director.SecurityGoap.Resolve(loaded, shotHere, Mathf.Max(.15f, _state.ReloadRemaining),
                    floorEta, surfaceEta, coverArrival, coverTime, exposedCost);
                plan.Replan = .25f + (_rewardId & 7) * .028f;
                plan.FloorWaypoint = waypoint;
                if (plan.Intent is SecurityIntent.ReachCover or SecurityIntent.CoverPress)
                {
                    PickCover(coverOption);
                    return RunCover(target, step);
                }
                if (plan.Intent == SecurityIntent.SurfaceLine)
                {
                    _state.Escalation.MagneticRail = surface;
                    _state.Escalation.RailRun = 0f;
                    _state.Escalation.RailRetreat = false;
                    plan.RouteContact = known;
                    if (surface.Banked)
                    {
                        plan.SurfaceChoices++;
                        if (!mounted) plan.ReturnRail = surface;
                    }
                    return AdvanceMagneticRail(step);
                }
                if (mounted && !shotHere && plan.Intent == SecurityIntent.None && plan.ReturnRail is { } retreat)
                {
                    var ending = retreat[retreat.Count - 1].Pose;
                    if ((here.position - ending.position).sqrMagnitude < .04f &&
                        _magneticProbe.CanTurn(here, ending.rotation))
                    {
                        transform.rotation = Quaternion.RotateTowards(here.rotation, ending.rotation, _yawSpeed * step);
                        if (Quaternion.Angle(transform.rotation, ending.rotation) <= 1f)
                        {
                            _state.Escalation.MagneticRail = retreat;
                            _state.Escalation.RailRun = retreat.Length;
                            _state.Escalation.RailRetreat = true;
                            plan.ReturnRail = null;
                        }
                        else plan.Replan = 0f;
                        return true;
                    }
                }
            }

            if (plan.Intent == SecurityIntent.Reload)
            {
                _state.State = SecurityEnemyState.Reloading;
                return true; // AdvanceGuardReload remains the one magazine/timing owner.
            }
            if (plan.Intent != SecurityIntent.FloorLine) return false;
            var delta = plan.FloorWaypoint - transform.position;
            var next = transform.position + Vector3.ClampMagnitude(delta, _moveSpeed * step);
            if (delta.sqrMagnitude <= .0025f || !CanCrossGround(transform.position, next) || !TryMove(delta, step))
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
            _enforcer == null ? GuardCanFireAtRailPose(pose, target, validateMuzzle: true) : EnforcerCanFireFromPose(pose, target);

        private bool EnforcerCanFireFromPose(Pose pose, Vector3 target)
        {
            // Held shield stays in front of the enforcer, so an angle the port cannot reach is
            // not a firing opportunity. Losing the shield opens the weapon's normal pitch range.
            var origin = pose.position + pose.rotation * Vector3.Scale(_attackOrigin, transform.lossyScale);
            var toTarget = target - origin;
            var range = _stagedEncounter ? 1.35f * _detectionRange : _detectionRange;
            return toTarget.sqrMagnitude <= range * range &&
                _enforcer.CanFireFrom(pose, target, origin, _state.EnforcerShieldDropped, _geometry);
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
