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
    public sealed class RunProgressionTests
    {
        private const double Step = TemporalTimeline.TickDuration;

        private SectorRoute _route;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private RunProgression _progression;

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Security Sector", LoadSceneMode.Single);
            yield return null;
            LocateScene();
        }

        [UnityTest]
        public IEnumerator KeyboardConfirmsOnceAndRestartClearsBuildAndPaidKills()
        {
            var priorRun = _progression.Build;
            using (var keyboard = new SyntheticKeyboard())
            {
                InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState(Key.Digit2, Key.Digit3));
                yield return null;
                yield return null;
                Assert.That(_route.SelectingSecondary, Is.False);
                Assert.That(_director.RewardSelection, Is.True);
                Assert.That(priorRun.Revision, Is.Zero);
                Assert.That(_player.Combat.Weapon.Definition(1).Id, Is.EqualTo(WeaponId.Deadline));
                InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState(Key.Digit2));
                yield return null;
                yield return null;
            }

            Assert.That(_director.RewardSelection, Is.False);
            Assert.That(priorRun.Revision, Is.EqualTo(1));
            Assert.That(_director.PlayerTimeline.Count, Is.EqualTo(1));
            Assert.That(_director.Mode, Is.EqualTo(TemporalMode.Normal));
            _director.Energy.Spend(50d);
            var rewardId = ((ICombatDamageable)_route.Current.Enemies[0]).RewardId;
            _director.Energy.Reward(rewardId);
            _director.RequestRestart();
            Tick(1);
            yield return null;
            yield return null;
            LocateScene();

            Assert.That(_progression.Build, Is.Not.SameAs(priorRun));
            Assert.That(_progression.Build.Revision, Is.Zero);
            Assert.That(_progression.PlayerEffects.State.Kinetic, Is.Zero);
            Assert.That(_progression.Build.BonusPerks, Is.Empty);
            Assert.That(_director.Energy.Current, Is.EqualTo(100f));
            Assert.That(_director.RewardSelection, Is.True);
            Assert.That(_route.SelectingSecondary, Is.True);
            Assert.That(_player.Combat.Weapon.HasSecondary, Is.False);
            Assert.That(_progression.Selection.Count, Is.Zero);
            ConfirmStart();
            _director.Energy.Spend(60d);
            var before = _director.Energy.Current;
            _director.Energy.Reward(rewardId);
            Assert.That(_director.Energy.Current, Is.EqualTo(before + 20f));
        }

        [Test]
        public void CapacityRankCreditsOnceAndKillsStillShareTheNonRewoundLedger()
        {
            ConfirmStart();
            var energy = _director.Energy;
            energy.Spend(55d);
            var before = energy.Current;
            var maximum = energy.Maximum;
            Assert.That(_progression.DebugGrant(Definition(UpgradeId.EnergyCapacity)), Is.True);
            Assert.That(energy.Maximum, Is.EqualTo(maximum + 25f));
            Assert.That(energy.Current, Is.EqualTo(before + 25f));

            _director.SealHistory();
            Assert.That(energy.Current, Is.EqualTo(before + 25f));
            Tick(30);
            MoveTo(new Vector3(0f, 0.89f, 4f));
            Tick(21);
            var enemy = _route.Current.Enemies[0];
            before = energy.Current;
            Assert.That(_director.DamageTarget(enemy, enemy.Body, 500, out _).Killed, Is.True);
            Assert.That(energy.Current, Is.EqualTo(before + (_route.Generated ? _route.KillEnergy(enemy.Kind) : 20f)));
            Tick(2);
            Tick(3, TemporalMode.Override);
            CompleteAbility();
            Assert.That(enemy.Health.Alive, Is.True);
            before = energy.Current;
            Assert.That(_director.DamageTarget(enemy, enemy.Body, 500, out _).Killed, Is.True);
            Assert.That(energy.Current, Is.EqualTo(before));
        }

        [Test]
        public void RecallEfficiencyAndTheEndpointBlastStillRespectSolidCover()
        {
            ConfirmStart();
            Grant(UpgradeId.RewindBlast, UpgradeId.EnergyEfficiency);
            var origin = new Vector3(0f, .89f, 4f);
            MoveTo(origin);
            var enemy = _route.Current.Enemies[0];
            var covered = _route.Current.Enemies[1];
            enemy.transform.position = origin + Vector3.right * 1.70f;
            covered.transform.position = origin - Vector3.right * 1.70f;
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.transform.position = origin - Vector3.right * .85f;
            blocker.transform.localScale = new Vector3(.20f, 2.1f, 2f);
            Physics.SyncTransforms();
            try
            {
                if (enemy.EscalationShield > 0) _director.DamageTarget(enemy, enemy.Body, enemy.EscalationShield, out _);
                _director.SealHistory();
                Tick(65);
                var exposedHp = enemy.Health.PreciseCurrent;
                var coveredHp = covered.Health.PreciseCurrent;
                var shield = covered.EscalationShield;
                var cost = _director.Energy.Cost(TemporalMode.Recall);
                Assert.That(cost, Is.EqualTo(20.8f).Within(.001f));
                var energy = _director.Energy.Current;
                Tick(18, TemporalMode.Recall);
                Assert.That(_progression.Echo.Remaining, Is.Zero, "A travelling Recall must not explode.");
                CompleteAbility();
                Assert.That(_director.Energy.Current, Is.EqualTo(energy - cost * .3f).Within(.002f));
                Assert.That(_progression.Echo.Position, Is.EqualTo(origin).Using(Vector3Comparer(.12f)));
                Assert.That(enemy.Health.PreciseCurrent, Is.LessThan(exposedHp), "An exposed living target was in blast reach.");
                Assert.That(covered.Health.PreciseCurrent, Is.EqualTo(coveredHp), "The nearer test wall blocks the other target.");
                Assert.That(covered.EscalationShield, Is.EqualTo(shield));
                var after = enemy.Health.PreciseCurrent;
                CompleteAbility();
                Assert.That(enemy.Health.PreciseCurrent, Is.EqualTo(after), "A rewind finish is a single event.");
            }
            finally
            {
                Object.DestroyImmediate(blocker);
            }
        }

        [Test]
        public void ResetAndOverridePreserveNewPerkRanksWithoutRetiredTimedDebuffs()
        {
            ConfirmStart();
            Grant(UpgradeId.GeneralDamage);
            MoveTo(new Vector3(0f, .89f, 4f));
            var enemy = _route.Current.Enemies[0];
            Tick(75);
            Tick(18, TemporalMode.Override);
            CompleteAbility();
            Assert.That(enemy.InstabilityRemaining, Is.Zero);
            Assert.That(_progression.PlayerEffects.State.ExploitWindow, Is.Zero);
            Assert.That(_progression.Echo.Remaining, Is.Zero);
            Tick(18);
            Tick(4, TemporalMode.Override);
            CompleteAbility();
            Assert.That(enemy.InstabilityRemaining, Is.Zero);
            Assert.That(_progression.PlayerEffects.State.ExploitWindow, Is.Zero);
            Tick(40, TemporalMode.Reset);
            CompleteAbility();
            Assert.That(_progression.Build.Level(UpgradeId.GeneralDamage), Is.EqualTo(1));
            Assert.That(_progression.Build.Level(UpgradeId.ResidualMemory), Is.Zero);
            Assert.That(enemy.InstabilityRemaining, Is.Zero);
        }

        [Test]
        public void SlowBallisticsKeepsBoltLaunchVelocityWithoutChangingTheFireCooldown()
        {
            ConfirmStart();
            Grant(UpgradeId.SlowBallistics, UpgradeId.MagazineSize);
            var gun = _player.Combat.Weapon;
            var tuning = gun.Tuning(gun.ActiveSlot);
            Assert.That(gun.MagazineCapacity, Is.EqualTo(tuning.Magazine + tuning.MagazinePerLevel));
            Assert.That(gun.Magazine, Is.EqualTo(tuning.Magazine));
            var roundsPerMinute = gun.RoundsPerMinute(TemporalMode.Normal);
            Assert.That(gun.RoundsPerMinute(TemporalMode.BulletTime), Is.EqualTo(roundsPerMinute));

            Tick(1, TemporalMode.BulletTime, true);
            Assert.That(gun.Magazine, Is.EqualTo(tuning.Magazine - 1));
            var cooldown = gun.Capture().Cooldown;
            Assert.That(cooldown, Is.EqualTo(60d / roundsPerMinute).Within(.00001d));
            var pool = _director.PlayerProjectiles;
            Assert.That(pool.TryReadFlight(0, out var start, out var launchSpeed, out _), Is.True);
            Assert.That(launchSpeed, Is.EqualTo(tuning.Speed * 1.30f).Within(.0001f));
            CompleteAbility();
            Assert.That(gun.Capture().Cooldown, Is.EqualTo(cooldown));
            Tick(1, fire: true);
            Assert.That(gun.Magazine, Is.EqualTo(tuning.Magazine - 1));
            Assert.That(pool.TryReadFlight(0, out var end, out var retainedSpeed, out _), Is.True);
            Assert.That(retainedSpeed, Is.EqualTo(launchSpeed));
            Assert.That(Vector3.Distance(start.origin, end.origin), Is.EqualTo(launchSpeed * Step).Within(.001d));
            Assert.That(gun.ProjectileSpeed(TemporalMode.Normal), Is.EqualTo(tuning.Speed));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        [TestCase(144)]
        public void ResetQualificationTracksRealHistoryAcrossRefreshRatesWithoutOldShieldOrShotBuff(int fps)
        {
            ConfirmStart();
            var reported = 0;
            _director.AbilityCompleted += (mode, _) => { if (mode == TemporalMode.Reset) reported++; };
            FrameAdvance(fps, fps, TemporalMode.Normal);
            FrameAdvance(fps, Mathf.RoundToInt(.04f * fps), TemporalMode.Reset);
            CompleteAbility();
            Assert.That(reported, Is.Zero, "A tap does not meet the deliberate ability qualification.");
            Assert.That(_progression.PlayerEffects.State.SecondDraft, Is.Zero);

            FrameAdvance(fps, Mathf.CeilToInt(.30f * fps), TemporalMode.Reset);
            CompleteAbility();
            Assert.That(reported, Is.EqualTo(1));
            Assert.That(_progression.PlayerEffects.State.SecondDraft, Is.Zero);
            Assert.That(_progression.PlayerEffects.State.QualityAssurance, Is.Zero);
            var hp = _player.Combat.Health.Current;
            Assert.That(_director.DamagePlayer(20), Is.True);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(hp - 20));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OverrideStillQualifiesAtAutomaticBoundariesWithoutRetiredExploitBuff(bool emptyEnergy)
        {
            ConfirmStart();
            var completed = 0;
            _director.AbilityCompleted += (mode, _) => { if (mode == TemporalMode.Override) completed++; };
            Tick(38);
            if (emptyEnergy)
            {
                var energy = _director.Energy;
                energy.Spend(energy.Current - 6d);
            }

            Tick(20, TemporalMode.Override);
            Assert.That(_director.Mode, Is.EqualTo(TemporalMode.Normal));
            if (emptyEnergy) Assert.That(_director.Energy.Current, Is.Zero);
            else Assert.That(_director.Energy.Empty, Is.False);
            Assert.That(completed, Is.EqualTo(1));
            Assert.That(_progression.PlayerEffects.State.ExploitWindow, Is.Zero);
        }

        [Test]
        public void SwitchingRewindsAndSealingHistoryDoNotProduceARewindBlast()
        {
            ConfirmStart();
            Grant(UpgradeId.RewindBlast);
            var count = 0;
            _director.RewindEnded += (mode, _) => { if (mode == TemporalMode.Recall) count++; };
            Tick(70);
            Tick(19, TemporalMode.Recall);
            Tick(1, TemporalMode.Override);
            Assert.That(count, Is.Zero, "Chaining into another rewind is not a settled endpoint.");
            Assert.That(_progression.Echo.Remaining, Is.Zero);
            CompleteAbility();

            Tick(60);
            Tick(18, TemporalMode.Recall);
            _director.SealHistory();
            Assert.That(count, Is.Zero, "Service sealing is not a player rewind finish.");
            Assert.That(_progression.Echo.Remaining, Is.Zero);
        }

        [Test]
        public void WarmSchedulerAndEffectiveStatsStayAllocationFree()
        {
            ConfirmStart();
            Grant(UpgradeId.GeneralDamage, UpgradeId.EnergyEfficiency, UpgradeId.SlowBallistics);
            Tick(140);
            var gun = _player.Combat.Weapon;
            var energy = _director.Energy;
            var checksum = 0f;
            var before = System.GC.GetAllocatedBytesForCurrentThread();
            for (var index = 0; index < 240; index++)
            {
                checksum += gun.EffectiveDamage + gun.RoundsPerMinute(TemporalMode.BulletTime) + gun.ProjectileSpeed(TemporalMode.BulletTime) + energy.Cost(TemporalMode.Recall);
                _director.Advance(Step, default);
            }

            var allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(checksum, Is.GreaterThan(0f));
            Assert.That(allocated, Is.Zero);
            Assert.That(_director.PlayerTimeline.Count, Is.LessThanOrEqualTo(_director.PlayerTimeline.Capacity));
            Assert.That(_director.WorldTimeline.Count, Is.LessThanOrEqualTo(_director.WorldTimeline.Capacity));
        }

        private void LocateScene()
        {
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _progression = _route.Progression;
            _player.enabled = false;
        }

        private void ConfirmStart()
        {
            Assert.That(_route.ConfirmSecondary(0), Is.True);
            Assert.That(_route.ConfirmUpgrade(0), Is.True);
        }

        private RunUpgradeDefinition Definition(UpgradeId id)
        {
            return System.Array.Find(_progression.DebugDefinitions, definition => definition.Id == id);
        }

        private void Grant(params UpgradeId[] ids)
        {
            foreach (var id in ids)
            {
                if (_progression.Build.Level(id) == 0)
                {
                    Assert.That(_progression.DebugGrant(Definition(id)), Is.True);
                }
            }
        }

        private void MoveTo(Vector3 position)
        {
            _player.Motor.ResetAt(position, Quaternion.identity);
            Physics.SyncTransforms();
            CompleteAbility();
        }

        private void Tick(int count, TemporalMode mode = TemporalMode.Normal, bool fire = false)
        {
            Advance(count, Step, mode, fire);
        }

        private void FrameAdvance(int fps, int frames, TemporalMode mode)
        {
            Advance(frames, 1d / fps, mode, false);
        }

        private void Advance(int count, double seconds, TemporalMode mode, bool fire)
        {
            var keys = new TemporalSelection();
            keys.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, keys, fireHeld: fire);
            for (var index = 0; index < count; index++)
            {
                _director.Advance(seconds, input);
            }
        }

        private void CompleteAbility()
        {
            _director.Advance(0d, default);
        }

        private System.Collections.Generic.IEqualityComparer<Vector3> Vector3Comparer(float distance)
        {
            return new UnityEngine.TestTools.Utils.Vector3EqualityComparer(distance);
        }
    }
}
#endif
