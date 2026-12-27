using UnityEngine;

namespace Overtime
{
    internal sealed partial class SecurityEnemy
    {
        private const float ReadoutTime = 3.25f;
        private const float ShieldImpactTime = .32f;
        [SerializeField, Min(1f)] private float _campaignHealthScale = 1.24f;
        [SerializeField, Min(1f)] private float _campaignDamageScale = 1.22f;
        [SerializeField, Range(0f, 1f)] private float _campaignShieldChance = .19f;
        [SerializeField, Range(.05f, 1f)] private float _campaignShieldRatio = .32f;
        [SerializeField, Range(0f, 1f)] private float _campaignMagneticChance = .60f;
        [SerializeField, Range(0f, 1f)] private float _actOneMagneticChance = .24f;
        private const float HitVoiceSeconds = .45f;

        private int _baseCampaignMaximum;
        private float _activeDamageScale = 1f;
        private float _shieldCapacity;
        private bool _magneticLocomotion;
        private AnnexRail.Probe _magneticProbe;
        private EnemyCombatReadout _combatReadout;

        internal struct EscalationState
        {
            internal float Shield, ProjectedShield, ProjectionDelay;
            internal float Readout;
            internal float Impact;
            internal bool Blocked;
            internal float OldHealth;
            internal AnnexRail MagneticRail;
            internal float RailRun;
            internal bool RailRetreat;
            internal float Replan;
            internal float MountedSearch;
            internal float HitVoiceRemaining;
        }

        internal ShieldGenerator Generator { private get; set; }
        internal void DropProjectedShield() => _state.Escalation.ProjectedShield = 0f;
        internal float ProjectedShield => Generator != null && Generator.Links(this) ? _state.Escalation.ProjectedShield : 0f;

        internal float EscalationShield => _state.Escalation.Shield;
        internal bool CanPassContactFuse => _encounterReady && !_deathCommitted && _health.Alive &&
            _state.Escalation.Shield<=0f && ProjectedShield<=0f && !(_surety!=null && _surety.Covers(this)) && Kind!=SecurityEnemyKind.Enforcer;
        internal float EscalationReadoutRemaining => _state.Escalation.Readout;
        internal bool HasMagneticLocomotion => _magneticLocomotion;
        private bool IsMagneticallyMounted => _magneticLocomotion && Vector3.Dot(transform.up, Vector3.up) < .96f;

        internal void ConfigureEscalation(RouteNode room, int seed)
        {
            if (_baseCampaignMaximum == 0)
            {
                _baseCampaignMaximum = _health.Maximum;
            }

            var chassisMaximum = _baseCampaignMaximum + Mathf.RoundToInt(_baseCampaignMaximum * Mathf.Max(0f, _campaignHealthScale - 1f));
            var roleMaximum = IsReturnToSender ? Mathf.RoundToInt(chassisMaximum * 2.5f) : chassisMaximum;
            _health.SetMaximumBonus(roleMaximum - _baseCampaignMaximum);
            _activeDamageScale = Mathf.Max(1f, _campaignDamageScale);
            _shieldCapacity = room.AllowsEnemyShields && EligibleForAblation && RollEscalation(seed, room.Id, _rewardId, 0xD6E8FEB9u) < _campaignShieldChance
                ? Mathf.Max(1, Mathf.RoundToInt(chassisMaximum * _campaignShieldRatio)) : 0f;
            var builtForTravel = Kind == SecurityEnemyKind.Enforcer ? _enforcer != null && _shield is BoxCollider : _presentation?.GuardRig != null;
            _magneticLocomotion = CanGrantMagnetic(room.Deck, Kind, Duty) && builtForTravel &&
                RollEscalation(seed, room.Id, _rewardId, 0xA0761D65u) <
                    (room.Deck == 1 ? _actOneMagneticChance : _campaignMagneticChance);
        }

        // A wall spawn is accepted only when this chassis can walk a real lane on it.
        internal bool TryWallDeployment(RoomRuntime room, SecurityEnemy[] slots, out Pose pose)
        {
            pose = default;
            if (!_magneticLocomotion || IsReturnToSender || _body is not BoxCollider box) return false;
            var up = room.transform.up;
            var origin = transform.position;
            var seat = box.size.y * .5f - box.center.y + .02f;
            var probe = MakeMagneticProbe(seat);
            for (var k = 0; k < 8; k++)
            {
                var heading = Quaternion.AngleAxis(90f * ((_rewardId + k) % 4), up) * room.transform.right;
                var source = origin + up * (k < 4 ? 1.65f : 2.45f);
                if (!Physics.Raycast(source, heading, out var hit, 19f, _geometry, QueryTriggerInteraction.Ignore) ||
                    !hit.transform.IsChildOf(room.transform) || Mathf.Abs(Vector3.Dot(hit.normal, up)) > .12f ||
                    !TemporalDestructionRoom.IsStationaryWorld(hit.collider, room.transform) ||
                    hit.collider.GetComponentInParent<TemporalBreakable>() is { Mode: not FractureMode.Decorative }) continue;
                var point = hit.point + hit.normal * seat;
                if (Vector3.ProjectOnPlane(point - room.Entry.position, up).sqrMagnitude < 3f * 3f ||
                    Vector3.ProjectOnPlane(point - room.Exit.position, up).sqrMagnitude < 3f * 3f) continue;
                var clear = true;
                foreach (var other in slots)
                    if (other != this && (other.transform.position - point).sqrMagnitude < 2f * 2f) { clear = false; break; }
                if (!clear) continue;
                var across = Vector3.Cross(up, hit.normal).normalized;
                if ((_rewardId & 1) != 0) across = -across;
                for (var side = 0; side < 2; side++)
                {
                    var candidate = new Pose(point, Quaternion.LookRotation(side == 0 ? across : -across, hit.normal));
                    if (probe.ScanFlat(candidate, 2.3f) < 1.5f) continue;
                    _magneticProbe = probe;
                    pose = candidate;
                    return true;
                }
            }
            return false;
        }

        private AnnexRail.Probe MakeMagneticProbe(float seat) => _enforcer == null ? new AnnexRail.Probe(this, seat) :
            new AnnexRail.Probe(this, seat, pose => _state.EnforcerShieldDropped ||
                _enforcer.MagneticShieldClear(pose, _geometry), .27f);

        private bool EligibleForAblation => Kind != SecurityEnemyKind.Enforcer;
        internal static bool CanGrantMagnetic(int deck, SecurityEnemyKind kind, AnnexDuty duty) =>
            deck >= 1 && kind is (SecurityEnemyKind.Guard or SecurityEnemyKind.Enforcer) && duty == AnnexDuty.None;

        internal static float RollEscalation(int seed, int node, int reward, uint channel)
        {
            unchecked
            {
                var value = (uint)seed ^ (uint)node * 0x9E3779B9u ^ (uint)reward * 0x85EBCA6Bu ^ channel;
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                value ^= value >> 16;
                return (value >> 8) * (1f / 16777216f);
            }
        }

        internal static float WeaveSignal(float time, int id)
        {
            var cycle = Mathf.Repeat(time * 2.45f + (id & 7) * .073f, 1f);
            return 1f - 4f * Mathf.Abs(cycle - .5f);
        }

        private SecurityEnemy[] _commanders;
        internal void BindCommanders(SecurityEnemy[] commanders)
        {
            _commanders = commanders;
            _health.CommandRecipient = commanders.Length > 0 ? this : null;
        }

        internal bool UnderCommand
        {
            get
            {
                if (_commanders == null || !_encounterReady || !isActiveAndEnabled) return false;
                foreach (var commander in _commanders)
                    if (commander != null && commander != this && commander._encounterReady && commander.isActiveAndEnabled &&
                        !commander._deathCommitted && commander._health.Alive) return true;
                return false;
            }
        }

        private float OutgoingDamageScale => _activeDamageScale * (UnderCommand ? 1.4f : 1f);
        internal int ScaledDamage(int damage) => Mathf.RoundToInt(damage * OutgoingDamageScale);

        // A sub-millipoint left by splitting a hit across two shields is not another hit of protection.
        private static float RemainingShield(float points, float spent)
            => points - spent <= .001f ? 0f : points - spent;

        private bool InterceptEscalationHit(float amount, bool reducedMotion)
        {
            ref var state = ref _state.Escalation;
            var bond = _surety != null && _surety.Covers(this);
            if (!bond && state.Shield <= 0f)
            {
                return false;
            }

            if (!bond)
            {
                state.Shield = RemainingShield(state.Shield, amount * (_director?.EnemyShieldDamageScale ?? 1f));
            }

            ShowCombatReadout(reducedMotion, true);
            // Absorption still changes the rewindable world, despite dealing zero HP damage.
            _director?.InvalidateWorldFrame();
            return true;
        }

        private void ShowCombatReadout(bool reducedMotion, bool blocked = false)
        {
            ref var state = ref _state.Escalation;
            state.Readout = ReadoutTime;
            state.Impact = reducedMotion ? .10f : ShieldImpactTime;
            state.Blocked = blocked;
        }

        private void TickEscalation(float step)
        {
            ref var state = ref _state.Escalation;
            if (Generator != null)
            {
                state.ProjectionDelay = Mathf.Max(0f, state.ProjectionDelay - step);
                if (!Generator.Links(this)) state.ProjectedShield = 0f;
                else if (state.ProjectionDelay <= 0f)
                    state.ProjectedShield = Mathf.MoveTowards(state.ProjectedShield, ShieldGenerator.Capacity, ShieldGenerator.Recovery * step);
            }
            state.Readout = Mathf.Max(0f, state.Readout - step);
            state.Impact = Mathf.Max(0f, state.Impact - step);
            state.OldHealth = state.Readout > 0f
                ? Mathf.MoveTowards(state.OldHealth, _health.Current, _health.Maximum * step * .7f) : _health.Current;
            state.Replan = Mathf.Max(0f, state.Replan - step);
            state.HitVoiceRemaining = Mathf.Max(0f, state.HitVoiceRemaining - step);
        }

        private void PresentCombatReadout(float time)
        {
            if (!_health.Alive || !_encounterReady || _deathCommitted)
            {
                _combatReadout?.Hide();
                return;
            }

            var state = _state.Escalation;
            var projected = ProjectedShield;
            if (state.Shield + projected <= 0f && state.Readout <= 0f)
            {
                _combatReadout?.Hide();
                return;
            }

            _combatReadout ??= new EnemyCombatReadout(transform, _body);
            var denominator = Mathf.Max(1, _health.Maximum);
            var shield = (state.Shield + projected) / Mathf.Max(1f, _shieldCapacity + (projected > 0f ? ShieldGenerator.Capacity : 0f));
            var recent = Mathf.Max(_health.Current, state.OldHealth);
            _combatReadout.Draw(_health.Current / (float)denominator, recent / denominator, shield,
                Mathf.SmoothStep(0f, 1f, state.Readout / .62f), state.Impact / ShieldImpactTime, state.Blocked, time,
                _director?.ReducedMotion == true);
        }

        private bool TryMagneticTravel(Vector3 target, Vector3 playerUp, float step)
        {
            if (!_magneticLocomotion)
            {
                return false;
            }

            ref var state = ref _state.Escalation;
            var groundPlayer = Vector3.Dot(playerUp, Vector3.up) >= .9f;
            var mountedGuard = Kind == SecurityEnemyKind.Guard && IsMagneticallyMounted && groundPlayer;
            if (!mountedGuard) state.MountedSearch = 0f;
            else if (state.MagneticRail == null) state.MountedSearch = Mathf.Min(6f, state.MountedSearch + step);
            if (state.MagneticRail == null)
            {
                var enforcerBusy = _enforcer != null && (_state.EnforcerBash || _state.State == SecurityEnemyState.Attacking && _state.PhaseRemaining > 0f);
                if (state.Replan > 0f || !_director.HasLivingPlayer || _state.DispatchLeft > 0f || enforcerBusy ||
                    _state.ShotsRemaining > 0 || !IsMagneticallyMounted && !_state.SeesPlayer && !_state.GuardPursuingPlayer)
                {
                    return false;
                }

                state.Replan = .62f;
                // With a real firing line, use this wall instead of chasing the player's
                // default floor again. The ordinary guard state machine owns aim/reload/fire.
                if (mountedGuard && GuardHasFiringLine(transform.position, target))
                {
                    state.MountedSearch = 0f;
                    return false;
                }

                state.MagneticRail = PlanMagneticRail(target, playerUp);
                state.RailRun = 0f;
                state.RailRetreat = false;
                if (state.MagneticRail == null)
                {
                    return false;
                }
            }

            return AdvanceMagneticRail(step);
        }

        private bool AdvanceMagneticRail(float step)
        {
            ref var state = ref _state.Escalation;
            var rail = state.MagneticRail;
            if (rail == null) return false;

            if (state.RailRun <= 0f && !state.RailRetreat)
            {
                var desired = rail[0].Pose.rotation;
                var rotation = Quaternion.RotateTowards(transform.rotation, desired, _yawSpeed * step);
                if (!_magneticProbe.Valid(new Pose(transform.position, rotation), false))
                {
                    state.MagneticRail = null;
                    return false;
                }

                transform.rotation = rotation;
                if (Quaternion.Angle(rotation, desired) > 1f)
                {
                    return true;
                }
            }

            var run = Mathf.MoveTowards(state.RailRun, state.RailRetreat ? 0f : rail.Length, _moveSpeed * 1.15f * step);
            var next = rail.At(run);
            if (!_magneticProbe.Valid(next, true) || MovesIntoNeighbor(transform.position, next.position))
            {
                // Yield on a stable face. If interrupted inside a bank, do not
                // drop the actor through the seam or restart an incompatible route.
                if (_magneticProbe.Valid(new Pose(transform.position, transform.rotation), false))
                {
                    state.MagneticRail = null;
                }
                else
                {
                    state.RailRetreat = true;
                }

                return true;
            }

            transform.SetPositionAndRotation(next.position, next.rotation);
            _state.State = SecurityEnemyState.Moving;
            _state.Aim = transform.forward;
            _state.GuardFollowingPath = false;
            if (_enforcer != null)
            {
                _state.EnforcerFollowingPath = false;
            }

            state.RailRun = run;
            if (state.RailRetreat ? run <= .001f : run >= rail.Length - .001f)
            {
                if (UsesGoap && !state.RailRetreat && rail.Banked && IsMagneticallyMounted)
                    _state.Goap.SurfaceTraversals++;
                state.MagneticRail = null;
                state.MountedSearch = 0f;
                state.Replan = IsMagneticallyMounted ? 1.65f : 5.3f;
            }

            return true;
        }

        private AnnexRail PlanMagneticRail(Vector3 target, Vector3 playerUp)
        {
            if (Kind == SecurityEnemyKind.Guard && IsMagneticallyMounted && Vector3.Dot(playerUp, Vector3.up) >= .9f)
            {
                var reposition = FindMagneticRail(target, playerUp, holdCurrentFace: true);
                if (reposition != null || _state.Escalation.MountedSearch < 1.65f)
                {
                    return reposition;
                }

                // A sealed viewing angle should not leave a guard parked forever.
                // The original grounded recovery remains available after briefly
                // seeking a supported shooting position on the wall first.
            }

            return FindMagneticRail(target, playerUp, holdCurrentFace: false);
        }

        private AnnexRail FindMagneticRail(Vector3 target, Vector3 playerUp, bool holdCurrentFace, bool tactical = false, Pose? entry = null, Vector3 entryHeading = default)
        {
#if UNITY_EDITOR
            if (tactical) _wallScans++;
#endif
            var start = entry ?? new Pose(transform.position, transform.rotation);
            var up = start.up;
            if (_magneticProbe == null)
            {
                if (!Physics.Raycast(start.position, -up, out var floor, 1.35f, _geometry, QueryTriggerInteraction.Ignore) ||
                    floor.distance < .45f || !floor.transform.IsChildOf(transform.parent))
                {
                    return null;
                }

                _magneticProbe = MakeMagneticProbe(floor.distance);
            }

            var mounted = IsMagneticallyMounted;
            var seekingPlayerFace = !holdCurrentFace && Vector3.Dot(playerUp, up) < .87f &&
                (mounted || Vector3.Dot(playerUp, Vector3.up) < .90f);
            var horizontal = Vector3.ProjectOnPlane(target - start.position, up);
            if (!tactical && !mounted && !seekingPlayerFace && horizontal.sqrMagnitude < 3f * 3f)
            {
                return null;
            }

            var direct = horizontal.sqrMagnitude > .025f ? horizontal.normalized : transform.forward;
            AnnexRail best = null;
            var bestScore = float.PositiveInfinity;
            var scanDistance = _enforcer != null && seekingPlayerFace ? 18f : 13f;
            for (var index = 0; index < (entry.HasValue ? 3 : 12); index++)
            {
                var offset = index == 0 ? 0f : ((index + 1) / 2) * (index % 2 == 0 ? -30f : 30f);
                var heading = Quaternion.AngleAxis(offset, up) * (entry.HasValue ? entryHeading : direct);
                var rotation = Quaternion.LookRotation(heading, up);
                if (!_magneticProbe.CanTurn(start, rotation) || _magneticProbe.Scan(new Pose(start.position, rotation), scanDistance) < .9f)
                {
                    continue;
                }

                var route = _magneticProbe.Keep();
#if UNITY_EDITOR
                if (tactical && route.Banked) _wallBanks++;
#endif
                var selected = 0;
                for (var i = 1; i < route.Count; i++)
                {
                    var knot = route[i];
                    var poseUp = knot.Pose.rotation * Vector3.up;
                    var changed = Vector3.Dot(poseUp, up) < .64f;
                    var goal = seekingPlayerFace ? Vector3.Dot(poseUp, playerUp) > .85f : !mounted
                        ? changed && Mathf.Abs(Vector3.Dot(poseUp, Vector3.up)) < .18f : !changed;
                    if (!goal || !seekingPlayerFace && mounted && (knot.Run < 1.15f || route.Banked) ||
                        !mounted && !seekingPlayerFace && knot.Pose.position.y < start.position.y + 1.25f ||
                        !_magneticProbe.Valid(knot.Pose, false))
                    {
                        continue;
                    }

#if UNITY_EDITOR
                    if (tactical) _wallStances++;
#endif
                    var from = knot.Pose.position + knot.Pose.rotation * _attackOrigin;
                    bool ordinaryGuard = Kind == SecurityEnemyKind.Guard;
                    bool clearFire = ordinaryGuard ? GuardCanFireAtRailPose(knot.Pose, target, validateMuzzle: tactical) :
                        tactical ? EnforcerCanFireFromPose(knot.Pose, target) :
                        !Physics.Linecast(from, target, _geometry, QueryTriggerInteraction.Ignore);
                    if ((tactical || holdCurrentFace) && !clearFire)
                    {
                        continue;
                    }
#if UNITY_EDITOR
                    if (tactical) _wallLines++;
#endif
                    var distance = Vector3.Distance(knot.Pose.position, target);
                    var score = tactical
                        ? knot.Run / Mathf.Max(.1f, 1.15f * _moveSpeed) + TacticalRangePenalty(distance)
                        : distance + .43f * knot.Run + (clearFire ? 0f : ordinaryGuard ? 4.8f : 2f);
                    if (score >= bestScore)
                    {
                        continue;
                    }

                    bestScore = score;
                    selected = i + 1;
                }

                if (selected > 1)
                {
                    best = _magneticProbe.Keep(selected);
                }
            }

            return best;
        }

        private bool GuardCanFireAtRailPose(Pose pose, Vector3 target, Vector3 offset = default, bool validateMuzzle = false)
        {
            var up = pose.up;
            var horizontal = Vector3.ProjectOnPlane(target - pose.position, up);
            if (horizontal.sqrMagnitude < .04f) return false;
            var basis = Quaternion.LookRotation(horizontal, up);
            // Match the guard's lateral barrel offset, using the candidate wall
            // basis rather than the actor's current floor orientation.
            float correction = Mathf.Asin(Mathf.Clamp01(SecurityGuardRig.BarrelSideOffset / horizontal.magnitude)) *
                Mathf.Rad2Deg;
            basis = Quaternion.AngleAxis(-correction, up) * basis;
            var origin = pose.position + basis * Vector3.Scale(_attackOrigin, transform.lossyScale) + offset;
            var barrel = origin + basis * Vector3.right * SecurityGuardRig.BarrelSideOffset;
            if (validateMuzzle && _presentation?.GuardRig is { } guard)
            {
                var ray = (target - barrel).normalized;
                var muzzle = barrel + ray * guard.ShotReach(_state.Loadout, ray);
                if (Vector3.Dot(target - muzzle, ray) <= 0f ||
                    Physics.Linecast(barrel, muzzle, _geometry, QueryTriggerInteraction.Ignore) ||
                    Physics.Linecast(muzzle, target, _geometry, QueryTriggerInteraction.Ignore)) return false;
            }
            float range = _stagedEncounter ? _detectionRange * 1.35f : _detectionRange;
            return (target - origin).sqrMagnitude <= range * range &&
                !Physics.Linecast(origin, target, _geometry, QueryTriggerInteraction.Ignore) &&
                !Physics.Linecast(origin, barrel, _geometry, QueryTriggerInteraction.Ignore) &&
                !Physics.Linecast(barrel, target, _geometry, QueryTriggerInteraction.Ignore);
        }
    }
}

