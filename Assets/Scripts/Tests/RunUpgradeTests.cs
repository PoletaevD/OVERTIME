using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class RunUpgradeTests
    {
        private RunUpgradeCatalog _catalog;
        private RunUpgradeState _build;

        [SetUp]
        public void SetUp()
        {
            _catalog = AssetDatabase.LoadAssetAtPath<RunUpgradeCatalog>("Assets/Settings/Run Upgrades.asset");
            Assert.That(_catalog, Is.Not.Null);
            _build = new RunUpgradeState();
        }

        [Test]
        public void CatalogHasStableUniqueDefinitionsAndRealSprites()
        {
            var ids = new HashSet<UpgradeId>();
            var icons = new HashSet<Sprite>();
            Assert.That(_catalog.Definitions.Length, Is.EqualTo(29));
            foreach (var definition in _catalog.Definitions)
            {
                Assert.That(ids.Add(definition.Id), Is.True);
                Assert.That(definition.Icon, Is.Not.Null, definition.Title);
                Assert.That(icons.Add(definition.Icon), Is.True);
                Assert.That(definition.Numbers, Is.Not.Empty);
                Assert.That(definition.Description, Is.Not.Empty);
            }
        }

        [Test]
        public void BackChannelIsOfferedAndHasThreeNonStackingMultiplicativeRanks()
        {
            var def = _catalog.Lookup(UpgradeId.RearOffice);
            Assert.That(def, Is.Not.Null);
            Assert.That(def.Title, Is.EqualTo("BACK CHANNEL"));
            Assert.That(def.Icon, Is.Not.Null);
            Assert.That(def.Rarity, Is.EqualTo(UpgradeRarity.Rare));
            Assert.That(RunUpgradeState.Offered(def.Id), Is.True);
            Assert.That(_build.Bonus(def.Id), Is.Zero);
            foreach (var rank in new[] {.25f, .5f, .75f})
            {
                Assert.That(_build.Acquire(def), Is.True);
                Assert.That(_build.Bonus(def.Id), Is.EqualTo(rank));
            }
            Assert.That(_build.Acquire(def), Is.False);
        }

        [TestCase(0f, true)]
        [TestCase(35f, true)]
        [TestCase(55f, false)]
        [TestCase(90f, false)]
        [TestCase(180f, false)]
        public void BackChannelUsesImpactTravelAndTheCurrentSupportFrame(float yaw, bool expected)
        {
            var body = Quaternion.Euler(0f, 27f, 90f); // also covers enemies supported by a wall
            var forward = body * Vector3.forward;
            var up = body * Vector3.up;
            var shot = Quaternion.AngleAxis(yaw, up) * forward;
            Assert.That(SecurityEnemy.IsRearImpactDirection(shot, forward, up), Is.EqualTo(expected));
            Assert.That(SecurityEnemy.IsRearImpactDirection(up + forward * .04f, forward, up), Is.False);
        }

        [Test]
        public void OffersAreUniqueStableUntilConfirmedAndPaidOnce()
        {
            var selection = new UpgradeSelection(_catalog, _build, 2468);
            Assert.That(selection.Open(0), Is.True);
            Assert.That(selection.Count, Is.EqualTo(3));
            var cards = new[] { selection.Offer(0), selection.Offer(1), selection.Offer(2) };
            Assert.That(new HashSet<RunUpgradeDefinition>(cards), Has.Count.EqualTo(3));

            Assert.That(selection.Open(0), Is.False);
            Assert.That(selection.Open(12), Is.False);
            for (var index = 0; index < cards.Length; index++)
            {
                Assert.That(selection.Offer(index), Is.SameAs(cards[index]));
            }

            Assert.That(selection.Confirm(-1, out _), Is.False);
            Assert.That(selection.Confirm(1, out var acquired), Is.True);
            Assert.That(acquired, Is.SameAs(cards[1]));
            Assert.That(_build.Level(acquired.Id), Is.EqualTo(1));
            Assert.That(selection.Confirm(1, out _), Is.False);
            Assert.That(selection.Open(0), Is.False);
            Assert.That(_build.Revision, Is.EqualTo(1));
        }

        [Test]
        public void SeedAndChoiceSequenceReproduceTheOffers()
        {
            var first = new UpgradeSelection(_catalog, _build, 11);
            var second = new UpgradeSelection(_catalog, new RunUpgradeState(), 11);
            for (var reward = 0; reward < 10; reward++)
            {
                Assert.That(first.Open(reward), Is.True);
                Assert.That(second.Open(reward), Is.True);
                Assert.That(first.Count, Is.EqualTo(second.Count));
                for (var index = 0; index < first.Count; index++)
                {
                    Assert.That(second.Offer(index), Is.SameAs(first.Offer(index)));
                }

                var pick = reward % first.Count;
                Assert.That(first.Confirm(pick, out _), Is.True);
                Assert.That(second.Confirm(pick, out _), Is.True);
            }
        }

        [Test]
        public void MaxLevelOffersAreFilteredAndASmallPoolStillWorks()
        {
            foreach (var definition in _catalog.Definitions)
            {
                if (definition.Id is UpgradeId.MagazineSize or UpgradeId.FastReload)
                {
                    continue;
                }

                for (var level = 0; level < definition.MaxLevel; level++)
                {
                    Assert.That(_build.Acquire(definition), Is.True);
                }
            }

            var selection = new UpgradeSelection(_catalog, _build, 7);
            Assert.That(selection.Open(1), Is.True);
            Assert.That(selection.Count, Is.EqualTo(2));
            CollectionAssert.AreEquivalent(new[] { UpgradeId.MagazineSize, UpgradeId.FastReload }, new[] { selection.Offer(0).Id, selection.Offer(1).Id });
        }

        [Test]
        public void SynergyBoostsOncePerCategoryAndChangesTheDistribution()
        {
            var weighted = new RunUpgradeState();
            weighted.Acquire(_catalog.Lookup(UpgradeId.EnergyCapacity));
            var selection = new UpgradeSelection(_catalog, weighted, 11);
            Assert.That(selection.CategoryWeight(UpgradeCategory.Energy), Is.EqualTo(1.35f).Within(0.0001f));
            Assert.That(selection.CategoryWeight(UpgradeCategory.Reset), Is.EqualTo(1f));

            var control = new RunUpgradeState();
            var recall = _catalog.Lookup(UpgradeId.EnergyCapacity);
            var recallOffers = 0;
            var controlOffers = 0;
            var controlCatalog = Object.Instantiate(_catalog);
            var data = new SerializedObject(controlCatalog);
            var multiplier = data.FindProperty("_synergyWeight");
            try
            {
                multiplier.floatValue = 1f;
                data.ApplyModifiedPropertiesWithoutUndo();
                control.Acquire(recall);
                for (var seed = 0; seed < 500; seed++)
                {
                    recallOffers += FirstIsEnergy(_catalog, weighted, seed) ? 1 : 0;
                    controlOffers += FirstIsEnergy(controlCatalog, control, seed) ? 1 : 0;
                }
            }
            finally
            {
                Object.DestroyImmediate(controlCatalog);
            }

            Assert.That(recallOffers, Is.GreaterThan(controlOffers));
            weighted.Acquire(_catalog.Lookup(UpgradeId.EnergyEfficiency));
            Assert.That(selection.CategoryWeight(UpgradeCategory.Energy), Is.EqualTo(1.35f).Within(0.0001f));
        }

        [Test]
        public void WeaponModifiersUseBaseValuesAndReloadTransfersExistingReserve()
        {
            var host = new GameObject("Weapon stats test");
            try
            {
                var weapon = host.AddComponent<CombatWeapon>();
                weapon.BindUpgrades(_build, null);
                weapon.ResetState();
                Assert.That(weapon.Magazine, Is.EqualTo(30));
                Assert.That(weapon.EffectiveDamage, Is.EqualTo(12));
                Assert.That(weapon.ReloadSeconds, Is.EqualTo(1.5f));
                Assert.That(weapon.ProjectileSpeed(TemporalMode.BulletTime), Is.EqualTo(45f));
                Assert.That(weapon.RoundsPerMinute(TemporalMode.BulletTime), Is.EqualTo(600f));

                Grant(UpgradeId.GeneralDamage, 3);
                Grant(UpgradeId.MagazineSize, 2);
                Grant(UpgradeId.FastReload, 3);
                Assert.That(weapon.EffectiveDamage, Is.EqualTo(17));
                Assert.That(weapon.MagazineCapacity, Is.EqualTo(50));
                Assert.That(weapon.ReloadSeconds, Is.EqualTo(1f));
                Assert.That(weapon.Magazine, Is.EqualTo(30));
                Assert.That(weapon.Reserve, Is.EqualTo(180));

                weapon.Simulate(0d, false, true, true, default, default, null);
                weapon.Simulate(0.5d, false, false, true, default, default, null);
                Assert.That(weapon.ReloadProgress, Is.EqualTo(0.5f).Within(0.001f));
                Assert.That(weapon.Magazine, Is.EqualTo(30));
                weapon.Simulate(0.5d, false, false, true, default, default, null);
                Assert.That(weapon.IsReloading, Is.False);
                Assert.That(weapon.Magazine, Is.EqualTo(50));
                Assert.That(weapon.Reserve, Is.EqualTo(160));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private bool FirstIsEnergy(RunUpgradeCatalog catalog, RunUpgradeState build, int seed)
        {
            var selection = new UpgradeSelection(catalog, build, seed);
            selection.Open(0);
            return selection.Offer(0).Category == UpgradeCategory.Energy;
        }

        private void Grant(UpgradeId id, int levels)
        {
            for (var level = 0; level < levels; level++)
            {
                Assert.That(_build.Acquire(_catalog.Lookup(id)), Is.True);
            }
        }
    }
}
