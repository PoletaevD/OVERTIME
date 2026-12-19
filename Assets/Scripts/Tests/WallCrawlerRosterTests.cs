using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Overtime.Tests
{
    public sealed class WallCrawlerRosterTests
    {
        private RoomDefinition[] _library;
        private RoomDefinition _executor;

        [SetUp]
        public void ReadAuthoredLibrary()
        {
            _library = AssetDatabase.FindAssets("t:RoomDefinition",new[] {"Assets/Prefabs/Security Route/Rooms"})
                .Select(guid=>AssetDatabase.LoadAssetAtPath<RoomDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(x=>x!=null)
                .ToArray();
            _executor = _library.Single(x=>x.Category==RoomCategory.Executor);
            _library = _library.Where(x=>x!=_executor).ToArray();
        }

        [Test]
        public void AuthoredCheckpointRemainsFirstWaveOnlyPoolExclusionForTheOriginalSpider()
        {
            var spider = WallCrawlerRoster.FindCampaignPrefab(_library);
            Assert.That(spider, Is.Not.Null);
            Assert.That(spider.Kind, Is.EqualTo(SecurityEnemyKind.WallCrawler));
            var authored = _library.Where(r=>r.Prefab.Markers.Any(s=>s.Enemy==spider)).ToArray();
            Assert.That(authored.Select(room=>room.Id),Is.EqualTo(new[]{"checkpoint"}));
            var checkpoint = authored[0];
            foreach (var encounter in checkpoint.Variants)
                Assert.That(encounter.Markers.Take(encounter.InitialActive).Count(i=>checkpoint.Prefab.Markers[i].Enemy==spider),
                    Is.EqualTo(1));
            Assert.That(WallCrawlerRoster.Eligible(new RouteNode(1,1,checkpoint,0,RoomReward.None,1)),Is.False);
        }

        [Test]
        public void MainAndBothBranchPoolsAreEligibleOnBothDecksOutsideTransfersAndBosses()
        {
            var seen = new HashSet<(int deck, string room)>();
            var branchDecks = new HashSet<int>();
            for (var seed = 0; seed < 24; seed++)
            {
                var campaign = new MeridianCampaign();
                var plan = campaign.Compose(new RouteGenerator(seed,_library,_executor).Generate(),_library,seed);
                try
                {
                    for (var depth = 0; depth < plan.Count; depth++)
                    {
                        var choices = plan.At(depth);
                        if (choices.Count > 1) branchDecks.Add(choices[0].Deck);
                        foreach (var node in choices)
                        {
                            var boss = node.Room.Category == RoomCategory.Executor || node.Room.Id is "annex-dead-air" or "annex-registrar";
                            var quiet = node.Room.IsQuiet || node.Room.Category == RoomCategory.Entry;
                            Assert.That(WallCrawlerRoster.Eligible(node),Is.EqualTo(!boss && !quiet),node.Room.Id);
                            if (!boss && !quiet)
                            {
                                seen.Add((node.Deck,node.Room.Id));
                                Assert.That(Enumerable.Range(-16,96).Count(s=>WallCrawlerRoster.Roll(node,s)),
                                    Is.InRange(9,53),node.Room.Id);
                            }
                        }
                    }
                }
                finally
                {
                    // The production campaign disposes via Destroy in Play. Its
                    // temporary definitions use DestroyImmediate in editor-only QA.
                    foreach (var room in Enumerable.Range(0,plan.Count).SelectMany(plan.At)
                                 .Where(node=>node.Deck==2).Select(node=>node.Room).Distinct())
                        UnityEngine.Object.DestroyImmediate(room);
                    UnityEngine.Object.DestroyImmediate(campaign.LegacyRegistrar);
                }
            }

            Assert.That(branchDecks,Is.EquivalentTo(new[]{1,2}));
            Assert.That(seen.Count(x=>x.deck==1),Is.GreaterThanOrEqualTo(13));
            Assert.That(seen.Count(x=>x.deck==2),Is.EqualTo(8));
        }

        [Test]
        public void FixedSeedIsStableAndWeightsFavorLaterFloorWithoutFillingEveryRoom()
        {
            var cargo = _library.Single(x=>x.Id=="cargo");
            var deck1 = new RouteNode(1,3,cargo,0,RoomReward.AmmunitionCache,1);
            // Same semantic room and variant, so choosing the other door or
            // changing reward/order cannot reroll this encounter.
            var otherDoor = new RouteNode(1003,5,cargo,0,RoomReward.ChronoCache,1);
            var deck2 = new RouteNode(200,13,cargo,0,RoomReward.ChronoCache,2);
            var hits1=0;
            var hits2=0;
            for (var seed=-2048; seed<2048; seed++)
            {
                var a=WallCrawlerRoster.Roll(deck1,seed);
                Assert.That(a,Is.EqualTo(WallCrawlerRoster.Roll(otherDoor,seed)));
                if (a) hits1++;
                if (WallCrawlerRoster.Roll(deck2,seed)) hits2++;
            }

            Assert.That(hits1/4096f,Is.InRange(.22f,.28f));
            Assert.That(hits2/4096f,Is.InRange(.30f,.36f));
        }

        [Test]
        public void OrdinaryGroundRolesWorkWithoutGuardsAndNoReservedReaderOrWardIsReplaced()
        {
            Assert.That(WallCrawlerRoster.CandidateRank(SecurityEnemyKind.Guard,false,true),Is.Zero);
            Assert.That(WallCrawlerRoster.CandidateRank(SecurityEnemyKind.Auditor,false,true),Is.GreaterThan(0));
            Assert.That(WallCrawlerRoster.CandidateRank(SecurityEnemyKind.Enforcer,false,true),
                Is.LessThan(WallCrawlerRoster.CandidateRank(SecurityEnemyKind.Drone,false,true)));
            Assert.That(WallCrawlerRoster.CandidateRank(SecurityEnemyKind.Drone,false,true),Is.LessThan(int.MaxValue));
            Assert.That(WallCrawlerRoster.CandidateRank(SecurityEnemyKind.Guard,true,true),Is.EqualTo(int.MaxValue));
            Assert.That(WallCrawlerRoster.CandidateRank(SecurityEnemyKind.Auditor,true,true),Is.EqualTo(int.MaxValue));
            Assert.That(WallCrawlerRoster.CandidateRank(SecurityEnemyKind.WallCrawler,false,true),Is.EqualTo(int.MaxValue));
        }
    }
}
