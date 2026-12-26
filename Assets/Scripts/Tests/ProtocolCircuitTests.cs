using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class ProtocolCircuitTests
    {
        private RunUpgradeCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _catalog = AssetDatabase.LoadAssetAtPath<RunUpgradeCatalog>("Assets/Settings/Run Upgrades.asset");
        }

        [Test]
        public void OnlyRealBonusPerksAreGrantedOnceAndNeverEnterTheDrawPool()
        {
            var names=new HashSet<string>();
            Assert.That(_catalog.Definitions.Length,Is.EqualTo(29));
            int bonuses=0;
            foreach(var link in ProtocolCircuits.Links)
            {
                var build=new RunUpgradeState(_catalog);
                int grants=0; build.BonusPerkGranted+=bonus=>{ Assert.That(bonus,Is.SameAs(link)); grants++; };
                Assert.That(names.Add(link.Id),Is.True);
                Assert.That(link.A,Is.Not.EqualTo(link.B));
                Assert.That(link.Effect,Is.Not.Empty);
                if (link.HasBonus) bonuses++;
                Assert.That(build.WouldComplete(link.B,link),Is.False);
                Assert.That(build.Acquire(_catalog.Lookup(link.A)),Is.True);
                Assert.That(build.Connects(link.A),Is.False);
                Assert.That(build.WouldComplete(link.B,link),Is.True);
                Assert.That(build.Acquire(_catalog.Lookup(link.B)),Is.True);
                Assert.That(build.LinkActive(link),Is.True);
                Assert.That(build.BonusPerks.Count,Is.EqualTo(1));
                Assert.That(build.BonusPerks[0],Is.SameAs(link));
                Assert.That(grants,Is.EqualTo(1));
                build.Acquire(_catalog.Lookup(link.A)); build.Acquire(_catalog.Lookup(link.B));
                Assert.That(grants,Is.EqualTo(1),"Ranks never regrant a bonus");
                Assert.That(link.Icon,Is.Not.Null,link.Id);
                Assert.That(build.Powered(link.Circuit),Is.True);
                Assert.That(build.WouldComplete(link.B,link),Is.False);
            }
            Assert.That(names.Count,Is.EqualTo(8));
            Assert.That(bonuses,Is.EqualTo(8));
        }

        [Test]
        public void FourRoomDraftsOfferDifferentRoutesAndAnActiveMovementOrTimeChoice()
        {
            var circuits = new HashSet<Circuit>();
            var categories = new HashSet<UpgradeCategory>();
            var seen = new HashSet<UpgradeId>();
            for (var seed = 0; seed < 256; seed++)
            {
                var selection = new UpgradeSelection(_catalog, new RunUpgradeState(), seed);
                for (var room = 0; room < 4; room++)
                {
                    circuits.Clear();
                    categories.Clear();
                    var signature = false;
                    Assert.That(selection.Open(room, room == 2), Is.True);
                    Assert.That(selection.Priority, Is.EqualTo(room == 2));
                    Assert.That(selection.Count, Is.EqualTo(3));
                    for (var slot = 0; slot < selection.Count; slot++)
                    {
                        var card = selection.Offer(slot);
                        seen.Add(card.Id);
                        circuits.Add(ProtocolCircuits.Socket(card.Id).circuit);
                        categories.Add(card.Category);
                        signature |= card.Category is UpgradeCategory.Reset or UpgradeCategory.Recall or UpgradeCategory.Override or UpgradeCategory.BulletTime or UpgradeCategory.Gravity;
                    }

                    // Single perks without a link are complete choices in their own right.
                    Assert.That(circuits.Count, Is.GreaterThanOrEqualTo(1));
                    Assert.That(categories.Count, Is.EqualTo(3));
                    Assert.That(signature, Is.True);
                    Assert.That(selection.Confirm((room + seed) % 3, out _), Is.True);
                }
            }

            Assert.That(seen.Count, Is.EqualTo(_catalog.Definitions.Length));
            Assert.That(seen, Does.Contain(UpgradeId.FastSwitch));
        }

        [Test]
        public void RetiredCircuitsCannotAccidentallyReactivateThroughNewSerialization()
        {
            var build=new RunUpgradeState(_catalog);
            foreach(var def in _catalog.Definitions) build.Acquire(def);
            foreach(var old in new[]{Circuit.Reprint,Circuit.Cloak,Circuit.Aftercut,Circuit.Orbit,Circuit.Parallax,Circuit.Reserve})
                Assert.That(build.Powered(old),Is.False,old.ToString());
            for(int i=0;i<40;i++)
            {
                Assert.That(_catalog.Lookup((UpgradeId)i),Is.Null);
                Assert.That(build.Bonus((UpgradeId)i),Is.Zero);
                Assert.That(build.Level((UpgradeId)i),Is.Zero);
            }
        }
    }
}
