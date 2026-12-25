using NUnit.Framework;

namespace Overtime.Tests
{
    public sealed class VendingPanelPolicyTests
    {
        private static VendingShopRow Example(bool sold=false,string unavailable="") =>
            new(VendingSku.Health,"Health orb","Restores health","Supply",40,sold,unavailable);

        [Test] public void AnUnpaidEmptyOrUnavailablePositionCannotMasqueradeAsAffordable()
        {
            Assert.That(VendingShopHud.Reason(Example(),40),Is.Empty);
            Assert.That(VendingShopHud.Reason(Example(),39),Is.EqualTo("NEED 1 MORE COIN"));
            Assert.That(VendingShopHud.Reason(Example(unavailable:"MAINTENANCE"),20),Is.EqualTo("MAINTENANCE"));
            Assert.That(VendingShopHud.Reason(Example(sold:true),20),Is.EqualTo("SOLD OUT"));
        }
        [Test] public void CoinReceiptUsesActualWholeDeltaAndNeverFiresOnDebitRefundOrPaidKey()
        {
            var def=new RunUpgradeDefinition();
            var f=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            typeof(RunUpgradeDefinition).GetField("_id",f).SetValue(def,UpgradeId.CoinValue);
            typeof(RunUpgradeDefinition).GetField("_rankValues",f).SetValue(def,new[]{.3f,.5f,.7f});
            typeof(RunUpgradeDefinition).GetField("_maxLevel",f).SetValue(def,3);
            var build=new RunUpgradeState();
            var gains=new System.Collections.Generic.List<int>();
            build.CoinCollected+=gains.Add;
            var expected=new[]{10,13,15,17};
            int total=0;
            for(int i=0;i<expected.Length;i++)
            {
                if(i>0)Assert.True(build.Acquire(def));
                long key=100+i;
                Assert.True(build.CreditCoinOnce(key,10));total+=expected[i];
                Assert.False(build.CreditCoinOnce(key,10));
                Assert.That(build.Coins,Is.EqualTo(total));
            }
            Assert.True(build.TryPurchase(444,40,()=>true));
            Assert.False(build.TryPurchase(445,1,()=>false));
            Assert.That(build.Coins,Is.EqualTo(15));
            Assert.That(gains,Is.EqualTo(expected));
        }
    }
}
