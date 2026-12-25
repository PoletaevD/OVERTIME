using UnityEngine;

namespace Overtime
{
    internal enum AnnexMachineMotion { Idle, Pursuit, Replan, HoldOfficeBounds, Windup, Committed, Recovery }

    internal sealed partial class SecurityEnemy
    {
        internal const float CarbonDelay = 1.18f;
        internal const float CarbonRadius = 1.68f;
        internal const float BondLead = .56f;
        internal const float BondLife = 2.65f;
        private const float BondReach = 12f;
        private const float JamTime = 2.10f;
        internal const float ArchiveCruiseScale = 1.34f;
        internal const float ArchiveDetourHold = .23f;
        internal const float ArchiveRetry = .13f;
        internal const float ArchiveLaneProbe = .16f;

        internal AnnexMachineMotion AnnexResponseMotion => _plant == null ? _state.Archive.Motion : _state.Mill.Motion;

        // A record is a world-space sample, never a tracked transform. +1 keeps
        // the zero-initialized timeline and a valid target at index 0 distinct.
        internal struct ArchiveAction
        {
            internal Vector3 Center;
            internal Vector3 Up;
            internal int BondSlot;
            internal float BondWeave;
            internal float Hit;
            internal Vector3 AirDetour;
            internal float AirDecisionLeft;
            internal bool Alternate;
            internal AnnexMachineMotion Motion;
        }

        private AnnexMachine _machine;
        private SecurityEnemy _surety;
        private TemporalActor[] _annexHazards;
        internal Vector3 CarbonCenter => _state.Archive.Center;
        internal SecurityEnemy BondTarget => _state.Archive.BondSlot > 0 && _neighbors != null ? _neighbors[_state.Archive.BondSlot - 1] : null;

        internal static AnnexDuty SpecialistFor(RouteNode node, int seed)
        {
            if (node?.Deck != 2 || node.Room == null || node.Room.IsQuiet ||
                node.Room.Category is RoomCategory.Entry or RoomCategory.Executor)
                return AnnexDuty.None;

            // Both paths teach the same verb first. Later rooms swap the order
            // of the two duties without consuming route, loot or crawler RNG.
            var carbonFirst = (seed & 1) == 0;
            return node.Room.Id switch
            {
                "annex-index" or "annex-spool" => AnnexDuty.Carbon,
                "annex-relay" => AnnexDuty.Surety,
                "annex-audit" or "annex-vault" => carbonFirst ? AnnexDuty.Surety : AnnexDuty.Carbon,
                "annex-cold" => carbonFirst ? AnnexDuty.Carbon : AnnexDuty.Surety,
                "annex-negative" => carbonFirst ? AnnexDuty.Surety : AnnexDuty.Carbon,
                "annex-dispatch" => carbonFirst ? AnnexDuty.Carbon : AnnexDuty.Surety,
                _ => AnnexDuty.None
            };
        }

        internal static void AssignAnnexSpecialist(RouteNode node, int seed, SecurityEnemy[] enemies, TemporalActor[] worldActors)
        {
            var duty = SpecialistFor(node, seed);
            if (duty == AnnexDuty.None) return;
            foreach (var actor in enemies)
            {
                if (actor.Kind != SecurityEnemyKind.Drone || actor.Duty != AnnexDuty.None) continue;
                // Keep the authored airborne body, patrol volume, original
                // reward ID, wave and history. No new actor or spawn point.
                actor._machine = AnnexMachine.Fit(actor, duty);
                if (actor._machine == null) return;
                actor._annexDuty = duty;
                actor._annexHazards = worldActors;
                if (duty == AnnexDuty.Surety)
                    foreach (var other in enemies)
                        if (other != actor) other._surety = actor;
                return;
            }
        }

        private bool SimulateMachine(Vector3 target, float step)
        {
            _state.Archive.Hit = Mathf.MoveTowards(_state.Archive.Hit, 0f, step * 6f);
            if (_annexDuty == AnnexDuty.Carbon)
            {
                SimulateCarbon(target, step);
                return true;
            }

            return SimulateSurety(target, step);
        }

        private void Drift(Vector3 target, float step)
        {
            if (!_state.SeesPlayer && !KnowsActivePlayer)
            {
                _state.Archive.Motion = AnnexMachineMotion.Idle;
                ClearAirDecision();
                OrientDrone(PatrolDrone(step, ArchiveCruiseScale), step);
                return;
            }

            var to = target - transform.position;
            Vector3 desired;
            if (!_state.SeesPlayer)
            {
                desired = Vector3.ClampMagnitude(to * 1.85f, _moveSpeed * ArchiveCruiseScale);
            }
            else
            {
                var horizontal = Vector3.ProjectOnPlane(to, Vector3.up);
                var radial = horizontal.sqrMagnitude > .04f ? horizontal.normalized : transform.forward;
                var error = to.magnitude - _preferredRange;
                var lateral = Mathf.Sign(error) * Mathf.Clamp01((Mathf.Abs(error) - .45f) * .5f);
                var vertical = Mathf.Clamp((to.y + .45f) * .45f, -.55f, .55f);
                desired = Vector3.ClampMagnitude(radial * lateral + Vector3.up * vertical, 1f) *
                    (_moveSpeed * ArchiveCruiseScale);
            }

            FlyArchive(desired, step, ArchiveCruiseScale);
            OrientDrone(_state.SeesPlayer ? to : _state.DroneVelocity, step, target);
        }

        private void ClearAirDecision()
        {
            _state.Archive.AirDetour = Vector3.zero;
            _state.Archive.AirDecisionLeft = 0f;
        }

        private static bool ArchiveCourse(Vector3 budgeted) => budgeted.sqrMagnitude > .0001f;

        private void FlyArchive(Vector3 desired, float step, float speedScale)
        {
            ref var archive = ref _state.Archive;
            _state.DroneDetourRemaining = 0f; // this motor owns the current course
            var bounded = LimitFlight(desired * ArchiveLaneProbe);
            if (!ArchiveCourse(bounded))
            {
                ClearAirDecision();
                _state.DroneVelocity = Vector3.zero;
                archive.Motion = ArchiveCourse(desired) ? AnnexMachineMotion.HoldOfficeBounds : AnnexMachineMotion.Idle;
                return;
            }

            archive.AirDecisionLeft = Mathf.Max(0f, archive.AirDecisionLeft - step);
            var directClear = CanMove(bounded);
            if (directClear)
            {
                ClearAirDecision();
                archive.Motion = AnnexMachineMotion.Pursuit;
            }
            else
            {
                archive.Motion = AnnexMachineMotion.Replan;
                // Validate a held lane immediately, not only after its old 0.48s window.
                // A zero decision instead holds briefly, limiting repeated expensive casts.
                if (archive.AirDecisionLeft > 0f && ArchiveCourse(archive.AirDetour))
                {
                    var lane = LimitFlight(archive.AirDetour * ArchiveLaneProbe);
                    if (!ArchiveCourse(lane) || !CanMove(lane)) archive.AirDecisionLeft = 0f;
                }
                if (archive.AirDecisionLeft <= 0f)
                {
                    archive.Alternate = !archive.Alternate;
                    archive.AirDetour = FindArchiveLane(bounded, speedScale, archive.Alternate);
                    archive.AirDecisionLeft = ArchiveCourse(archive.AirDetour) ? ArchiveDetourHold : ArchiveRetry;
                }
                desired = archive.AirDetour;
            }

            desired = LimitFlight(desired * ArchiveLaneProbe) / ArchiveLaneProbe;
            _state.DroneVelocity = Vector3.MoveTowards(_state.DroneVelocity, desired, DroneAcceleration * speedScale * step);
            if (ArchiveCourse(_state.DroneVelocity) &&
                !TryMove(LimitFlight(_state.DroneVelocity * step), step * speedScale))
            {
                _state.DroneVelocity = Vector3.zero; // don't accumulate force against the closing barrier
                if (directClear) archive.Motion = AnnexMachineMotion.Replan;
            }
        }

        private Vector3 FindArchiveLane(Vector3 blocked, float speedScale, bool alternate)
        {
            var forward = blocked.normalized;
            var side = Vector3.Cross(Vector3.up, forward).normalized;
            if (!ArchiveCourse(side)) side = transform.right;
            side *= alternate ^ (_rewardId % 2 == 0) ? -1f : 1f;
            var speed = _moveSpeed * .78f * speedScale;
            for (int i = 0; i < 8; ++i)
            {
                var direction = i switch
                {
                    0 => side + .38f * forward,
                    1 => -side + .38f * forward,
                    2 => Vector3.up + .3f * forward,
                    3 => Vector3.down + .3f * forward,
                    4 => side,
                    5 => -side,
                    6 => Vector3.up,
                    _ => Vector3.down
                };
                var desired = direction.normalized * speed;
                var lane = LimitFlight(desired * ArchiveLaneProbe);
                if (ArchiveCourse(lane) && CanMove(lane)) return desired;
            }
            return Vector3.zero;
        }

        private bool TrapBusy()
        {
            if (_annexHazards == null) return false;
            foreach (var actor in _annexHazards)
                if (actor is ArenaHazard hazard && hazard.Phase is HazardPhase.Warning or HazardPhase.Active) return true;
            return false;
        }

        private bool HasEscape(Vector3 center)
        {
            // Check a full capsule-width way out in the current gravity frame.
            // No lock in sealed nooks or during an authored trap cycle.
            var body = _director.PlayerCapsule;
            var ends = body.transform.up * Mathf.Max(0f, body.height * .5f - body.radius);
            for (var i = 0; i < 8; i++)
            {
                var direction = body.transform.rotation * Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                if (!Physics.CapsuleCast(center - ends, center + ends, body.radius * .92f, direction, out _,
                        CarbonRadius + .32f, _geometry, QueryTriggerInteraction.Ignore))
                    return true;
            }
            return false;
        }

        private bool Occluded(Vector3 start, Vector3 end) =>
            Physics.Linecast(start, end, _geometry, QueryTriggerInteraction.Ignore);

        private void SimulateCarbon(Vector3 target, float step)
        {
            if (_state.State == SecurityEnemyState.Aiming)
            {
                var center = CarbonCenter;
                _state.Archive.Motion = AnnexMachineMotion.Windup;
                ClearAirDecision();
                _state.DroneVelocity = Vector3.zero;
                OrientDrone(center - transform.position, step, center);
                if (TrapBusy() || !_director.HasLivingPlayer || Occluded(AttackOrigin, center))
                {
                    ReleaseMachine(1.34f);
                    return;
                }
                if (_state.PhaseRemaining > 0f) return;
                _state.Attacks++;
                _state.Recoil = 1f;
                _state.State = SecurityEnemyState.Attacking;
                _state.PhaseRemaining = .18f;
                _state.Cooldown = 2.27f;
                _state.Archive.Motion = AnnexMachineMotion.Committed;
                _state.DirectionLocked = false;
                _machine.Cue(1, center, _director.Mode);
                if (_director.CanDamagePlayer && (target - center).sqrMagnitude <= CarbonRadius * CarbonRadius &&
                    !Occluded(center, target) && !Occluded(AttackOrigin, target))
                    _director.DamagePlayer(ScaledDamage(13), AttackOrigin);
                return;
            }
            if (_state.State == SecurityEnemyState.Attacking && _state.PhaseRemaining > 0f) return;
            Drift(target, step);
            _state.State = _state.Cooldown > 0f ? SecurityEnemyState.Recovering : SecurityEnemyState.Moving;
            if (!_state.SeesPlayer || _state.Cooldown > 0f || !_director.CanDamagePlayer) return;
            var delta = target - AttackOrigin;
            if (delta.sqrMagnitude > 19f * 19f || Vector3.Angle(_state.Aim, delta) > 15f) return;
            if (TrapBusy() || Occluded(AttackOrigin, target) || !HasEscape(target))
            {
                _state.Cooldown = .29f;
                return;
            }
            _state.Archive.Center = target;
            _state.Archive.Up = _director.PlayerCapsule.transform.up;
            _state.DirectionLocked = true;
            _state.State = SecurityEnemyState.Aiming;
            _state.PhaseRemaining = CarbonDelay;
            _state.Archive.Motion = AnnexMachineMotion.Windup;
            _machine.Cue(0, AttackOrigin, _director.Mode);
        }

        private bool CanBond(SecurityEnemy other)
        {
            if (other == null || other == this || !other._encounterReady || !other._health.Alive ||
                other.Duty is not (AnnexDuty.None or AnnexDuty.Reader) || other.Order != FieldOrder.Standard ||
                other.Kind is not (SecurityEnemyKind.Guard or SecurityEnemyKind.Auditor or SecurityEnemyKind.Drone))
                return false;
            var point = other.Body.bounds.center;
            return (point - transform.position).sqrMagnitude <= BondReach * BondReach && !Occluded(AttackOrigin, point);
        }

        internal bool Covers(SecurityEnemy actor) =>
            _encounterReady && !_deathCommitted && _health.Alive && _annexDuty == AnnexDuty.Surety &&
            _state.State == SecurityEnemyState.Attacking && _state.PhaseRemaining > 0f &&
            BondTarget == actor && CanBond(actor);

        private int FindBond()
        {
            var closest = float.PositiveInfinity;
            var slot = -1;
            for (var i = 0; i < _neighbors.Length; i++)
            {
                var ally = _neighbors[i];
                if (!CanBond(ally)) continue;
                var distance = (ally.Body.bounds.center - transform.position).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                slot = i;
            }
            return slot;
        }

        private bool SimulateSurety(Vector3 target, float step)
        {
            var ally = BondTarget;
            if (ally != null)
            {
                if (!CanBond(ally) || !_director.HasLivingPlayer)
                {
                    ReleaseMachine(1.55f);
                    return true;
                }
                var point = ally.Body.bounds.center;
                FlyBondApproach(point, step);
                if (_state.Archive.Motion != AnnexMachineMotion.Replan)
                    _state.Archive.Motion = _state.State == SecurityEnemyState.Alert
                        ? AnnexMachineMotion.Windup : AnnexMachineMotion.Committed;
                OrientDrone(point - transform.position, step, point);
                if (_state.PhaseRemaining > 0f) return true;
                if (_state.State == SecurityEnemyState.Alert)
                {
                    _state.State = SecurityEnemyState.Attacking;
                    _state.PhaseRemaining = BondLife;
                    _state.Archive.Motion = AnnexMachineMotion.Committed;
                    _machine.Cue(1, point, _director.Mode);
                }
                else ReleaseMachine(2.40f);
                return true;
            }

            // No viable ally? Stay dangerous with the standard aerial attack,
            // including the normal reaction window. Never cut into a burst.
            if (!_state.SeesPlayer && KnowsActivePlayer && _state.ShotsRemaining == 0)
            {
                // Seek a legal fresh angle immediately; do not throw away a released burst.
                _state.State = SecurityEnemyState.Moving;
                Drift(target, step);
                return true;
            }
            if (!_state.SeesPlayer || _state.ShotsRemaining > 0 || _state.Cooldown > 0f ||
                _neighbors == null || !_director.CanDamagePlayer) return OrdinarySuretyFallback();
            var slot = FindBond();
            if (slot < 0) return OrdinarySuretyFallback();
            _state.Archive.BondSlot = slot + 1;
            _state.Archive.BondWeave = 0f;
            _state.State = SecurityEnemyState.Alert;
            _state.PhaseRemaining = BondLead;
            _state.Archive.Motion = AnnexMachineMotion.Windup;
            _machine.Cue(0, AttackOrigin, _director.Mode);
            return true;
        }

        private bool OrdinarySuretyFallback()
        {
            ClearAirDecision();
            _state.Archive.Motion = _state.ShotsRemaining > 0 ? AnnexMachineMotion.Committed :
                _state.Cooldown > 0f ? AnnexMachineMotion.Recovery : AnnexMachineMotion.Pursuit;
            return false;
        }

        private void FlyBondApproach(Vector3 point, float step)
        {
            var to = point + Vector3.up * .75f - transform.position;
            var distance = to.magnitude;
            const float burst = 12.35f;
            var direction = to / Mathf.Max(.001f, distance);
            var side = Vector3.Cross(Vector3.up, direction).normalized;
            var approach = Mathf.Clamp((distance - 2.45f) * 4f, -2f, burst);
            _state.Archive.BondWeave += step;
            var zig = WeaveSignal(_state.Archive.BondWeave, _rewardId);
            var velocity = direction * approach + side * zig * Mathf.Clamp((distance - 2.7f) * 1.1f, 0f, 4.6f);

            // Prefer a supported clear lateral lane; closed shutters still stop the flight and the bond.
            if (velocity.sqrMagnitude > .002f && !CanMove(LimitFlight(velocity * .23f)))
            {
                velocity = direction * approach;
            }

            FlyArchive(Vector3.ClampMagnitude(velocity, burst), step, 2.65f);
        }

        private void InterruptMachine()
        {
            _state.Archive.Hit = 1f;
            if (_state.Archive.BondSlot > 0 || _annexDuty == AnnexDuty.Carbon && _state.State == SecurityEnemyState.Aiming)
                ReleaseMachine(JamTime);
        }

        private void ReleaseMachine(float cooldown)
        {
            _state.DirectionLocked = false;
            _state.PhaseRemaining = 0f;
            _state.Archive.BondSlot = 0;
            _state.State = SecurityEnemyState.Recovering;
            _state.Archive.Motion = AnnexMachineMotion.Recovery;
            ClearAirDecision();
            _state.Cooldown = cooldown;
            _machine.Cue(2, AttackOrigin, _director.Mode);
        }

        private void PresentMachine(TemporalTimeline timeline)
        {
            var shown = !_deathCommitted && _encounterReady && _health.Alive;
            var ally = BondTarget;
            var linking = shown && ally != null && CanBond(ally);
            var active = _state.State == SecurityEnemyState.Attacking;
            var marking = shown && _annexDuty == AnnexDuty.Carbon && (_state.State == SecurityEnemyState.Aiming || active);
            _machine.Display(_state, marking, linking ? ally.Body : null, (float)timeline.Position, _director.ReducedMotion, timeline.Direction == TemporalDirection.Reverse);
        }
    }
}
