using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal sealed class ExecutorBossController : TemporalActor<ExecutorBossController.Frame>, ICombatDamageable
    {
        public ExecutorTuning Tuning;
        public ExecutorRig Rig;
        public CombatHealth Vitality;
        public ExecutorVfx Vfx;
        public ExecutorAudio Audio;
        public ExecutorBreakableArmor BreakableArmor;

        private const float FoldClearance = .075f;
        private const float DeploySpeed = 1.65f;
        private TemporalDirector _director;
        private TemporalProjectileEmitter _projectiles;
        private readonly ExecutorAttackScheduler _scheduler = new();
        private readonly ExecutorLocomotion _locomotion = new();
        private readonly ExecutorWavefield _wavefield = new();
        private ExecutorAttackController _attacks;
        private ExecutorArena _arena;
        private Frame _frame;
        private Vector3 _spawn;
        private Quaternion _heading;
        private uint _seed;
        private bool _committed;

        internal struct Frame
        {
            internal float Health, PhaseEntryHealth, Age, Duration, Clock, Fold, Leap, Rotor, Speed, ExposureLeft, Chill, InstabilityTime, InstabilityBonus;
            internal float ArmorDamage, ExposedDamage, BareDamage, HitAge, BreachAge;
            internal WeaponPayload ChillInk;
            internal float NextPurge;
            internal bool Started, WeakHit, ArmoredHit;
            internal bool PurgeWarned, PurgeFired, PurgeHit;
            internal int PurgeFacet, PurgeDamageTicks;
            internal SurfaceHeatCycle Purge;
            internal ExecutorSurface PurgeSurface;
            internal ExecutorPhase Phase;
            internal ExecutorStage Stage;
            internal ExecutorAttack Attack, Queued;
            internal ExecutorNodes OpenNodes, DesiredNodes, DebugNodes;
            internal ExecutorOpenings Opening;
            internal ExecutorAttackScheduler.State Schedule;
            internal ExecutorAttackController.Motion Motion;
            internal ExecutorWavefield.State Waves;
            internal ExecutorWallPanels.State WallPanels;
            internal ExecutorBreakableArmor.State Plates;
            internal ExecutorLocomotion.Gait Feet;
            internal Vector3 Position, HitPoint, HitNormal, SupportNormal, PurgeSource, PurgeNormal;
            internal Quaternion Heading, Aim, Roll;
            internal float Progress => Duration > 0f ? Mathf.Clamp01(Age / Duration) : 1f;
            internal float ShutterSpeed => Phase == ExecutorPhase.Overdrive ? 4.9f : 4.15f;
        }

        public CombatHealth Health => Vitality;
        public int RewardId { get; private set; }
        internal float KillEnergy => Tuning.KillEnergy;
        internal Frame State => _frame;
        internal event System.Action<int, Vector3> PlateBroken;
        internal bool IsPlateBroken(int index) => BreakableArmor.IsBroken(_frame.Plates, index);
        internal float FightDamageFraction => Tuning.FightDamageFraction(_frame.Phase, Health.PreciseCurrent, Health.Maximum);
        internal bool IsWorldReversing => _director.WorldTimeline.Direction == TemporalDirection.Reverse;
        internal bool BlocksPlayerAttachment => _frame.Stage == ExecutorStage.Recovery && _frame.Motion.MagneticShock && _director.ControlledPlayer.Motor.AttachmentLockedUntilLanding;
        internal bool VictoryReady => _frame.Stage == ExecutorStage.Defeated;
        internal ExecutorArena Arena => _arena;
        internal Vector3 PlayerUp => _director.ControlledPlayer.Motor.Up;
        internal Vector3 PlayerVelocity => _director.ControlledPlayer.Motor.Velocity;
        internal float PlayerRadius => _director.PlayerCapsule.radius;
        internal Vector3 Target => _director.PlayerCapsule.transform.TransformPoint(_director.PlayerCapsule.center);
        internal int ActiveProjectiles => _projectiles?.ActiveCount ?? 0;
        internal ExecutorAttackController Attacks => _attacks;
        internal ExecutorWavefield Wavefield => _wavefield;
        internal override bool AllowsGravityAttachment => false;

#if UNITY_EDITOR
        internal bool DebugPaused;
        internal ExecutorAttack DebugLoop;
#endif

        internal void Bind(TemporalDirector director, TemporalProjectileEmitter projectiles, int rewardId, int seed)
        {
            _director = director;
            _projectiles = projectiles;
            _arena = GetComponentInParent<ExecutorArena>();
            _attacks = new ExecutorAttackController(this, _locomotion);
            _spawn = transform.position;
            _heading = transform.rotation;
            RewardId = rewardId;
            _seed = unchecked((uint)(seed ^ rewardId)) | 1;
            _arena.BindWallPanels(Vfx.Energy, _seed, Tuning);
            Vfx.PreparePurgeReceivers(_arena);
            if (!TryGetComponent<ExecutorBeacon>(out _)) gameObject.AddComponent<ExecutorBeacon>().Bind(this);
        }

        internal override void ResetState()
        {
            _committed = false;
            _frame = new Frame
            {
                Health = Health.Maximum, PhaseEntryHealth = Health.Maximum, Position = _spawn, Heading = _heading, Aim = Quaternion.identity,
                Roll = Quaternion.identity, SupportNormal = _arena.Center.up, HitAge = 10f, BreachAge = 10f,
                NextPurge = Tuning.ActivationTime + Tuning.PurgeIntervalMin,
                Schedule = new ExecutorAttackScheduler.State { Random = _seed }
            };
            _locomotion.ResetFeet(ref _frame, Rig);
            RestoreState(_frame);
        }

        internal void Begin()
        {
            if (_frame.Started) return;
            _frame.Started = true;
            Enter(ExecutorStage.Activation, Tuning.ActivationTime);
            Sound(ExecutorCue.Start, Rig.Center);
            _director.InvalidateWorldFrame();
        }

        internal override void CollectColliders(List<Collider> colliders)
        {
            colliders.AddRange(Rig.Armor);
            colliders.AddRange(Rig.Nodes);
            BreakableArmor.CollectColliders(colliders);
        }

        public DamageResult Hit(Collider collider, float amount, bool reducedMotion, out bool weakPoint)
        {
            weakPoint = false;
            if (!_frame.Started || !Health.Alive || _frame.Stage == ExecutorStage.Activation || amount <= 0f) return default;
            for (var index = 0; index < Rig.Nodes.Length; index++)
            {
                if (Rig.Nodes[index] != collider) continue;
                weakPoint = (_frame.OpenNodes & (ExecutorNodes)(1 << index)) != 0;
                break;
            }

            var hitPosition = collider != null ? collider.bounds.center : Rig.Center;
            var bare = BreakableArmor.IsBacking(collider);
            if (!weakPoint && BreakableArmor.Damage(ref _frame.Plates, collider, amount,
                    Tuning.ArmorPlateHealth, _frame.Motion.Direction * _frame.Speed, out var plate))
            {
                _frame.BreachAge = 0f;
                Sound(ExecutorCue.Collapse, hitPosition, .58f);
                PlateBroken?.Invoke(plate, hitPosition);
            }

            // A volley may resolve several contacts on one simulation tick. Keep damage per pellet,
            // but don't let identical impact sounds erase the attack warnings or stack to clipping.
            var audible = _frame.HitAge >= .042f || weakPoint && !_frame.WeakHit;

            var result = Health.ApplyFractionalDamage(amount * Tuning.Multiplier(weakPoint, bare) * (_frame.InstabilityTime > 0f ? 1f + _frame.InstabilityBonus : 1f));
            _frame.Health = Health.PreciseCurrent;
            _frame.HitAge = 0f;
            _frame.HitPoint = hitPosition;
            _frame.HitNormal = (Target - Rig.Center).normalized;
            _frame.WeakHit = weakPoint;
            _frame.ArmoredHit = !weakPoint && !bare;
            if (weakPoint) _frame.ExposedDamage += result.PreciseAmount;
            else if (bare) _frame.BareDamage += result.PreciseAmount;
            else _frame.ArmorDamage += result.PreciseAmount;
            if (audible) Sound(weakPoint ? ExecutorCue.ReactorHit : ExecutorCue.ArmorHit, hitPosition, weakPoint ? .72f : .45f);
            if (result.Killed) Collapse();
            return result;
        }

        internal void PlaceHitEffect(Vector3 point)
        {
            _frame.HitPoint = point;
            var direction = point - Rig.Center;
            if (direction.sqrMagnitude > .0001f) _frame.HitNormal = direction.normalized;
        }

        internal Collider BlastHitbox(Vector3 origin)
        {
            Collider nearest = null;
            var distance = float.PositiveInfinity;
            foreach (var armor in Rig.Armor)
            {
                if (!armor.enabled || armor is not BoxCollider) continue;
                var point = armor.ClosestPoint(origin);
                var squared = (point - origin).sqrMagnitude;
                if (squared >= distance) continue;
                nearest = armor;
                distance = squared;
            }
            return nearest;
        }

        internal Collider Body => Rig.Armor[0];
        internal void ApplyInstability(float magnitude, float seconds)
        {
            _frame.InstabilityBonus = magnitude;
            _frame.InstabilityTime = seconds;
        }

        internal float ChillRemaining => _frame.Chill;
        internal WeaponPayload ChillInk => _frame.ChillInk;
        internal void ApplyChill(float duration, WeaponPayload ink = WeaponPayload.Cryo)
        {
            var seconds = duration * .7f;
            if (seconds <= _frame.Chill) return;
            _frame.Chill = seconds;
            _frame.ChillInk = ink;
        }

        internal override void Simulate(float step)
        {
            ref var frame = ref _frame;
            if (!frame.Started || _committed) return;
#if UNITY_EDITOR
            if (DebugPaused) return;
#endif
            if (frame.Stage is not (ExecutorStage.Collapse or ExecutorStage.Defeated) && !_director.HasLivingPlayer) return;
            frame.Chill = Mathf.Max(0f, frame.Chill - step);
            frame.InstabilityTime = Mathf.Max(0f, frame.InstabilityTime - step);
            var dt = frame.Chill > 0f ? step * .8f : step;
            frame.Clock += dt;
            frame.Age += dt;
            frame.HitAge += dt;
            frame.BreachAge += dt;
            if (frame.Stage != ExecutorStage.Execution) frame.Speed = 0f;
            frame.ExposureLeft = Mathf.Max(0f, frame.ExposureLeft - dt);
            frame.Rotor += dt * (frame.Stage == ExecutorStage.Collapse ? 110f * (1f - frame.Progress) : frame.Phase == ExecutorPhase.Overdrive ? 255f : 105f);
            if (Health.Alive && frame.Stage is not (ExecutorStage.Activation or ExecutorStage.Transition or ExecutorStage.ServiceTransform))
            {
                var wanted = Tuning.PhaseFor(frame.Health / Health.Maximum);
                if (wanted > frame.Phase) StartTransition(frame.Phase + 1);
            }

            _wavefield.Advance(ref frame.Waves, this, dt);
            if (Health.Alive)
            {
                AdvancePurge(ref frame);
                if (_arena.WallPanels is ExecutorWallPanels panels)
                {
                    if (!frame.Purge.Active) panels.Advance(ref frame.WallPanels, this, frame.Phase, dt);
                    else if (frame.PurgeSurface == ExecutorSurface.Wall) panels.DamagePlayer(ref frame.WallPanels, this, dt);
                }
            }
            BreakableArmor.Advance(ref frame.Plates, step);

            // Recheck before any attack movement or contact, including a queued windup
            // restored at the floor ignition boundary. Never skip the rest of the boss tick.
            if (FloorBlocksRam(frame) && ExecutorAttackScheduler.IsRoll(frame.Attack) &&
                frame.Stage is ExecutorStage.Telegraph or ExecutorStage.Windup or ExecutorStage.Execution or ExecutorStage.Recovery)
                AbortRam(ref frame);

            switch (frame.Stage)
            {
                case ExecutorStage.Activation:
                    frame.Leap = .20f * Mathf.Sin(frame.Progress * Mathf.PI);
                    if (frame.Progress >= 1f)
                    {
                        Sound(ExecutorCue.Protocol, Rig.Center);
                        frame.Leap = 0f;
                        frame.Queued = ExecutorAttack.LaserSweep;
                        Enter(ExecutorStage.Idle, .28f);
                    }
                    break;
                case ExecutorStage.Transition:
                    Transition(dt);
                    break;
                case ExecutorStage.Idle:
                    if (FloorBlocksRam(frame) && ExecutorAttackScheduler.IsRoll(frame.Queued))
                    {
                        frame.Queued = ExecutorAttack.None;
                        frame.Schedule.Combo = ExecutorCombo.None;
                    }
                    if (frame.Queued != ExecutorAttack.RollingCharge && frame.Fold > 0f)
                    {
                        frame.Fold = Mathf.MoveTowards(frame.Fold, 0f, dt * 1.9f);
                        frame.Roll = Quaternion.RotateTowards(frame.Roll, Quaternion.identity, dt * 390f);
                        var height = Rig.ContactHeight(frame.Roll * frame.Heading, _arena.Center.up) - Rig.CenterRest.y;
                        frame.Position = _arena.ProjectToSurface(frame.Position, frame.SupportNormal) + frame.SupportNormal * (height * frame.Fold);
                        _locomotion.ResetFeet(ref frame, Rig);
                    }
                    if (frame.Progress >= 1f && (frame.Fold <= .01f || frame.Queued == ExecutorAttack.RollingCharge))
                    {
                        if (!frame.Purge.Active && frame.Clock >= frame.NextPurge && frame.Queued == ExecutorAttack.None &&
                            TryCurrentSupport(out var surface, out var facet, out var source, out var normal))
                            StartPurge(surface, facet, source, normal);

                        // Existing tells/recovery continue. Avoid only starting a
                        // fresh tell exactly on top of the brief ignition cue.
                        if (frame.Purge.Active && frame.Queued == ExecutorAttack.None)
                        {
                            var untilIgnition = Tuning.PurgeWarning - frame.Purge.Age(frame.Clock);
                            if (untilIgnition is >= -.25f and <= .32f) break;
                        }

                        var next = frame.Queued;
                        if (next == ExecutorAttack.None) next = Choose();
                        StartAttack(next);
                    }
                    break;
                case ExecutorStage.Telegraph:
                case ExecutorStage.Windup:
                    Prepare(dt);
                    break;
                case ExecutorStage.Execution:
                    if (_attacks.Execute(ref frame, Tuning.Settings(frame.Attack), dt))
                    {
                        var settings = Tuning.Settings(frame.Attack);
                        StartRecovery(ref frame, settings);
                    }
                    break;
                case ExecutorStage.Recovery:
                    Recover(dt);
                    break;
                case ExecutorStage.ServiceTransform:
                    ServiceTransform(dt);
                    break;
                case ExecutorStage.Collapse:
                    if (frame.Progress > .63f && frame.Motion.Fired == 0)
                    {
                        frame.Motion.Fired = 1;
                        Impact(Rig.Center, 1.2f);
                    }
                    frame.Fold = Mathf.MoveTowards(frame.Fold, 0f, dt);
                    frame.Roll = Quaternion.RotateTowards(frame.Roll, Quaternion.identity, 220f * dt);
                    frame.Leap = Mathf.Lerp(.05f, .29f, Mathf.SmoothStep(0f, 1f, frame.Progress));
                    var collapseProgress = Mathf.SmoothStep(0f, 1f, frame.Progress);
                    frame.Heading = Quaternion.Slerp(frame.Motion.StartHeading, _heading, collapseProgress);
                    frame.SupportNormal = frame.Heading * Vector3.up;
                    frame.Position = Vector3.Lerp(frame.Motion.Start, _arena.Floor(frame.Motion.Start) - _arena.Center.up * .32f, collapseProgress);
                    if (frame.Progress >= 1f) Enter(ExecutorStage.Defeated, 0f);
                    break;
            }

            var wantedNodes = (frame.ExposureLeft > 0f ? frame.DesiredNodes : ExecutorNodes.None) | frame.DebugNodes;
            if (frame.Fold > FoldClearance || frame.Stage is ExecutorStage.Collapse or ExecutorStage.Defeated) wantedNodes = ExecutorNodes.None;
            var fullyOpen = frame.Opening.Move(wantedNodes, dt * frame.ShutterSpeed);
            var previousNodes = frame.OpenNodes;
            frame.OpenNodes = fullyOpen & wantedNodes;
            if (previousNodes != frame.OpenNodes)
                Sound(frame.OpenNodes == ExecutorNodes.None ? ExecutorCue.Step : ExecutorCue.Release, Rig.Center, .34f);
            Rig.Apply(frame);
            BreakableArmor.RestoreColliders(frame.Plates, Health.Alive);
        }

        private void ServiceTransform(float dt)
        {
            var deploy = _frame.Motion.Radius;
            _frame.Fold = Mathf.MoveTowards(_frame.Fold, deploy, dt * 1.15f);
            _frame.Roll = Quaternion.RotateTowards(_frame.Roll, Quaternion.identity, 285f * dt);
            var height = Rig.ContactHeight(_frame.Roll * _frame.Heading, _arena.Center.up) - Rig.CenterRest.y;
            _frame.Position = _arena.Floor(_frame.Position) + _arena.Center.up * (height * _frame.Fold);
            _locomotion.ResetFeet(ref _frame, Rig);
            if (!Mathf.Approximately(_frame.Fold, deploy)) return;
            Enter(ExecutorStage.Idle, .16f);
#if UNITY_EDITOR
            DebugPaused = true;
#endif
        }

        internal SurfaceHeatPhase PurgePhase(in Frame frame) =>
            frame.Purge.At(frame.Clock, Tuning.PurgeWarning, Tuning.PurgeBlast, Tuning.PurgeHot, Tuning.PurgeSettle);

        private void StartPurge(ExecutorSurface surface, int facet, Vector3 source, Vector3 normal)
        {
            _frame.Purge = SurfaceHeatCycle.Begin(_frame.Clock);
            _frame.PurgeSurface = surface;
            _frame.PurgeFacet = facet;
            _frame.PurgeSource = source;
            _frame.PurgeNormal = normal;
            _frame.PurgeWarned = _frame.PurgeFired = _frame.PurgeHit = false;
            _frame.PurgeDamageTicks = 0;
            Sound(ExecutorCue.Signal, source, .84f);
        }

        private bool TryCurrentSupport(out ExecutorSurface surface, out int facet, out Vector3 source, out Vector3 normal)
        {
            var motor = _director.ControlledPlayer.Motor;
            facet = -1;
            surface = default;
            source = normal = default;
            if (!motor.Grounded || motor.ContactNormal.sqrMagnitude < .5f) return false;
            surface = _arena.SurfaceType(motor.ContactNormal);
            source = _arena.Surface(Target, motor.ContactNormal, 0f, out normal);
            if (surface == ExecutorSurface.Wall) facet = _arena.WallFacet(normal);
            // Standing on a high prop is not the same as touching the heated
            // floor/wall. The allowance is capsule-based, not a 3m hazard cloud.
            var clearance = Mathf.Abs(Vector3.Dot(Target - source, normal));
            var capsule = _director.PlayerCapsule;
            var down = Mathf.Clamp01(Mathf.Abs(Vector3.Dot(normal, PlayerUp)));
            var reach = capsule.radius + down * Mathf.Max(0f, capsule.height * .5f - capsule.radius) + .21f;
            return clearance <= Mathf.Min(Tuning.PurgeReach, reach);
        }

        internal bool InLockedPurgeZone(in Frame frame)
            => TryCurrentSupport(out var surface, out var facet, out _, out _) &&
                surface == frame.PurgeSurface && facet == frame.PurgeFacet;

        private void AdvancePurge(ref Frame frame)
        {
            if (!frame.Purge.Active) return;
            var phase = PurgePhase(frame);
            if (phase == SurfaceHeatPhase.Off)
            {
                frame.Purge = default;
                frame.NextPurge = frame.Clock + Mathf.Lerp(Tuning.PurgeIntervalMin, Tuning.PurgeIntervalMax,
                    _scheduler.Next(ref frame.Schedule));
                return;
            }

            var sinceBlast = frame.Purge.Age(frame.Clock) - Tuning.PurgeWarning;
            var origin = frame.PurgeSource;
            if (!frame.PurgeWarned && sinceBlast >= -.9f)
            {
                frame.PurgeWarned = true;
                Sound(ExecutorCue.Protocol, origin, .9f);
            }
            if (!frame.PurgeFired && phase is SurfaceHeatPhase.Burst or SurfaceHeatPhase.Hot)
            {
                frame.PurgeFired = true;
                Sound(ExecutorCue.Impact, origin, .91f);
                Impact(origin, 1.05f);
            }

            if (phase is not (SurfaceHeatPhase.Burst or SurfaceHeatPhase.Hot) || !InLockedPurgeZone(frame)) return;
            _arena.Surface(Target, frame.PurgeNormal, 0f, out var inward);
            var hitFrom = Target - inward * 2f; // right direction even far from the original lock point
            if (phase == SurfaceHeatPhase.Burst && !frame.PurgeHit && frame.Purge.TakeContact(frame.Clock, Tuning.PurgeContactInterval))
            {
                frame.PurgeHit = Hurt(Tuning.PurgeDamage, hitFrom);
                if (frame.PurgeHit) frame.PurgeDamageTicks++;
            }
            else if (phase == SurfaceHeatPhase.Hot && frame.Purge.TakeContact(frame.Clock, Tuning.PurgeContactInterval) &&
                Hurt(Tuning.PurgeContactDamage, hitFrom))
                frame.PurgeDamageTicks++;
        }

        private ExecutorAttack Choose()
        {
            var normal = _frame.SupportNormal;
            var tangent = Vector3.ProjectOnPlane(Target - _frame.Position, normal);
            var distance = tangent.magnitude;
            var high = Vector3.Dot(PlayerUp, normal) < .82f || Vector3.Dot(Target - _frame.Position, normal) > 4f;
            var bearing = tangent.sqrMagnitude > .01f ? tangent.normalized : _frame.Heading * Vector3.forward;
            var center = _arena.ProjectToSurface(_frame.Position, normal, Tuning.Radius);
            // In Overdrive a seam no longer stops a roll. Use the player's proximity instead,
            // so the previously unreachable rim-specific combo can actually be selected.
            var wall = _frame.Phase == ExecutorPhase.Overdrive
                ? _arena.DistanceToSurface(Target, ExecutorSurface.Wall) < 3f
                : Vector3.Distance(center, _arena.RollBoundary(center, bearing, Tuning.Radius, out _)) < 3f;
            return _scheduler.Select(ref _frame.Schedule, Tuning, _frame.Phase, _frame.Clock,
                distance, high, wall, PlayerVelocity.magnitude, ActiveProjectiles, FloorBlocksRam(_frame));
        }

        private bool FloorBlocksRam(in Frame frame) =>
            frame.PurgeSurface == ExecutorSurface.Floor && (PurgePhase(frame) is SurfaceHeatPhase.Burst or SurfaceHeatPhase.Hot);

        private void AbortRam(ref Frame frame)
        {
            frame.Attack = frame.Queued = ExecutorAttack.None;
            frame.Schedule.Combo = ExecutorCombo.None;
            frame.Schedule.ComboStep = 0;
            frame.Motion = default;
            frame.Speed = 0f;
            frame.Leap = 0f;
            frame.ExposureLeft = 0f;
            frame.DesiredNodes = ExecutorNodes.None;
            Enter(ExecutorStage.Idle, 0f);
        }

        private void StartAttack(ExecutorAttack next)
        {
            if (FloorBlocksRam(_frame) && ExecutorAttackScheduler.IsRoll(next))
            {
                _frame.Schedule.Combo = ExecutorCombo.None;
                next = Choose();
            }
            _frame.Attack = next;
            _frame.Queued = ExecutorAttack.None;
            _frame.Motion.Pattern = (int)(_scheduler.Next(ref _frame.Schedule) * 32);
            PlanPart(0);
        }

        private void PlanPart(int part)
        {
            var settings = Tuning.Settings(_frame.Attack);
            _attacks.Plan(ref _frame, settings, part);
            _frame.Leap = 0f;
            _frame.ExposureLeft = 0f;
            Enter(ExecutorStage.Telegraph, settings.Telegraph);
            var accessibleDuringTelegraph = settings.Nodes & (ExecutorNodes.Upper | ExecutorNodes.Lower);
            if (accessibleDuringTelegraph != ExecutorNodes.None && !_attacks.IsMobile(_frame.Attack))
                Expose(accessibleDuringTelegraph, settings.Telegraph + Tuning.Phases[(int)_frame.Phase].Vulnerability);
            Sound(ExecutorCue.Signal, Rig.Center, .6f);
        }

        private void Prepare(float dt)
        {
            ref var frame = ref _frame;
            var settings = Tuning.Settings(frame.Attack);
            _attacks.Telegraph(ref frame, dt);
            if (_attacks.IsRoll(frame.Attack))
            {
                var seconds = settings.Telegraph + settings.Windup / Tuning.Phases[(int)frame.Phase].WindupSpeed;
                frame.Fold = Mathf.MoveTowards(frame.Fold, 1f, dt / Mathf.Max(.01f, seconds));
                if (frame.Fold > .73f)
                {
                    frame.Position = _arena.ProjectToSurface(frame.Position, frame.SupportNormal) + frame.SupportNormal *
                        ((Rig.ContactHeight(frame.Roll * frame.Heading, frame.SupportNormal) - Rig.CenterRest.y) * Mathf.InverseLerp(.73f, 1f, frame.Fold));
                }
            }
            if (frame.Progress < 1f) return;
            if (frame.Stage == ExecutorStage.Telegraph)
            {
                var phase = Tuning.Phases[(int)frame.Phase];
                Enter(ExecutorStage.Windup, settings.Windup / phase.WindupSpeed);
                if (!_attacks.IsMobile(frame.Attack)) Expose(settings.Nodes, phase.Vulnerability);
                Sound(ExecutorCue.Charge, Rig.Center);
            }
            else
            {
                var duration = settings.Execution;
                if (_attacks.IsRoll(frame.Attack))
                    duration = _attacks.RollDuration(frame);
                Enter(ExecutorStage.Execution, duration);
                var cue = frame.Attack == ExecutorAttack.LaserSweep ? ExecutorCue.Laser : _attacks.IsRoll(frame.Attack) ? ExecutorCue.Roll :
                    _attacks.IsLeap(frame.Attack) ? ExecutorCue.Launch : ExecutorCue.Release;
                Sound(cue, Rig.Center);
                if (_attacks.IsRoll(frame.Attack))
                {
                    frame.Fold = 1f;
                    _attacks.BeginRoll(ref frame);
                }
            }
        }

        private void StartRecovery(ref Frame frame, in ExecutorTuning.AttackSettings settings)
        {
            frame.Motion.BeamLive = false;
            var duration = settings.Recovery;
            var counter = settings.Nodes;
            if (_attacks.IsRoll(frame.Attack))
            {
                var more = frame.Attack == ExecutorAttack.MultiCharge && frame.Motion.Part + 1 < settings.Count;
                if (more || frame.Attack == ExecutorAttack.RollingSlam)
                {
                    // Keep the chain intact. Rolling Slam follows through into a leap.
                    counter = ExecutorNodes.None;
                }
                else
                {
                    // Recovery used to expire before the shell unfolded AND the aperture opened.
                    // Give the authored counter window AFTER those two stages, in world time.
                    duration += Mathf.Max(0f, frame.Fold - FoldClearance) / DeploySpeed
                        + ExecutorOpenings.OpenThreshold / frame.ShutterSpeed;
                    if (!frame.Motion.ChargeHit) duration += Tuning.CleanDodgeBonus;
                }
            }

            Enter(ExecutorStage.Recovery, duration);
            if (_attacks.IsMobile(frame.Attack)) Expose(counter, duration);
        }

        private void Recover(float dt)
        {
            ref var frame = ref _frame;
            var settings = Tuning.Settings(frame.Attack);
            if (_attacks.IsRoll(frame.Attack))
            {
                var repeat = frame.Attack == ExecutorAttack.MultiCharge && frame.Motion.Part + 1 < settings.Count;
                if (!repeat)
                {
                    frame.Fold = Mathf.MoveTowards(frame.Fold, 0f, dt * DeploySpeed);
                    // The roll ends looking at the wall. Turn while deploying, then lock the
                    // exposed socket in place rather than letting it track through a dodge.
                    if (frame.Fold > FoldClearance)
                    {
                        var bearing = Vector3.ProjectOnPlane(Target - frame.Position, frame.SupportNormal);
                        if (bearing.sqrMagnitude > .025f)
                        {
                            var facing = Quaternion.LookRotation(bearing, frame.SupportNormal);
                            frame.Aim = Quaternion.RotateTowards(frame.Aim, Quaternion.Inverse(frame.Heading) * facing, dt * 375f);
                        }
                    }
                    frame.Roll = Quaternion.RotateTowards(frame.Roll, Quaternion.identity, 320f * dt);
                    var normal = frame.SupportNormal;
                    var contact = _arena.ProjectToSurface(frame.Position, normal);
                    var support = Rig.ContactHeight(frame.Roll * frame.Heading, normal) - Rig.CenterRest.y;
                    frame.Position = contact + normal * (support * frame.Fold);
                    _locomotion.ResetFeet(ref frame, Rig);
                }
            }
            if (frame.Attack == ExecutorAttack.MechanicalPursuit && _locomotion.AnimateFeet(ref frame, _arena, Rig, dt))
                Sound(ExecutorCue.Step, frame.Position, .48f);
            _attacks.Recover(ref frame, settings, dt);
            var lastPart = frame.Motion.Part + 1;
            var chain = frame.Attack is ExecutorAttack.MultiCharge or ExecutorAttack.ChainLeap;
            var recovery = chain && lastPart < settings.Count ? .52f : frame.Attack == ExecutorAttack.RollingSlam ? .64f : 1f;
            if (frame.Progress < recovery) return;
            if (chain && lastPart < settings.Count)
            {
                PlanPart(lastPart);
                return;
            }

            frame.Schedule.Penultimate = frame.Schedule.Previous;
            frame.Schedule.Previous = frame.Attack;
            frame.Schedule.Cooldowns.Set(frame.Attack, frame.Clock + settings.Cooldown);
            var followThrough = frame.Attack == ExecutorAttack.RollingSlam;
            if (followThrough) frame.Queued = ExecutorAttack.CrushingLeap;
            frame.Attack = ExecutorAttack.None;
            frame.Motion = default;
            frame.Leap = 0f;
            _locomotion.ResetFeet(ref frame, Rig);
            var phase = Tuning.Phases[(int)frame.Phase];
            Enter(ExecutorStage.Idle, followThrough ? .08f : Mathf.Lerp(phase.PauseMin, phase.PauseMax, _scheduler.Next(ref frame.Schedule)));
#if UNITY_EDITOR
            if (DebugLoop != ExecutorAttack.None) frame.Queued = DebugLoop;
#endif
        }

        private void Expose(ExecutorNodes nodes, float duration)
        {
            _frame.DesiredNodes = nodes;
            _frame.ExposureLeft = duration;
        }

        private void StartTransition(ExecutorPhase phase)
        {
            Cancel();
            if (_frame.Phase != phase)
            {
                _frame.Health = Tuning.TransitionHealth(phase, _frame.Health, Health.Maximum);
                Health.RestorePrecise(_frame.Health);
            }
            _frame.PhaseEntryHealth = _frame.Health;
            _frame.Phase = phase;
            Enter(ExecutorStage.Transition, Tuning.TransitionTime);
            Sound(ExecutorCue.Protocol, Rig.Center);
            Impact(Rig.Center, .65f);
            _director.CompleteExecutorPhase(phase);
        }

        private void Transition(float dt)
        {
            ref var frame = ref _frame;
            if (frame.Phase == ExecutorPhase.Pursuit)
            {
                frame.Fold = Mathf.SmoothStep(0f, 1f, frame.Progress);
                var support = Rig.ContactHeight(frame.Roll * frame.Heading, _arena.Center.up) - Rig.CenterRest.y;
                frame.Position = _arena.Floor(frame.Position) + _arena.Center.up * Mathf.Lerp(0f, support, frame.Fold);
                frame.Leap = .12f * Mathf.Sin(Mathf.PI * frame.Progress);
            }
            else
            {
                frame.Fold = Mathf.MoveTowards(frame.Fold, 0f, dt * 1.4f);
                frame.Roll = Quaternion.RotateTowards(frame.Roll, Quaternion.identity, 285f * dt);
                frame.Position = Vector3.MoveTowards(frame.Position, _arena.Floor(frame.Position), dt * 2f);
                frame.Leap = Mathf.Sin(frame.Progress * Mathf.PI) * .43f;
                _locomotion.ResetFeet(ref frame, Rig);
            }

            if (frame.Progress < 1f) return;
            frame.Leap = 0f;
            frame.Queued = frame.Phase switch { ExecutorPhase.Lockdown => ExecutorAttack.LaserSweep, ExecutorPhase.Pursuit => ExecutorAttack.RollingCharge, _ => ExecutorAttack.CrushingLeap };
            Enter(ExecutorStage.Idle, .22f);
        }

        private void Collapse()
        {
            Cancel();
            _frame.Purge = default;
            _frame.Motion.Start = _frame.Position;
            _frame.Motion.StartHeading = _frame.Heading;
            Enter(ExecutorStage.Collapse, Tuning.CollapseTime);
            Sound(ExecutorCue.Collapse, Rig.Center);
            Impact(Rig.Center, 1f);
            Rig.Apply(_frame);
        }

        private void Cancel()
        {
            _projectiles?.ClearOwner(transform);
            _frame.Motion = default;
            _frame.Waves = default;
            _frame.ExposureLeft = 0f;
            _frame.DesiredNodes = _frame.DebugNodes = _frame.OpenNodes = ExecutorNodes.None;
            _frame.Schedule.Combo = ExecutorCombo.None;
            _frame.Attack = _frame.Queued = ExecutorAttack.None;
        }

        internal void CommitDestruction()
        {
            _committed = true;
            _projectiles?.ClearOwner(transform);
        }

        private void Enter(ExecutorStage stage, float time)
        {
            _frame.Stage = stage;
            _frame.Age = 0f;
            _frame.Duration = time;
        }

        internal void Launch(Vector3 origin, Vector3 direction, float speed, int damage, float radius, bool lance = false)
        {
            var scaled = speed * Tuning.Phases[(int)_frame.Phase].ProjectileSpeed;
            _projectiles.TryLaunchExecutor(origin, direction, scaled, 3f, radius, damage, transform, lance);
        }

        internal void LandFeet(ref Frame frame) => _locomotion.ResetFeet(ref frame, Rig);

        internal bool ShoveFromLanding(Vector3 point, Vector3 normal, Vector3 heading, float impactRadius)
        {
            if (!_director.CanAffectWorld || !_director.HasLivingPlayer) return false;

            var offset = Target - point;
            var height = Vector3.Dot(offset, normal);
            var landingFootprint = Tuning.Radius + PlayerRadius + .55f;
            if (height < -PlayerRadius || height > Rig.CenterRest.y + Tuning.Radius ||
                Vector3.ProjectOnPlane(offset, normal).sqrMagnitude >= landingFootprint * landingFootprint)
                return false;

            var up = PlayerUp;
            var tangent = Vector3.ProjectOnPlane(offset, up);
            var preferred = tangent.sqrMagnitude > .025f ? tangent.normalized : GravityFrame.Tangent(heading, up);
            var clearance = Mathf.Max(impactRadius + PlayerRadius + .45f, landingFootprint);
            return TryClearFootprint(tangent, up, preferred, clearance);
        }

        internal void ShoveFromChargeWall(Vector3 center, Vector3 support, Vector3 wallInward)
        {
            if (!_director.CanDamagePlayer) return;

            var up = PlayerUp;
            // The charge's magnetic shock owns wall and ceiling attachments.
            if (Vector3.Dot(up, support) < .90f) return;
            var tangent = Vector3.ProjectOnPlane(Target - center, up);
            var radius = Tuning.Radius;
            if (tangent.sqrMagnitude >= radius * radius || DistanceToPlayer(center, center) >= radius) return;

            var side = Vector3.Cross(up, wallInward).normalized;
            if (side.sqrMagnitude < .9f) return;
            side *= Mathf.Sign(Vector3.Dot(tangent, side));
            // A straight knockback runs out of room here. Slide clear along the wall,
            // far enough for the chassis to unfold without trapping the view again.
            TryClearFootprint(tangent, up, side, radius + PlayerRadius + .8f);
        }

        private bool TryClearFootprint(Vector3 tangent, Vector3 up, Vector3 preferred, float clearance)
        {
            var toEdge = clearance * clearance - tangent.sqrMagnitude;
            if (toEdge <= 0f) return false;

            var motor = _director.ControlledPlayer.Motor;
            // Try alternating sides when the landing direction leads into an arena seam.
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var angle = (attempt + 1) / 2 * 45f * (attempt % 2 == 0 ? -1f : 1f);
                var direction = Quaternion.AngleAxis(angle, up) * preferred;
                var outward = Vector3.Dot(tangent, direction);
                var distance = Mathf.Sqrt(toEdge + outward * outward) - outward;
                if (!motor.TryStartShove(direction, distance, transform)) continue;
                _director.InvalidatePlayerFrame();
                return true;
            }

            return false;
        }

        internal bool DropPlayerFromSurface()
        {
            if (!_director.CanAffectWorld) return false;
            var player = _director.ControlledPlayer;
            if (!player.Motor.DropFromMagneticSurface(player.CameraRig.Heading)) return false;
            _director.InvalidatePlayerFrame();
            return true;
        }

        internal void EmitWave(ref Frame frame, Vector3 origin, Vector3 normal, float speed, int damage, bool alreadyHit = false) =>
            _wavefield.Emit(ref frame.Waves, _arena, origin, normal, speed, damage, alreadyHit);

        internal bool Hurt(int amount, Vector3 source, Vector3 push = default)
        {
            if (!_director.DamagePlayer(amount, source)) return false;
            if (push.sqrMagnitude > .01f) _director.ControlledPlayer.Motor.AddImpulse(push);
            return true;
        }

        internal float DistanceToPlayer(Vector3 from, Vector3 to)
        {
            var delta = to - from;
            var capsule = _director.PlayerCapsule;
            var extent = PlayerUp * Mathf.Max(0f, capsule.height * .5f - capsule.radius);
            var target = Target;
            var closest = from + delta * Mathf.Clamp01(Vector3.Dot(target - from, delta) / Mathf.Max(.000001f, delta.sqrMagnitude));
            var capsulePoint = target + extent * Mathf.Clamp(Vector3.Dot(closest - target, extent) / Mathf.Max(.000001f, extent.sqrMagnitude), -1f, 1f);
            closest = from + delta * Mathf.Clamp01(Vector3.Dot(capsulePoint - from, delta) / Mathf.Max(.000001f, delta.sqrMagnitude));
            return Vector3.Distance(capsulePoint, closest) - capsule.radius;
        }

        internal float ClipBeam(Vector3 origin, Vector3 direction)
        {
            return Physics.Raycast(origin, direction, out var hit, 70f, 1, QueryTriggerInteraction.Ignore) ? hit.distance : 70f;
        }

        internal void Sound(ExecutorCue cue, Vector3 point, float intensity = 1f) => Audio.Play(cue, point, intensity, _director.Mode);
        internal void Impact(Vector3 point, float strength) => Audio.Impact(point, strength, _director.Mode, _director.ReducedMotion);

        private protected override Frame CaptureState() => _frame;

        private protected override void RestoreState(in Frame snapshot)
        {
            _frame = snapshot;
            if (_arena.WallPanels is { Enabled: false }) _frame.WallPanels = default;
            Health.RestorePrecise(snapshot.Health);
            Rig.Apply(snapshot);
            BreakableArmor.RestoreColliders(snapshot.Plates, Health.Alive);
        }

        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces)
        {
            Rig.Illuminate(_frame);
            BreakableArmor.Present(_frame.Plates, Tuning.ArmorPlateHealth, !showTraces);
            _arena.Present(_frame);
            var purge = _frame.Purge.Active;
            _arena.WallPanels?.Present(_frame.WallPanels, Health.Alive && _frame.Started, purge, purge && _frame.PurgeSurface != ExecutorSurface.Wall);
            Vfx.Present(this, _frame, showTraces);
            Audio.Present(_frame, mode, timeline.Direction == TemporalDirection.Reverse);
        }

#if UNITY_EDITOR
        internal void DebugHealth(float value)
        {
            Begin();
            _frame.Health = Mathf.Clamp(value, 0f, Health.Maximum);
            Health.RestorePrecise(_frame.Health);
            if (!Health.Alive) Collapse();
            else if (_frame.Stage is ExecutorStage.Collapse or ExecutorStage.Defeated)
            {
                _committed = false;
                Enter(ExecutorStage.Idle, .1f);
            }
            _director.InvalidateWorldFrame();
        }

        internal void DebugPhase(ExecutorPhase phase)
        {
            Begin();
            var fraction = phase == ExecutorPhase.Lockdown ? 1f : phase == ExecutorPhase.Pursuit ? Tuning.PursuitThreshold - .005f : Tuning.OverdriveThreshold - .005f;
            var health = Health.Maximum * fraction;
            if (_frame.Phase == phase) health = Tuning.TransitionHealth(phase, health, Health.Maximum);
            _frame.Health = health;
            Health.RestorePrecise(_frame.Health);
            _committed = false;
            StartTransition(phase);
            _director.InvalidateWorldFrame();
        }

        internal void DebugForce(ExecutorAttack attack)
        {
            Begin();
            Cancel();
            if (attack != ExecutorAttack.None) StartAttack(attack);
            else Enter(ExecutorStage.Idle, .45f);
            _director.InvalidateWorldFrame();
        }

        internal void DebugPurge()
        {
            Begin();
            DebugPaused = false;
            var surface = _arena.SurfaceType(PlayerUp);
            var source = _arena.Surface(Target, PlayerUp, 0f, out var normal);
            StartPurge(surface, surface == ExecutorSurface.Wall ? _arena.WallFacet(normal) : -1, source, normal);
            _director.InvalidateWorldFrame();
        }

        internal void DebugCombo(ExecutorCombo combo)
        {
            DebugForce(_scheduler.ComboAttack(combo, 0));
            _frame.Schedule.Combo = combo;
            _frame.Schedule.ComboStep = 1;
        }

        internal void DebugExpose(ExecutorNodes nodes, bool force = false)
        {
            _frame.DebugNodes = nodes;
            if (force)
            {
                _frame.OpenNodes = _frame.Opening.Move(nodes, 1f);
                Rig.Apply(_frame);
            }
            _director.InvalidateWorldFrame();
        }

        internal void DebugTransform(bool folded)
        {
            Begin();
            Cancel();
            _frame.Motion.Radius = folded ? 1f : 0f;
            DebugPaused = false;
            Enter(ExecutorStage.ServiceTransform, .9f);
            Sound(ExecutorCue.Roll, Rig.Center, .5f);
            _director.InvalidateWorldFrame();
        }
#endif
    }
}

