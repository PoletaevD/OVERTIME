#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class WeaponLoadoutTests
    {
        private const double Step = TemporalTimeline.TickDuration;
        private const int SwitchTicks = 37;

        private SectorRoute _route;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private CombatWeapon _gun;
        private TemporalProjectileEmitter _pool;
        private RunUpgradeState _build;
        private PlayerUpgradeEffects _effects;

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Security Sector", LoadSceneMode.Single);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _player.enabled = false;
            _gun = _player.Combat.Weapon;
            _pool = _director.PlayerProjectiles;
        }

        [TearDown]
        public void RemoveTestEffects()
        {
            _effects?.Unbind();
        }

        [Test]
        public void ShotgunVolleyIsAtomicAndUsesOneRoundAndOneBoost()
        {
            Equip(0);
            Grant(UpgradeId.SwapShot, UpgradeId.LastRound);
            Switch(WeaponSlotInput.Secondary);
            var shotState = _gun.Capture();
            shotState.Secondary.Magazine = 1;
            _gun.Restore(shotState);

            var shots = 0;
            _gun.ShotFired += () => shots++;
            for (var slot = 0; slot < _pool.PoolCapacity - 7; slot++)
            {
                Assert.That(_pool.TryLaunchPlayer(TestRay, Vector3.up, Vector3.zero, 0.1f, 5f, 10f, 0.03f, 1, Physics.DefaultRaycastLayers), Is.True);
            }

            Fire();
            Assert.That(_gun.Magazine, Is.EqualTo(1));
            Assert.That(_pool.Generation, Is.EqualTo(_pool.PoolCapacity - 7));
            Assert.That(_effects.Charged, Is.True);
            Assert.That(shots, Is.Zero);
            _pool.ClearProjectiles();

            Fire();
            Assert.That(shots, Is.EqualTo(1));
            Assert.That(_gun.State(0).Magazine, Is.EqualTo(30));
            Assert.That(_gun.Magazine, Is.Zero);
            Assert.That(_effects.Charged, Is.False);
            Assert.That(_pool.ActiveCount, Is.EqualTo(8));
            for (var slot = 0; slot < 8; slot++)
            {
                Assert.That(_pool.TryReadProjectile(slot, out _, out _, out var damage, out _), Is.True);
                Assert.That(damage, Is.EqualTo(9f * (1f + .20f + .30f)).Within(0.001f));
            }
        }

        [TestCase(0, 0.3d, 18, 36)]
        [TestCase(1, 0.25d, 15, 30)]
        [TestCase(2, 0.3d / 1.35d, 14, 27)]
        [TestCase(3, 0.2d, 12, 24)]
        public void FastSwitchSpeedsUpBothSlotsAndKeepsFireLockedUntilComplete(int rank, double duration, int midpoint, int ticks)
        {
            Equip(0);
            for (var level = 0; level < rank; level++) Grant(UpgradeId.FastSwitch);
            var shots = 0;
            _gun.ShotFired += () => shots++;

            for (var slot = 1; slot >= 0; slot--)
            {
                Tick(1, selection: WeaponSlotInput.Toggle);
                Assert.That(_gun.Capture().SwitchRemaining, Is.EqualTo(duration).Within(.000001d));
                Assert.That(_gun.SwitchProgress, Is.Zero);
                Tick(midpoint - 1, hold: true);
                Assert.That(_gun.ActiveSlot, Is.EqualTo(1 - slot));
                Assert.That(_gun.SwitchProgress, Is.EqualTo((midpoint - 1) * Step / duration).Within(.00001d));
                Tick(1, hold: true);
                Assert.That(_gun.ActiveSlot, Is.EqualTo(slot));
                Tick(ticks - midpoint - 1, hold: true);
                Assert.That(_gun.IsSwitching, Is.True);
                Tick(1, hold: true);
                Assert.That(_gun.IsSwitching, Is.False);
                Assert.That(shots, Is.EqualTo(1 - slot));
                Tick(1, hold: true);
                Assert.That(shots, Is.EqualTo(2 - slot));
            }
        }

        [TestCase((int)TemporalMode.Reset)]
        [TestCase((int)TemporalMode.Recall)]
        public void FastSwitchRewindRestoresProgressAndFinishesOnTheSameTick(int mode)
        {
            Equip(0);
            Grant(UpgradeId.FastSwitch, UpgradeId.FastSwitch, UpgradeId.FastSwitch);
            var switches = 0;
            _gun.SwitchStarted += () => switches++;
            Tick(1, selection: WeaponSlotInput.Secondary);
            Tick(8);
            var progress = _gun.SwitchProgress;
            var remaining = _gun.Capture().SwitchRemaining;
            Tick(16);
            Assert.That(_gun.ActiveSlot, Is.EqualTo(1));
            Assert.That(_gun.IsSwitching, Is.False);

            RewindRecordedTicks(16, (TemporalMode)mode);
            Assert.That(_gun.ActiveSlot, Is.Zero);
            Assert.That(_gun.SwitchProgress, Is.EqualTo(progress));
            Assert.That(_gun.Capture().SwitchRemaining, Is.EqualTo(remaining));
            Tick(15);
            Assert.That(_gun.ActiveSlot, Is.EqualTo(1));
            Assert.That(_gun.IsSwitching, Is.True);
            Tick(1);
            Assert.That(_gun.IsSwitching, Is.False);
            Assert.That(switches, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator FastSwitchUsesQAndTheActualViewmodelTracksTheShorterMidpoint()
        {
            Equip(1);
            Grant(UpgradeId.FastSwitch, UpgradeId.FastSwitch, UpgradeId.FastSwitch);
            using var keyboard = new SyntheticKeyboard();
            var input = _player.Input;
            input.SendMessage("OnApplicationFocus", true);
            input.SetRewardSelection(false);
            try
            {
                input.ClearCombatCommands();
                InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState(Key.Q));
                InputSystem.Update();
                Assert.That(input.WeaponSelection, Is.EqualTo(WeaponSlotInput.Toggle));
                Tick(1, selection: input.WeaponSelection);
                Tick(11);
                yield return null;
                Assert.That(GameObject.Find("ARC-03 Deadline Viewmodel"), Is.Null);

                Tick(1);
                yield return null;
                Assert.That(GameObject.Find("ARC-03 Deadline Viewmodel"), Is.Not.Null);
                Assert.That(_gun.IsSwitching, Is.True);

                Tick(12);
                yield return null;
                Assert.That(GameObject.Find("ARC-03 Deadline Viewmodel"), Is.Not.Null);
                Assert.That(_gun.IsSwitching, Is.False);
            }
            finally
            {
                input.SendMessage("OnApplicationFocus", false);
            }
        }

        [TestCase(1, .10f)]
        [TestCase(2, .20f)]
        [TestCase(3, .40f)]
        public void GeneralDamageBuffsEveryPelletWithoutAddingProjectiles(int rank, float bonus)
        {
            Equip(0);
            for (var level = 0; level < rank; level++) Grant(UpgradeId.GeneralDamage);
            Switch(WeaponSlotInput.Secondary);
            Fire();

            Assert.That(_gun.Magazine, Is.EqualTo(5));
            Assert.That(_pool.ActiveCount, Is.EqualTo(8), "This perk changes damage, never volley size.");
            for (var slot = 0; slot < 8; slot++)
            {
                Assert.That(_pool.TryReadProjectile(slot, out _, out _, out var damage, out _), Is.True);
                Assert.That(damage, Is.EqualTo(9f * (1f + bonus)).Within(.001f));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DeadlineRequiresHeldChargeAndUsesPlayerTime(bool bulletTime)
        {
            Equip(1);
            Switch(WeaponSlotInput.Secondary);
            var mode = bulletTime ? TemporalMode.BulletTime : TemporalMode.Normal;
            var shots = 0;
            _gun.ShotFired += () => shots++;
            Tick(40, mode, hold: true);
            Assert.That(_gun.ChargeProgress, Is.EqualTo(40f / 84f).Within(0.0001f));
            Assert.That(_gun.Magazine, Is.EqualTo(4));
            Assert.That(shots, Is.Zero);
            Tick(1, mode);
            Assert.That(_gun.ChargeProgress, Is.Zero);

            Tick(83, mode, hold: true);
            Assert.That(_gun.Magazine, Is.EqualTo(4));
            Tick(1, mode, hold: true);
            Assert.That(_gun.Magazine, Is.EqualTo(3));
            Assert.That(shots, Is.EqualTo(1));
            Assert.That(_gun.Capture().Cooldown, Is.EqualTo(0.55d).Within(0.00001d));
            Assert.That(_pool.ActiveCount, Is.EqualTo(1));
        }

        [TestCase(30, 0)]
        [TestCase(60, 0)]
        [TestCase(120, 0)]
        [TestCase(144, 0)]
        [TestCase(30, 1)]
        [TestCase(60, 1)]
        [TestCase(120, 1)]
        [TestCase(144, 1)]
        public void SecondaryWeaponsKeepTheirCadenceAcrossRenderRates(int framesPerSecond, int choice)
        {
            Equip(choice);
            var view = _player.GetComponentInChildren<WeaponPresentation>();
            Assert.That(view, Is.Not.Null);
            view.enabled = false; // This parameterized test only pumps gameplay ticks, not Unity frames.
            Switch(WeaponSlotInput.Secondary);
            var shots = 0;
            _gun.ShotFired += () => shots++;
            var input = new TemporalInput(default, default, false, false, false, default, fireHeld: true);
            for (var frame = 0; frame < framesPerSecond * 2; frame++)
            {
                _director.Advance(1d / framesPerSecond, input);
            }

            Assert.That(shots, Is.EqualTo(choice == 0 ? 4 : 2));
            Assert.That(_gun.Magazine, Is.EqualTo(2));
            Assert.That(_pool.Generation, Is.EqualTo(choice == 0 ? 32 : 2));
        }

        [UnityTest]
        public IEnumerator ViewmodelFollowsARecalledMidpointWithoutAnExtraShot()
        {
            Equip(1);
            var presentation = _player.GetComponentInChildren<WeaponPresentation>();
            var before = presentation.ConfirmedShots;
            Tick(1, selection: WeaponSlotInput.Secondary);
            Tick(20);
            yield return null;
            Assert.That(GameObject.Find("ARC-03 Deadline Viewmodel"), Is.Not.Null);
            Assert.That(_gun.IsSwitching, Is.True);

            Tick(3, TemporalMode.Recall);
            yield return null;
            Assert.That(GameObject.Find("ARC-03 Deadline Viewmodel"), Is.Null);
            Assert.That(_gun.IsSwitching, Is.True);

            Tick(7);
            yield return null;
            Assert.That(GameObject.Find("ARC-03 Deadline Viewmodel"), Is.Not.Null);
            Assert.That(presentation.ConfirmedShots, Is.EqualTo(before));
        }

        [Test]
        public void ExchangeCancelsActionsAndDoesNotResetWeaponCooldown()
        {
            Equip(1);
            Fire();
            var cooldown = _gun.Capture().Cooldown;
            Tick(1, reload: true);
            Assert.That(_gun.IsReloading, Is.True);
            Tick(1, hold: true, selection: WeaponSlotInput.Secondary);
            Assert.That(_gun.IsReloading, Is.False);
            Assert.That(_gun.IsSwitching, Is.True);
            Assert.That(_gun.State(0).Cooldown, Is.EqualTo(cooldown - 2d * Step).Within(0.0001d));
            Tick(19, hold: true);
            Assert.That(_gun.ActiveSlot, Is.EqualTo(1));
            Assert.That(_gun.Magazine, Is.EqualTo(4));
            Assert.That(_gun.ChargeProgress, Is.Zero);
            Tick(17);
            Tick(35, hold: true);
            Assert.That(_gun.IsCharging, Is.True);
            Tick(1, selection: WeaponSlotInput.Primary);
            Assert.That(_gun.IsCharging, Is.False);
            Tick(36);
            Assert.That(_gun.ActiveSlot, Is.Zero);
            Assert.That(_gun.Magazine, Is.EqualTo(29));
            Assert.That(_gun.Reserve, Is.EqualTo(180));
            Assert.That(_gun.State(1).Magazine, Is.EqualTo(4));
        }

        [TestCase((int)TemporalMode.Reset)]
        [TestCase((int)TemporalMode.Recall)]
        public void PlayerRewindRestoresSlotsChargeAndSwitchPhaseWithoutPublishingEvents(int mode)
        {
            Equip(1);
            Grant(UpgradeId.SwapShot);
            Tick(1, hold: true);
            Tick(1, hold: true, selection: WeaponSlotInput.Secondary);
            Tick(6);
            var inSwitch = _gun.Capture();
            Tick(30);
            Tick(20, hold: true);
            Assert.That(_gun.ActiveSlot, Is.EqualTo(1));
            var charging = _gun.ChargeProgress;
            Assert.That(_effects.Charged, Is.True);
            Tick(20, hold: true);
            var shots = 0;
            var switches = 0;
            _gun.ShotFired += () => shots++;
            _gun.SwitchStarted += () => switches++;
            RewindRecordedTicks(20, (TemporalMode)mode);
            Assert.That(_gun.ChargeProgress, Is.EqualTo(charging).Within(0.000001f));
            RewindRecordedTicks(50, (TemporalMode)mode);
            Assert.That(_gun.ActiveSlot, Is.Zero);
            Assert.That(_gun.Capture().SwitchRemaining, Is.EqualTo(inSwitch.SwitchRemaining));
            Assert.That(_gun.State(0).Magazine, Is.EqualTo(29));
            Assert.That(_gun.State(1).Magazine, Is.EqualTo(4));
            Assert.That(_effects.Charged, Is.False);
            Assert.That(shots, Is.Zero);
            Assert.That(switches, Is.Zero);
        }

        [Test]
        public void OverridePreservesTheCurrentLoadoutAndExactCharge()
        {
            Equip(1);
            Switch(WeaponSlotInput.Secondary);
            Tick(28, hold: true);
            var prior = _gun.Capture();
            Tick(9, TemporalMode.Override, hold: true, selection: WeaponSlotInput.Primary);
            Assert.That(_director.Mode, Is.EqualTo(TemporalMode.Override));
            Assert.That(_gun.ActiveSlot, Is.EqualTo(1));
            Assert.That(_gun.State(0).Magazine, Is.EqualTo(prior.Primary.Magazine));
            Assert.That(_gun.State(1).Magazine, Is.EqualTo(prior.Secondary.Magazine));
            Assert.That(_gun.State(1).ChargeElapsed, Is.EqualTo(prior.Secondary.ChargeElapsed));
        }

        [Test]
        public void RailBoltPiercesDistinctTargetsAndRewindRestoresItsHitLedger()
        {
            Equip(1);
            var first = Target(1, 7f, doubleCollider: true);
            var second = Target(2, 10f);
            var third = Target(3, 12f);
            var fourth = Target(4, 14f);
            Launch(new ProjectileBallistics(WeaponId.Deadline, 3, 0, 0.85f, 0f, 0f, 0f, 0f, 0f), 90f);
            _pool.Simulate(0.022f);
            Assert.That(first.Hits, Is.EqualTo(1));
            Assert.That(_pool.TryReadProjectile(0, out var left, out _, out _, out _), Is.True);
            Assert.That(left, Is.EqualTo(1));
            _pool.Capture(1);
            _pool.Simulate(0.095f);
            Assert.That(first.Hits, Is.EqualTo(1));
            Assert.That(second.EffectiveDamage, Is.EqualTo(76.5f).Within(0.01f));
            Assert.That(third.EffectiveDamage, Is.EqualTo(65.025f).Within(0.01f));
            Assert.That(fourth.Hits, Is.Zero);
            Assert.That(_pool.ActiveCount, Is.Zero);

            _pool.Restore(1);
            Assert.That(first.Hits, Is.EqualTo(1));
            Assert.That(second.Hits, Is.EqualTo(1));
            Assert.That(third.Hits, Is.EqualTo(1));
            Assert.That(_pool.TryReadProjectile(0, out left, out _, out _, out _), Is.True);
            Assert.That(left, Is.EqualTo(1));
            _pool.Simulate(0.095f);
            Assert.That(first.Hits, Is.EqualTo(1));
            Assert.That(second.Hits, Is.EqualTo(2));
            Assert.That(third.Hits, Is.EqualTo(2));
        }

        [Test]
        public void RicochetLeavesTheSurfaceAndSnapshotsDistanceAndRemainingBounce()
        {
            Equip(1);
            var wall = new GameObject("Reflection test wall");
            wall.transform.position = TestRay.GetPoint(3f);
            var box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(4f, 2f, 0.2f);
            var flight = new ProjectileBallistics(WeaponId.Deadline, 3, 1, 0.85f, 0.8f, 0.015f, 0.45f, 0.30f, 5f);
            Physics.SyncTransforms();
            Launch(flight, 60f);
            _pool.Capture(1);
            _pool.Simulate(0.04f);
            var bolt = _pool.transform.GetChild(0);
            Assert.That(bolt.forward.z, Is.LessThan(-0.99f));
            Assert.That(bolt.position.z, Is.LessThan(wall.transform.position.z - 0.13f));
            Assert.That(_pool.TryReadProjectile(0, out _, out var ricochets, out var damage, out var distance), Is.True);
            Assert.That(ricochets, Is.Zero);
            Assert.That(damage, Is.EqualTo(48f).Within(0.001f));
            Assert.That(distance, Is.EqualTo(4f).Within(0.0001f));
            _pool.Simulate(0.005f);
            Assert.That(_pool.ActiveCount, Is.EqualTo(1));
            _pool.Restore(1);
            Assert.That(bolt.forward.z, Is.GreaterThan(0.99f));
            Assert.That(_pool.TryReadProjectile(0, out _, out ricochets, out _, out distance), Is.True);
            Assert.That(ricochets, Is.EqualTo(1));
            Assert.That(distance, Is.Zero);
        }

        [Test]
        public void CloseAndTerminalBallisticsUseProjectileDistanceDuringRecall()
        {
            Equip(1);
            var near = Target(1, 8f);
            var far = Target(2, 13f);
            Tick(25);
            Launch(new ProjectileBallistics(WeaponId.Deadline, 2, 0, 1f, 0f, 0.015f, 0.45f, 0.30f, 5f), 30f);
            Tick(12, TemporalMode.Recall);
            Assert.That(near.Hits, Is.EqualTo(1));
            Assert.That(far.Hits, Is.EqualTo(1));
            Assert.That(near.EffectiveDamage, Is.GreaterThan(39f));
            Assert.That(far.EffectiveDamage, Is.EqualTo(30f * (1f + 0.015f * 7.85f)).Within(0.12f));
        }

        [Test]
        public void ExtendedMagazinesAndFeedUsePerSlotCapacityAndAmmo()
        {
            Equip(0);
            Grant(UpgradeId.MagazineSize);
            Assert.That(_gun.Capacity(0), Is.EqualTo(40));
            Assert.That(_gun.Capacity(1), Is.EqualTo(8));
            Assert.That(_gun.State(0).Magazine, Is.EqualTo(30));
            Assert.That(_gun.State(1).Magazine, Is.EqualTo(6));

            Switch(WeaponSlotInput.Secondary);
            Assert.That(_gun.TryAutoFeed(3), Is.True);
            Assert.That(_gun.State(1).Magazine, Is.EqualTo(8));
            Assert.That(_gun.State(1).Reserve, Is.EqualTo(34));
            Assert.That(_gun.State(0).Magazine, Is.EqualTo(30));
            Assert.That(_gun.State(0).Reserve, Is.EqualTo(180));
        }

        [TestCase(false, 2)]
        [TestCase(true, 5)]
        public void DeadlineSnapshotsActualAdsPiercingAndSlowProjectileSpeed(bool ads, int penetrationBudget)
        {
            Equip(1);
            Grant(UpgradeId.SlowBallistics, UpgradeId.AdsPierce, UpgradeId.AdsPierce, UpgradeId.AdsPierce);
            var holstered = _gun.Capture();
            Switch(WeaponSlotInput.Secondary);
            _gun.AdvanceAim(.25f, ads, false);
            var unmodifiedSpeed = _gun.Tuning(1).Speed;
            const int chargeTicks = 84;
            for (var tick = 0; tick < chargeTicks - 1; tick++)
                _gun.Simulate(Step, false, false, true, TestRay, Vector3.up, _pool, TemporalMode.BulletTime, fireHeld: true);
            Assert.That(_gun.Magazine, Is.EqualTo(4), "Projectile speed does not change charge/cycle timing.");
            _gun.Simulate(Step, false, false, true, TestRay, Vector3.up, _pool, TemporalMode.BulletTime, fireHeld: true);
            Assert.That(_gun.Magazine, Is.EqualTo(3));
            Assert.That(_gun.Capture().Cooldown, Is.EqualTo(.55d).Within(.00001d));
            Assert.That(_pool.TryReadProjectile(0, out var left, out _, out var damage, out _), Is.True);
            Assert.That(left, Is.EqualTo(penetrationBudget));
            Assert.That(damage, Is.EqualTo(90f));

            _gun.Restore(holstered);
            _director.Advance(0d, default);
            Assert.That(_pool.TryReadFlight(0, out var start, out var launchSpeed, out _), Is.True);
            Assert.That(launchSpeed, Is.EqualTo(unmodifiedSpeed * 1.30f).Within(.0001f));
            _pool.Simulate((float)Step);
            Assert.That(_gun.ActiveType, Is.EqualTo(WeaponType.Carbine));
            Assert.That(_pool.TryReadFlight(0, out var end, out var speed, out _), Is.True);
            Assert.That(speed, Is.EqualTo(launchSpeed));
            Assert.That(Vector3.Distance(start.origin, end.origin), Is.EqualTo(launchSpeed * Step).Within(.001d));
        }

        [TestCase(1, .20f)]
        [TestCase(2, .30f)]
        [TestCase(3, .50f)]
        public void RushOrderIsReloadSpeedNotAnOverlargeTimeDiscount(int rank, float bonus)
        {
            Equip(1);
            var stock = _gun.ReloadFor(0);
            for (var level = 0; level < rank; level++) Grant(UpgradeId.FastReload);
            Assert.That(_gun.ReloadFor(0), Is.EqualTo(stock / (1f + bonus)).Within(.00001f));
            Fire();
            _gun.Simulate(Step, false, true, true, TestRay, Vector3.up, _pool);
            Assert.That(_gun.IsReloading, Is.True);
        }

        [Test]
        public void DeadlineRankThreeHitsSixUniqueTargetsAndNeverPaysMultipleHitboxes()
        {
            Equip(1);
            Grant(UpgradeId.AdsPierce, UpgradeId.AdsPierce, UpgradeId.AdsPierce);
            var targets = new WeaponTestTarget[7];
            for (var index = 0; index < targets.Length; index++)
                targets[index] = Target(index + 1, 7f + index * 1.05f, doubleCollider: true);

            Launch(_gun.BallisticsFor(1, true), 90f);
            for (var tick = 0; tick < 16; tick++) _pool.Simulate(.006f);
            for (var index = 0; index < 6; index++)
                Assert.That(targets[index].Hits, Is.EqualTo(1), $"Target index {index}");
            Assert.That(targets[6].Hits, Is.Zero);
            Assert.That(_pool.ActiveCount, Is.Zero);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void RicochetRankBanksOffRealSurfacesWithIndependentRetention(int rank)
        {
            Equip(1);
            for (var level = 0; level < rank; level++) Grant(UpgradeId.Ricochet);
            var front = new GameObject("Bank Shot front");
            front.transform.position = TestRay.GetPoint(2f);
            front.AddComponent<BoxCollider>().size = new Vector3(3f, 2f, .2f);
            var rear = new GameObject("Bank Shot rear");
            rear.transform.position = TestRay.GetPoint(-2f);
            rear.AddComponent<BoxCollider>().size = new Vector3(3f, 2f, .2f);
            Physics.SyncTransforms();

            Launch(_gun.BallisticsFor(0, false), 60f);
            _pool.Capture(1);
            for (var used = 1; used <= rank; used++)
            {
                _pool.Simulate(used == 1 ? .022f : .036f);
                Assert.That(_pool.TryReadProjectile(0, out _, out var left, out var damage, out _), Is.True);
                Assert.That(left, Is.EqualTo(rank - used));
                Assert.That(damage, Is.EqualTo(60f * Mathf.Pow(.8f, used)).Within(.001f));
            }
            _pool.Simulate(.05f);
            Assert.That(_pool.ActiveCount, Is.Zero);
            _pool.Restore(1);
            Assert.That(_pool.TryReadProjectile(0, out _, out var restored, out _, out _), Is.True);
            Assert.That(restored, Is.EqualTo(rank));
        }

        [TestCase(true, true, 1, 2)]
        [TestCase(false, true, 0, 0)]
        [TestCase(true, false, 0, 0)]
        public void CornerOfficePaysOnlyOnceAfterARealAimedSurfaceBank(bool aimed, bool linked, int before, int after)
        {
            Equip(1);
            Grant(UpgradeId.Ricochet, UpgradeId.Ricochet);
            if (linked) Grant(UpgradeId.AdsPierce);
            Assert.That(_build.Powered(Circuit.CornerOffice), Is.EqualTo(linked));

            var shot = new Ray(new Vector3(0f, 100f, 5f), Vector3.forward);
            AddBankWall(shot.GetPoint(2f));
            AddBankWall(shot.GetPoint(-2f));
            Physics.SyncTransforms();
            Launch(_gun.BallisticsFor(0, aimed), 60f, shot);
            Assert.That(_pool.TryReadProjectile(0, out var budget, out var banks, out _, out _), Is.True);
            Assert.That(budget, Is.EqualTo(before), "Launching alone must never pay the synergy.");
            Assert.That(banks, Is.EqualTo(2));
            _pool.Capture(1);

            _pool.Simulate(.022f);
            Assert.That(_pool.TryReadProjectile(0, out budget, out banks, out _, out _), Is.True);
            Assert.That(budget, Is.EqualTo(after));
            Assert.That(banks, Is.EqualTo(1));
            _pool.Capture(2);

            _pool.Simulate(.038f);
            Assert.That(_pool.TryReadProjectile(0, out budget, out banks, out _, out _), Is.True);
            Assert.That(budget, Is.EqualTo(after), "The second bounce must not pay again.");
            Assert.That(banks, Is.Zero);

            _pool.Restore(2);
            _pool.Simulate(.038f);
            Assert.That(_pool.TryReadProjectile(0, out budget, out banks, out _, out _), Is.True);
            Assert.That(budget, Is.EqualTo(after), "Rewind after the first bank preserves the spent flag.");
            _pool.Restore(1);
            _pool.Simulate(.022f);
            Assert.That(_pool.TryReadProjectile(0, out budget, out banks, out _, out _), Is.True);
            Assert.That(budget, Is.EqualTo(after), "Rewinding before the first bank restores its effect, without stacking.");
        }

        [Test]
        public void CornerOfficeRealBankReachesTheExtraActorButNeverPassesTheWall()
        {
            Equip(1);
            Grant(UpgradeId.Ricochet, UpgradeId.AdsPierce);
            var shot = new Ray(new Vector3(0f, 100f, 5f), Vector3.forward);
            var hidden = Target(40, 8.6f, height: 100f);
            var one = Target(41, 4f, true, 100f);
            var two = Target(42, 3f, true, 100f);
            var extra = Target(43, 2f, true, 100f);
            var exhausted = Target(44, 1f, height: 100f);
            AddBankWall(shot.GetPoint(2f));
            Physics.SyncTransforms();

            Launch(_gun.BallisticsFor(0, true), 60f, shot);
            for (var tick = 0; tick < 25; tick++) _pool.Simulate(.006f);
            Assert.That(hidden.Hits, Is.Zero);
            Assert.That(one.Hits, Is.EqualTo(1));
            Assert.That(two.Hits, Is.EqualTo(1));
            Assert.That(extra.Hits, Is.EqualTo(1));
            Assert.That(exhausted.Hits, Is.Zero);
            Assert.That(_pool.ActiveCount, Is.Zero);
        }

        private static void AddBankWall(Vector3 centre)
        {
            var wall = new GameObject("Corner Office bank wall");
            wall.transform.position = centre;
            wall.AddComponent<BoxCollider>().size = new Vector3(3f, 2f, .2f);
        }

        [Test]
        public void KnifeWaveSkipsTheBladeContactAndPassesMultipleEnemiesButNotCover()
        {
            Equip(1);
            var blade = Target(10, 6f, doubleCollider: true);
            var one = Target(11, 7f, doubleCollider: true);
            var two = Target(12, 8.5f, doubleCollider: true);
            var three = Target(13, 10f, doubleCollider: true);
            var four = Target(14, 11.5f, doubleCollider: true);
            var hidden = Target(15, 13f);
            var wall = new GameObject("Knife wave occluder");
            wall.transform.position = TestRay.GetPoint(7.4f);
            wall.AddComponent<BoxCollider>().size = new Vector3(3f, 2f, .2f);
            var paid = new RoomTargetMask();
            paid.Add(blade.RewardId);

            Physics.SyncTransforms();
            _pool.LaunchKnifeWave(TestRay, 9f, 21f, paid, piercing: true);
            for (var tick = 0; tick < 36; tick++) _pool.Simulate(.012f);
            Assert.That(blade.Hits, Is.Zero);
            foreach (var target in new[] { one, two, three, four })
            {
                Assert.That(target.Hits, Is.EqualTo(1));
                Assert.That(target.EffectiveDamage, Is.EqualTo(21f));
            }
            Assert.That(hidden.Hits, Is.Zero);
            Assert.That(_pool.ActiveCount, Is.Zero);
        }

        [Test]
        public void StaticWallStopsPiercingRoundBeforeTarget()
        {
            Equip(1);
            var target = Target(1, 11f);
            var wall = new GameObject("Piercing obstruction");
            wall.transform.position = TestRay.GetPoint(2f);
            wall.AddComponent<BoxCollider>().size = new Vector3(4f, 2f, 0.2f);
            Launch(new ProjectileBallistics(WeaponId.Deadline, 4, 0, 0.85f, 0f, 0f, 0f, 0f, 0f), 90f);
            _pool.Simulate(0.10f);
            Assert.That(_pool.ActiveCount, Is.Zero);
            Assert.That(target.Hits, Is.Zero);
        }

        [Test]
        public void WarmProjectileMovementWritesAndRestoresHistoryWithoutManagedAllocations()
        {
            Equip(1);
            var flight = new ProjectileBallistics(WeaponId.Deadline, 3, 1, 0.85f, 0.8f, 0f, 0f, 0f, 0f);
            Assert.That(_pool.TryLaunchVolley(TestRay, Vector3.up, Vector3.zero, 0.2f, 5f, 10f, 0.05f, 20f, Physics.DefaultRaycastLayers, false, false, flight, 8, 7f, 0f, 0f), Is.True);
            for (var tick = 0; tick < 16; tick++)
            {
                _pool.Simulate((float)Step);
                _pool.Capture(1);
                _pool.Restore(1);
            }

            var before = System.GC.GetAllocatedBytesForCurrentThread();
            for (var tick = 0; tick < 120; tick++)
            {
                _pool.Simulate((float)Step);
                _pool.Capture(1);
                _pool.Restore(1);
            }

            var allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.Zero);
            Assert.That(_pool.ActiveCount, Is.EqualTo(8));
        }

        private Ray TestRay => new(new Vector3(0f, 3f, 5f), Vector3.forward);

        [UnityTest]
        public IEnumerator TerminationFiresAgainAfterTheRealViewmodelCycleClears()
        {
            Equip(0);
            Switch(WeaponSlotInput.Secondary);
            yield return null;
            yield return null;
            var view = _player.GetComponentInChildren<WeaponPresentation>();
            Assert.That(view, Is.Not.Null);
            Assert.That(view.isActiveAndEnabled, Is.True);
            var shots = 0;
            _gun.ShotFired += () => shots++;
            var held = new TemporalInput(default, default, false, false, false, default, fireHeld: true);
            _director.Advance(Step, held);
            Assert.That(shots, Is.EqualTo(1));
            Assert.That(view.IsActionCyclePosePending(WeaponId.Termination), Is.True);
            for (var tick = 0; tick < 74; tick++) _director.Advance(Step, held);
            Assert.That(shots, Is.EqualTo(1));
            yield return null;
            yield return null;
            Assert.That(view.IsActionCyclePosePending(WeaponId.Termination), Is.False);
            _director.Advance(Step, held);
            Assert.That(shots, Is.EqualTo(2));
        }

        private void RewindRecordedTicks(int ticks, TemporalMode mode)
        {
            var keys = new TemporalSelection();
            keys.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, keys);
            var rate = mode == TemporalMode.Reset ? 4d / 3d : 2d;
            var wall = ticks * Step / rate;
            var before = _director.PlayerTimeline.Cursor;
            while (wall > 0.00000001d)
            {
                var slice = System.Math.Min(wall, Step);
                _director.Advance(slice, input);
                wall -= slice;
            }

            Assert.That(_director.PlayerTimeline.Cursor, Is.EqualTo(before - ticks));
        }

        private void Equip(int choice)
        {
            Assert.That(_route.ConfirmSecondary(choice), Is.True);
            Assert.That(_route.ConfirmUpgrade(0), Is.True);
            _build = new RunUpgradeState();
            _effects = new PlayerUpgradeEffects(_build, _player.Motor, _gun);
            _player.Combat.BindUpgrades(_build, _effects);
            _director.SealHistory();
        }

        private void Grant(params UpgradeId[] ids)
        {
            foreach (var id in ids)
            {
                var definitions = _route.Progression.DebugDefinitions;
                var definition = System.Array.Find(definitions, candidate => candidate.Id == id);
                Assert.That(definition, Is.Not.Null, id.ToString());
                Assert.That(_build.Acquire(definition), Is.True, id.ToString());
            }
        }

        private void Fire(bool trigger = true)
        {
            _gun.Simulate(Step, trigger, false, true, TestRay, Vector3.up, _pool);
        }

        private void Switch(WeaponSlotInput selection)
        {
            Tick(1, selection: selection);
            Tick(SwitchTicks - 1);
        }

        private void Tick(int count, TemporalMode mode = TemporalMode.Normal, bool hold = false, bool reload = false, WeaponSlotInput selection = WeaponSlotInput.None)
        {
            var keys = new TemporalSelection();
            keys.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, keys, fireHeld: hold, reloadPressed: reload, weaponSelection: selection);
            for (var index = 0; index < count; index++)
            {
                _director.Advance(Step, input);
            }
        }

        private WeaponTestTarget Target(int id, float distance, bool doubleCollider = false, float height = 3f)
        {
            var host = new GameObject($"Weapon Target {id}");
            host.transform.position = new Vector3(0f, height, distance);
            var target = host.AddComponent<WeaponTestTarget>();
            target.Initialize(id);
            host.AddComponent<BoxCollider>().size = new Vector3(0.7f, 0.7f, 0.2f);
            if (doubleCollider)
            {
                var rear = new GameObject("Second hitbox");
                rear.transform.SetParent(host.transform, false);
                rear.transform.localPosition = new Vector3(0f, 0f, 0.45f);
                rear.AddComponent<BoxCollider>().size = new Vector3(0.7f, 0.7f, 0.2f);
            }

            return target;
        }

        private void Launch(in ProjectileBallistics flight, float damage, Ray? ray = null)
        {
            Assert.That(_pool.TryLaunchVolley(ray ?? TestRay, Vector3.up, Vector3.zero, 100f, 1.1f, 100f, 0.05f, damage, Physics.DefaultRaycastLayers, false, false, flight, 1, 0f, 0f, 0f), Is.True);
        }
    }

    internal sealed class WeaponTestTarget : MonoBehaviour, ICombatDamageable
    {
        public CombatHealth Health { get; private set; }
        public int RewardId { get; private set; }
        internal int Hits { get; private set; }
        internal float EffectiveDamage { get; private set; }

        internal void Initialize(int id)
        {
            RewardId = id;
            Health = gameObject.AddComponent<CombatHealth>();
            Health.Restore(Health.Maximum);
        }

        DamageResult ICombatDamageable.Hit(Collider collider, float amount, bool reducedMotion, out bool weakPoint)
        {
            weakPoint = false;
            EffectiveDamage = amount;
            Hits++;
            return new DamageResult(Mathf.RoundToInt(amount), false);
        }
    }
}
#endif
