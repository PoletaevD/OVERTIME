#if UNITY_EDITOR
using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class EncounterEmergencyAccountingPlayTests
    {
        [UnityTest]
        public IEnumerator StructurallyImpossibleReserveSlotCannotInventAKillOrLockTheExit()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var old = Object.FindAnyObjectByType<SectorRoute>();
            old.Progression.DebugRestartWithSeed(41);
            SectorRoute route = null;
            for (var n = 0; n < 180; n++)
            {
                yield return null;
                route = Object.FindAnyObjectByType<SectorRoute>();
                if (route != null && route != old && route.Progression.Seed == 41) break;
            }
            Assert.That(route, Is.Not.Null);
            Assert.That(route.Progression.Seed, Is.EqualTo(41));
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            player.enabled = false;
            player.CameraRig.ReducedMotion = true;
            director.ExecutorTestInvulnerable = true;
            Assert.That(route.DebugTravelCampaign(12, 0), Is.True);
            var timeout = Time.realtimeSinceStartup + 10f;
            while (route.Transferring && Time.realtimeSinceStartup < timeout)
            {
                director.Advance(.05d, default);
                yield return null;
            }
            Assert.That(route.Transferring, Is.False);
            var room = route.ActiveRoom;
            var fight = room.Encounter;
            var wave = route.CurrentNode.Room.Variants[route.CurrentNode.Variant];
            var slot = wave.InitialActive;
            var actor = fight.Enemies[slot];
            var combat = fight.CombatZone.bounds;
            var baseline = route.EnemiesDefeated;

            var blocker = new GameObject("QA / fully obstructed arena");
            var wall = blocker.AddComponent<BoxCollider>();
            blocker.transform.position = combat.center;
            wall.size = combat.size + Vector3.one * 3f;
            blocker.SetActive(false);

            var escape = new GameObject("QA / safe observation floor outside all spawn poses");
            var landing = escape.AddComponent<BoxCollider>();
            landing.size = new Vector3(30f, .4f, 35f);
            var playerSeat = room.Entry.position - room.Entry.forward * 10f;
            escape.transform.position = playerSeat - Vector3.up * 1.10f;
            try
            {
                player.PlaceAt(room.transform.TransformPoint(0f, .89f, 4.15f), room.transform.rotation);
                Physics.SyncTransforms();
                director.Advance(0d, default);
                Assert.That(fight.State, Is.EqualTo(EncounterState.Active));
                Assert.That(fight.ActiveEnemies, Is.EqualTo(slot));
                var pending = fight.PendingReinforcements;
                Assert.That(pending, Is.GreaterThan(0));
                player.PlaceAt(playerSeat, room.Entry.rotation);
                blocker.SetActive(true);
                Physics.SyncTransforms();
                EnemyCombatFixture.DefeatReadyEnemies(director, fight);
                var input = new TemporalInput(default, default, false, false, false, default(TemporalSelection));
                LogAssert.Expect(LogType.Warning, new Regex("no geometrically viable deployment"));
                for (var n = 0; n < 5500 && fight.PendingReinforcements == pending; n++)
                {
                    director.Advance(TemporalTimeline.TickDuration, input);
                    if (n % 180 == 0) yield return null;
                }
                Assert.That(fight.PendingReinforcements, Is.EqualTo(pending - 1), "Production timeout should resolve exactly one impossible slot.");
                Assert.That(actor.Health.Alive, Is.True, "An invalid deployment never performs a fake kill.");
                Assert.That(actor.EncounterReady || actor.Body.enabled, Is.False);
                Assert.That(route.EnemiesDefeated, Is.EqualTo(baseline), "Do not credit a kill before room clear.");
                blocker.SetActive(false);
                Physics.SyncTransforms();
                for (var pass = 0; pass < 12 && fight.State == EncounterState.Active; pass++)
                {
                    EnemyCombatFixture.DefeatReadyEnemies(director, fight);
                    for (var tick = 0; tick < 160; tick++) director.Advance(TemporalTimeline.TickDuration, input);
                }
                Assert.That(fight.State, Is.Not.EqualTo(EncounterState.Active), "Normal rewards and exit still open.");
                Assert.That(fight.PendingReinforcements, Is.Zero);
                Assert.That(route.EnemiesDefeated - baseline, Is.EqualTo(fight.Enemies.Length - 1),
                    "The run total must count actual defeated bodies, never the missing deployment.");
                Assert.That(actor.Health.Alive && !actor.EncounterReady, Is.True);
                TestContext.WriteLine($"seed=41; room={route.CurrentNode.Room.Id}; slot={slot}; actual credited={route.EnemiesDefeated-baseline}; roster={fight.Enemies.Length}");
            }
            finally
            {
                Object.Destroy(blocker);
                Object.Destroy(escape);
            }
        }
    }
}
#endif

