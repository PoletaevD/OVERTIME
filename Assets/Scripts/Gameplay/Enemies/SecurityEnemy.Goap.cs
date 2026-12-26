using UnityEngine;

namespace Overtime
{
    internal sealed partial class SecurityEnemy
    {
#if UNITY_EDITOR
        // Observations only; never consulted by game logic or added to the rewind snapshots.
        private int _wallReads, _wallScans, _wallBanks, _wallStances, _wallLines;
        private float _wallFloorTime, _wallSurfaceTime;
        internal SecurityIntent CurrentSecurityIntent => _state.Goap.Intent;
        internal string WallDiagnostic =>
            $"p={transform.position:F2} sees={_state.SeesPlayer} contact={_state.Goap.ContactRemaining:F2} target={_state.Goap.LastContact:F2} intent={_state.Goap.Intent} motion={_state.State} cooldown={_state.Escalation.Replan:F2} floor={_wallFloorTime:F2} wall={_wallSurfaceTime:F2} reads/scans/banks/stances/clear={_wallReads}/{_wallScans}/{_wallBanks}/{_wallStances}/{_wallLines} choices={_state.Goap.SurfaceChoices} rail={_state.Escalation.MagneticRail != null} run={_state.Escalation.RailRun:F2}";
#endif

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
            internal bool ApproachBank;
            internal bool WallPatrolled;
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
            if (KnowsActivePlayer || _state.SeesPlayer && _director.HasLivingPlayer)
            {
                // Both use the current deterministic world tick. SeesPlayer
                // remains required by every firing/peek acceptance below.
                RememberGoapContact(target);
            }
            else
            {
                plan.ContactRemaining = Mathf.Max(0f, plan.ContactRemaining - step);
            }

            if (_state.Escalation.MagneticRail != null)
            {
                if (plan.ApproachBank)
                {
                    if (AdvanceToBankEntry(step)) return true;
                    // Failed/rescinded approaches may not advance a stale rail.
                    if (_state.Escalation.MagneticRail == null) return false;
                }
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
            // Walk the deployment lane even before gaining sight; thereafter reposition between clear shots.
            if (mounted && plan.ContactRemaining > 0f && (shotHere || !plan.WallPatrolled) && _state.Escalation.Replan <= 0f)
            {
                plan.WallPatrolled = true;
                _state.Escalation.Replan = shotHere ? .8f : 0f;
                var reposition = FindMagneticRail(plan.LastContact, playerUp, holdCurrentFace: true, tactical: true);
                if (reposition == null && _magneticProbe != null && _magneticProbe.ScanFlat(here, 2.3f) >= 1.5f)
                    reposition = _magneticProbe.Keep();
                if (reposition != null)
                {
                    _state.Escalation.MagneticRail = reposition;
                    _state.Escalation.RailRun = 0f;
                    _state.Escalation.RailRetreat = false;
                    plan.ApproachBank = false;
                    plan.RouteContact = plan.LastContact;
                    plan.Intent = SecurityIntent.SurfaceLine;
                    return AdvanceMagneticRail(step);
                }
            }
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
            // A timer may refresh costs, but must not move a valid corner underneath a walking actor.
            var committedFloor = plan.Intent == SecurityIntent.FloorLine &&
                (plan.LastContact - plan.RouteContact).sqrMagnitude < 1.5f * 1.5f &&
                (plan.FloorWaypoint - here.position).sqrMagnitude > .0025f;
            if (shotHere && plan.Intent is not (SecurityIntent.Fire or SecurityIntent.Reload) ||
                !committedFloor && plan.Replan <= 0f || plan.Intent == SecurityIntent.Fire ||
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
                        _geometry, HasGroundFiringLine, CanWalkFloorRoute, out waypoint, out var length))
                    {
                        floorEta = length / Mathf.Max(.1f, _moveSpeed);
                    }
                    if (_magneticLocomotion && _state.Escalation.Replan <= 0f)
                    {
                        surface = FindMagneticRail(known, _state.SeesPlayer ? playerUp : Vector3.up,
                            holdCurrentFace: mounted, tactical: true);
                        if (surface == null && !mounted && float.IsPositiveInfinity(floorEta) && _magneticProbe != null)
                            surface = FindSupportedBankEntry(here, known);
                        if (surface == null && mounted)
                        {
                            surface = FindMagneticRail(known, Vector3.up, holdCurrentFace: false);
                        }
                        if (surface != null)
                        {
                            var ending = surface[surface.Count - 1].Pose;
                            surfaceEta = Vector3.Distance(here.position, surface[0].Pose.position) / Mathf.Max(.1f, _moveSpeed) +
                                surface.Length / Mathf.Max(.1f, 1.15f * _moveSpeed) +
                                (mounted ? 0f : SurfaceCommitPenalty) +
                                TacticalRangePenalty(Vector3.Distance(known, ending.position));
                        }
                        else
                        {
                            _state.Escalation.Replan = .62f;
                        }
                    }
                }

#if UNITY_EDITOR
                _wallReads++;
                _wallFloorTime = floorEta;
                _wallSurfaceTime = surfaceEta;
#endif
                var approach = Vector3.zero;
                var coverOption = wantsCover ? SenseCover(known, role, out approach) : default;
                var coverArrival = coverOption.Exists && (coverOption.Foot - here.position).sqrMagnitude <= CoverArrive * CoverArrive;
                var coverTime = coverOption.Exists ? coverOption.Seconds : float.PositiveInfinity;
                var exposedCost = coverOption.Exists ? (cover.Concern > 0f ? 3.0f : 1.65f) : 0f;
                plan.Intent = _director.SecurityGoap.Resolve(loaded, shotHere, Mathf.Max(.15f, _state.ReloadRemaining),
                    floorEta, surfaceEta, coverArrival, coverTime, exposedCost);
                plan.Replan = .25f + (_rewardId & 7) * .028f;
                plan.FloorWaypoint = waypoint;
                plan.RouteContact = known;
                if (plan.Intent is SecurityIntent.ReachCover or SecurityIntent.CoverPress)
                {
                    PickCover(coverOption, approach);
                    return RunCover(target, step);
                }
                if (plan.Intent == SecurityIntent.SurfaceLine)
                {
                    _state.Escalation.MagneticRail = surface;
                    _state.Escalation.RailRun = 0f;
                    _state.Escalation.RailRetreat = false;
                    plan.ApproachBank = (surface[0].Pose.position - here.position).sqrMagnitude > .000001f;
                    if (surface.Banked)
                    {
                        plan.SurfaceChoices++;
                        if (!mounted) plan.ReturnRail = surface;
                    }
                    if (plan.ApproachBank) return AdvanceToBankEntry(step);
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
                plan.Intent = SecurityIntent.None;
                plan.Replan = 0f;
                return true; // Replan on the next tick; a second mover must not undo the turn.
            }

            TurnToward(delta, step);
            _state.State = SecurityEnemyState.Moving;
            return true;
        }

        // A door jamb or low separator may block direct floor-to-wall rails even though
        // a reachable staging lane beside it leads to a clear elevated stance.
        // Search only after both direct options fail; all candidates must have a proven
        // path to a firing stance before paying for any movement.
        private AnnexRail FindSupportedBankEntry(Pose here, Vector3 known)
        {
            var forward = Vector3.ProjectOnPlane(known - here.position, here.up);
            if (forward.sqrMagnitude < .04f) return null;
            forward.Normalize();
            var across = Vector3.Cross(here.up, forward);
            var stride = Mathf.Max(1f, _moveRadius * 4f);
            var best = float.PositiveInfinity;
            AnnexRail chosen = null;
            // Up to four floor segments and twelve heading probes per unsuccessful replan.
            for (var hop = 1; hop <= 2; hop++)
            for (var sign = -1; sign <= 1; sign += 2)
            {
                var heading = sign * across;
                var entry = here.position + heading * (hop * stride);
                var rotation = Quaternion.LookRotation(heading, here.up);
                if (!_magneticProbe.CanTurn(here, rotation) ||
                    !_magneticProbe.CanCrossFloor(here.position, entry) || !CanCrossGround(here.position, entry)) continue;
                var staging = new Pose(entry, rotation);
                var rail = FindMagneticRail(known, here.up, false, true, staging, forward);
                if (rail == null || !rail.Banked) continue;
                var cost = hop * stride / Mathf.Max(.1f, _moveSpeed) +
                    rail.Length / Mathf.Max(.1f, _moveSpeed * 1.15f) +
                    TacticalRangePenalty(Vector3.Distance(known, rail[rail.Count - 1].Pose.position));
                if (cost >= best) continue;
                best = cost;
                chosen = rail;
            }
            return chosen;
        }

        private bool AdvanceToBankEntry(float step)
        {
            ref var plan = ref _state.Goap;
            ref var travel = ref _state.Escalation;
            var here = new Pose(transform.position, transform.rotation);
            var delta = travel.MagneticRail[0].Pose.position - here.position;
            if (delta.sqrMagnitude < .000001f)
            {
                plan.ApproachBank = false;
                return false; // At true rail origin, start its normal turn on this tick.
            }
            if (_state.SeesPlayer && CanFireFromPose(here, plan.LastContact) ||
                plan.ContactRemaining <= 0f) return AbortBankEntry();
            var rotation = Quaternion.LookRotation(delta.normalized, here.up);
            var nextRot = Quaternion.RotateTowards(here.rotation, rotation, _yawSpeed * step);
            if (!_magneticProbe.Valid(new Pose(here.position, nextRot), false)) return AbortBankEntry();
            transform.rotation = nextRot;
            if (Quaternion.Angle(nextRot, rotation) > .1f) return true;
            var move = Vector3.ClampMagnitude(delta, _moveSpeed * step);
            // CanCrossGround includes a minimum length for graph edges; the final substep
            // can be shorter. The rail probe always checks real support at the new pose.
            if (!_magneticProbe.Valid(new Pose(here.position + move, nextRot), false) ||
                !TryMove(move, step)) return AbortBankEntry();
            _state.State = SecurityEnemyState.Moving;
            return true;
        }

        private bool AbortBankEntry()
        {
            _state.Escalation.MagneticRail = null;
            _state.Escalation.Replan = .62f;
            _state.Goap.ApproachBank = false;
            _state.Goap.ReturnRail = null;
            _state.Goap.Replan = 0f;
            return false;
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

        private bool CanWalkFloorRoute(Vector3 from, Vector3 to)
        {
            if (_neighbors != null)
            {
                var delta = to - from;
                var length = Mathf.Max(.000001f, delta.sqrMagnitude);
                foreach (var other in _neighbors)
                {
                    if (other == this || !other.EncounterReady || !other.Health.Alive) continue;
                    var offset = other.transform.position - from;
                    var t = Mathf.Clamp01(Vector3.Dot(offset, delta) / length);
                    var clearance = _moveRadius + other._moveRadius;
                    if (t > 0f && (offset - t * delta).sqrMagnitude < clearance * clearance) return false;
                }
            }
            return CanCrossGround(from, to);
        }

        private bool CanCrossGround(Vector3 from, Vector3 to)
        {
            var path = to - from;
            if (path.sqrMagnitude < .0001f || BlocksCarriageRoute(from, to)) return false;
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
