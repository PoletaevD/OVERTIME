using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class LegendaryVendingQuoteTests
    {
        [Test]
        public void ActualOfferAndReceiptRetainOnePricedWeaponAndTheExistingDenominations()
        {
            var prices = Resources.Load<VendingPriceTable>(VendingPriceTable.ResourcePath);
            Assert.That(prices,Is.Not.Null);
            var gun = AssetDatabase.FindAssets("t:WeaponDefinition")
                .Select(guid=>AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .First(x=>x!=null && x.Id==WeaponId.Directive);
            var roll = new WeaponLootRoll();
            var rarities = new[]{WeaponRarity.Common,WeaponRarity.Uncommon,WeaponRarity.Rare,WeaponRarity.Epic,WeaponRarity.Legendary};
            var expected = new[]{80,100,140,190,240};
            for(int i=0;i<rarities.Length;i++)
            {
                var quoted = roll.Create(new System.Random(271+i),-1500-i,gun,rarities[i]);
                var shelf = VendingShop.QuoteWeapon(quoted,prices);
                var receipt = shelf.Status(true,"Sold");
                Assert.That(shelf.Rarity,Is.EqualTo(quoted.Rarity.ToString()));
                Assert.That(shelf.Price,Is.EqualTo(expected[i]));
                Assert.That(shelf.Weapon,Is.SameAs(quoted));
                Assert.That(receipt.Weapon,Is.SameAs(quoted));
                Assert.That(receipt.Price,Is.EqualTo(shelf.Price));
                Assert.That(receipt.Rarity,Is.EqualTo(shelf.Rarity));
            }
            Assert.That(prices.RevivePrice,Is.GreaterThan(prices.WeaponPrice(WeaponRarity.Legendary)));
        }
    }
}
