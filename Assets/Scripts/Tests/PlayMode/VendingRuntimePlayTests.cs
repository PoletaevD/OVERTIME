#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class VendingRuntimePlayTests
    {
        private SectorRoute _route;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;

        [UnitySetUp]
        public IEnumerator OpenAuthoredCampaign()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            Assert.That(_route.Plan.Count, Is.EqualTo(MeridianCampaign.SecurityLength + MeridianCampaign.AnnexLength));
            _player.enabled = false;
        }

        [Test]
        public void MandatoryTopologyUsesBothImmediatelyPrecedingRoomsAndOrdinaryBossArenasAreNotEligible()
        {
            var indices = new System.Collections.Generic.List<int>();
            for (var index = 0; index < _route.Plan.Count; index++)
                if (VendingShop.IsBossAntecedent(_route.Plan, index))
                    indices.Add(index);
            Assert.That(indices, Is.EqualTo(new[] { MeridianCampaign.SecurityLength - 2, _route.Plan.Count - 2 }));
            Assert.That(_route.Plan.At(indices[0])[0].Room.Id, Is.EqualTo("containment"));
            Assert.That(_route.Plan.At(indices[1])[0].Room.Id, Is.EqualTo("annex-seal"));
        }

        [Test]
        public void PricingAndEachShelfPurchaseAreIndependentAndAnUnspentFirstReviveAllowsTwo()
        {
            var prices = Resources.Load<VendingPriceTable>(VendingPriceTable.ResourcePath);
            Assert.That(prices, Is.Not.Null);
            Assert.That(prices.HealthPrice, Is.EqualTo(40));
            Assert.That(prices.ChronoPrice, Is.EqualTo(40));
            Assert.That(prices.WeaponPrice(WeaponRarity.Common), Is.EqualTo(80));
            Assert.That(prices.WeaponPrice(WeaponRarity.Epic), Is.EqualTo(190));
            Assert.That(prices.RevivePrice, Is.EqualTo(280));
            for (var rank = 1; rank <= (int)UpgradeRarity.Legendary; rank++)
                Assert.That(prices.PerkPrice((UpgradeRarity)rank), Is.GreaterThan(prices.PerkPrice((UpgradeRarity)(rank - 1))));
            Assert.That(prices.CanStockRevive(20, .09d), Is.True);
            Assert.That(prices.CanStockRevive(20, .16d), Is.False);
            Assert.That(prices.CanStockRevive(1, .0d), Is.False);

            var build = _route.Progression.Build;
            Assert.That(build.CreditCoinOnce(99L << 32, 900), Is.True);
            Assert.That(build.TryAddPurchasedRevive(), Is.True);
            var paid = VendingShop.TransactionId(420, 5);
            Assert.That(build.TryPurchase(paid, prices.RevivePrice, build.TryAddPurchasedRevive), Is.True);
            Assert.That(build.ReviveCharges, Is.EqualTo(2));
            Assert.That(build.Coins, Is.EqualTo(620));
            Assert.That(build.TryPurchase(paid, prices.RevivePrice, build.TryAddPurchasedRevive), Is.False);
            Assert.That(build.TryPurchase(VendingShop.TransactionId(421, 5), prices.RevivePrice, build.TryAddPurchasedRevive), Is.False);
            Assert.That(build.Coins, Is.EqualTo(620), "Neither duplicate receipts nor a refused third charge take credits.");
            Assert.That(build.TryPurchase(VendingShop.TransactionId(420, 0), 80, () => true), Is.True);
            Assert.That(build.TryPurchase(VendingShop.TransactionId(420, 1), 80, () => true), Is.True);
            Assert.That(build.Coins, Is.EqualTo(460), "Other vending slots remain available in the same machine.");
        }

        [UnityTest]
        public IEnumerator FirstMandatoryVendorIsOneReachablePhysicalFixtureAtEntranceAndLockedBeforeClear() =>
            MandatoryAt(MeridianCampaign.SecurityLength - 2);

        [UnityTest]
        public IEnumerator QuietBossAntecedentStillHasOnePhysicalEntryFixture() => MandatoryAt(16);

        [UnityTest]
        public IEnumerator SecurityShopExistsAgainstWallWhilePlayerIsStillInPassage() =>
            ApproachShop(MeridianCampaign.SecurityLength - 2);

        [UnityTest]
        public IEnumerator AnnexShopExistsAgainstWallWhilePlayerIsStillInPassage() =>
            ApproachShop(_route.Plan.Count - 2);

        [UnityTest]
        public IEnumerator NaturallyRolledDepartmentShopUsesTheSameWallAndStockOnRevisit()
        {
            // Fixed production campaign seed, not a boosted room chance.
            yield return RestartWithSeed(41);
            var chance=Resources.Load<VendingPriceTable>(VendingPriceTable.ResourcePath).RoomChance;
            for(var depth=2;depth<_route.Plan.Count-1;depth++)
            {
                if(VendingShop.IsBossAntecedent(_route.Plan,depth))continue;
                var options=_route.Plan.At(depth);
                for(var branch=0;branch<options.Count;branch++)
                {
                    var n=options[branch];
                    if(n.Interior==null || n.Room.IsQuiet || n.Room.Category==RoomCategory.Executor ||
                        n.Reward==RoomReward.DeluxeVending || n.Room.Variants[n.Variant].Markers.Length==0)continue;
                    var rng=new System.Random(unchecked(41*13007 ^ n.Id*7349 ^ n.Variant*4651 ^ 0x56454E44));
                    if(rng.NextDouble()>=chance)continue;
                    yield return ApproachShop(depth,branch);
                    var shop=_route.ActiveRoom.GetComponentInChildren<VendingShop>();
                    var local=shop.transform.localPosition;
                    var first=shop.GetRow(0).Weapon.InstanceId;
                    Assert.That(_route.DebugRestartRoom(),Is.True);
                    var deadline=Time.realtimeSinceStartup+15f;
                    while(_route.Transferring && Time.realtimeSinceStartup<deadline)yield return null;
                    Assert.That(_route.Transferring,Is.False);
                    var again=_route.ActiveRoom.GetComponentInChildren<VendingShop>();
                    Assert.That(again,Is.Not.Null);
                    Assert.That(Vector3.Distance(local,again.transform.localPosition),Is.LessThan(.02f));
                    Assert.That(again.GetRow(0).Weapon.InstanceId,Is.EqualTo(first));
                    yield break;
                }
            }
            Assert.Fail("This fixture must exercise a naturally rolled, non-guaranteed generated room.");
        }

        [UnityTest]
        public IEnumerator AdvertisedDeluxeShopIsTheSameWallFixtureBeforeAndAfterEntry()
        {
            var contracts=System.Environment.GetEnvironmentVariable("OVERTIME_ROOM_CONTRACTS");
            var risk=System.Environment.GetEnvironmentVariable("OVERTIME_RISK_DOORS");
            try
            {
                System.Environment.SetEnvironmentVariable("OVERTIME_ROOM_CONTRACTS","1");
                System.Environment.SetEnvironmentVariable("OVERTIME_RISK_DOORS",null);
                yield return RestartWithSeed(26);
                Assert.That(_route.Plan.At(2)[0].Reward, Is.EqualTo(RoomReward.DeluxeVending));
                yield return ApproachShop(2);
                Assert.That(_route.ActiveRoom.GetComponentInChildren<VendingShop>().Deluxe,Is.True);
            }
            finally
            {
                System.Environment.SetEnvironmentVariable("OVERTIME_ROOM_CONTRACTS",contracts);
                System.Environment.SetEnvironmentVariable("OVERTIME_RISK_DOORS",risk);
            }
        }

        private IEnumerator RestartWithSeed(int seed)
        {
            _route.Progression.DebugRestartWithSeed(seed);
            var old = _route;
            for (var limit=Time.realtimeSinceStartup+20f; old && Time.realtimeSinceStartup<limit;) yield return null;
            yield return null;
            _route=Object.FindAnyObjectByType<SectorRoute>();
            _player=Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director=Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled=false;
            Assert.That(_route.Progression.Seed,Is.EqualTo(seed));
        }

        private IEnumerator ApproachShop(int destination,int branch=0)
        {
            Assert.That(_route.DebugTravelCampaign(destination - 1, 0), Is.True);
            var until = Time.realtimeSinceStartup + 15f;
            while (_route.Transferring && Time.realtimeSinceStartup < until) yield return null;
            var previous = _route.ActiveRoom;
            var center = previous.Encounter.CombatZone.bounds.center;
            center.y = previous.Entry.position.y;
            _player.PlaceAt(center, previous.Entry.rotation);
            _director.Advance(.05d, default);
            if (_route.Current.State == EncounterState.Active) Assert.That(_route.DebugClearRoom(), Is.True);
            if (_director.RewardSelection) _route.ConfirmUpgrade(0);
            var passage = _route.Passage;
            Assert.That(passage, Is.Not.Null);
            _player.PlaceAt(passage.CrossingPoint(branch), previous.Exit.rotation);
            for (var i = 0; i < 5; i++)
            {
                if (_director.RewardSelection) _route.ConfirmUpgrade(0);
                _director.Advance(.04d, default);
            }
            Assert.That(passage.Selected, Is.EqualTo(branch));
            Assert.That(_route.ActiveRoom, Is.SameAs(previous));
            var shops = System.Array.FindAll(_route.GetComponentsInChildren<VendingShop>(),
                s => !s.transform.IsChildOf(previous.transform));
            Assert.That(shops, Has.Length.EqualTo(1), "There must already be a real cabinet beyond the threshold.");
            var shop = shops[0];
            Assert.That(shop.GetComponent<BoxCollider>().enabled, Is.True);
            Assert.That(shop.GetComponentInChildren<MeshRenderer>().enabled, Is.True);
            var destinationRoom = shop.GetComponentInParent<RoomRuntime>();
            Assert.That(destinationRoom.HasEntered(_player.transform.position), Is.False);
            for (var side = -1; side <= 1; side += 2)
            {
                var back = shop.transform.TransformPoint(new Vector3(side * VendingPlacement.Width * .4f,
                    VendingPlacement.Height * .8f, -VendingPlacement.Depth * .5f - .005f));
                Assert.That(Physics.Raycast(back, -shop.transform.forward, out var panel, .22f,
                    VendingPlacement.Solid, QueryTriggerInteraction.Ignore), Is.True, "Both rear corners must have a wall.");
                Assert.That(panel.collider.transform.IsChildOf(destinationRoom.transform), Is.True);
                Assert.That(Vector3.Dot(panel.normal, shop.transform.forward), Is.GreaterThan(.85f));
            }
            var end = passage.DestinationSocket(branch);
            _player.PlaceAt(end.position + end.rotation * new Vector3(0f, .89f, 4.45f), end.rotation);
            _director.Advance(.05d, default);
            Assert.That(_route.ActiveRoom, Is.SameAs(destinationRoom));
            Assert.That(destinationRoom.GetComponentsInChildren<VendingShop>(), Is.EqualTo(new[]{ shop }));
            Assert.That(shop.Count, Is.GreaterThanOrEqualTo(5));
            // The cleared quiet Annex hall disables rewind by design; combat rooms allow it.
            if (_route.CurrentNode.Room.IsQuiet) yield break;
            for(var i=0;i<8;i++)_director.Advance(.05d,default);
            var before=_director.WorldTimeline.Cursor;
            var selection=new TemporalSelection();
            selection.Press(TemporalMode.Reset);
            _director.Advance(.05d,new TemporalInput(default,default,false,false,false,selection));
            Assert.That(_director.WorldTimeline.Cursor,Is.LessThan(before));
            _director.Advance(.05d,default);
            Assert.That(destinationRoom.GetComponentsInChildren<VendingShop>(), Is.EqualTo(new[]{ shop }));
        }

        private IEnumerator MandatoryAt(int depth)
        {
            Assert.That(_route.DebugTravelCampaign(depth, 0), Is.True);
            var until = Time.realtimeSinceStartup + 12f;
            while (_route.Transferring && Time.realtimeSinceStartup < until)
            {
                _director.Advance(.05d, default);
                yield return null;
            }
            Assert.That(_route.Transferring, Is.False);
            var room = _route.ActiveRoom;
            var fixtures = room.GetComponentsInChildren<VendingShop>(true);
            Assert.That(fixtures.Length, Is.EqualTo(1));
            var shop = fixtures[0];
            var socket = shop.transform.Find("MERIDIAN-Shift-Supply(Clone)");
            Assert.That(socket, Is.Not.Null, "The fixture uses the imported FBX, not a stand-in.");
            var artChildren = socket.GetComponentsInChildren<Transform>(true);
            var interaction = System.Array.Find(artChildren, x => x.name == "InteractionPoint");
            var dispenser = System.Array.Find(artChildren, x => x.name == "DispenseOrigin");
            Assert.That(interaction, Is.Not.Null);
            Assert.That(dispenser, Is.Not.Null);
            var look = shop.transform.InverseTransformPoint(interaction.position);
            var tray = shop.transform.InverseTransformPoint(dispenser.position);
            Assert.That(look.y, Is.InRange(.9f, 1.5f), "Real imported world interaction socket must be above the deck.");
            Assert.That(look.z, Is.GreaterThan(VendingPlacement.Depth * .5f), "Socket must sit in front of collision.");
            Assert.That(tray.y, Is.InRange(.25f, .57f), "Real tray socket must stay above the deck.");
            Assert.That(tray.z, Is.GreaterThan(VendingPlacement.Depth * .5f));
            var delta = room.transform.InverseTransformVector(shop.transform.position - room.Entry.position);
            Assert.That(delta.z, Is.InRange(.9f, 7.3f));
            Assert.That(Mathf.Abs(delta.x), Is.GreaterThan(room.SocketOpening.x * .5f));
            Assert.That(shop.Count, Is.InRange(5, 6));
            Assert.That(shop.GetRow(0).Kind, Is.EqualTo(VendingSku.Weapon));
            Assert.That(shop.GetRow(1).Kind, Is.EqualTo(VendingSku.Weapon));
            Assert.That(shop.GetRow(0).Weapon.Definition.Id, Is.Not.EqualTo(shop.GetRow(1).Weapon.Definition.Id));
            Assert.That(shop.GetRow(2).Kind, Is.EqualTo(VendingSku.Perk));
            Assert.That(shop.GetRow(3).Kind, Is.EqualTo(VendingSku.Health));
            Assert.That(shop.GetRow(4).Kind, Is.EqualTo(VendingSku.Chrono));
            if (shop.Count == 6) Assert.That(shop.GetRow(5).Kind, Is.EqualTo(VendingSku.Revive));
            var balance = shop.Coins;
            Assert.That(shop.TryBuy(0, out _), Is.False);
            Assert.That(shop.Coins, Is.EqualTo(balance));
            Assert.That(shop.GetRow(0).Sold, Is.False);
            Assert.That(shop.Opened, Is.False);
        }

        [UnityTest]
        public IEnumerator HoverDoesNotSelectAndClickDoesNotPurchaseUntilConfirmed()
        {
            yield return MandatoryAt(16);
            var shop = AimAtMandatoryShop();
            var build = _route.Progression.Build;
            Assert.That(build.CreditCoinOnce(90L << 32, 80), Is.True);

            using var keyboard = new SyntheticKeyboard();
            var mouse = InputSystem.AddDevice<Mouse>();
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                OpenAimedShop(shop);
                yield return null;
                yield return null;
                var terminal = Object.FindAnyObjectByType<PlaygroundHud>().transform.Find("Vending exchange/Terminal sheet");
                var product = terminal.Find("Item detail/Product").GetComponent<TMP_Text>();
                var details = terminal.Find("Item detail/Use").GetComponent<TMP_Text>();
                var buy = terminal.Find("Purchase");
                var buyLabel = buy.Find("Buy action").GetComponent<TMP_Text>();
                Assert.That(product.text, Is.EqualTo(shop.GetRow(0).Title));
                var originalDetails = details.text;
                var originalBuy = buyLabel.text;
                Canvas.ForceUpdateCanvases();
                var health = ScreenCentre(terminal.Find("Cabinet/Offer 4"));
                var chrono = ScreenCentre(terminal.Find("Cabinet/Offer 5"));

                InputSystem.QueueStateEvent(mouse, new MouseState { position = health, delta = health });
                yield return null;
                Assert.That(product.text, Is.EqualTo(shop.GetRow(0).Title), "Hover must not change the selected offer.");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = chrono, delta = chrono - health });
                yield return null;
                Assert.That(product.text, Is.EqualTo(shop.GetRow(0).Title));
                Assert.That(details.text, Is.EqualTo(originalDetails));
                Assert.That(buyLabel.text, Is.EqualTo(originalBuy));
                Assert.That(build.Coins, Is.EqualTo(80));
                Assert.That(terminal.GetComponentInParent<VendingShopHud>().GetComponent<AudioSource>(), Is.Null,
                    "Opening, hover and repaint must not emit item cues.");

                yield return Click(mouse, health);
                var audio = AssertShopCue(terminal, "Select");
                Assert.That(product.text, Is.EqualTo(shop.GetRow(3).Title), "A left click must inspect that offer.");
                Assert.That(shop.GetRow(3).Sold, Is.False);
                Assert.That(build.Coins, Is.EqualTo(80), "Selecting an offer must not buy it.");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = chrono, delta = chrono - health });
                yield return null;
                Assert.That(product.text, Is.EqualTo(shop.GetRow(3).Title));
                Assert.That(details.text, Is.EqualTo(shop.GetRow(3).Description));
                yield return new WaitForSecondsRealtime(.18f);
                Assert.That(audio.isPlaying, Is.False, "Rendering the selected offer must not replay its cue.");
                yield return Click(mouse, health);
                Assert.That(audio.isPlaying, Is.False, "Clicking the already selected offer must not replay the selection cue.");

                yield return Click(mouse, ScreenCentre(buy));
                AssertShopCue(terminal, "Commit");
                yield return AssertAudioOutput(audio);
                Assert.That(shop.GetRow(3).Sold, Is.True, "Purchase acts on the clicked offer, not the last hovered offer.");
                Assert.That(shop.GetRow(4).Sold, Is.False);
                Assert.That(build.Coins, Is.EqualTo(40));
                Assert.That(buyLabel.text, Is.EqualTo("UNAVAILABLE"));
                yield return Click(mouse, ScreenCentre(buy));
                Assert.That(build.Coins, Is.EqualTo(40), "A sold offer cannot be bought again.");
                AssertShopCue(terminal, "MeridianVendorDenied");
                var flight = FindFlight(_route.ActiveRoom, "HP Sphere");
                Assert.That(flight, Is.Not.Null);
                var until = Time.realtimeSinceStartup + 3f;
                while (!flight.Settled && Time.realtimeSinceStartup < until) yield return new WaitForFixedUpdate();
                Assert.That(flight.Settled, Is.True, "The physical chute must be clear before testing the next purchase.");

                InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState(Key.Escape));
                yield return null;
                Assert.That(shop.Opened, Is.False);
                InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState());
                yield return null;
                OpenAimedShop(shop);
                yield return null;
                yield return null;
                Assert.That(product.text, Is.EqualTo(shop.GetRow(0).Title));
                Assert.That(build.Coins, Is.EqualTo(40));
                var listenerWasPaused = AudioListener.pause;
                var timeScale = Time.timeScale;
                try
                {
                    AudioListener.pause = true;
                    Time.timeScale = 0f;
                    InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState(Key.Enter));
                    yield return null;
                    Assert.That(shop.GetRow(0).Sold, Is.False);
                    Assert.That(build.Coins, Is.EqualTo(40), "Enter cannot purchase an unaffordable offer.");
                    AssertShopCue(terminal, "MeridianVendorDenied");
                    yield return AssertAudioOutput(audio);
                }
                finally
                {
                    Time.timeScale = timeScale;
                    AudioListener.pause = listenerWasPaused;
                }
                InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState(Key.DownArrow));
                yield return null;
                Assert.That(product.text, Is.EqualTo(shop.GetRow(3).Title));
                AssertShopCue(terminal, "Select");
                yield return new WaitForSecondsRealtime(.18f);
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadRight));
                yield return null;
                Assert.That(product.text, Is.EqualTo(shop.GetRow(4).Title));
                Assert.That(AssertShopCue(terminal, "Select").isPlaying, Is.True,
                    "Changing shelf with the controller must start a fresh click.");
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                yield return null;
                Assert.That(shop.GetRow(4).Sold, Is.True);
                Assert.That(build.Coins, Is.Zero);
                AssertShopCue(terminal, "Commit");
            }
            finally
            {
                shop.Close();
                InputSystem.RemoveDevice(pad);
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator RerollClickRefreshesOffersOnceAndKeepsReceiptsWhenReopened()
        {
            yield return ApproachShop(MeridianCampaign.SecurityLength - 2);
            if (_route.Current.State != EncounterState.Cleared) Assert.That(_route.DebugClearRoom(), Is.True);
            if (_director.RewardSelection) _route.ConfirmUpgrade(0);
            var shop = AimAtMandatoryShop();
            var build = _route.Progression.Build;
            using var keyboard = new SyntheticKeyboard();
            var mouse = InputSystem.AddDevice<Mouse>();
            OpenAimedShop(shop);
            try
            {
                yield return null;
                yield return null;
                var terminal = Object.FindAnyObjectByType<PlaygroundHud>().transform.Find("Vending exchange/Terminal sheet");
                var refresh = terminal.Find("Reroll");
                Assert.That(refresh, Is.Not.Null, "The player must see an explicit priced reroll action.");
                var label = refresh.GetComponentInChildren<TMP_Text>();
                Assert.That(label.text, Does.Contain("20"));
                Canvas.ForceUpdateCanvases();
                var point = ScreenCentre(refresh);
                var first = shop.GetRow(0).Weapon;
                yield return Click(mouse, point);
                Assert.That(shop.GetRow(0).Weapon, Is.SameAs(first));
                Assert.That(build.Coins, Is.Zero);
                AssertShopCue(terminal, "MeridianVendorDenied");
                var perk = shop.GetRow(2);
                build.CreditCoinOnce(92L << 32, perk.Price + 50);
                Assert.That(shop.TryBuy(2, out var receipt), Is.True, receipt);
                yield return new WaitForSecondsRealtime(.42f);
                yield return Click(mouse, point);
                Assert.That(build.Coins, Is.EqualTo(30));
                Assert.That(shop.GetRow(0).Weapon, Is.Not.SameAs(first));
                Assert.That(shop.GetRow(2).Sold, Is.True);
                Assert.That(shop.GetRow(2).Perk, Is.SameAs(perk.Perk));
                Assert.That(label.text, Does.Contain("30"));
                AssertShopCue(terminal, "CreditPickup");
                Assert.That(terminal.Find("Item detail/Product").GetComponent<TMP_Text>().text, Is.EqualTo(shop.GetRow(0).Title));
                yield return Click(mouse, point);
                Assert.That(build.Coins, Is.EqualTo(30), "Accidental double click must not pay twice.");
                Assert.That(terminal.GetComponentInParent<VendingShopHud>().GetComponent<AudioSource>().clip.name,
                    Is.EqualTo("CreditPickup"), "An ignored double click must not emit a rejection cue.");
                shop.Close();
                OpenAimedShop(shop);
                yield return null;
                yield return null;
                Assert.That(label.text, Does.Contain("30"));
                Assert.That(shop.TryBuy(2, out _), Is.False);
                var second = shop.GetRow(0).Weapon;
                yield return new WaitForSecondsRealtime(.42f);
                yield return Click(mouse, point);
                Assert.That(build.Coins, Is.Zero);
                Assert.That(shop.GetRow(0).Weapon, Is.Not.SameAs(second));
                Assert.That(label.text, Does.Contain("40"));
            }
            finally
            {
                shop.Close();
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator DeluxeRerollIsSeededSealedAndNeverRestocksPurchases()
        {
            var contracts = System.Environment.GetEnvironmentVariable("OVERTIME_ROOM_CONTRACTS");
            var risk = System.Environment.GetEnvironmentVariable("OVERTIME_RISK_DOORS");
            string expected = null;
            try
            {
                System.Environment.SetEnvironmentVariable("OVERTIME_ROOM_CONTRACTS", "1");
                System.Environment.SetEnvironmentVariable("OVERTIME_RISK_DOORS", null);
                for (var pass = 0; pass < 2; pass++)
                {
                    yield return RestartWithSeed(26);
                    yield return ApproachShop(2);
                    if (_route.Current.State != EncounterState.Cleared) Assert.That(_route.DebugClearRoom(), Is.True);
                    if (_director.RewardSelection) _route.ConfirmUpgrade(0);
                    var shop = AimAtMandatoryShop();
                    Assert.That(shop.Deluxe, Is.True);
                    OpenAimedShop(shop);
                    var build = _route.Progression.Build;
                    build.CreditCoinOnce(93L << 32, 3000);
                    var bought = shop.GetRow(0).Weapon;
                    string reason;
                    if (pass == 0)
                    {
                        Assert.That(shop.TryBuy(0, out reason), Is.True, reason);
                        Assert.That(shop.TryReroll(20, out reason), Is.True, reason);
                    }
                    else
                    {
                        using var keys = new SyntheticKeyboard();
                        yield return null;
                        yield return null;
                        var terminal = Object.FindAnyObjectByType<PlaygroundHud>().transform.Find("Vending exchange/Terminal sheet");
                        InputSystem.QueueStateEvent(keys.Device, new KeyboardState(Key.End));
                        yield return null;
                        AssertShopCue(terminal, "Select");
                        InputSystem.QueueStateEvent(keys.Device, new KeyboardState(Key.Home));
                        yield return null;
                        InputSystem.QueueStateEvent(keys.Device, new KeyboardState(Key.Enter));
                        yield return null;
                        Assert.That(shop.GetRow(0).Sold, Is.True);
                        AssertShopCue(terminal, "Commit");
                        InputSystem.QueueStateEvent(keys.Device, new KeyboardState());
                        yield return null;
                        InputSystem.QueueStateEvent(keys.Device, new KeyboardState(Key.Enter));
                        yield return null;
                        AssertShopCue(terminal, "MeridianVendorDenied");
                        InputSystem.QueueStateEvent(keys.Device, new KeyboardState(Key.R));
                        yield return null;
                        InputSystem.QueueStateEvent(keys.Device, new KeyboardState());
                        yield return null;
                        Assert.That(shop.RerollCost, Is.EqualTo(30), "R must refresh the real Deluxe screen.");
                        AssertShopCue(terminal, "CreditPickup");
                    }
                    Assert.That(_director.WorldTimeline.Count, Is.EqualTo(1));
                    Assert.That(_director.PlayerTimeline.Count, Is.EqualTo(1));
                    var paidBalance = build.Coins;
                    Assert.That(shop.TryReroll(20, out _), Is.False, "Stale price must be rejected.");
                    Assert.That(shop.TryReroll(30, out _), Is.False, "Duplicate input cannot spend on the same frame.");
                    Assert.That(build.Coins, Is.EqualTo(paidBalance));
                    var models = new System.Collections.Generic.HashSet<WeaponId>();
                    var signature = "";
                    for (var i = 0; i < 4; i++)
                    {
                        var gun = shop.GetRow(i).Weapon;
                        Assert.That(models.Add(gun.Definition.Id), Is.True);
                        signature += $"{gun.Definition.Id}/{gun.Rarity}/{gun.HasGlyph};";
                        foreach (var affix in gun.Affixes) signature += $"{affix.Kind}:{affix.Tier},";
                    }
                    signature += shop.GetRow(4).Title + "/" + shop.GetRow(5).Title;
                    Assert.That(shop.GetRow(4).Perk, Is.Not.SameAs(shop.GetRow(5).Perk));
                    if (pass == 0) expected = signature;
                    else Assert.That(signature, Is.EqualTo(expected), "Same route seed, purchases and quote must produce the same real stock.");
                    shop.Close();
                    var reset = new TemporalSelection();
                    reset.Press(TemporalMode.Reset);
                    _director.Advance(.05d, new TemporalInput(default, default, false, false, false, reset));
                    _director.Advance(.05d, default);
                    Assert.That(build.Coins, Is.EqualTo(paidBalance));
                    Assert.That(shop.GetRow(0).Sold, Is.True);
                    Assert.That(shop.GetRow(0).Weapon, Is.SameAs(bought));
                    Assert.That(shop.RerollCost, Is.EqualTo(30));
                    if (pass == 0) continue;
                    shop = AimAtMandatoryShop();
                    OpenAimedShop(shop);
                    for (var i = 1; i < shop.Count; i++)
                    {
                        var row = shop.GetRow(i);
                        if (row.Kind is not (VendingSku.Weapon or VendingSku.Perk)) continue;
                        var until = Time.realtimeSinceStartup + 4f;
                        while (shop.GetRow(i).Unavailable == "Tray is dispensing" && Time.realtimeSinceStartup < until)
                            yield return new WaitForFixedUpdate();
                        Assert.That(shop.TryBuy(i, out reason), Is.True, reason);
                    }
                    var balance = build.Coins;
                    Assert.That(shop.HasRerollableStock, Is.False);
                    Assert.That(shop.TryReroll(30, out _), Is.False, "Never debit for an exhausted equipment selection.");
                    Assert.That(build.Coins, Is.EqualTo(balance));
                    Assert.That(shop.RerollCost, Is.EqualTo(30));
                    shop.Close();
                }
            }
            finally
            {
                System.Environment.SetEnvironmentVariable("OVERTIME_ROOM_CONTRACTS", contracts);
                System.Environment.SetEnvironmentVariable("OVERTIME_RISK_DOORS", risk);
            }
        }

        private static AudioSource AssertShopCue(Transform terminal, string expected)
        {
            var voices = terminal.GetComponentInParent<VendingShopHud>().GetComponents<AudioSource>();
            Assert.That(voices, Has.Length.EqualTo(1), "Shop actions must use one reusable UI voice.");
            var audio = voices[0];
            Assert.That(audio.clip.name, Is.EqualTo(expected));
            Assert.That(audio.outputAudioMixerGroup.name, Is.EqualTo("UI"));
            Assert.That(audio.outputAudioMixerGroup.audioMixer.name, Is.EqualTo("Meridian SFX"));
            Assert.That(audio.spatialBlend, Is.Zero);
            Assert.That(audio.pitch, Is.EqualTo(1f));
            Assert.That(audio.ignoreListenerPause, Is.True);
            Assert.That(audio.ignoreListenerVolume, Is.False);
            Assert.That(audio.loop, Is.False);
            return audio;
        }

        private static IEnumerator AssertAudioOutput(AudioSource audio)
        {
            var samples = new float[256];
            var deadline = Time.realtimeSinceStartup + .35f;
            while (Time.realtimeSinceStartup < deadline)
            {
                audio.GetOutputData(samples, 0);
                if (System.Array.Exists(samples, sample => Mathf.Abs(sample) > .0001f)) yield break;
                yield return null;
            }
            Assert.Fail("The active shop cue produced no samples on the Unity audio source.");
        }

        private static Vector2 ScreenCentre(Transform target)
        {
            var rect = (RectTransform)target;
            return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        }

        private static IEnumerator Click(Mouse mouse, Vector2 position)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
        }

        private VendingShop AimAtMandatoryShop()
        {
            var room = _route.ActiveRoom;
            var shop = room.GetComponentInChildren<VendingShop>();
            var centre = room.Encounter.CombatZone.bounds.center;
            centre.y = room.Entry.position.y;
            _player.PlaceAt(centre, room.transform.rotation);
            for (var tick = 0; tick < 4; tick++)
                _director.Advance(1d / 90d, new TemporalInput(default, default, false, false, false, default));
            Assert.That(room.Encounter.State, Is.EqualTo(EncounterState.Cleared));
            Assert.That(room.Encounter.LivingEnemies, Is.Zero);

            Transform look = null;
            foreach (var child in shop.GetComponentsInChildren<Transform>(true))
                if (child.name == "InteractionPoint") { look = child; break; }
            Assert.That(look, Is.Not.Null);
            // The placement solver certifies the standing capsule exactly
            // 1.24m along this aisle. Point the camera within that grounded
            // frame; resetting the entire motor to a pitched orientation
            // relocates the eye and capsule, unlike ordinary mouse input.
            var approachFloor = shop.ApproachFloor;
            Assert.That(Vector3.ProjectOnPlane(approachFloor - shop.transform.position, room.transform.up).magnitude,
                Is.EqualTo(1.24f).Within(.02f));
            var capsule = _player.Capsule;
            var standOffset = capsule.height * Mathf.Abs(capsule.transform.lossyScale.y) * .5f + .02f;
            var pose = approachFloor + room.transform.up * standOffset;
            var basis = Quaternion.LookRotation(-shop.transform.forward, room.transform.up);
            _player.PlaceAt(pose, basis);
            var aim = Quaternion.Inverse(basis) * (look.position - _player.AimRay.origin).normalized;
            var yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            var pitch = -Mathf.Asin(aim.y) * Mathf.Rad2Deg;
            _player.CameraRig.Restore(new GravityCamera.Snapshot(basis, basis, basis, 1f, yaw, pitch));
            Physics.SyncTransforms();

            return shop;
        }

        private void OpenAimedShop(VendingShop shop)
        {
            var look = shop.transform.Find("MERIDIAN-Shift-Supply(Clone)");
            foreach (var child in look.GetComponentsInChildren<Transform>(true))
                if (child.name == "InteractionPoint") { look = child; break; }
            Assert.That(_route.InPassage, Is.True, "Quiet room clear must open its exit choices and authorize its vendor.");
            var ray = _player.AimRay;
            var fine = look.position - ray.origin;
            var depth = Vector3.Dot(ray.direction, fine);
            var lateral = (fine - ray.direction * depth).magnitude;
            var occluded = Physics.Raycast(ray.origin, fine.normalized, out var obstruction, fine.magnitude,
                1, QueryTriggerInteraction.Ignore);
            Assert.That(lateral, Is.LessThan(.05f), $"grounded socket ray; depth {depth}, origin {ray.origin}, socket {look.position}");
            Assert.That(occluded, Is.False, $"socket occluded by {obstruction.collider?.name} at {obstruction.point}; " +
                $"grounded eye {ray.origin}, interaction socket {look.position}, approach floor {shop.ApproachFloor}");
            _director.Advance(.04d, new TemporalInput(default, default, false, false, false,
                default, interactPressed: true));
            Assert.That(shop.Opened, Is.True,
                $"normal E interaction: player suspended {_player.Suspended}, alive {_director.HasLivingPlayer}, " +
                $"draft {_director.RewardSelection}, beatgun {_player.Combat.Weapon.HasBeatGun}, " +
                $"in passage {_route.InPassage}, hint {shop.Hint}, depth {depth}, lateral {lateral}, " +
                $"hud {Object.FindAnyObjectByType<PlaygroundHud>(FindObjectsInactive.Include)}");
            Assert.That(_director.VendingOpen, Is.True);
            Assert.That(_director.CanDamageWorld, Is.False);
        }

        [UnityTest]
        public IEnumerator FullHealthAndEnergyStillPurchaseDistinctRealSpheresWithoutConsumingThem()
        {
            yield return MandatoryAt(16);
            var room = _route.ActiveRoom;
            var shop = AimAtMandatoryShop();
            var build = _route.Progression.Build;
            Assert.That(build.CreditCoinOnce(90L << 32, 80), Is.True);
            _player.Combat.Health.Restore(_player.Combat.Health.Maximum);
            _director.Energy.Recharge();
            var hp = _player.Combat.Health.PreciseCurrent;
            var energy = _director.Energy.Current;
            OpenAimedShop(shop);
            try
            {
                Assert.That(shop.TryBuy(3, out var first), Is.True, first);
                Assert.That(_player.Combat.Health.PreciseCurrent, Is.EqualTo(hp),
                    "Checkout dispenses a physical sphere; no health is granted directly.");
                Assert.That(build.Coins, Is.EqualTo(40));
                Assert.That(shop.TryBuy(3, out _), Is.False);
                var hpFlight = FindFlight(room, "HP Sphere");
                Assert.That(hpFlight, Is.Not.Null);
                var limit = Time.realtimeSinceStartup + 3f;
                while (!hpFlight.Settled && Time.realtimeSinceStartup < limit) yield return new WaitForFixedUpdate();
                Assert.That(hpFlight.Settled, Is.True);
                Assert.That(shop.TryBuy(4, out var second), Is.True, second);
                Assert.That(_director.Energy.Current, Is.EqualTo(energy));
                Assert.That(build.Coins, Is.Zero);
                var orbFlight = FindFlight(room, "Chrono Orb");
                Assert.That(orbFlight, Is.Not.Null);
                limit = Time.realtimeSinceStartup + 3f;
                while (!orbFlight.Settled && Time.realtimeSinceStartup < limit) yield return new WaitForFixedUpdate();
                Assert.That(orbFlight.Settled, Is.True);
                Assert.That(Vector3.Distance(hpFlight.transform.position, orbFlight.transform.position), Is.GreaterThan(.85f));
            }
            finally { shop.Close(); }
            Assert.That(_player.Suspended, Is.False);
            Assert.That(room.GetComponentsInChildren<VendingEjection>(true).Length, Is.EqualTo(2));
        }

        [Test]
        public void ImportedCreditFacesItsViewerAndRetainsLimeEnamel()
        {
            var holder = new GameObject("Coin import QA");
            try
            {
                var spin = MeridianCreditModel.Attach(holder.transform);
                Assert.That(spin, Is.Not.Null, "The approved token FBX must import, not the procedural fallback.");
                var renders = spin.GetComponentsInChildren<MeshRenderer>(true);
                Assert.That(renders.Length, Is.EqualTo(4));
                var bounds = renders[0].bounds;
                for (var index = 1; index < renders.Length; index++) bounds.Encapsulate(renders[index].bounds);
                Assert.That(bounds.size.x, Is.GreaterThan(bounds.size.z * 4f));
                Assert.That(bounds.size.y, Is.GreaterThan(bounds.size.z * 4f), "Token must face its upright billboarding parent.");
                var materials = new System.Collections.Generic.List<Material>();
                foreach (var renderer in renders) materials.AddRange(renderer.sharedMaterials);
                var enamel = materials.Find(x => x != null && x.name.Contains("acid-yellow denomination enamel"));
                Assert.That(enamel, Is.Not.Null);
                Assert.That(enamel.IsKeywordEnabled("_EMISSION"), Is.True);
                var emission = enamel.GetColor("_EmissionColor");
                Assert.That(emission.r, Is.GreaterThan(emission.b * 4f));
                Assert.That(emission.g, Is.GreaterThan(emission.b * 4f));
            }
            finally { Object.DestroyImmediate(holder); }
        }

        private static VendingEjection FindFlight(RoomRuntime room, string label)
        {
            foreach (var flight in room.GetComponentsInChildren<VendingEjection>(true))
                if (flight.name == label) return flight;
            return null;
        }

        [UnityTest]
        public IEnumerator RealEjectionLeavesNamedSocketWithOutboundVelocityAndSettlesAtReservedSpot()
        {
            var prefab = Resources.Load<GameObject>(VendingShop.ModelPath);
            Assert.That(prefab, Is.Not.Null);
            var art = Object.Instantiate(prefab, new Vector3(99f, 20f, 99f), Quaternion.identity);
            try
            {
                Transform socket = null, approach = null;
                foreach (var node in art.GetComponentsInChildren<Transform>(true))
                {
                    if (node.name == "DispenseOrigin") socket = node;
                    if (node.name == "InteractionPoint") approach = node;
                }
                Assert.That(socket, Is.Not.Null);
                Assert.That(approach, Is.Not.Null);
                var outward = Vector3.ProjectOnPlane(approach.position - art.transform.position, Vector3.up).normalized;
                Assert.That(outward.sqrMagnitude, Is.GreaterThan(.9f));
                var landing = art.transform.position + outward * 1.52f + Vector3.up * .52f;
                var pickup = new GameObject("Real purchased sphere QA");
                try
                {
                    Assert.That(VendingEjection.CanLaunch(socket.position, landing, null), Is.True);
                    var flight = VendingEjection.Launch(pickup, socket.position, landing, null, _player.Capsule, false);
                    Assert.That(flight.Settled, Is.False);
                    Assert.That(pickup.transform.position, Is.EqualTo(socket.position));
                    Assert.That(Vector3.Dot(flight.FirstVelocity, outward), Is.GreaterThan(1.0f));
                    Assert.That(pickup.GetComponent<SphereCollider>().enabled, Is.True);
                    Assert.That(pickup.GetComponent<Rigidbody>().isKinematic, Is.False);
                    yield return new WaitForFixedUpdate();
                    var until = Time.realtimeSinceStartup + 3f;
                    while (!flight.Settled && Time.realtimeSinceStartup < until) yield return new WaitForFixedUpdate();
                    Assert.That(flight.Settled, Is.True);
                    Assert.That(Vector3.Distance(landing, pickup.transform.position), Is.LessThan(.03f));
                }
                finally { Object.Destroy(pickup); }
            }
            finally { Object.Destroy(art); }
        }
    }
}
#endif
