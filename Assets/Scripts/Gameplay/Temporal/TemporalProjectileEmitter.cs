using System;
using UnityEngine;

namespace Overtime
{
    internal sealed partial class TemporalProjectileEmitter : TemporalActor
    {
        private const int MaxCollisionIterations = 6;
        private const float SurfaceSkin = 0.004f;
        private const float GoldenAngle = 2.39996323f;
        private const float ReticleStartAdvance = 0.015f;
        internal const float ArcRoundBowStart = .72f;
        internal const float ArcRoundBowEnd = 7.3f;
        internal const float ArcRoundBowRise = .20f;

        [SerializeField] private Transform[] _projectiles;
        [SerializeField] private bool _automatic = true;
        [SerializeField, Min(0.05f)] private float _interval = 0.48f;
        [SerializeField, Min(0.05f)] private float _lifetime = 1.45f;
        [SerializeField, Min(0.1f)] private float _speed = 8f;
        [SerializeField] private TemporalDirector _combatDirector;
        [SerializeField, Min(1)] private int _damage = 15;
        [SerializeField, Min(0.01f)] private float _radius = 0.13f;
        [SerializeField] private LayerMask _impactLayers = 1;

        private readonly RaycastHit[] _sweepHits = new RaycastHit[128];
        private readonly Collider[] _overlaps = new Collider[64];
        private readonly System.Collections.Generic.List<Collider> _blastSamples = new(4);
        private bool _playerPool;
        private ProjectileFlightVisual[] _visuals;
        private ProjectileFlightVisual.Assets _flightAssets;
        private ArcWorldSignals _arcSignals;
        private BallisticSurfaceEffects _surfaceEffects;
        internal BallisticSurfaceEffects SurfaceEffects => _surfaceEffects;
        private Projectile[] _live;
        private Projectile[] _history;
        private int[] _splitQueue;
        private EmitterFrame[] _emitterHistory;
        private float _untilEmission;
        private uint _generation;
        private int _activeCount;
        private CustodyChain _legendaryCustody;

        internal bool IsHostileCombatPool(TemporalDirector director) =>
            !_automatic && !_playerPool && _combatDirector == director;
        internal uint Generation => _generation;
        internal int PoolCapacity => _projectiles.Length;

        internal void ConfigurePlayerPool(TemporalDirector director, int capacity)
        {
            _playerPool = true;
            _automatic = false;
            _combatDirector = director;
            _radius = 0.045f;
            _projectiles = new Transform[Mathf.Max(1, capacity)];
            for (var slot = 0; slot < _projectiles.Length; slot++)
            {
                var host = new GameObject($"Player Projectile {slot + 1:00}");
                host.transform.SetParent(transform, false);
                host.SetActive(false);
                _projectiles[slot] = host.transform;
            }
        }

        internal void ConfigureAuditPool(TemporalDirector director, int capacity)
        {
            _automatic = false;
            _combatDirector = director;
            _projectiles = new Transform[capacity];
            for (int i = 0; i < capacity; i++)
            {
                var slot = new GameObject("Audit pearl " + i);
                slot.transform.SetParent(transform, false);
                slot.SetActive(false);
                _projectiles[i] = slot.transform;
            }
        }

        internal bool TryLaunchAudit(Vector3 origin, Vector3 direction, float speed, byte ink, Transform owner) =>
            TryLaunch(new Projectile { Position = origin, Direction = direction, Speed = speed, Remaining = 3.65f,
                Range = speed * 3.65f, Radius = .14f, Damage = 6, Owner = owner, Layers = _impactLayers, AuditInk = ink });

        internal int ActiveCount => _activeCount;

        // Shared audiovisual presentation only. Does not spawn a shot, spend
        // ammunition, hit targets, or touch weapon modifiers and kill credit.
        internal void ShowRestructuringBurst(Vector3 point, Vector3 up, float radius = ArcProfile.FuseRadius)
        {
            if (_arcSignals == null) return;
            _arcSignals.Show(ArcWorldSignals.Effect.Fuse, point, point, up, radius);
            _combatDirector.PublishArcCue(ArcCue.RestructuringBurst, point);
        }

        internal override void Initialize(int capacity)
        {
            var slots = _projectiles.Length;
            if (_visuals == null)
            {
                _flightAssets = new ProjectileFlightVisual.Assets();
                if (_playerPool) _flightAssets.WarmCouriers();
                _visuals = new ProjectileFlightVisual[slots];
                for (var slot = 0; slot < slots; slot++)
                {
                    _visuals[slot] = new ProjectileFlightVisual(_projectiles[slot], _flightAssets, _playerPool);
                }
            }

            if (_playerPool)
            {
                if (_arcSignals == null) _arcSignals = new ArcWorldSignals(transform, _flightAssets.Tracer, capacity);
                else _arcSignals.ResetHistory(capacity);
                if (_surfaceEffects == null) _surfaceEffects = new BallisticSurfaceEffects(transform, _flightAssets.Tracer, capacity);
                else _surfaceEffects.RebuildHistory(capacity);
            }

            _live = new Projectile[slots];
            _history = new Projectile[capacity * slots];
            _splitQueue = new int[slots];
            _emitterHistory = new EmitterFrame[capacity];
            ResetState();
        }

        internal override void ReleaseHistory()
        {
            _history = null;
            _emitterHistory = null;
            _arcSignals?.ReleaseHistory();
            _surfaceEffects?.ReleaseHistory();
        }

        private void OnDestroy()
        {
            _arcSignals?.Dispose();
            _surfaceEffects?.Dispose();
            _flightAssets?.Dispose();
        }

        internal void ClearProjectiles(bool releaseRecordedOwners = true)
        {
            ResetState();
            if (releaseRecordedOwners) _surfaceEffects?.Reset(true);
            if (releaseRecordedOwners)
            {
                Array.Clear(_history, 0, _history.Length);
            }
        }

        internal override void ResetState()
        {
            _arcSignals?.Reset();
            _surfaceEffects?.Reset(false);
            _untilEmission = _interval;
            _generation = 0;
            _activeCount = 0;
            _legendaryCustody = default;
            for (var slot = 0; slot < _live.Length; slot++)
            {
                _live[slot] = default;
                Apply(slot);
            }
        }

        // Legacy bolts retain their old independent combat clock. ARC ordnance uses the
        // actual world clock; the Director only calls this pass from a forward world tick.
        internal override void Simulate(float step) => SimulateFlight(step, false);

        internal void SimulateArc(float step)
        {
            _arcSignals?.Advance(step);
            _surfaceEffects?.Advance(step);
            _legendaryCustody.Tick(step);
            SimulateFlight(step, true);
        }

        private void SimulateFlight(float step, bool arcOnly)
        {
            var pendingSplits = 0;
            for (var slot = 0; slot < _live.Length; slot++)
            {
                ref var projectile = ref _live[slot];
                var arc = projectile.Ballistics.Arc;
                if (!projectile.Active || (arc != ArcKind.None) != arcOnly)
                    continue;
                var flightStep = step;
                if (projectile.WarrantFreezeRemaining > 0f)
                {
                    flightStep = ConsumeWarrantFreeze(ref projectile, step);
                    if (flightStep <= 0f) continue;
                }

                // A queued echo occupies its own ordinary pool slot. There is no separate spawn
                // after rewind, no delayed job, and no path stretching from the current shooter.
                if (projectile.ArcDelay > 0f)
                {
                    projectile.ArcDelay = Mathf.Max(0f, projectile.ArcDelay - flightStep);
                    if (projectile.ArcDelay > .00001f) continue;
                    projectile.ArcDelay = 0f;
                    if (!ArcOriginClear(projectile.Position, projectile.Radius, projectile.Layers, projectile.Owner))
                    {
                        projectile.Hit = true;
                        _activeCount--;
                        Apply(slot);
                        continue;
                    }
                    AssignBodyLock(ref projectile); // Historical echo acquires only when this physical bolt exists.
                    _arcSignals.Show(ArcWorldSignals.Effect.Echo, projectile.Position, projectile.Position, projectile.Direction);
                    _combatDirector.PublishArcCue(ArcCue.OvertimeEcho, projectile.Position);
                    if(projectile.Ballistics.Signature == WeaponSignature.Carryover)
                        LegendarySkinRig.Witness(projectile.LegendaryWeaponInstanceId, WeaponSignature.Carryover);
                    Apply(slot, true);
                    continue;
                }

                var direction = projectile.Direction;
                var blastSpent = projectile.BlastSpent;
                var magneticBend = projectile.MagneticBend;
                var payloadArmed = projectile.PayloadArmed;
                if (projectile.Ballistics.Acceleration > 0f)
                {
                    projectile.Speed = Mathf.Min(projectile.InitialSpeed * 2.35f, projectile.Speed + projectile.InitialSpeed * projectile.Ballistics.Acceleration * flightStep);
                }

                // Only world ticks reach this branch. Direction and speed live in the captured
                // projectile: resuming from a rewind continues the same arc without a second clock.
                var dt = Mathf.Min(flightStep, projectile.Remaining);
                if ((arc == ArcKind.Fuse || projectile.GuardWeapon == WeaponId.Restructuring) && !projectile.Settled)
                {
                    var velocity = projectile.Direction * projectile.Speed + Physics.gravity * (ArcProfile.FuseGravityScale * dt);
                    projectile.Speed = velocity.magnitude;
                    if (projectile.Speed > .00001f)
                    {
                        var heading = velocity / projectile.Speed;
                        projectile.ArcUp = ArcProfile.ReframeUp(projectile.ArcUp, projectile.Direction, heading);
                        projectile.Direction = heading;
                    }
                }

                var distance = projectile.Settled ? 0f : Mathf.Min(projectile.Range, projectile.Speed * dt);
                var split = projectile.Split ? 0f : projectile.Ballistics.SplitDistance;
                if (split > projectile.Travelled)
                {
                    distance = Mathf.Min(distance, split - projectile.Travelled);
                }
                if (_combatDirector != null)
                {
                    if (projectile.Lock.Valid && distance > 0f && projectile.SegmentDistance < projectile.Lock.Start + projectile.Lock.Span)
                        AdvanceBodyLock(ref projectile,distance);
                    else if (projectile.ArcRoundAxis.sqrMagnitude > .5f && distance > 0f &&
                        projectile.SegmentDistance < ArcRoundBowEnd &&
                        projectile.SegmentDistance + distance > ArcRoundBowStart)
                        AdvanceArcRound(ref projectile, distance);
                    else
                        AdvanceProjectile(ref projectile, distance);
                }
                else
                {
                    Travel(ref projectile, distance);
                }

                projectile.Remaining = Mathf.Max(0f, projectile.Remaining - flightStep);
                if (arc == ArcKind.Fuse && !projectile.FuseSide && !projectile.Hit)
                {
                    if (projectile.Remaining <= .00001f || projectile.Range <= 0f)
                    {
                        projectile.Remaining = 0f;
                        Detonate(ref projectile);
                    }
                }
                if (projectile.GuardWeapon == WeaponId.Restructuring && !projectile.Hit && !projectile.Active)
                    BurstEnforcerCharge(projectile, projectile.Position, false);
                if (!projectile.Active)
                {
                    _activeCount--;
                }

                if (projectile.Active && split > 0f && projectile.Travelled + 0.0001f >= split)
                {
                    _splitQueue[pendingSplits++] = slot;
                }

                Apply(slot, projectile.BlastSpent != blastSpent || projectile.PayloadArmed != payloadArmed || projectile.MagneticBend != magneticBend, projectile.Direction != direction);
            }

            for (var index = 0; index < pendingSplits; index++)
            {
                Split(_splitQueue[index]);
            }

            if (arcOnly || !_automatic)
                return;

            _untilEmission -= step;
            if (_untilEmission <= 0.000001f)
            {
                _untilEmission += _interval;
                TryLaunch(transform.position, transform.forward, _speed, _lifetime, _radius, _damage, false, transform);
            }
        }

        internal bool TryLaunch(Vector3 origin, Vector3 direction, float speed, float lifetime, float radius, int damage, bool drone, Transform owner = null)
        {
            var layers = _automatic ? Physics.DefaultRaycastLayers : _impactLayers.value;
            return TryLaunch(new Projectile
            {
                Position = origin,
                Direction = direction.normalized,
                Speed = speed,
                Remaining = lifetime,
                Range = speed * lifetime,
                Radius = radius,
                Damage = damage,
                Drone = drone,
                Owner = owner,
                Layers = layers
            });
        }

        internal bool TryLaunchOverstamp(Vector3 origin, Vector3 direction, float range, float radius, int damage, Transform owner)
        {
            return TryLaunch(new Projectile
            {
                Position = origin, Direction = direction, Speed = SecurityEnemy.OverstampSpeed,
                Remaining = range / SecurityEnemy.OverstampSpeed, Range = range,
                Radius = radius, Damage = damage, Owner = owner, Layers = _impactLayers,
                Overstamp = true
            });
        }

        internal void ClearOwner(Transform owner)
        {
            for (var index = 0; index < _live.Length; index++)
            {
                if (!_live[index].Active || _live[index].Owner != owner) continue;
                _live[index] = default;
                _activeCount--;
                Apply(index);
            }
        }

        internal bool TryLaunchExecutor(Vector3 origin, Vector3 direction, float speed, float lifetime, float radius, int damage, Transform owner, bool lance)
        {
            return TryLaunch(new Projectile
            {
                Position = origin, Direction = direction.normalized, Speed = speed, Remaining = lifetime,
                Range = speed * lifetime, Radius = radius, Damage = damage, Owner = owner,
                Layers = _impactLayers.value, Executor = true, ExecutorLance = lance
            });
        }

        internal bool TryLaunchGuard(Ray muzzle, float speed, float lifetime, float radius, float damage, WeaponDefinition weapon, Transform owner)
        {
            var tuning = weapon.Tuning;
            if (PoolCapacity - ActiveCount < tuning.Pellets)
            {
                return false;
            }

            var frame = Quaternion.LookRotation(muzzle.direction);
            var projectile = new Projectile
            {
                Position = muzzle.origin,
                Speed = speed,
                Remaining = lifetime,
                Range = speed * lifetime,
                Radius = radius,
                Damage = damage,
                Owner = owner,
                Layers = _impactLayers,
                GuardWeapon = weapon.Id
            };
            var pellet = 0;
            for (var slot = 0; slot < _live.Length && pellet < tuning.Pellets; slot++)
            {
                if (_live[slot].Active)
                {
                    continue;
                }

                projectile.Direction = PelletDirection(frame, pellet++, tuning.Pellets, tuning.Spread);
                LaunchAt(slot, projectile);
            }

            return true;
        }

        internal bool TryLaunchPlayer(Ray aim, Vector3 aimUp, Vector3 muzzleOffset, float speed, float lifetime, float range, float radius, int damage, int layers, bool charged = false, bool hypervelocity = false)
        {
            return TryLaunchVolley(aim, aimUp, muzzleOffset, speed, lifetime, range, radius, damage, layers, charged, hypervelocity, default, 1, 0f, 0f, 0f);
        }

        internal bool TraceHeldGlyph(in Ray aim, float radius, float range, int layers, out Vector3 end)
        {
            end = aim.GetPoint(range);
            if (_combatDirector == null || _combatDirector.PlayerCapsule == null) return false;
            var owner = _combatDirector.PlayerCapsule.transform;
            if (FindOverlap(aim.origin, radius, layers, owner, out _, out var contact, out var overlapFull))
            {
                end = contact;
                return true;
            }
            if (overlapFull) return false;
            if (!FindHit(aim.origin, radius, aim.direction, range, layers, owner, out var hit, out _)) return false;
            end = hit.point;
            return true;
        }

        internal bool TryLaunchVolley(Ray aim, Vector3 aimUp, Vector3 muzzleOffset, float speed, float lifetime, float range, float radius, float damage, int layers, bool charged, bool hypervelocity, in ProjectileBallistics ballistics, int pellets, float spread, float twinDamage, float twinOffset, float fanSpread = 0f, Vector3? visualMuzzle = null, WeaponModTier fanTier = WeaponModTier.I)
        {
            // Single entry point: retain the percentage for pellets, echo, split,
            // shields/banks and damage-derived statuses, even when no target is found.
            if (_playerPool && ballistics.MagneticGuidance > 0f) damage *= SmartAmmoDamage;
            var twinCount = twinDamage > 0f ? 1 : 0;
            var regularCount = pellets + twinCount + (fanSpread > 0f ? 2 : 0);
            var arc = ArcProfile.Read(ballistics.Weapon);
            var count = regularCount + (arc.Kind == ArcKind.Echo ? 1 : 0);
            if (PoolCapacity - ActiveCount < count || arc.Kind != ArcKind.None && CountArc(arc.Kind) + count > arc.ActiveLimit)
            {
                return false;
            }

            Physics.SyncTransforms();
            var owner = _combatDirector.PlayerCapsule.transform;
            // Keep collision on the aim line. A blocked launch remains at the eye
            // and resolves on the first swept physics step.
            var origin = aim.origin;
            var zones = _playerPool && !ballistics.Melee && arc.Kind != ArcKind.Fuse;
            if (!FindOverlap(origin, radius, layers, owner, out _, out _, out var overlapFull, zones: zones) && !overlapFull &&
                !FindHit(origin, radius, aim.direction, ReticleStartAdvance, layers, owner, out _, out var castFull, zones: zones) && !castFull)
            {
                origin = aim.GetPoint(ReticleStartAdvance);
            }

            var pattern = Quaternion.LookRotation(aim.direction, aimUp);
            var muzzle = visualMuzzle ?? (muzzleOffset != Vector3.zero ? aim.origin + pattern * muzzleOffset : origin);
            var projectile = new Projectile
            {
                Position = origin,
                Speed = speed,
                InitialSpeed = speed,
                Remaining = arc.Kind == ArcKind.Fuse ? ArcProfile.FuseDuration : lifetime,
                Range = range,
                Radius = radius,
                ArcUp = arc.Kind == ArcKind.None ? default : ArcProfile.SafeUp(aim.direction, aimUp),
                Owner = owner,
                Layers = layers,
                VisualMuzzleOffset = muzzle - origin,
                Charged = charged,
                Hypervelocity = hypervelocity,
                Ballistics = ballistics,
                LegendaryWeaponInstanceId = ballistics.SignatureInstanceId,
                Retention = 1f,
                Penetrations = ballistics.PenetrationsFor(false),
                Ricochets = ballistics.RicochetLimit,
                PerkRicochets = ballistics.PerkRicochets
            };

            var next = 0;
            for (var slot = 0; slot < _live.Length && next < count; slot++)
            {
                if (_live[slot].Active)
                {
                    continue;
                }

                if (next == regularCount)
                {
                    var history = _combatDirector.ReadArcPose(ArcProfile.LookbackTicks);
                    projectile.Position = history.Aim.origin;
                    projectile.Direction = history.Aim.direction;
                    projectile.ArcUp = ArcProfile.SafeUp(projectile.Direction, history.Up);
                    projectile.Damage = damage * ArcProfile.EchoSecondary;
                    projectile.ArcDelay = EchoLaunchDelay(ballistics.Signature);
                    projectile.IsEcho = true;
                    projectile.PelletLane = default;
                    projectile.ArcRoundAxis = default;
                    projectile.PayloadArmed = false;
                    projectile.ChillArmed = false;
                    projectile.MagneticBend = 0f;
                    projectile.Lock = default;
                    projectile.Penetrations = ballistics.PenetrationsFor(false, allowPerk: false);
                    projectile.Ricochets = ballistics.RicochetLimit - ballistics.PerkRicochets;
                    projectile.PerkRicochets = 0;
                    projectile.CornerOfficeSpent = projectile.Split = projectile.BlastSpent = true;
                    projectile.CommandSpent = true;
                    projectile.VisualMuzzleOffset = Vector3.zero;
                    projectile.VisualJoinDistance = 0f;
                    LaunchAt(slot, projectile);
                    next++;
                    _combatDirector.PublishArcCue(ArcCue.OvertimeArmed, projectile.Position);
                    continue;
                }

                var main = next == 0;
                projectile.LegendaryWeaponInstanceId = main ? ballistics.SignatureInstanceId : 0;
                // Native shotgun pellets retain their existing perk behavior; fan,
                // twin, delayed echo and split branches never duplicate that spend.
                var authored = next < pellets;
                projectile.PayloadArmed = main && ballistics.Payload is not (WeaponPayload.None or WeaponPayload.Cryo);
                projectile.ChillArmed = main && ballistics.ChillSeconds > 0f;
                projectile.MagneticBend = 0f;
                projectile.Penetrations = ballistics.PenetrationsFor(projectile.PayloadArmed, authored);
                projectile.Ricochets = ballistics.RicochetLimit - (authored ? 0 : ballistics.PerkRicochets);
                projectile.PerkRicochets = authored ? ballistics.PerkRicochets : 0;
                projectile.CornerOfficeSpent = projectile.BlastSpent = !main;
                projectile.Split = !main && !(authored && ballistics.Signature == WeaponSignature.FloorManager);
                projectile.CommandSpent = !main;
                projectile.FusePassed = false;
                projectile.FuseSide = arc.Kind == ArcKind.Fuse && !main;
                if(projectile.FuseSide)
                {
                    projectile.Penetrations=projectile.Ricochets=projectile.PerkRicochets=0;
                    projectile.Radius=radius*.58f;
                    projectile.Remaining=Mathf.Min(lifetime,ArcProfile.FuseDuration*.69f);
                }
                if (next < pellets)
                {
                    projectile.Direction = ballistics.Signature == WeaponSignature.FloorManager
                        ? FloorManagerDirection(pattern, next, spread, ballistics.SignatureAimed)
                        : PelletDirection(pattern, next, pellets, spread);
                    projectile.Damage = arc.Kind == ArcKind.Echo ? damage * ArcProfile.EchoPrimary : arc.Kind==ArcKind.Fuse && fanSpread > 0f ? damage*.62f : damage;
                }
                else
                {
                    var duplicate = next == pellets && twinCount > 0;
                    var yaw = duplicate ? twinOffset : next == regularCount - 1 ? fanSpread : -fanSpread;
                    projectile.Direction = pattern * (Quaternion.Euler(duplicate ? -twinOffset * 0.5f : 0f, yaw, 0f) * Vector3.forward);
                    projectile.Damage = damage * (projectile.FuseSide ? WeaponModTiers.FanSideDamage(fanTier,true)
                        : duplicate ? twinDamage : WeaponModTiers.FanSideDamage(fanTier,false));
                }

                projectile.PelletSpread = authored && pellets > 1 && ballistics.MagneticGuidance > 0f ? Mathf.Sin(spread * Mathf.Deg2Rad) : 0f;
                projectile.PelletLane = projectile.PelletSpread > .0001f
                    ? Vector3.ClampMagnitude(Vector3.ProjectOnPlane(projectile.Direction, aim.direction) /
                        projectile.PelletSpread, 1f) : default;
                if (arc.Kind != ArcKind.None) projectile.ArcUp = ArcProfile.SafeUp(projectile.Direction, aimUp);
                // Only the authored round starts an Arc payload. If it later forks, the branches share that charge.
                projectile.ArcRoundAxis = main && projectile.PayloadArmed && ballistics.Payload == WeaponPayload.Arc
                    ? Vector3.ProjectOnPlane(aimUp, projectile.Direction).normalized : default;
                AssignBodyLock(ref projectile);

                if (projectile.VisualMuzzleOffset != Vector3.zero)
                {
                    // Finish the visual transition before the first nearby impact on the simulated path.
                    var depth = Vector3.Dot(projectile.VisualMuzzleOffset, projectile.Direction);
                    var joinDistance = Mathf.Min(projectile.Range, Mathf.Max(2f, depth * 2f + 0.35f));
                    if (FindImpact(projectile, joinDistance, layers, out _, out _, out _, out var hitDistance))
                    {
                        joinDistance = hitDistance;
                    }

                    projectile.VisualJoinDistance = Mathf.Max(ReticleStartAdvance, joinDistance);
                }

                LaunchAt(slot, projectile);
                next++;
            }

            return true;
        }

        private int CountArc(ArcKind kind)
        {
            var count = 0;
            foreach (ref readonly var shot in _live.AsSpan())
                if (shot.Active && shot.Ballistics.Arc == kind) count++;
            return count;
        }

        internal void LaunchKnifeWave(Ray aim, float range, float damage, in RoomTargetMask excluded, bool piercing = false)
        {
            var owner = _combatDirector.PlayerCapsule.transform;
            TryLaunch(new Projectile
            {
                Position = aim.origin,
                Direction = aim.direction,
                Speed = 27f,
                InitialSpeed = 27f,
                Remaining = range / 27f + 0.01f,
                Range = range,
                Radius = 0.23f,
                Damage = damage,
                Owner = owner,
                Layers = Physics.DefaultRaycastLayers,
                RoomExclusions = excluded,
                PiercingKnifeWave = piercing,
                ArcUp = piercing ? _combatDirector.ControlledPlayer.AimUp : default,
                Ballistics = new ProjectileBallistics(WeaponId.Directive, 1, 0, 0f, 0f, 0f, 0f, 0f, 0f, melee: true),
                Retention = 1f
            });
        }

        internal void Explode(Vector3 center, float radius, float damage, Transform owner, bool melee, ICombatDamageable excluded = null, ProjectileTargets targets = default, Collider directEnvironment = null)
        {
            _combatDirector.PublishImpact(new ProjectileImpact(center, Vector3.up, default, false, false, true, melee: melee, explosion: true));
            foreach (var actor in _combatDirector.WorldActors)
            {
                var body = actor switch
                {
                    SecurityEnemy enemy when enemy.Health.Alive && enemy.EncounterReady => enemy.Body,
                    ExecutorBossController boss when boss.Health.Alive && boss.State.Started => boss.BlastHitbox(center),
                    AuditorEncounter auditor when auditor.Health.Alive => NearestBlastSurface(auditor, center),
                    _ => null
                };
                if (body == null || actor is MeridianFracture || actor is not ICombatDamageable target || ReferenceEquals(target, excluded) || (actor is ExecutorBossController && targets.Contains(target.RewardId)))
                {
                    continue;
                }

                var sample = actor is ExecutorBossController ? body.ClosestPoint(center) : body.bounds.center;
                var delta = sample - center;
                var distance = delta.magnitude;
                if (distance > radius || distance < 0.0001f)
                {
                    continue;
                }

                var blocked = FindHit(center, 0f, delta / distance, distance, Physics.DefaultRaycastLayers, owner, out var hit, out var full);
                if (full || (blocked && (hit.collider.TryGetComponent<CombatShield>(out _) || !ReferenceEquals(hit.collider.GetComponentInParent<ICombatDamageable>(), target))))
                {
                    continue;
                }

                var amount = damage * Mathf.Lerp(1f, 0.35f, distance / radius);
                var result = _combatDirector.DamageTarget(target, actor is ExecutorBossController && blocked ? hit.collider : body, amount, out var weak, melee, sample, new Color(1f, 0.52f, 0.19f));
                if (result.Amount > 0 || result.Absorbed)
                {
                    _combatDirector.PublishImpact(new ProjectileImpact(sample, -delta.normalized, result, weak, result.Absorbed, true, melee: melee, executorContact: target is ExecutorBossController));
                }
            }
            TemporalDestructionRoom.Blast(_combatDirector, center, radius, damage, owner, directEnvironment);
        }

        private void Split(int slot)
        {
            ref var parent = ref _live[slot];
            parent.Split = true;
            var arc = ArcProfile.Read(parent.Ballistics.Weapon);
            if (PoolCapacity - ActiveCount < 2 || arc.Kind != ArcKind.None && CountArc(arc.Kind) + 2 > arc.ActiveLimit)
            {
                return;
            }

            parent.SplitFamily = parent.Generation;
            if (parent.Ballistics.Signature == WeaponSignature.FloorManager)
            {
                SplitFloorManager(slot, ref parent);
                return;
            }

            var fuse=arc.Kind==ArcKind.Fuse;
            var fullDamage=parent.Damage;
            parent.Damage *= fuse?.64f:.55f;
            parent.Radius *= fuse?1f:.72f;
            var tangent = (parent.Direction+parent.Lock.Slope(parent.SegmentDistance)).normalized;
            var frame = Quaternion.LookRotation(parent.Lock.Valid ? tangent : parent.Direction);
            var child = parent;
            var tier = parent.Ballistics.SplitTier;
            child.Damage *= WeaponModTiers.SplitStrength(tier);
            if(fuse)
            {
                child.FuseSide=true;
                child.FusePassed=false;
                child.Damage=fullDamage*.18f*WeaponModTiers.SplitStrength(tier);
                child.Radius=parent.Radius*.58f;
                child.Remaining=Mathf.Min(child.Remaining,ArcProfile.FuseDuration*.62f);
            }
            var angle = WeaponModTiers.SplitAngle(tier);
            LaunchSplitChild(child, frame * (Quaternion.Euler(0f, -angle, 0f) * Vector3.forward));
            LaunchSplitChild(child, frame * (Quaternion.Euler(0f, angle, 0f) * Vector3.forward));
            Apply(slot, true);
        }

        private void LaunchSplitChild(Projectile child, Vector3 direction)
        {
            var profile = child.Ballistics;
            // Keep unspent weapon contacts, not extra passes/banks bought with player perks.
            var weaponBanks = child.Ricochets - child.PerkRicochets;
            if (child.FuseSide)
                weaponBanks = Mathf.Min(weaponBanks, Mathf.Max(0, profile.RicochetLimit - profile.PerkRicochets - ArcProfile.FuseBounces));
            child.PerkRicochets = Mathf.Max(0, child.PerkRicochets - (profile.PerkRicochets - profile.WeaponSurfaceRicochets));
            child.Ricochets = weaponBanks + child.PerkRicochets;
            var phase = profile.Payload == WeaponPayload.Phase;
            var weaponPasses = profile.PenetrationsFor(phase, allowPerk: false);
            var perkPasses = profile.PenetrationsFor(phase) - weaponPasses;
            var circuitPass = profile.CornerOffice && child.CornerOfficeSpent &&
                (profile.Signature != WeaponSignature.FloorManager || child.LegendaryWeaponInstanceId != 0) ? 1 : 0;
            child.Penetrations = Mathf.Clamp(child.Penetrations - perkPasses - circuitPass, 0, weaponPasses);

            // A contact fuse folds its Explosive Core into the parent detonation, never into satellite blasts.
            if (child.FuseSide) child.BlastSpent = true;
            child.ChillArmed = profile.ChillSeconds > 0f;
            child.LegendaryBankPending = false;
            child.CornerOfficeSpent = true;
            if (!(profile.Arc == ArcKind.Command && profile.Payload == WeaponPayload.Arc && child.PayloadArmed))
                child.CommandSpent = true;
            child.LegendaryWeaponInstanceId = 0;
            child.VisualJoinDistance = child.SegmentDistance = child.MagneticBend = 0f;
            child.VisualMuzzleOffset = default;
            child.ArcRoundAxis = Vector3.ProjectOnPlane(child.ArcRoundAxis, direction).normalized;
            child.Direction = direction;
            AssignBodyLock(ref child);
            TryLaunch(child);
        }

        private void SpendContactCharge(ref Projectile shot, bool blast = false, bool extendedRelay = false)
        {
            if (blast) shot.BlastSpent = true;
            else shot.PayloadArmed = false;
            if (shot.SplitFamily == 0) return;
            // The first valid contact pays for the family; no reference to a reusable pool slot or a separate rewind ledger.
            for (var i = 0; i < _live.Length; i++)
            {
                ref var sibling = ref _live[i];
                if (!sibling.Active || sibling.SplitFamily != shot.SplitFamily || sibling.Generation == shot.Generation) continue;
                if (blast) sibling.BlastSpent = true;
                else sibling.PayloadArmed = false;
                if (extendedRelay) sibling.CommandSpent = true;
                Apply(i, true);
            }
        }

        private Vector3 PelletDirection(Quaternion frame, int index, int count, float spread)
        {
            if (index == 0 || spread <= 0f)
            {
                return frame * Vector3.forward;
            }

            var radius = Mathf.Sqrt((float)index / (count - 1)) * Mathf.Tan(spread * Mathf.Deg2Rad);
            var angle = index * GoldenAngle;
            return frame * new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 1f).normalized;
        }

        private bool TryLaunch(Projectile projectile)
        {
            for (var slot = 0; slot < _live.Length; slot++)
            {
                if (_live[slot].Active)
                {
                    continue;
                }

                LaunchAt(slot, projectile);
                return true;
            }

            return false;
        }

        private void LaunchAt(int slot, Projectile projectile)
        {
            projectile.SegmentDistance = 0f;
            projectile.Generation = ++_generation;
            _live[slot] = projectile;
            _activeCount++;
            Apply(slot, true);
        }

        internal static float ArcRoundBow(float distance)
        {
            var u = Mathf.Clamp01((distance - ArcRoundBowStart) / (ArcRoundBowEnd - ArcRoundBowStart));
            var shoulder = u * (1f - u);
            return ArcRoundBowRise * 16f * shoulder * shoulder;
        }

        internal static float ArcRoundBowSlope(float distance)
        {
            var u = Mathf.Clamp01((distance - ArcRoundBowStart) / (ArcRoundBowEnd - ArcRoundBowStart));
            return ArcRoundBowRise * 32f / (ArcRoundBowEnd - ArcRoundBowStart) * u * (1f - u) * (1f - 2f * u);
        }

        private void AdvanceArcRound(ref Projectile projectile, float distance)
        {
            var direction = projectile.Direction;
            var entrySpeed = projectile.Speed;
            var slices = Mathf.Clamp(Mathf.CeilToInt(distance / .75f), 1, 4);
            var step = distance / slices;
            var collisions = MaxCollisionIterations;
            var unspent = distance;
            for (var i = 0; i < slices + 2 && unspent > .000001f &&
                 projectile.Active && !projectile.Settled && collisions > 0; i++)
            {
                if (projectile.ArcRoundAxis.sqrMagnitude < .5f)
                {
                    // A real bank terminates the first leg. Its remaining budget and direction
                    // are those already produced by the native collision handler.
                    if (entrySpeed > 0f && projectile.Speed < entrySpeed) unspent *= projectile.Speed / entrySpeed;
                    AdvanceProjectile(ref projectile, Mathf.Min(projectile.Range, unspent), 1f, ref collisions);
                    return;
                }
                var from = projectile.SegmentDistance;
                var span = Mathf.Min(projectile.Range, Mathf.Min(unspent, step));
                // End a cast exactly at entry / exit of the bow. At high speed a swept chord
                // reaching beyond .72 m must not pull the first section away from its old line.
                if (from + .000001f < ArcRoundBowStart && from + span > ArcRoundBowStart)
                    span = ArcRoundBowStart - from;
                else if (from + .000001f < ArcRoundBowEnd && from + span > ArcRoundBowEnd)
                    span = ArcRoundBowEnd - from;
                unspent -= span;
                var bend = ArcRoundBow(from + span) - ArcRoundBow(from);
                if (Mathf.Abs(bend) <= .0000001f)
                {
                    AdvanceProjectile(ref projectile, span, 1f, ref collisions);
                    continue;
                }
                var delta = direction * span + projectile.ArcRoundAxis * bend;
                var length = delta.magnitude;
                if (length <= .00001f) break;
                projectile.Direction = delta / length;
                AdvanceProjectile(ref projectile, length, span / length, ref collisions);
                // Direction remains the existing authoritative launch/ballistic axis for
                // the next tick. Collision already saw the true incoming chord.
                if (projectile.ArcRoundAxis.sqrMagnitude > .5f)
                    projectile.Direction = direction;
            }
        }

        private void AdvanceProjectile(ref Projectile projectile, float distance)
        {
            var collisions = MaxCollisionIterations;
            AdvanceProjectile(ref projectile, distance, 1f, ref collisions);
        }

        private void AdvanceProjectile(ref Projectile projectile, float distance, float axialScale, ref int collisions)
        {
            var layers = projectile.Layers;
            var capsule = _combatDirector.PlayerCapsule;
            if (!_playerPool && _combatDirector.CanDamagePlayer)
            {
                layers |= 1 << capsule.gameObject.layer;
            }

            while (collisions > 0 && distance > 0f)
            {
                if (!FindImpact(projectile, distance, layers, out var collider, out var point, out var normal, out var travelled))
                {
                    Travel(ref projectile, distance, axialScale);
                    return;
                }

                collisions--;
                Travel(ref projectile, travelled, axialScale);
                distance -= travelled;
                var beforeSpeed = projectile.Speed;
                var beforeBanks = projectile.Ricochets;
                if (!ResolveImpact(ref projectile, capsule, collider, point, normal))
                {
                    projectile.Hit = true;
                    return;
                }

                if (projectile.Range <= 0f || projectile.Settled)
                    return;

                if (beforeBanks != projectile.Ricochets && projectile.Ballistics.MagneticGuidance > 0f)
                {
                    // ResolveImpact has now installed the reflected direction, exclusions,
                    // retention and fuse speed. Reacquire once, without re-launching.
                    AssignBodyLock(ref projectile,(projectile.Position-point).normalized);
                    if (projectile.Lock.Valid)
                    {
                        var budget = distance * axialScale * projectile.Speed / beforeSpeed;
                        AdvanceBodyLock(ref projectile, Mathf.Min(budget, projectile.Range), ref collisions);
                        return;
                    }
                }

                // A fuse bounce changes its remaining motion budget for this same
                // fixed step. A disk keeps its speed while retention affects only damage.
                if (axialScale != 1f && projectile.ArcRoundAxis.sqrMagnitude < .5f && !projectile.Lock.Valid)
                {
                    distance *= axialScale;
                    axialScale = 1f;
                }
                if (beforeSpeed > 0f && projectile.Speed < beforeSpeed)
                    distance *= projectile.Speed / beforeSpeed;
                distance = Mathf.Min(distance, projectile.Range / axialScale);
            }
        }

        private void Travel(ref Projectile projectile, float distance, float axialScale = 1f)
        {
            projectile.Position += projectile.Direction * distance;
            var budget = distance * axialScale;
            projectile.Range -= budget;
            projectile.Travelled += budget;
            projectile.SegmentDistance += budget;
        }

        private bool FindImpact(in Projectile projectile, float distance, int layers, out Collider collider, out Vector3 point, out Vector3 normal, out float travelled)
        {
            travelled = 0f;
            var zones = _playerPool && !projectile.Ballistics.Melee && !projectile.PiercingKnifeWave &&
                (projectile.Ballistics.Arc != ArcKind.Fuse || projectile.FuseSide);
            if (FindOverlap(projectile.Position, projectile.Radius, layers, projectile.Owner, out collider, out point, out var overlapFull, projectile.Targets, projectile.RoomExclusions, zones) || overlapFull)
            {
                normal = (projectile.Position - point).normalized;
                return true;
            }

            if (FindHit(projectile.Position, projectile.Radius, projectile.Direction, distance, layers, projectile.Owner, out var hit, out var castFull, projectile.Targets, projectile.RoomExclusions, zones) || castFull)
            {
                collider = hit.collider;
                point = hit.point;
                normal = hit.normal;
                travelled = hit.distance;
                return true;
            }

            normal = Vector3.zero;
            return false;
        }

        private bool ResolveImpact(ref Projectile projectile, Collider capsule, Collider collider, Vector3 point, Vector3 normal)
        {
            if (collider == null)
            {
                return false;
            }

            var incoming = projectile.Direction;
            var bowAxis = projectile.ArcRoundAxis;
            var magnetic = projectile.Lock;
            var arrivalCenter = projectile.Position;
            var segment = projectile.SegmentDistance;
            var join = projectile.VisualJoinDistance;
            var arc = projectile.Ballistics.Arc;
            var form = _playerPool ? FlightForm(projectile) : default;
            var payloadInk = FlightInk(projectile);
            var damage = default(DamageResult);
            var weakPoint = false;
            var shielded = false;
            var pierced = false;
            var reflected = false;
            ICombatDamageable directTarget = null;
            if (arc == ArcKind.Fuse && !projectile.FuseSide && _playerPool)
            {
                var fuseContact = collider.GetComponentInParent<ICombatDamageable>();
                var fuseShield = collider.TryGetComponent<CombatShield>(out _);
                if (!fuseShield && projectile.Penetrations>0 && fuseContact is SecurityEnemy {CanPassContactFuse:true} unprotected)
                {
                    // The contact is real, but this charge spends one body pass
                    // instead of exploding. All colliders of this owner now skip.
                    projectile.Penetrations--;
                    projectile.Targets.Add(fuseContact.RewardId);
                    projectile.FusePassed=true;
                    _combatDirector.PublishImpact(new ProjectileImpact(point,normal,default,false,false,true,
                        piercing:true,incoming:incoming,look:form,payloadInk:payloadInk));
                    return true;
                }
                RegisterResidue(projectile, collider, point, normal, incoming, segment, join, form, payloadInk, fuseContact, fuseShield, bowAxis: bowAxis, magnetic:magnetic, arrivalCenter:arrivalCenter);
                return StopOrBankCharge(ref projectile, collider, point, normal);
            }

            if (_playerPool)
            {
                // Only this resolved contact, after the fuse's deferred-contact branch.
                TemporalDestructionRoom.Impact(_combatDirector, collider, point, normal, incoming,
                    projectile.Ballistics.DamageAtDistance(projectile.Damage, projectile.Travelled) * projectile.Retention);
                if (collider.TryGetComponent<CombatShield>(out var shield))
                {
                    shielded = true;
                    shield.Absorb(projectile.Ballistics.DamageAtDistance(projectile.Damage, projectile.Travelled) * projectile.Retention
                        * projectile.Ballistics.ShieldDamageScale, _combatDirector.ReducedMotion);
                }
                else if (collider.GetComponentInParent<ICombatDamageable>() is { } target)
                {
                    var baseline = projectile.Ballistics.DamageAtDistance(projectile.Damage, projectile.Travelled) * projectile.Retention;
                    // On an inherently electric shot Arc owns the next native link, not an independent splash or tax.
                    var extendedRelay = arc == ArcKind.Command && projectile.PayloadArmed && projectile.Ballistics.Payload == WeaponPayload.Arc;
                    var rankedChrono = arc == ArcKind.Chrono && projectile.PayloadArmed &&
                        projectile.Ballistics.Payload == WeaponPayload.Stasis && projectile.Ballistics.PayloadTier != WeaponModTier.I;
                    var amount = projectile.PayloadArmed && !extendedRelay
                        ? baseline * WeaponModCatalog.DirectMultiplier(projectile.Ballistics.Payload) : baseline;
                    directTarget = target;
                    float stockAmount;
                    // Physical outgoing projectiles only. The knife wave, timed
                    // echo and contact fuse branches keep their original doses.
                    if (!projectile.Ballistics.Melee && !projectile.PiercingKnifeWave && !projectile.IsEcho && !projectile.FuseSide)
                    {
                        damage = _combatDirector.DamageBallisticTarget(target, collider, amount, point, incoming,
                            projectile.Ballistics.ShieldDamageScale, out weakPoint, out stockAmount);
                    }
                    else
                    {
                        damage = _combatDirector.DamageTarget(target, collider, amount, out weakPoint,
                            projectile.Ballistics.Melee, point);
                        stockAmount = damage.PreciseAmount;
                    }
                    if (damage.PreciseAmount > 0f && !damage.Absorbed && projectile.Ballistics.ChillSeconds > 0f && projectile.ChillArmed)
                    {
                        if (target is SecurityEnemy enemy)
                        {
                            enemy.ApplyChill(projectile.Ballistics.ChillSeconds);
                        }
                        else if (target is ExecutorBossController boss)
                        {
                            boss.ApplyChill(projectile.Ballistics.ChillSeconds);
                        }
                    }
                    if (damage.PreciseAmount > 0f && !damage.Absorbed && projectile.PayloadArmed)
                    {
                        SpendContactCharge(ref projectile, extendedRelay: extendedRelay && target is SecurityEnemy);
                        if (!extendedRelay && !(arc == ArcKind.Chrono && projectile.Ballistics.Payload == WeaponPayload.Stasis))
                        {
                            var payloadDose = projectile.Ballistics.Payload == WeaponPayload.Arc ? stockAmount : amount;
                            _combatDirector.WeaponModEffects?.Contact(projectile.Ballistics.Payload, projectile.Ballistics.PayloadStrength,
                                target, collider, point, normal, incoming, payloadDose, projectile.Ballistics.PayloadTier);
                        }
                    }

                    if (arc == ArcKind.Chrono && damage.PreciseAmount > 0f && !damage.Absorbed &&
                        _combatDirector.WeaponModEffects is { } ledger)
                    {
                        var warrant = projectile.Ballistics.Signature == WeaponSignature.Warrant && projectile.LegendaryWeaponInstanceId != 0 &&
                            target is SecurityEnemy && !ledger.HasStasisOn(target);
                        ledger.Contact(WeaponPayload.Stasis, rankedChrono ? projectile.Ballistics.PayloadStrength : ArcProfile.ChronoContact,
                            target, collider, point, normal, incoming, damage.PreciseAmount,
                            rankedChrono ? projectile.Ballistics.PayloadTier : WeaponModTier.I);
                        if (warrant && ledger.HasStasisOn(target) && target is SecurityEnemy stopped)
                            ApplyLegendaryWarrant(stopped);
                    }

                    if (arc == ArcKind.Command && !projectile.CommandSpent && damage.PreciseAmount > 0f &&
                        !damage.Absorbed && target is SecurityEnemy commandSource)
                    {
                        projectile.CommandSpent = true;
                        Relay(commandSource, point, incoming, projectile, baseline, extendedRelay);
                    }

                    if (projectile.IsEcho && !projectile.CarryoverSpent && projectile.Ballistics.Signature == WeaponSignature.Carryover &&
                        damage.Killed && !damage.Absorbed && target is SecurityEnemy victim)
                    {
                        projectile.CarryoverSpent = true;
                        TryLegendaryCarryover(projectile, victim, point, incoming);
                    }

                    if (damage.Amount > 0 && !damage.Absorbed && target is not MeridianFracture)
                    {
                        if (projectile.PiercingKnifeWave)
                        {
                            // The short knife wave never pays the same actor twice,
                            // including blade contacts supplied by the swing.
                            projectile.RoomExclusions.Add(target.RewardId);
                            pierced = true;
                        }
                        else if (projectile.Penetrations > 0)
                        {
                            projectile.Targets.Add(target.RewardId);
                            projectile.Penetrations--;
                            projectile.Retention *= projectile.Ballistics.PenetrationRetention;
                            pierced = true;
                        }
                    }
                }
                else if (arc != ArcKind.Disk && CanBank(projectile, collider, normal))
                {
                    Bank(ref projectile, point, normal);
                    reflected = true;
                }

                if (arc == ArcKind.Disk && !pierced && projectile.Ricochets > 0)
                {
                    // A moving body can enter the sweep before the tick. Never send a disk
                    // deeper into it, or let adjacent hitboxes consume all the banks at once.
                    var actorContact = directTarget != null || shielded;
                    if (actorContact && Vector3.Dot(incoming, normal) >= -.0001f)
                        normal = -incoming;
                    // A perk bounce is reserved for a static surface. Unlike the
                    // disk's authored banks it is never spent against an actor.
                    if (actorContact ? projectile.Ricochets > projectile.PerkRicochets : CanBank(projectile, collider, normal))
                    {
                        Bank(ref projectile, point, normal, surface: !actorContact);
                        // Ignore the last body only on the departing leg. A legitimate return
                        // after bouncing off another surface may hit it again.
                        projectile.Targets = default;
                        if (directTarget != null) projectile.Targets.Add(directTarget.RewardId);
                        _arcSignals.Show(ArcWorldSignals.Effect.Bank, point + normal * .045f, point, normal);
                        _combatDirector.PublishArcCue(ArcCue.SeveranceBounce, point);
                        if(projectile.Ballistics.Signature == WeaponSignature.CutTheCorner)
                            LegendarySkinRig.Witness(projectile.LegendaryWeaponInstanceId, WeaponSignature.CutTheCorner);
                        reflected = true;
                    }
                }
            }
            else if (projectile.GuardWeapon == WeaponId.Restructuring)
            {
                BurstEnforcerCharge(projectile, point + normal * .06f, collider == capsule);
                return false;
            }
            else if (collider == capsule)
            {
                _combatDirector.DamagePlayer(Mathf.RoundToInt(projectile.Damage), projectile.Position - projectile.Direction);
            }

            if (normal == Vector3.zero)
            {
                normal = -projectile.Direction;
            }

            if (!shielded && !projectile.BlastSpent && projectile.Ballistics.ExplosionRadius > 0f)
            {
                SpendContactCharge(ref projectile, blast: true);
                Explode(point + normal * 0.045f, projectile.Ballistics.ExplosionRadius, projectile.Damage * projectile.Retention * 0.65f, projectile.Owner, false, directTarget, projectile.Targets, collider);
            }

            if (_playerPool && !projectile.Ballistics.Melee)
                RegisterResidue(projectile, collider, point, normal, incoming, segment, join, form, payloadInk, directTarget, shielded || damage.Absorbed,
                    damage.Amount > 0f && directTarget is SecurityEnemy or MeridianRegistrar or CombatTarget, bowAxis, magnetic, arrivalCenter);
            _combatDirector.PublishImpact(new ProjectileImpact(point, normal, damage, weakPoint, shielded || damage.Absorbed, _playerPool, reflected, (pierced || projectile.Ballistics.TargetLimit > 1) && damage.Amount > 0, melee: projectile.Ballistics.Melee, incoming: incoming, chilled: damage.Amount > 0 && projectile.Ballistics.ChillSeconds > 0f && projectile.ChillArmed, executorContact: damage.Amount > 0 && directTarget is ExecutorBossController, look: FlightForm(projectile),
                payloadInk: damage.Amount > 0 && directTarget is not MeridianFracture ? payloadInk : WeaponPayload.None,
                surface: directTarget == null || directTarget is MeridianFracture ? CombatImpactSurface.At(collider) : ImpactSurface.Unknown,
                surfaceOnly: directTarget is MeridianFracture));
            return pierced || reflected;
        }

        private void BurstEnforcerCharge(in Projectile projectile, Vector3 center, bool direct)
        {
            const float radius = SecurityEnemy.ReturnToSenderRadius;
            _combatDirector.PlayerProjectiles?.ShowRestructuringBurst(center, Vector3.up, radius);
            if (!_combatDirector.CanDamagePlayer || _combatDirector.PlayerCapsule == null) return;
            var target = _combatDirector.PlayerCapsule.ClosestPoint(center);
            if (direct || SecurityEnemy.SenderHasBlastLine(center, target, projectile.Layers))
                _combatDirector.DamagePlayer(Mathf.Max(1, Mathf.RoundToInt(projectile.Damage *
                    (direct ? 1f : Mathf.Lerp(1f, .35f, Vector3.Distance(center, target) / radius)))), center);
        }

        private void RegisterResidue(in Projectile projectile, Collider receiver, Vector3 contact, Vector3 normal, Vector3 incoming,
            float segment, float join, ProjectileFlightVisual.Form form, WeaponPayload payload, ICombatDamageable actor, bool shield, bool actorHit = false,
            Vector3 bowAxis = default, BodyLockCurve magnetic=default, Vector3 arrivalCenter=default)
        {
            var surface = !shield && (actor == null || actor is MeridianFracture);
            var authored = actor is MeridianFracture || receiver.TryGetComponent<ExecutorGravityEnvelope>(out _);
            // Cooked contact planes keep the window grate and EX-01 collision unchanged.
            // Their authored fracture/panel systems own all structural behaviour.
            _surfaceEffects?.Record(receiver, contact, normal, incoming, form, payload,
                surface ? CombatImpactSurface.At(receiver) : ImpactSurface.Unknown, surface, authored,
                // The native falling fuse already renders a different contact form;
                // do not present its parabolic path as a long, flat archived wake.
                segment, projectile.VisualMuzzleOffset, join, actorHit,
                form == ProjectileFlightVisual.Form.ReformCharge ? default : bowAxis, magnetic, arrivalCenter);
        }

        private static bool CanBank(in Projectile projectile, Collider collider, Vector3 normal) =>
            projectile.Ricochets > 0 && collider.attachedRigidbody == null &&
            collider.GetComponentInParent<EncounterGate>() == null && collider.GetComponentInParent<TemporalSlidingDoor>() == null &&
            Vector3.Dot(projectile.Direction, normal) < -.0001f;

        private static void Bank(ref Projectile projectile, Vector3 point, Vector3 normal, bool surface = true)
        {
            var reflected = Vector3.Reflect(projectile.Direction, normal).normalized;
            if (surface) reflected = ApplyLegendaryBank(ref projectile, normal, reflected);
            if (projectile.Ballistics.Arc != ArcKind.None)
                projectile.ArcUp = ArcProfile.ReframeUp(projectile.ArcUp, projectile.Direction, reflected);
            projectile.Direction = reflected;
            projectile.PelletLane = Vector3.Reflect(projectile.PelletLane, normal);
            projectile.ArcRoundAxis = default; // Do not start a second bow on a redirect.
            projectile.Lock = default;
            projectile.Position = point + normal * (projectile.Radius + SurfaceSkin);
            // Spend authored banks first. After that, rank banks are real
            // additional surface contacts and decay independently by 20%.
            if (projectile.PerkRicochets > 0 && projectile.Ricochets == projectile.PerkRicochets)
            {
                projectile.PerkRicochets--;
                projectile.Retention *= ProjectileBallistics.PerkRicochetRetention;
            }
            else if (projectile.Ballistics.Arc == ArcKind.Disk)
            {
                var oldBanks = Mathf.Max(0,projectile.Ballistics.RicochetLimit - projectile.Ballistics.PerkRicochets - (projectile.Ricochets - projectile.PerkRicochets));
                projectile.Retention *= ArcProfile.DiskPower(oldBanks + 1) / ArcProfile.DiskPower(oldBanks);
            }
            else
            {
                projectile.Retention *= projectile.Ballistics.RicochetRetention;
            }
            projectile.Ricochets--;
            // The synergy is sampled at launch and pays once on the first
            // real surface bank. A body rebound, dud, or another bank never
            // earns a pass. Both debt and budget travel with rewind history.
            if (surface && projectile.Ballistics.CornerOffice
                && !projectile.CornerOfficeSpent)
            {
                projectile.CornerOfficeSpent = true;
                projectile.Penetrations++;
            }
            projectile.SegmentDistance = 0f;
            projectile.VisualJoinDistance = 0f;
        }

        private bool StopOrBankCharge(ref Projectile projectile, Collider collider, Vector3 point, Vector3 normal)
        {
            var actor = collider.GetComponentInParent<ICombatDamageable>();
            var shield = collider.GetComponent<CombatShield>();
            if (shield != null || actor is SecurityEnemy or ExecutorBossController or AuditorEncounter or MeridianRegistrar or PracticeSeal or CombatTarget or ShieldGenerator)
            {
                // Contact fuses resolve now, not at a stale position behind an advancing
                // Enforcer 1 second later. Test cover before the shield can shatter.
                var facing = normal.sqrMagnitude > .5f ? normal : -projectile.Direction;
                projectile.Position = point + facing * (projectile.Radius + SurfaceSkin);
                projectile.ArcUp = facing;
                Detonate(ref projectile, shield != null ? actor : null);
                if (shield != null && _combatDirector.CanDamageWorld)
                {
                    shield.Absorb(projectile.Damage, _combatDirector.ReducedMotion);
                    PublishChargeBlock(point, facing, projectile.Direction);
                }
                return false;
            }

            if (!projectile.FusePassed && actor == null && CanBank(projectile, collider, normal))
            {
                Bank(ref projectile, point, normal);
                projectile.Speed *= ArcProfile.FuseBounceDamping;
                _arcSignals.Show(ArcWorldSignals.Effect.ChargeBounce, point + normal * .045f, point, normal);
                _combatDirector.PublishArcCue(ArcCue.RestructuringBounce, point);
                return true;
            }

            // Do not suspend a spent charge on a vertical wall or under a ceiling.
            // A resting charge on the floor can still be rewound before the fuse expires.
            var clearance = normal.sqrMagnitude > .5f ? normal : -projectile.Direction;
            projectile.Position = point + clearance * (projectile.Radius + SurfaceSkin);
            projectile.ArcUp = clearance;
            if (projectile.FusePassed || Vector3.Dot(clearance, Vector3.up) < .6f)
            {
                Detonate(ref projectile);
                return false;
            }
            projectile.Settled = true;
            projectile.Lock = default;
            projectile.SegmentDistance = 0f;
            projectile.VisualJoinDistance = 0f;
            return true;
        }

        private bool ArcOriginClear(Vector3 point, float radius, int layers, Transform owner) =>
            !FindOverlap(point, radius, layers, owner, out _, out _, out var full) && !full;

        private void PublishChargeBlock(Vector3 point, Vector3 normal, Vector3 incoming) =>
            _combatDirector.PublishImpact(new ProjectileImpact(point, normal, default, false, true, true,
                incoming: incoming, look: ProjectileFlightVisual.Form.ReformCharge));

        // The Registrar has several exposed seals. Choose the physically nearest active
        // collider, but still let sight lines decide which surface receives the blast.
        private Collider NearestBlastSurface(TemporalActor actor, Vector3 center)
        {
            _blastSamples.Clear();
            actor.CollectColliders(_blastSamples);
            Collider nearest = null;
            var best = float.PositiveInfinity;
            foreach (var candidate in _blastSamples)
            {
                if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy) continue;
                var squared = (candidate.ClosestPoint(center) - center).sqrMagnitude;
                if (squared >= best) continue;
                best = squared;
                nearest = candidate;
            }
            _blastSamples.Clear();
            return nearest;
        }

        private void Detonate(ref Projectile projectile, ICombatDamageable blocked = null)
        {
            // Spend the live state before emitting anything. A captured spent fuse cannot fire
            // twice; restoring before the timer restores BOTH the charge and the victims.
            projectile.Hit = true;
            var center = projectile.Position;
            if (!_combatDirector.CanDamageWorld || !ArcOriginClear(center, .026f, projectile.Layers, projectile.Owner))
                return;

            var color = ArcProfile.Read(WeaponId.Restructuring).Color;
            ShowRestructuringBurst(center, projectile.ArcUp);
            if(projectile.Ballistics.Signature == WeaponSignature.RemoteApproval)
                LegendarySkinRig.Witness(projectile.LegendaryWeaponInstanceId, WeaponSignature.RemoteApproval);
            // Merge Explosive Core with the real fuse, never emit a second blast.
            float radius = ArcProfile.FuseRadius + projectile.Ballistics.ExplosionRadius;
            var payload = projectile.PayloadArmed ? projectile.Ballistics.Payload : WeaponPayload.None;
            ICombatDamageable best = null;
            Collider bestBody = null;
            Vector3 bestPoint = default;
            float bestDistance = float.PositiveInfinity, bestDamage = 0f;
            bool cryo = projectile.ChillArmed && projectile.Ballistics.ChillSeconds > 0f;
            var paid = new RoomTargetMask();
            foreach (var actor in _combatDirector.WorldActors)
            {
                var body = actor switch
                {
                    SecurityEnemy enemy when enemy.Health.Alive && enemy.EncounterReady => enemy.Body,
                    ExecutorBossController boss when boss.Health.Alive && boss.State.Started => boss.BlastHitbox(center),
                    AuditorEncounter auditor when auditor.Health.Alive => NearestBlastSurface(auditor, center),
                    MeridianRegistrar registrar when registrar.Health.Alive => NearestBlastSurface(registrar, center),
                    CombatTarget dummy when dummy.Health.Alive => NearestBlastSurface(dummy, center),
                    PracticeSeal practice => NearestBlastSurface(practice, center),
                    ShieldGenerator bank when bank.Health.Alive => bank.Body,
                    _ => null
                };
                if (body == null || actor is not ICombatDamageable target ||
                    ReferenceEquals(target, blocked) || paid.Contains(target.RewardId))
                    continue;

                var sample = actor is SecurityEnemy ? body.bounds.center : body.ClosestPoint(center);
                var delta = sample - center;
                var distance = delta.magnitude;
                if (distance > radius || !ArcVisible(center, sample, projectile.Layers, projectile.Owner, target, null, out var first))
                    continue;

                paid.Add(target.RewardId);
                var amount = projectile.Damage * WeaponModCatalog.DirectMultiplier(payload) * Mathf.Lerp(1f, .30f, distance / radius);
                // The frontal guard still covers glancing blast lines past the collider's
                // lip. It does not protect the back or protect a target through a wall.
                if (target is SecurityEnemy guard && guard.BlockFrontalImpact(center, amount, _combatDirector.ReducedMotion))
                {
                    PublishChargeBlock(body.ClosestPoint(center), -delta.normalized, delta.normalized);
                    continue;
                }
                var hitbox = first != null ? first : body;
                var result = _combatDirector.DamageTarget(target, hitbox, amount, out var weak, false, sample, color);
                if ((payload != WeaponPayload.None || cryo) && !result.Absorbed && result.PreciseAmount>0f &&
                    (target is SecurityEnemy or ExecutorBossController) &&
                    (best==null || distance<bestDistance-.0001f || Mathf.Abs(distance-bestDistance)<.0001f && target.RewardId<best.RewardId))
                {
                    best=target; bestBody=hitbox; bestDistance=distance; bestPoint=sample;
                    bestDamage=payload==WeaponPayload.Arc?result.PreciseAmount:amount;
                }
                if (result.Amount > 0 || result.Absorbed)
                    _combatDirector.PublishImpact(new ProjectileImpact(sample, -delta.normalized, result, weak, result.Absorbed, true,
                        executorContact: target is ExecutorBossController, look: ProjectileFlightVisual.Form.ReformCharge));
            }
            TemporalDestructionRoom.Blast(_combatDirector, center, radius, projectile.Damage,
                projectile.Owner, null);
            if(best==null) return;
            if(cryo)
            {
                if(best is SecurityEnemy enemy) enemy.ApplyChill(projectile.Ballistics.ChillSeconds);
                else if(best is ExecutorBossController boss) boss.ApplyChill(projectile.Ballistics.ChillSeconds);
            }
            else if (projectile.PayloadArmed)
            {
                SpendContactCharge(ref projectile);
                _combatDirector.WeaponModEffects?.Contact(payload,projectile.Ballistics.PayloadStrength,
                    best,bestBody,bestPoint,(center-bestPoint).normalized,projectile.Direction,bestDamage,projectile.Ballistics.PayloadTier);
            }
        }

        private void Relay(SecurityEnemy source, Vector3 point, Vector3 incoming, in Projectile projectile, float direct, bool extended)
        {
            var origin = point - incoming * .035f;
            var paid = new RoomTargetMask();
            paid.Add(((ICombatDamageable)source).RewardId);
            var color = ArcProfile.Read(WeaponId.ChainOfCommand).Color;
            var custody = new CustodyChain(source, projectile.LegendaryWeaponInstanceId);
            var recordsCustody = projectile.Ballistics.Signature == WeaponSignature.ChainOfCustody &&
                projectile.LegendaryWeaponInstanceId != 0;
            var range = extended ? ArcProfile.CommandRange + WeaponModTiers.ByRank(projectile.Ballistics.PayloadTier,0f,1f,2f)
                : ArcProfile.CommandRange;
            for (var hop = 0; hop < ArcProfile.CommandLinkBudget(extended); hop++)
            {
                SecurityEnemy closest = null;
                Collider contact = null;
                var destination = Vector3.zero;
                var nearest = range * range;
                var rewardId = int.MaxValue;
                foreach (var actor in _combatDirector.WorldActors)
                {
                    if (actor is not SecurityEnemy candidate || !candidate.Health.Alive || !candidate.EncounterReady || candidate.Body == null)
                        continue;

                    var candidateId = ((ICombatDamageable)candidate).RewardId;
                    if (paid.Contains(candidateId)) continue;
                    var sample = candidate.Body.bounds.center;
                    var squared = (sample - origin).sqrMagnitude;
                    if (squared > nearest || squared == nearest && candidateId >= rewardId
                        || !ArcVisible(origin, sample, projectile.Layers, projectile.Owner, candidate, source, out var first))
                        continue;

                    closest = candidate;
                    contact = first ?? candidate.Body;
                    nearest = squared;
                    rewardId = candidateId;
                    destination = sample;
                }

                if (closest == null) break;
                paid.Add(rewardId);
                var result = _combatDirector.DamageTarget(closest, contact, direct * ArcProfile.CommandRetention(hop),
                    out var weak, false, destination, color);
                if (result.Absorbed)
                {
                    _combatDirector.PublishImpact(new ProjectileImpact(destination, (origin - destination).normalized, result, false, true, true,
                        look: ProjectileFlightVisual.Form.CommandPulse));
                    break;
                }

                if (result.PreciseAmount <= 0f) break;

                _arcSignals.Show(ArcWorldSignals.Effect.Link, origin, destination, projectile.ArcUp);
                if (hop == 0) _combatDirector.PublishArcCue(ArcCue.CommandLink, origin);
                if(hop==0 && projectile.Ballistics.Signature==WeaponSignature.ChainOfCustody)
                    LegendarySkinRig.Witness(projectile.LegendaryWeaponInstanceId, WeaponSignature.ChainOfCustody);
                _combatDirector.PublishImpact(new ProjectileImpact(destination, (origin - destination).normalized, result, weak, false, true,
                    look: ProjectileFlightVisual.Form.CommandPulse));
                if (recordsCustody) custody.Append(closest);
                source = closest;
                origin = destination;
            }
            if (recordsCustody && custody.Linked) _legendaryCustody = custody;
        }

        // Conservatively reject a saturated query, an origin embedded in foreign geometry, or
        // a nearer shield. Only the current relay source is ignored; any other body can shield.
        private bool ArcVisible(Vector3 start, Vector3 end, int layers, Transform owner, ICombatDamageable target,
            ICombatDamageable relaySource, out Collider closest)
        {
            closest = null;
            var delta = end - start;
            var distance = delta.magnitude;
            if (distance < .0001f) return false;

            var overlaps = Physics.OverlapSphereNonAlloc(start, .018f, _overlaps, layers, QueryTriggerInteraction.Ignore);
            if (overlaps == _overlaps.Length) return false;
            for (var i = 0; i < overlaps; i++)
            {
                var overlap = _overlaps[i];
                if (!IsValid(overlap, owner, default, default)) continue;
                var actor = overlap.GetComponentInParent<ICombatDamageable>();
                if (relaySource != null && ReferenceEquals(actor, relaySource)) continue;
                return false;
            }

            var hits = Physics.RaycastNonAlloc(start, delta / distance, _sweepHits, distance + .004f, layers, QueryTriggerInteraction.Ignore);
            if (hits == _sweepHits.Length) return false;
            var nearest = float.PositiveInfinity;
            var blocked = false;
            for (var i = 0; i < hits; i++)
            {
                var hit = _sweepHits[i];
                if (hit.distance > nearest || !IsValid(hit.collider, owner, default, default)) continue;
                var actor = hit.collider.GetComponentInParent<ICombatDamageable>();
                if (relaySource != null && ReferenceEquals(actor, relaySource)) continue;
                var obstruction = !ReferenceEquals(actor, target) || hit.collider.TryGetComponent<CombatShield>(out _);
                if (hit.distance < nearest || obstruction)
                {
                    blocked = obstruction;
                    nearest = hit.distance;
                    closest = hit.collider;
                }
            }

            return !blocked;
        }

        private bool FindHit(Vector3 origin, float radius, Vector3 direction, float distance, int layers, Transform owner, out RaycastHit closest, out bool full, ProjectileTargets targets = default, RoomTargetMask exclusions = default, bool zones = false)
        {
            closest = default;
            full = false;
            if (distance <= 0f)
            {
                return false;
            }

            var triggers = zones ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore;
            var count = radius > 0f ? Physics.SphereCastNonAlloc(origin, radius, direction, _sweepHits, distance, layers, triggers) : Physics.RaycastNonAlloc(origin, direction, _sweepHits, distance, layers, triggers);
            full = count == _sweepHits.Length;
            if (full)
            {
                // An incomplete query cannot establish whether a shield or a wall is nearer.
                return false;
            }

            var best = float.PositiveInfinity;
            for (var index = 0; index < count; index++)
            {
                var candidate = _sweepHits[index];
                if (candidate.distance <= best && IsValid(candidate.collider, owner, targets, exclusions, zones) && (candidate.distance < best || candidate.collider.TryGetComponent<CombatShield>(out _)))
                {
                    closest = candidate;
                    best = candidate.distance;
                }
            }

            return closest.collider != null;
        }

        private bool FindOverlap(Vector3 origin, float radius, int layers, Transform owner, out Collider closest, out Vector3 point, out bool full, ProjectileTargets targets = default, RoomTargetMask exclusions = default, bool zones = false)
        {
            var count = Physics.OverlapSphereNonAlloc(origin, radius, _overlaps, layers, zones ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
            closest = null;
            point = origin;
            full = count == _overlaps.Length;
            if (full)
            {
                return false;
            }
            var best = float.PositiveInfinity;
            for (var index = 0; index < count; index++)
            {
                var candidate = _overlaps[index];
                if (!IsValid(candidate, owner, targets, exclusions, zones))
                {
                    continue;
                }

                var surface = candidate is MeshCollider { convex: false } ? origin : candidate.ClosestPoint(origin);
                var distance = (surface - origin).sqrMagnitude;
                if (distance < best || (distance == best && candidate.TryGetComponent<CombatShield>(out _)))
                {
                    closest = candidate;
                    point = surface;
                    best = distance;
                }
            }

            return closest != null;
        }

        private bool IsValid(Collider collider, Transform owner, ProjectileTargets targets, RoomTargetMask exclusions, bool zones = false)
        {
            var capsule = _combatDirector.PlayerCapsule;
            if (collider == capsule)
            {
                return !_playerPool && _combatDirector.CanDamagePlayer;
            }

            if (owner != null && collider.transform.IsChildOf(owner))
            {
                return false;
            }

            var target = collider.GetComponentInParent<ICombatDamageable>();
            if (zones)
            {
                if (collider.isTrigger && (target is not SecurityEnemy human || !human.IsBallisticZone(collider))) return false;
                if (target is SecurityEnemy enemy && enemy.IsBallisticProxy(collider)) return false;
            }
            if (_playerPool && collider.TryGetComponent<CombatShield>(out _))
            {
                return true;
            }

            return target == null || (_playerPool && !targets.Contains(target.RewardId) && !exclusions.Contains(target.RewardId));
        }

        internal override void Capture(int slot)
        {
            _emitterHistory[slot] = new EmitterFrame(_untilEmission, _generation, _activeCount, _legendaryCustody);
            _arcSignals?.Capture(slot);
            _surfaceEffects?.Capture(slot);
            Array.Copy(_live, 0, _history, slot * _live.Length, _live.Length);
        }

        internal override void Restore(int slot)
        {
            var frame = _emitterHistory[slot];
            _untilEmission = frame.UntilEmission;
            _generation = frame.Generation;
            _activeCount = frame.ActiveCount;
            _legendaryCustody = frame.Custody;
            _arcSignals?.Restore(slot);
            _surfaceEffects?.Restore(slot);
            Array.Copy(_history, slot * _live.Length, _live, 0, _live.Length);
            for (var projectile = 0; projectile < _live.Length; projectile++)
            {
                Apply(projectile, true);
            }
        }

        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces)
        {
            var view = _playerPool ? _combatDirector.PlayerAim : default;
            var rewind = timeline.Direction == TemporalDirection.Reverse;
            _arcSignals?.Present(!showTraces);
            _surfaceEffects?.Present(view, !showTraces, rewind, mode == TemporalMode.BulletTime,
                timeline.PreviewFraction * (float)TemporalTimeline.TickDuration);
            for (var slot = 0; slot < _live.Length; slot++)
            {
                ref readonly var current = ref _live[slot];
                if (!current.Active)
                {
                    continue;
                }

                var position = current.Position;
                var segment = current.SegmentDistance;
                if (timeline.PreviewFraction > 0f)
                {
                    ref readonly var older = ref _history[timeline.Slot(timeline.Cursor - 1) * _live.Length + slot];
                    if (older.Active && older.Generation == current.Generation && older.Ricochets == current.Ricochets &&
                        older.Settled == current.Settled && older.ArcDelay <= 0f &&
                        Vector3.Dot(older.Direction, current.Direction) > 0.999f)
                    {
                        position = Vector3.Lerp(position, older.Position, timeline.PreviewFraction);
                        segment = Mathf.Lerp(segment, older.SegmentDistance, timeline.PreviewFraction);
                    }
                }

                var arc = current.Ballistics.Arc;
                var clock = arc == ArcKind.Fuse ? current.Remaining / ArcProfile.FuseDuration
                    : current.ArcDelay > 0f ? current.ArcDelay / ArcProfile.EchoDelay : 0f;
                _visuals[slot].Present(position, current.Direction, segment, current.Speed, view, showTraces, rewind, mode == TemporalMode.BulletTime,
                    current.VisualMuzzleOffset, current.VisualJoinDistance, current.ArcUp, clock, current.ArcRoundAxis, current.Lock);
            }
        }

        private void Apply(int slot, bool refreshStyle = false, bool redirect = false)
        {
            ref readonly var projectile = ref _live[slot];
            var root = _projectiles[slot];
            if (root.gameObject.activeSelf != projectile.Active)
            {
                root.gameObject.SetActive(projectile.Active);
            }

            if (!projectile.Active)
            {
                return;
            }

            var visual = _visuals[slot];
            if (refreshStyle)
            {
                var form = FlightForm(projectile);
                var radius = form == ProjectileFlightVisual.Form.KnifeWave ? .23f
                    : projectile.Ballistics.Arc != ArcKind.None ? projectile.Radius : _radius;
                var hot = projectile.Executor || projectile.Charged || projectile.Hypervelocity || projectile.Ballistics.Overload || form == ProjectileFlightVisual.Form.Blast;
                visual.SetStyle(form, projectile.Radius, radius, hot, FlightInk(projectile), projectile.MagneticBend,
                    paperCut: projectile.PiercingKnifeWave, auditInk: projectile.AuditInk);
            }

            if (refreshStyle || redirect || projectile.VisualJoinDistance > 0f)
            {
                visual.SetPose(projectile.Position, projectile.Direction, projectile.SegmentDistance,
                    projectile.VisualMuzzleOffset, projectile.VisualJoinDistance, projectile.ArcUp);
            }
            else
            {
                root.position = projectile.Position;
            }
        }

        // Cryo is a continuous chill, not a one-shot payload. Never recolour
        // the unarmed echo or the other particles in an ARC burst.
        private static WeaponPayload FlightInk(in Projectile projectile) =>
            projectile.PayloadArmed ? projectile.Ballistics.Payload :
            projectile.ChillArmed && projectile.Ballistics.ChillSeconds > 0f ? WeaponPayload.Cryo : WeaponPayload.None;

        private ProjectileFlightVisual.Form FlightForm(in Projectile projectile)
        {
            if (!_playerPool)
            {
                if (projectile.AuditInk != 0) return ProjectileFlightVisual.Form.AuditPearl;
                if (projectile.Overstamp) return ProjectileFlightVisual.Form.Overstamp;
                if (projectile.Executor) return projectile.ExecutorLance ? ProjectileFlightVisual.Form.ExecutorLance : ProjectileFlightVisual.Form.ExecutorPulse;
                return projectile.GuardWeapon switch
                {
                    WeaponId.Restructuring => ProjectileFlightVisual.Form.ReformCharge,
                    WeaponId.Compliance => ProjectileFlightVisual.Form.Compliance,
                    WeaponId.Directive => ProjectileFlightVisual.Form.Directive,
                    WeaponId.Termination => ProjectileFlightVisual.Form.Pellet,
                    _ => projectile.Drone ? ProjectileFlightVisual.Form.Drone : ProjectileFlightVisual.Form.Sentinel
                };
            }

            var ballistics = projectile.Ballistics;
            if (projectile.FuseSide) return ProjectileFlightVisual.Form.MicroPulse;
            if (ballistics.Melee)
            {
                return ProjectileFlightVisual.Form.KnifeWave;
            }

            if (ballistics.ExplosionRadius > 0f && !projectile.BlastSpent)
            {
                return ProjectileFlightVisual.Form.Blast;
            }

            return ballistics.Weapon switch
            {
                WeaponId.Micromanagement => ProjectileFlightVisual.Form.MicroPulse,
                WeaponId.Restructuring => ProjectileFlightVisual.Form.ReformCharge,
                WeaponId.ChainOfCommand => ProjectileFlightVisual.Form.CommandPulse,
                WeaponId.Severance => ProjectileFlightVisual.Form.Disk,
                WeaponId.SeveranceMkII => ProjectileFlightVisual.Form.ChronoBolt,
                WeaponId.Overtime => projectile.ArcDelay > 0f ? ProjectileFlightVisual.Form.EchoAnchor
                    : projectile.IsEcho ? ProjectileFlightVisual.Form.EchoPulse : ProjectileFlightVisual.Form.OvertimePulse,
                WeaponId.Termination => ballistics.Slug ? ProjectileFlightVisual.Form.Slug : ProjectileFlightVisual.Form.Pellet,
                WeaponId.Deadline => ProjectileFlightVisual.Form.Deadline,
                WeaponId.Directive => ProjectileFlightVisual.Form.Directive,
                _ => ProjectileFlightVisual.Form.Compliance
            };
        }

        internal bool TryReadProjectile(int slot, out int penetrations, out int ricochets, out float damage, out float distance)
        {
            ref var projectile = ref _live[slot];
            penetrations = projectile.Penetrations;
            ricochets = projectile.Ricochets;
            damage = projectile.Damage * projectile.Retention;
            distance = projectile.Travelled;
            return projectile.Active;
        }

        internal float ReadMagneticBend(int slot) => _live[slot].Active ? _live[slot].MagneticBend : 0f;

        internal bool TryReadFlight(int slot, out Ray ray, out float speed, out bool split)
        {
            ref var projectile = ref _live[slot];
            ray = new Ray(projectile.Position, projectile.Direction);
            speed = projectile.Speed;
            split = projectile.Split;
            return projectile.Active;
        }

        internal bool TryReadArc(int slot, out ArcKind kind, out Ray ray, out Vector3 up, out float delay, out float remaining, out bool settled)
        {
            ref readonly var projectile = ref _live[slot];
            kind = projectile.Ballistics.Arc;
            ray = new Ray(projectile.Position, projectile.Direction);
            up = projectile.ArcUp;
            delay = projectile.ArcDelay;
            remaining = projectile.Remaining;
            settled = projectile.Settled;
            return projectile.Active && kind != ArcKind.None;
        }

        private struct Projectile
        {
            internal Vector3 Position;
            internal Vector3 Direction;
            internal float Speed;
            internal float InitialSpeed;
            internal float Remaining;
            internal float Range;
            internal float Travelled;
            internal float SegmentDistance;
            internal Vector3 VisualMuzzleOffset;
            internal float VisualJoinDistance;
            internal int Layers;
            internal Transform Owner;
            internal float Radius;
            internal float Damage;
            internal ProjectileBallistics Ballistics;
            internal ProjectileTargets Targets;
            internal RoomTargetMask RoomExclusions;
            internal float Retention;
            internal int Penetrations;
            internal int Ricochets;
            internal int PerkRicochets;
            internal uint Generation;
            internal uint SplitFamily;
            internal bool Drone;
            internal bool Executor;
            internal bool ExecutorLance;
            internal bool Overstamp;
            internal byte AuditInk;
            internal WeaponId? GuardWeapon;
            internal bool Charged;
            internal bool Hypervelocity;
            internal bool Hit;
            internal bool Split;
            internal bool FuseSide;
            internal bool FusePassed;
            internal bool BlastSpent;
            internal bool PayloadArmed;
            internal bool ChillArmed;
            internal bool Settled;
            internal bool IsEcho;
            internal bool CommandSpent;
            internal bool CornerOfficeSpent;
            internal bool PiercingKnifeWave;
            internal Vector3 ArcUp;
            internal Vector3 ArcRoundAxis;
            internal float ArcDelay;
            internal float MagneticBend;
            internal Vector3 PelletLane;
            internal float PelletSpread;
            internal BodyLockCurve Lock;
            internal int LegendaryWeaponInstanceId;
            internal Vector3 LegendaryBankAim;
            internal bool LegendaryBankPending, LegendaryBankSpent;
            internal float WarrantFreezeRemaining;
            internal bool WarrantSpent;
            internal bool CarryoverSpent;
            internal bool Active => !Hit && Remaining > 0f && Range > 0f;
        }

        private readonly struct EmitterFrame
        {
            internal readonly float UntilEmission;
            internal readonly uint Generation;

            internal readonly int ActiveCount;
            internal readonly CustodyChain Custody;

            internal EmitterFrame(float untilEmission, uint generation, int activeCount, in CustodyChain custody)
            {
                UntilEmission = untilEmission;
                Generation = generation;
                ActiveCount = activeCount;
                Custody = custody;
            }
        }
    }
}
