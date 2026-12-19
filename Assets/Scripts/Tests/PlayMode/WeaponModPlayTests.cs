#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class WeaponModPlayTests
    {
        private const float Step = (float)TemporalTimeline.TickDuration;
        private TemporalDirector _director;
        private TemporalProjectileEmitter _pool;
        private SecurityEnemy _first;
        private SecurityEnemy _second;
        private WeaponModEffects Effects => _director.WeaponModEffects;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05A.1", LoadSceneMode.Single);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _pool = _director.PlayerProjectiles;
            player.enabled = false;
            player.CameraRig.ReducedMotion = true;
            if (route.Current.State == EncounterState.Waiting)
            {
                var bounds = route.Current.CombatZone.bounds;
                player.PlaceAt(new Vector3(bounds.center.x, 0.89f, bounds.min.z + 0.55f), Quaternion.identity);
                Physics.SyncTransforms();
                _director.Advance(0d, default);
            }

            route.Current.DebugReleaseAll();
            Assert.That(route.Current.Enemies.Length, Is.GreaterThanOrEqualTo(2));
            _first = route.Current.Enemies[0];
            _second = route.Current.Enemies[1];
            for (var index = 0; index < route.Current.Enemies.Length; index++)
            {
                var enemy = route.Current.Enemies[index];
                enemy.SetEncounterReady(true);
                enemy.transform.position = new Vector3(index == 1 ? 2.8f : index * 36f, 130f, 0f);
                enemy.transform.rotation = Quaternion.identity;
            }

            Physics.SyncTransforms();
            _director.SealHistory();
        }

        [Test]
        public void RepeatedThermicHitsDoNotStackAndRewardSelectionFreezesWorldTimers()
        {
            BreakPersonalShield(_first);
            var start = _first.Health.PreciseCurrent;
            var initial = 0;
            var pulses = 0;
            _director.WeaponModContact += cue =>
            {
                if (cue.Payload != WeaponPayload.Thermic) return;
                if (cue.Stage == WeaponModStage.Applied) initial++;
                if (cue.Stage == WeaponModStage.Tick) pulses++;
            };

            Apply(WeaponPayload.Thermic, 0.40f);
            Apply(WeaponPayload.Thermic, 0.45f);
            Assert.That(Effects.ActiveCount, Is.EqualTo(1));
            Assert.That(initial, Is.EqualTo(1));

            _director.SetRewardSelection(true);
            TickLedger(160);
            Assert.That(pulses, Is.Zero);
            Assert.That(_first.Health.PreciseCurrent, Is.EqualTo(start));
            _director.SetRewardSelection(false);

            TickLedger(140);
            Assert.That(pulses, Is.EqualTo(3));
            Assert.That(Effects.ActiveCount, Is.Zero);
            Assert.That(_first.Health.PreciseCurrent, Is.LessThan(start));
        }

        [Test]
        public void ArcDoesNotCrossOpaqueCoverAndFindsTheSameTargetOnceVisible()
        {
            BreakPersonalShield(_second);
            var source = _first.Body.bounds;
            var target = _second.Body.bounds;
            var center = (source.center + target.center) * 0.5f;
            var wall = new GameObject("Payload LOS — test wall");
            var cover = wall.AddComponent<BoxCollider>();
            cover.size = new Vector3(0.16f, 4f, 4f);
            wall.transform.position = center;
            Physics.SyncTransforms();
            var health = _second.Health.PreciseCurrent;
            var arcs = 0;
            _director.WeaponModContact += cue => { if (cue.Payload == WeaponPayload.Arc) arcs++; };

            try
            {
                Apply(WeaponPayload.Arc, 5f);
                Assert.That(_second.Health.PreciseCurrent, Is.EqualTo(health));
                Assert.That(arcs, Is.Zero);
                cover.enabled = false;
                Physics.SyncTransforms();
                Apply(WeaponPayload.Arc, 5f);
                Assert.That(_second.Health.PreciseCurrent, Is.LessThan(health));
                Assert.That(arcs, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void EchoCapturesItsCountdownAndApplyingItTwiceStillFiresOnce()
        {
            var discharges = 0;
            _director.WeaponModContact += cue =>
            {
                if (cue.Payload == WeaponPayload.Echo && cue.Stage == WeaponModStage.Discharged) discharges++;
            };

            Apply(WeaponPayload.Echo, 2.8f);
            Apply(WeaponPayload.Echo, 3.2f);
            TickLedger(30);
            Effects.Capture(2);
            TickLedger(44);
            Assert.That(discharges, Is.Zero);
            TickLedger(1);
            Assert.That(discharges, Is.EqualTo(1));
            Assert.That(Effects.ActiveCount, Is.Zero);
            Effects.Restore(2);
            Assert.That(Effects.ActiveCount, Is.EqualTo(1));
            TickLedger(44);
            Assert.That(discharges, Is.EqualTo(1));
            TickLedger(1);
            Assert.That(discharges, Is.EqualTo(2));
        }

        [Test]
        public void RewindBeforeApplicationRemovesThePendingEchoAndBulletTimeUsesWorldSteps()
        {
            var discharges = 0;
            _director.WeaponModContact += cue =>
            {
                if (cue.Payload == WeaponPayload.Echo && cue.Stage == WeaponModStage.Discharged) discharges++;
            };
            TickDirector(12, TemporalMode.Normal);
            Apply(WeaponPayload.Echo, 2.7f);
            TickDirector(70, TemporalMode.BulletTime);
            Assert.That(_director.Mode, Is.EqualTo(TemporalMode.BulletTime));
            Assert.That(Effects.ActiveCount, Is.EqualTo(1));
            Assert.That(discharges, Is.Zero);
            TickDirector(45, TemporalMode.Override);
            Assert.That(Effects.ActiveCount, Is.Zero);
            TickDirector(120, TemporalMode.Normal);
            Assert.That(discharges, Is.Zero);
        }

        [Test]
        public void PrimaryPayloadReceivesItsDirectDamageTradeoffOnlyWhenTheBulletHits()
        {
            var point = _first.Body.bounds.center;
            var aim = new Ray(point - Vector3.right * 2f, Vector3.right);
            BreakPersonalShield(_first);
            var baseline = _first.Health.PreciseCurrent;
            LaunchAtEnemy(aim, WeaponPayload.None);
            var raw = baseline - _first.Health.PreciseCurrent;
            _first.Health.RestorePrecise(baseline);
            LaunchAtEnemy(aim, WeaponPayload.Stasis);
            var reduced = baseline - _first.Health.PreciseCurrent;
            Assert.That(raw, Is.Positive);
            Assert.That(raw, Is.EqualTo(20f));
            // SecurityEnemy quantizes incoming damage once, after the payload multiplier.
            Assert.That(reduced, Is.EqualTo(Mathf.RoundToInt(20f * 0.92f)));
            Assert.That(_first.ChillRemaining, Is.Positive);
        }

        [Test]
        public void PrimaryPayloadIsNotAppliedWhenAnAblativeShieldAbsorbsItsProjectile()
        {
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var reward = ((ICombatDamageable)_first).RewardId;
            var chosenSeed = 0;
            while (chosenSeed < 1024 && SecurityEnemy.RollEscalation(chosenSeed, route.CurrentNode.Id, reward, 0xD6E8FEB9u) >= .19f)
            {
                chosenSeed++;
            }

            Assert.That(chosenSeed, Is.LessThan(1024));
            _first.ConfigureEscalation(route.CurrentNode, chosenSeed);
            _first.Initialize(_director.WorldTimeline.Capacity);
            Physics.SyncTransforms();
            var before = _first.Health.PreciseCurrent;
            var shield = _first.EscalationShield;
            Assert.That(shield, Is.Positive, "The fixture uses the stock room shield roll.");
            var impacts = 0;
            _director.ProjectileHit += impact =>
            {
                if (impact.FromPlayer && impact.Shielded && impact.Damage.Absorbed)
                {
                    impacts++;
                }
            };
            var point = _first.Body.bounds.center;
            LaunchAtEnemy(new Ray(point - Vector3.right * 2f, Vector3.right), WeaponPayload.Stasis);
            Assert.That(impacts, Is.EqualTo(1));
            Assert.That(_first.EscalationShield, Is.LessThan(shield));
            Assert.That(_first.Health.PreciseCurrent, Is.EqualTo(before));
            Assert.That(_first.ChillRemaining, Is.Zero);
        }

        private void BreakPersonalShield(SecurityEnemy enemy)
        {
            if (enemy.EscalationShield <= 0f)
            {
                return;
            }

            var baseline = enemy.Health.PreciseCurrent;
            var block = _director.DamageTarget(enemy, enemy.Body, enemy.EscalationShield, out _);
            Assert.That(block.Absorbed, Is.True);
            Assert.That(enemy.EscalationShield, Is.Zero);
            Assert.That(enemy.Health.PreciseCurrent, Is.EqualTo(baseline));
        }

        private void LaunchAtEnemy(Ray aim, WeaponPayload payload)
        {
            _pool.ClearProjectiles();
            var flight = new ProjectileBallistics(WeaponId.Directive, 1, 0, 0f, 0f, 0f, 0f, 0f, 0f,
                payload: payload, payloadStrength: 1.05f);
            Assert.That(_pool.TryLaunchVolley(aim, Vector3.up, Vector3.zero, 100f, 1f, 90f, 0.025f, 20f,
                Physics.DefaultRaycastLayers, false, false, flight, 1, 0f, 0f, 0f), Is.True);
            for (var index = 0; index < 8; index++)
            {
                _pool.Simulate(Step);
            }
        }

        [Test]
        public void PhaseAddsOneTargetToTheArmedProjectileNotItsTwin()
        {
            var aim = new Ray(new Vector3(0f, 160f, 0f), Vector3.forward);
            var ballistics = new ProjectileBallistics(WeaponId.Directive, 1, 0, 0.8f, 0f, 0f, 0f, 0f, 0f,
                payload: WeaponPayload.Phase, payloadStrength: 1f);
            Assert.That(_pool.TryLaunchVolley(aim, Vector3.up, Vector3.zero, 100f, 1f, 90f, 0.025f, 18f,
                Physics.DefaultRaycastLayers, false, false, ballistics, 1, 0f, 0.40f, 2.5f), Is.True);
            Assert.That(_pool.TryReadProjectile(0, out var primary, out _, out _, out _), Is.True);
            Assert.That(_pool.TryReadProjectile(1, out var twin, out _, out _, out _), Is.True);
            Assert.That(primary, Is.EqualTo(1));
            Assert.That(twin, Is.Zero);
        }

        private void Apply(WeaponPayload payload, float magnitude)
        {
            var surface = _first.Body.bounds;
            Effects.Contact(payload, magnitude, _first, _first.Body,
                surface.center + Vector3.right * surface.extents.x, Vector3.right, -Vector3.right, 25f);
        }

        private void TickLedger(int count)
        {
            for (var index = 0; index < count; index++) Effects.Simulate(Step);
        }

        private void TickDirector(int count, TemporalMode mode)
        {
            var keys = new TemporalSelection();
            if (mode != TemporalMode.Normal) keys.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, keys);
            for (var index = 0; index < count; index++) _director.Advance(TemporalTimeline.TickDuration, input);
        }
    }
}
#endif
