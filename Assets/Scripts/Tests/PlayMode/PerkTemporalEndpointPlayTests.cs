#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class PerkTemporalEndpointPlayTests
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private RunProgression _progression;

        [UnitySetUp]
        public IEnumerator OpenScene()
        {
            yield return SceneManager.LoadSceneAsync("Security Sector", LoadSceneMode.Single);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _progression = route.Progression;
            _player.enabled = false;
            Assert.That(route.ConfirmSecondary(0), Is.True);
            Assert.That(route.ConfirmUpgrade(0), Is.True);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ActualRewindsDetonateAtResumePositionNotInputOrigin(int rawMode)
        {
            Grant(UpgradeId.RewindBlast);
            var callbacks = 0;
            var resume = default(Vector3);
            var mode = (TemporalMode)rawMode;
            _director.RewindEnded += (completed, position) =>
            {
                if (completed != mode) return;
                callbacks++;
                resume = position;
            };

            var initial = _player.transform.position;
            Tick(50, TemporalMode.Normal);
            var activate = initial + 1.15f * Vector3.right;
            _player.Motor.ResetAt(activate, _player.transform.rotation);
            Physics.SyncTransforms();
            Tick(2, TemporalMode.Normal);
            Tick(12, mode);
            Assert.That(_progression.Echo.Remaining, Is.Zero, "A travelling rewind does not detonate.");
            _director.Advance(0d, default);
            Assert.That(callbacks, Is.EqualTo(1));
            Assert.That(Vector3.Distance(_progression.Echo.Position, resume), Is.LessThan(.001f));
            Assert.That(_progression.Echo.Remaining, Is.GreaterThan(0));
            if (mode is TemporalMode.Reset or TemporalMode.Recall)
                Assert.That(Vector3.Distance(activate, resume), Is.GreaterThan(.7f));
            else
                Assert.That(Mathf.Abs(activate.x - resume.x), Is.LessThan(.05f), "Override rewinds only the world.");
            Tick(1, TemporalMode.Normal);
            Assert.That(callbacks, Is.EqualTo(1));
        }

        [Test]
        public void BulletTimeAndUnstartedRewindDoNotSpawnBlast()
        {
            Grant(UpgradeId.RewindBlast);
            Tick(8, TemporalMode.Reset);
            _director.Advance(0d, default);
            Assert.That(_progression.Echo.Remaining, Is.Zero);
            Tick(30, TemporalMode.Normal);
            Tick(12, TemporalMode.BulletTime);
            _director.Advance(0d, default);
            Assert.That(_progression.Echo.Remaining, Is.Zero);
        }

        [TestCase(1, .35f)]
        [TestCase(2, .50f)]
        [TestCase(3, .75f)]
        public void KnifeWaveIsActualPiercingProjectileWithTunedDamage(int ranks, float fraction)
        {
            for (var rank = 0; rank < ranks; rank++) Grant(UpgradeId.KnifeWave);
            var knife = _player.Combat.Knife;
            var directDamage = knife.Tuning.Damage * _progression.PlayerEffects.MeleeDamageMultiplier;
            var projectiles = _director.PlayerProjectiles;
            _progression.PlayerEffects.ResolveMelee(_player.AimRay, default, _director, directDamage);
            Assert.That(projectiles.ActiveCount, Is.EqualTo(1));
            Assert.That(projectiles.TryReadProjectile(0, out var penetrations, out _, out var damage, out _), Is.True);
            Assert.That(penetrations, Is.GreaterThan(3));
            Assert.That(damage, Is.EqualTo(directDamage * fraction).Within(.0001));
        }

        private void Grant(UpgradeId id)
        {
            if (_progression.Build.Level(id) >= 1 && id == UpgradeId.RewindBlast) return;
            var definition = Array.Find(_progression.DebugDefinitions, option => option.Id == id);
            Assert.That(definition, Is.Not.Null, id.ToString());
            Assert.That(_progression.DebugGrant(definition), Is.True, id.ToString());
        }

        private void Tick(int count, TemporalMode mode)
        {
            var keys = new TemporalSelection();
            keys.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, keys);
            for (var tick = 0; tick < count; tick++)
                _director.Advance(TemporalTimeline.TickDuration, input);
        }
    }
}
#endif
