using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class AnnexAirTests
    {
        [TestCase("Carbon")]
        [TestCase("Surety")]
        public void ImportedRigHasRegistrationArticulatedMeshAndMonoAlerts(string id)
        {
            var model = Resources.Load<GameObject>("Annex/" + id);
            Assert.That(AnnexMachine.Validate(model, id), Is.True, id);
            var triangles = model.GetComponentsInChildren<MeshFilter>(true).Sum(m => (long)m.sharedMesh.GetIndexCount(0) / 3);
            Assert.That(triangles, Is.InRange(5000L, 7500L));
            foreach (var clipName in new[] { id + "Lead", id + "Seal", "Interrupt" })
            {
                var clip = Resources.Load<AudioClip>("Annex/" + clipName);
                Assert.That(clip, Is.Not.Null, clipName);
                Assert.That(clip.channels, Is.EqualTo(1));
                Assert.That(clip.length, Is.InRange(.24f, .6f));
            }
        }

        [Test]
        public void BothBranchesTeachCarbonThenSuretyWithoutAFirstDeckLobbyOrBossAssignment()
        {
            var rooms = AssetDatabase.FindAssets("t:RoomDefinition", new[] { "Assets/Prefabs/Security Route/Rooms" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<RoomDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(r => r != null).ToArray();
            var executor = rooms.Single(r => r.Category == RoomCategory.Executor);
            var library = rooms.Where(r => r != executor).ToArray();
            var seen = new HashSet<string>();
            for (var seed = 0; seed < 32; seed++)
            {
                var campaign = new MeridianCampaign();
                var plan = campaign.Compose(new RouteGenerator(seed, library, executor).Generate(), library, seed);
                try
                {
                    Assert.That(plan.Count, Is.EqualTo(18));
                    for (var depth = 0; depth < plan.Count; depth++)
                    foreach (var node in plan.At(depth))
                    {
                        var role = SecurityEnemy.SpecialistFor(node, seed);
                        if (depth < 10 || depth >= 16)
                        {
                            Assert.That(role, Is.EqualTo(AnnexDuty.None), node.Room.Id);
                            continue;
                        }
                        Assert.That(node.Deck, Is.EqualTo(2));
                        Assert.That(role is AnnexDuty.Carbon or AnnexDuty.Surety, Is.True, node.Room.Id);
                        if (depth == 10) Assert.That(role, Is.EqualTo(AnnexDuty.Carbon));
                        if (depth == 11) Assert.That(role, Is.EqualTo(AnnexDuty.Surety));
                        var variant = node.Room.Variants[node.Variant];
                        var aircraft = variant.Markers.Count(i => node.Room.Prefab.Markers[i].Enemy.Kind == SecurityEnemyKind.Drone);
                        Assert.That(aircraft, Is.GreaterThanOrEqualTo(2), node.Room.Id + ": permit even an aerial crawler substitution");
                        seen.Add(node.Room.Id);
                    }
                }
                finally
                {
                    foreach (var room in Enumerable.Range(0, plan.Count).SelectMany(plan.At)
                                 .Where(node => node.Deck == 2).Select(node => node.Room).Distinct())
                        Object.DestroyImmediate(room);
                    Object.DestroyImmediate(campaign.LegacyRegistrar);
                }
            }
            Assert.That(seen.Count, Is.EqualTo(8));
        }
    }
}
