using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Overtime.Tests
{
    public sealed class LegendaryAcquisitionTests
    {
        private WeaponDefinition[] _defs;
        private RouteNode _node, _entry, _premium;
        private WeaponLootRoll _roll;

        [SetUp]
        public void Setup()
        {
            _roll = new WeaponLootRoll();
            _defs = AssetDatabase.FindAssets("t:WeaponDefinition")
                .Select(guid=>AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(def=>def!=null).GroupBy(def=>def.Id).Select(x=>x.First()).OrderBy(x=>x.Id).ToArray();
            Assert.That(_defs.Length,Is.EqualTo(10));
            var rooms = AssetDatabase.FindAssets("t:RoomDefinition", new[]{"Assets/Prefabs/Security Route/Rooms"})
                .Select(guid=>AssetDatabase.LoadAssetAtPath<RoomDefinition>(AssetDatabase.GUIDToAssetPath(guid))).Where(x=>x!=null).ToArray();
            var combat = rooms.First(x=>!x.IsQuiet && x.Category is not (RoomCategory.Entry or RoomCategory.Executor));
            var entry = rooms.First(x=>x.Category==RoomCategory.Entry);
            _node = new RouteNode(2072,12,combat,1,RoomReward.None,2);
            _entry = new RouteNode(2072,12,entry,1,RoomReward.None,2);
            _premium = new RouteNode(2072,12,combat,1,RoomReward.PremiumWeapon,2);
        }

        [TestCase((int)LegendaryAcquisition.FieldWeaponReward,35,135)]
        [TestCase((int)LegendaryAcquisition.VendingOffer,125,290)]
        public void ActualAcquisitionPromotesAtMostOneExistingChassisWithStableReceivers(int channel,int lower,int upper)
        {
            var source=(LegendaryAcquisition)channel;
            int signed = 0;
            for(int seed=0;seed<4096;seed++)
            {
                var untouched = _roll.Roll(seed,_node,_defs);
                var actual = _roll.RollAcquisition(seed,_node,_defs,source);
                var again = _roll.RollAcquisition(seed,_node,_defs,source);
                Assert.That(actual.Length,Is.EqualTo(untouched.Length));
                Assert.That(actual.Count(x=>x.Rarity==WeaponRarity.Legendary),Is.LessThanOrEqualTo(1));
                for(int i=0;i<actual.Length;i++)
                {
                    Assert.That(actual[i].Definition,Is.SameAs(untouched[i].Definition));
                    Assert.That(actual[i].InstanceId,Is.EqualTo(untouched[i].InstanceId));
                    Assert.That(actual[i].HasGlyph,Is.EqualTo(untouched[i].HasGlyph));
                    Assert.That(again[i].Signature,Is.EqualTo(actual[i].Signature));
                    Assert.That(again[i].Rarity,Is.EqualTo(actual[i].Rarity));
                    Assert.That(again[i].Optic,Is.EqualTo(actual[i].Optic));
                    Assert.That(again[i].Affixes,Is.EqualTo(actual[i].Affixes));
                    Assert.That(untouched[i].Signature,Is.EqualTo(WeaponSignature.None));

                    if(actual[i].Rarity==WeaponRarity.Legendary)
                    {
                        Assert.That(actual[i].Signature,Is.EqualTo(LegendaryArmory.SignatureOf(actual[i].Definition.Id)));
                        Assert.That(actual[i].Signature,Is.Not.EqualTo(WeaponSignature.None));
                        Assert.That(actual[i].Affixes.Count,Is.LessThanOrEqualTo(3));
                        signed++;
                    }
                    else
                    {
                        Assert.That(actual[i].Rarity,Is.EqualTo(untouched[i].Rarity));
                        Assert.That(actual[i].Affixes,Is.EqualTo(untouched[i].Affixes));
                    }
                }
            }
            if(LegendaryArmory.LootEnabled) Assert.That(signed,Is.InRange(lower,upper));
            else Assert.That(signed,Is.Zero);
        }

        [Test]
        public void FieldDoesNotLeakIntoEntrySyntheticOrPremiumRoutes()
        {
            var none = new RouteNode(2072,12,null,1,RoomReward.None,2);
            Assert.That(LegendaryArmory.Eligible(_entry,LegendaryAcquisition.FieldWeaponReward),Is.False);
            Assert.That(LegendaryArmory.Eligible(none,LegendaryAcquisition.FieldWeaponReward),Is.False);
            Assert.That(LegendaryArmory.Eligible(_premium,LegendaryAcquisition.FieldWeaponReward),Is.False);
            Assert.That(LegendaryArmory.Eligible(_node,(LegendaryAcquisition)255),Is.False);
            var lateOnly = _defs.Where(x=>x.Id is WeaponId.Overtime or WeaponId.SeveranceMkII).ToArray();
            var early = new RouteNode(2072,1,_node.Room,1,RoomReward.None,1);
            Assert.That(_roll.RollAcquisition(4,early,lateOnly,LegendaryAcquisition.FieldWeaponReward),Is.Empty);
            Assert.That(LegendaryArmory.RareRoomChancePercent,Is.GreaterThan(LegendaryArmory.VendorChancePercent));
            Assert.That(LegendaryArmory.VendorChancePercent,Is.GreaterThan(LegendaryArmory.FieldChancePercent));
        }
    }
}
