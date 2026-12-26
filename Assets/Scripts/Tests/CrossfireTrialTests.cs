using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class CrossfireTrialTests
    {
        private const string Path = "Assets/Scenes/BH01 - Cross Index.unity";

        [Test]
        public void EveryRoofVolleyLeavesAWalkableCenterAisle()
        {
            for (int n = 0; n < 2; n++)
                for (int wave = 0; wave < 3; wave++)
                    for (int lane = 0; lane < CrossfireTrial.Rays; lane++)
                    {
                        var bolt = CrossfireTrial.Bolt(n, new Vector3(n == 0 ? -3.4f : 3.4f, 4.65f, 8f), lane, wave);
                        Assert.That(Mathf.Abs(bolt.origin.x) - CrossfireTrial.BoltRadius, Is.GreaterThan(1.25f));
                        Assert.That(bolt.direction.x, Is.Zero);
                    }
        }

        [Test]
        public void OptInArenaExistsAndIsNotInCampaignBuild()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(Path), Is.Not.Null, "Missing playable BH01 scene");
            Assert.That(System.Array.Exists(EditorBuildSettings.scenes, scene => scene.path == Path), Is.False);
        }
    }
}
