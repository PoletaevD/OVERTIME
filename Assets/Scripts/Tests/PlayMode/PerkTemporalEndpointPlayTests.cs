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

        [Test]
        public void ExecutiveCoverRestartsOnDamageAndReplaysTimedRecharge()
        {
            var combat = _player.Combat;
            foreach (var cap in new[] { 10, 15, 25 })
            {
                Grant(UpgradeId.RechargeShield);
                Assert.That(combat.ShieldMaximum, Is.EqualTo(cap));
                Assert.That(combat.ShieldCurrent, Is.EqualTo(cap));
            }

            var hp = combat.Health.Current;
            Assert.That(_director.DamagePlayer(25), Is.True);
            Assert.That(combat.Health.Current, Is.EqualTo(hp));
            Tick(720, TemporalMode.Normal);
            Assert.That(combat.ShieldCurrent, Is.Zero);
            Assert.That(_director.DamagePlayer(2), Is.True);
            Assert.That(combat.Health.Current, Is.EqualTo(hp - 2));

            Tick(1199, TemporalMode.Normal);
            Assert.That(combat.ShieldRechargePending, Is.True);
            Assert.That(combat.ShieldCurrent, Is.Zero);
            Assert.That(_director.DamagePlayer(0), Is.False);
            Tick(265, TemporalMode.Normal);
            Assert.That(combat.ShieldRechargePending, Is.False);
            var recharged = combat.Capture();
            Assert.That(recharged.Shield, Is.EqualTo(3));
            Assert.That(recharged.ShieldFraction, Is.EqualTo(.3f).Within(.005f));

            var at = _director.PlayerTimeline.Cursor;
            Tick(10, TemporalMode.Recall);
            var replayTicks = (int)(at - _director.PlayerTimeline.Cursor);
            Assert.That(replayTicks, Is.Positive);
            Assert.That(combat.Capture().ShieldFraction, Is.Not.EqualTo(recharged.ShieldFraction));
            _director.Advance(0d, default);
            Tick(replayTicks, TemporalMode.Normal);
            Assert.That(combat.ShieldCurrent, Is.EqualTo(recharged.Shield));
            Assert.That(combat.Capture().ShieldFraction, Is.EqualTo(recharged.ShieldFraction).Within(.0001f));
        }

        [TestCase(1, 30)]
        [TestCase(2, 40)]
        [TestCase(3, 50)]
        public void KnifeShieldAddsFivePerUniqueKillWithRankCapAndNoRegeneration(int rank, int cap)
        {
            for (var i = 0; i < rank; i++) Grant(UpgradeId.KnifeShield);
            var combat = _player.Combat;
            Assert.That(combat.ShieldMaximum, Is.EqualTo(cap));
            Assert.That(combat.ShieldCurrent, Is.Zero);
            Assert.That(combat.GrantKnifeKillShield(701), Is.True);
            Assert.That(combat.ShieldCurrent, Is.EqualTo(5));
            Assert.That(combat.GrantKnifeKillShield(701), Is.False);
            for (var id = 702; id <= 719; id++) combat.GrantKnifeKillShield(id);
            Assert.That(combat.ShieldCurrent, Is.EqualTo(cap));
            var hp = combat.Health.Current;
            Assert.That(combat.TakeDamage(11), Is.True);
            Assert.That(combat.ShieldCurrent, Is.EqualTo(cap - 11));
            Assert.That(combat.Health.Current, Is.EqualTo(hp));
            combat.SimulateShield(20f);
            Assert.That(combat.ShieldCurrent, Is.EqualTo(cap - 11));
            Assert.That(combat.GrantKnifeKillShield(719), Is.False, "A world-only rewind cannot farm repeated kills.");
            Assert.That(combat.GrantKnifeKillShield(720), Is.True);
            Assert.That(combat.ShieldCurrent, Is.EqualTo(cap - 6));
        }

        [Test]
        public void OnlyALethalDirectKnifeHitCanCreditKnifeShield()
        {
            Grant(UpgradeId.KnifeShield);
            // The common fixture selects the loadout but stays at the entrance.
            // Enter the authored trigger through normal encounter advance; do not
            // force actor readiness, dispense a credit, or silently skip the gate.
            var route = Object.FindAnyObjectByType<SectorRoute>();
            Assert.That(route, Is.Not.Null);
            var room = route.Current;
            var center = room.CombatZone.bounds.center;
            _player.PlaceAt(center, Quaternion.identity);
            Physics.SyncTransforms();
            var capsule = _player.Capsule;
            Assert.That(room.CombatZone.bounds.Contains(capsule.transform.TransformPoint(capsule.center)), Is.True);
            _director.Advance(0d, default);
            Assert.That(room.State, Is.EqualTo(EncounterState.Active));
            Assert.That(_director.CanDamageWorld, Is.True);

            var creditedAny = false;
            foreach (var target in _director.CurrentEnemies)
            {
                if (!target.EncounterReady || !target.Health.Alive) continue;
                var nonlethal = _director.DamageTarget(target, target.Body, 1f, out _, true, directKnife:true);
                Assert.That(nonlethal.Amount, Is.GreaterThan(0f), "Live direct-knife control must actually confirm damage.");
                Assert.That(nonlethal.Killed, Is.False);
                Assert.That(_player.Combat.ShieldCurrent, Is.Zero);
                var hp = target.Health.PreciseCurrent;
                Assert.That(_director.DamageTarget(target, target.Body, 100000f, out _, true).Killed, Is.True,
                    "A knife-wave-like melee projectile carries no directKnife attribution.");
                Assert.That(_player.Combat.ShieldCurrent, Is.Zero);
                target.Health.RestorePrecise(hp);
                Assert.That(_director.DamageTarget(target, target.Body, 100000f, out _, true, directKnife:true).Killed, Is.True);
                Assert.That(_player.Combat.ShieldCurrent, Is.EqualTo(5));
                creditedAny = true;
                break;
            }
            Assert.That(creditedAny, Is.True);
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
