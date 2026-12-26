using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    // Presenter tests use a deterministic sample stock, the real route/player,
    // the real visible HUD and authoritative runtime row types. Separate
    // shop-runtime tests own world generation, delivery, wallet and rewind.
    public sealed class VendingPanelPresentationTests
    {
        private sealed class Session : IVendingShopSession
        {
            internal readonly List<VendingShopRow> Rows=new();
            public bool Opened {get; private set;}=true;
            public int Coins {get;set;}=50;
            public int Count=>Rows.Count;
            public int RerollCost=>20;
            public bool HasRerollableStock=>Rows.Count>0;
            public bool TryReroll(int price,out string result){result="";return false;}
            public VendingShopRow GetRow(int i)=>Rows[i];
            public PlaygroundPlayer Player{get;set;}
            internal int Checkouts,Closes;
            public bool TryBuy(int i,out string result){Checkouts++;result="";return false;}
            public void Close(){Closes++;Opened=false;VendingShopHud.CloseView(this);}
        }

        private PlaygroundHud _canvas;
        private Session _session;
        [UnitySetUp] public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B");yield return null;
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            var player=director.ControlledPlayer;
            _canvas=player.GetComponentInChildren<PlaygroundHud>();
            _session=new Session {Player=player};
            var gun=player.Combat.Weapon;
            var perk=Object.FindAnyObjectByType<RunProgression>().Build.CatalogDefinition(UpgradeId.Ricochet);
            _session.Rows.Add(new(VendingSku.Weapon,gun.ActiveName,"On the floor","Rare",70,weapon:new WeaponInstance(-701,gun.ActiveDefinition,WeaponRarity.Rare)));
            _session.Rows.Add(new(VendingSku.Weapon,"Second issue","On the floor","Common",30,true));
            _session.Rows.Add(new(VendingSku.Perk,perk.Title,perk.Description,perk.Rarity.ToString(),60,perk:perk));
            _session.Rows.Add(new(VendingSku.Health,"Health orb","Heal","Supply",40,unavailable:"MAINTENANCE"));
            _session.Rows.Add(new(VendingSku.Chrono,"Chrono orb","Restore chrono","Supply",40));
            VendingShopHud.Attach(_canvas,director);
        }

        [UnityTearDown] public IEnumerator End()
        {
            if(_session!=null && _session.Opened)_session.Close();
            yield return null;
        }
        private RectTransform Sheet=>_canvas.transform.Find("Vending exchange/Terminal sheet") as RectTransform;
        private static string Text(Transform parent,string path)=>parent.Find(path).GetComponent<TMP_Text>().text;

        [UnityTest] public IEnumerator FivePositionsShowCorrectSpendAndSoldStatusWithoutPurchasingOnOpen()
        {
            VendingShopHud.Open(_canvas,_session);yield return null;
            Assert.That(VendingShopHud.BlocksPause,Is.True);
            Assert.That(_session.Checkouts,Is.Zero);
            Assert.That(Text(Sheet,"Wallet/Coin balance"),Does.Contain("50"));
            var cabinet=Sheet.Find("Cabinet");
            Assert.That(cabinet.childCount,Is.EqualTo(5));
            Assert.That(Text(cabinet,"Offer 1/Cost and status"),Does.Contain("20 SHORT"));
            Assert.That(Text(cabinet,"Offer 2/Cost and status"),Does.Contain("SOLD"));
            Assert.That(Text(cabinet,"Offer 4/Cost and status"),Does.Contain("UNAVAILABLE"));
            Assert.That(Text(Sheet,"Item detail/Collection comparison/Delivery or pair"),Does.Contain("Dispenses on the floor"));
            var canvas=(RectTransform)Sheet.parent;
            Assert.That(Sheet.rect.width*Sheet.localScale.x,Is.LessThanOrEqualTo(canvas.rect.width+1));
            _session.Close();Assert.That(VendingShopHud.BlocksPause,Is.True);
            yield return null;
            Assert.That(_session.Checkouts,Is.Zero);Assert.That(_session.Closes,Is.EqualTo(1));
            Assert.That(VendingShopHud.BlocksPause,Is.False);
        }

        [Test] public void OptionalSixthOfferIsTheCostlyChargeAndShowsWhatIsAlreadyStored()
        {
            _session.Rows.Add(new(VendingSku.Revive,"Revival charge","Gives a charge","Legendary",280));
            VendingShopHud.Open(_canvas,_session);
            var view=_canvas.GetComponent<VendingShopHud>();
            typeof(VendingShopHud).GetMethod("Pick",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(view,new object[]{5});
            Assert.That(Text(Sheet,"Cabinet/Offer 6/Product"),Is.EqualTo("Revival charge"));
            Assert.That(Text(Sheet,"Item detail/Perk bonus or mods"),Does.Contain("IN RESERVE"));
            Assert.That(Text(Sheet,"Item detail/Price"),Does.Contain("280 COINS"));
            Assert.That(_session.Checkouts,Is.Zero);
        }
    }
}
