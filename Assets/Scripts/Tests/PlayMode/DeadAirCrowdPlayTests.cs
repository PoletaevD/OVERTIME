#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DeadAirCrowdPlayTests
    {
        private TemporalDirector _director;
        private DeadAirEncounter _fight;
        private PlaygroundPlayer _player;
        private DeadAirArena _arena;
        private float Hp => _player.Combat.Health.PreciseCurrent;

        [UnitySetUp]
        public IEnumerator WalkIn()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _player.enabled = false;
            _director.ExecutorTestInvulnerable = false;
            Assert.That(route.DebugTravelCampaign(route.RoomCount - 1, 0), Is.True);
            while (route.Transferring) yield return null;
            DeadAirWalkIn.FromRoomEntry(_director, route, _player);
            _fight = route.Current.DeadAir;
            _arena = route.ActiveRoom.GetComponent<DeadAirArena>();
            _fight.SampleQaClock(0d);
            DeadAirSettings.Assist = false;
            DeadAirSettings.LatencyMilliseconds = 0;
            Tick(58);
        }

        [Test]
        public void DancerAtRealShellPortDropsOnePickupAndDoesNotPayAgainAfterWorldRewind()
        {
            var crowd=_fight.Crowd;
            Assert.That(_director.WorldActors, Does.Contain(crowd));
            var pos=crowd.TargetPoint(2);
            var eye=_player.AimRay.origin;
            Assert.That(crowd.FindTarget(new Ray(eye,(pos-eye).normalized),out var id,out var range),Is.True);
            int before=RecoveryCount();
            Assert.That(range,Is.GreaterThan(0f));
            Assert.That(crowd.DestroyDancer(id),Is.True);
            Assert.That(RecoveryCount(),Is.EqualTo(before+1));
            Assert.That(crowd.DestroyDancer(id),Is.False);
            var selection=new TemporalSelection(); selection.Press(TemporalMode.Override);
            for(int i=0;i<20;++i)
                _director.Advance(TemporalTimeline.TickDuration,new TemporalInput(default,default,false,false,false,selection));
            Assert.That(crowd.Mood(id),Is.EqualTo(DeadAirDancerMood.Dead));
            Assert.That(RecoveryCount(),Is.EqualTo(before+1));
            Assert.That(_fight.Hits,Is.Zero);
        }

        [TestCase(2)] [TestCase(3)]
        public void PerformersStayOnTheirPortsThroughoutAllFormerWakeWindows(int phaseId)
        {
            var phase=(DeadAirPhase)phaseId;
            var crowd=_fight.Crowd;
            float hp=Hp; var home=crowd.Radial(0);
            for(int i=0;i<48*4;++i)
            {
                crowd.Clock(phase,.15d*i);
                crowd.Simulate(.15f);
                Assert.That(crowd.ActiveCount,Is.Zero);
                Assert.That(crowd.Mood(0),Is.EqualTo(DeadAirDancerMood.Idle));
            }
            Assert.That(crowd.Radial(0),Is.EqualTo(home));
            Assert.That(Hp,Is.EqualTo(hp));
        }

        private int RecoveryCount()
        {
            int n=0;
            foreach(var t in _arena.GetComponentsInChildren<Transform>(true))
                if(t.name is "Chrono Orb" or "Medkit") ++n;
            return n;
        }
        private void Tick(int count, Vector2 move=default)
        {
            for (var i=0;i<count;i++)
                _director.Advance(TemporalTimeline.TickDuration,new TemporalInput(move,default,false,false,false,default));
        }
    }
}
#endif
