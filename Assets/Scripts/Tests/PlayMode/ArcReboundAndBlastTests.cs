#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class ArcReboundAndBlastTests
    {
        private const float Tick = (float)TemporalTimeline.TickDuration;
        private static readonly Vector3 s_origin = new(162f, 90f, -104f);
        private TemporalDirector _director;
        private TemporalProjectileEmitter _pool;
        private PlaygroundPlayer _player;
        private SectorRoute _route;

        [UnitySetUp]
        public IEnumerator Prepare()
        {
            yield return SceneManager.LoadSceneAsync("Security Sector", LoadSceneMode.Single);
            yield return null;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _pool = _director.PlayerProjectiles;
            _player.enabled = false;
            _director.ExecutorTestInvulnerable = true;
        }

        [Test]
        public void SeveranceReturnsFromBodiesAndStrengthensOncePerBank()
        {
            _director.SetRewardSelection(false);
            var pair = _route.Current.Enemies.Where(enemy => enemy.Kind == SecurityEnemyKind.Guard).Take(2).ToArray();
            Assert.That(pair.Length, Is.EqualTo(2));
            // Bank head-on from the actual torso capsule, not the broad movement collider.
            for (var i = 0; i < pair.Length; i++)
            {
                var guard = pair[i];
                var center = s_origin + (i == 0 ? 2f : -2f) * Vector3.forward;
                guard.transform.rotation = i == 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
                Place(guard, center);
                var torso = guard.MagneticBody;
                guard.transform.rotation = Quaternion.FromToRotation(torso.transform.up, Vector3.up) * guard.transform.rotation;
                Physics.SyncTransforms();
                guard.transform.position += center - torso.bounds.center;
            }
            Physics.SyncTransforms();
            var touches = 0;
            _director.ArcCuePlayed += (cue, point) => { if (cue == ArcCue.SeveranceBounce) touches++; };
            var first = pair[0].Health.PreciseCurrent;
            var second = pair[1].Health.PreciseCurrent;
            Fire(WeaponId.Severance, s_origin, Vector3.forward, 10f);
            var disks = ArcArmory.AppendTo().Single(g => g.Id == WeaponId.Severance);
            Assert.That(disks.Tuning.Radius, Is.GreaterThan(.23f));
            TickUntil(() => touches == 1, 21);
            Assert.That(first - pair[0].Health.PreciseCurrent, Is.EqualTo(7f).Within(.0001f));
            Assert.That(_pool.TryReadProjectile(0, out _, out var bounces, out var power, out _), Is.True);
            Assert.That(bounces, Is.EqualTo(2));
            Assert.That(power, Is.EqualTo(13f).Within(.0001f));
            Assert.That(_pool.TryReadFlight(0, out var ray, out _, out _), Is.True);
            Assert.That(Vector3.Dot(ray.direction, Vector3.forward), Is.LessThan(-.94f));
            _pool.Capture(2);
            TickUntil(() => touches == 2, 27);
            Assert.That(second - pair[1].Health.PreciseCurrent, Is.EqualTo(9f));
            Assert.That(_pool.TryReadProjectile(0, out _, out _, out power, out _), Is.True);
            Assert.That(power, Is.EqualTo(16f).Within(.0001f));
            _pool.Restore(2);
            Assert.That(_pool.TryReadProjectile(0, out _, out bounces, out power, out _), Is.True);
            Assert.That(power, Is.EqualTo(13f).Within(.0001f));
            Assert.That(bounces, Is.EqualTo(2));
            Assert.That(touches, Is.EqualTo(2), "Restore must not play another bank.");
            Step(85);
            Assert.That(_pool.ActiveCount, Is.Zero, "A body-to-body loop must exhaust its finite bank count.");
            Assert.That(touches, Is.EqualTo(4), "Only the two erased banks can be replayed.");
            Assert.That(ArcProfile.DiskPower(100), Is.EqualTo(2.5f));
        }

        [Test]
        public void ChronoBoltFreezesOnlyTheAuthoritativeDirectTargetAndCannotStack()
        {
            _director.SetRewardSelection(false);
            var pair = _route.Current.Enemies.Where(enemy => enemy.Kind == SecurityEnemyKind.Guard).Take(2).ToArray();
            Assert.That(pair.Length, Is.EqualTo(2));
            Place(pair[0], s_origin + 2f * Vector3.forward);
            Place(pair[1], s_origin + 4f * Vector3.forward);
            var before = pair.Select(e => e.Health.PreciseCurrent).ToArray();
            var stasis = 0;
            _director.WeaponModContact += contact =>
            {
                if (contact.Payload == WeaponPayload.Stasis && contact.Stage == WeaponModStage.Applied) stasis++;
            };
            var definition = ArcArmory.AppendTo().Single(g => g.Id == WeaponId.SeveranceMkII);
            var tuning = definition.Tuning;
            void Shot()
            {
                var effects = new ProjectileBallistics(definition.Id, 1, 0, 1f, 1f, 0f, 0f, 0f, 0f);
                Assert.That(_pool.TryLaunchVolley(new Ray(s_origin, Vector3.forward), Vector3.up, Vector3.zero,
                    tuning.Speed, tuning.Lifetime, tuning.Range, tuning.Radius, 10f, Physics.DefaultRaycastLayers,
                    false, false, effects, 1, 0f, 0f, 0f), Is.True);
                // Legacy/player clock does not advance this bolt or grant a contact.
                for (var tick = 0; tick < 10; ++tick) _pool.Simulate(Tick);
                Assert.That(_pool.ActiveCount, Is.EqualTo(1));
                Step(10);
                Assert.That(_pool.ActiveCount, Is.Zero);
            }

            Shot();
            Assert.That(stasis, Is.EqualTo(1));
            Shot();
            Assert.That(stasis, Is.EqualTo(1), "Contiguous hits respect the existing world-clock stasis cooldown.");
            Assert.That(before[0] - pair[0].Health.PreciseCurrent, Is.EqualTo(14f).Within(.0001f));
            Assert.That(pair[1].Health.PreciseCurrent, Is.EqualTo(before[1]));
        }

        [Test]
        public void RestructuringFallsInWorldSpaceAndItsPathSurvivesRestore()
        {
            _director.SetRewardSelection(false);
            Fire(WeaponId.Restructuring, s_origin, Vector3.forward, 10f);
            Step(18);
            _pool.Capture(2);
            Step(42);
            Assert.That(_pool.TryReadFlight(0, out var first, out var speed, out _), Is.True);
            Assert.That(first.origin.y, Is.LessThan(s_origin.y - 1f));
            Assert.That(first.direction.y, Is.LessThan(-.2f));
            _pool.Restore(2);
            Step(42);
            Assert.That(_pool.TryReadFlight(0, out var replay, out var after, out _), Is.True);
            Assert.That(Vector3.Distance(replay.origin, first.origin), Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(replay.direction, first.direction), Is.LessThan(.0001f));
            Assert.That(after, Is.EqualTo(speed).Within(.0001f));
        }

        [Test]
        public void ImpactBurstCatchesADistantNeighbourAndItsBloomFollowsHistory()
        {
            _director.SetRewardSelection(false);
            var pair = _route.Current.Enemies.Where(enemy => enemy.Kind == SecurityEnemyKind.Guard).Take(2).ToArray();
            Place(pair[0], s_origin + 2f * Vector3.forward);
            Place(pair[1], s_origin + 4.1f * Vector3.right + 1.4f * Vector3.forward);
            var hp = pair.Select(e => e.Health.PreciseCurrent).ToArray();
            var bursts = 0;
            _director.ArcCuePlayed += (cue, point) => { if (cue == ArcCue.RestructuringBurst) bursts++; };
            Fire(WeaponId.Restructuring, s_origin, Vector3.forward, 20f);
            _pool.Capture(1);
            TickUntil(() => bursts > 0, 20);
            _pool.Capture(2);
            Assert.That(_pool.ActiveCount, Is.Zero);
            Assert.That(pair[0].Health.PreciseCurrent, Is.LessThan(hp[0]));
            Assert.That(pair[1].Health.PreciseCurrent, Is.LessThan(hp[1]));
            _pool.Present(_director.WorldTimeline, TemporalMode.Normal, true);
            var bloom = _pool.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "Restructuring / compression front" && r.enabled);
            Assert.That(bloom.sharedMaterial.shader.isSupported, Is.True);
            Assert.That(bloom.sharedMaterial.shader.name, Is.EqualTo("MERIDIAN/Compression Front"));
            _pool.Restore(1);
            _pool.Present(_director.WorldTimeline, TemporalMode.Override, true);
            Assert.That(bloom.enabled, Is.False);
            _pool.Restore(2);
            _pool.Present(_director.WorldTimeline, TemporalMode.Override, false);
            Assert.That(bloom.enabled, Is.True);
            var block = new MaterialPropertyBlock();
            bloom.GetPropertyBlock(block);
            Assert.That(block.GetVector("_Phase").z, Is.EqualTo(1f));
            Step(90);
            _pool.Present(_director.WorldTimeline, TemporalMode.Normal, true);
            Assert.That(bloom.enabled, Is.False);
            Assert.That(bursts, Is.EqualTo(1));
        }

        [Test]
        public void EnforcerFrontStopsTheOrbAndItsBlastButDoesNotShieldTheBack()
        {
            // Enter the authored third room so the Enforcer is in WorldActors for splash.
            Assert.That(_route.ConfirmSecondary(0), Is.True);
            Assert.That(_route.ConfirmUpgrade(0), Is.True);
            Move(4f);
            for (var room = 0; room < 2; room++)
            {
                foreach (var guard in _route.Current.Enemies) _director.DamageTarget(guard, guard.Body, 600f, out _);
                _director.Advance(TemporalTimeline.TickDuration, default);
                Assert.That(_route.ConfirmUpgrade(0), Is.True);
                Move(28f + room * 30f);
                Move(34f + room * 30f);
            }
            var enforcer = _route.Current.Enemies.First(enemy => enemy.Kind == SecurityEnemyKind.Enforcer);
            Place(enforcer, s_origin);
            var forward = enforcer.transform.forward;
            var shield = enforcer.transform.Find("Front Shield").GetComponent<Collider>();
            Assert.That(shield.enabled, Is.True);
            var hp = enforcer.Health.PreciseCurrent;
            var blocks = 0;
            var bursts = 0;
            _director.ProjectileHit += impact => { if (impact.Shielded) blocks++; };
            _director.ArcCuePlayed += (cue, _) => { if (cue == ArcCue.RestructuringBurst) bursts++; };
            Fire(WeaponId.Restructuring, shield.bounds.center + forward * 2.2f, -forward, 42f);
            Step(17);
            Assert.That(_pool.ActiveCount, Is.Zero);
            Assert.That(blocks, Is.EqualTo(1));
            Assert.That(bursts, Is.EqualTo(1));
            enforcer.transform.position += forward * 1.5f;
            Physics.SyncTransforms();
            Step(145);
            Assert.That(enforcer.Health.PreciseCurrent, Is.EqualTo(hp), "A shield catch cannot leave a delayed bomb behind the moving guard.");
            Fire(WeaponId.Restructuring, enforcer.Body.bounds.center - forward * 2.2f, forward, 42f);
            Step(17);
            Assert.That(bursts, Is.EqualTo(2));
            Assert.That(enforcer.Health.PreciseCurrent, Is.LessThan(hp));
        }

        private void Step(int ticks)
        {
            for (var i = 0; i < ticks; i++) _pool.SimulateArc(Tick);
        }

        private void TickUntil(System.Func<bool> condition, int limit)
        {
            for (var i = 0; i < limit && !condition(); i++) Step(1);
            Assert.That(condition(), Is.True);
        }

        private void Fire(WeaponId id, Vector3 origin, Vector3 direction, float damage)
        {
            var tuning = ArcArmory.AppendTo().Single(g => g.Id == id).Tuning;
            var effects = new ProjectileBallistics(id, 1, id == WeaponId.Severance ? 3 : 4, .74f, 1f, 0f, 0f, 0f, 0f);
            Assert.That(_pool.TryLaunchVolley(new Ray(origin, direction), Vector3.up, Vector3.zero, tuning.Speed, tuning.Lifetime,
                tuning.Range, tuning.Radius, damage, Physics.DefaultRaycastLayers, false, false, effects, 1, 0f, 0f, 0f), Is.True);
        }

        private static void Place(SecurityEnemy enemy, Vector3 center)
        {
            enemy.SetEncounterReady(true);
            enemy.Health.Restore(enemy.Health.Maximum);
            Physics.SyncTransforms();
            enemy.transform.position += center - enemy.Body.bounds.center;
            Physics.SyncTransforms();
        }

        private void Move(float z)
        {
            _player.GetComponent<GravityMotor>().ResetAt(new Vector3(0f, .89f, z), Quaternion.identity);
            Physics.SyncTransforms();
            _director.Advance(0d, default);
        }
    }
}
#endif
