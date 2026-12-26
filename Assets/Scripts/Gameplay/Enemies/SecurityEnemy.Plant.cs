using UnityEngine;

namespace Overtime
{
    internal sealed partial class SecurityEnemy
    {
        // The socket remains responsible for reward, history, wave timing and health.
        // No second actor, moving trigger or orphan hazard survives a rewind.
        internal const float PressLead = .14f;
        internal const float RepairSeconds = 3f;
        internal const float AxleSeat = .92f;
        private const float Stroke = 27.5f;
        private const float RollSpeed = 34.4f;
        private const float RamApproachSpeed = 9.975f;
        private const float RepairTravel = 7.35f;
        private const float ServiceBudgetReferenceSpeed = 6.7f;
        internal const float ServiceReplanDistance = 1.75f;
        internal const float ServiceShortRetry = .23f;
        internal const float PressSetupRetry = .24f;
        private const float HealingReach = 8f;
        private const float HealingPerSecond = 5f;
        private const float ServiceReach = 3.8f;
        private const float MountedWeldReach = 4.45f;
        private AnnexPlant _plant;
        private AnnexRail.Probe _railProbe;
        private EnforcerNavigation _serviceNavigation;
        private TemporalActor[] _plantHazards;
        private bool Press => _annexDuty == AnnexDuty.Press;
        internal AnnexRail PlantPath => _state.Mill.Track;
        internal SecurityEnemy ServiceTarget => _state.Mill.Slot > 0 && _neighbors != null
            ? _neighbors[_state.Mill.Slot - 1] : null;
        internal bool ServicePaid => _state.Mill.Spent;

        internal struct MillState
        {
            internal AnnexRail Track;
            internal float Run;
            internal float Flash;
            internal int Slot;
            internal float ScanDelay;
            internal AnnexRail ReturnRail;
            internal float ReturnRun;
            internal float SearchTime;
            internal float SearchBudget;
            internal int DeferredSlot;
            internal float RetryDelay;
            internal uint Weave;
            internal Vector3Int HealingSlots; // stable encounter slots, one-based, included in rewind
            internal float HealingScan;
            internal bool Spent;
            internal AnnexMachineMotion Motion;
            internal Vector3 ServicePlanPoint;
            internal bool PressSetup;
            internal float PressTurnBlocked;
            internal float PressSetupTime;
            internal float BackoffLeft;
            internal int ServiceMisses;
        }

        internal static AnnexDuty PlantFor(RouteNode node, int seed)
        {
            if (node?.Deck != 2 || node.Room == null || node.Room.IsQuiet ||
                node.Room.Category is RoomCategory.Entry or RoomCategory.Executor)
                return AnnexDuty.None;

            // Both branches introduce pressure before repairs; Relay teaches its
            // flyer alone, Negative Shaft stays free for gravity traversal.
            return node.Room.Id switch
            {
                "annex-index" or "annex-spool" => AnnexDuty.Press,
                "annex-vault" or "annex-audit" => AnnexDuty.Reclaim,
                "annex-cold" => (seed & 2) == 0 ? AnnexDuty.Press : AnnexDuty.Reclaim,
                "annex-dispatch" => (seed & 2) == 0 ? AnnexDuty.Reclaim : AnnexDuty.Press,
                _ => AnnexDuty.None
            };
        }

        internal static void AssignPlant(RouteNode node, int seed, SecurityEnemy[] sockets, TemporalActor[] fixtures)
        {
            if (node?.Deck != 2 || node.Room == null || node.Room.IsQuiet ||
                node.Room.Category is RoomCategory.Entry or RoomCategory.Executor) return;
            foreach (var actor in sockets) actor.EnableWreck();
            var duty = PlantFor(node, seed);
            if (duty == AnnexDuty.None) return;
            Physics.SyncTransforms();
            // Reserve the first guard for Ward and prefer a later wave. Never
            // fall back to a floating socket or a malformed ground placement.
            var originalCount = node.Room.Variants[node.Variant].OriginalCount;
            for (var i = originalCount - 1; i >= 0; --i)
            {
                var actor = sockets[i];
                if (actor.Kind != SecurityEnemyKind.Guard || actor.Duty != AnnexDuty.None ||
                    actor._body is not BoxCollider box || box.transform != actor.transform || actor._weakPoint != null)
                    continue;
                if (!actor.TrySeat(actor.transform.position, out var seat)) continue;
                var forward = Vector3.ProjectOnPlane(actor.transform.forward, Vector3.up);
                if (forward.sqrMagnitude < .01f) continue;
                var rotation = Quaternion.LookRotation(forward);
                var isPress = duty == AnnexDuty.Press;
                var size = isPress ? new Vector3(1.02f,1.26f,1f) : new Vector3(.9f,1.73f,.78f);
                var center = new Vector3(0f, .5f * size.y + .009f - AxleSeat, 0f);
                if (Physics.CheckBox(seat + center, .5f * size - Vector3.one * .015f,
                    rotation, actor._geometry, QueryTriggerInteraction.Ignore)) continue;
                var rig = AnnexPlant.Build(actor, duty);
                if (rig == null) return;
                actor.transform.SetPositionAndRotation(seat, rotation);
                actor._plant = rig;
                actor._railProbe = new AnnexRail.Probe(actor);
                actor._plantHazards = fixtures;
                actor._annexDuty = duty;
                actor._attackOrigin = new Vector3(0f, isPress ? .04f : .45f, .18f);
                actor._moveRadius = isPress ? .51f : .47f;
                box.size = size;
                box.center = center;
                // The bright front bearing / display stands proud of the body.
                var lens = actor.gameObject.AddComponent<BoxCollider>();
                lens.center = new Vector3(0f, (isPress ? .916f : 1.56f) - AxleSeat, isPress ? .498f : .39f);
                lens.size = isPress ? new Vector3(.31f,.31f,.092f) : new Vector3(.62f,.219f,.072f);
                actor._weakPoint = lens;
                actor._presentation.SetDeployed(false);
                return;
            }
        }

        // An authored ground slot is required before either chassis can bank.
        private bool TrySeat(Vector3 point, out Vector3 center)
        {
            center = point;
            if (!Physics.Raycast(point + Vector3.up * .05f, Vector3.down, out var floor,
                AxleSeat + .145f, _geometry, QueryTriggerInteraction.Ignore) ||
                floor.normal.y < .97f || !floor.transform.IsChildOf(transform.parent)) return false;
            center.y = floor.point.y + AxleSeat;
            return Mathf.Abs(center.y - point.y) < .09f;
        }

        private bool BusyFloor()
        {
            if (_plantHazards != null)
                foreach (var actor in _plantHazards)
                    if (actor is ArenaHazard hazard && hazard.Phase is HazardPhase.Warning or HazardPhase.Active)
                        return true;
            if (_neighbors != null)
                foreach (var foe in _neighbors)
                    if (foe != this && foe.EncounterReady && foe.Health.Alive && foe.Duty == AnnexDuty.Carbon &&
                        foe.State is SecurityEnemyState.Aiming or SecurityEnemyState.Attacking) return true;
            return false;
        }

        private bool SimulatePlant(Vector3 target, float step)
        {
            ref var mill = ref _state.Mill;
            mill.Flash = Mathf.MoveTowards(mill.Flash, 0f, 6f * step);
            _state.GuardReplan -= step;
            mill.ScanDelay -= step;
            mill.RetryDelay -= step;
            if (!_health.Alive || _state.DispatchLeft > 0f) return true;
            if (!Press && _state.State == SecurityEnemyState.Recovering && _state.PhaseRemaining > 0f) return true;
            if (Press) SimulatePress(target, step);
            else Service(target, step);
            return true;
        }

        private void SimulatePress(Vector3 target, float step)
        {
            ref var mill = ref _state.Mill;
            if (mill.BackoffLeft > 0f && BackOffPress(step)) return;
            if (_state.State == SecurityEnemyState.Aiming)
            {
                if (_state.PhaseRemaining > 0f)
                {
                    // Roll into the visible lane, but don't push the player during the tell.
                    if ((target - transform.position).sqrMagnitude > 1.8f * 1.8f)
                        AdvanceRail(Mathf.Min(2f * step, Mathf.Max(0f, mill.Track.Length - mill.Run - 1f)));
                    return;
                }
                _state.Attacks++;
                _state.State = SecurityEnemyState.Attacking;
                mill.Motion = AnnexMachineMotion.Committed;
                _state.PhaseRemaining = (mill.Track.Length - mill.Run) / RollSpeed;
                _plant.Cue(1, _director.Mode);
                return;
            }
            if (_state.State == SecurityEnemyState.Attacking)
            {
                // Commit to the route shown before release, never to a moving player.
                var p = transform.position;
                var face = p + transform.forward * .55f - transform.up * .39f;
                var side = transform.right * .395f;
                // Sweep the bumper forward; faster travel does not make it wider.
                var sweep = transform.forward * Mathf.Min(RollSpeed * step, mill.Track.Length - mill.Run);
                if (TouchesPlayer(face - side, face + side, .205f) ||
                    TouchesPlayer(face - side + sweep, face + side + sweep, .205f))
                {
                    _director.DamagePlayer(ScaledDamage(16), p);
                    RecoverPlant(3);
                    BackOffPress(step);
                }
                else if (!AdvanceRail(step * RollSpeed))
                {
                    RecoverPlant(2);
                    BackOffPress(step);
                }
                return;
            }

            var to = target - transform.position;
            var plane = Vector3.ProjectOnPlane(to, transform.up);
            var heading = plane.sqrMagnitude > .025f ? plane.normalized : transform.forward;
            const float engage = 16f;
            var canStart = _state.SeesPlayer && _director.CanDamagePlayer && _state.Cooldown <= 0f &&
                to.sqrMagnitude <= engage * engage && !BusyFloor();
            if (mill.PressSetup)
            {
                // A blocked projected charge needs a new stance, not another stationary scan
                // of the same pixels. The setup route never starts damage or draws a warning.
                mill.PressSetupTime += step;
                Approach(target, step, pressSetup: true);
                if (mill.Track == null && (mill.Run > 0f || mill.PressSetupTime >= .92f))
                {
                    // A temporarily closed route can reopen even when all side lanes are sealed.
                    // Retry the main charge from a stable supported pose after a short bounded search.
                    mill.PressSetup = false;
                    mill.Run = 0f;
                    _state.GuardReplan = 0f;
                }
                return;
            }
            // Finish crossing the seam before replacing a banked pursuit lane.
            if (mill.Track != null && mill.Run > 0f && !_railProbe.Valid(new Pose(transform.position, transform.rotation), false))
            {
                if (!AdvanceRail(step * RamApproachSpeed)) RecoverPlant(2);
                return;
            }
            if (canStart && _state.GuardReplan <= 0f)
            {
                mill.Track = null;
                mill.Run = 0f;
                var start = transform.rotation;
                if (FacePlant(heading, step))
                {
                    mill.PressTurnBlocked = 0f;
                    if (_railProbe.Scan(new Pose(transform.position, transform.rotation), Stroke) > 1.05f)
                    {
                        mill.Track = _railProbe.Keep();
                        mill.Run = 0f;
                        _state.State = SecurityEnemyState.Aiming;
                        mill.Motion = AnnexMachineMotion.Windup;
                        _state.DirectionLocked = true;
                        _state.PhaseRemaining = PressLead;
                        _plant.Cue(0, _director.Mode);
                        return;
                    }
                    BeginPressSetup();
                    return;
                }
                mill.PressTurnBlocked = Quaternion.Angle(start, transform.rotation) > .05f ? 0f : mill.PressTurnBlocked + step;
                if (mill.PressTurnBlocked >= PressSetupRetry)
                {
                    BeginPressSetup();
                    return;
                }
                // Turning toward a fresh lane isn't a reason to brake.
                var distance = (Vector3.Dot(transform.forward, heading) < 0f ? -1f : 1f) * RamApproachSpeed * .4f * step;
                var pose = new Pose(transform.position + transform.forward * distance, transform.rotation);
                if (_railProbe.Valid(pose, false) && !MovesIntoNeighbor(transform.position, pose.position) &&
                    (pose.position - target).sqrMagnitude > 1.35f * 1.35f)
                {
                    transform.position = pose.position;
                    _state.StrideDistance += distance;
                    _state.State = SecurityEnemyState.Moving;
                    mill.Motion = AnnexMachineMotion.Pursuit;
                }
                return;
            }
            mill.PressTurnBlocked = 0f;
            Approach(target, step);
        }

        // Retrace the checked surface in reverse, nose still facing forward. At
        // point-blank range there may be no forward distance to retrace yet.
        private bool BackOffPress(float step)
        {
            ref var mill = ref _state.Mill;
            var distance = Mathf.Min(RamApproachSpeed * step, mill.BackoffLeft);
            var traced = mill.Track != null && mill.Run > .0001f;
            if (traced) distance = Mathf.Min(distance, mill.Run);
            var pose = traced ? mill.Track.At(mill.Run - distance) :
                new Pose(transform.position - transform.forward * distance, transform.rotation);
            if (!_railProbe.Valid(pose, traced) || MovesIntoNeighbor(transform.position, pose.position))
            {
                mill.BackoffLeft = 0f;
                mill.Track = null;
                _state.GuardReplan = 0f;
                return false;
            }
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            _state.Aim = transform.forward;
            _state.StrideDistance -= distance;
            if (traced) mill.Run -= distance;
            mill.BackoffLeft = Mathf.Max(0f, mill.BackoffLeft - distance);
            // Do not hand over to turning/replanning mid-fillet.
            if (mill.BackoffLeft < .0001f && traced && mill.Run > .0001f && !_railProbe.Valid(pose, false))
                mill.BackoffLeft = RamApproachSpeed * step;
            if (mill.BackoffLeft < .0001f)
            {
                mill.BackoffLeft = 0f;
                mill.Track = null;
                _state.GuardReplan = 0f;
            }
            return true;
        }

        private void BeginPressSetup()
        {
            ref var mill = ref _state.Mill;
            mill.PressSetup = true;
            mill.PressTurnBlocked = 0f;
            mill.PressSetupTime = 0f;
            mill.Track = null;
            mill.Run = 0f;
            mill.Motion = AnnexMachineMotion.Replan;
            _state.GuardReplan = 0f;
        }

        private bool FacePlant(Vector3 heading, float step)
        {
            if (heading.sqrMagnitude < .0001f) return true;
            var desired = Quaternion.LookRotation(heading, transform.up);
            var rotation = Quaternion.RotateTowards(transform.rotation, desired, (Press ? 305f : 290f) * step);
            if (!_railProbe.Valid(new Pose(transform.position, rotation), false)) return false;
            transform.rotation = rotation;
            _state.Aim = transform.forward;
            return Quaternion.Angle(rotation, desired) < 1f;
        }

        private void Approach(Vector3 target, float step, bool pressSetup = false)
        {
            ref var mill = ref _state.Mill;
            mill.Motion = pressSetup ? AnnexMachineMotion.Replan : AnnexMachineMotion.Pursuit;
            _state.State = SecurityEnemyState.Moving;
            if (mill.Track == null)
            {
                if (_state.GuardReplan > 0f) return;
                _state.GuardReplan = pressSetup ? PressSetupRetry : .42f;
                var at = transform.position;
                var up = transform.up;
                var direct = Vector3.ProjectOnPlane(target - at, up).normalized;
                if (direct.sqrMagnitude < .01f) direct = transform.forward;
                var best = Vector3.Distance(target, at) + (pressSetup ? 2.45f : .75f);
                // Try a direct run first; use a bank or a short detour only if
                // the direct approach ends behind cover or beneath a high mount.
                for (var n = 0; n < 8; ++n)
                {
                    var offset = n == 0 ? 0f : ((n + 1) / 2) * (n % 2 == 0 ? -45f : 45f);
                    var heading = Quaternion.AngleAxis(offset, up) * direct;
                    var pose = new Pose(at, Quaternion.LookRotation(heading, up));
                    // RECLAIM leaves floor patrol only to reach a certified weld stance.
                    var reach = pressSetup ? 5.4f : 21f;
                    if (pressSetup && !_railProbe.CanTurn(new Pose(at, transform.rotation), pose.rotation)) continue;
                    if ((Press ? _railProbe.Scan(pose, reach) : _railProbe.ScanFlat(pose, reach)) <
                        (pressSetup ? 1.1f : .3f)) continue;
                    var score = _railProbe.Nearest(target, out var count);
                    if (pressSetup)
                    {
                        // Bounded detour may begin sideways (the direct lane is precisely
                        // what failed). Seek a standable end, with extra value for a shot line.
                        var route = _railProbe.Keep();
                        var end = route.At(route.Length);
                        if (!_railProbe.Valid(end, false)) continue;
                        score = Vector3.Distance(end.position, target) - (Physics.Linecast(end.position +
                            end.rotation * _attackOrigin, target, _geometry, QueryTriggerInteraction.Ignore) ? 0f : 1.25f)
                            - route.Length * .32f;
                        if (score >= best) continue;
                        best = score;
                        mill.Track = route;
                        continue;
                    }
                    if (score >= best) continue;
                    best = score;
                    mill.Track = _railProbe.Keep(count);
                    if (score < 1.15f) break;
                }
                mill.Run = 0f;
            }
            if (mill.Track == null)
            {
                _state.State = SecurityEnemyState.Idle;
                return;
            }
            if (mill.Run <= 0f && !FacePlant(mill.Track[0].Pose.rotation * Vector3.forward, step))
            {
                if (_state.GuardReplan <= -.74f) mill.Track = null;
                return;
            }
            if (!AdvanceRail(step * (Press ? RamApproachSpeed : RepairTravel)))
            {
                mill.Track = null;
                if (Press) _state.GuardReplan = mill.Run > 0f ? 0f : PressSetupRetry;
            }
        }

        private bool AdvanceRail(float amount)
        {
            ref var mill = ref _state.Mill;
            var nextRun = Mathf.Min(mill.Track.Length, mill.Run + amount);
            var next = mill.Track.At(nextRun);
            if (!_railProbe.Valid(next, true) || MovesIntoNeighbor(transform.position, next.position))
                return false;
            transform.SetPositionAndRotation(next.position, next.rotation);
            _state.Aim = transform.forward;
            _state.StrideDistance += nextRun - mill.Run;
            mill.Run = nextRun;
            return mill.Run < mill.Track.Length - .0001f;
        }

        private bool TouchesPlayer(Vector3 a, Vector3 b, float radius)
        {
            if (!_director.CanDamagePlayer) return false;
            var capsule = _director.PlayerCapsule;
            // Minimize segment distance to the real capsule, regardless of gravity.
            var lo = 0f;
            var hi = 1f;
            for (var n = 0; n < 7; ++n)
            {
                var u = .5f * (lo + hi);
                var p = Vector3.Lerp(a, b, u);
                var gap = p - capsule.ClosestPoint(p);
                if (gap.sqrMagnitude <= radius * radius)
                    return !Physics.Linecast(a, p - gap, _geometry, QueryTriggerInteraction.Ignore);
                if (Vector3.Dot(gap, b - a) > 0f) hi = u;
                else lo = u;
            }
            return false;
        }

        private bool WoundedAlly(SecurityEnemy ally) =>
            ally != null && ally != this && ally._encounter == _encounter && ally._encounterReady &&
            !ally._deathCommitted && ally.Health.Alive && ally.Health.PreciseCurrent < ally.Health.Maximum;

        private bool EligibleService(SecurityEnemy other)
        {
            if (WoundedAlly(other)) return true;
            if (other == null || other == this || other._encounter != _encounter || !other._encounterReady || other._deathCommitted ||
                other._plant != null || other.IsReturnToSender || other.Order != FieldOrder.Standard ||
                other.Duty is not (AnnexDuty.None or AnnexDuty.Reader) ||
                other.Kind is not (SecurityEnemyKind.Guard or SecurityEnemyKind.Drone or SecurityEnemyKind.Auditor))
                return false;
            if (other.Health.Alive) return false;
            if (other.Kind == SecurityEnemyKind.Guard) return other._state.DeathTime >= .48f;
            // A small wreck can fit where its rebuilt chassis cannot. Do not ignore
            // living patients for an impossible weld; check again if scenery changes.
            return other.WreckSettled && other.RecommissionVolumeClear(other.ServiceOrigin, other.ServiceRotation);
        }

        private int FindServiceTarget()
        {
            var wreck = -1;
            var patient = -1;
            var nearestWreck = float.PositiveInfinity;
            var nearestPatient = float.PositiveInfinity;
            for (var j = 0; j < _neighbors.Length; ++j)
            {
                var ally = _neighbors[j];
                if (!EligibleService(ally) || _state.Mill.RetryDelay > 0f && _state.Mill.DeferredSlot == j + 1) continue;
                // Encounter-scoped knowledge, not an optical or distance sensor.
                // Keep all physical support/weld checks in the approach and channel.
                var gap = Vector3.Distance(ally.ServicePoint, transform.position);
                var cost = gap + (ally.Kind == SecurityEnemyKind.Guard ? 4f : 0f);
                if (!ally.Health.Alive && !_state.Mill.Spent && cost < nearestWreck)
                {
                    nearestWreck = cost;
                    wreck = j;
                }
                else if (ally.Health.Alive && cost < nearestPatient)
                {
                    nearestPatient = cost;
                    patient = j;
                }
            }
            return wreck >= 0 ? wreck : patient;
        }

        private bool ClearRepair(SecurityEnemy ally) => ClearRepair(ally, AttackOrigin);

        private bool ClearRepair(SecurityEnemy ally, Vector3 origin)
        {
            var at = ally.ServicePoint;
            // Fixed pedestals do not move to meet the technician. Let the weld bridge
            // the platform lip while still requiring the same unobstructed line for
            // preview, channel and completion as a floor wreck.
            var reach = ally.Health.Alive ? HealingReach : ally.Kind == SecurityEnemyKind.Auditor ? MountedWeldReach : ServiceReach;
            return (at - origin).sqrMagnitude <= reach * reach &&
                !Physics.Linecast(origin, at, _geometry, QueryTriggerInteraction.Ignore);
        }

        private bool CanHeal(SecurityEnemy ally)
        {
            return WoundedAlly(ally) && ClearRepair(ally);
        }

        private bool HealNearby(float step)
        {
            ref var mill = ref _state.Mill;
            if (_neighbors == null || !_director.CanDamageWorld || _state.Cooldown > 0f) return false;
            ref var slots = ref mill.HealingSlots;
            for (var i = 0; i < 3; i++)
                if (slots[i] != 0 && !CanHeal(_neighbors[slots[i] - 1])) slots[i] = 0;

            mill.HealingScan -= step;
            if (mill.HealingScan <= 0f)
            {
                mill.HealingScan = .16f;
                for (var i = 0; i < 3; ++i)
                {
                    if (slots[i] != 0) continue;
                    var nearest = float.PositiveInfinity;
                    for (int j = 0; j < _neighbors.Length; ++j)
                    {
                        var id = j + 1;
                        if (slots.x == id || slots.y == id || slots.z == id || !CanHeal(_neighbors[j])) continue;
                        var distance = (_neighbors[j].ServicePoint - AttackOrigin).sqrMagnitude;
                        if (distance >= nearest) continue;
                        nearest = distance;
                        slots[i] = id;
                    }
                    if (slots[i] == 0) break;
                }
            }

            if (slots == Vector3Int.zero) return false;
            for (var i = 0; i < 3; ++i)
            {
                if (slots[i] == 0) continue;
                var hp = _neighbors[slots[i] - 1].Health;
                hp.RestorePrecise(hp.PreciseCurrent + HealingPerSecond * step);
            }
            mill.Track = null;
            mill.Motion = AnnexMachineMotion.Committed;
            _state.State = SecurityEnemyState.Idle;
            return true;
        }

        private void Service(Vector3 player, float step)
        {
            ref var mill = ref _state.Mill;
            var ally = ServiceTarget;
            if (_state.State == SecurityEnemyState.Aiming)
            {
                if (!EligibleService(ally) || ally.Health.Alive || !ClearRepair(ally))
                {
                    RecoverPlant(2);
                    return;
                }
                if (_state.PhaseRemaining <= 0f)
                {
                    mill.Spent = Recommission(ally);
                    if (mill.Spent) _state.Attacks++;
                    RecoverPlant(mill.Spent ? 3 : 2);
                }
                else if (_state.PhaseRemaining <= 2.1f && !_state.DirectionLocked)
                {
                    _state.DirectionLocked = true;
                    mill.Motion = AnnexMachineMotion.Committed;
                    _plant.Cue(1, _director.Mode);
                }
                return;
            }

            if (_state.Cooldown > 0f || _neighbors == null || !EligibleService(ally) || mill.Spent && !ally.Health.Alive)
            {
                // Do not let Standby inherit a chase rail after a moving
                // ally leaves service eligibility or is still falling.
                if (mill.Slot != 0)
                {
                    mill.Slot = 0;
                    mill.Track = null;
                    mill.Run = 0f;
                    mill.ServiceMisses = 0;
                }
                // A bank committed for service remains reversible even if its
                // target is lost or the weld is interrupted.
                if (RetreatServiceRail(step)) return;
                // Do not turn toward a new casualty halfway through a tight magnetic bank.
                if (mill.Track != null && mill.Run > 0f && !_railProbe.Valid(new Pose(transform.position, transform.rotation), false))
                {
                    Standby(player, step);
                    return;
                }

                // A settled wreck retains its old one-shot priority; living links never spend it.
                if (_state.Cooldown <= 0f && _neighbors != null && mill.ScanDelay <= 0f)
                {
                    mill.ScanDelay = .15f;
                    mill.Slot = FindServiceTarget() + 1;
                }
                if (mill.Slot == 0)
                {
                    if (!HealNearby(step)) Standby(player, step);
                    return;
                }
                ally = ServiceTarget;
                mill.Track = null;
                mill.SearchTime = 0f;
                // This is a pathing watchdog, not a detection radius. A distant
                // casualty gets travel time for several proven route segments.
                mill.ServiceMisses = 0;
                mill.SearchBudget = 11f + 2.4f * Vector3.Distance(transform.position, ally.ServicePoint) / ServiceBudgetReferenceSpeed;
                _state.GuardReplan = 0f;
            }

            if (!ally.Health.Alive) mill.HealingSlots = default;
            else if (HealNearby(step))
            {
                // Keep a useful nearby station, not the rail to a moving actor.
                mill.SearchTime = 0f;
                return;
            }

            mill.SearchTime += step;
            if (mill.SearchTime > mill.SearchBudget)
            {
                DeferService();
                return;
            }

            var point = ally.ServicePoint;
            var pose = new Pose(transform.position, transform.rotation);
            if (mill.Track != null || !ServiceStance(pose, ally))
            {
                DriveToService(ally, step);
                return;
            }
            if (ally.Health.Alive) return; // rescan imminent, already in service range
            var heading = Vector3.ProjectOnPlane(point - transform.position, transform.up);
            if (!FacePlant(heading, step) || !ClearRepair(ally)) return;
            _state.State = SecurityEnemyState.Aiming;
            _state.DirectionLocked = false;
            _state.PhaseRemaining = RepairSeconds;
            mill.Motion = AnnexMachineMotion.Windup;
            _plant.Cue(0, _director.Mode);
            _plant.Mark(point, _director.Mode);
        }

        private bool ServiceStance(Pose pose, SecurityEnemy ally)
        {
            var toward = Vector3.ProjectOnPlane(ally.ServicePoint - pose.position, pose.up);
            var rotation = toward.sqrMagnitude > .0001f ? Quaternion.LookRotation(toward, pose.up) : pose.rotation;
            return ClearRepair(ally, pose.position + rotation * _attackOrigin) && _railProbe.CanTurn(pose, rotation);
        }

        private AnnexRail PlanService(SecurityEnemy ally)
        {
            var at = transform.position;
            var direct = Vector3.ProjectOnPlane(ally.ServicePoint - at, transform.up).normalized;
            if (direct.sqrMagnitude < .01f) direct = transform.forward;
            var accepts = new System.Func<Pose, bool>(pose => ServiceStance(pose, ally));
            AnnexRail best = null;
            for (var n = 0; n < 12; ++n)
            {
                var angle = n == 0 ? 0f : ((n + 1) / 2) * (n % 2 == 0 ? -30f : 30f);
                var heading = Quaternion.AngleAxis(angle, transform.up) * direct;
                var rotation = Quaternion.LookRotation(heading, transform.up);
                if (!_railProbe.CanTurn(new Pose(at, transform.rotation), rotation)) continue;
                if (_railProbe.Scan(new Pose(at, rotation), best?.Length ?? 21f) < .23f) continue;
                var count = _railProbe.FirstStance(accepts, best?.Length ?? float.PositiveInfinity);
                if (count > 1)
                {
                    var candidate = _railProbe.Keep(count);
                    if (ClearServiceRail(candidate)) best = candidate;
                }
                if (best?.Length <= 1f) break;
            }
            if (best != null) return best;
            if (Vector3.Dot(transform.up, Vector3.up) < .98f) return null;

            // Seek a clear service lane around the obstruction. A waypoint is
            // accepted only if the same chassis can be swept there on support.
            _serviceNavigation ??= new EnforcerNavigation();
            var target = ally.ServicePoint;
            var start = new Pose(at, transform.rotation);
            bool Traversable(Vector3 from, Vector3 to)
            {
                if (!_railProbe.CanCrossFloor(from, to) || !ClearServiceSegment(from, to)) return false;
                // The first edge must include the turn from the actual chassis
                // pose. Otherwise the grid can choose only an exit that cannot
                // be faced at this corner and reject every other legal exit.
                if ((from - at).sqrMagnitude > .0001f) return true;
                return _railProbe.CanTurn(start, Quaternion.LookRotation(to - from, Vector3.up));
            }

            var next = _serviceNavigation.Waypoint(at, target, _moveRadius, _geometry,
                (point, _) => ServiceStance(new Pose(point, Quaternion.LookRotation(
                    GravityFrame.Tangent(target - point, Vector3.up), Vector3.up)), ally),
                Traversable);
            var delta = next - at;
            if (delta.sqrMagnitude < .046f) return null;
            var nextRotation = Quaternion.LookRotation(delta, Vector3.up);
            if (!_railProbe.CanTurn(new Pose(at, transform.rotation), nextRotation)) return null;
            return _railProbe.ScanFlat(new Pose(at, nextRotation), delta.magnitude) >= .23f ? _railProbe.Keep() : null;
        }

        private bool ClearServiceRail(AnnexRail rail)
        {
            if (rail == null) return false;
            for (var n = 1; n < rail.Count; n++)
                if (!ClearServiceSegment(rail[n - 1].Pose.position, rail[n].Pose.position))
                    return false;
            return true;
        }

        private bool ClearServiceSegment(Vector3 from, Vector3 to)
        {
            var segment = to - from;
            var lengthSquared = segment.sqrMagnitude;
            if (lengthSquared < .000001f || _neighbors == null) return true;
            foreach (var neighbor in _neighbors)
            {
                if (neighbor == this || !neighbor.EncounterReady || !neighbor.Health.Alive) continue;
                var offset = neighbor.transform.position - from;
                var u = Mathf.Clamp01(Vector3.Dot(offset, segment) / lengthSquared);
                var minimum = _moveRadius + neighbor._moveRadius;
                // Match MovesIntoNeighbor: allow separation from an overlap,
                // but not planning to squeeze farther through a live unit.
                if (u > .0001f && (offset - segment * u).sqrMagnitude < minimum * minimum)
                    return false;
            }
            return true;
        }

        private void DriveToService(SecurityEnemy ally, float step)
        {
            ref var mill = ref _state.Mill;
            _state.State = SecurityEnemyState.Moving;
            mill.Motion = AnnexMachineMotion.Pursuit;
            if (mill.Track != null && !mill.Track.Banked && mill.ReturnRail == null &&
                (ally.ServicePoint - mill.ServicePlanPoint).sqrMagnitude > ServiceReplanDistance * ServiceReplanDistance)
            {
                mill.Track = null;
                mill.Run = 0f;
                _state.GuardReplan = 0f;
            }
            if (mill.Track == null)
            {
                mill.Motion = AnnexMachineMotion.Replan;
                if (mill.ReturnRail != null)
                {
                    DeferService();
                    return;
                }
                if (_state.GuardReplan > 0f) return;
                _state.GuardReplan = ServiceShortRetry;
                mill.Run = 0f;
                mill.ServicePlanPoint = ally.ServicePoint;
                mill.Track = PlanServiceFeint(ally) ?? PlanService(ally);
                if (mill.Track == null)
                {
                    if (++mill.ServiceMisses >= 2) DeferUnstartedService();
                    return;
                }
                mill.ServiceMisses = 0;
                return;
            }
            if (mill.Run <= 0f && !FacePlant(mill.Track[0].Pose.rotation * Vector3.forward, step)) return;

            var before = mill.Run;
            var track = mill.Track;
            var more = AdvanceRail(RepairTravel * step);
            if (track.Banked && mill.Run > 0f)
            {
                mill.ReturnRail = track;
                mill.ReturnRun = mill.Run;
            }
            if (more) return;
            mill.Track = null;
            if (mill.Run <= before)
            {
                // Moving geometry/actors can block a previously legal rail.
                if (mill.ReturnRail != null) DeferService();
                else _state.GuardReplan = .24f;
                return;
            }
            _state.GuardReplan = 0f;
        }

        private void DeferUnstartedService()
        {
            // No weld started: do not advertise a fake weld jam or idle through its full cooldown.
            ref var mill = ref _state.Mill;
            mill.DeferredSlot = mill.Slot;
            mill.RetryDelay = 1.15f;
            mill.Slot = 0;
            mill.ServiceMisses = 0;
            mill.SearchTime = 0f;
            mill.ScanDelay = .12f;
            mill.Motion = AnnexMachineMotion.Replan;
        }

        private void DeferService()
        {
            ref var mill = ref _state.Mill;
            mill.DeferredSlot = mill.Slot;
            mill.RetryDelay = 3.1f;
            RecoverPlant(2);
        }

        private bool RetreatServiceRail(float step)
        {
            ref var mill = ref _state.Mill;
            if (mill.ReturnRail == null) return false;
            var current = mill.ReturnRail.At(mill.ReturnRun);
            if (Quaternion.Angle(transform.rotation, current.rotation) > 1f &&
                !FacePlant(current.rotation * Vector3.forward, step)) return true;

            var back = Mathf.Max(0f, mill.ReturnRun - (RepairTravel * .8f) * step);
            var next = mill.ReturnRail.At(back);
            // Never clip back through a door that closed during the weld. When
            // temporarily blocked, keep the last supported pose and yield.
            if (!_railProbe.Valid(next, true) || MovesIntoNeighbor(transform.position, next.position))
            {
                _state.State = SecurityEnemyState.Idle;
                return true;
            }
            transform.SetPositionAndRotation(next.position, next.rotation);
            _state.Aim = transform.forward;
            _state.State = SecurityEnemyState.Moving;
            _state.StrideDistance -= mill.ReturnRun - back;
            mill.ReturnRun = back;
            if (back <= .0001f) mill.ReturnRail = null;
            return true;
        }

        private void Standby(Vector3 player, float step)
        {
            _state.Mill.Motion = AnnexMachineMotion.Idle;
            if (_director.HasLivingPlayer && (player - transform.position).sqrMagnitude < 6f * 6f)
            {
                FleePlayer(player, step);
                return;
            }

            // On station: move for a service target or immediate pressure, not an idle patrol.
            _state.Mill.Track = null;
            _state.State = SecurityEnemyState.Idle;
        }

        private void FleePlayer(Vector3 player, float step)
        {
            ref var mill = ref _state.Mill;
            mill.Motion = AnnexMachineMotion.Pursuit;
            if (mill.Track == null && _state.GuardReplan <= 0f)
            {
                _state.GuardReplan = .16f;
                var start = new Pose(transform.position, transform.rotation);
                var up = transform.up;
                var away = Vector3.ProjectOnPlane(start.position - player, up);
                away = away.sqrMagnitude > .025f ? away.normalized : transform.forward;
                var sign = (mill.Weave++ & 1u) == 0u ? 1f : -1f;
                var bestScore = float.NegativeInfinity;
                for (var index = 0; index < 9; index++)
                {
                    var offset = index == 0 ? 32f * sign : index == 1 ? 0f : ((index + 1) / 2) * 42f * (index % 2 == 0 ? -sign : sign);
                    var aim = Quaternion.AngleAxis(offset, up) * away;
                    var rotation = Quaternion.LookRotation(aim, up);
                    if (!_railProbe.CanTurn(start, rotation) || _railProbe.Scan(new Pose(start.position, rotation), 3.55f) < .68f)
                    {
                        continue;
                    }

                    var candidate = _railProbe.Keep();
                    var end = candidate.At(candidate.Length);
                    var gain = Vector3.Distance(end.position, player) - Vector3.Distance(start.position, player);
                    var score = gain + candidate.Length * .43f + (candidate.Banked ? .45f : 0f) + (index == 0 ? .7f : 0f);
                    if (score <= bestScore)
                    {
                        continue;
                    }

                    mill.Track = candidate;
                    bestScore = score;
                }

                mill.Run = 0f;
            }

            if (mill.Track == null)
            {
                _state.State = SecurityEnemyState.Idle;
                return;
            }

            _state.State = SecurityEnemyState.Moving;
            if (mill.Run <= 0f && !FacePlant(mill.Track[0].Pose.rotation * Vector3.forward, step))
            {
                return;
            }

            var route = mill.Track;
            if (!AdvanceRail(RepairTravel * step))
            {
                if (route.Banked && !_railProbe.Valid(new Pose(transform.position, transform.rotation), false))
                {
                    mill.ReturnRail = route;
                    mill.ReturnRun = mill.Run;
                }

                mill.Track = null;
                _state.GuardReplan = 0f;
            }
        }

        private AnnexRail PlanServiceFeint(SecurityEnemy ally)
        {
            ref var mill = ref _state.Mill;
            // Keep the original verified weld lane available. Short dodges must advance
            // toward the same target, never sidestep indefinitely while an ally waits.
            var start = new Pose(transform.position, transform.rotation);
            var delta = ally.ServicePoint - start.position;
            var up = transform.up;
            var direct = Vector3.ProjectOnPlane(delta, up);
            if (mill.SearchTime > 3.4f || delta.sqrMagnitude < 6.25f * 6.25f || direct.sqrMagnitude < 1f ||
                Vector3.Dot(up, Vector3.up) < .97f)
            {
                return null;
            }

            var sign = (mill.Weave++ & 1u) == 0u ? 1f : -1f;
            var rotation = Quaternion.LookRotation(Quaternion.AngleAxis(30f * sign, up) * direct, up);
            if (!_railProbe.CanTurn(start, rotation) || _railProbe.ScanFlat(new Pose(start.position, rotation), 2.35f) < .95f)
            {
                return null;
            }

            var lane = _railProbe.Keep();
            var end = lane.At(lane.Length).position;
            return (end - ally.ServicePoint).sqrMagnitude < delta.sqrMagnitude - 2f && ClearServiceRail(lane) ? lane : null;
        }

        private bool RecommissionVolumeClear(Vector3 at, Quaternion facing)
        {
            if (Kind == SecurityEnemyKind.Auditor) return true; // original fixed pedestal
            var body = (BoxCollider)_body;
            return !Physics.CheckBox(at + facing * body.center, body.size * .5f - Vector3.one * .029f,
                facing, _geometry, QueryTriggerInteraction.Ignore);
        }

        private bool Recommission(SecurityEnemy ally)
        {
            if (!_director.CanDamageWorld || _deathCommitted || !_health.Alive || !EligibleService(ally) || ally.Health.Alive) return false;
            var restored = Mathf.CeilToInt(ally.Health.Maximum * .5f);
            // Same actor, same reward id, same health, same Supply.Source.
            // Never reopen the wave, roll another pickup or credit another kill.
            var at = ally.ServiceOrigin;
            var facing = ally.ServiceRotation;
            var body = (BoxCollider)ally._body;
            var center = at + facing * body.center;
            if (!ally.RecommissionVolumeClear(at, facing) ||
                Vector3.Distance(_director.PlayerCapsule.ClosestPoint(center), center) < 1.12f) return false;
            foreach (var entity in _neighbors)
                if (entity != ally && entity._encounterReady && entity.Health.Alive &&
                    Vector3.Distance(center, entity.transform.position) < entity._moveRadius + ally._moveRadius)
                    return false;
            var ai = new AiState
            {
                Aim = facing * Vector3.forward,
                CrawlerUp = facing * Vector3.up,
                RandomState = ally._state.RandomState,
                Loadout = ally._state.Loadout,
                Magazine = ally._state.Magazine,
                Cooldown = 1.1f
            };
            ally.RestoreState(new Snapshot(at, facing, restored, ai));
            ally.BeginDispatch();
            _director.Sound(FieldCue.Dispatch, at);
            return true;
        }

        private void HitPlant(bool weakPoint, int damage)
        {
            _state.Mill.Flash = 1f;
            if (!_health.Alive) { _plant.Silence(); return; }
            if ((_state.State == SecurityEnemyState.Aiming || _state.Mill.HealingSlots != Vector3Int.zero) && (weakPoint || !Press && damage >= 9))
                RecoverPlant(2);
        }

        private void RecoverPlant(int cue)
        {
            _state.DirectionLocked = false;
            _state.Mill.Slot = 0;
            _state.Mill.HealingSlots = default;
            if (Press) _state.Mill.BackoffLeft = 1.15f;
            else _state.Mill.Track = null;
            _state.Mill.Motion = AnnexMachineMotion.Recovery;
            _state.Mill.PressSetup = false;
            _state.State = SecurityEnemyState.Recovering;
            _state.PhaseRemaining = Press ? 1.15f / RamApproachSpeed : 1.14f;
            _state.Cooldown = Press ? 0f : 2.45f;
            _plant.Cue(cue, _director.Mode);
        }
    }
}

