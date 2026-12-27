using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal sealed class CombatWeapon : MonoBehaviour
    {
        private GravityMotor _motor;
        private ulong _nextReloadAction;
        private HashSet<ulong> _completedReloadEffects;
        private const double Tolerance = 0.0000001d;
        private const float ActionCycleAimExit = 0.12f;
        internal const float ActionCycleLatch = 0.71f;

        [SerializeField] private WeaponDefinition _primary;
        [SerializeField] private bool _campaignReserve; // Opt-in standalone encounters use a normal magazine and replenishable reserve.
        [SerializeField] private LayerMask _hitLayers = Physics.DefaultRaycastLayers;
        [SerializeField, Min(1)] private int _projectileCapacity = 48;
        [SerializeField, Min(0.05f)] private float _switchSeconds = 0.3f;

        private readonly WeaponTuning _fallback = new();
        private readonly CameraRecoil _fallbackRecoil = new();
        private Snapshot _state;
        private WeaponDefinition _secondary;
        private RunUpgradeState _upgrades;
        private PlayerUpgradeEffects _effects;
        private bool _instanceLoadout;
        private WeaponInstance _first;
        private WeaponInstance _second;
        private WeaponDefinition _beatGun;
        private Snapshot _beforeBeatGun;
        private WeaponInstance _beforeBeatPrimary;
        private WeaponInstance _beforeBeatSecondary;

        internal bool HasBeatGun => _beatGun != null;
        internal bool HasUnlimitedMagazine => !HasBeatGun && ActiveSignature == WeaponSignature.UnlimitedAccess;
        internal WeaponSignature ActiveSignature => Instance(ActiveSlot)?.Signature ?? WeaponSignature.None;

        internal void BindMotor(GravityMotor motor) => _motor = motor;

        internal void CancelLegendaryTrigger()
        {
            ref var weapon = ref ActiveState();
            ResetHeldOrder(ref weapon);
            if (ActiveSignature == WeaponSignature.CompoundInterest) FinishCompoundHold(ref weapon);
        }

        internal bool TryUseLegendaryRemote(TemporalProjectileEmitter pool, Ray aim)
        {
            if (pool == null || HasBeatGun || IsSwitching || Instance(ActiveSlot) is not { } item) return false;
            return item.Signature is (WeaponSignature.RemoteApproval or WeaponSignature.CutTheCorner) &&
                pool.TryLegendaryRemote(item.Signature, aim, item.InstanceId);
        }

        internal event Action ShotFired;
        internal event Action ActionCycleClosed;
        internal event Action AutoFed;
        internal event Action EmptyTriggered;
        internal event Action CollectedWeapon;
        internal event Action SwitchStarted;

        internal int ActiveSlot => _state.ActiveSlot;
        internal WeaponDefinition ActiveDefinition => Definition(ActiveSlot);
        internal WeaponType ActiveType => ActiveDefinition?.Type ?? WeaponType.Carbine;
        internal string ActiveName => Name(ActiveSlot);
        internal bool HasSecondary => Definition(1) != null;
        internal bool IsSwitching => _state.SwitchRemaining > 0d;
        internal float SwitchProgress => IsSwitching ? Mathf.Clamp01(1f - (float)(_state.SwitchRemaining / _state.SwitchDuration)) : 0f;
        internal int MagazineCapacity => Capacity(ActiveSlot);
        internal int EffectiveDamage => Mathf.FloorToInt(DamageFor(ActiveSlot) + 0.5f);
        internal float ReloadSeconds => ReloadFor(ActiveSlot);
        internal int Magazine => _state.Magazine;
        // Instance loadouts belong to the shift. Legacy finite-stock playgrounds
        // still use their authored reserves and can explicitly test an empty weapon.
        internal bool InfiniteReserve => _instanceLoadout || _campaignReserve;
        internal int Reserve => ReserveFor(ActiveSlot);
        private int AvailableForReload(int slot) => InfiniteReserve ? Capacity(slot) : ReserveFor(slot);
        internal bool IsReloading => !IsCycling && _state.ReloadRemaining > 0d;
        internal float ReloadProgress => IsReloading ? 1f - (float)(_state.ReloadRemaining / _state.Active.ReloadDuration) : 0f;
        internal bool IsCycling => _state.Active.ActionCycleRemaining > Tolerance;

        // A fresh edge just before the next player-clock tick can be remembered by the
        // director. Never store input in snapshots; a replay must not generate an attack.
        internal bool CanDeferTap(double window) =>
            ActiveType == WeaponType.SemiAutomatic && !IsSwitching && !IsReloading && !IsCycling &&
            Magazine > 0 && _state.Active.BurstLeft == 0 && _state.Active.Cooldown > Tolerance &&
            _state.Active.Cooldown <= window + Tolerance;
        internal float ActionCycleProgress => IsCycling ? 1f - (float)(_state.Active.ActionCycleRemaining / Tuning(ActiveSlot).ActionCycle) : 0f;
        internal bool IsCharging => _state.Active.ChargeElapsed > 0d;
        internal float ChargeProgress => IsCharging ? Mathf.Clamp01((float)(_state.Active.ChargeElapsed / Tuning(ActiveSlot).Charge)) : 0f;
        internal int ProjectileCapacity => _projectileCapacity;
        internal bool HasQueuedBoost => _effects?.Charged == true;
        internal bool LastShotBoosted { get; private set; }
        internal float LastRecoilSide { get; private set; }
        internal float AimBlend => _state.AimBlend;
        internal float AimSeconds => _state.AimSeconds;
        internal bool Aiming => _state.Aiming;
        internal WeaponAimProfile AimProfile => Instance(ActiveSlot)?.AimProfile
            ?? WeaponModCatalog.Aim(ActiveDefinition, WeaponOptic.Standard, ActiveDefinition?.Id == WeaponId.Deadline);
        internal float AimSpread => Mathf.Lerp(1f, AimProfile.Spread, AimBlend);
        // A shared angular offset rotates the entire native game pattern, not each pellet.
        private float AimErrorDegrees
        {
            get
            {
                var travel = _motor == null ? 0f : Mathf.Clamp01(Vector3.ProjectOnPlane(_motor.Velocity, _motor.Up).magnitude / _motor.MovementSpeed);
                var airborne = _motor != null && !_motor.Grounded && !_motor.Transitioning;
                return (1f - AimBlend) * Mathf.Min(5f, 1.5f * travel + (airborne ? 2.5f : 0f) + _state.DamageBloom);
            }
        }

        private float PelletCone => Tuning(ActiveSlot).Pellets > 1 && !(Instance(ActiveSlot)?.Modifier(WeaponModifier.SlugConversion) > 0f)
            ? Tuning(ActiveSlot).Spread * AimSpread : 0f;

        // Outer radius around the current shot sight, in degrees (HUD projects this at its camera FOV).
        internal float CurrentSpreadHalfAngle => HasBeatGun ? 0f : AimErrorDegrees +
            Mathf.Max(PelletCone, Instance(ActiveSlot)?.Modifier(WeaponModifier.FanOutput) ?? 0f);

        internal void RecoverHipfire(float playerStep) => _state.DamageBloom = Mathf.MoveTowards(_state.DamageBloom, 0f, 4f * playerStep);
        internal void OnPlayerHit() => _state.DamageBloom = 2f;

        internal float AimMovement => Mathf.Lerp(1f, AimProfile.Movement, AimBlend);
        internal float AimSensitivity => Mathf.Lerp(1f, AimProfile.Sensitivity, AimBlend);

        internal void AdvanceAim(float step, bool held, bool blocked) =>
            AdvanceAimFromDirector(step, held, blocked, false);

        internal void AdvanceAimFromDirector(float step, bool held, bool handlingBlocked, bool cyclePosePending)
        {
            // Menus, transfers, rewind and forced handling states are not a
            // voluntary ADS exit. They cancel instead of discharging a hold.
            if (handlingBlocked && ActiveSignature == WeaponSignature.HeldOrder)
                ResetHeldOrder(ref ActiveState());
            var cycling = IsCycling;
            var cycleLocksEntry = cycling || cyclePosePending;
            var transition = Mathf.Max(.01f, AimProfile.Transition);
            var definition = ActiveDefinition;
            // Keep an already engaged MK II scope through its long drum
            // cycle while aim stays held. Releasing aim still exits; a hip
            // shot cannot enter scope mid-cycle. Firing/cycle gates are unchanged.
            var holdMkIIScope = cycleLocksEntry && _state.Aiming && definition?.Id == WeaponId.SeveranceMkII;
            _state.Aiming = held && !handlingBlocked && (!cycleLocksEntry || holdMkIIScope) &&
                !IsReloading && !IsSwitching && definition != null;
            _state.AimBlend = Mathf.MoveTowards(_state.AimBlend, _state.Aiming ? 1f : 0f,
                step / (cycling ? Mathf.Min(transition, ActionCycleAimExit) : transition));
            _state.AimSeconds = _state.Aiming ? Mathf.Min(1f, _state.AimSeconds + step) : 0f;
        }

        internal void CancelHandling()
        {
            ref var state = ref ActiveState();
            state.ReloadRemaining = 0d;
            ResetHeldOrder(ref state);
            state.ChargeElapsed = 0d;
            state.BurstLeft = 0;
        }

        internal WeaponDefinition AuthoredPrimary => _primary;
        internal WeaponInstance Instance(int slot) => slot == 0 ? _first : _second;
        internal WeaponDefinition Definition(int slot) => _instanceLoadout ? Instance(slot)?.Definition : slot == 0 ? _primary : _secondary;
        internal string Name(int slot) => Definition(slot)?.DisplayName ?? (_instanceLoadout ? "Empty" : "ARC-01  /  Compliance");

        internal WeaponState State(int slot)
        {
            var state = StateAt(slot);
            state.Reserve = ReserveFor(slot);
            return state;
        }

        internal int Ammo(WeaponId type) => _state.Stock.Get(type);

        internal void StartWithWeapon(WeaponDefinition definition)
        {
            _instanceLoadout = true;
            _first = new WeaponInstance(1, definition, WeaponRarity.Common);
            _second = null;
            ResetState();
        }

        internal void BeginBeatGun()
        {
            if (HasBeatGun) return;
            _beforeBeatGun = _state;
            _beforeBeatPrimary = _first;
            _beforeBeatSecondary = _second;
            _beatGun = WeaponDefinition.CreateBeatGun(_primary);
            _first = new WeaponInstance(int.MinValue + 920, _beatGun, WeaponRarity.Common, true);
            _second = null;
            ResetState();
        }

        internal void EndBeatGun()
        {
            if (!HasBeatGun) return;
            var loan = _beatGun;
            _beatGun = null;
            _state = _beforeBeatGun;
            _first = _beforeBeatPrimary;
            _second = _beforeBeatSecondary;
            _beforeBeatPrimary = _beforeBeatSecondary = null;
            Destroy(loan);
        }

        internal void FireBeatGun(GravityCamera camera = null)
        {
            if (!HasBeatGun) return;
            ref var weapon = ref ActiveState();
            var recoil = _beatGun.GameplayRecoil;
            var impulse = recoil.Impulse(0, weapon.RecoilSerial++, RecoilSeed(ActiveSlot), 1f,
                camera?.ReducedMotion == true, out var side);
            LastRecoilSide = side;
            // Do not change the rhythm judge or add pitch kick to the loan.
            // This applies after the pulse has committed to its original aim.
            camera?.AddRecoil(new Vector2(impulse.x * .60f, 0f), recoil.Duration);
            camera?.PhaseRailShot();
            ShotFired?.Invoke();
        }

        private uint RecoilSeed(int slot) => unchecked((uint)(Instance(slot)?.InstanceId ?? 0) * 0x9E3779B9u
            ^ (uint)(Definition(slot)?.Id ?? WeaponId.Compliance));

        internal bool TryCollectWeapon(WeaponInstance incoming, out WeaponInstance outgoing)
        {
            outgoing = null;
            if (HasBeatGun || !_instanceLoadout || incoming?.Definition == null || _first.InstanceId == incoming.InstanceId || _second?.InstanceId == incoming.InstanceId)
            {
                return false;
            }

            var slot = HasSecondary ? ActiveSlot : 1;
            outgoing = Instance(slot);
            if (outgoing != null)
            {
                var stored = StateAt(slot);
                stored.ReloadRemaining = 0d;
                ResetHeldOrder(ref stored);
                FinishCompoundHold(ref stored);
                stored.ChargeElapsed = 0d;
                stored.BurstLeft = 0;
                outgoing.Stored = stored;
            }

            if (slot == 0)
            {
                _first = incoming;
                _state.PrimaryId = incoming.InstanceId;
            }
            else
            {
                _second = incoming;
                _state.SecondaryId = incoming.InstanceId;
            }

            StateAt(slot) = incoming.Stored;
            CollectedWeapon?.Invoke();
            _state.SwitchRemaining = 0d;
            return true;
        }

        private int ReserveFor(int slot)
        {
            return _instanceLoadout ? Definition(slot) is { } definition ? Ammo(definition.Id) : 0 : StateAt(slot).Reserve;
        }
        internal WeaponTuning Tuning(int slot) => Definition(slot)?.Tuning ?? _fallback;
        internal int Capacity(int slot) => Tuning(slot).Magazine + Tuning(slot).MagazinePerLevel * (_upgrades?.Level(UpgradeId.MagazineSize) ?? 0);
        internal float BaseDamage(WeaponDefinition definition) => (definition?.Tuning ?? _fallback).Damage * (1f + Bonus(UpgradeId.GeneralDamage));
        internal float DamageFor(int slot) => BaseDamage(Definition(slot));

        internal static string DisplayDamageLabel(WeaponId id) => id == WeaponId.Restructuring ? "BLAST DMG" : "BODY DMG";
        private static float DisplayPellet(WeaponId id, float amount) => id == WeaponId.Restructuring ? amount
            : Mathf.RoundToInt(amount * SecurityEnemy.BodyHitScale);
        internal float DisplayDamageFor(int slot) => Instance(slot) is { } item ? CompareDirect(item)
            : DisplayPellet(Definition(slot)?.Id ?? WeaponId.Compliance, DamageFor(slot)) * Tuning(slot).Pellets;

        // Unconditional humanoid body output of one pull (blast peak for the fuse), with no range bonus,
        // temporary protocol, last-round bonus or follow-up link/echo assumed.
        internal float CompareDirect(WeaponInstance item)
        {
            if (item == null) return 0f;
            var slug = item.Modifier(WeaponModifier.SlugConversion);
            var pellets = slug > 0f ? 1 : item.Definition.Tuning.Pellets;
            var primaryShare = item.Definition.Id == WeaponId.Overtime ? ArcProfile.EchoPrimary : 1f;
            var coefficient = WeaponModCatalog.DirectMultiplier(item.Payload);
            var ammo = item.Modifier(WeaponModifier.MagneticRounds) > 0f ? TemporalProjectileEmitter.SmartAmmoDamage : 1f;
            var amount = BaseDamage(item.Definition) * SlugImpact(slug, item.Definition.Tuning.Pellets) * primaryShare * ammo;
            return DisplayPellet(item.Definition.Id, amount * coefficient) + (pellets - 1) * DisplayPellet(item.Definition.Id, amount);
        }
        internal float PelletsFor(int slot) => Instance(slot)?.Modifier(WeaponModifier.SlugConversion) is > 0f and var slug
            ? SlugImpact(slug,Tuning(slot).Pellets) : Tuning(slot).Pellets;
        internal static float SlugImpact(float roll,int pellets) =>
            roll <= 0f ? 1f : pellets>1 ? Mathf.Max(1f,roll) : 1f+.085f*(Mathf.Max(1f,roll)-1f);
        private static float SlugRadius(WeaponTuning tuning,float roll) =>
            roll<=0f ? tuning.Radius : tuning.Radius*(tuning.Pellets>1?1.45f:1.26f);
        internal float ReloadFor(int slot) => Mathf.Max(0.05f, Tuning(slot).Reload / (1f + Bonus(UpgradeId.FastReload)));
        internal float CycleSeconds(int slot, TemporalMode mode)
        {
            var tuning = Tuning(slot);
            return Mathf.Max((float)tuning.Interval, tuning.ActionCycle) + ChargeSeconds(slot, mode);
        }
        internal float ChargeSeconds(int slot, TemporalMode mode) => Tuning(slot).Charge;
        internal float SpeedFor(int slot, TemporalMode mode) => Tuning(slot).Speed * (mode == TemporalMode.BulletTime ? 1f + Bonus(UpgradeId.SlowBallistics) : 1f);

        internal void BindUpgrades(RunUpgradeState upgrades, PlayerUpgradeEffects effects)
        {
            _upgrades = upgrades;
            _effects = effects;
        }

        internal float RoundsPerMinute(TemporalMode mode) => 60f / CycleSeconds(ActiveSlot, mode);
        internal float ProjectileSpeed(TemporalMode mode) => SpeedFor(ActiveSlot, mode);

        internal bool EquipSecondary(WeaponDefinition definition)
        {
            if (HasBeatGun || _instanceLoadout || definition == null || _secondary != null)
            {
                return false;
            }

            _secondary = definition;
            _state.Secondary = StartingState(1);
            return true;
        }

        internal bool TryAutoFeed(int rounds)
        {
            ref var weapon = ref ActiveState();
            if (TransferReserve(ref weapon, rounds, ActiveSlot) == 0)
            {
                return false;
            }

            AutoFed?.Invoke();
            return true;
        }

        internal bool TryCollectOrbAmmo(int rounds, bool finishActiveReload)
        {
            if (HasBeatGun || HasUnlimitedMagazine || IsSwitching || rounds <= 0) return false;
            var finish = finishActiveReload && IsReloading;
            if (!TryAutoFeed(finish ? MagazineCapacity : rounds)) return false;
            if (finish) ActiveState().ReloadRemaining = 0d;
            return true;
        }

        internal void ReplenishRoom(int primaryRounds)
        {
            _state.Primary.Reserve += primaryRounds;
            if (HasSecondary)
            {
                _state.Secondary.Reserve += Tuning(1).RoomReserve;
            }
        }

        internal void CancelCharge()
        {
            _state.Primary.ChargeElapsed = 0d;
            _state.Secondary.ChargeElapsed = 0d;
        }

        internal int CacheRounds(int slot)
        {
            return slot == 0 ? 45 : _secondary?.Id switch
            {
                WeaponId.Deadline => 6,
                WeaponId.Directive => 30,
                _ => 12
            };
        }

        internal void GrantAmmoCache()
        {
            _state.Primary.Reserve += CacheRounds(0);
            if (HasSecondary)
            {
                _state.Secondary.Reserve += CacheRounds(1);
            }
        }

        internal void ResetState()
        {
            _state = default;
            _state.Primary = StartingState(0);
            if (_instanceLoadout)
            {
                _state.PrimaryId = _first.InstanceId;
                _state.SecondaryId = _second?.InstanceId ?? 0;
                _state.Stock.Add(_first.Definition.Id, _first.Definition.Tuning.Reserve);
            }

            if (HasSecondary)
            {
                _state.Secondary = StartingState(1);
            }
        }

        internal Snapshot Capture() => _state;

        internal void Restore(in Snapshot snapshot)
        {
            if (_instanceLoadout && (snapshot.PrimaryId != _first.InstanceId || snapshot.SecondaryId != (_second?.InstanceId ?? 0)))
            {
                return;
            }

            _state = snapshot;
            LastShotBoosted = false;
        }

        internal void Simulate(double step, bool fire, bool reload, bool canShoot, Ray aim, Vector3 aimUp, TemporalProjectileEmitter projectiles, TemporalMode mode = TemporalMode.Normal, WeaponSlotInput selection = WeaponSlotInput.None, bool fireHeld = false, GravityCamera camera = null, WeaponPresentation presentation = null)
        {
            if (HasBeatGun || mode == TemporalMode.Override)
            {
                return;
            }

            var oldSlot = ActiveSlot;
            var tuning = Tuning(oldSlot);
            ref var weapon = ref ActiveState();
            var queued = weapon.BurstLeft > 0;
            var cooldown = queued ? weapon.BurstDelay : weapon.Cooldown;
            weapon.BurstDelay = Math.Max(0d, weapon.BurstDelay - step);
            weapon.Cooldown = Math.Max(0d, weapon.Cooldown - step);
            ref var stowed = ref StateAt(1 - oldSlot);
            stowed.Cooldown = Math.Max(0d, stowed.Cooldown - step);
            stowed.ActionCycleRemaining = Math.Max(0d, stowed.ActionCycleRemaining - step);

            var cycleRemaining = weapon.ActionCycleRemaining;
            weapon.ActionCycleRemaining = Math.Max(0d, cycleRemaining - step);
            var latch = tuning.ActionCycle * (1f - ActionCycleLatch);
            if (!IsSwitching && cycleRemaining > latch && weapon.ActionCycleRemaining <= latch)
            {
                ActionCycleClosed?.Invoke();
            }

            weapon.RecoilIdle = Mathf.Max(0f, weapon.RecoilIdle - (float)step);
            if (weapon.RecoilIdle <= 0f)
            {
                weapon.RecoilIndex = 0;
            }

            var unlimited = HasUnlimitedMagazine;
            if (unlimited)
            {
                weapon.Magazine = Capacity(oldSlot);
                weapon.ReloadRemaining = 0d;
                weapon.ReloadAction = 0;
            }

            if (ActiveSignature == WeaponSignature.CompoundInterest)
            {
                if (!fireHeld || !canShoot || reload || IsReloading || selection != WeaponSlotInput.None)
                    FinishCompoundHold(ref weapon);
                else
                    weapon.CompoundHeldSeconds = Math.Min(3d, weapon.CompoundHeldSeconds + step);
            }
            if (AdvanceSwitch(step, selection))
            {
                return;
            }

            if (!unlimited && weapon.ReloadRemaining > 0d)
            {
                var reloadStep = Math.Max(0d, step - cycleRemaining);
                weapon.ReloadRemaining = Math.Max(0d, weapon.ReloadRemaining - reloadStep);
                if (weapon.ReloadRemaining <= Tolerance)
                {
                    var loaded = TransferReserve(ref weapon, AvailableForReload(oldSlot), oldSlot);
                    weapon.ReloadRemaining = 0d;
                    var action = weapon.ReloadAction;
                    weapon.ReloadAction = 0;
                    // Player-only rewind may restore this exact reload while its previous
                    // pulse remains in the world. That historical action never pays again.
                    if (loaded > 0 && action != 0 && (_completedReloadEffects ??= new()).Add(action) && canShoot)
                        projectiles?.ResolveReloadPulse(Instance(oldSlot));
                }
            }
            else if (!unlimited && canShoot && (reload || weapon.Magazine == 0) && weapon.Magazine < Capacity(oldSlot) && AvailableForReload(oldSlot) > 0)
            {
                ResetHeldOrder(ref weapon);
                weapon.ChargeElapsed = 0d;
                weapon.ReloadDuration = ReloadFor(oldSlot);
                weapon.ReloadRemaining = weapon.ReloadDuration;
                var equipped = Instance(oldSlot);
                weapon.ReloadAction = equipped != null &&
                    (equipped.Modifier(WeaponModifier.Detonation) > 0f || equipped.Modifier(WeaponModifier.Kickback) > 0f)
                    ? ++_nextReloadAction : 0;
            }

            var cycleLocked = IsCycling || presentation?.IsActionCyclePosePending(ActiveDefinition?.Id) == true;
            if (!cycleLocked && canShoot && fire && weapon.Magazine <= 0 && AvailableForReload(oldSlot) <= 0)
            {
                EmptyTriggered?.Invoke();
            }

            var heldOrder = queued ? HeldOrderDecision.Ordinary : AdvanceHeldOrder(ref weapon, ActiveSignature, _state.Aiming, fireHeld,
                canShoot && !IsReloading && weapon.Magazine > 0,
                !cycleLocked && weapon.Cooldown <= Tolerance, tuning.Charge, step - cooldown);
            if (heldOrder == HeldOrderDecision.Wait) return;
            var releaseHeldShot = heldOrder == HeldOrderDecision.Fire;
            var trigger = releaseHeldShot || (ActiveType switch
            {
                WeaponType.Charged => fireHeld,
                WeaponType.SemiAutomatic => fire,
                _ => fire || fireHeld
            });
            if (!canShoot || (!trigger && !queued) || weapon.ReloadRemaining > 0d || weapon.Magazine <= 0)
            {
                weapon.ChargeElapsed = 0d;
                weapon.BurstLeft = 0;
                return;
            }

            // Charge and cycle gate a new trigger, not installments of an accepted burst.
            // Still start the ordinary recovery after each actual round (including an interrupted tail).
            if (queued ? weapon.BurstDelay > Tolerance :
                weapon.Cooldown > Tolerance || cycleLocked || !releaseHeldShot && !AdvanceCharge(ref weapon, tuning, step - cooldown))
            {
                return;
            }

            var item = Instance(oldSlot);
            var burstShots = item != null && item.Modifier(WeaponModifier.BurstModule) > 0f
                ? WeaponModTiers.BurstShots(item.TierOf(WeaponModifier.BurstModule)) : 1;
            var damageScale = queued ? Mathf.Pow(WeaponModTiers.BurstRetention, burstShots - weapon.BurstLeft) : 1f;
            if (!TryFire(aim, aimUp, projectiles, mode, tuning, !unlimited && weapon.Magazine == 1, presentation, damageScale))
            {
                weapon.ChargeElapsed = Math.Min(weapon.ChargeElapsed, tuning.Charge);
                return;
            }

            var carriedTime = releaseHeldShot ? 0d
                : !queued && tuning.Charge > 0f ? weapon.ChargeElapsed - tuning.Charge : cooldown > 0d ? Math.Max(0d, step - cooldown) : 0d;
            if (releaseHeldShot)
                weapon.HeldOrder = fireHeld ? HeldOrderState.LockedUntilRelease : HeldOrderState.Idle;
            weapon.BurstLeft = queued ? weapon.BurstLeft - 1 : burstShots - 1;
            var interval = weapon.BurstLeft > 0 ? WeaponModTiers.BurstInterval : tuning.Interval;
            weapon.BurstDelay = weapon.BurstLeft > 0 ? Math.Max(0d, interval - carriedTime) : 0d;
            // Legendary release recovery can delay the NEXT trigger, never the cadence of a committed burst.
            weapon.Cooldown = Math.Max(weapon.Cooldown, tuning.Interval - carriedTime);
            weapon.ActionCycleRemaining = tuning.ActionCycle;
            weapon.ChargeElapsed = 0d;
            if (ActiveSignature == WeaponSignature.CompoundInterest && fireHeld)
                weapon.CompoundAcceptedSeconds = Math.Min(weapon.CompoundHeldSeconds, weapon.CompoundAcceptedSeconds + interval);
            if (!unlimited) weapon.Magazine--;
            if (!unlimited && weapon.Magazine == 0)
            {
                weapon.BurstLeft = 0;
            }

            // The input step already checked held aim. Do not clear an
            // engaged MK II optic at shot commit, otherwise the next step
            // cannot preserve it through cycling. This never enables aim.
            if (IsCycling && Definition(oldSlot)?.Id != WeaponId.SeveranceMkII)
            {
                _state.Aiming = false;
            }

            if (IsCycling)
            {
                _state.AimSeconds = 0f;
            }

            LastShotBoosted = HasQueuedBoost;
            _effects?.ConfirmShot();
            var recoil = ActiveDefinition?.GameplayRecoil ?? _fallbackRecoil;
            var aimRecoil = Mathf.Lerp(1f, ActiveDefinition?.Aim.Recoil ?? 1f, AimBlend);
            var stabilizer = Instance(oldSlot)?.Modifier(WeaponModifier.GyroscopicStabilizer) ?? 0f;
            var impulse = recoil.Impulse(weapon.RecoilIndex, weapon.RecoilSerial++, RecoilSeed(oldSlot),
                1f - stabilizer, camera?.ReducedMotion == true, out var side);
            LastRecoilSide = side * (1f - stabilizer);
            impulse.x *= 1f - stabilizer;
            camera?.AddRecoil(impulse * aimRecoil, recoil.Duration);
            weapon.RecoilIndex++;
            weapon.RecoilIdle = Mathf.Max(0.38f, (float)tuning.Interval + tuning.Charge + 0.15f);
            ShotFired?.Invoke();
        }

        internal static float CompoundDamageMultiplier(double acceptedSeconds) =>
            Mathf.Lerp(1f, 1.45f, Mathf.Clamp01((float)(acceptedSeconds / 1.9d)));

        internal static void FinishCompoundHold(ref WeaponState weapon)
        {
            if (weapon.CompoundAcceptedSeconds > 0d)
                weapon.Cooldown = Math.Max(weapon.Cooldown, .14d + .80d * Math.Min(1d, weapon.CompoundHeldSeconds / 3d));
            weapon.CompoundAcceptedSeconds = weapon.CompoundHeldSeconds = 0d;
        }

        internal enum HeldOrderDecision : byte { Ordinary, Wait, Fire }

        internal static HeldOrderDecision AdvanceHeldOrder(ref WeaponState weapon, WeaponSignature signature,
            bool aimed, bool fireHeld, bool allowed, bool ready, float charge, double step)
        {
            if (signature != WeaponSignature.HeldOrder) return HeldOrderDecision.Ordinary;
            if (!allowed)
            {
                ResetHeldOrder(ref weapon);
                weapon.BurstLeft = 0;
                return HeldOrderDecision.Wait;
            }
            if (weapon.HeldOrder == HeldOrderState.LockedUntilRelease)
            {
                if (!fireHeld) weapon.HeldOrder = HeldOrderState.Idle;
                return HeldOrderDecision.Wait;
            }
            if (weapon.HeldOrder == HeldOrderState.ReleasePending)
                return ready ? HeldOrderDecision.Fire : HeldOrderDecision.Wait;
            if (!aimed || !fireHeld)
            {
                if (weapon.HeldOrder == HeldOrderState.Armed)
                {
                    weapon.HeldOrder = HeldOrderState.ReleasePending;
                    return ready ? HeldOrderDecision.Fire : HeldOrderDecision.Wait;
                }
                if (weapon.HeldOrder == HeldOrderState.Charging)
                {
                    ResetHeldOrder(ref weapon);
                    if (fireHeld) weapon.HeldOrder = HeldOrderState.LockedUntilRelease;
                    return HeldOrderDecision.Wait;
                }
                // Outside the signature's ADS behavior Deadline retains
                // its existing ordinary hip-fire charge/shot.
                return HeldOrderDecision.Ordinary;
            }

            if (weapon.HeldOrder == HeldOrderState.Idle)
            {
                weapon.HeldOrder = HeldOrderState.Charging;
                weapon.ChargeElapsed = 0d;
            }
            if (weapon.HeldOrder == HeldOrderState.Armed) return HeldOrderDecision.Wait;
            if (ready)
            {
                weapon.ChargeElapsed = Math.Min(charge, weapon.ChargeElapsed + Math.Max(0d, step));
                if (weapon.ChargeElapsed + Tolerance >= charge) weapon.HeldOrder = HeldOrderState.Armed;
            }
            return HeldOrderDecision.Wait;
        }

        private static void ResetHeldOrder(ref WeaponState weapon)
        {
            if (weapon.HeldOrder == HeldOrderState.Idle) return;
            weapon.HeldOrder = HeldOrderState.Idle;
            weapon.ChargeElapsed = 0d;
        }

        private bool AdvanceCharge(ref WeaponState weapon, WeaponTuning tuning, double available)
        {
            if (tuning.Charge <= 0f)
            {
                return true;
            }

            weapon.ChargeElapsed += Math.Max(0d, available);
            return weapon.ChargeElapsed + Tolerance >= tuning.Charge;
        }

        private bool AdvanceSwitch(double step, WeaponSlotInput selection)
        {
            if (IsSwitching)
            {
                _state.SwitchRemaining = Math.Max(0d, _state.SwitchRemaining - step);
                if (_state.SwitchRemaining <= _state.SwitchDuration * 0.5d + Tolerance)
                {
                    _state.ActiveSlot = _state.SwitchTarget;
                }

                if (_state.SwitchRemaining <= Tolerance)
                {
                    _state.SwitchRemaining = 0d;
                    _effects?.CompleteSwitch();
                }

                return true;
            }

            var target = selection == WeaponSlotInput.Toggle ? 1 - ActiveSlot : (int)selection - 1;
            if (!HasSecondary || target < 0 || target == ActiveSlot)
            {
                return false;
            }

            ActiveState().ReloadRemaining = 0d;
            ResetHeldOrder(ref ActiveState());
            FinishCompoundHold(ref ActiveState());
            ActiveState().ChargeElapsed = 0d;
            ActiveState().BurstLeft = 0;
            _state.SwitchTarget = target;
            // Capture the duration so rewind restores the same timing and viewmodel progress.
            _state.SwitchDuration = _switchSeconds / (1f + Bonus(UpgradeId.FastSwitch));
            _state.SwitchRemaining = _state.SwitchDuration;
            SwitchStarted?.Invoke();
            return true;
        }

        internal bool TraceHeldGlyph(TemporalProjectileEmitter emitter, in Ray aim, out Vector3 end)
        {
            var tuning = Tuning(ActiveSlot);
            var slug = Instance(ActiveSlot)?.Modifier(WeaponModifier.SlugConversion) ?? 0f;
            var range = Mathf.Min(GlyphModule.HeldRange, tuning.Range);
            end = aim.GetPoint(range);
            if (emitter == null) return false;
            return emitter.TraceHeldGlyph(aim, SlugRadius(tuning,slug), range, _hitLayers, out end);
        }

        private bool TryFire(Ray aim, Vector3 aimUp, TemporalProjectileEmitter projectiles, TemporalMode mode, WeaponTuning tuning, bool lastRound, WeaponPresentation presentation, float burstDamageScale)
        {
            var id = ActiveDefinition?.Id ?? WeaponId.Compliance;
            var arc = ArcProfile.Read(id).Kind;
            var lastRoundBonus = lastRound ? Bonus(UpgradeId.LastRound) : 0f;
            var damage = DamageFor(ActiveSlot);
            damage = _effects?.ModifyShotDamage(damage, lastRoundBonus) ?? damage * (1f + lastRoundBonus);

            var hypervelocity = mode == TemporalMode.BulletTime && Bonus(UpgradeId.SlowBallistics) > 0f;
            var instance = Instance(ActiveSlot);
            var effects = BallisticsFor(ActiveSlot, Aiming, lastRound);
            var slug = instance?.Modifier(WeaponModifier.SlugConversion) ?? 0f;
            var overload = lastRound ? instance?.Modifier(WeaponModifier.OverloadCell) ?? 0f : 0f;
            var pellets = slug > 0f ? 1 : tuning.Pellets;
            var radius = SlugRadius(tuning,slug);
            var spread = PelletCone;
            var fan = instance?.Modifier(WeaponModifier.FanOutput) ?? 0f;
            damage *= burstDamageScale * SlugImpact(slug,tuning.Pellets) * Mathf.Max(1f, overload);
            if (effects.Signature == WeaponSignature.CompoundInterest)
                damage *= CompoundDamageMultiplier(ActiveState().CompoundAcceptedSeconds);
            var muzzle = presentation?.SampleShot(id, ref aim, aimUp);
            var sightDirection = aim.direction;
            var error = AimErrorDegrees;
            if (error > 0f)
            {
                // Consume only the accepted-shot serial: retries and rewinds replay the same volley.
                var sample = CameraRecoil.Mix(RecoilSeed(ActiveSlot) ^ ActiveState().RecoilSerial ^ 0x86F4590Bu);
                var azimuth = (sample & 0xFFFFu) * (2f * Mathf.PI / 65536f);
                var radialOffset = Mathf.Sqrt((sample >> 16) / 65535f) * Mathf.Tan(error * Mathf.Deg2Rad);
                var frame = Quaternion.LookRotation(aim.direction, aimUp);
                aim.direction = frame * new Vector3(Mathf.Cos(azimuth) * radialOffset, Mathf.Sin(azimuth) * radialOffset, 1f).normalized;
            }
            var launched = projectiles.TryLaunchVolley(aim, aimUp, tuning.Muzzle, ProjectileSpeed(mode), tuning.Lifetime, tuning.Range, radius,
                damage, _hitLayers, HasQueuedBoost, hypervelocity, effects, pellets, spread, 0f, 0f, fan, muzzle,
                instance?.TierOf(WeaponModifier.FanOutput) ?? WeaponModTier.I);
            if (launched && effects.Signature == WeaponSignature.Backdraft && !_state.Aiming && AimBlend <= .18f)
                _motor?.TryLegendaryBackdraft(sightDirection);
            return launched;
        }

        internal ProjectileBallistics BallisticsFor(int slot, bool aimed, bool lastRound = false)
        {
            var id = Definition(slot)?.Id ?? WeaponId.Compliance;
            var arc = ArcProfile.Read(id).Kind;
            var tuning = Tuning(slot);
            var instance = Instance(slot);
            var chamber = instance?.Modifier(WeaponModifier.RicochetChamber) ?? 0f;
            var chamberTier = instance?.TierOf(WeaponModifier.RicochetChamber) ?? WeaponModTier.I;
            var chamberBanks = chamber > 0f ? WeaponModTiers.Rank(chamberTier) : 0;
            var intrinsicBanks = arc switch
            {
                // BankLimit caps native disk banks; the power cap is set separately.
                ArcKind.Disk => Mathf.Min(ArcProfile.BankLimit, ArcProfile.BankBounces + chamberBanks),
                ArcKind.Fuse => ArcProfile.FuseBounces + chamberBanks,
                _ => chamberBanks
            };
            var authoredReflection = arc is not (ArcKind.Disk or ArcKind.Fuse) && chamber > 0f ? chamber : 1f;
            var extraSurfaceBanks = Mathf.Clamp(_upgrades?.Level(UpgradeId.Ricochet) ?? 0, 0, 3);
            // Tier III gets a final surface-only disk bank, never more native
            // power/body bounces. Reserve the existing perk/surface budget.
            var weaponSurfaceBanks = arc == ArcKind.Disk && chamberBanks == 3 ? 1 : 0;
            extraSurfaceBanks += weaponSurfaceBanks;
            // Contact fuses still explode on contact. The ADS perk adds actual enemy
            // passes to direct bolts, and never makes a shot pass a wall or shield.
            var extraPasses = aimed
                ? Mathf.Clamp(_upgrades?.Level(UpgradeId.AdsPierce) ?? 0, 0, 3) : 0;
            var baseTargets = arc is ArcKind.None or ArcKind.Micro ? tuning.Targets : 1;
            var payload = instance?.Payload ?? WeaponPayload.None;
            var payloadStrength = instance?.PayloadStrength ?? 0f;

            return new ProjectileBallistics(id, baseTargets + extraPasses, intrinsicBanks + extraSurfaceBanks,
                tuning.PenetrationRetention, authoredReflection, 0f, 0f, 0f, 0f,
                instance?.Modifier(WeaponModifier.Splitter) ?? 0f,
                instance?.Modifier(WeaponModifier.ExplosiveCore) ?? 0f,
                instance?.Modifier(WeaponModifier.CryoPayload) ?? 0f,
                instance?.Modifier(WeaponModifier.PhaseAccelerator) ?? 0f,
                lastRound && instance?.Modifier(WeaponModifier.OverloadCell) > 0f,
                slug: instance?.Modifier(WeaponModifier.SlugConversion) > 0f,
                payload: payload, payloadStrength: payloadStrength, perkRicochets: extraSurfaceBanks, adsPiercings: extraPasses,
                cornerOffice: aimed && _upgrades?.Powered(Circuit.CornerOffice) == true,
                magneticGuidance: instance?.Modifier(WeaponModifier.MagneticRounds) ?? 0f,
                signature: instance?.Signature ?? WeaponSignature.None, signatureInstanceId: instance?.InstanceId ?? 0,
                signatureAimed: aimed, payloadTier: instance?.PayloadTier ?? WeaponModTier.I,
                splitTier: instance?.TierOf(WeaponModifier.Splitter) ?? WeaponModTier.I,
                magneticTier: instance?.TierOf(WeaponModifier.MagneticRounds) ?? WeaponModTier.I,
                weaponSurfaceRicochets: weaponSurfaceBanks);
        }

        private float Bonus(UpgradeId id) => _upgrades?.Bonus(id) ?? 0f;

        private ref WeaponState ActiveState() => ref StateAt(ActiveSlot);

        private ref WeaponState StateAt(int slot)
        {
            if (slot == 0)
            {
                return ref _state.Primary;
            }

            return ref _state.Secondary;
        }

        private WeaponState StartingState(int slot)
        {
            return new WeaponState
            {
                Magazine = Capacity(slot),
                Reserve = Tuning(slot).Reserve
            };
        }

        private int TransferReserve(ref WeaponState weapon, int rounds, int slot)
        {
            var transferred = Mathf.Clamp(rounds, 0, Mathf.Max(0, Mathf.Min(Capacity(slot) - weapon.Magazine, AvailableForReload(slot))));
            weapon.Magazine += transferred;
            if (!InfiniteReserve)
            {
                weapon.Reserve -= transferred;
            }

            return transferred;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void DebugEquip(WeaponDefinition definition)
        {
            if (HasBeatGun) return;
            if (_instanceLoadout)
            {
                if (definition != null)
                {
                    var id = -(int)definition.Id - 2;
                    if (Definition(0) == definition || Definition(1) == definition)
                    {
                        DebugActivate(Definition(0) == definition ? 0 : 1);
                        return;
                    }

                    DebugEquipInstance(new WeaponInstance(id, definition, WeaponRarity.Common));
                }

                return;
            }

            _secondary = definition;
            _state.Secondary = StartingState(1);
            DebugActivate(1);
        }

        internal void DebugEquipInstance(WeaponInstance instance)
        {
            if (HasBeatGun) return;
            var slot = HasSecondary ? ActiveSlot : 1;
            if (TryCollectWeapon(instance, out _))
            {
                DebugActivate(slot);
            }
        }

        internal void DebugSetAmmo(WeaponId type, int amount)
        {
            if (HasBeatGun) return;
            _state.Stock.Add(type, Mathf.Max(0, amount) - Ammo(type));
        }

        internal void DebugRefill(int reserveMultiplier = 1)
        {
            if (HasBeatGun) return;
            if (_instanceLoadout)
            {
                for (var slot = 0; slot < (HasSecondary ? 2 : 1); slot++)
                {
                    StateAt(slot).Magazine = Capacity(slot);
                    var definition = Definition(slot);
                    DebugSetAmmo(definition.Id, definition.Tuning.Reserve * reserveMultiplier);
                }

                return;
            }

            _state.Primary.Magazine = Capacity(0);
            _state.Primary.Reserve = Tuning(0).Reserve * reserveMultiplier;
            if (HasSecondary)
            {
                _state.Secondary.Magazine = Capacity(1);
                _state.Secondary.Reserve = Tuning(1).Reserve * reserveMultiplier;
            }
        }

        internal void DebugActivate(int slot)
        {
            if (HasBeatGun) return;
            _state.ActiveSlot = slot == 1 && HasSecondary ? 1 : 0;
            _state.SwitchRemaining = 0d;
            _state.Primary.ReloadRemaining = _state.Primary.ChargeElapsed = 0d;
            _state.Secondary.ReloadRemaining = _state.Secondary.ChargeElapsed = 0d;
            ResetHeldOrder(ref _state.Primary);
            ResetHeldOrder(ref _state.Secondary);
        }
#endif

        internal struct Snapshot
        {
            internal WeaponState Primary;
            internal WeaponState Secondary;
            internal int ActiveSlot;
            internal int SwitchTarget;
            internal double SwitchRemaining;
            internal float SwitchDuration;
            internal int PrimaryId;
            internal int SecondaryId;
            internal float DamageBloom;
            internal float AimBlend;
            internal float AimSeconds;
            internal bool Aiming;
            internal AmmoStock Stock;

            internal WeaponState Active => ActiveSlot == 0 ? Primary : Secondary;
            internal int Magazine => Active.Magazine;
            internal int Reserve => Active.Reserve;
            internal double Cooldown => Active.Cooldown;
            internal double ReloadRemaining => Active.ReloadRemaining;
        }
    }

    internal readonly struct ProjectileImpact
    {
        internal readonly Vector3 Point;
        internal readonly Vector3 Normal;
        internal readonly DamageResult Damage;
        internal readonly bool WeakPoint;
        internal readonly bool Shielded;
        internal readonly bool FromPlayer;
        internal readonly bool Ricochet;
        internal readonly bool Piercing;
        internal readonly bool Melee;
        internal readonly bool Explosion;
        internal readonly Vector3 Incoming;
        internal readonly bool Chilled;
        internal readonly bool ExecutorContact;
        internal readonly ProjectileFlightVisual.Form Look;
        internal readonly WeaponPayload PayloadInk;
        internal readonly ImpactSurface Surface;
        internal readonly bool SurfaceOnly;
        internal readonly float BlastRadius;

        internal ProjectileImpact(Vector3 point, Vector3 normal, DamageResult damage, bool weakPoint, bool shielded, bool fromPlayer, bool ricochet = false, bool piercing = false, bool melee = false, bool explosion = false, Vector3 incoming = default, bool chilled = false, bool executorContact = false,
            ProjectileFlightVisual.Form look = ProjectileFlightVisual.Form.Compliance, WeaponPayload payloadInk = WeaponPayload.None, ImpactSurface surface = ImpactSurface.Unknown, bool surfaceOnly = false, float blastRadius = 0f)
        {
            Point = point;
            Normal = normal;
            Damage = damage;
            WeakPoint = weakPoint;
            Shielded = shielded;
            FromPlayer = fromPlayer;
            Ricochet = ricochet;
            Piercing = piercing;
            Melee = melee;
            Explosion = explosion;
            Incoming = incoming;
            Chilled = chilled;
            ExecutorContact = executorContact;
            Look = look;
            PayloadInk = payloadInk;
            Surface = surface;
            SurfaceOnly = surfaceOnly;
            BlastRadius = blastRadius;
        }
    }
}
