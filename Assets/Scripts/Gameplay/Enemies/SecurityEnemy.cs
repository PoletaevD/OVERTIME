using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal enum SecurityEnemyKind
    {
        Guard,
        Drone,
        Auditor,
        Enforcer,
        WallCrawler
    }

    internal enum SecurityEnemyState
    {
        Idle,
        Alert,
        Moving,
        Aiming,
        Attacking,
        Recovering,
        Dead,
        Reloading
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(CombatHealth))]
    internal sealed partial class SecurityEnemy : TemporalActor<SecurityEnemy.Snapshot>, ICombatDamageable
    {
        private FieldOrderBadge _fieldBadge;
        internal FieldOrder Order { get; private set; }
        private const float AimTolerance = 3f;
        private const float FirearmSpreadHalfAngle = 1.5f;
        private const float DroneSpreadHalfAngle = 2f;
        private const float DroneAcceleration = 12f;
        private const float DroneLookAhead = 0.28f;
        private const float DroneDetourDuration = 0.48f;

        [SerializeField] private SecurityEnemyKind _kind;
        [SerializeField] private CombatHealth _health;
        [SerializeField] private Collider _body;
        [SerializeField] private Collider _weakPoint;
        [SerializeField] private Collider _shield;
        [SerializeField] private CombatShield _shieldFeedback;
        [SerializeField, Min(1f)] private float _shieldDurability = 360f;
        [SerializeField, Min(1f)] private float _weakPointMultiplier = 1.5f;
        [SerializeField, Min(1)] private int _rewardId = 1;
        [SerializeField] private TemporalDirector _director;
        [SerializeField] private TemporalProjectileEmitter _projectiles;
        [SerializeField] private SecurityEnemyPresentation _presentation;
        [SerializeField] private WallCrawlerPresentation _crawler;
        [SerializeField] private ComplianceEnforcerRig _enforcer;
        [SerializeField] private LayerMask _geometry = 1;
        [SerializeField] private Transform[] _patrol = Array.Empty<Transform>();
        [SerializeField] private Vector3 _flightHalfExtents = new(5f, 2f, 7f);
        [SerializeField] private Vector3 _attackOrigin = new(0f, 0.35f, 0f);
        [SerializeField, Min(0f)] private float _projectileMuzzleOffset;
        [SerializeField, Min(0.1f)] private float _moveRadius = 0.48f;
        [SerializeField, Min(0f)] private float _moveSpeed = 3.5f;
        [SerializeField, Min(0.1f)] private float _detectionRange = 18f;
        [SerializeField, Min(0f)] private float _reactionSeconds = 0.28f;
        [SerializeField, Min(1f)] private float _yawSpeed = 320f;
        [SerializeField, Min(1f)] private float _pitchSpeed = 120f;
        [SerializeField, Min(0.1f)] private float _preferredRange = 7f;
        [SerializeField, Min(0.05f)] private float _cooldownSeconds = 1.3f;
        [SerializeField, Min(1)] private int _burstSize = 3;
        [SerializeField, Min(0.01f)] private float _burstSpacing = 0.15f;
        [SerializeField, Min(0.05f)] private float _aimSeconds = 0.9f;
        [SerializeField, Min(0.01f)] private float _lockedSeconds = 0.35f;
        [SerializeField, Min(0.01f)] private float _beamSeconds = 0.12f;
        [SerializeField, Min(1)] private int _damage = 8;
        [SerializeField, Min(0.1f)] private float _projectileSpeed = 16f;
        [SerializeField, Min(0.05f)] private float _projectileLifetime = 2.2f;
        [SerializeField, Min(0.01f)] private float _projectileRadius = 0.13f;

        private SecurityEnemy[] _neighbors;
        private EncounterController _encounter;
        // Room knowledge is supplied only to deployed units in active campaign
        // rooms. It is not a sight result and never authorizes an attack.
        private bool KnowsActivePlayer => _encounter != null && _encounter.State == EncounterState.Active &&
            _encounterReady && _director.HasLivingPlayer;
        private bool _encounterReady = true;
        private bool _stagedEncounter;
        private AiState _state;
        private float _footTravel;
        private bool _deathCommitted;
        private double _deathStepRemainder;
        private Vector3 _home;
        private Quaternion _homeRotation;
        private uint _guardSeed;
        private WallCrawlerNavigation _crawlerNavigation;
        private EnforcerNavigation _enforcerNavigation;
        private EnforcerNavigation _guardNavigation;

        private Dictionary<Collider, HitRegion> _hitRegions;
        private Collider _torsoZone;
        internal const float BodyHitScale = .7f;
        internal bool IsBallisticProxy(Collider col) => _hitRegions != null && (col == _body || col == _coverUpper);
        internal bool IsBallisticZone(Collider col) => _hitRegions != null && _hitRegions.ContainsKey(col);

        internal SecurityEnemyKind Kind => _kind;
        internal bool EncounterReady => _encounterReady;
        internal float InstabilityRemaining => _state.InstabilityRemaining;
        internal float ChillRemaining => _state.ChillRemaining;
        internal WeaponPayload ChillInk => _state.ChillInk;
        internal const float ChilledActionRate = .52f;

        internal bool BlockKnife(Vector3 origin, float damage, bool reducedMotion) => BlockFrontalImpact(origin, damage, reducedMotion);

        internal bool BlockFrontalImpact(Vector3 origin, float damage, bool reducedMotion)
        {
            if (_shieldFeedback == null || _shield == null || !_shield.enabled)
            {
                return false;
            }

            var direction = Vector3.ProjectOnPlane(origin - transform.position, transform.up).normalized;
            if (Vector3.Dot(transform.forward, direction) < 0.55f)
            {
                return false;
            }

            _shieldFeedback.Absorb(damage, reducedMotion);
            return true;
        }

        internal void AbsorbShieldDamage(float damage)
        {
            if (_enforcer == null || !_shield.enabled)
            {
                return;
            }

            if (Generator != null && damage > 0f) _state.Escalation.ProjectionDelay = ShieldGenerator.HitDelay;
            _state.EnforcerShieldDamage += Mathf.Max(0f, damage) * (_director?.EnemyShieldDamageScale ?? 1f);
            if (_state.EnforcerShieldDamage >= _shieldDurability)
            {
                _enforcer.DropShield(ref _state, shatter: true);
                _shield.enabled = false;
                if (_state.EnforcerBash)
                {
                    _state.EnforcerBash = false;
                    _state.PhaseRemaining = 0f;
                    _state.State = SecurityEnemyState.Recovering;
                }
            }
        }

        internal void ApplyChill(float seconds, WeaponPayload ink = WeaponPayload.Cryo)
        {
            if (!_health.Alive || seconds <= _state.ChillRemaining) return;
            _state.ChillRemaining = seconds;
            _state.ChillInk = ink;
            _director?.InvalidateWorldFrame();
        }

        internal static float ChilledActionStep(float worldStep, ref float remainder)
        {
            var chilled = Mathf.Min(remainder, worldStep);
            remainder = Mathf.Max(0f, remainder - worldStep);
            return worldStep - chilled * (1f - ChilledActionRate);
        }

        internal void ApplyInstability(float magnitude, float seconds)
        {
            if (_encounterReady && _health.Alive)
            {
                _state.InstabilityRemaining = seconds;
                _state.InstabilityMagnitude = magnitude;
            }
        }
        internal CombatHealth Health => _health;
        internal Collider Body => _body;
        internal Collider MagneticBody => _torsoZone != null && _torsoZone.enabled ? _torsoZone : _body;
        internal Vector3 RecentTravelVelocity()
        {
            var clock = _director.WorldTimeline;
            if (clock == null || clock.AtStart || HistoryCapacity != clock.Capacity) return default;
            var now = Read(clock,clock.Cursor).Position;
            var travel = now - Read(clock,clock.Cursor-1).Position;
            // A deployment or teleport is not ordinary motion. Both samples come from the rewindable world.
            if (travel.sqrMagnitude > .25f*.25f || (transform.position-now).sqrMagnitude > .25f*.25f) return default;
            return travel * TemporalTimeline.TicksPerSecond;
        }
        internal Collider SpawnShield => _enforcer != null ? _shield : null;
        internal Transform DeploymentBase => _kind == SecurityEnemyKind.Auditor ? _presentation?.FixedBase : null;

        private Vector3 DeploymentPosition => _state.AlternateDeployment ? _state.DeploymentPosition : _home;
        private Quaternion DeploymentRotation => _state.AlternateDeployment ? _state.DeploymentRotation : _homeRotation;

        internal void PlaceDeployment(Pose pose)
        {
            _state.AlternateDeployment = true;
            _state.DeploymentPosition = pose.position;
            _state.DeploymentRotation = pose.rotation;
            _state.Aim = pose.rotation * Vector3.forward;
            _state.HeadYaw = 0f;
            if (_kind == SecurityEnemyKind.Auditor) _state.Pitch = 0f;
            _state.CrawlerUp = pose.rotation * Vector3.up;
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            _crawlerNavigation?.Reset();
            if (_enforcer != null) _enforcer.PlaceShield(_state);
        }
        internal LayerMask GeometryMask => _geometry;
        internal Collider MachineryBody => _encounterReady && _health.Alive ? _body : null;
        internal SecurityEnemyState State => _state.State;
        internal float PhaseRemaining => _state.PhaseRemaining;
        internal float Cooldown => _state.Cooldown;
        internal bool SeesPlayer => _state.SeesPlayer;
        internal bool DirectionLocked => _state.DirectionLocked;
        internal uint Attacks => _state.Attacks;
        internal Vector3 Aim => _state.Aim;
        internal WeaponDefinition GuardWeapon => _presentation?.GuardRig?.Weapon(_state.Loadout);
        internal int Magazine => _state.Magazine;
        internal float ReloadRemaining => _state.ReloadRemaining;
        internal float LocomotionBlend => _state.LocomotionBlend;
        internal Vector3 AttackOrigin => transform.TransformPoint(_attackOrigin) + CoverOffset;
        private Vector3 BarrelOrigin => _presentation?.GuardRig != null ? AttackOrigin + transform.right * SecurityGuardRig.BarrelSideOffset : AttackOrigin;

        CombatHealth ICombatDamageable.Health => _health;
        int ICombatDamageable.RewardId => _rewardId;

        internal override void Initialize(int capacity)
        {
            InitializeCoverHitbox();
            if (_hitRegions == null && _plant == null && _machine == null &&
                (_presentation?.GuardRig != null || _enforcer != null) && GetComponentInChildren<Animator>(true) is { isHuman: true } rig)
                _hitRegions = SecurityGuardRagdoll.BuildHitRegions(rig, _body.gameObject.layer, out _torsoZone);
            if (_kind == SecurityEnemyKind.WallCrawler)
            {
                _crawlerNavigation ??= new WallCrawlerNavigation();
            }
            if (_enforcer != null)
            {
                _enforcerNavigation ??= new EnforcerNavigation();
            }
            if (_presentation != null && _presentation.GuardRig != null)
            {
                _guardNavigation ??= new EnforcerNavigation();
            }

            if (_kind == SecurityEnemyKind.Auditor && _projectiles == null && _director != null)
            {
                // Older authored scenes did not wire a pool for the former hitscan turret.
                foreach (var actor in _director.WorldActors)
                {
                    if (actor is not TemporalProjectileEmitter pool || !pool.IsHostileCombatPool(_director)) continue;
                    _projectiles = pool;
                    break;
                }
            }

            if (_kind == SecurityEnemyKind.Auditor && _presentation.FixedBase != null)
            {
                const float seatingRange = 0.10f;
                var up = transform.up;
                var probe = _presentation.FixedBase.position + up * seatingRange;
                Physics.SyncTransforms();
                if (Physics.Raycast(probe, -up, out var surface, seatingRange * 2f, _geometry, QueryTriggerInteraction.Ignore)
                    && Vector3.Dot(surface.normal, up) > 0.75f)
                {
                    transform.position += up * (seatingRange - surface.distance);
                }
            }

            _home = transform.position;
            _homeRotation = transform.rotation;
            PrepareThreatStamps();
            base.Initialize(capacity);
        }

        internal override void ResetState()
        {
            _deathCommitted = false;
            _deathStepRemainder = 0d;
            var state = new AiState
            {
                Aim = _homeRotation * Vector3.forward,
                Cooldown = _stagedEncounter ? 0.10f + (_rewardId * 37 % 19) * 0.048f : 0f,
                SightRemaining = _stagedEncounter ? (_rewardId * 11 % 7) * 0.009f : 0f,
                CrawlerUp = _homeRotation * Vector3.up,
                Escalation = new EscalationState { Shield = _shieldCapacity, OldHealth = _health.Maximum }
            };
            if (_presentation?.GuardRig is { } guard)
            {
                var seed = !_stagedEncounter && _guardSeed == 0 ? unchecked((uint)Guid.NewGuid().GetHashCode()) : _guardSeed;
                state.RandomState = seed ^ unchecked((uint)_rewardId * 0x9E3779B9u);
                var roll = NextGuardRandom(ref state.RandomState);
                state.Loadout = (int)(roll % (uint)guard.WeaponCount);
                state.Magazine = guard.Weapon(state.Loadout).Tuning.Magazine;
            }

            RestoreState(new Snapshot(_home, _homeRotation, _health.BaseMaximum, state));
        }

        internal void BindEncounter(TemporalDirector director, TemporalProjectileEmitter projectiles, int rewardId, Transform[] patrol, Vector3 flightHalfExtents, int seed = 0)
        {
            _director = director;
            _projectiles = projectiles;
            _rewardId = rewardId;
            _stagedEncounter = true;
            _patrol = patrol;
            _flightHalfExtents = flightHalfExtents;
            _guardSeed = unchecked((uint)seed);
        }

        internal void ConfigureFieldOrder(FieldOrder order)
        {
            if (order == FieldOrder.Standard || Order != FieldOrder.Standard ||
                (FieldOrders.Supplemental(order) ? !EligibleForSupplementalFieldOrder : !FieldOrders.Eligible(_kind))) return;
            Order = order;
            _fieldBadge = FieldOrderBadge.Create(transform, order, _kind == SecurityEnemyKind.Drone ? 1.0f : 1.55f);
        }

        internal bool EligibleForSupplementalFieldOrder =>
            _presentation?.GuardRig != null && FieldOrders.SupplementalEligible(_kind, Duty,
                _plant != null || _machine != null || _surety != null || IsReturnToSender, _shieldCapacity > 0f, HasMagneticLocomotion);

        private void AdvanceFieldOrderRepair(Vector3 target, float step)
        {
            if (Order != FieldOrder.SelfRepair) return;
            if (!FieldOrders.CanChargeRepair(Order, _state.FieldRepairSpent, _state.SeesPlayer,
                _director.HasLivingPlayer, _health.Current, _health.Maximum) ||
                !Physics.Linecast(AttackOrigin, target, _geometry, QueryTriggerInteraction.Ignore))
            {
                _state.FieldRepairCharge = 0f;
                return;
            }
            _state.FieldRepairCharge += step;
            if (_state.FieldRepairCharge < FieldOrders.RepairSeconds) return;
            _state.FieldRepairSpent = true;
            _state.FieldRepairCharge = 0f;
            _health.RestorePrecise(_health.PreciseCurrent + FieldOrders.RepairAmount(_health.Maximum));
            ShowCombatReadout(_director.ReducedMotion);
        }

        private void PresentFieldOrderStatus()
        {
            if (Order == FieldOrder.SelfRepair)
                _fieldBadge?.PresentStatus(_state.FieldRepairSpent ? 2 : _state.FieldRepairCharge > 0f ? 1 : 0);
            else if (Order == FieldOrder.HotSwap)
                _fieldBadge?.PresentStatus(_state.ReloadRemaining > 0f ? 1 : 0);
        }

        private void PresentFieldOrder(bool alive)
        {
            if (_fieldBadge != null && _fieldBadge.gameObject.activeSelf != alive) _fieldBadge.gameObject.SetActive(alive);
        }


        internal void SetEncounterReady(bool ready)
        {
            if (_encounterReady == ready)
            {
                return;
            }

            _encounterReady = ready;
            if (!ready) ClearThreatStamps();
            SetHitboxes(ready && _health.Alive);
            if (_stagedEncounter)
            {
                if (_plant != null) _plant.SetReady(ready);
                else if (_returnToSender == null) _presentation?.SetDeployed(ready);
                _crawler?.SetDeployed(ready);
                _enforcer?.SetDeployed(ready);
            }
        }

        internal bool HasClearDeployment(Vector3 player)
        {
            if ((transform.position - player).sqrMagnitude < 2.3f * 2.3f)
            {
                return false;
            }

            var body = (BoxCollider)_body;
            var box = body.transform;
            var extent = body.size * 0.5f - Vector3.one * 0.026f;
            return !Physics.CheckBox(box.TransformPoint(body.center), extent, box.rotation, _geometry, QueryTriggerInteraction.Ignore);
        }

        internal void SetNeighbors(SecurityEnemy[] neighbors, EncounterController encounter = null)
        {
            _neighbors = neighbors;
            _encounter = encounter;
        }

        internal override void CollectColliders(List<Collider> colliders)
        {
            colliders.Add(_body);
            if (_coverUpper != null) colliders.Add(_coverUpper);
            if (_weakPoint != null)
            {
                colliders.Add(_weakPoint);
            }

            if (_shield != null)
            {
                colliders.Add(_shield);
            }
        }

        DamageResult ICombatDamageable.Hit(Collider collider, float amount, bool reducedMotion, out bool weakPoint)
            => HitResolved(collider, amount, 1f, reducedMotion, out weakPoint, out _);

        internal DamageResult HitBallistic(Collider collider, float amount, Vector3 contact, Vector3 travel, float rearBonus,
            float shieldDamageScale, bool reducedMotion, out bool weakPoint, out float stockAmount)
        {
            var multiplier = rearBonus > 0f && IsRearImpactDirection(travel, transform.forward, transform.up)
                ? 1f + rearBonus : 1f;
            return HitResolved(collider, amount, multiplier, reducedMotion, out weakPoint, out stockAmount, shieldDamageScale);
        }

        internal static bool IsRearImpactDirection(Vector3 travel, Vector3 enemyForward, Vector3 enemyUp)
        {
            var tangent = Vector3.ProjectOnPlane(travel, enemyUp);
            // Reject top-down contacts and require a 45 degree cone behind the
            // authored chassis. Travel goes INTO the back, along its forward.
            if (tangent.sqrMagnitude < Mathf.Max(.000001f, travel.sqrMagnitude * .36f)) return false;
            return Vector3.Dot(enemyForward, tangent.normalized) >= .7071068f;
        }

        private DamageResult HitResolved(Collider collider, float amount, float directMultiplier, bool reducedMotion,
            out bool weakPoint, out float stockAmount, float shieldDamageScale = 1f)
        {
            var region = HitRegion.None;
            _hitRegions?.TryGetValue(collider, out region);
            stockAmount = 0f;
            weakPoint = _weakPoint != null && collider == _weakPoint;
            var coverHit = _coverUpper != null && collider == _coverUpper && _coverUpper.enabled;
            if ((_stagedEncounter && !_encounterReady) || (!weakPoint && collider != _body && !coverHit && region == HitRegion.None))
            {
                return default;
            }

            if (!_health.Alive || amount <= 0f)
            {
                return default;
            }

            if (Generator != null)
            {
                ref var protection = ref _state.Escalation;
                protection.ProjectionDelay = ShieldGenerator.HitDelay;
                var scale = Mathf.Max(.001f, shieldDamageScale * (_director?.EnemyShieldDamageScale ?? 1f));
                var covered = Mathf.Min(amount, ProjectedShield / scale);
                protection.ProjectedShield = RemainingShield(ProjectedShield, covered * scale);
                amount -= covered;
                if (covered > 0f)
                {
                    ShowCombatReadout(reducedMotion, true);
                    _director?.InvalidateWorldFrame();
                    if (amount <= .001f)
                    {
                        weakPoint = false;
                        return new DamageResult(0f, false, absorbed: true);
                    }
                }
            }
            var vulnerability = _state.InstabilityRemaining > 0f ? 1f + _state.InstabilityMagnitude : 1f;
            var regionScale = region switch
            {
                HitRegion.Head => 1.5f,
                HitRegion.Body => BodyHitScale,
                _ => 1f
            };
            var baseDamage = amount * regionScale * vulnerability * AnnexVulnerability() * FieldOrders.DamageScale(Order, weakPoint)
                * (weakPoint ? _weakPointMultiplier : 1f);
            if (InterceptEscalationHit(amount * shieldDamageScale, reducedMotion))
            {
                weakPoint = false;
                return new DamageResult(0f, false, absorbed: true);
            }

            // Affix relays keep the original capped source dose, not bonus
            // damage from a directional contact. Shields already took the base amount.
            stockAmount = Mathf.Min(_health.PreciseCurrent, Mathf.RoundToInt(baseDamage));
            var result = _health.ApplyDamage(Mathf.RoundToInt(baseDamage * directMultiplier));
            if (result.Amount == 0)
            {
                return result;
            }

            if (region != HitRegion.None)
            {
                weakPoint |= region == HitRegion.Head;
                result = new DamageResult(result.PreciseAmount, result.Killed, region: region);
            }
            ShowCombatReadout(reducedMotion);
            _state.FieldRepairCharge = 0f;
            if (_machine != null) InterruptMachine();
            if (_plant != null) HitPlant(weakPoint, result.Amount);
            if (_kind == SecurityEnemyKind.Guard)
            {
                _state.GuardPursuingPlayer = true;
            }
            if (_director?.PlayerCapsule is { } sourceCapsule)
            {
                var source = sourceCapsule.transform.TransformPoint(sourceCapsule.center);
                if (!Physics.Linecast(AttackOrigin, source, _geometry, QueryTriggerInteraction.Ignore))
                    RememberGoapContact(source);
                _state.Cover.Concern = 3.2f;
            }

            if (result.Killed)
            {
                var source = _director?.PlayerCapsule;
                var away = source != null ? Vector3.ProjectOnPlane(transform.position - source.transform.position, Vector3.up).normalized : -transform.forward;
                var time = (float)(_director?.WorldTimeline?.Position ?? 0d);
                if (_plant == null && _presentation?.GuardRig is { } guard)
                {
                    guard.BeginRagdoll(BarrelOrigin, time, _state, 2.6f * away + 0.55f * Vector3.up);
                }
                _enforcer?.BeginRagdoll(time, ref _state, 2.2f * away + 0.46f * Vector3.up);

                _director?.Sound(_kind == SecurityEnemyKind.WallCrawler ? FieldCue.AuditorDown : FieldCue.GuardDown + (int)_kind, transform.position);
                _state.State = SecurityEnemyState.Dead;
                BeginWreck();
                ClearThreatStamps();
                _state.DeathTime = 0f;
                _state.DirectionLocked = false;
                _state.SeesPlayer = false;
                _state.Recoil = 0f;
                ReleaseCover();
                SetHitboxes(false);
            }

            if (!result.Killed && _state.Escalation.HitVoiceRemaining <= 0f)
            {
                _state.Escalation.HitVoiceRemaining = HitVoiceSeconds;
                _director?.Sound(_kind == SecurityEnemyKind.WallCrawler ? FieldCue.AuditorHit : FieldCue.GuardHit + (int)_kind, transform.position);
            }

            _presentation?.ReactToHit(reducedMotion);
            if (_crawler != null)
            {
                _state.CrawlerHitFlash = reducedMotion ? 0.06f : 0.14f;
            }
            return result;
        }

        internal override void Simulate(float step)
        {
            var worldStep = step;
            if (_deathCommitted)
            {
                return;
            }

            AdvanceDroppedShield(step);

            if (!_health.Alive)
            {
                AdvanceDeath(step);
                return;
            }

            if (!_encounterReady || _encounter != null && _encounter.State != EncounterState.Active)
            {
                return;
            }

            if (_state.Cover.Phase != CoverPhase.None && !UsesGoap)
            {
                ReleaseCover();
                ApplyCoverHitboxes(true);
            }
            TickEscalation(step);
            _state.DispatchLeft = Mathf.Max(0f, _state.DispatchLeft - step);
            _state.InstabilityRemaining = Mathf.Max(0f, _state.InstabilityRemaining - step);
            // All live work below uses the chilled action clock, including guard/
            // enforcer reload and attacks, crawler magnetism, aircraft and Annex roles.
            // Expiry itself is tracked in world time and does not linger for a whole tick.
            step = ChilledActionStep(step, ref _state.ChillRemaining);

            _state.PhaseRemaining = Mathf.Max(0f, _state.PhaseRemaining - step);
            _state.Cooldown = Mathf.Max(0f, _state.Cooldown - step);
            _state.Recoil = Mathf.MoveTowards(_state.Recoil, 0f, 7f * step);
            if (AdvanceReloadKickback(step)) return;

            var capsule = _director.PlayerCapsule;
            var target = capsule.transform.TransformPoint(capsule.center);
            if (_returnToSender != null)
            {
                SimulateReturnToSender(capsule, target, step);
                return;
            }

            if (_kind == SecurityEnemyKind.WallCrawler)
            {
                SimulateCrawler(capsule, target, step);
                return;
            }

            var toPlayer = target - AttackOrigin;
            var sawPlayer = _state.SeesPlayer;
            var previousPosition = transform.position;
            _state.SightRemaining -= step;
            if (_state.SightRemaining <= 0f)
            {
                _state.SightRemaining = _stagedEncounter ? 0.052f : 0f;
                var range = _stagedEncounter ? _detectionRange * 1.35f : _detectionRange;
                _state.SeesPlayer = _director.HasLivingPlayer &&
                    (_kind == SecurityEnemyKind.Auditor || _enforcer != null || toPlayer.sqrMagnitude <= range * range)
                    && !Physics.Linecast(AttackOrigin, target, _geometry, QueryTriggerInteraction.Ignore);
            }

            AdvanceFieldOrderRepair(target, worldStep);
            if (!sawPlayer && _state.SeesPlayer)
            {
                _director.Sound(FieldCue.GuardAlert + (int)_kind, AttackOrigin);
                if (Order != FieldOrder.Standard && !_state.FieldOrderAnnounced)
                {
                    _state.FieldOrderAnnounced = true;
                    _director.Sound(Order == FieldOrder.Armored ? FieldCue.EnforcerMove : FieldCue.DroneMove, AttackOrigin);
                }
            }

            if (SimulateAnnex(target, step, previousPosition)) return;

            if (_kind == SecurityEnemyKind.Auditor)
            {
                var previousAim = _state.Aim;
                SimulateAuditor(toPlayer, step);
                if (_state.Aim != previousAim && _state.Aim != Vector3.zero && previousAim != Vector3.zero)
                {
                    _footTravel += Vector3.Angle(previousAim, _state.Aim);
                    if (_footTravel >= 26f)
                    {
                        _footTravel = 0f;
                        _director.Sound(FieldCue.AuditorMove, AttackOrigin);
                    }
                }

                return;
            }

            if (_enforcer != null)
            {
                _state.EnforcerBashCooldown = Mathf.Max(0f, _state.EnforcerBashCooldown - step);
                if (!(UsesGoap ? ExecuteGoapMovement(target, capsule.transform.up, step) :
                    TryMagneticTravel(target, capsule.transform.up, step)))
                {
                    SimulateEnforcer(capsule, UsesGoap && !_state.SeesPlayer ? _state.Goap.LastContact : target, step);
                }

                AdvanceEnforcerLocomotion(previousPosition, step);
                _enforcer.PlaceShield(_state);
            }
            else if (_presentation.GuardRig is { } guard)
            {
                AdvanceGuardReload(guard.Weapon(_state.Loadout).Tuning.Magazine, step);
                if (!(UsesGoap ? ExecuteGoapMovement(target, capsule.transform.up, step) :
                    TryMagneticTravel(target, capsule.transform.up, step)))
                {
                    SimulateGuard(guard, UsesGoap && !_state.SeesPlayer ? _state.Goap.LastContact : target, sawPlayer, step);
                }
                AdvanceGuardLocomotion(transform.position - previousPosition, step);
            }
            else
            {
                SimulateMobile(target, toPlayer, sawPlayer, step);
            }

            _footTravel += Vector3.Distance(previousPosition, transform.position);
            if (_footTravel >= (_kind == SecurityEnemyKind.Drone ? 2.3f : 1.2f))
            {
                _footTravel = 0f;
                _director.Sound(FieldCue.GuardMove + (int)_kind, transform.position);
            }
        }

        private void SimulateEnforcer(CapsuleCollider player, Vector3 target, float step)
        {
            if (!_director.HasLivingPlayer)
            {
                _state.State = SecurityEnemyState.Idle;
                _state.EnforcerBash = false;
                return;
            }

            var mounted = IsMagneticallyMounted;
            var up = mounted ? transform.up : Vector3.up;
            var toPlayer = Vector3.ProjectOnPlane(target - transform.position, up);
            var distance = toPlayer.magnitude;
            var heading = distance > 0.001f ? toPlayer / distance : transform.forward;
            var angle = Vector3.Angle(transform.forward, heading);
            var turn = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading, up), _yawSpeed * step);
            var next = new Pose(transform.position, turn);
            if (!mounted || _magneticProbe.Valid(next, false))
            {
                transform.rotation = turn;
            }

            var muzzle = _enforcer.Muzzle(_state);
            var aim = target - muzzle.origin;
            var lift = Vector3.Dot(aim, up);
            var pitch = Mathf.Atan2(lift, lift > 0f ? Vector3.Dot(aim, transform.forward) : Vector3.ProjectOnPlane(aim, up).magnitude) * Mathf.Rad2Deg;
            pitch = Mathf.MoveTowards(_state.Pitch, Mathf.Clamp(pitch, -21f, 105f), _pitchSpeed * step);
            _state.Pitch = pitch;
            _state.Aim = transform.rotation * Quaternion.Euler(-_state.Pitch, 0f, 0f) * Vector3.forward;

            var height = Vector3.Dot(target - transform.position, up);
            var overhead = height > 1.35f && distance < 2f;
            var close = !_state.EnforcerShieldDropped && distance < 1.78f && Mathf.Abs(height) < 1.05f
                && !Physics.Linecast(AttackOrigin, target, _geometry, QueryTriggerInteraction.Ignore);
            if (_state.EnforcerBash)
            {
                AdvanceShieldBash(player, heading, close);
                return;
            }

            if (_state.State == SecurityEnemyState.Attacking && _state.PhaseRemaining > 0f)
            {
                return;
            }

            if (close && _state.EnforcerBashCooldown <= 0f && angle < 37f)
            {
                _state.EnforcerBash = true;
                _state.EnforcerBashHit = false;
                _state.EnforcerBashResolved = false;
                _state.State = SecurityEnemyState.Aiming;
                _state.PhaseRemaining = ComplianceEnforcerRig.BashWindup;
                _director.Sound(FieldCue.TrapWarn, AttackOrigin);
                return;
            }

            muzzle = _enforcer.Muzzle(_state);
            aim = target - muzzle.origin;
            var clearShot = _state.SeesPlayer
                && !Physics.Linecast(AttackOrigin, muzzle.origin, _geometry, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(muzzle.origin, target, _geometry, QueryTriggerInteraction.Ignore);
            if (!mounted && (!clearShot || !overhead && Mathf.Abs(distance - _preferredRange) > 0.58f))
            {
                var away = clearShot && distance < _preferredRange;
                var destination = away ? transform.position - heading * (_preferredRange - distance) : target;
                var direction = away ? -heading : heading;
                if (UsesGoap && _state.Goap.Intent == SecurityIntent.Fire)
                {
                    // Hold a usable lane rather than walking out of it and planning immediately back.
                    _state.EnforcerFollowingPath = false;
                    var ahead = transform.position + direction * .90f;
                    if (clearShot && CanWalkFloorRoute(transform.position, ahead) && HasGroundFiringLine(ahead, target))
                        TryMove(direction, step);
                }
                else MoveEnforcer(direction, destination, clearShot, step);
            }
            else
            {
                _state.EnforcerFollowingPath = false;
            }

            if (!clearShot || _state.Cooldown > 0f)
            {
                _state.State = clearShot ? SecurityEnemyState.Recovering : SecurityEnemyState.Moving;
                _state.PhaseRemaining = 0f;
                return;
            }

            if (_state.State != SecurityEnemyState.Aiming)
            {
                _state.State = SecurityEnemyState.Aiming;
                _state.PhaseRemaining = _enforcer.Weapon.Id == WeaponId.Restructuring ? Mathf.Max(.52f, _reactionSeconds) : _reactionSeconds;
            }

            muzzle = _enforcer.Muzzle(_state);
            aim = target - muzzle.origin;
            var flexibleAim = overhead || _state.EnforcerShieldDropped;
            var shot = flexibleAim ? new Ray(muzzle.origin, aim.normalized) : muzzle;
            if (_state.PhaseRemaining > 0f || Vector3.Angle(muzzle.direction, aim) > (flexibleAim ? 18f : 4f)
                || Physics.Raycast(shot.origin, shot.direction, aim.magnitude, _geometry, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            var weapon = _enforcer.Weapon;
            var tuning = weapon.Tuning;
            var damage = Mathf.Max(1f, (_damage * OutgoingDamageScale) / tuning.Pellets);
            var lifetime = Mathf.Max(tuning.Lifetime, (aim.magnitude + 1f) / tuning.Speed);
            shot.direction = OrdinaryShotDirection(shot.direction, FirearmSpreadHalfAngle);
            if (_projectiles.TryLaunchGuard(shot, tuning.Speed, lifetime, tuning.Radius, damage, weapon, transform))
            {
                _state.State = SecurityEnemyState.Attacking;
                _state.Attacks++;
                _state.Recoil = 1f;
                _state.PhaseRemaining = 0.22f;
                if (IsMagneticallyMounted && UsesGoap) _state.Goap.SurfaceShots++;
                _state.Cover.RecentPressure = 1.15f;
                _state.Cooldown = _cooldownSeconds * FieldOrders.CooldownScale(Order);
                _enforcer.PlayShot(_state.Attacks, _director.ReducedMotion);
                _director.PlayGuardWeapon(weapon, muzzle.origin, reload: false);
            }
        }

        private void AdvanceShieldBash(CapsuleCollider player, Vector3 heading, bool close)
        {
            if (_state.State == SecurityEnemyState.Aiming)
            {
                if (_state.PhaseRemaining <= 0f)
                {
                    _state.State = SecurityEnemyState.Attacking;
                    _state.PhaseRemaining = ComplianceEnforcerRig.BashSwing;
                    _state.Attacks++;
                }
                return;
            }

            if (!_state.EnforcerBashResolved && _state.PhaseRemaining <= ComplianceEnforcerRig.BashSwing - ComplianceEnforcerRig.BashContact)
            {
                _state.EnforcerBashResolved = true;
                var origin = transform.TransformPoint(new Vector3(0f, 0.21f, 0.72f));
                var contact = player.ClosestPoint(origin);
                _state.EnforcerBashPoint = contact;
                _state.EnforcerBashHit = close && (contact - origin).sqrMagnitude <= 0.91f * 0.91f
                    && Vector3.Dot(transform.forward, heading) > 0.68f
                    && !Physics.Linecast(origin, contact, _geometry, QueryTriggerInteraction.Ignore)
                    && _director.DamagePlayer(ScaledDamage(_damage), origin);
                if (_state.EnforcerBashHit)
                {
                    _director.Sound(FieldCue.EnforcerHit, contact);
                }
            }

            if (_state.PhaseRemaining <= 0f)
            {
                _state.EnforcerBash = false;
                _state.State = SecurityEnemyState.Recovering;
                _state.EnforcerBashCooldown = 0.90f;
            }
        }

        private void MoveEnforcer(Vector3 heading, Vector3 target, bool clearShot, float step)
        {
            if ((clearShot || !_state.EnforcerFollowingPath) && CanMove(heading * 0.90f) && TryMove(heading, step))
            {
                _state.EnforcerFollowingPath = false;
                return;
            }

            var origin = transform.position;
            var remaining = _state.EnforcerWaypoint - origin;
            _state.EnforcerReplan = Mathf.Max(0f, _state.EnforcerReplan - step);
            var steering = _state.EnforcerFollowingPath && remaining.sqrMagnitude > 0.12f * 0.12f;
            if (steering && TryMove(remaining, step))
            {
                return;
            }

            if (_state.EnforcerReplan <= 0f)
            {
                _state.EnforcerWaypoint = _enforcerNavigation.Waypoint(origin, target, _moveRadius, _geometry);
                remaining = _state.EnforcerWaypoint - origin;
                _state.EnforcerFollowingPath = remaining.sqrMagnitude > 0.02f;
                _state.EnforcerReplan = _state.EnforcerFollowingPath ? 0.14f : 0.45f;
            }

            TryMove(_state.EnforcerFollowingPath ? remaining : heading, step);
        }

        private void AdvanceEnforcerLocomotion(Vector3 previousPosition, float step)
        {
            var displacement = transform.position - previousPosition;
            _state.GuardVelocity = displacement / Mathf.Max(step, 0.001f);
            var moving = displacement.sqrMagnitude > 0.000001f;
            _state.LocomotionBlend = Mathf.MoveTowards(_state.LocomotionBlend, moving ? 1f : 0f, 4.5f * step);
            if (moving)
            {
                var local = transform.InverseTransformDirection(displacement);
                var reverse = local.z < -0.15f * local.magnitude;
                var yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                yaw = reverse ? Mathf.DeltaAngle(180f, yaw) : yaw;
                _state.LegYaw = Mathf.MoveTowardsAngle(_state.LegYaw, Mathf.Clamp(yaw, -65f, 65f), 340f * step);
                _state.StrideDistance += (reverse ? -1f : 1f) * local.magnitude;
            }
            else
            {
                _state.LegYaw = Mathf.MoveTowardsAngle(_state.LegYaw, 0f, 340f * step);
            }
        }

        private void SimulateCrawler(CapsuleCollider player, Vector3 target, float step)
        {
            _state.CrawlerHitFlash = Mathf.Max(0f, _state.CrawlerHitFlash - step);
            var alive = _director.HasLivingPlayer;
            var contact = player.ClosestPoint(AttackOrigin);
            var heading = Vector3.ProjectOnPlane(target - transform.position, transform.up);
            _state.SeesPlayer = alive && !Physics.Linecast(AttackOrigin, target, _geometry, QueryTriggerInteraction.Ignore);
            var canStrike = alive && heading.sqrMagnitude > 0.01f
                && (contact - AttackOrigin).sqrMagnitude <= WallCrawlerPresentation.Reach * WallCrawlerPresentation.Reach
                && !Physics.Linecast(AttackOrigin, contact, _geometry, QueryTriggerInteraction.Ignore);

            if (_state.State == SecurityEnemyState.Aiming)
            {
                if (_state.PhaseRemaining > 0f)
                {
                    if (alive)
                    {
                        FaceCrawler(heading, step);
                    }
                    return;
                }

                _state.State = SecurityEnemyState.Attacking;
                _state.PhaseRemaining = WallCrawlerPresentation.SwingSeconds;
                _state.Attacks++;
                _state.CrawlerImpact = canStrike && Vector3.Dot(transform.forward, heading.normalized) > 0.56f
                    && _director.DamagePlayer(ScaledDamage(_damage), AttackOrigin);
                _state.CrawlerImpactPoint = contact;
                return;
            }

            if (_state.State == SecurityEnemyState.Attacking)
            {
                if (_state.PhaseRemaining > 0f)
                {
                    return;
                }

                _state.State = SecurityEnemyState.Recovering;
                _state.Cooldown = _cooldownSeconds * FieldOrders.CooldownScale(Order);
                _state.CrawlerImpact = false;
            }

            if (!alive)
            {
                _state.State = SecurityEnemyState.Idle;
                return;
            }

            if (canStrike)
            {
                FaceCrawler(heading, step);
                if (_state.Cooldown <= 0f && Vector3.Dot(transform.forward, heading.normalized) > 0.82f)
                {
                    _state.State = SecurityEnemyState.Aiming;
                    _state.PhaseRemaining = WallCrawlerPresentation.WindupSeconds;
                    _crawlerNavigation.Reset();
                    _director.Sound(FieldCue.TrapWarn, AttackOrigin);
                }
                else
                {
                    _state.State = SecurityEnemyState.Recovering;
                }
                return;
            }

            var moved = _crawlerNavigation.Advance(transform, ref _state.CrawlerUp, target, player.transform.up,
                _moveSpeed * 1.5f, _yawSpeed, step, _geometry);
            _state.State = moved > 0f ? SecurityEnemyState.Moving : SecurityEnemyState.Idle;
            _state.StrideDistance += moved;
            _footTravel += moved;
            if (_footTravel >= 0.46f)
            {
                _footTravel -= 0.46f;
                _director.Sound(FieldCue.AuditorMove, transform.position);
            }
        }

        private void FaceCrawler(Vector3 heading, float step)
        {
            if (heading.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading, transform.up), _yawSpeed * step);
            }
        }

        private static uint NextGuardRandom(ref uint state)
        {
            var value = state == 0 ? 0xA341316Cu : state;
            value ^= value << 13;
            value ^= value >> 17;
            value ^= value << 5;
            return state = value;
        }

        private void AdvanceGuardLocomotion(Vector3 motion, float step)
        {
            _state.GuardVelocity = motion / (float)TemporalTimeline.TickDuration;
            var distance = motion.magnitude;
            var desiredBlend = Mathf.Clamp01(distance / (2.8f * (float)TemporalTimeline.TickDuration));
            _state.LocomotionBlend = Mathf.MoveTowards(_state.LocomotionBlend, desiredBlend, step * 4.5f);
            _state.StrideDistance += Mathf.Max(distance, 0.75f * _state.LocomotionBlend * step);
            var local = transform.InverseTransformDirection(motion);
            var desiredYaw = distance > 0.0001f ? Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Abs(local.z)) * Mathf.Rad2Deg, -68f, 68f) : 0f;
            _state.LegYaw = Mathf.MoveTowards(_state.LegYaw, desiredYaw, 300f * step);
        }

        private void AdvanceGuardReload(int magazine, float step)
        {
            if (_state.ReloadRemaining <= 0f)
            {
                return;
            }

            _state.ReloadRemaining = Mathf.Max(0f, _state.ReloadRemaining - step);
            if (_state.ReloadRemaining == 0f)
            {
                _state.Magazine = magazine;
            }
        }

        private void SimulateGuard(SecurityGuardRig guard, Vector3 target, bool sawPlayer, float step, bool fromCover = false)
        {
            var weapon = guard.Weapon(_state.Loadout);
            var tuning = weapon.Tuning;
            _state.GuardPursuingPlayer |= KnowsActivePlayer || _state.SeesPlayer;

            var clearShot = _director.HasLivingPlayer && _state.SeesPlayer && GuardHasFiringLine(transform.position, target);
            if (!clearShot)
            {
                _state.ShotsRemaining = 0;
                if (_director.HasLivingPlayer && _state.GuardPursuingPlayer)
                {
                    if (!fromCover && !IsMagneticallyMounted)
                    {
                        MoveGuardToFiringLine(target, step);
                    }
                    _state.State = _state.ReloadRemaining > 0f ? SecurityEnemyState.Reloading : SecurityEnemyState.Moving;
                    return;
                }

                _state.GuardFollowingPath = false;
                _state.GuardReplan = 0f;
                var heading = fromCover || IsMagneticallyMounted ? Vector3.zero : MoveOnRoute(step);
                if (heading.sqrMagnitude > 0.0001f)
                {
                    TurnToward(heading, step);
                }

                _state.State = _state.ReloadRemaining > 0f ? SecurityEnemyState.Reloading :
                    sawPlayer || _state.State == SecurityEnemyState.Moving ? SecurityEnemyState.Moving : SecurityEnemyState.Idle;
                return;
            }

            _state.GuardFollowingPath = false;
            _state.GuardReplan = 0f;
            if (!sawPlayer || _state.State == SecurityEnemyState.Moving)
            {
                _state.State = SecurityEnemyState.Alert;
                _state.PhaseRemaining = _stagedEncounter ? _reactionSeconds * (0.52f + (_rewardId % 5) * 0.085f) : _reactionSeconds;
            }

            var reacting = _state.State == SecurityEnemyState.Alert && _state.PhaseRemaining > 0f;
            if (!reacting && !fromCover && !IsMagneticallyMounted)
            {
                var range = weapon.Type == WeaponType.Scatter ? _preferredRange * 0.7f : _preferredRange;
                var horizontal = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
                var excess = horizontal.magnitude - range;
                if (excess > 0.75f)
                {
                    var advance = horizontal.normalized * Mathf.Min(excess, 0.75f);
                    if (CanMove(advance) && GuardHasFiringLine(transform.position + advance, target))
                    {
                        TryMove(advance, step * 0.68f);
                    }
                }
            }

            TurnToward(target - AttackOrigin, step, trackPlayer: true);
            if (reacting || _state.ReloadRemaining > 0f)
            {
                if (_state.ReloadRemaining > 0f)
                {
                    _state.State = SecurityEnemyState.Reloading;
                }
                return;
            }

            if (_state.Cooldown > 0f)
            {
                _state.State = SecurityEnemyState.Recovering;
                return;
            }

            var origin = BarrelOrigin;
            var toPlayer = target - origin;
            _state.State = _state.ShotsRemaining > 0 ? SecurityEnemyState.Attacking : SecurityEnemyState.Aiming;
            if (_state.PhaseRemaining > 0f || Vector3.Angle(_state.Aim, toPlayer) > AimTolerance)
            {
                return;
            }

            var muzzleDistance = guard.ShotReach(_state.Loadout, _state.Aim);
            if (Vector3.Dot(toPlayer, _state.Aim) <= muzzleDistance ||
                Physics.Linecast(AttackOrigin, origin, _geometry, QueryTriggerInteraction.Ignore) ||
                Physics.Raycast(origin, _state.Aim, toPlayer.magnitude, _geometry, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            var muzzle = origin + _state.Aim * muzzleDistance;
            var damage = (weapon.Type == WeaponType.Scatter ? _damage * 3f / tuning.Pellets : _damage) * OutgoingDamageScale;
            var radius = weapon.Type == WeaponType.Scatter ? Mathf.Min(_projectileRadius, 0.065f) : _projectileRadius;
            var direction = OrdinaryShotDirection(_state.Aim, FirearmSpreadHalfAngle);
            if (!_projectiles.TryLaunchGuard(new Ray(muzzle, direction), _projectileSpeed, _projectileLifetime, radius, damage, weapon, transform))
            {
                return;
            }

            if (_state.ShotsRemaining == 0)
            {
                var roll = NextGuardRandom(ref _state.RandomState);
                var maximum = weapon.Type == WeaponType.Carbine ? 6u : weapon.Type == WeaponType.SemiAutomatic ? 3u : 1u;
                _state.ShotsRemaining = FieldOrders.GuardBurst(Order, 1 + (int)(roll % maximum), _state.Magazine);
            }

            _state.State = SecurityEnemyState.Attacking;
            _state.Attacks++;
            _state.Magazine--;
            _state.ShotsRemaining--;
            _state.Recoil = 1f;
            _state.PhaseRemaining = (float)tuning.Interval;
            if (fromCover) _state.Cover.Shots++;
            if (IsMagneticallyMounted && UsesGoap) _state.Goap.SurfaceShots++;
            _state.Cover.RecentPressure = 1.15f;
            guard.PlayShot(_state.Loadout, _state.Attacks, _director.ReducedMotion);
            _director.PlayGuardWeapon(weapon, muzzle, reload: false);

            if (_state.Magazine == 0)
            {
                _state.State = SecurityEnemyState.Reloading;
                _state.ReloadRemaining = FieldOrders.GuardReload(Order, tuning.Reload);
                _director.PlayGuardWeapon(weapon, AttackOrigin, reload: true);
            }
            else if (_state.ShotsRemaining == 0)
            {
                _state.Cooldown = _cooldownSeconds * FieldOrders.CooldownScale(Order);
            }
        }

        private void SimulateMobile(Vector3 target, Vector3 toPlayer, bool sawPlayer, float step)
        {
            if (!_state.SeesPlayer)
            {
                _state.ShotsRemaining = 0;
                _state.State = sawPlayer || _state.State == SecurityEnemyState.Moving ? SecurityEnemyState.Moving : SecurityEnemyState.Idle;
                if (_kind == SecurityEnemyKind.Drone)
                {
                    if (KnowsActivePlayer) SeekDroneLine(target, step);
                    else OrientDrone(PatrolDrone(step), step);
                }
                else
                {
                    var heading = MoveOnRoute(step);
                    if (heading.sqrMagnitude > 0.0001f)
                    {
                        TurnToward(heading, step);
                    }
                }

                return;
            }

            if (_kind == SecurityEnemyKind.Drone)
            {
                _state.DronePatrolBlocked = 0f;
                if (!sawPlayer || (_state.State == SecurityEnemyState.Alert && _state.PhaseRemaining > 0f))
                {
                    FlyDrone(Vector3.zero, step);
                }
                else
                {
                    MoveDrone(target, step);
                }

                OrientDrone(target - transform.position, step, target);
                toPlayer = target - AttackOrigin;
            }
            else
            {
                TurnToward(toPlayer, step);
            }

            if (_kind == SecurityEnemyKind.Enforcer)
            {
                AdvanceEnforcer(toPlayer, step);
                toPlayer = target - AttackOrigin;
            }

            if (!sawPlayer)
            {
                _state.State = SecurityEnemyState.Alert;
                _state.PhaseRemaining = _stagedEncounter ? _reactionSeconds * (0.52f + (_rewardId % 5) * 0.085f) : _reactionSeconds;
            }

            if (_state.State == SecurityEnemyState.Alert && _state.PhaseRemaining > 0f)
            {
                return;
            }

            if (_state.Cooldown > 0f)
            {
                _state.State = SecurityEnemyState.Recovering;
                if (_kind == SecurityEnemyKind.Guard)
                {
                    if (_stagedEncounter)
                    {
                        RepositionGuard(toPlayer, step);
                    }
                    else
                    {
                        MoveOnRoute(step);
                    }
                }
                return;
            }

            if (_state.ShotsRemaining == 0)
            {
                _state.State = SecurityEnemyState.Aiming;
                if (Vector3.Angle(_state.Aim, toPlayer) > AimTolerance)
                {
                    return;
                }

                _state.ShotsRemaining = _burstSize;
            }

            _state.State = SecurityEnemyState.Attacking;
            var barrelOrigin = AttackOrigin;
            if (_state.PhaseRemaining > 0f || Vector3.Angle(_state.Aim, toPlayer) > AimTolerance || Physics.Raycast(barrelOrigin, _state.Aim, toPlayer.magnitude, _geometry, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            var muzzleOffset = Mathf.Min(_projectileMuzzleOffset, toPlayer.magnitude * 0.5f);
            if (_kind == SecurityEnemyKind.Enforcer)
            {
                if (Vector3.Dot(transform.forward, _state.Aim) <= 0.2f)
                {
                    return;
                }

                muzzleOffset = _projectileRadius;
            }

            var origin = barrelOrigin + _state.Aim * muzzleOffset;
            if (muzzleOffset > 0f && Physics.Linecast(barrelOrigin, origin, _geometry, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            var drone = _kind == SecurityEnemyKind.Drone;
            var direction = OrdinaryShotDirection(_state.Aim, drone ? DroneSpreadHalfAngle : FirearmSpreadHalfAngle);
            if (_projectiles.TryLaunch(origin, direction, _projectileSpeed, _projectileLifetime, _projectileRadius, ScaledDamage(_damage), drone, transform))
            {
                _state.Attacks++;
                if (_kind == SecurityEnemyKind.Drone)
                {
                    _presentation.PlayDroneShot(_projectileMuzzleOffset, _state.Attacks, _director.ReducedMotion);
                }

                _director.Sound(FieldCue.GuardFire + (int)_kind, AttackOrigin);
                _state.Recoil = 1f;
                _state.ShotsRemaining--;
                _state.PhaseRemaining = _burstSpacing;
            }

            if (_state.ShotsRemaining == 0)
            {
                _state.Cooldown = _cooldownSeconds * FieldOrders.CooldownScale(Order);
            }
        }

        private Vector3 OrdinaryShotDirection(Vector3 aim, float halfAngle)
        {
            // Derive spread from the rewindable shot count, independent of AI or loot rolls.
            var sample = unchecked((uint)RoomRandom.Mix((int)_guardSeed ^ 0x53505244, _rewardId, (int)_state.Attacks));
            const float unit = 1f / 65536f;
            var radius = Mathf.Sqrt((sample >> 16) * unit) * Mathf.Tan(halfAngle * Mathf.Deg2Rad);
            var azimuth = (sample & 0xFFFFu) * (2f * Mathf.PI * unit);
            var offset = new Vector3(radius * Mathf.Cos(azimuth), radius * Mathf.Sin(azimuth), 1f);
            return Quaternion.LookRotation(aim, transform.up) * offset.normalized;
        }

        private void AdvanceEnforcer(Vector3 toPlayer, float step)
        {
            var horizontal = Vector3.ProjectOnPlane(toPlayer, Vector3.up);
            if (horizontal.sqrMagnitude <= _preferredRange * _preferredRange)
            {
                return;
            }

            var direction = horizontal.normalized;
            if (Vector3.Dot(direction, transform.forward) <= 0.5f || TryMove(direction, step))
            {
                return;
            }

            var sidestep = Vector3.Cross(Vector3.up, direction);
            if (!TryMove((direction + sidestep * 1.5f).normalized, step))
            {
                TryMove((direction - sidestep * 1.5f).normalized, step);
            }
        }

        internal const float OverstampSpeed = 46f;
        private const float OverstampRadius = .105f;
        internal const float AuditorWindupScale = .76f;
        internal const float AuditorRecoveryScale = .64f;
        // Minimum reach of the warning, not a perception cutoff. Lock captures a
        // finite per-shot trace sized from the actual lane instead.
        private float OverstampMinimumTrace => _annexDuty == AnnexDuty.Reader ? 22f : _detectionRange;

        // Enemy aim only; the captured warning and launched shot always share this heading.
        internal static Vector3 OverstampLead(Vector3 delta, Vector3 velocity, float warningTime, float muzzle)
        {
            velocity = Vector3.ClampMagnitude(velocity, 14f);
            var position = delta;
            for (var index = 0; index < 3; index++)
            {
                var flightTime = Mathf.Max(0f, position.magnitude - muzzle) / OverstampSpeed;
                position = delta + Vector3.ClampMagnitude(velocity * (warningTime + flightTime), 6f);
            }

            return position;
        }

        private void SimulateAuditor(Vector3 toPlayer, float step)
        {
            if (_state.State == SecurityEnemyState.Attacking && _state.PhaseRemaining > 0f)
                return;

            if (_state.Cooldown > 0f)
            {
                _state.State = SecurityEnemyState.Recovering;
                _state.DirectionLocked = false;
                if (_state.SeesPlayer) TurnToward(toPlayer, step);
                return;
            }

            if (!_director.HasLivingPlayer || !_state.DirectionLocked && !_state.SeesPlayer)
            {
                _state.State = SecurityEnemyState.Idle;
                _state.DirectionLocked = false;
                return;
            }

            var lockedTime = Mathf.Clamp(_lockedSeconds, .35f, .55f);
            if (_state.State != SecurityEnemyState.Aiming)
            {
                _state.State = SecurityEnemyState.Aiming;
                // Shorter lead-up, same readable final locked dodge window.
                _state.PhaseRemaining = Mathf.Max(_aimSeconds * AuditorWindupScale, lockedTime);
                _director.StartAuditorCharge(AttackOrigin);
            }

            if (!_state.DirectionLocked)
            {
                var motor = _director.ControlledPlayer.Motor;
                // Telegraph a strafe, but never send the marker through the pedestal on a head-on rush.
                var lane = Vector3.ProjectOnPlane(toPlayer, motor.Up).normalized;
                var velocity = motor.Velocity - lane * Mathf.Min(0f, Vector3.Dot(motor.Velocity, lane));
                var lead = OverstampLead(toPlayer, velocity, lockedTime, _presentation.AuditorMuzzleOffset);
                _state.AuditorTraceRange = Mathf.Max(OverstampMinimumTrace, lead.magnitude + 1.5f);
                TurnToward(lead, step);
                if (_state.PhaseRemaining <= lockedTime && Vector3.Angle(_state.Aim, lead) <= AimTolerance)
                {
                    _state.DirectionLocked = true;
                }

                _state.PhaseRemaining = Mathf.Max(_state.PhaseRemaining, lockedTime);
                _state.BeamDistance = OverstampVisibleDistance();
                return;
            }

            _state.BeamDistance = OverstampVisibleDistance();
            if (_state.PhaseRemaining > 0f) return;

            var origin = AttackOrigin;
            var muzzleOffset = _presentation.AuditorMuzzleOffset;
            // Keep the swept bolt on the warning line even if cover moved across the muzzle.
            // Start inside the line, not beyond an obstruction.
            var flightOrigin = origin + _state.Aim * Mathf.Min(muzzleOffset, Mathf.Max(0f, _state.BeamDistance - .16f));
            var range = _state.AuditorTraceRange - Vector3.Distance(origin, flightOrigin);
            var damage = ScaledDamage(_annexDuty == AnnexDuty.Reader ? 18 : _damage);
            if (_projectiles == null || !_projectiles.TryLaunchOverstamp(flightOrigin, _state.Aim, range, OverstampRadius, damage, transform))
                return;

            _state.State = SecurityEnemyState.Attacking;
            _state.PhaseRemaining = _beamSeconds;
            _state.Cooldown = (_annexDuty == AnnexDuty.Reader ? 2.2f :
                _cooldownSeconds * FieldOrders.CooldownScale(Order)) * AuditorRecoveryScale;
            _state.Recoil = 1f;
            _director.Sound(FieldCue.AuditorFire, flightOrigin);
            _state.Attacks++;
        }

        private float OverstampVisibleDistance()
        {
            return Physics.Raycast(AttackOrigin, _state.Aim, out var hit, _state.AuditorTraceRange,
                _geometry, QueryTriggerInteraction.Ignore) ? hit.distance : _state.AuditorTraceRange;
        }

        private void TurnToward(Vector3 direction, float step, bool trackPlayer = false)
        {
            var up = _kind == SecurityEnemyKind.Auditor || IsMagneticallyMounted ? transform.up : Vector3.up;
            var horizontal = Vector3.ProjectOnPlane(direction, up);
            var hasHeading = horizontal.sqrMagnitude > 0.0001f;
            var heading = transform.rotation;
            if (_kind == SecurityEnemyKind.Auditor)
            {
                if (hasHeading)
                {
                    var local = transform.InverseTransformDirection(horizontal);
                    var targetYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    _state.HeadYaw = Mathf.MoveTowardsAngle(_state.HeadYaw, targetYaw, _yawSpeed * step);
                }

                heading = transform.rotation * Quaternion.Euler(0f, _state.HeadYaw, 0f);
            }
            else if (hasHeading)
            {
                var targetHeading = Quaternion.LookRotation(horizontal, up);
                if (trackPlayer && _presentation.GuardRig != null)
                {
                    // Offset the heading so the barrel axis, beside the torso, crosses the target.
                    var correction = Mathf.Asin(Mathf.Clamp01(SecurityGuardRig.BarrelSideOffset / horizontal.magnitude)) * Mathf.Rad2Deg;
                    targetHeading = Quaternion.AngleAxis(-correction, up) * targetHeading;
                }

                heading = Quaternion.RotateTowards(heading, targetHeading, _yawSpeed * step);
                transform.rotation = heading;
            }

            if (trackPlayer && _presentation.GuardRig != null)
            {
                direction -= transform.right * SecurityGuardRig.BarrelSideOffset;
                horizontal = Vector3.ProjectOnPlane(direction, up);
            }
            var targetPitch = Mathf.Atan2(Vector3.Dot(direction, up), horizontal.magnitude) * Mathf.Rad2Deg;
            _state.Pitch = Mathf.MoveTowards(_state.Pitch, targetPitch, _pitchSpeed * step);
            _state.Aim = heading * Quaternion.Euler(-_state.Pitch, 0f, 0f) * Vector3.forward;
        }

        private void OrientDrone(Vector3 heading, float step, Vector3? target = null)
        {
            var horizontal = Vector3.ProjectOnPlane(heading, Vector3.up);
            var yaw = transform.eulerAngles.y;
            var targetYaw = horizontal.sqrMagnitude > 0.0225f ? Mathf.Atan2(horizontal.x, horizontal.z) * Mathf.Rad2Deg : yaw;
            yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref _state.DroneYawSpeed, 0.14f, _yawSpeed, step);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Aim from the moving optic while the hull turns toward the target from its center.
            var aim = target.HasValue ? (target.Value - AttackOrigin).normalized : transform.forward;
            if (aim == Vector3.zero)
            {
                return;
            }

            var angle = Vector3.Angle(_state.Aim, aim);
            var turn = Mathf.Min(angle * (1f - Mathf.Exp(-16f * step)), _pitchSpeed * step);
            _state.Aim = Vector3.RotateTowards(_state.Aim, aim, turn * Mathf.Deg2Rad, 0f);
        }

        private Vector3 MoveOnRoute(float step)
        {
            if (_patrol.Length == 0)
            {
                return Vector3.zero;
            }

            var delta = _patrol[_state.Waypoint].position - transform.position;
            if (_kind is SecurityEnemyKind.Guard or SecurityEnemyKind.Enforcer)
            {
                delta.y = 0f;
            }
            else
            {
                delta = LimitFlight(delta);
            }

            if (delta.sqrMagnitude < 0.04f || !TryMove(delta, step))
            {
                _state.Waypoint = (_state.Waypoint + 1) % _patrol.Length;
            }

            return delta;
        }

        private void RepositionGuard(Vector3 toTarget, float step)
        {
            toTarget.y = 0f;
            var radial = toTarget.normalized;
            var tangent = Vector3.Cross(Vector3.up, radial) * ((_rewardId + _state.Attacks / 3) % 2 == 0 ? 1f : -1f);
            var steer = radial * Mathf.Clamp((toTarget.magnitude - _preferredRange) * 0.2f, -0.65f, 0.75f);
            if (!TryMove((steer + tangent).normalized, step) && !TryMove((steer - tangent).normalized, step))
            {
                MoveOnRoute(step);
            }
        }

        private bool GuardHasFiringLine(Vector3 position, Vector3 target)
        {
            var up = IsMagneticallyMounted ? transform.up : Vector3.up;
            var heading = Vector3.ProjectOnPlane(target - position, up);
            var rotation = heading.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(heading, up) : transform.rotation;
            var origin = position + rotation * Vector3.Scale(_attackOrigin, transform.lossyScale) + CoverOffset;
            var barrel = origin + rotation * Vector3.right * SecurityGuardRig.BarrelSideOffset;
            var range = _stagedEncounter ? _detectionRange * 1.35f : _detectionRange;
            return (target - origin).sqrMagnitude <= range * range
                && !Physics.Linecast(origin, target, _geometry, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(origin, barrel, _geometry, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(barrel, target, _geometry, QueryTriggerInteraction.Ignore);
        }

        private void MoveGuardToFiringLine(Vector3 target, float step)
        {
            _state.GuardReplan = Mathf.Max(0f, _state.GuardReplan - step);
            var position = transform.position;
            var remaining = _state.GuardPathPoint - position;
            if (_state.GuardFollowingPath && remaining.sqrMagnitude > 0.0025f && TryMove(remaining, step))
            {
                TurnToward(remaining, step);
                return;
            }

            _state.GuardFollowingPath = false;
            if (_state.GuardReplan > 0f)
            {
                return;
            }

            _state.GuardPathPoint = _guardNavigation.Waypoint(position, target, _moveRadius, _geometry,
                GuardHasFiringLine(position, target) ? null : GuardHasFiringLine);
            _state.GuardFollowingPath = (_state.GuardPathPoint - position).sqrMagnitude > 0.0025f;
            _state.GuardReplan = _state.GuardFollowingPath ? 0.15f : 0.45f;
        }

        private Vector3 PatrolDrone(float step, float speedScale = 1f)
        {
            var localCircuit = IsReturnToSender;
            var count = localCircuit ? 4 : _patrol.Length;
            if (count == 0)
            {
                FlyDrone(Vector3.zero, step, speedScale);
                return Vector3.zero;
            }

            Vector3 Waypoint() => localCircuit ? SenderPatrolPoint(_state.Waypoint) : _patrol[_state.Waypoint].position;
            var delta = LimitFlight(Waypoint() - transform.position);
            if (delta.sqrMagnitude < 0.09f || _state.DronePatrolBlocked >= 0.8f)
            {
                _state.Waypoint = (_state.Waypoint + 1) % count;
                _state.DronePatrolBlocked = 0f;
                delta = LimitFlight(Waypoint() - transform.position);
            }

            var moved = FlyDrone(Vector3.ClampMagnitude(delta * (IsReturnToSender ? 4f : 2f), _moveSpeed * speedScale), step, speedScale);
            _state.DronePatrolBlocked = moved ? 0f : _state.DronePatrolBlocked + step;
            return _state.DroneVelocity;
        }

        private void SeekDroneLine(Vector3 target, float step)
        {
            var approach = target - transform.position;
            FlyDrone(Vector3.ClampMagnitude(approach * 1.65f, _moveSpeed), step);
            OrientDrone(_state.DroneVelocity, step, target);
        }

        private void MoveDrone(Vector3 target, float step)
        {
            var toTarget = target - transform.position;
            var horizontal = Vector3.ProjectOnPlane(toTarget, Vector3.up);
            var radial = horizontal.sqrMagnitude > 0.04f ? horizontal.normalized : transform.forward;
            var rangeError = toTarget.magnitude - _preferredRange;
            var radialSpeed = Mathf.Sign(rangeError) * Mathf.Clamp01((Mathf.Abs(rangeError) - 0.45f) * 0.5f);
            var verticalSpeed = Mathf.Clamp((toTarget.y + 0.45f) * 0.45f, -0.55f, 0.55f);
            var desired = Vector3.ClampMagnitude(radial * radialSpeed + Vector3.up * verticalSpeed, 1f);
            FlyDrone(desired * _moveSpeed, step);
        }

        private bool FlyDrone(Vector3 desired, float step, float speedScale = 1f)
        {
            var course = LimitFlight(desired * DroneLookAhead);
            if (course.sqrMagnitude < 0.0001f)
            {
                _state.DroneDetourRemaining = 0f;
                desired = Vector3.zero;
            }
            else if (_state.DroneDetourRemaining > 0f)
            {
                _state.DroneDetourRemaining -= step;
                desired = _state.DroneDetourVelocity;
            }
            else if (!CanMove(course))
            {
                desired = DroneDetour(course, _returnToSender != null ? speedScale : 1f);
                _state.DroneDetourVelocity = desired;
                _state.DroneDetourRemaining = DroneDetourDuration;
            }

            desired = LimitFlight(desired * DroneLookAhead) / DroneLookAhead;
            _state.DroneVelocity = Vector3.MoveTowards(_state.DroneVelocity, desired, DroneAcceleration * speedScale * step);
            return TryMove(LimitFlight(_state.DroneVelocity * step), step * speedScale);
        }

        private Vector3 DroneDetour(Vector3 course, float speedScale)
        {
            var speed = _moveSpeed * 0.72f * speedScale;
            var side = Vector3.Cross(Vector3.up, course).normalized * (_rewardId % 2 == 0 ? -speed : speed);
            if (CanMove(LimitFlight(side * DroneLookAhead)))
            {
                return side;
            }

            if (CanMove(LimitFlight(-side * DroneLookAhead)))
            {
                return -side;
            }

            var climb = Vector3.up * speed;
            if (CanMove(LimitFlight(climb * DroneLookAhead)))
            {
                return climb;
            }

            return CanMove(LimitFlight(-climb * DroneLookAhead)) ? -climb : Vector3.zero;
        }

        private Vector3 LimitFlight(Vector3 delta)
        {
            // Surveillance sockets in generated rooms can leash a drone to just 1.25 m.
            // A Sender patrols the room, not that socket cube. Geometry checks still apply.
            if (_senderArena != null)
                return _senderArena.ClosestPoint(transform.position + delta) - transform.position;

            var anchor = DeploymentPosition;
            var candidate = transform.position + delta - anchor;
            candidate.x = Mathf.Clamp(candidate.x, -_flightHalfExtents.x, _flightHalfExtents.x);
            candidate.y = Mathf.Clamp(candidate.y, -_flightHalfExtents.y, _flightHalfExtents.y);
            candidate.z = Mathf.Clamp(candidate.z, -_flightHalfExtents.z, _flightHalfExtents.z);
            return anchor + candidate - transform.position;
        }

        private bool TryMove(Vector3 delta, float step)
        {
            var movement = Vector3.ClampMagnitude(delta, step * _moveSpeed);
            if (!CanMove(movement))
            {
                return false;
            }

            transform.position += movement;
            return true;
        }

        private bool CanMove(Vector3 delta)
        {
            var length = delta.magnitude;
            if (length <= 0.0001f)
            {
                return false;
            }

            var position = transform.position;
            var direction = delta / length;
            var halfSegment = _kind is SecurityEnemyKind.Guard or SecurityEnemyKind.Enforcer ? Vector3.up * 0.40f : Vector3.zero;
            var blocked = halfSegment == Vector3.zero
                ? Physics.SphereCast(position, _moveRadius, direction, out _, length + 0.03f, _geometry, QueryTriggerInteraction.Ignore)
                : Physics.CapsuleCast(position - halfSegment, position + halfSegment, _moveRadius, direction, out _, length + 0.03f, _geometry, QueryTriggerInteraction.Ignore);
            return !blocked && !BlocksCarriageRoute(position, position + delta) && !MovesIntoNeighbor(position, position + delta);
        }

        private bool BlocksCarriageRoute(Vector3 from, Vector3 to)
        {
            if (_kind is not (SecurityEnemyKind.Guard or SecurityEnemyKind.Enforcer) || _director == null || _body is not BoxCollider body)
                return false;

            var size = Vector3.Scale(body.size, body.transform.lossyScale) * .5f;
            var bias = body.transform.TransformPoint(body.center) - transform.position;
            var radius = Mathf.Max(_moveRadius, new Vector2(size.x, size.z).magnitude + new Vector2(bias.x, bias.z).magnitude) + .022f;
            var height = Mathf.Max(_moveRadius + .40f, Mathf.Abs(size.y) + Mathf.Abs(bias.y));
            var actors = _director.WorldActors;
            for (var i = 0; i < actors.Count; i++)
            {
                if (actors[i] is ArenaMechanism mover && mover.BlocksGroundRoute(from, to, radius, height)) return true;
            }
            return false;
        }

        private bool MovesIntoNeighbor(Vector3 position, Vector3 candidate)
        {
            if (_neighbors == null)
            {
                return false;
            }

            foreach (var neighbor in _neighbors)
            {
                if (neighbor == this || !neighbor.EncounterReady || !neighbor.Health.Alive)
                {
                    continue;
                }

                var minimum = _moveRadius + neighbor._moveRadius;
                var other = neighbor.transform.position;
                var offset = candidate - other;
                if (offset.sqrMagnitude < minimum * minimum && offset.sqrMagnitude < (position - other).sqrMagnitude)
                {
                    return true;
                }
            }

            return false;
        }

        // A cleared room can pause or detach its timeline while the corpse is still visible.
        internal void CommitDeath()
        {
            _deathCommitted = true;
            PresentPose(0f, 0f, _state, transform.position);
        }

        private void LateUpdate()
        {
            if (!_deathCommitted || DeathPresentationComplete)
            {
                return;
            }

            const double step = TemporalTimeline.TickDuration;
            _deathStepRemainder += Time.unscaledDeltaTime;
            while (_deathStepRemainder >= step && !DeathPresentationComplete)
            {
                _deathStepRemainder -= step;
                AdvanceDroppedShield((float)step);
                AdvanceDeath((float)step);
            }

            PresentPose(_state.DeathTime, 0f, _state, transform.position);
        }

        private bool DeathPresentationComplete => WreckComplete && _state.DeathTime >= 1.3f
            && (_plant != null || (_presentation?.GuardRig == null && _enforcer == null) || _state.RagdollTick >= SecurityGuardRagdoll.LastTick)
            && (!_state.EnforcerShieldDropped || _state.EnforcerShieldFallTime >= 2f);

        private void AdvanceDroppedShield(float step)
        {
            if (_encounterReady && _state.EnforcerShieldDropped && _state.EnforcerShieldFallTime < 2f)
            {
                _state.EnforcerShieldFallTime += step;
                _enforcer.AdvanceShield(ref _state, step, _geometry);
            }
        }

        private void AdvanceDeath(float step)
        {
            AdvanceWreck(step);
            _state.DeathTime = Mathf.Min(1.3f, _state.DeathTime + step);
            if (_plant == null && _presentation?.GuardRig is { } corpse && _state.RagdollTick < SecurityGuardRagdoll.LastTick)
            {
                corpse.AdvanceRagdoll(++_state.RagdollTick, step, _geometry);
            }

            if (_enforcer != null && _state.RagdollTick < SecurityGuardRagdoll.LastTick)
            {
                _enforcer.AdvanceRagdoll(ref _state, step, _geometry);
            }
        }

        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces)
        {
            PresentCombatReadout((float)timeline.Position);
            PresentFieldOrderStatus();
            AnnexPresent();
            if (_machine != null) PresentMachine(timeline);
            if (_deathCommitted || (_stagedEncounter && !_encounterReady))
            {
                return;
            }

            var time = (timeline.Cursor + timeline.ForwardFraction - timeline.PreviewFraction) * (float)TemporalTimeline.TickDuration;
            var preview = timeline.Direction == TemporalDirection.Reverse ? timeline.PreviewFraction : 1f - timeline.ForwardFraction;
            var previous = timeline.Cursor > timeline.Oldest ? Read(timeline, timeline.Cursor - 1) : CaptureState();
            PresentPose(time, preview, previous.Ai, previous.Position);
            if (_plant != null)
            {
                if (timeline.Direction == TemporalDirection.Reverse) _plant.Silence();
                if (_state.DispatchLeft > 0f) PresentThreatStamps(!showTraces);
                else ClearThreatStamps();
                return;
            }
            PresentThreatStamps(!showTraces);
        }

        private void PresentPose(float time, float preview, in AiState previousState, Vector3 previousPosition)
        {
            if (_returnToSender != null)
            {
                PresentReturnToSender(time);
                return;
            }
            if (PresentWreck()) return;
            if (_plant != null)
            {
                _plant.Draw(_state, time, _director.ReducedMotion, ServiceTarget, _neighbors);
                return;
            }
            if (_crawler != null)
            {
                _crawler.Present(_state, _director.ReducedMotion);
                return;
            }

            if (_enforcer != null)
            {
                _presentation.PresentArmored(_state);
                _enforcer.Present(time, preview, _state, previousState, _state.EnforcerShieldDamage / _shieldDurability, _director.ReducedMotion);
                return;
            }
            if (_presentation.GuardRig != null)
            {
                _presentation.PresentGuard(BarrelOrigin, time, preview, _state);
                return;
            }

            var aiming = _kind == SecurityEnemyKind.Auditor && _state.State == SecurityEnemyState.Aiming;
            var firing = _kind == SecurityEnemyKind.Auditor && _state.State == SecurityEnemyState.Attacking;
            var charge = aiming ? 1f - _state.PhaseRemaining / _aimSeconds : _state.State == SecurityEnemyState.Alert ? 1f - Mathf.Clamp01(_state.PhaseRemaining / Mathf.Max(0.01f, _reactionSeconds)) : _state.State == SecurityEnemyState.Aiming ? 1f : 0f;
            var velocity = _kind == SecurityEnemyKind.Drone ? _state.DroneVelocity : (transform.position - previousPosition) / (float)TemporalTimeline.TickDuration;
            var travel = transform.InverseTransformDirection(velocity);
            var aim = _state.Aim;
            var yaw = _state.HeadYaw;
            // A pooled actor can be placed in a new room between snapshots; never blend from the old mount.
            if (_kind == SecurityEnemyKind.Auditor && !_state.DirectionLocked && previousState.Aim != Vector3.zero
                && previousState.AlternateDeployment == _state.AlternateDeployment
                && previousState.DeploymentPosition == _state.DeploymentPosition && previousState.DeploymentRotation.Equals(_state.DeploymentRotation))
            {
                aim = Vector3.Slerp(aim, previousState.Aim, preview);
                yaw = Mathf.LerpAngle(yaw, previousState.HeadYaw, preview);
            }
            _presentation.Present(travel, time, aim, yaw, AttackOrigin, _state.Recoil, _state.DeathTime, _state.State, aiming, firing, charge, _state.DirectionLocked, _state.BeamDistance, _state.InstabilityRemaining > 0f);
        }

        private protected override Snapshot CaptureState()
        {
            return new Snapshot(transform.position, transform.rotation, _health.BaseCurrent, _state);
        }

        private protected override void RestoreState(in Snapshot snapshot)
        {
            if (_deathCommitted)
            {
                return;
            }

            _footTravel = 0f;
            _state = snapshot.Ai;
            transform.SetPositionAndRotation(snapshot.Position, snapshot.Rotation);
            _health.RestoreBasePrecise(snapshot.HitPoints);
            SetHitboxes(_encounterReady && _health.Alive);
            _presentation?.ClearHit();
            _presentation?.ClearShot();
            _enforcer?.ClearShot();
            if (_enforcer != null && _health.Alive)
            {
                _enforcer.PlaceShield(_state);
            }
            _crawlerNavigation?.Reset();
            _shieldFeedback?.Clear();
        }

        private void SetHitboxes(bool alive)
        {
            PresentFieldOrder(alive);
            SetReturnToSenderVisibility(alive);
            if (!alive)
            {
                _combatReadout?.Hide();
            }
            _body.enabled = alive;
            if (_hitRegions != null)
                foreach (var zone in _hitRegions.Keys) zone.enabled = alive;
            ApplyCoverHitboxes(alive);
            if (_weakPoint != null)
            {
                _weakPoint.enabled = alive;
            }

            if (_shield != null)
            {
                _shield.enabled = alive && !_state.EnforcerShieldDropped;
                if (_enforcer == null)
                {
                    _shield.gameObject.SetActive(_health.Alive && (!_stagedEncounter || _encounterReady));
                }
            }
        }

        internal readonly struct Snapshot
        {
            internal readonly Vector3 Position;
            internal readonly Quaternion Rotation;
            internal readonly float HitPoints;
            internal readonly AiState Ai;

            internal Snapshot(Vector3 position, Quaternion rotation, float hitPoints, in AiState ai)
            {
                Position = position;
                Rotation = rotation;
                HitPoints = hitPoints;
                Ai = ai;
            }
        }

        internal struct AiState
        {
            internal Vector3 Aim;
            internal bool AlternateDeployment;
            internal Vector3 DeploymentPosition;
            internal Quaternion DeploymentRotation;
            internal SecurityEnemyState State;
            internal bool SeesPlayer;
            internal bool DirectionLocked;
            internal int Waypoint;
            internal int ShotsRemaining;
            internal float PhaseRemaining;
            internal float SightRemaining;
            internal float DispatchLeft;
            internal float InstabilityRemaining;
            internal float ChillRemaining;
            internal WeaponPayload ChillInk;
            internal float InstabilityMagnitude;
            internal bool FieldOrderAnnounced;
            internal bool FieldRepairSpent;
            internal float FieldRepairCharge;
            internal float Cooldown;
            internal float HeadYaw;
            internal float Pitch;
            internal ArchiveAction Archive;
            internal MillState Mill;
            internal AnnexWreckState Wreck;
            internal ReturnToSenderState Sender;
            internal EscalationState Escalation;
            internal Vector3 ReloadKickDirection;
            internal float ReloadKickDistance;
            internal float ReloadKickRemaining;
            internal GoapMemory Goap;
            internal SecurityCoverState Cover;
            internal Vector3 DroneVelocity;
            internal Vector3 DroneDetourVelocity;
            internal float DroneDetourRemaining;
            internal float DronePatrolBlocked;
            internal float DroneYawSpeed;
            internal float BeamDistance;
            internal float AuditorTraceRange;
            internal float Recoil;
            internal uint RandomState;
            internal int Loadout;
            internal int Magazine;
            internal float ReloadRemaining;
            internal bool GuardPursuingPlayer;
            internal float GuardReplan;
            internal bool GuardFollowingPath;
            internal Vector3 GuardPathPoint;
            internal float StrideDistance;
            internal float LocomotionBlend;
            internal float LegYaw;
            internal Vector3 GuardVelocity;
            internal int RagdollTick;
            internal float DeathTime;
            internal uint Attacks;
            internal Vector3 CrawlerUp;
            internal bool CrawlerImpact;
            internal Vector3 CrawlerImpactPoint;
            internal float CrawlerHitFlash;
            internal bool EnforcerBash;
            internal bool EnforcerBashResolved;
            internal bool EnforcerBashHit;
            internal float EnforcerBashCooldown;
            internal Vector3 EnforcerBashPoint;
            internal Vector3 EnforcerWaypoint;
            internal float EnforcerReplan;
            internal bool EnforcerFollowingPath;
            internal EnforcerShieldFall EnforcerShield;
            internal float EnforcerShieldDamage;
            internal float EnforcerShieldFallTime;
            internal bool EnforcerShieldDropped;
            internal bool EnforcerShieldShattered;
        }
    }
}
