using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Overtime.Tests
{
    public sealed class LegendaryArmoryTests
    {
        private WeaponDefinition[] _defs;
        private WeaponLootRoll _roll;
        private RouteNode _armory,_approach;
        [SetUp] public void Setup()
        {
            _defs = AssetDatabase.FindAssets("t:WeaponDefinition")
                .Select(guid=>AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(def=>def!=null).GroupBy(def=>def.Id).Select(x=>x.First()).ToArray();
            _roll=new WeaponLootRoll();
            _armory=new RouteNode(2002,12,null,1,RoomReward.PremiumWeapon,2);
            _approach=new RouteNode(2003,17,null,1,RoomReward.None,2){ApproachReward=RoomReward.PremiumWeapon};
        }

        [Test] public void EveryApprovedSignatureAndNoOthersBindOnlyToItsActualLegendaryReceiver()
        {
            var allowed = new Dictionary<WeaponId,WeaponSignature>
            {
                [WeaponId.Termination]=WeaponSignature.Backdraft, [WeaponId.Deadline]=WeaponSignature.HeldOrder,
                [WeaponId.Micromanagement]=WeaponSignature.FloorManager, [WeaponId.Restructuring]=WeaponSignature.RemoteApproval,
                [WeaponId.ChainOfCommand]=WeaponSignature.ChainOfCustody, [WeaponId.Severance]=WeaponSignature.CutTheCorner,
                [WeaponId.SeveranceMkII]=WeaponSignature.Warrant,
                [WeaponId.Directive]=WeaponSignature.UnlimitedAccess,[WeaponId.Compliance]=WeaponSignature.CompoundInterest,
                [WeaponId.Overtime]=WeaponSignature.Carryover
            };
            foreach(var pair in allowed)
            {
                var definition=_defs.Single(d=>d.Id==pair.Key);
                var actual=_roll.Create(new Random(5),113,definition,WeaponRarity.Legendary);
                Assert.That(actual.Rarity,Is.EqualTo(WeaponRarity.Legendary));
                Assert.That(actual.Signature,Is.EqualTo(pair.Value));
                Assert.That(actual.Affixes.Count,Is.LessThanOrEqualTo((int)WeaponRarity.Epic));
                Assert.That(LegendaryArmory.Name(actual.Signature),Is.Not.Empty);
                Assert.That(LegendaryArmory.Detail(actual.Signature),Is.Not.Empty);
                Assert.That(_roll.Create(new Random(5),113,definition,WeaponRarity.Epic).Signature,Is.EqualTo(WeaponSignature.None));
            }
            // The context-specific PhaseRail is not a WeaponId armory receiver.
            Assert.That((Enum.GetValues(typeof(WeaponId))).Length,Is.EqualTo(10));
            Assert.That(Enum.GetNames(typeof(WeaponId)).Contains("PhaseRail"),Is.False);
            Assert.That(LegendaryArmory.SignatureOf((WeaponId)99),Is.EqualTo(WeaponSignature.None));
        }

        [Test] public void RareRoomsRollActualLegendariesButApproachesLegacyAndUnavailableModelsNeverDo()
        {
            int rare=0,legendary=0,legacyEpic=0;
            var found=new HashSet<WeaponSignature>();
            var lateOnly=_defs.Where(x=>x.Id is WeaponId.Overtime or WeaponId.SeveranceMkII).ToArray();
            var tooEarly=new RouteNode(2004,1,null,0,RoomReward.PremiumWeapon,1);
            for(int seed=0;seed<4096;seed++)
            {
                var gun=_roll.RollPremium(seed,_armory,_defs,false);
                var mirror=_roll.RollPremium(seed,_armory,_defs,false);
                Assert.That(gun.Definition,Is.SameAs(mirror.Definition));
                Assert.That(gun.Rarity,Is.EqualTo(mirror.Rarity));
                Assert.That(gun.Signature,Is.EqualTo(mirror.Signature));
                Assert.That(gun.InstanceId,Is.EqualTo(mirror.InstanceId));
                if(gun.Rarity==WeaponRarity.Legendary)
                {
                    Assert.That(gun.Signature,Is.Not.EqualTo(WeaponSignature.None));
                    legendary++;found.Add(gun.Signature);
                }
                else if(gun.Rarity==WeaponRarity.Rare)rare++;
                else Assert.Fail("Premium room yielded an ordinary rarity.");
                Assert.That(_roll.RollPremium(seed,_approach,_defs,true).Rarity,Is.Not.EqualTo(WeaponRarity.Legendary));
                Assert.That(_roll.RollPremium(seed,tooEarly,lateOnly,false),Is.Null,"Legendary must obey each chassis minimum depth.");
                var legacy=_roll.Roll(seed,_armory,_defs);
                Assert.That(legacy.All(x=>x.Rarity!=WeaponRarity.Legendary && x.Signature==WeaponSignature.None),Is.True);
                legacyEpic+=legacy.Count(x=>x.Rarity==WeaponRarity.Epic);
            }
            Assert.That(rare,Is.EqualTo(4096-legendary));
            Assert.That(legacyEpic,Is.Positive,"Original Epic drops still exist and are not relabeled.");
            if(LegendaryArmory.LootEnabled)
            {
                Assert.That(found.Count,Is.EqualTo(10));
                Assert.That(legendary,Is.InRange(500,990));
            }
            else
            {
                Assert.That(found,Is.Empty);
                Assert.That(legendary,Is.Zero,"A metadata-only build cannot award a fake legendary.");
            }
        }

        [Test] public void FloorManagerCanRollSplitterWithoutChangingTheOrdinaryModifier()
        {
            var definition=_defs.Single(x=>x.Id==WeaponId.Micromanagement);
            Assert.That(_roll.Compatible(definition,WeaponModifier.Splitter),Is.True);
            var mask=1<<(int)WeaponModifier.Splitter;
            var gun=_roll.CreateSpecified(new Random(8),19,definition,WeaponRarity.Legendary,mask);
            Assert.That(gun.Signature,Is.EqualTo(WeaponSignature.FloorManager));
            Assert.That(gun.Modifier(WeaponModifier.Splitter),Is.GreaterThan(0f));
            var ordinary=_roll.CreateSpecified(new Random(8),19,definition,WeaponRarity.Epic,mask);

            Assert.That(ordinary.Signature,Is.EqualTo(WeaponSignature.None));
            Assert.That(ordinary.Modifier(WeaponModifier.Splitter),Is.EqualTo(gun.Modifier(WeaponModifier.Splitter)));
        }
    }
}
