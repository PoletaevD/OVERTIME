using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Overtime.Tests
{
    public sealed class PerkDossierPresentationTests
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private RunProgression _run;
        private Transform _hud;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B");
            yield return null;
            _director=Object.FindAnyObjectByType<TemporalDirector>();
            _player=_director.ControlledPlayer;
            _run=Object.FindAnyObjectByType<RunProgression>();
            _hud=_player.GetComponentInChildren<PlaygroundHud>().transform;
        }

        [UnityTest] public IEnumerator ShieldAndChronoReadTrueModifiedValuesWithoutMovingClock()
        {
            var arc=_hud.GetComponentInChildren<ChronoReserveArc>(true);
            Assert.That(arc,Is.Not.Null);
            var live=arc.transform.parent;
            var shield=live.Find("Condition/Shield");
            Assert.That(shield.gameObject.activeSelf,Is.False);
            var keys=(RectTransform)live.Find("Recordable time/Powers");
            var rest=keys.anchoredPosition;
            Assert.True(_run.DebugGrant(_run.Build.CatalogDefinition(UpgradeId.RechargeShield)));
            Assert.True(_run.DebugGrant(_run.Build.CatalogDefinition(UpgradeId.EnergyCapacity)));
            _director.Energy.Spend(_director.Energy.Current*.6);
            yield return null;
            Assert.That(shield.gameObject.activeSelf,Is.True);
            Assert.That(arc.Charge,Is.EqualTo(_director.Energy.Current/_director.Energy.Maximum).Within(.0001f));
            Assert.That(keys.anchoredPosition,Is.EqualTo(rest));
            var text=arc.transform.Find("Current chrono").GetComponent<TMP_Text>();
            Assert.That(text.text,Does.Contain(Mathf.RoundToInt(_director.Energy.Maximum).ToString()));
        }

        [Test] public void BonusStampOnlyAppearsOnChoiceThatActuallyAwardsNewPerk()
        {
            _hud.Find("Protocol Selection").gameObject.SetActive(true);
            var card=_hud.GetComponentsInChildren<ProtocolCard>(true).First();
            var build=_run.Build;var a=build.CatalogDefinition(UpgradeId.Ricochet);var b=build.CatalogDefinition(UpgradeId.AdsPierce);
            card.gameObject.SetActive(true);card.Present(a,build,0,1,true);
            bool Has(string value) => card.GetComponentsInChildren<TMP_Text>(true).Any(t=>t.text.Contains(value));
            Assert.False(Has("UNLOCKS BONUS"));Assert.False(card.transform.Find("Bonus perk stamp").GetComponent<Image>().enabled);
            Assert.True(_run.DebugGrant(b));
            card.Present(a,build,0,1,true);Assert.True(Has("UNLOCKS BONUS: CORNER OFFICE"));Assert.True(Has(b.Title));
            var stamp=card.transform.Find("Bonus perk stamp").GetComponent<Image>();
            Assert.That(stamp.enabled,Is.True);Assert.That(stamp.sprite,Is.Not.Null);
            Assert.That(stamp.sprite,Is.Not.EqualTo(a.Icon));
            Assert.True(_run.DebugGrant(a));
            card.Present(a,build,0,1,true);Assert.False(Has("UNLOCKS BONUS"));Assert.False(stamp.enabled);
            Assert.That(build.BonusPerks.Count,Is.EqualTo(1));
            Assert.True(_run.DebugGrant(a));Assert.That(build.BonusPerks.Count,Is.EqualTo(1));
            Assert.That(a.Icon,Is.Not.Null);Assert.That(b.Icon,Is.Not.EqualTo(a.Icon));
        }

        [Test] public void InspectionPopulatesPerkTilesLiveLoadoutAndRankDelta()
        {
            var panel=(RectTransform)_hud.Find("Current Protocol Build");
            var font=panel.Find("Effective Weapon Stats").GetComponent<TMP_Text>();
            var preview=new GameObject("Inspection QA",typeof(RectTransform)).GetComponent<RectTransform>();
            preview.SetParent(panel.parent,false);
            try
            {
                var dossier=new RunDossier(preview,font); var build=_run.Build;
                dossier.Show(build,_player,_director,true);
                Assert.That(preview.Find("Inspection/Perk name").GetComponent<TMP_Text>().text,Is.EqualTo("No perks yet"));
                var a=build.CatalogDefinition(UpgradeId.Ricochet);
                Assert.True(_run.DebugGrant(a));
                dossier.Show(build,_player,_director,true);
                Assert.That(preview.Find("Perk 1/Perk stamp").GetComponent<Image>().sprite,Is.EqualTo(a.Icon));
                Assert.That(preview.Find("Inspection/Current effect").GetComponent<TMP_Text>().text,Does.Contain(a.ValueTextAt(1)));
                Assert.That(preview.Find("Inspection/Next effect").GetComponent<TMP_Text>().text,Does.Contain(a.ValueTextAt(2)));
                Assert.That(preview.Find("Weapon 1/Name").GetComponent<TMP_Text>().text,Is.EqualTo(_player.Combat.Weapon.Name(0)));
                Assert.That(preview.Find("Inspection/Link label").GetComponent<TMP_Text>().text,Is.EqualTo("PAIR TO UNLOCK A BONUS"));
                Assert.False(preview.Find("Bonus 1").gameObject.activeSelf);
                Assert.True(_run.DebugGrant(build.CatalogDefinition(UpgradeId.AdsPierce)));
                dossier.Show(build,_player,_director,true);
                Assert.True(preview.Find("Bonus 1").gameObject.activeSelf);
                Assert.That(preview.Find("Bonus 1/Name").GetComponent<TMP_Text>().text,Is.EqualTo(build.BonusPerks[0].Title));
                Assert.That(preview.Find("Bonus 1/Bonus stamp").GetComponent<Image>().sprite,Is.EqualTo(build.BonusPerks[0].Icon));
                Assert.That(preview.Find("Bonus count").GetComponent<TMP_Text>().text,Is.EqualTo("1 UNLOCKED"));
                var toast=_hud.Find("Bonus perk granted");
                Assert.That(toast.GetComponent<CanvasGroup>().alpha,Is.GreaterThan(.9f));
                Assert.That(toast.Find("Bonus name").GetComponent<TMP_Text>().text,Is.EqualTo(build.BonusPerks[0].Title));
            }
            finally {Object.Destroy(preview.gameObject);}
        }

        [Test] public void SwapNamesExactlyTheInstanceThatCollectEjects()
        {
            var gun=_player.Combat.Weapon;var label=new GameObject("Comparison QA",typeof(RectTransform)).GetComponent<RectTransform>();
            var hint=new GameObject("Hint",typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            hint.rectTransform.SetParent(label,false);
            var card=new LootComparisonSlip(hint);
            try
            {
                var lootA=new WeaponInstance(-801,gun.ActiveDefinition,WeaponRarity.Common);
                var lootB=new WeaponInstance(-802,gun.ActiveDefinition,WeaponRarity.Rare);
                if(!gun.HasSecondary)
                {
                    card.Present(lootA,gun,true);
                    Assert.That(hint.transform.parent.Find("Swap comparison/VS").GetComponent<TMP_Text>().text,Is.EqualTo("+"));
                    Assert.True(gun.TryCollectWeapon(lootA,out var empty));Assert.IsNull(empty);
                }
                card.Present(lootB,gun,true);
                var pair=hint.transform.parent.Find("Swap comparison");
                var name=pair.Find("Equipped weapon card/Outgoing weapon").GetComponent<TMP_Text>().text;
                Assert.That(pair.Find("VS").GetComponent<TMP_Text>().text,Is.EqualTo("VS"));
                Assert.That(pair.Find("Equipped weapon card/Occupied slot").GetComponent<TMP_Text>().text,Does.Contain($"{gun.ActiveSlot+1:00}"));
                Assert.True(gun.TryCollectWeapon(lootB,out var leaving));Assert.That(name,Is.EqualTo(leaving.Definition.DisplayName));
            }
            finally {card.Dispose();Object.Destroy(label.gameObject);}
        }
    }
}
