using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal enum TemporalMode
    {
        Normal,
        Reset,
        Override,
        Recall,
        BulletTime
    }

    internal enum TemporalExitReason
    {
        Input,
        EnergyDepleted,
        HistoryStart,
        Service,
        FocusLost,
        GameOver
    }

    internal sealed class TemporalDirector : MonoBehaviour
    {
        private const double MaxFrameTime = 0.1d;
        private const double SimultaneousTickTolerance = 0.000001d;
        private const float Step = (float)TemporalTimeline.TickDuration;

        [SerializeField, Range(0.1f, 12f)] private float _historySeconds = 4f;
        [SerializeField, Range(0.1f, 2f)] private float _playerForwardRate = 1f;
        [SerializeField, Range(0.1f, 2f)] private float _worldForwardRate = 1f;
        [SerializeField, Range(0.1f, 8f)] private float _rewindRate = 2f / 1.5f;
        [SerializeField, Range(0.1f, 8f)] private float _overrideRate = 2f;
        [SerializeField, Range(0.1f, 8f)] private float _recallRate = 2f;
        [SerializeField, Range(0.05f, 1f)] private float _bulletTimeRate = 0.25f;
        [SerializeField, Min(0.01f)] private float _minimumRestoredHistory = 0.25f;
        [SerializeField] private TemporalActor[] _worldActors = Array.Empty<TemporalActor>();
        [SerializeField] private SectorRoute _sector;
        [SerializeField] private TemporalDestructible _testTarget;
        [SerializeField] private ChronoEnergy _energy;
        [SerializeField] private Transform _rechargeStation;
        [SerializeField, Min(0.1f)] private float _rechargeRadius = 1.8f;

        private PlaygroundPlayer _player;
        private PlaygroundPlayer.Snapshot[] _playerFrames;
        private TemporalCollision _collision;
        private Vector2 _pendingLook;
        private bool _pendingJump;
        private bool _pendingFire;
        private bool _pendingReload;
        private bool _pendingMelee;
        private WeaponSlotInput _pendingWeapon;
        private bool _pendingRecharge;
        private bool _playerChangedBetweenSteps;
        private bool _restartRequested;
        // A forward tick captures pending mutations. Entering reverse playback discards them.
        private bool _worldChangedBetweenSteps;
        private bool _blockJumpHold;
        private bool _blockFireHold;
        private int _tapRemaining;
        private const int TapWindow = 6; // 50ms of player time at 120Hz; never consumes a cooldown.
        private int _exhaustedButtons;
        private double _projectileCredit;
        private TemporalProjectileEmitter _playerProjectiles;

        private RunProgression _progression;
        private RecallEchoPresentation.Snapshot[] _echoFrames;
        private long _abilityPlayerStart;
        private long _abilityWorldStart;
        private Vector3 _abilityOrigin;
        private bool _rewardSelection;

        [SerializeField] private bool _useSecurityGoap = true;
        private SecurityGoapPlanner _securityGoap;
        internal bool UsesSecurityGoap
        {
            get => _useSecurityGoap;
            set => _useSecurityGoap = value;
        }

        internal SecurityGoapPlanner SecurityGoap => _securityGoap ??= new SecurityGoapPlanner();

        private TemporalSoundTransport _soundTransport;
        internal TemporalSoundTransport SoundTransport
        {
            get
            {
                if (_soundTransport == null)
                {
                    _soundTransport = gameObject.AddComponent<TemporalSoundTransport>();
                    _soundTransport.Bind(this);
                }
                return _soundTransport;
            }
        }

        private void OnDestroy() => _securityGoap?.Dispose();

        internal event Action<TemporalMode> ModeChanged;
        internal event Action<TemporalMode, Vector3> AbilityStarted;
        internal event Action<TemporalMode, Vector3> AbilityCompleted;
        internal event Action<TemporalMode, Vector3> RewindEnded;
        internal event Action<Vector3, int> DirectionalDamage;
        internal event Action<Vector3, int> DirectionalShieldDamage;
        internal float EnemyShieldDamageScale => 1f + (_progression?.Build.Bonus(UpgradeId.ShieldBreaker) ?? 0f);
        internal enum PickupCue : byte { Recovery, Credit }
        internal event Action<int, float> RecoveryCollected;
        internal event Action<PickupCue> PickupConfirmed;

        internal void ConfirmRecovery(int healing, float chrono)
        {
            RecoveryCollected?.Invoke(healing, chrono);
            PickupConfirmed?.Invoke(PickupCue.Recovery);
        }

        // Cash Flow still updates the healing HUD, but one coin plays one cue,
        // never the normal healing pickup cue on top of it.
        internal void ConfirmCreditPickup(int healing)
        {
            if (healing > 0) RecoveryCollected?.Invoke(healing, 0f);
            PickupConfirmed?.Invoke(PickupCue.Credit);
        }
        internal event Action<ProjectileImpact> ProjectileHit;
        internal event Action<ICombatDamageable, Vector3, DamageResult, bool, Color> DamageConfirmed;
        internal event Action<Vector3> AuditorCharging;
        internal event Action<FieldCue, Vector3> FieldSound;
        internal event Action<WeaponDefinition, Vector3, bool> GuardWeaponSound;
        internal event Action<WeaponModContact> WeaponModContact;
        internal event Action<ArcCue, Vector3> ArcCuePlayed;

        internal void PublishArcCue(ArcCue cue, Vector3 point) => ArcCuePlayed?.Invoke(cue, point);

        internal ArcPose ReadArcPose(int ticksBack)
        {
            var at = Math.Max(PlayerTimeline.Oldest, PlayerTimeline.Cursor - Math.Max(0, ticksBack));
            ref readonly var record = ref _playerFrames[PlayerTimeline.Slot(at)];
            return _player.CameraRig.ReadArcPose(record.Motor.Position, record.Camera);
        }

        internal void PublishWeaponModContact(in WeaponModContact contact) => WeaponModContact?.Invoke(contact);

        internal void Sound(FieldCue cue, Vector3 position)
        {
            FieldSound?.Invoke(cue, position);
        }

        internal void PlayGuardWeapon(WeaponDefinition weapon, Vector3 position, bool reload)
        {
            GuardWeaponSound?.Invoke(weapon, position, reload);
        }

        internal TemporalProjectileEmitter PlayerProjectiles => _playerProjectiles;
        internal WeaponModEffects WeaponModEffects { get; private set; }
        internal bool ReducedMotion => _player.ReducedMotion;
        internal bool RewardSelection => _rewardSelection;
        internal bool GameplayAudioSuspended => _rewardSelection || VendingOpen || _sector?.Transferring == true || _sector?.Finished == true;
        internal bool VendingOpen => _sector?.VendingOpen == true;
        internal string VendingHint => _sector?.VendingHint ?? string.Empty;
        internal WeaponInstance HoveredWeapon => _sector?.HoveredWeapon;
        internal string LootHint => _sector == null ? string.Empty : _sector.LootHint;
        internal IReadOnlyList<TemporalActor> WorldActors => _worldActors;
        internal int DynamicColliderCount => _collision?.Count ?? 0;
        internal SecurityEnemy[] CurrentEnemies => _sector != null ? _sector.Current.Enemies : Array.Empty<SecurityEnemy>();
        internal ExecutorBossController CurrentBoss => _sector?.Current.Boss;

        internal ChronoEnergy Energy => _energy;
        internal float EnergyCost => ModeCost(Mode);

        private float ModeCost(TemporalMode mode) => _energy?.Cost(mode) ?? 0f;
        internal Ray PlayerAim => _player.AimRay;
        internal PlaygroundPlayer ControlledPlayer => _player;
        internal void CompleteExecutorPhase(ExecutorPhase phase) => _sector?.CompleteExecutorPhase(phase);
#if UNITY_EDITOR
        internal bool ExecutorTestInvulnerable { get; set; }
#endif
        internal CapsuleCollider PlayerCapsule => _player.Capsule;
        internal bool HasLivingPlayer => _player.Combat is { Alive: true, GameOver: false };
        internal bool CanRecharge => _rechargeStation != null && (_rechargeStation.position - _player.transform.position).sqrMagnitude <= _rechargeRadius * _rechargeRadius;
        internal bool RecoveryAvailable => _player.Combat is { Alive: false, GameOver: false } && (CanRecover(TemporalMode.Reset) || CanRecover(TemporalMode.Recall));

        internal TemporalTimeline PlayerTimeline { get; private set; }
        internal TemporalTimeline WorldTimeline { get; private set; }
        internal TemporalMode Mode { get; private set; }
        internal bool IsRewinding => IsPlayerProtected || WorldTimeline?.Direction == TemporalDirection.Reverse;
        internal bool IsPlayerProtected => PlayerTimeline?.Direction == TemporalDirection.Reverse;
        internal bool CanDamageWorld => !_rewardSelection && !VendingOpen && _sector?.Transferring != true && _sector?.Finished != true && WorldTimeline?.Direction == TemporalDirection.Forward && _player.Combat?.GameOver != true;
        internal bool CanAffectWorld => !IsPlayerProtected && CanDamageWorld;
        internal long SimulationTick { get; private set; }
        internal int PlayerSteps { get; private set; }
        internal int WorldSteps { get; private set; }
        internal int WorldActorCount => _worldActors.Length + (_playerProjectiles != null ? 1 : 0);
        internal int DynamicOverlaps => _collision?.OverlapCount ?? 0;
        internal int PhasedColliders => _collision?.PhasedCount ?? 0;

        internal void Initialize(PlaygroundPlayer player)
        {
            _player = player;
            _energy?.ResetRun();
            PlayerTimeline = new TemporalTimeline(_historySeconds);
            WorldTimeline = new TemporalTimeline(_historySeconds);
            SetTimelineRates();
            _playerFrames = new PlaygroundPlayer.Snapshot[PlayerTimeline.Capacity];
            if (_sector != null)
            {

                _progression = _sector.Progression;
                if (_progression != null)
                {
                    _progression.Initialize(this, player);
                    _echoFrames = new RecallEchoPresentation.Snapshot[WorldTimeline.Capacity];
                }

                _worldActors = _sector.Prepare(this, player);
            }

            foreach (var actor in _worldActors)
            {
                actor.Initialize(WorldTimeline.Capacity);
            }

            if (player.Combat != null)
            {
                var pool = new GameObject("Player Projectile Pool");
                pool.transform.SetParent(transform, false);
                _playerProjectiles = pool.AddComponent<TemporalProjectileEmitter>();
                _playerProjectiles.ConfigurePlayerPool(this, player.Combat.Weapon.ProjectileCapacity);
                _playerProjectiles.Initialize(WorldTimeline.Capacity);
                WeaponModEffects = new WeaponModEffects(this, WorldTimeline.Capacity);
            }

            _collision = new TemporalCollision(player.GetComponent<CapsuleCollider>(), _worldActors);
            player.SetTemporalCollision(_collision);
            Physics.SyncTransforms();
            CaptureBaseline();
            _sector?.StartRun();
        }

        internal bool Advance(double elapsed, in TemporalInput sample)
        {
            PlayerSteps = 0;
            WorldSteps = 0;
            var input = sample.Focused ? sample : default;
            _exhaustedButtons &= input.Selection.Held & ~input.Selection.Released;

            // Keep F5 for testing and fallback scenes, but let a managed
            // shift offer the terminal choices instead of skipping its results.
            var legacyReset = input.DebugReset && !(_sector?.UsesTerminalResults == true &&
                (_sector.Finished || _player.Combat?.GameOver == true));
            if (legacyReset || _restartRequested)
            {
                _restartRequested = false;
                if (_sector != null)
                {
                    _sector.Restart();
                }
                else
                {
                    Restart();
                }

                _exhaustedButtons = input.Selection.Held;
                return false;
            }

            if (_rewardSelection || VendingOpen || _player.Combat?.GameOver == true || _sector?.Finished == true || _sector?.Transferring == true)
            {
                return false;
            }

            var realElapsed = Math.Max(0d, elapsed);
            var wasDead = _player.Combat is { Alive: false };
            if (wasDead && !IsPlayerProtected) PinFatalFrame();
            if (!sample.Focused)
            {
                // A background-enabled shift runs the same simulation with neutral controls.
                // No command or rewind may survive the window losing ownership of input.
                ReleaseWindowInput();
                if (!ShiftSettings.AllowsSimulation(false))
                {
                    _player.Combat?.Weapon.AdvanceAim((float)realElapsed, false, true);
                    ResolveRecovery();
                    return false;
                }
            }

            // ChangeMode already discards the old timeline's buffered commands. The
            // just-sampled look and fresh edges belong to the new frame, not to playback.
            // The destructible training target has no equipped combat component.
            // Preserve its explicit one-frame release lock without delaying the real loadout.
            bool legacyLatch = _player.Combat == null && IsPlayerProtected && input.FirePressed;
            ChangeMode(SelectMode(input.Selection));
            var acceptsInput = sample.Focused && !wasDead && !IsPlayerProtected && !legacyLatch;
            if (!input.FireHeld || input.FirePressed) _blockFireHold = false;
            if ((!acceptsInput || !CanAffectWorld) && input.FireHeld) _blockFireHold = true;
            if (!input.JumpHeld)
            {
                _blockJumpHold = false;
            }
            else if (!acceptsInput && input.JumpPressed)
            {
                _blockJumpHold = true;
            }

            var deadAir = _sector?.Current.DeadAir;
            var beatGun = deadAir?.Active == true || _player.Combat?.Weapon.HasBeatGun == true;
            if (acceptsInput)
            {
                _pendingLook += input.Look;
                _pendingJump |= input.JumpPressed;
                _pendingFire |= !beatGun && CanAffectWorld && input.FirePressed;
                _pendingReload |= !beatGun && CanAffectWorld && input.ReloadPressed;
                _pendingMelee |= !beatGun && CanAffectWorld && input.MeleePressed;
                if (!beatGun && input.WeaponSelection != WeaponSlotInput.None && Mode != TemporalMode.Override)
                {
                    _pendingWeapon = input.WeaponSelection;
                }
                _pendingRecharge |= CanAffectWorld && input.RechargePressed;
            }

            elapsed = Math.Min(realElapsed, MaxFrameTime);
            var realPerSimulatedSecond = elapsed > 0d ? realElapsed / elapsed : 1d;
            AdvanceModes(elapsed, realPerSimulatedSecond, input);
            if (beatGun && acceptsInput && deadAir != null && (input.ReloadPressed || input.FirePressed))
            {
                var dsp = AudioSettings.dspTime;
                var manual = input.ReloadPressed && deadAir.RequestReload(dsp);
                if (!manual && input.FirePressed) deadAir.Fire(dsp, _player.AimRay);
            }
            // Never advance door/reward state or clear a rewindable history
            // while the player is still down. Resume on the actual recovery tick.
            if (_sector != null && _player.Combat?.Alive != false)
            {
                var room = _sector.Current;
                var state = room.State;
                _sector.Advance(realElapsed, acceptsInput && CanAffectWorld && input.InteractPressed);
                if (room.State != state)
                {
                    _exhaustedButtons |= input.Selection.Held;
                }
            }

            ResolveRecovery();
            Present();
            return acceptsInput;
        }

        private TemporalMode SelectMode(TemporalSelection selection)
        {
            if (_sector?.InPassage == true)
            {
                return TemporalMode.Normal;
            }

            var excluded = _exhaustedButtons;
            while (true)
            {
                var mode = selection.Preferred(excluded);
                var unavailable = mode switch
                {
                    TemporalMode.Reset => Mode != TemporalMode.Reset && PlayerTimeline.AtStart && WorldTimeline.AtStart && !_worldChangedBetweenSteps && !_playerChangedBetweenSteps,
                    TemporalMode.Override => WorldTimeline.AtStart && !_worldChangedBetweenSteps,
                    TemporalMode.Recall => PlayerTimeline.AtStart && !_playerChangedBetweenSteps,
                    _ => false
                };

                if (mode != TemporalMode.Normal)
                {
                    unavailable |= _energy?.Empty == true || (_player.Combat is { Alive: false } && !CanRecover(mode));
                }

                if (!unavailable)
                {
                    return mode;
                }

                var button = 1 << (int)mode;
                excluded |= button;
                if (mode != TemporalMode.Reset || _energy?.Empty == true)
                {
                    _exhaustedButtons |= button;
                }
            }
        }

        private void ChangeMode(TemporalMode mode, TemporalExitReason reason = TemporalExitReason.Input)
        {
            if (mode == Mode)
            {
                return;
            }

            var previousMode = Mode;
            var origin = _abilityOrigin;
            var restoredTicks = previousMode switch
            {
                TemporalMode.Reset => Math.Max(_abilityPlayerStart - PlayerTimeline.Cursor, _abilityWorldStart - WorldTimeline.Cursor),
                TemporalMode.Override => _abilityWorldStart - WorldTimeline.Cursor,
                TemporalMode.Recall => _abilityPlayerStart - PlayerTimeline.Cursor,
                _ => 0L
            };
            var playerWasReversing = IsPlayerProtected;
            var worldWasReversing = WorldTimeline.Direction == TemporalDirection.Reverse;
            var playerReverses = mode == TemporalMode.Reset || mode == TemporalMode.Recall;
            var worldReverses = mode == TemporalMode.Reset || mode == TemporalMode.Override;

            // Commit the departing mode before any new rewind can read from these groups.
            if (playerWasReversing)
            {
                PlayerTimeline.CommitBranch();
            }

            if (worldWasReversing)
            {
                WorldTimeline.CommitBranch();
            }

            Mode = mode;
            if (playerReverses)
            {
                PlayerTimeline.BeginReverse();
                if (_playerChangedBetweenSteps)
                {
                    RestorePlayer();
                }
            }

            if (worldReverses)
            {
                WorldTimeline.BeginReverse();
                _projectileCredit = 0d;
                if (_worldChangedBetweenSteps)
                {
                    // A hit between world ticks is newer than the current world snapshot.
                    RestoreWorld();
                }
            }

            SetTimelineRates();

            if (playerWasReversing != playerReverses)
            {
                ClearPendingInput();
                _player.SetPlayback(playerReverses);
            }

            if (worldReverses || worldWasReversing)
            {
                _pendingFire = _pendingReload = _pendingMelee = _pendingRecharge = false;
                _pendingWeapon = WeaponSlotInput.None;
                _tapRemaining = 0;
            }

            Physics.SyncTransforms();
            _collision.Refresh(worldReverses);
            _sector?.CountMode(mode);
            _soundTransport?.ModeChanged();
            ModeChanged?.Invoke(mode);

            // A direct switch between rewinds discards completion effects from the departing activation.
            var naturalEnd = reason is TemporalExitReason.Input or TemporalExitReason.EnergyDepleted or TemporalExitReason.HistoryStart;
            if (naturalEnd && !playerReverses && !worldReverses && HasLivingPlayer && restoredTicks > 0)
            {
                // In Override only the world moved backwards, so the endpoint is where
                // the live player stands when the world resumes, not the activation origin.
                RewindEnded?.Invoke(previousMode, _player.transform.position);
                if (restoredTicks * TemporalTimeline.TickDuration + 0.000001d >= _minimumRestoredHistory)
                    AbilityCompleted?.Invoke(previousMode, origin);
            }

            if (mode != TemporalMode.Normal)
            {
                _abilityPlayerStart = PlayerTimeline.Cursor;
                _abilityWorldStart = WorldTimeline.Cursor;
                _abilityOrigin = _player.transform.position;
                AbilityStarted?.Invoke(mode, _abilityOrigin);
            }
        }

        private void SetTimelineRates()
        {
            PlayerTimeline.SetRate(Mode switch
            {
                TemporalMode.Reset => _rewindRate,
                TemporalMode.Recall => _recallRate,
                _ => _playerForwardRate
            });
            WorldTimeline.SetRate(Mode switch
            {
                TemporalMode.Reset => _rewindRate,
                TemporalMode.Override => _overrideRate,
                TemporalMode.BulletTime => _bulletTimeRate,
                _ => _worldForwardRate
            });
        }

        private void SeekReset(double elapsed)
        {
            var playerStart = PlayerTimeline.Cursor;
            var worldStart = WorldTimeline.Cursor;
            if (WorldTimeline.MoveBack(elapsed, WorldTimeline.Rate))
            {
                RestoreWorld();
            }

            if (PlayerTimeline.MoveBack(elapsed, PlayerTimeline.Rate))
            {
                RestorePlayer();
            }

            PlayerSteps += (int)(playerStart - PlayerTimeline.Cursor);
            WorldSteps += (int)(worldStart - WorldTimeline.Cursor);
            if (PlayerSteps > 0 || WorldSteps > 0)
            {
                Physics.SyncTransforms();
                _collision.Refresh(true);
            }
        }

        private void AdvanceModes(double elapsed, double realPerSimulatedSecond, in TemporalInput input)
        {
            while (Mode != TemporalMode.Normal)
            {
                var mode = Mode;
                var availableHistory = mode switch
                {
                    TemporalMode.Reset => Math.Max(PlayerTimeline.TimeToStart, WorldTimeline.TimeToStart),
                    TemporalMode.Override => WorldTimeline.TimeToStart,
                    TemporalMode.Recall => PlayerTimeline.TimeToStart,
                    _ => double.PositiveInfinity
                };
                var unitsPerSecond = mode == TemporalMode.BulletTime ? realPerSimulatedSecond : mode == TemporalMode.Override ? WorldTimeline.Rate : PlayerTimeline.Rate;
                var costPerSecond = ModeCost(mode) * unitsPerSecond;
                var affordable = _energy?.Affordable(costPerSecond) ?? double.PositiveInfinity;
                var priceWindow = _energy?.TimeUntilPriceChange(mode,costPerSecond) ?? double.PositiveInfinity;
                var slice = Math.Max(0d, Math.Min(priceWindow,Math.Min(elapsed, Math.Min(availableHistory, affordable))));

                _energy?.Spend(slice * costPerSecond);
                if (mode == TemporalMode.Reset)
                {
                    SeekReset(slice);
                }
                else
                {
                    RunSchedule(slice, input);
                }

                var atStart = mode == TemporalMode.Override && WorldTimeline.AtStart || mode == TemporalMode.Recall && PlayerTimeline.AtStart;
                if (_energy?.Empty != true && !atStart)
                {
                    if (slice >= elapsed || mode == TemporalMode.Reset)
                    {
                        return;
                    }

                    elapsed -= slice;
                    continue;
                }

                _exhaustedButtons |= 1 << (int)mode;
                elapsed = Math.Max(0d, elapsed - slice);
                var reason = _energy?.Empty == true ? TemporalExitReason.EnergyDepleted : TemporalExitReason.HistoryStart;
                ChangeMode(SelectMode(input.Selection), reason);
            }

            RunSchedule(elapsed, input);
        }

        internal bool CanRecover(TemporalMode mode) => CanRecover(mode, false);

        private bool CanRecover(TemporalMode mode, bool ignoreEnergy)
        {
            if ((mode != TemporalMode.Reset && mode != TemporalMode.Recall) || _energy == null || (!ignoreEnergy && _energy.Empty))
            {
                return false;
            }

            var preview = mode == Mode ? PlayerTimeline.PreviewFraction : 0f;
            var range = PlayerTimeline.Cursor - PlayerTimeline.Oldest;
            var distance = ignoreEnergy ? double.PositiveInfinity : _energy.Affordable(_energy.Cost(mode));
            var steps = (long)Math.Min(range, Math.Floor(distance / TemporalTimeline.TickDuration + preview + 0.00001d));
            var oldest = Math.Max(PlayerTimeline.Oldest, PlayerTimeline.Cursor - steps);
            for (var tick = PlayerTimeline.Cursor; tick >= oldest; tick--)
            {
                if (_playerFrames[PlayerTimeline.Slot(tick)].Combat.HitPoints > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private void ResolveRecovery()
        {
            if (_player.Combat is not { Alive: false, GameOver: false } combat)
            {
                return;
            }

            // Lack of reachable history alone must not spend the legendary.
            var energyPrevents = _progression?.Build.LastResortAvailable == true && _energy != null && !RecoveryAvailable &&
                (_energy.Empty || CanRecover(TemporalMode.Reset,true) || CanRecover(TemporalMode.Recall,true));
            if (combat.TryLastResort(energyPrevents))
            {
                ChangeMode(TemporalMode.Normal, TemporalExitReason.Service);
                ClearPendingInput();
                InvalidatePlayerFrame(); // Charge sits in the run ledger. Never clear live enemy/projectile history here.
                _player.SetGameOver(false);
                return;
            }
            if (!RecoveryAvailable)
            {
                combat.EndRecovery();
            }

            if (combat.GameOver)
            {
                ChangeMode(TemporalMode.Normal, TemporalExitReason.GameOver);
                ClearPendingInput();
                _player.SetGameOver(true);
            }
        }

        private void PinFatalFrame()
        {
            // Damage can land after the player interval or between calls to Advance.
            // Record just this fatal boundary, not a series of later dead snapshots.
            if (_playerChangedBetweenSteps)
            {
                _playerFrames[PlayerTimeline.RecordNext()] = _player.Capture();
                _playerChangedBetweenSteps = false;
            }
            PlayerTimeline.DiscardForwardCredit();
            WorldTimeline.DiscardForwardCredit();
            _projectileCredit = 0d;
        }

        private void RunSchedule(double elapsed, in TemporalInput input)
        {
            // Wait with both authoritative histories pinned; UI and input remain live.
            // Recall may still progress the independent world while actually rewinding.
            if (_player.Combat is { Alive: false } && !IsPlayerProtected) return;
            PlayerTimeline.Accumulate(elapsed);
            WorldTimeline.Accumulate(elapsed);
            var projectilesAdvance = _playerProjectiles != null && CanDamageWorld;
            if (projectilesAdvance)
            {
                _projectileCredit += elapsed * TemporalTimeline.TicksPerSecond;
            }

            var look = Vector2.zero;
            if (!IsPlayerProtected && PlayerTimeline.StepsDue > 0)
            {
                look = _pendingLook / PlayerTimeline.StepsDue;
                _pendingLook = Vector2.zero;
            }

            while (PlayerTimeline.StepDue || WorldTimeline.StepDue || (projectilesAdvance && _projectileCredit + 0.00001d >= 1d))
            {
                var playerTime = PlayerTimeline.StepDue ? PlayerTimeline.NextStepOffset : double.PositiveInfinity;
                var worldTime = WorldTimeline.StepDue ? WorldTimeline.NextStepOffset : double.PositiveInfinity;
                var projectileTime = projectilesAdvance && _projectileCredit + 0.00001d >= 1d ? (1d - _projectileCredit) * TemporalTimeline.TickDuration : double.PositiveInfinity;
                var nextTime = Math.Min(projectileTime, Math.Min(playerTime, worldTime)) + SimultaneousTickTolerance;
                var stepWorld = worldTime <= nextTime;
                var stepPlayer = playerTime <= nextTime;
                var recordWorld = stepWorld && WorldTimeline.Direction == TemporalDirection.Forward;
                SimulationTick++;

                // Advance existing bolts before the player can launch a new one at this instant.
                if (projectileTime <= nextTime)
                {
                    _projectileCredit = Math.Max(0d, _projectileCredit - 1d);
                    _worldChangedBetweenSteps |= _playerProjectiles.ActiveCount > 0;
                    var projectileRate = Mode == TemporalMode.BulletTime
                        ? Mathf.Lerp(WorldTimeline.Rate, 1f, 0.5f)
                        : 1f;
                    _playerProjectiles.Simulate(Step * projectileRate);
                }

                if (stepWorld)
                {
                    WorldSteps++;
                    if (recordWorld)
                    {
                        SimulateWorld();
                    }
                    else
                    {
                        WorldTimeline.StepBack();
                        RestoreWorld();
                    }

                    Physics.SyncTransforms();
                    _collision.Refresh(WorldTimeline.Direction == TemporalDirection.Reverse);
                }

                if (stepPlayer)
                {
                    PlayerSteps++;
                    if (IsPlayerProtected)
                    {
                        PlayerTimeline.StepBack();
                        RestorePlayer();
                    }
                    else
                    {
                        if (_player.Combat?.Alive != false)
                        {
                            _player.Combat?.SimulateShield(Step);
                            _player.Combat?.Weapon.RecoverHipfire(Step);
                            _progression?.PlayerEffects.Simulate(Step, Mode != TemporalMode.Override);
                            PreparePlayerCombat(input.AimHeld);
                            var weapon = _player.Combat?.Weapon;
                            _player.Simulate(input.Move * (weapon?.AimMovement ?? 1f), look * (weapon?.AimSensitivity ?? 1f), _pendingJump, input.JumpHeld && !_blockJumpHold, Step);
                            _progression?.ResolvePerkLanding(_player, CanAffectWorld);
                            SimulatePlayerCombat(input.FireHeld && !_blockFireHold);
                        }

                        _pendingJump = false;
                        _pendingFire = false;
                        _pendingReload = false;
                        _pendingMelee = false;
                        _pendingWeapon = WeaponSlotInput.None;
                        _pendingRecharge = false;
                        _playerFrames[PlayerTimeline.RecordNext()] = _player.Capture();
                        _playerChangedBetweenSteps = false;
                    }

                    _collision.Refresh(WorldTimeline.Direction == TemporalDirection.Reverse);
                }

                if (recordWorld)
                {
                    CaptureWorld(WorldTimeline.RecordNext());
                }
                if (_player.Combat is { Alive: false } && !IsPlayerProtected)
                {
                    PinFatalFrame();
                    return;
                }
            }
        }

        private void SimulateWorld()
        {
            foreach (var actor in _worldActors)
            {
                if (actor is ArenaMechanism)
                {
                    actor.Simulate(Step);
                }
            }

            Physics.SyncTransforms();
            _progression?.SimulateWorld(Step);
            if (CanDamageWorld)
            {
                _playerProjectiles?.SimulateArc(Step);
                WeaponModEffects?.Simulate(Step);
            }
            foreach (var actor in _worldActors)
            {
                if (actor is not ArenaMechanism)
                {
                    actor.Simulate(Step);
                }
            }
        }

        private void PreparePlayerCombat(bool aimHeld)
        {
            _player.Motor.SetEncounterAttachmentLock(CurrentBoss?.BlocksPlayerAttachment == true);
            if (_player.Combat is not { } combat)
            {
                return;
            }

            var weapon = combat.Weapon;
            if (combat.Knife.Begin(_pendingMelee, CanAffectWorld))
            {
                weapon.CancelHandling();
            }

            var handlingBlocked = combat.Knife.Active || !CanAffectWorld || _pendingReload ||
                _pendingWeapon != WeaponSlotInput.None || _player.Motor.Transitioning;
            var cyclePosePending = _player.WeaponView?.IsActionCyclePosePending(weapon.ActiveDefinition?.Id) == true;
            weapon.AdvanceAimFromDirector(Step, aimHeld, handlingBlocked, cyclePosePending);
        }

        private void SimulatePlayerCombat(bool fireHeld)
        {
            if (_sector?.Current.DeadAir?.Active == true) return;
            if (_player.Combat != null)
            {
                if (_pendingRecharge && CanAffectWorld && CanRecharge)
                {
                    _energy.Recharge();
                }

                var knife = _player.Combat.Knife;
                var swinging = knife.Active;
                knife.Advance(Step, CanAffectWorld, _player.AimRay, this, _progression?.PlayerEffects);
                if (swinging)
                {
                    _tapRemaining = 0;
                    return;
                }

                var weapon = _player.Combat.Weapon;
                bool cancel = !CanAffectWorld || _pendingReload || _pendingWeapon != WeaponSlotInput.None ||
                    weapon.IsSwitching || weapon.IsReloading || weapon.IsCycling;
                if (cancel) _tapRemaining = 0;
                else if (_pendingFire && weapon.CanDeferTap(TapWindow * TemporalTimeline.TickDuration))
                    _tapRemaining = TapWindow;

                // A single short grace period, bounded by the actual cooldown. Consume
                // on the first ready tick even when the projectile pool refuses the action.
                bool tap = _pendingFire || _tapRemaining > 0;
                if (_tapRemaining > 0) _tapRemaining--;
                var generation = _playerProjectiles.Generation;
                weapon.Simulate(TemporalTimeline.TickDuration, tap, _pendingReload, CanAffectWorld, _player.AimRay, _player.AimUp, _playerProjectiles, Mode, _pendingWeapon, fireHeld, _player.CameraRig, _player.WeaponView);
                if (_tapRemaining > 0 && (!weapon.CanDeferTap(TapWindow * TemporalTimeline.TickDuration) ||
                    generation != _playerProjectiles.Generation))
                    _tapRemaining = 0;
                _worldChangedBetweenSteps |= generation != _playerProjectiles.Generation;
                return;
            }

            if (_pendingFire && CanAffectWorld)
            {
                Physics.SyncTransforms();
                _worldChangedBetweenSteps |= _testTarget != null && _testTarget.TryHit(_player.AimRay);
                _player.ConfirmLegacyShot();
            }
        }

        internal DamageResult DamageTarget(ICombatDamageable target, Collider hit, float amount, out bool weakPoint, bool melee = false, Vector3? point = null, Color? tint = null, bool directKnife = false)
            => DamageTargetResolved(target, hit, amount, out weakPoint, out _, melee, point, tint, directKnife);

        internal DamageResult DamageBallisticTarget(ICombatDamageable target, Collider hit, float amount, Vector3 point,
            Vector3 travel, float shieldDamageScale, out bool weakPoint, out float stockAmount)
            => DamageTargetResolved(target, hit, amount, out weakPoint, out stockAmount,
                point: point, ballisticTravel: travel, shieldDamageScale: shieldDamageScale);

        private DamageResult DamageTargetResolved(ICombatDamageable target, Collider hit, float amount,
            out bool weakPoint, out float stockAmount, bool melee = false, Vector3? point = null, Color? tint = null,
            bool directKnife = false, Vector3? ballisticTravel = null, float shieldDamageScale = 1f)
        {
            weakPoint = false;
            stockAmount = 0f;
            if (!CanDamageWorld)
            {
                return default;
            }

            DamageResult damage;
            if (ballisticTravel is { } travel && point is { } impact && target is SecurityEnemy enemyTarget)
            {
                var bonus = _progression?.Build.Bonus(UpgradeId.RearOffice) ?? 0f;
                damage = enemyTarget.HitBallistic(hit, amount, impact, travel, bonus, shieldDamageScale, _player.ReducedMotion,
                    out weakPoint, out stockAmount);
            }
            else
            {
                damage = target.Hit(hit, amount, _player.ReducedMotion, out weakPoint);
                stockAmount = damage.PreciseAmount;
            }
            _worldChangedBetweenSteps |= damage.Amount > 0;
            if (damage.Amount > 0)
            {
                if (target is ExecutorBossController executor && point.HasValue) executor.PlaceHitEffect(point.Value);
                DamageConfirmed?.Invoke(target, point ?? hit.bounds.center, damage, weakPoint,
                    target is ExecutorBossController boss && boss.State.ArmoredHit ? new Color(.67f, .71f, .75f) : tint ?? Color.white);
            }

            if (melee && damage.Amount > 0 && !IsPlayerProtected)
            {
                if (directKnife)
                    _progression?.PlayerEffects.ConfirmDirectKnifeContact(target.RewardId, _player.Combat?.Health);
                else
                    _progression?.PlayerEffects.ConfirmMeleeContact();
                _playerChangedBetweenSteps = true;
            }

            if (damage.Killed)
            {
                if (directKnife && target is (SecurityEnemy or ExecutorBossController or MeridianRegistrar) && !IsPlayerProtected &&
                    _player.Combat?.GrantKnifeKillShield(target.RewardId) == true)
                    InvalidatePlayerFrame();

                var reward = target switch
                {
                    ExecutorBossController boss => boss.KillEnergy,
                    SecurityEnemy enemy when _sector?.Generated == true => _sector.KillEnergy(enemy.Kind),
                    _ => (float?)null
                };
                var bonus = melee ? _progression?.Build.Bonus(UpgradeId.BloodBattery) ?? 0f : 0f;
                var first = _energy?.Reward(target.RewardId, reward, bonus) == true;
                if (melee && first && _progression != null)
                {
                    var heal = Mathf.RoundToInt(_progression.Build.Bonus(UpgradeId.SurgicalStrike));
                    if (heal > 0)
                    {
                        _player.Combat.Health.Restore(_player.Combat.Health.Current + heal);
                    }
                }
            }

            return damage;
        }

        internal void StartAuditorCharge(Vector3 origin)
        {
            AuditorCharging?.Invoke(origin);
        }

        internal void PublishImpact(in ProjectileImpact impact)
        {
            ProjectileHit?.Invoke(impact);
        }

        internal bool CanDamagePlayer => CanAffectWorld && HasLivingPlayer && (_sector == null || _sector.Current.State != EncounterState.Active || _sector.Current.Boss != null || _sector.Current.LivingEnemies > 0);

        internal bool DamagePlayer(int amount, Vector3? source = null)
        {
#if UNITY_EDITOR
            if (ExecutorTestInvulnerable) return false;
#endif
            if (!CanDamagePlayer)
            {
                return false;
            }

            var health = _player.Combat.Health;
            var previous = health.Current;
            if (!_player.Combat.TakeDamage(amount))
            {
                return false;
            }

            _playerChangedBetweenSteps = true;
            var shieldDamage = _player.Combat.LastShieldDamage;
            var healthDamage = previous - health.Current;
            _player.CameraRig.KickFromDamage(shieldDamage + healthDamage, source);
            if (source.HasValue)
            {
                if (shieldDamage > 0) DirectionalShieldDamage?.Invoke(source.Value, shieldDamage);
                if (healthDamage > 0) DirectionalDamage?.Invoke(source.Value, healthDamage);
            }

            return true;
        }

        private void RestorePlayer()
        {
            _player.Restore(_playerFrames[PlayerTimeline.Slot(PlayerTimeline.Cursor)]);
            _playerChangedBetweenSteps = false;
        }

        private void RestoreWorld()
        {
            var slot = WorldTimeline.Slot(WorldTimeline.Cursor);
            foreach (var actor in _worldActors)
            {
                actor.Restore(slot);
            }

            _playerProjectiles?.Restore(slot);
            WeaponModEffects?.Restore(slot);
            if (_progression != null)
            {
                _progression.RestoreWorld(_echoFrames[slot]);
            }

            _worldChangedBetweenSteps = false;
        }

        private void CaptureWorld(int slot)
        {
            foreach (var actor in _worldActors)
            {
                actor.Capture(slot);
            }

            _playerProjectiles?.Capture(slot);
            WeaponModEffects?.Capture(slot);
            if (_progression != null)
            {
                _echoFrames[slot] = _progression.Echo;
            }

            _worldChangedBetweenSteps = false;
        }

        // Cosmetic only: exact neighboring records from the player simulation, never
        // alternative history times. Callers must not use this sample to commit shots.
        internal bool TryReadWeaponHandlingRender(out WeaponHandlingRenderClock.Sample sample)
        {
            sample = default;
            var timeline = PlayerTimeline;
            var weapon = _player?.Combat?.Weapon;
            if (timeline == null || WorldTimeline == null || weapon == null || weapon.HasBeatGun ||
                IsRewinding || _rewardSelection || VendingOpen || _player.Suspended || _player.ReducedMotion ||
                _sector?.InPassage == true || _sector?.Transferring == true ||
                timeline.Direction != TemporalDirection.Forward || timeline.Count < 2 || timeline.AtStart ||
                _playerChangedBetweenSteps || Time.timeScale <= 0f)
                return false;
            var now = timeline.Cursor;
            ref readonly var historical = ref _playerFrames[timeline.Slot(now)].Combat.Weapon;
            ref readonly var previous = ref _playerFrames[timeline.Slot(now - 1)].Combat.Weapon;
            var live = weapon.Capture();
            if (live.ActiveSlot != historical.ActiveSlot || live.PrimaryId != historical.PrimaryId ||
                live.SecondaryId != historical.SecondaryId || live.AimBlend != historical.AimBlend ||
                live.ReloadRemaining != historical.ReloadRemaining ||
                live.Aiming != historical.Aiming || live.SwitchRemaining != historical.SwitchRemaining)
                return false;
            sample = WeaponHandlingRenderClock.Present(RenderHandling(previous, now - 1), RenderHandling(live, now),
                timeline.ForwardFraction, true, false);
            return sample.UsesAimHistory || sample.UsesReloadHistory;
        }

        private static WeaponHandlingRenderClock.Pose RenderHandling(in CombatWeapon.Snapshot state, long tick)
        {
            var active = state.Active;
            var cycling = active.ActionCycleRemaining > 0.000001d;
            var reloading = !cycling && active.ReloadRemaining > 0d;
            return new WeaponHandlingRenderClock.Pose(state.ActiveSlot == 0 ? state.PrimaryId : state.SecondaryId,
                state.ActiveSlot, tick, state.AimBlend, state.Aiming, reloading, cycling,
                state.SwitchRemaining > 0d, active.ReloadRemaining, active.ReloadDuration);
        }

        private void Present()
        {
            if (PlayerTimeline.PreviewFraction > 0f)
            {
                _player.Preview(_playerFrames[PlayerTimeline.Slot(PlayerTimeline.Cursor - 1)], PlayerTimeline.PreviewFraction);
            }
            else
            {
                _player.ClearPreview();
            }

            foreach (var actor in _worldActors)
            {
                actor.Present(WorldTimeline, Mode, !_player.ReducedMotion);
            }

            _playerProjectiles?.Present(WorldTimeline, Mode, !_player.ReducedMotion);
            WeaponModEffects?.Present();
        }

        internal void PresentPlayerTrace(LineRenderer trace)
        {
            const int spacing = 5;
            var samples = (int)Math.Min(12, 1 + (PlayerTimeline.Latest - PlayerTimeline.Cursor) / spacing);
            trace.enabled = Mode == TemporalMode.Recall && !_player.ReducedMotion && samples > 1;
            if (!trace.enabled)
            {
                return;
            }

            trace.positionCount = samples;
            for (var sample = 0; sample < samples; sample++)
            {
                var tick = PlayerTimeline.Cursor + sample * spacing;
                trace.SetPosition(sample, _playerFrames[PlayerTimeline.Slot(tick)].Motor.Position);
            }
        }

        internal void ReplaceEncounter(TemporalActor[] actors)
        {
            DetachEncounter();
            AttachEncounter(actors);
        }

        internal void DetachEncounter()
        {
            ClearEncounterHistory(true);
            foreach (var actor in _worldActors)
            {
                if (actor != _sector.EnemyProjectiles)
                {
                    actor.ReleaseHistory();
                }
            }

            _worldActors = Array.Empty<TemporalActor>();
            _collision.Release();
            _player.SetTemporalCollision(null);
            _collision = null;
            _progression?.RestoreWorld(default);
        }

        internal void AttachEncounter(TemporalActor[] actors)
        {
            _worldActors = actors;
            for (var index = 1; index < actors.Length; index++)
            {
                actors[index].Initialize(WorldTimeline.Capacity);
            }

            _collision = new TemporalCollision(PlayerCapsule, _worldActors);
            _player.SetTemporalCollision(_collision);
            RecordBaseline();
        }

        internal void SetTransfer(bool active)
        {
            if (active)
            {
                _soundTransport?.Clear();
                ChangeMode(TemporalMode.Normal, TemporalExitReason.Service);
                _player.Combat.Weapon.CancelCharge();
            }

            ClearPendingInput();
            _player.SetRewardSelection(active);
            if (active)
            {
                Cursor.visible = false;
            }
        }

        internal void CommitPlayerBaseline()
        {
            _playerFrames[0] = _player.Capture();
        }

        internal void SealHistory()
        {
            ClearEncounterHistory();
            RecordBaseline();
        }

        private void ClearEncounterHistory(bool releaseRecordedOwners = false)
        {
            ChangeMode(TemporalMode.Normal, TemporalExitReason.Service);
            ClearPendingInput();
            _projectileCredit = 0d;
            _playerProjectiles?.ClearProjectiles(releaseRecordedOwners);
            WeaponModEffects?.Clear(releaseRecordedOwners);
            _sector?.EnemyProjectiles.ClearProjectiles(releaseRecordedOwners);

            _soundTransport?.Clear();
            PlayerTimeline.Clear();
            WorldTimeline.Clear();
            SetTimelineRates();
            _playerChangedBetweenSteps = false;
        }

        private void RecordBaseline()
        {
            Physics.SyncTransforms();
            _collision.Refresh(false);
            CaptureBaseline();
        }

        internal void SetRewardSelection(bool active)
        {
            ClearPendingInput();
            _rewardSelection = active;
            if (active)
            {
                _player.Combat?.Weapon.AdvanceAim(1f, false, true);
            }

            _player.SetRewardSelection(active);
        }

        internal void InvalidateWorldFrame()
        {
            _worldChangedBetweenSteps = true;
        }

        internal void InvalidatePlayerFrame()
        {
            _playerChangedBetweenSteps = true;
        }

        internal void RequestRestart()
        {
            _restartRequested = true;
        }

        private void Restart()
        {
            ChangeMode(TemporalMode.Normal, TemporalExitReason.Service);
            ClearPendingInput();
            _blockJumpHold = _blockFireHold = false;
            _soundTransport?.Clear();
            PlayerTimeline.Clear();
            WorldTimeline.Clear();
            SetTimelineRates();
            SimulationTick = 0;
            _projectileCredit = 0d;
            _playerProjectiles?.ResetState();
            WeaponModEffects?.Clear(true);

            foreach (var actor in _worldActors)
            {
                actor.ResetState();
            }

            _energy?.ResetRun();
            _player.Combat?.ResetState();
            _player.SetGameOver(false);
            _player.ResetAtSpawn();
            _playerChangedBetweenSteps = false;
            Physics.SyncTransforms();
            _collision.Refresh(false);
            CaptureBaseline();
            Present();
        }

        private void CaptureBaseline()
        {
            _playerFrames[0] = _player.Capture();
            CaptureWorld(0);
        }

        internal void ReleaseWindowInput()
        {
            if (WorldTimeline == null) return;
            ChangeMode(TemporalMode.Normal, TemporalExitReason.FocusLost);
            RequireNewFirePress();
        }

        internal void RequireNewFirePress()
        {
            ClearPendingInput();
            _blockFireHold = true;
            _player.Input.SuppressFire();
        }

        private void ClearPendingInput()
        {
            _pendingLook = Vector2.zero;
            _tapRemaining = 0;
            _pendingJump = false;
            _pendingFire = false;
            _pendingReload = false;
            _pendingMelee = false;
            _pendingWeapon = WeaponSlotInput.None;
            _pendingRecharge = false;
        }
    }

    internal struct TemporalSelection
    {
        // Four mode IDs fit in four nibbles, with the most recent press in the low nibble.
        private int _order;

        internal int Held { get; private set; }
        internal int Released { get; private set; }

        internal void Press(TemporalMode mode)
        {
            if (mode == TemporalMode.Normal || (Held & (1 << (int)mode)) != 0)
            {
                return;
            }

            _order = (_order << 4) | (int)mode;
            Held |= 1 << (int)mode;
        }

        internal void Release(TemporalMode mode)
        {
            if (mode == TemporalMode.Normal)
            {
                return;
            }

            Released |= 1 << (int)mode;
            for (var shift = 0; shift < 16; shift += 4)
            {
                if (((_order >> shift) & 15) == (int)mode)
                {
                    var before = (1 << shift) - 1;
                    _order = (_order & before) | ((_order >> (shift + 4)) << shift);
                    Held &= ~(1 << (int)mode);
                    return;
                }
            }
        }

        internal void ClearReleases()
        {
            Released = 0;
        }

        internal TemporalMode Preferred(int excluded)
        {
            for (var order = _order; order != 0; order >>= 4)
            {
                var mode = order & 15;
                if ((excluded & (1 << mode)) == 0)
                {
                    return (TemporalMode)mode;
                }
            }

            return TemporalMode.Normal;
        }
    }

    internal readonly struct TemporalInput
    {
        internal Vector2 Move { get; }
        internal Vector2 Look { get; }
        internal bool JumpPressed { get; }
        internal bool JumpHeld { get; }
        internal bool FirePressed { get; }
        internal bool FireHeld { get; }
        internal bool ReloadPressed { get; }
        internal bool InteractPressed { get; }
        internal bool MeleePressed { get; }
        internal bool AimHeld { get; }
        internal bool RechargePressed { get; }
        internal WeaponSlotInput WeaponSelection { get; }
        internal TemporalSelection Selection { get; }
        internal bool DebugReset { get; }
        internal bool Focused => !_unfocused;

        private readonly bool _unfocused;

        internal TemporalInput(Vector2 move, Vector2 look, bool jumpPressed, bool jumpHeld, bool firePressed, TemporalSelection selection, bool debugReset = false, bool focused = true, bool fireHeld = false, bool reloadPressed = false, bool rechargePressed = false, WeaponSlotInput weaponSelection = WeaponSlotInput.None, bool interactPressed = false, bool meleePressed = false, bool aimHeld = false)
        {
            Move = move;
            Look = look;
            JumpPressed = jumpPressed;
            JumpHeld = jumpHeld;
            FirePressed = firePressed;
            FireHeld = fireHeld;
            ReloadPressed = reloadPressed;
            InteractPressed = interactPressed;
            MeleePressed = meleePressed;
            AimHeld = aimHeld;
            RechargePressed = rechargePressed;
            WeaponSelection = weaponSelection;
            Selection = selection;
            DebugReset = debugReset;
            _unfocused = !focused;
        }

        internal TemporalInput(Vector2 move, Vector2 look, bool jumpPressed, bool jumpHeld, bool firePressed, bool rewindHeld, bool debugReset)
            : this(move, look, jumpPressed, jumpHeld, firePressed, ResetSelection(rewindHeld), debugReset)
        {
        }

        private static TemporalSelection ResetSelection(bool held)
        {
            var selection = new TemporalSelection();
            if (held)
            {
                selection.Press(TemporalMode.Reset);
            }

            return selection;
        }
    }
}
