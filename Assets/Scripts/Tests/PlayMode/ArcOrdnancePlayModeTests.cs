#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class ArcOrdnancePlayModeTests
    {
        private const double Step = TemporalTimeline.TickDuration;
        private const float Tick = (float)Step;
        private static readonly Vector3 s_range = new(186f, 85f, -194f);
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private SectorRoute _route;
        private TemporalProjectileEmitter _pool;
        private GameObject _fixture;

        [UnitySetUp]
        public IEnumerator PrepareRange()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Security Sector.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
            _director.ExecutorTestInvulnerable = true;
            _pool = _director.PlayerProjectiles;
            _fixture = new GameObject("QA / ARC range");
            _fixture.transform.position = s_range;
            _director.SetRewardSelection(false);
        }

        [UnityTearDown]
        public IEnumerator ClearRange()
        {
            if (_fixture != null) Object.Destroy(_fixture);
            yield return null;
        }

        [Test]
        public void ASeveranceRoundCanBankOffTheFloorWallAndRoofAndReplayOnlyErasedContacts()
        {
            Hull();
            var direction = new Vector3(0f, -.55f, .83f).normalized;
            var touches = new List<Vector3>();
            _director.ArcCuePlayed += (cue, point) => { if (cue == ArcCue.SeveranceBounce) touches.Add(point - s_range); };
            Assert.That(Shoot(WeaponId.Severance, new Ray(s_range + Vector3.up * 1.25f, direction), speed: 26f), Is.True);
            Ticks(6);
            Assert.That(touches, Is.Empty);
            var heldGeneration = _pool.Generation;

            var didBank = 0;
            while (touches.Count == 0 && didBank++ < 36) Ticks(1);
            Assert.That(touches.Count, Is.EqualTo(1));
            Assert.That(touches[0].y, Is.EqualTo(0f).Within(.03f));
            Ticks(2);
            Ticks(4, TemporalMode.Override);
            Assert.That(_pool.TryReadArc(0, out _, out var restored, out _, out _, out _, out _), Is.True);
            Assert.That(restored.direction.y, Is.LessThan(0f));
            Assert.That(touches.Count, Is.EqualTo(1), "Restore itself may not publish a second contact");
            Ticks(45);
            Assert.That(touches.Count, Is.EqualTo(4)); // the first floor contact was erased by Override
            Assert.That(Vector3.Distance(touches[0], touches[1]), Is.LessThan(.03f));
            Assert.That(touches[2].z, Is.EqualTo(4f).Within(.03f));
            Assert.That(touches[3].y, Is.EqualTo(3.2f).Within(.03f));
            Assert.That(_pool.Generation, Is.EqualTo(heldGeneration), "The recovered disk was not a new shot");
        }

        [Test]
        public void AChargeFuseUsesWorldTimeInsteadOfWallTimeAndCaptureKeepsTheBounceState()
        {
            Hull();
            var armed = new Vector3(0f, .92f, 0f);
            var count = 0;
            _director.ArcCuePlayed += (cue, _) => { if (cue == ArcCue.RestructuringBurst) count++; };
            Assert.That(Shoot(WeaponId.Restructuring, new Ray(s_range + armed, new Vector3(.16f, -.21f, 1f)), speed: 19f), Is.True);
            Ticks(26);
            Assert.That(_pool.TryReadArc(0, out _, out var before, out _, out _, out var remaining, out _), Is.True);

            _director.SetRewardSelection(true);
            Ticks(120);
            _director.SetRewardSelection(false);
            Assert.That(_pool.TryReadArc(0, out _, out var paused, out _, out _, out var pausedTime, out _), Is.True);
            Assert.That(Vector3.Distance(before.origin, paused.origin), Is.LessThan(.0001f));
            Assert.That(pausedTime, Is.EqualTo(remaining));

            var oldCursor = _director.WorldTimeline.Cursor;
            Ticks(48, TemporalMode.BulletTime);
            Assert.That(_pool.TryReadArc(0, out _, out _, out _, out _, out var slowRemaining, out _), Is.True);
            Assert.That(remaining - slowRemaining, Is.EqualTo((_director.WorldTimeline.Cursor - oldCursor) * Step).Within(.001f));
            Assert.That(_director.WorldTimeline.Cursor - oldCursor, Is.InRange(4, 23));
            Ticks(240);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(_pool.ActiveCount, Is.Zero);
        }

        [Test]
        public void OvertimeKeepsThePlayersOldForwardAndUpAndDoesNotResetOnRecall()
        {
            var prior = s_range + Vector3.up * 1.35f;
            _player.PlaceAt(prior, Quaternion.LookRotation(Vector3.forward, Vector3.up));
            Physics.SyncTransforms();
            _director.SealHistory();
            Ticks(50);
            _player.PlaceAt(prior + Vector3.right * 5f, Quaternion.LookRotation(Vector3.left, Vector3.down));
            Physics.SyncTransforms();
            Ticks(10);
            var old = _director.ReadArcPose(ArcProfile.LookbackTicks);
            var now = _player.AimRay;
            var echoes = 0;
            _director.ArcCuePlayed += (cue, _) => { if (cue == ArcCue.OvertimeEcho) echoes++; };
            Assert.That(Shoot(WeaponId.Overtime, now, speed: 20f, up: _player.AimUp), Is.True);
            Assert.That(_pool.ActiveCount, Is.EqualTo(2));
            Assert.That(_pool.TryReadArc(1, out var kind, out var echo, out var normal, out var delay, out _, out _), Is.True);
            Assert.That(kind, Is.EqualTo(ArcKind.Echo));
            Assert.That(delay, Is.EqualTo(ArcProfile.EchoDelay));
            Assert.That(Vector3.Distance(echo.origin, old.Aim.origin), Is.LessThan(.001f));
            Assert.That(Vector3.Dot(echo.direction, old.Aim.direction), Is.GreaterThan(.999f));
            Assert.That(Vector3.Dot(echo.direction, now.direction), Is.LessThan(.8f));
            Assert.That(Vector3.Dot(normal, old.Up), Is.GreaterThan(.99f));
            Assert.That(Vector3.Dot(normal, _player.AimUp), Is.LessThan(-.8f));

            Ticks(30, TemporalMode.Recall);
            Assert.That(_pool.TryReadArc(1, out _, out _, out _, out var afterRecall, out _, out _), Is.True);
            Assert.That(afterRecall, Is.LessThan(delay - .20f));
            Assert.That(echoes, Is.Zero);
            var wait = Mathf.CeilToInt(afterRecall / Tick);
            Ticks(wait - 2);
            Assert.That(echoes, Is.Zero, "Elapsed Recall time alone must not early-release the farther-delayed echo.");
            Ticks(3);
            Assert.That(echoes, Is.EqualTo(1));
            Ticks(54);
            Assert.That(echoes, Is.EqualTo(1));
        }

        [Test]
        public void EchoIsFencedByOcclusionAtItsRecordedOriginAndCannotSurviveRoomHistorySeal()
        {
            _player.PlaceAt(s_range, Quaternion.identity);
            Physics.SyncTransforms();
            _director.SealHistory();
            Ticks(46);
            var old = _director.ReadArcPose(ArcProfile.LookbackTicks);
            _player.PlaceAt(s_range + Vector3.right * 4f, Quaternion.identity);
            Physics.SyncTransforms();
            Assert.That(Shoot(WeaponId.Overtime, _player.AimRay, up: _player.AimUp), Is.True);
            var echoes = 0;
            _director.ArcCuePlayed += (cue, _) => { if (cue == ArcCue.OvertimeEcho) echoes++; };
            Box(old.Aim.origin - s_range, Vector3.one * 1.65f);
            Ticks(Mathf.CeilToInt(ArcProfile.EchoDelay / Tick) + 3);
            Assert.That(echoes, Is.Zero);
            Assert.That(_pool.TryReadArc(1, out _, out _, out _, out _, out _, out _), Is.False);
            Assert.That(Shoot(WeaponId.Overtime, _player.AimRay, up: _player.AimUp), Is.True);
            _director.SealHistory();
            Ticks(Mathf.CeilToInt(ArcProfile.EchoDelay / Tick) + 4);
            Assert.That(echoes, Is.Zero);
            Assert.That(_pool.ActiveCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator OvertimeFiresOnTheTriggerTickAndItsLaterEchoIsStrongerForOneRound()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Security Route Stage 05A.1.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
            _director.ExecutorTestInvulnerable = true;
            _pool = _director.PlayerProjectiles;
            Assert.That(_route.Seamless, Is.True);
            var mod = 1 << (int)WeaponModifier.GyroscopicStabilizer;
            Assert.That(_route.DebugLootWeapon(WeaponId.Overtime, WeaponRarity.Rare, mod, 77, true), Is.True);
            var gun = _route.Weapon;
            Assert.That(gun.ActiveDefinition.Id, Is.EqualTo(WeaponId.Overtime));
            var before = gun.Magazine;
            _player.PlaceAt(s_range, Quaternion.identity);
            Physics.SyncTransforms();
            _director.SealHistory();
            Assert.That(gun.ActiveDefinition.Tuning.Charge, Is.Zero);
            var fire = new TemporalInput(default, default, false, false, true, default, fireHeld: false);
            var echoes = 0;
            _director.ArcCuePlayed += (cue, _) => { if (cue == ArcCue.OvertimeEcho) echoes++; };
            _director.Advance(Step, fire);
            Assert.That(gun.Magazine, Is.EqualTo(before - 1));
            Assert.That(_pool.Generation, Is.EqualTo(2u));
            Assert.That(_pool.TryReadArc(1, out var kind, out _, out _, out var delay, out _, out _), Is.True);
            Assert.That(kind, Is.EqualTo(ArcKind.Echo));
            Assert.That(delay, Is.EqualTo(.85f).Within(.0001f));
            Assert.That(_pool.TryReadProjectile(0, out _, out _, out var primary, out _), Is.True);
            Assert.That(_pool.TryReadProjectile(1, out _, out _, out var echo, out _), Is.True);
            Assert.That(echo, Is.GreaterThan(primary * 1.7f));
            Assert.That(echo + primary, Is.EqualTo(gun.DamageFor(gun.ActiveSlot) * 1.30f).Within(.05f));
            Ticks(Mathf.CeilToInt(ArcProfile.EchoDelay / Tick) - 2);
            Assert.That(echoes, Is.Zero);
            Ticks(4);
            Assert.That(echoes, Is.EqualTo(1));
            Assert.That(gun.Magazine, Is.EqualTo(before - 1));
        }

        [Test]
        public void OnlyTheArmedMicroVolleyFitsAtThePoolLimit()
        {
            var ray = new Ray(s_range, Vector3.forward);
            var allowed = ArcProfile.Read(WeaponId.Micromanagement).ActiveLimit;
            for (var i = 0; i < allowed / 3; i++)
                Assert.That(Shoot(WeaponId.Micromanagement, ray, pellets: 3), Is.True);

            var generation = _pool.Generation;
            Assert.That(Shoot(WeaponId.Micromanagement, ray, pellets: 3), Is.False);
            Assert.That(_pool.Generation, Is.EqualTo(generation));
            Assert.That(_pool.ActiveCount, Is.EqualTo(allowed));
        }

        [Test]
        public void RelayHitsAnUnobstructedNeighbourButDoesNotArcThroughAWall()
        {
            var guards = Guards(2);
            PlaceBody(guards[0], new Vector3(0f, 0f, 2f));
            PlaceBody(guards[1], new Vector3(0f, 0f, 5f));
            var before = guards.Select(guard => guard.Health.PreciseCurrent).ToArray();
            Assert.That(Shoot(WeaponId.ChainOfCommand, new Ray(s_range, Vector3.forward), damage: 20f), Is.True);
            for (var i = 0; i < 16; i++) _pool.SimulateArc(Tick);
            Assert.That(before[0] - guards[0].Health.PreciseCurrent, Is.EqualTo(14f), "Direct torso hit");
            // The chain attenuation is fractional; the guard resolves its final hit as integer HP.
            Assert.That(ArcProfile.CommandRetention(0), Is.EqualTo(.62f).Within(.0001f));
            Assert.That(before[1] - guards[1].Health.PreciseCurrent, Is.EqualTo(12f));

            // Same bodies and distances, only a wall changes between the two shots.
            guards[0].Health.RestorePrecise(before[0]);
            guards[1].Health.RestorePrecise(before[1]);
            Box(new Vector3(0f, 0f, 3.6f), new Vector3(4f, 4f, .32f));
            Assert.That(Shoot(WeaponId.ChainOfCommand, new Ray(s_range, Vector3.forward), damage: 20f), Is.True);
            for (var i = 0; i < 16; i++) _pool.SimulateArc(Tick);
            Assert.That(before[0] - guards[0].Health.PreciseCurrent, Is.EqualTo(14f), "Direct torso hit");
            Assert.That(guards[1].Health.PreciseCurrent, Is.EqualTo(before[1]));
        }

        [TestCase(true, 18, 72, 33, 30)]
        [TestCase(false, 30, 180, 12, 12)]
        public void ChainOfCommandAndComplianceUseTheirOwnAmmoDamageAndTriggerCadence(bool chain, int magazine, int reserve, int damage, int intervalTicks)
        {
            var definition = chain
                ? Resources.Load<WeaponDefinition>("ARC Armory/ARC-07 Chain of Command")
                : UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/ARC-01 Compliance.asset");
            Assert.That(definition.Id, Is.EqualTo(chain ? WeaponId.ChainOfCommand : WeaponId.Compliance));
            var gun = _route.Weapon;
            gun.StartWithWeapon(definition);
            var ammo = gun.Magazine;
            var ray = new Ray(s_range, Vector3.forward);
            void Trigger(bool fire) => gun.Simulate(Step, fire, false, true, ray, Vector3.up, _pool, fireHeld: fire);
            Trigger(true);
            Assert.That(_pool.TryReadProjectile(0, out _, out _, out var firstDamage, out _), Is.True);
            for (var tick = 1; tick < intervalTicks - 1; tick++) Trigger(false);
            Trigger(true);
            Assert.That(gun.Magazine, Is.EqualTo(ammo - 1), "An early trigger cannot spend ammo.");
            Trigger(true);
            Assert.That(new[] { ammo, gun.Reserve, firstDamage, gun.Magazine }, Is.EqualTo(new[] { magazine, reserve, (float)damage, magazine - 2 }),
                "Magazine, reserve, projectile damage and remaining rounds after exactly one interval.");
        }

        [TestCase(8f, false, true)]
        [TestCase(8f, true, false)]
        [TestCase(12f, false, false)]
        public void ChainOfCommandRelaysAtTheNewReachOnlyWithLineOfSightAndReplaysAfterRestore(float separation, bool occluded, bool relays)
        {
            var guards = Guards(2);
            PlaceBody(guards[0], new Vector3(0f, 0f, 2.4f));
            PlaceBody(guards[1], new Vector3(separation, 0f, 2.4f));
            if (occluded) Box(new Vector3(separation * .5f, 0f, 2.4f), new Vector3(.3f, 3f, 3f));
            var mainHp = guards[0].Health.PreciseCurrent;
            var relayHp = guards[1].Health.PreciseCurrent;
            var definition = Resources.Load<WeaponDefinition>("ARC Armory/ARC-07 Chain of Command");
            var gun = _route.Weapon;
            gun.StartWithWeapon(definition);
            var aim = new Ray(s_range, Vector3.forward);
            gun.Simulate(Step, true, false, true, aim, Vector3.up, _pool, fireHeld: true);
            Assert.That(_pool.TryReadProjectile(0, out _, out _, out var raw, out _), Is.True);
            var links = 0;
            _director.ArcCuePlayed += (cue, _) => { if (cue == ArcCue.CommandLink) links++; };
            _pool.Capture(2);
            guards[0].Capture(2);
            guards[1].Capture(2);
            for (var replay = 0; replay < 2; replay++)
            {
                for (var tick = 0; tick < 30; tick++) _pool.SimulateArc(Tick);
                Assert.That(mainHp - guards[0].Health.PreciseCurrent, Is.EqualTo(Mathf.RoundToInt(raw * .7f)));
                Assert.That(relayHp - guards[1].Health.PreciseCurrent, Is.EqualTo(relays ? Mathf.RoundToInt(raw * .62f) : 0), "The secondary hit does not use a body multiplier.");
                Assert.That(links, Is.EqualTo(relays ? replay + 1 : 0));
                if (replay != 0) break;
                _pool.Restore(2);
                guards[0].Restore(2);
                guards[1].Restore(2);
                Assert.That(guards[0].Health.PreciseCurrent, Is.EqualTo(mainHp));
                Assert.That(guards[1].Health.PreciseCurrent, Is.EqualTo(relayHp));
            }
        }

        [Test]
        public void FusedSplashHitsOnceAndAnOccludedTargetDoesNotLoseHealth()
        {
            var guards = Guards(2);
            PlaceBody(guards[0], new Vector3(-1.4f, 0f, 2f));
            PlaceBody(guards[1], new Vector3(1.5f, 0f, 2f));
            // Keep the delayed charge at guard height: the test range is in mid-air,
            // and the orb now falls in world time. Only the divider occludes the right guard.
            Box(new Vector3(0f, -.35f, 1.15f), new Vector3(8f, .5f, 7f));
            Box(new Vector3(.7f, 0f, 1.15f), new Vector3(.22f, 4f, 4.2f));
            var before = guards.Select(guard => guard.Health.PreciseCurrent).ToArray();
            Assert.That(Shoot(WeaponId.Restructuring, new Ray(s_range, Vector3.forward), speed: 1.55f, damage: 40f), Is.True);
            for (var i = 0; i < 148; i++) _pool.SimulateArc(Tick);
            Assert.That(before[0] - guards[0].Health.PreciseCurrent, Is.InRange(20f, 36f));
            Assert.That(guards[1].Health.PreciseCurrent, Is.EqualTo(before[1]));
            var once = guards[0].Health.PreciseCurrent;
            for (var i = 0; i < 18; i++) _pool.SimulateArc(Tick);
            Assert.That(guards[0].Health.PreciseCurrent, Is.EqualTo(once));
        }

        private SecurityEnemy[] Guards(int count)
        {
            var soldiers = _route.Current.Enemies.Where(enemy => enemy.Kind is SecurityEnemyKind.Guard or SecurityEnemyKind.Drone)
                .OrderBy(enemy => enemy.Kind != SecurityEnemyKind.Guard).Take(count).ToArray();
            Assert.That(soldiers.Length, Is.EqualTo(count), "This fixture needs the entry room's authored combatants.");
            Assert.That(soldiers.Take(2).All(enemy => enemy.Kind == SecurityEnemyKind.Guard), Is.True);
            return soldiers;
        }

        private void PlaceBody(SecurityEnemy enemy, Vector3 local)
        {
            enemy.SetEncounterReady(true);
            enemy.Health.Restore(enemy.Health.Maximum);
            Physics.SyncTransforms();
            var offset = enemy.Body.bounds.center - enemy.transform.position;
            enemy.transform.position = s_range + local - offset;
            Physics.SyncTransforms();
        }

        private void Hull()
        {
            Box(new Vector3(0f, -.25f, 1.5f), new Vector3(15f, .5f, 16f));
            Box(new Vector3(0f, 3.45f, 1.5f), new Vector3(15f, .5f, 16f));
            Box(new Vector3(0f, 1.6f, 4.25f), new Vector3(15f, 4.1f, .5f));
        }

        private void Box(Vector3 local, Vector3 size)
        {
            var wall = new GameObject("QA / static hull", typeof(BoxCollider));
            wall.transform.SetParent(_fixture.transform, false);
            wall.transform.localPosition = local;
            wall.GetComponent<BoxCollider>().size = size;
            Physics.SyncTransforms();
        }

        private bool Shoot(WeaponId id, Ray ray, float speed = 42f, int pellets = 1, float damage = 18f, Vector3? up = null)
        {
            var kind = ArcProfile.Read(id).Kind;
            var ballistics = new ProjectileBallistics(id, kind == ArcKind.Disk ? 2 : 1,
                kind == ArcKind.Disk ? 3 : kind == ArcKind.Fuse ? 4 : 0, .74f, kind == ArcKind.Disk ? .87f : 1f,
                0f, 0f, 0f, 0f);
            return _pool.TryLaunchVolley(ray, up ?? Vector3.up, Vector3.zero, speed, 1.58f, 47f, .09f, damage,
                Physics.DefaultRaycastLayers, false, false, ballistics, pellets, 0f, 0f, 0f);
        }

        private void Ticks(int count, TemporalMode mode = TemporalMode.Normal)
        {
            var power = new TemporalSelection();
            power.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, power);
            for (var i = 0; i < count; i++) _director.Advance(Step, input);
        }
    }
}
#endif
