using System;
using UnityEditor;
using NUnit.Framework;
namespace Overtime.Tests
{
    public sealed class VendingWalletBoundaryTests
    {
        private RunUpgradeCatalog Catalog => AssetDatabase.LoadAssetAtPath<RunUpgradeCatalog>("Assets/Settings/Run Upgrades.asset");
        [Test] public void InsufficientFundsFailureAndReentrantPurchaseNeverDebitTwice()
        {
            var b=new RunUpgradeState(Catalog);int deliveries=0;
            Assert.That(b.TryPurchase(41,2,()=>{deliveries++;return true;}),Is.False);
            Assert.That(deliveries,Is.Zero);
            b.CreditCoinOnce(4001,10);
            Assert.That(b.TryPurchase(41,2,()=>false),Is.False);
            Assert.That(b.Coins,Is.EqualTo(10));
            Assert.That(b.TryPurchase(41,2,()=>{
                Assert.That(b.TryPurchase(41,2,()=>true),Is.False);
                Assert.That(b.TryPurchase(42,1,()=>true),Is.False);
                deliveries++;return true;
            }),Is.True);
            Assert.That(b.TryPurchase(41,2,()=>{deliveries++;return true;}),Is.False);
            Assert.That(deliveries,Is.EqualTo(1));Assert.That(b.Coins,Is.EqualTo(8));
            Assert.That(b.TryPurchase(41,0,()=>true),Is.False);
        }
        [Test] public void LegendaryAndOneMorePurchaseCanBeHeldTogetherConsumedOnceEachAndPurchasedAgainLater()
        {
            var c=Catalog;var b=new RunUpgradeState(c);
            Assert.That(b.Acquire(c.Lookup(UpgradeId.LastResort)),Is.True);
            Assert.That(b.ReviveCharges,Is.EqualTo(1));b.CreditCoinOnce(1,10);
            Assert.That(b.TryPurchase(7,3,b.TryAddPurchasedRevive),Is.True);
            Assert.That(b.ReviveCharges,Is.EqualTo(2));Assert.That(b.Coins,Is.EqualTo(7));
            Assert.That(b.TryPurchase(8,3,b.TryAddPurchasedRevive),Is.False);
            Assert.That(b.Coins,Is.EqualTo(7));
            Assert.That(b.TrySpendRevive(),Is.True);Assert.That(b.TrySpendRevive(),Is.True);
            Assert.That(b.TrySpendRevive(),Is.False);
            Assert.That(b.TryPurchase(7,3,b.TryAddPurchasedRevive),Is.False);
            Assert.That(b.TryPurchase(8,3,b.TryAddPurchasedRevive),Is.True);
            Assert.That(b.ReviveCharges,Is.EqualTo(1));Assert.That(b.Coins,Is.EqualTo(4));
            var other=new RunUpgradeState(c);
            Assert.That(other.TryAddPurchasedRevive(),Is.True);Assert.That(other.TryAddPurchasedRevive(),Is.True);
            Assert.That(other.CanAcquire(c.Lookup(UpgradeId.LastResort)),Is.False);
            Assert.That(other.TrySpendRevive(),Is.True);
            Assert.That(other.CanAcquire(c.Lookup(UpgradeId.LastResort)),Is.True);
        }
    }
}
