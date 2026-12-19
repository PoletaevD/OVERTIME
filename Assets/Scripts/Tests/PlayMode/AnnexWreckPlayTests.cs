#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class AnnexWreckPlayTests
    {
        private TemporalDirector _director;
        private SecurityEnemy _drone;
        private Transform _model;

        [UnitySetUp]
        public IEnumerator EnterCrossIndex()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            route.Progression.DebugRestartWithSeed(362);
            for (var frame = 0; frame < 180; frame++)
            {
                yield return null;
                var actual = Object.FindAnyObjectByType<SectorRoute>();
                if (actual == null || actual == route || actual.Progression.Seed != 362) continue;
                route = actual;
                break;
            }

            Assert.That(route.Progression.Seed, Is.EqualTo(362));
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _director.ExecutorTestInvulnerable = true;
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            player.enabled = false;
            Assert.That(route.DebugTravelCampaign(10, 0), Is.True);
            var end = Time.realtimeSinceStartup + 10f;
            while (route.Transferring && Time.realtimeSinceStartup < end)
            {
                _director.Advance(.05d, default);
                yield return null;
            }
            Assert.That(route.CurrentNode.Room.Id, Is.EqualTo("annex-index"));
            var room = route.ActiveRoom.transform;
            player.PlaceAt(room.TransformPoint(0f, .89f, 4.15f), room.rotation);
            Physics.SyncTransforms();
            _director.Advance(0d, default);
            Assert.That(route.Current.State, Is.EqualTo(EncounterState.Active));
            _drone = route.Current.Enemies.Single(e => e.Duty == AnnexDuty.Carbon);
            Assert.That(_drone.EncounterReady, Is.True);
            _drone.transform.SetPositionAndRotation(room.TransformPoint(0f, 1.87f, 6.85f), Quaternion.LookRotation(-room.forward, room.up));
            _drone.Initialize(_director.WorldTimeline.Capacity);
            _director.Energy.Recharge();
            Physics.SyncTransforms();
            _model = _drone.transform.Find("Model");
            Assert.That(_model, Is.Not.Null);
            Tick(24);
        }

        [Test]
        public void RealCarbonFallsOntoRoomGeometryAndKeepsUnblockedWreckAfterStockFade()
        {
            var at = _drone.transform.position;
            var reward = ((ICombatDamageable)_drone).RewardId;
            Defeat();
            Tick(17);
            Assert.That(_drone.ServicePoint.y, Is.LessThan(at.y - .07f));
            Assert.That(_drone.WreckSettled, Is.False, "The repair unit must not target a falling wreck.");
            Tick(205);
            Assert.That(_drone.WreckSettled, Is.True);
            var land = _drone.ServicePoint;
            Assert.That(Physics.Raycast(land + Vector3.up * .10f, Vector3.down, out var floor, .65f,
                _drone.GeometryMask, QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(land.y - floor.point.y, Is.InRange(.27f, .39f));
            Assert.That(_drone.Body.enabled, Is.False);
            Assert.That(((ICombatDamageable)_drone).RewardId, Is.EqualTo(reward));
            Tick(180);
            Assert.That(Vector3.Distance(_drone.ServicePoint, land), Is.LessThan(.002f));
            Assert.That(_model.gameObject.activeInHierarchy, Is.True);
        }

        [Test]
        public void WorldOverrideRewindsTheWreckToTheSameLivingActor()
        {
            Tick(66);
            var reward = ((ICombatDamageable)_drone).RewardId;
            Defeat();
            Tick(24);
            Assert.That(_drone.Health.Alive, Is.False);
            Assert.That(_drone.WreckSettled, Is.False);
            Tick(35, TemporalMode.Override);
            Assert.That(_drone.Health.Alive, Is.True);
            Assert.That(_drone.Body.enabled, Is.True);
            Assert.That(_drone.WreckSettled, Is.False);
            Assert.That(((ICombatDamageable)_drone).RewardId, Is.EqualTo(reward));
        }

        private void Defeat()
        {
            if (_drone.EscalationShield > 0f)
            {
                var absorbed = _director.DamageTarget(_drone, _drone.Body, _drone.EscalationShield, out _);
                Assert.That(absorbed.Absorbed, Is.True);
                Assert.That(_drone.EscalationShield, Is.Zero);
            }

            Assert.That(_director.DamageTarget(_drone, _drone.Body, 9999, out _).Killed, Is.True);
            Assert.That(_drone.Body.enabled, Is.False);
        }

        private void Tick(int count, TemporalMode mode = TemporalMode.Normal)
        {
            var keys = new TemporalSelection();
            keys.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, keys);
            for (var i = 0; i < count; i++) _director.Advance(TemporalTimeline.TickDuration, input);
        }
    }
}
#endif
