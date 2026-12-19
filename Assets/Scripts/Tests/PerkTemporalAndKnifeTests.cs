using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class PerkTemporalAndKnifeTests
    {
        private GameObject _host;
        private CombatHealth _health;
        private PlayerUpgradeEffects _effects;
        private RunUpgradeCatalog _catalog;
        private RunUpgradeState _build;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("Perk knife and switch test");
            _host.AddComponent<CapsuleCollider>();
            _health = _host.AddComponent<CombatHealth>();
            _health.Restore(30);
            _catalog = AssetDatabase.LoadAssetAtPath<RunUpgradeCatalog>("Assets/Settings/Run Upgrades.asset");
            _build = new RunUpgradeState();
            _effects = new PlayerUpgradeEffects(_build, _host.AddComponent<GravityMotor>(), _host.AddComponent<CombatWeapon>());
        }

        [TearDown]
        public void TearDown()
        {
            _effects.Unbind();
            Object.DestroyImmediate(_host);
        }

        [Test]
        public void PrimerAndSwapBuffOneConfirmedShotAndDoNotStackWithThemselves()
        {
            Grant(UpgradeId.KnifePrimer, 3);
            Grant(UpgradeId.SwapShot, 3);
            _effects.ConfirmMeleeContact(); // wave hit, not the blade
            Assert.That(_effects.ModifyShotDamage(100), Is.EqualTo(100));
            _effects.ConfirmDirectKnifeContact(284, _health);
            _effects.CompleteSwitch();
            _effects.CompleteSwitch();
            Assert.That(_effects.ModifyShotDamage(100, .5f), Is.EqualTo(220).Within(.0001));
            Assert.That(_effects.ModifyShotDamage(100, .5f), Is.EqualTo(220).Within(.0001), "Inspecting/failed shot is not a spend.");
            var beforeShot = _effects.State;
            _effects.ConfirmShot();
            Assert.That(_effects.ModifyShotDamage(100, .5f), Is.EqualTo(150).Within(.0001));
            _effects.Restore(beforeShot);
            Assert.That(_effects.ModifyShotDamage(100), Is.EqualTo(100), "Recall cannot duplicate a spent charge.");
            _effects.CompleteSwitch();
            Assert.That(_effects.ModifyShotDamage(100), Is.EqualTo(140).Within(.0001), "A new completed switch has no cooldown.");
        }

        [Test]
        public void KnifeSiphonPaysOnFirstHitNotKillAndCannotRepayAfterRewind()
        {
            Grant(UpgradeId.KnifeSiphon, 2);
            var prior = _effects.State;
            _effects.ConfirmDirectKnifeContact(284, _health);
            Assert.That(_health.Current, Is.EqualTo(46));
            _effects.Restore(prior);
            _health.Restore(30);
            _effects.ConfirmDirectKnifeContact(284, _health);
            Assert.That(_health.Current, Is.EqualTo(30));
            _effects.ConfirmDirectKnifeContact(384, _health);
            Assert.That(_health.Current, Is.EqualTo(46), "The same room-local spawn slot in another room is a separate target.");
            _effects.ConfirmDirectKnifeContact(0, _health);
            Assert.That(_health.Current, Is.EqualTo(46), "Practice/geometry IDs never heal.");
        }

        [Test]
        public void AcquiringKnifeSiphonDoesNotRequalifyAnAlreadyStabbedEnemy()
        {
            _effects.ConfirmDirectKnifeContact(284, _health);
            Assert.That(_health.Current, Is.EqualTo(30));
            Grant(UpgradeId.KnifeSiphon, 1);
            _effects.ConfirmDirectKnifeContact(284, _health);
            Assert.That(_health.Current, Is.EqualTo(30));
            _effects.ConfirmDirectKnifeContact(384, _health);
            Assert.That(_health.Current, Is.EqualTo(38));
        }

        [Test]
        public void BlastRanksReadActualCanonicalWeaponsAndHaveIncreasingRadius()
        {
            var blast = Resources.Load<PerkBlastTuning>("Perk Blast Tuning");
            Assert.That(blast, Is.Not.Null);
            var files = new[]
            {
                "Assets/Settings/Weapons/ARC-00 Directive.asset",
                "Assets/Settings/Weapons/ARC-02 Termination.asset",
                "Assets/Resources/ARC Armory/Severance MkII.asset"
            };
            var previous = 0f;
            for (var rank = 1; rank <= files.Length; rank++)
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(files[rank - 1]);
                Assert.That(blast.TryRead(rank, out var damage, out var radius), Is.True);
                Assert.That(damage, Is.EqualTo(weapon.Tuning.Damage * weapon.Tuning.Pellets));
                Assert.That(radius, Is.GreaterThan(previous));
                previous = radius;
            }
            Assert.That(blast.TryRead(4, out _, out _), Is.False);
        }

        [Test] public void ClosingArgumentAddsOnlyFifteenPercentOfBaseOnTheOnePrimedLastShot()
        {
            var weapon=_host.GetComponent<CombatWeapon>(); weapon.ResetState();
            var state=weapon.Capture(); state.Primary.Magazine=1; weapon.Restore(state);
            Grant(UpgradeId.KnifePrimer,1); Grant(UpgradeId.LastRound,1);
            _effects.ConfirmDirectKnifeContact(284,_health);
            var expected=100f*1.4f+weapon.Tuning(weapon.ActiveSlot).Damage*.15f;
            Assert.That(_effects.ModifyShotDamage(100f,.3f),Is.EqualTo(expected).Within(.0001f));
            Assert.That(_effects.ModifyShotDamage(100f),Is.EqualTo(110f).Within(.0001f));
            _effects.ConfirmShot();
            Assert.That(_effects.ModifyShotDamage(100f,.3f),Is.EqualTo(130f).Within(.0001f));
        }

        private void Grant(UpgradeId id, int ranks)
        {
            var definition = Array.Find(_catalog.Definitions, option => option.Id == id);
            Assert.That(definition, Is.Not.Null, id.ToString());
            for (var rank = 0; rank < ranks; rank++)
                Assert.That(_build.Acquire(definition), Is.True);
        }
    }
}
