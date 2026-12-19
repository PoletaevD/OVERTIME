using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class AnnexPlantTests
    {
        [TestCase("Press",6)]
        [TestCase("Reclaim",8)]
        public void ArticulatedAxlesAndDirectionalFoley(string name, int parts)
        {
            var model = Resources.Load<GameObject>("Annex/" + name);
            Assert.That(AnnexPlant.ValidModel(model, name), Is.True);
            var meshes = model.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(meshes.Length, Is.EqualTo(parts));
            Assert.That(meshes.Sum(m => (long)m.sharedMesh.GetIndexCount(0) / 3), Is.InRange(9000L, 14000L));
            var cues = name == "Press" ? new[] { "PressLead", "PressRoll", "PressContact", "PlantBrake" } :
                new[] { "ReclaimLead", "ReclaimWake", "ReclaimRoll", "ReclaimJam", "ReclaimSeal" };
            foreach (var id in cues)
            {
                var clip = Resources.Load<AudioClip>("Annex/" + id);
                Assert.That(clip, Is.Not.Null, id);
                Assert.That(clip.channels, Is.EqualTo(1));
                Assert.That(clip.length, Is.InRange(.24f, 1.05f));
            }
        }

        [Test]
        public void BothBranchesTeachTheSameOrderWithoutFirstActBossOrTransferSpawns()
        {
            var rooms = AssetDatabase.FindAssets("t:RoomDefinition", new[] { "Assets/Prefabs/Security Route/Rooms" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<RoomDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(r => r != null).ToArray();
            var boss = rooms.Single(r => r.Category == RoomCategory.Executor);
            var library = rooms.Where(r => r != boss).ToArray();
            for (var seed = 0; seed < 42; ++seed)
            {
                var campaign = new MeridianCampaign();
                var plan = campaign.Compose(new RouteGenerator(seed, library, boss).Generate(), library, seed);
                try
                {
                    for (var depth = 0; depth < plan.Count; ++depth)
                    foreach (var node in plan.At(depth))
                    {
                        var role = SecurityEnemy.PlantFor(node, seed);
                        if (depth is not (10 or 12 or 13 or 15))
                        {
                            Assert.That(role, Is.EqualTo(AnnexDuty.None), node.Room.Id);
                            continue;
                        }
                        Assert.That(node.Deck, Is.EqualTo(2));
                        if (depth == 10) Assert.That(role, Is.EqualTo(AnnexDuty.Press));
                        if (depth == 12) Assert.That(role, Is.EqualTo(AnnexDuty.Reclaim));
                        Assert.That(node.Room.Variants[node.Variant].Markers.Count(i =>
                            node.Room.Prefab.Markers[i].Enemy.Kind == SecurityEnemyKind.Guard), Is.GreaterThanOrEqualTo(2));
                    }
                }
                finally
                {
                    foreach (var n in Enumerable.Range(9, plan.Count - 9).SelectMany(i => plan.At(i)))
                        Object.DestroyImmediate(n.Room);
                    Object.DestroyImmediate(campaign.LegacyRegistrar);
                }
            }
        }
    }
}
