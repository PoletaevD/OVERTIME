#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DeadAirBeatSpidersPlayTests
    {
        [UnityTest]
        public IEnumerator FinalCampaignRoomHasNoRegisteredOrInstantiatedSpiderAdds()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            player.enabled = false;
            director.ExecutorTestInvulnerable = true;
            Assert.That(route.DebugTravelCampaign(route.RoomCount - 1, 0), Is.True);
            while (route.Transferring) yield return null;
            DeadAirWalkIn.FromRoomEntry(director, route, player);
            var boss = route.Current.DeadAir;
            Assert.That(boss.Spiders, Is.Null);
            foreach(var actor in director.WorldActors)
            {
                Assert.That(actor,Is.Not.Null);
                Assert.That(actor is DeadAirBeatSpiders,Is.False);
            }
            Assert.That(boss.GetComponentsInChildren<DeadAirBeatSpiders>(true),Is.Empty);
            Assert.That(boss.GetComponentsInChildren<SecurityEnemy>(true)
                .Any(enemy=>enemy.Kind==SecurityEnemyKind.WallCrawler),Is.False);
        }
    }
}
#endif
