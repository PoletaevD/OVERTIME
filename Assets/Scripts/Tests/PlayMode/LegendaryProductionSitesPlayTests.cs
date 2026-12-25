#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Obj=UnityEngine.Object;

namespace Overtime.Tests
{
    // Same physical acquisition checks with the release gate off or on.
    // Debug selects a real campaign seed and room; production rolls, payment and pickup are not overridden.
    public sealed class LegendaryProductionSitesPlayTests
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const int VendorDepth = MeridianCampaign.SecurityLength + MeridianCampaign.AnnexLength - 2;
        private SectorRoute _route;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private WeaponDefinition[] _weapons;
        private string _oldRisk;

        [UnitySetUp] public IEnumerator Start()
        {
            _oldRisk = Environment.GetEnvironmentVariable("OVERTIME_RISK_DOORS");
            Environment.SetEnvironmentVariable("OVERTIME_RISK_DOORS",null);
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            Bind();
        }

        [TearDown] public void End() => Environment.SetEnvironmentVariable("OVERTIME_RISK_DOORS",_oldRisk);

        private void Bind()
        {
            _route=Obj.FindAnyObjectByType<SectorRoute>();
            _director=Obj.FindAnyObjectByType<TemporalDirector>();
            _player=_director.ControlledPlayer;
            _player.enabled=false;
            _weapons=(WeaponDefinition[])typeof(SectorRoute).GetField("_lootDefinitions",Instance).GetValue(_route);
            Assert.That(_weapons,Has.Length.EqualTo(10));
        }

        [UnityTest]
        public IEnumerator NaturallyRolledVendorRetainsQuoteThroughReopenAndPaysOnceForExactPhysicalItem()
        {
            var seed=FindSeed(true);
            yield return Enter(seed,VendorDepth);
            var room=_route.ActiveRoom;
            var shop=room.GetComponentInChildren<VendingShop>();
            Assert.That(shop,Is.Not.Null);
            var stock=Enumerable.Range(0,2).Select(shop.GetRow).ToArray();
            Assert.That(stock.Count(r=>r.Weapon.Rarity==WeaponRarity.Legendary),Is.EqualTo(LegendaryArmory.LootEnabled?1:0));
            var index=LegendaryArmory.LootEnabled?Array.FindIndex(stock,r=>r.Weapon.Rarity==WeaponRarity.Legendary):0;
            var quote=stock[index];
            var prices=Resources.Load<VendingPriceTable>(VendingPriceTable.ResourcePath);
            Assert.That(quote.Price,Is.EqualTo(prices.WeaponPrice(quote.Weapon.Rarity)));
            if(LegendaryArmory.LootEnabled)
            {
                Assert.That(quote.Price,Is.EqualTo(240));
            }
            Step(interact:true);
            Assert.That(shop.Opened,Is.False,"A real unopened or uncleared shop must not accept E.");
            Activate(room);
            Assert.That(room.Encounter.State,Is.EqualTo(EncounterState.Cleared));
            var anchor=shop.GetComponentsInChildren<Transform>(true).Single(x=>x.name=="InteractionPoint");
            var standing=shop.ApproachFloor+room.transform.up*(_player.Capsule.height*.5f+.02f);
            PlaceAndLook(standing,anchor.position,Quaternion.LookRotation(-shop.transform.forward,room.transform.up));
            var build=_route.Progression.Build;
            Assert.That(build.Coins,Is.Zero);
            Assert.That(build.CreditCoinOnce(8321L<<32,quote.Price-1),Is.True);
            Step(interact:true);
            Assert.That(shop.Opened,Is.True,shop.Hint);
            var view=Obj.FindAnyObjectByType<VendingShopHud>();
            Assert.That(view,Is.Not.Null);
            typeof(VendingShopHud).GetMethod("Pick",Instance).Invoke(view,new object[]{index});
            var label=(TMPro.TMP_Text)typeof(VendingShopHud).GetField("_price",Instance).GetValue(view);
            var copy=(TMPro.TMP_Text)typeof(VendingShopHud).GetField("_selectionCopy",Instance).GetValue(view);
            Assert.That(label.text,Does.Contain(quote.Price.ToString()));
            if(LegendaryArmory.LootEnabled)
                Assert.That(copy.text,Does.Contain(LegendaryArmory.Name(quote.Weapon.Signature)));
            Assert.That(shop.TryBuy(index,out _),Is.False);
            Assert.That(build.Coins,Is.EqualTo(quote.Price-1));
            Assert.That(shop.GetRow(index).Sold,Is.False);
            shop.Close();
            Step();Step(interact:true);
            Assert.That(shop.Opened,Is.True,shop.Hint);
            Assert.That(shop.GetRow(index).Weapon,Is.SameAs(quote.Weapon));
            Assert.That(shop.GetRow(index).Price,Is.EqualTo(quote.Price));
            Assert.That(build.CreditCoinOnce(8322L<<32,1),Is.True);
            Assert.That(shop.TryBuy(index,out var receipt),Is.True,receipt);
            Assert.That(build.Coins,Is.Zero);
            Assert.That(shop.GetRow(index).Sold,Is.True);
            Assert.That(shop.TryBuy(index,out _),Is.False);
            Assert.That(build.Coins,Is.Zero);
            Assert.That(FindDrop(quote.Weapon.InstanceId).item,Is.SameAs(quote.Weapon));
            var flight=room.GetComponentsInChildren<VendingEjection>(true).Single();
            var until=Time.realtimeSinceStartup+4f;
            while(!flight.Settled && Time.realtimeSinceStartup<until)yield return null;
            Assert.That(flight.Settled,Is.True);
            shop.Close();
            var spawned=FindDrop(quote.Weapon.InstanceId);
            Assert.That(spawned.item,Is.SameAs(quote.Weapon));
            Collect(spawned.node);
            Assert.That(_route.Weapon.Instance(0)==quote.Weapon||_route.Weapon.Instance(1)==quote.Weapon,Is.True);
            Assert.That(FindDrop(quote.Weapon.InstanceId).item,Is.Null);
            TestContext.WriteLine($"seed={seed}; room={_route.CurrentNode.Id}; shelf={index}; price={quote.Price}; item={quote.Weapon.InstanceId}; signature={quote.Weapon.Signature}");
        }

        [UnityTest]
        public IEnumerator NaturallyRolledClearRewardUsesActualBranchAndOnlyOnePhysicalWeaponIsClaimable()
        {
            const int depth=2;
            var seed=FindSeed(false);
            yield return Enter(seed,depth);
            var room=_route.ActiveRoom;
            var node=_route.CurrentNode;
            var expected=new WeaponLootRoll().RollAcquisition(seed,node,_weapons,LegendaryAcquisition.FieldWeaponReward);
            Assert.That(expected.Count(x=>x.Rarity==WeaponRarity.Legendary),Is.EqualTo(LegendaryArmory.LootEnabled?1:0));
            Assert.That(expected.Length,Is.EqualTo(2));
            foreach(var item in expected) Assert.That(FindDrop(item.InstanceId).item,Is.Null);
            Activate(room);
            Assert.That(room.Encounter.State,Is.EqualTo(EncounterState.Active));
            room.Encounter.DebugReleaseAll(); // skip only recruitment delay; production death/clear _not_ skipped
            EnemyCombatFixture.DefeatReadyEnemies(_director,room.Encounter);
            Step();
            Assert.That(room.Encounter.State,Is.EqualTo(EncounterState.Cleared));
            var picked=LegendaryArmory.LootEnabled?expected.Single(x=>x.Rarity==WeaponRarity.Legendary):expected[0];
            var other=expected.Single(x=>x.InstanceId!=picked.InstanceId);
            var drop=FindDrop(picked.InstanceId);
            Assert.That(drop.item,Is.Not.Null);
            Assert.That(drop.item.Signature,Is.EqualTo(picked.Signature));
            Assert.That(drop.item.Rarity,Is.EqualTo(picked.Rarity));
            Assert.That(FindDrop(other.InstanceId).item,Is.Not.Null);
            Collect(drop.node);
            Assert.That(_route.Weapon.Instance(0)==drop.item||_route.Weapon.Instance(1)==drop.item,Is.True);
            Assert.That(FindDrop(other.InstanceId).item,Is.Null,"Only one committed choice is awarded.");
            for(var i=0;i<32;i++) Step();
            Assert.That(FindDrop(picked.InstanceId).item,Is.Null);
            TestContext.WriteLine($"seed={seed}; room={node.Id}; item={drop.item.InstanceId}; signature={drop.item.Signature}");
        }

        private int FindSeed(bool vendor)
        {
            if(!LegendaryArmory.LootEnabled)return 41;
            int depth=vendor?VendorDepth:2;
            var executor=(RoomDefinition)typeof(SectorRoute).GetField("_executorChamber",Instance).GetValue(_route);
            for(int seed=1;seed<=1024;seed++)
            {
                using var campaign=new MeridianCampaign();
                var basePlan=new RouteGenerator(seed,_route.DebugLibrary,executor).Generate();
                var plan=campaign.Compose(basePlan,_route.DebugLibrary,seed);
                var node=plan.At(depth)[0];
                var derived=vendor?new RouteNode(200000+node.Id,node.Depth,node.Room,node.Variant,RoomReward.None,node.Deck):node;
                var rollSeed=vendor?unchecked(seed^node.Id*20887^0x4D455249):seed;
                var candidates=new WeaponLootRoll().RollAcquisition(rollSeed,derived,_weapons,vendor?LegendaryAcquisition.VendingOffer:LegendaryAcquisition.FieldWeaponReward);
                if(candidates.Length==2&&candidates.Any(x=>x.Rarity==WeaponRarity.Legendary))return seed;
            }
            Assert.Fail("No true production roll of a legendary in the bounded current-seed search.");
            return 0;
        }

        private IEnumerator Enter(int seed,int depth)
        {
            _route.Progression.DebugRestartWithSeed(seed);
            var old=_route;
            var end=Time.realtimeSinceStartup+25f;
            while(old && Time.realtimeSinceStartup<end)yield return null;
            Assert.That(old==null,Is.True,"Expected actual scene reload from debug seed.");
            yield return null;
            Bind();
            Assert.That(_route.Progression.Seed,Is.EqualTo(seed));
            Assert.That(_route.DebugTravelCampaign(depth,0),Is.True);
            end=Time.realtimeSinceStartup+12f;
            while(_route.Transferring && Time.realtimeSinceStartup<end) { Step();yield return null; }
            Assert.That(_route.Transferring,Is.False);
            Assert.That(_route.RoomIndex,Is.EqualTo(depth));
        }

        private void Activate(RoomRuntime room)
        {
            var bounds=room.Encounter.CombatZone.bounds;
            var centre=bounds.center;centre.y=room.Entry.position.y;
            _player.PlaceAt(centre,room.transform.rotation);
            for(var i=0;i<5;i++)Step();
        }

        private void PlaceAndLook(Vector3 centre,Vector3 point,Quaternion frame)
        {
            _player.PlaceAt(centre,frame);
            var direction=Quaternion.Inverse(frame)*(point-_player.AimRay.origin).normalized;
            var yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
            var pitch=-Mathf.Asin(direction.y)*Mathf.Rad2Deg;
            _player.CameraRig.Restore(new GravityCamera.Snapshot(frame,frame,frame,1f,yaw,pitch));
            Physics.SyncTransforms();
        }

        private (WeaponInstance item,GameObject node) FindDrop(int id)
        {
            var loot=_route.ActiveRoom.GetComponent<EncounterLoot>();
            var drops=(IEnumerable)typeof(EncounterLoot).GetField("_guns",Instance).GetValue(loot);
            foreach(var entry in drops)
            {
                var item=(WeaponInstance)entry.GetType().GetField("Instance",Instance).GetValue(entry);
                if(item.InstanceId==id)return(item,(GameObject)entry.GetType().GetField("Model",Instance).GetValue(entry));
            }
            return(default,default);
        }

        private void Collect(GameObject dropped)
        {
            var point=dropped.transform.position;
            var up=_route.ActiveRoom.transform.up;
            var basis=_route.ActiveRoom.transform.rotation;
            var angle=new[]{0f,90f,180f,270f};
            foreach(var a in angle)
            {
                var forward=Quaternion.AngleAxis(a,up)*(basis*Vector3.forward);
                var probe=point-forward*1.1f+up*.9f;
                if(!Physics.Raycast(probe,-up,out var floor,2.4f,1,QueryTriggerInteraction.Ignore))continue;
                var pos=floor.point+up*(_player.Capsule.height*.5f+.03f);
                if(Physics.CheckSphere(pos,.38f,1,QueryTriggerInteraction.Ignore))continue;
                PlaceAndLook(pos,point,Quaternion.LookRotation(forward,up));
                var delta=point-_player.AimRay.origin;
                if(delta.magnitude>3f||Physics.Raycast(_player.AimRay.origin,delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                Step();Step(interact:true);
                return;
            }
            Assert.Fail("No reachable unobstructed actual pickup stance beside the physical drop.");
        }

        private void Step(bool interact=false)=>_director.Advance(.05d,new TemporalInput(default,default,false,false,false,default(TemporalSelection),interactPressed:interact));
    }
}
#endif
