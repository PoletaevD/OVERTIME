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
            var arc=_player.GetComponentInChildren<ChronoReserveArc>(true);
            Assert.That(arc,Is.Not.Null);
            var live=arc.transform.parent;
            var shield=live.Find("Condition/Shield");
            Assert.That(shield.gameObject.activeSelf,Is.False);
            var keys=(RectTransform)_player.GetComponentInChildren<ShiftArc>(true).transform.Find("Powers");
            var rest=keys.anchoredPosition;
            Assert.True(_run.DebugGrant(_run.Build.CatalogDefinition(UpgradeId.RechargeShield)));
            Assert.True(_run.DebugGrant(_run.Build.CatalogDefinition(UpgradeId.EnergyCapacity)));
            _director.Energy.Spend(_director.Energy.Current*.6);
            yield return null;
            Assert.That(shield.gameObject.activeSelf,Is.True);
            Assert.That(arc.Charge,Is.EqualTo(_director.Energy.Current/_director.Energy.Maximum).Within(.0001f));
            Assert.That(keys.anchoredPosition,Is.EqualTo(rest));
            Assert.That(arc.transform.Find("Current chrono"),Is.Null);
        }

        [UnityTest]
        public IEnumerator ReserveUsesOneAnalyticStrokeAtFullHalfAndLowWithoutMovingThePowerRail()
        {
            var display = MeridianReadouts.Active;
            Assert.That(display, Is.Not.Null);
            bool original = display.Edge;
            display.SelectDisplay(true);
            try
            {
                var arc = _player.GetComponentInChildren<ChronoReserveArc>(true);
                var canvas = arc.canvas.rootCanvas;
                var power = (RectTransform)arc.transform.parent.Find("Recordable time/Powers");
                Assert.That(arc.material.shader.name, Is.EqualTo("Overtime/UI/Chrono Reserve"));
                Assert.That(arc.material.shader.isSupported, Is.True);
                Assert.That(arc.raycastTarget, Is.False);
                Assert.That(arc.transform.childCount, Is.Zero);

                var powerRest = power.anchoredPosition;
                var hull = new Vector3[4];
                var iconHull = new Vector3[4];
                arc.rectTransform.GetWorldCorners(hull);
                float arcBottom = canvas.transform.InverseTransformPoint(hull[0]).y;
                foreach (var sigil in power.GetComponentsInChildren<RawImage>(true))
                {
                    sigil.rectTransform.GetWorldCorners(iconHull);
                    float nativeHeight = canvas.transform.InverseTransformVector(iconHull[1] - iconHull[0]).y;
                    float iconTop = canvas.transform.InverseTransformPoint(iconHull[1]).y;
                    // Test the largest power glyph including its existing outline, even
                    // while the player is currently in Normal and all glyphs are at rest.
                    Assert.That(arcBottom - (iconTop + nativeHeight * .155f + 1.5f), Is.GreaterThan(.5f));
                }

                _director.Energy.Recharge();
                foreach (float fraction in new[] { 1f, .5f, .12f, 0f })
                {
                    _director.Energy.Spend(Mathf.Max(0f, _director.Energy.Current - _director.Energy.Maximum * fraction));
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var uv = new System.Collections.Generic.List<Vector4>(4);
                    var mesh = arc.canvasRenderer.GetMesh();
                    Assert.That(mesh, Is.Not.Null);
                    Assert.That(mesh.vertexCount, Is.EqualTo(4));
                    mesh.GetUVs(0, uv);
                    Assert.That(uv.Count, Is.EqualTo(4));
                    for (int i = 0; i < uv.Count; i++)
                    {
                        Assert.That(uv[i].z, Is.EqualTo(fraction).Within(.0001f));
                        Assert.That(uv[i].w, Is.GreaterThan(100f));
                    }
                    Assert.That(arc.Charge, Is.EqualTo(fraction).Within(.0001f));
                    Assert.That(power.anchoredPosition, Is.EqualTo(powerRest));
                }
            }
            finally
            {
                display.SelectDisplay(original);
            }
        }
        [Test]
        public void FastSwitchCardShowsItsIconAndTheUpcomingRank()
        {
            _hud.Find("Protocol Selection").gameObject.SetActive(true);
            var card = _hud.GetComponentsInChildren<ProtocolCard>(true).First();
            var build = _run.Build;
            var perk = build.CatalogDefinition(UpgradeId.FastSwitch);
            Assert.That(perk, Is.Not.Null);
            card.gameObject.SetActive(true);
            var labels = card.GetComponentsInChildren<TMP_Text>(true);
            bool Has(string value) => labels.Any(label => label.text.Contains(value));

            card.Present(perk, build, 0, 1, true);
            Assert.That(Has("FAST TRACK"), Is.True);
            Assert.That(Has("Switch between equipped weapons faster."), Is.True);
            Assert.That(Has("+50%"), Is.True);
            Assert.That(card.GetComponentsInChildren<Image>(true).Any(image => image.enabled && image.sprite == perk.Icon), Is.True);
            Assert.That(_run.DebugGrant(perk), Is.True);
            card.Present(perk, build, 0, 1, true);
            Assert.That(Has("+100%"), Is.True);
            Assert.That(_run.DebugGrant(perk), Is.True);
            card.Present(perk, build, 0, 1, true);
            Assert.That(Has("+200%"), Is.True);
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
