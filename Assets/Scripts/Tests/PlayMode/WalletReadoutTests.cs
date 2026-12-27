using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Overtime.Tests
{
    public sealed class WalletReadoutTests
    {
        [UnityTest] public IEnumerator ActualCreditUpdatesBalanceOnceAndSpendingDoesNotPretendToBePickup()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B");yield return null;yield return null;
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            var run=Object.FindAnyObjectByType<RunProgression>();var wallet=run.Build;
            var player=director.ControlledPlayer;var view=player.WeaponView.GetComponentInParent<Camera>();
            var readout=view.transform.Find("Visor glass/Peripheral/Wallet");
            Assert.That(readout,Is.Not.Null);
            var balance=readout.Find("Credits").GetComponent<TMP_Text>();
            var receipt=readout.Find("Received").GetComponent<TMP_Text>();
            var icon=readout.Find("Credit glyph").GetComponent<Image>();
            Assert.That(icon.sprite,Is.Not.Null,"The approved coin sprite must be in Resources, not a missing-texture mock.");
            int before=wallet.Coins;
            Assert.True(wallet.CreditCoinOnce(0x56B1ED02L,10));
            yield return null;
            Assert.That(balance.text,Is.EqualTo(wallet.Coins.ToString()));
            Assert.True(receipt.enabled);Assert.That(receipt.text,Is.EqualTo("+"+(wallet.Coins-before)));
            Assert.False(wallet.CreditCoinOnce(0x56B1ED02L,10),"Paid credit should not award again.");
            yield return new WaitForSecondsRealtime(1.35f);
            Assert.False(receipt.enabled);
            Assert.True(wallet.TryPurchase(0x12308L,2,()=>true));
            yield return null;
            Assert.That(balance.text,Is.EqualTo(wallet.Coins.ToString()));
            Assert.False(receipt.enabled,"A debit must not display a positive pickup.");
            int after=wallet.Coins;
            Assert.False(wallet.TryPurchase(0x12309L,1,()=>false));
            yield return null;
            Assert.That(wallet.Coins,Is.EqualTo(after));Assert.False(receipt.enabled,"Failed transfer/refund isn't a pickup.");
        }
    }
}
