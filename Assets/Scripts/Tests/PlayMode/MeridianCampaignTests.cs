using System.Collections.Generic;
using System.Linq;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class MeridianCampaignTests
    {
        [UnityTest]
        public IEnumerator ChecksumGateHintsAtTheBroadcastWithoutAdvertisingAnotherSupplyRoom()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var owner = director.ControlledPlayer;
            owner.enabled = false;
            owner.CameraRig.ReducedMotion = true;
            Assert.That(route.DebugTravelCampaign(route.RoomCount - 2, 0), Is.True);
            var deadline = Time.realtimeSinceStartup + 10f;
            while (route.Transferring && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(route.Transferring, Is.False);
            Assert.That(route.CurrentNode.Room.Id, Is.EqualTo("annex-seal"));
            StringAssert.DoesNotContain("Registrar", route.CurrentNode.Room.Description);
            Assert.That(route.RouteOptions.Single().Room.Id, Is.EqualTo(DeadAirArena.RoomId));
            var room = route.ActiveRoom.transform;
            owner.PlaceAt(room.TransformPoint(new Vector3(0f, .89f, 4.15f)), room.rotation);
            Physics.SyncTransforms();
            director.Advance(0d, default);
            director.Advance(0d, default);
            Assert.That(route.Passage, Is.Not.Null);
            var sign = route.Passage.transform.Find("Reward Sign");
            var label = sign.Find("Reward").GetComponent<TMPro.TMP_Text>();
            label.ForceMeshUpdate();
            Assert.That(label.text, Is.EqualTo("MERIDIAN\nSIGNAL LOST"));
            Assert.That(label.textInfo.lineCount, Is.EqualTo(2));
            Assert.That(label.isTextOverflowing, Is.False);
            Assert.That(sign.Find("Reward Icon"), Is.Null);
        }

        [UnityTest]
        public IEnumerator SixtyFourSeedsYieldUniqueReachableRoomChoicesAndTwoDifferentFinales()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var library = route.DebugLibrary;
            var executor = route.Plan.At(MeridianCampaign.SecurityLength - 1)[0].Room;
            var signatures = new HashSet<string>();
            for (int seed = -32; seed < 32; seed++)
            {
                using var scope = new MeridianCampaign();
                using var mirror = new MeridianCampaign();
                var original = new RouteGenerator(seed, library, executor).Generate();
                var plan = scope.Compose(original, library, seed);
                Assert.That(original.Count, Is.EqualTo(6));
                Assert.That(plan.Count, Is.EqualTo(18));
                Assert.That(plan.At(8)[0].Room, Is.SameAs(executor));
                Assert.That(plan.At(9)[0].Room.Id, Is.EqualTo("annex-intake"));
                Assert.That(plan.At(17)[0].Room.Id, Is.EqualTo(DeadAirArena.RoomId));
                Assert.That(plan.At(10).Count, Is.EqualTo(2));
                Assert.That(plan.At(12).Count, Is.EqualTo(2));
                var visited = new HashSet<string>();
                var ids = new HashSet<int>();
                for (int i=0; i<plan.Count; i++)
                {
                    foreach (var node in plan.At(i))
                    {
                        Assert.That(node.Deck, Is.EqualTo(i < 9 ? 1 : 2));
                        Assert.That(node.Depth, Is.EqualTo(i+1));
                        Assert.That(visited.Add(node.Room.Id), Is.True);
                        Assert.That(ids.Add(node.Id), Is.True);
                        Assert.That(node.Room.Prefab.SocketOpening, Is.EqualTo(plan.At(0)[0].Room.Prefab.SocketOpening));
                        Assert.That(node.Variant, Is.InRange(0, node.Room.Variants.Length-1));
                        if (node.Room != executor)
                            Assert.That(node.Room.Variants[node.Variant].Markers.Length == 0, Is.EqualTo(node.Room.IsQuiet));
                    }
                }
                string Key(RoutePlan p) => string.Join("|", Enumerable.Range(0,p.Count).SelectMany(i => p.At(i))
                    .Select(n => $"{n.Id}:{n.Room.Id}:{n.Variant}:{n.Reward}"));
                string key = Key(plan);
                Assert.That(Key(mirror.Compose(new RouteGenerator(seed,library,executor).Generate(),library,seed)), Is.EqualTo(key));
                signatures.Add(key);
                if (seed % 8 == 0) yield return null;
            }
            Assert.That(signatures.Count, Is.GreaterThan(48));
        }
    }
}
