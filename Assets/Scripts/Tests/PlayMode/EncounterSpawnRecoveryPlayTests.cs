#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class EncounterSpawnRecoveryPlayTests
    {
        private SectorRoute _route;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;

        [UnityTest]
        public IEnumerator BlockedOpeningUsesAnotherPositionAndRewindRestoresTheUnreleasedActor()
        {
            yield return Travel(10, 0, 41);
            Assert.That(_route.CurrentNode.Deck, Is.EqualTo(2));
            var room = _route.Current;
            var target = room.Enemies[0];
            var original = target.transform.position;
            var reward = ((ICombatDamageable)target).RewardId;
            var blocker = Block(target);
            Enter(room);
            Assert.That(target.EncounterReady, Is.False, "Opening wave must not enable an actor in solid geometry.");
            Assert.That(room.ActiveEnemies, Is.Zero);
            Assert.That(room.PendingReinforcements, Is.EqualTo(room.Enemies.Length));

            var releases = new List<Vector3>();
            _director.FieldSound += (cue, at) => { if (cue == FieldCue.Dispatch) releases.Add(at); };
            var timeline = _director.WorldTimeline;
            var preRelease = timeline.Cursor;
            for (var n = 0; n < 360 && !target.EncounterReady; n++)
            {
                preRelease = timeline.Cursor;
                Tick(1);
            }
            var release = timeline.Cursor;
            Assert.That(release, Is.GreaterThan(preRelease), "Record the world frame that actually released the slot.");
            Assert.That(target.EncounterReady && target.Body.enabled, Is.True, "Valid nearby room positions must be tried.");
            Assert.That(room.PendingReinforcements, Is.LessThan(room.Enemies.Length));
            Assert.That(((ICombatDamageable)target).RewardId, Is.EqualTo(reward));
            Assert.That(Vector3.Distance(original, target.transform.position), Is.GreaterThan(.3f));
            var placed = target.transform.position;
            Assert.That(releases.Count(at => Vector3.Distance(at, placed) < .17f), Is.EqualTo(1));
            Assert.That(ClearOfGeometry(target), Is.True);

            Tick(60);
            _director.Energy.Recharge();
            Assert.That(preRelease, Is.GreaterThan(timeline.Oldest), "The pre-release snapshot must still be retained, clear of the history stop.");
            var selection = new TemporalSelection();
            selection.Press(TemporalMode.Override);
            var heldOverride = new TemporalInput(default, default, false, false, false, selection);
            _director.Advance(0d, heldOverride);
            Assert.That(timeline.Direction, Is.EqualTo(TemporalDirection.Reverse));
            var newest = timeline.Latest;
            var reverseFrame = TemporalTimeline.TickDuration / timeline.Rate;
            var dispatches = releases.Count;
            for (var n = 0; n < 260 && timeline.Cursor > preRelease; n++)
                _director.Advance(reverseFrame, heldOverride);

            Assert.That(timeline.Cursor, Is.EqualTo(preRelease), "Observe the exact last pending frame, not a later replay after automatic history-stop.");
            Assert.That(timeline.Direction, Is.EqualTo(TemporalDirection.Reverse), "The held ability has not exhausted its history and resumed forward simulation.");
            Assert.That(timeline.Latest, Is.EqualTo(newest), "Rewind must not record a replacement forward branch while observing the past.");
            Assert.That(releases.Count, Is.EqualTo(dispatches), "Reversing the deployment must not replay its audio.");
            Assert.That(target.EncounterReady, Is.False, "Rewind must undo the release, not clone a staged actor.");
            Assert.That(target.Body.enabled, Is.False);
            Assert.That(Vector3.Distance(original, target.transform.position), Is.LessThan(.03f));
            Assert.That(room.PendingReinforcements, Is.EqualTo(room.Enemies.Length));
            var soundsBefore = releases.Count;
            for (var n = 0; n < 360 && !target.EncounterReady; n++) Tick(1);
            Assert.That(target.EncounterReady, Is.True);
            Assert.That(((ICombatDamageable)target).RewardId, Is.EqualTo(reward));
            Assert.That(Vector3.Distance(placed, target.transform.position), Is.LessThan(.15f), "Same replay and block choose the same legal socket.");
            Assert.That(releases.Count, Is.GreaterThan(soundsBefore));
            Object.Destroy(blocker);
        }

        [UnityTest]
        public IEnumerator AGeometryBlockedWaveStaysPendingThenDeploymentAndRealClearWorkAfterRemoval()
        {
            yield return Travel(12, 0, 41);
            var room = _route.Current;
            var wave = _route.CurrentNode.Room.Variants[_route.CurrentNode.Variant];
            Assert.That(wave.InitialActive, Is.LessThan(room.Enemies.Length), "Fixture must have a real later wave.");
            Enter(room);
            Assert.That(room.ActiveEnemies, Is.EqualTo(wave.InitialActive));
            var later = room.Enemies[wave.InitialActive];
            var originalRoster = room.Enemies.Select(actor => ((ICombatDamageable)actor).RewardId).ToArray();
            var zone = room.CombatZone.bounds;
            var blocker = new GameObject("Test only: completely obstructed arena");
            var wall = blocker.AddComponent<BoxCollider>();
            blocker.transform.position = zone.center;
            wall.size = zone.size + new Vector3(3f, 4f, 3f);
            var entry = _route.ActiveRoom.Entry;
            _player.PlaceAt(entry.position - entry.forward * 3f, entry.rotation);
            Physics.SyncTransforms();
            EnemyCombatFixture.DefeatReadyEnemies(_director, room);
            Tick(285);
            Assert.That(room.State, Is.EqualTo(EncounterState.Active), "Cannot clear by losing an unspawned enemy.");
            Assert.That(later.EncounterReady || later.Body.enabled, Is.False);
            Assert.That(room.ActiveEnemies, Is.Zero);
            Assert.That(room.PendingReinforcements, Is.EqualTo(originalRoster.Length - wave.InitialActive));
            Assert.That(room.RetryingDeployment, Is.True);

            blocker.SetActive(false);
            Physics.SyncTransforms();
            for (var n = 0; n < 500 && !later.EncounterReady; n++) Tick(1);
            Assert.That(later.EncounterReady && ClearOfGeometry(later), Is.True);
            for (var pass = 0; pass < 9 && room.State == EncounterState.Active; pass++)
            {
                EnemyCombatFixture.DefeatReadyEnemies(_director, room);
                Tick(125);
            }
            Assert.That(room.PendingReinforcements, Is.Zero);
            Assert.That(room.ActiveEnemies, Is.Zero);
            Assert.That(room.State, Is.Not.EqualTo(EncounterState.Active), "Last real enemy must lead to normal room rewards/exits.");
            Assert.That(room.Enemies.Select(actor => ((ICombatDamageable)actor).RewardId), Is.EqualTo(originalRoster));
            Object.Destroy(blocker);
        }

        [UnityTest]
        public IEnumerator FirstActOpeningWithABlockedMarkerKeepsItsCombatRoster()
        {
            yield return Travel(2, 0, 41);
            Assert.That(_route.CurrentNode.Deck, Is.EqualTo(1));
            var room = _route.Current;
            var target = room.Enemies[0];
            var original = target.transform.position;
            var blocker = Block(target);
            var expected = room.Enemies.Length;
            Enter(room);
            Assert.That(target.EncounterReady, Is.False);
            for (var n = 0; n < 430 && !target.EncounterReady; n++) Tick(1);
            Assert.That(target.EncounterReady, Is.True, $"{_route.CurrentNode.Room.Id} / {target.Kind}");
            Assert.That(ClearOfGeometry(target), Is.True);
            Assert.That(Vector3.Distance(original, target.transform.position), Is.GreaterThan(.3f));
            Assert.That(room.Enemies.Length, Is.EqualTo(expected));
            Assert.That(room.ActiveEnemies + room.PendingReinforcements, Is.EqualTo(expected));
            Object.Destroy(blocker);
        }

        private IEnumerator Travel(int depth, int branch, int seed)
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var prior = Object.FindAnyObjectByType<SectorRoute>();
            prior.Progression.DebugRestartWithSeed(seed);
            for (var n = 0; n < 180; n++)
            {
                yield return null;
                _route = Object.FindAnyObjectByType<SectorRoute>();
                if (_route != null && _route != prior && _route.Progression.Seed == seed) break;
            }
            Assert.That(_route, Is.Not.Null);
            Assert.That(_route.Progression.Seed, Is.EqualTo(seed));
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled = false;
            _director.ExecutorTestInvulnerable = true;
            Assert.That(_route.DebugTravelCampaign(depth, branch), Is.True);
            var timeout = Time.realtimeSinceStartup + 10f;
            while (_route.Transferring && Time.realtimeSinceStartup < timeout)
            {
                _director.Advance(.05d, default);
                yield return null;
            }
            Assert.That(_route.Transferring, Is.False);
            Assert.That(_route.Current.Enemies, Is.Not.Empty);
        }

        private void Enter(EncounterController room)
        {
            var frame = _route.ActiveRoom.transform;
            _player.PlaceAt(frame.TransformPoint(0f, .89f, 4.15f), frame.rotation);
            Physics.SyncTransforms();
            _director.Advance(0d, default);
            Assert.That(room.State, Is.EqualTo(EncounterState.Active));
        }

        private void Tick(int count, TemporalMode mode = TemporalMode.Normal)
        {
            var selection = new TemporalSelection();
            selection.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, selection);
            for (var n = 0; n < count; n++) _director.Advance(TemporalTimeline.TickDuration, input);
        }

        private static GameObject Block(SecurityEnemy enemy)
        {
            var body = (BoxCollider)enemy.Body;
            var blocker = new GameObject("Test only: masonry in an authored arrival socket");
            blocker.transform.position = body.transform.TransformPoint(body.center);
            var wall = blocker.AddComponent<BoxCollider>();
            wall.size = Vector3.one * .72f;
            Physics.SyncTransforms();
            Assert.That(ClearOfGeometry(enemy), Is.False);
            return blocker;
        }

        private static bool ClearOfGeometry(SecurityEnemy enemy)
        {
            var body = (BoxCollider)enemy.Body;
            var center = body.transform.TransformPoint(body.center);
            var half = Vector3.Scale(body.size, body.transform.lossyScale) * .5f - Vector3.one * .026f;
            return !Physics.CheckBox(center, half, body.transform.rotation, enemy.GeometryMask, QueryTriggerInteraction.Ignore);
        }
    }
}
#endif

