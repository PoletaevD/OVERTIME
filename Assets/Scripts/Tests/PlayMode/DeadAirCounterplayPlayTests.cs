#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DeadAirCounterplayPlayTests
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private DeadAirEncounter _boss;
        private float Hp => _player.Combat.Health.PreciseCurrent;

        [UnitySetUp]
        public IEnumerator EnterNormally()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled = false;
            _director.ExecutorTestInvulnerable = false;
            Assert.That(route.DebugTravelCampaign(route.RoomCount - 1, 0), Is.True);
            while (route.Transferring) yield return null;
            DeadAirWalkIn.FromRoomEntry(_director, route, _player);
            _boss = route.Current.DeadAir;
            _boss.Attacks.ScoreSeed = DeadAirClubQaSeed.Find(false);
            _boss.SampleQaClock(0d);
            Tick(34);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NeedleLocksOnceAndDoesNotRetargetARunner(bool dodge)
        {
            // The painted strip and end remain fixed when the actual player moves after the tell.
            var health=Hp;_boss.SampleQaClock(1.801d);Tick(2);
            var mark=_boss.Attacks.Forecast;Assert.That(mark.Kind,Is.EqualTo(DeadAirThreat.NeedleSweep));
            var m=mark.Club;var foot=m.Metres((mark.Target-_boss.Center).normalized);
            var target=_boss.Center+m.Unit(foot.x,dodge?0f:foot.y)*m.Radius;
            for(int j=0;j<299;j++)Tick(1,MoveToward(target));
            _boss.SampleQaClock(3.201d);
            Assert.That(Vector3.Distance(mark.Club.Zero,_boss.Attacks.Forecast.Club.Zero),Is.LessThan(.00001f));
            Assert.That(Hp,Is.EqualTo(health));
            _boss.SampleQaClock(5.401d);Tick(2);
            Assert.That(_boss.Attacks.Current.Club.EndX,Is.EqualTo(m.EndX).Within(.00001f));
            Tick(260);
            if(dodge)Assert.That(Hp,Is.EqualTo(health));else Assert.That(Hp,Is.LessThan(health));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BlackoutGateHasANavigableGapBetweenTwoLiveLanes(bool dodge)
        {
            DeadAirSettings.Assist=false;DeadAirSettings.LatencyMilliseconds=0;
            var end=DeadAirPulseQa.PlayPhase(_boss,_player,DeadAirPhase.Carrier,0);
            var p2=end+DeadAirBeatGrid.BridgeSeconds;_boss.SampleQaClock(end+.001d);_boss.SampleQaClock(p2+.001d);
            Assert.That(_boss.Phase,Is.EqualTo(DeadAirPhase.Blackout));
            _boss.SampleQaClock(p2+1.801d);Tick(2);var f=_boss.Attacks.Forecast;
            Assert.That(f.Kind,Is.EqualTo(DeadAirThreat.AmpGate));Assert.That(f.Club.Speakers,Is.EqualTo(3));
            var health=Hp;var m=f.Club;
            var foot=m.Metres((f.Target-_boss.Center).normalized);
            var destination=_boss.Center+m.Unit(foot.x,dodge?0f:foot.y)*m.Radius;
            for(int j=0;j<299;j++)Tick(1,MoveToward(destination));
            Assert.That(Vector3.Distance(_player.transform.position,destination),Is.LessThan(.3f));
            Assert.That(Hp,Is.EqualTo(health));
            _boss.SampleQaClock(p2+4.801d);Tick(11);Assert.That(_boss.Attacks.Current.Kind,Is.EqualTo(DeadAirThreat.AmpGate));
            Tick(490);
            if(dodge)Assert.That(Hp,Is.EqualTo(health));else Assert.That(Hp,Is.LessThan(health));
            Tick(70);Assert.That(_boss.Attacks.Current.Kind,Is.EqualTo(DeadAirThreat.None));
        }

        private Vector2 MoveToward(Vector3 point)
        {
            var up = _player.Motor.Up;
            var ahead = GravityFrame.Tangent(_player.CameraRig.Heading, up);
            var move = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(point - _player.transform.position, up) * 2f, 1f);
            return new Vector2(Vector3.Dot(Vector3.Cross(up, ahead), move), Vector3.Dot(ahead, move));
        }

        private void Tick(int count, Vector2 move = default)
        {
            for (var i = 0; i < count; ++i)
                _director.Advance(TemporalTimeline.TickDuration, new TemporalInput(move, default, false, false, false, default));
        }
    }
}
#endif
