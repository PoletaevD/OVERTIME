#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class WallCrawlerCampaignPlayTests
    {
        [UnityTest]
        public IEnumerator CampaignFirstDeckMainRoomActuallyInstantiatesOneForTheSelectedWeightedRoom()
            => CheckRoute(1,false);

        [UnityTest]
        public IEnumerator CampaignAnnexBranchActuallyInstantiatesOneWithoutAddingWaveSlots()
            => CheckRoute(2,true);

        [UnityTest]
        public IEnumerator SpoolSeedTwoDeploysPressAndCrawlerWithoutTakingWardsSocket()
            => CheckRoute(2, true, 2, 10, 1, "annex-spool");

        [UnityTest]
        public IEnumerator VaultSeedThreeDeploysReclaimAndCrawlerAlongsideTheFlightSpecialist()
            => CheckRoute(2, true, 3, 12, 1, "annex-vault");

        private static IEnumerator CheckRoute(int deck,bool requireBranch, int desiredSeed = 0,
            int depth = -1, int branch = -1, string identity = "")
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var library = (RoomDefinition[])typeof(SectorRoute).GetField("_library",fields).GetValue(route);
            var executor = (RoomDefinition)typeof(SectorRoute).GetField("_executorChamber",fields).GetValue(route);

            // Compute a real authored route with a matching weighted roll. Do
            // not inject a prefab/roster or call TryPick from the test.
            for (var seed=0; seed<96 && depth<0; seed++)
            {
                using var campaign = new MeridianCampaign();
                var plan = campaign.Compose(new RouteGenerator(seed,library,executor).Generate(),library,seed);
                for (var i=0; i<plan.Count && depth<0; i++)
                {
                    var choices = plan.At(i);
                    if ((choices.Count > 1) != requireBranch) continue;
                    for (int j=0; j<choices.Count; j++)
                    {
                        var node = choices[j];
                        if (node.Deck!=deck || !WallCrawlerRoster.Roll(node,seed)) continue;
                        // Aim the real instantiation fixture at routes with well-
                        // established normal ground lanes, not a bug-dependent spawn.
                        if (deck==1 && node.Room.Id is not ("cargo" or "transit" or "processing" or "inspection-maze")) continue;
                        if (deck==2 && node.Room.Id is not ("annex-index" or "annex-spool")) continue;
                        desiredSeed = seed;
                        depth = i;
                        branch = j;
                        identity = node.Room.Id;
                        break;
                    }
                }
            }
            Assert.That(depth,Is.GreaterThan(0));

            route.Progression.DebugRestartWithSeed(desiredSeed);
            for (var frame=0; frame<160; frame++)
            {
                yield return null;
                var current = Object.FindAnyObjectByType<SectorRoute>();
                if (current!=null && current!=route && current.Progression.Seed==desiredSeed)
                {
                    route=current;
                    break;
                }
            }
            Assert.That(route,Is.Not.Null);
            Assert.That(route.Progression.Seed,Is.EqualTo(desiredSeed));
            var player=Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            player.enabled=false;
            player.CameraRig.ReducedMotion=true;
            Assert.That(route.CurrentNode.Room.Id,Is.EqualTo("checkpoint"));
            Assert.That(route.Current.Enemies.Count(e=>e.Kind==SecurityEnemyKind.WallCrawler),Is.EqualTo(1));

            Assert.That(route.DebugTravelCampaign(depth,branch),Is.True);
            while(route.Transferring) yield return null;
            var nodeNow=route.CurrentNode;
            Assert.That(nodeNow.Room.Id,Is.EqualTo(identity));
            Assert.That(WallCrawlerRoster.Roll(nodeNow, desiredSeed), Is.True, "Keep the original weighted rule.");
            var active=route.Current.Enemies;
            var variant=nodeNow.Room.Variants[nodeNow.Variant];
            var plant = SecurityEnemy.PlantFor(nodeNow, desiredSeed);
            if (plant != AnnexDuty.None)
                Assert.That(active.Count(e => e.Duty == plant), Is.EqualTo(1), $"{identity} still has its ground specialist.");
            var flyer = SecurityEnemy.SpecialistFor(nodeNow, desiredSeed);
            if (flyer != AnnexDuty.None)
                Assert.That(active.Count(e => e.Duty == flyer), Is.EqualTo(1), $"{identity} still has its aerial specialist.");
            if (identity is "annex-spool" or "annex-vault")
                Assert.That(active.Count(e => e.Duty == AnnexDuty.Ward), Is.EqualTo(1));
            Assert.That(active.Length,Is.EqualTo(variant.Markers.Length),"A substitution must not add bodies or alter wave size.");
            Assert.That(active.Skip(variant.OriginalCount).All(e => e.Duty == AnnexDuty.None && !e.IsReturnToSender),
                "Extra bodies must not create new specialist assignments.");
            var crawler=active.Single(e=>e.Kind==SecurityEnemyKind.WallCrawler);
            Assert.That(crawler.Duty,Is.EqualTo(AnnexDuty.None));
            var expectedIds = variant.Markers.Select((marker, index) => nodeNow.Id * 10000 + nodeNow.Variant * 100 +
                (index < variant.OriginalCount ? marker : nodeNow.Room.Prefab.Markers.Length + index - variant.OriginalCount) + 1);
            Assert.That(active.Select(e => ((ICombatDamageable)e).RewardId), Is.EqualTo(expectedIds),
                "A spider changes its species, not which authored socket was paid or deployed.");
            Assert.That(crawler.HasClearDeployment(player.transform.position),Is.True,"The instantiated spider must have an unobstructed ground deployment.");
            Assert.That(Physics.Raycast(crawler.transform.position,-crawler.transform.up,out var support,.62f,crawler.GeometryMask,QueryTriggerInteraction.Ignore),Is.True);
            Assert.That(support.distance,Is.EqualTo(WallCrawlerNavigation.Clearance).Within(.025f));

            var roomFrame = route.ActiveRoom.transform;
            player.PlaceAt(roomFrame.TransformPoint(new Vector3(0f,.89f,4.15f)),roomFrame.rotation);
            Physics.SyncTransforms();
            director.Advance(0d,default);
            Assert.That(route.Current.State,Is.EqualTo(EncounterState.Active));
            if (System.Array.IndexOf(active,crawler)<variant.InitialActive)
                Assert.That(crawler.EncounterReady,Is.True);
            else
                Assert.That(crawler.EncounterReady,Is.False,"A later-wave spider still uses its authored reinforcement slot.");
        }
    }
}
#endif
