#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DeadAirAttackPlayTests
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private DeadAirEncounter _fight;

        [UnitySetUp]
        public IEnumerator EnterBroadcast()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
            _director.ExecutorTestInvulnerable = false;
            Assert.That(route.DebugTravelCampaign(route.RoomCount - 1, 0), Is.True);
            while (route.Transferring) yield return null;
            DeadAirWalkIn.FromRoomEntry(_director, route, _player);
            _fight = route.Current.DeadAir;
            _fight.Attacks.ScoreSeed = DeadAirClubQaSeed.Find(false);
            _fight.SampleQaClock(0d);
            Assert.That(_fight.Active && _fight.AttackDamageAllowed, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FirstNeedleHitsCampersButClearTelegraphCanBeDodged(bool dodge)
        {
            var health = _player.Combat.Health.Current;
            Cue(3);
            if (dodge) Dodge(_fight.Attacks.Forecast, 305, TemporalMode.Normal);
            Cue(9);
            Tick(12);
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.NeedleSweep));
            Tick(447);
            if (dodge) Assert.That(_player.Combat.Health.Current, Is.EqualTo(health));
            else Assert.That(_player.Combat.Health.Current, Is.LessThan(health));
            Tick(50);
            Cue(9);
            Tick(60);
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.None), "same DSP phrase cannot respawn a crest");
        }

        [Test]
        public void BulletTimeSlowsTheNeedleAndLetsPlayerOutrunItsSnapshot()
        {
            var health = _player.Combat.Health.Current;
            var start = _player.transform.position;
            Cue(3);
            Cue(9);
            Tick(2);
            var age = _fight.Attacks.Current.Age;
            Dodge(_fight.Attacks.Current, 54, TemporalMode.BulletTime);
            Assert.That(_fight.Attacks.Current.Age - age, Is.LessThan(.17f));
            Assert.That(Vector3.Distance(_player.transform.position, start), Is.GreaterThan(2f));
            Dodge(_fight.Attacks.Current,180,TemporalMode.Normal);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(health));
        }

        [Test]
        public void OverrideRewindsWorldNeedleWithoutReopeningTheDspToken()
        {
            var health = _player.Combat.Health.Current;
            Tick(38);
            Cue(3);
            Cue(9);
            Tick(32);
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.NeedleSweep));
            Tick(25, Vector2.right, TemporalMode.Override);
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.None), "rewound the world before the crest");
            Cue(9);
            Tick(100);
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.None));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(health));
        }

        [Test]
        public void ClearedPhraseCannotBeRestoredFromAnOldWorldSnapshot()
        {
            Cue(3);
            Cue(9);
            Tick(34);
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.NeedleSweep));
            _fight.Attacks.StopPhrase();
            Tick(6, default, TemporalMode.Override);
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.None));
            Tick(8);
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.None));
        }

        [Test]
        public void ResetUndoesTheHitAndTheEmittedNeedle()
        {
            var health = _player.Combat.Health.Current;
            Tick(45);
            Cue(3);
            Cue(9);
            Tick(245);
            Assert.That(_player.Combat.Health.Current, Is.LessThan(health));
            Tick(335, default, TemporalMode.Reset);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(health));
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.None));
        }

        [Test]
        public void RecallRewindsThePlayerWhileTheNeedlePassesHarmlessly()
        {
            var health = _player.Combat.Health.Current;
            Tick(61);
            Cue(3);
            Cue(9);
            Tick(2);
            var m=_fight.Attacks.Current.Club;
            var approach=DeadAirHighway.NeedleBeats*m.Beat*.5f-DeadAirHighway.CrestHalf/(2f*DeadAirHighway.LongEdge(m)/(DeadAirHighway.NeedleBeats*m.Beat));
            Tick(Mathf.RoundToInt((approach-.15f)/(float)TemporalTimeline.TickDuration)-2);
            var prior = _fight.Attacks.Current.Age;
            Tick(35, default, TemporalMode.Recall);
            Assert.That(_fight.Attacks.Current.Age - prior, Is.GreaterThan(.23f));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(health));
        }

        [Test]
        public void PauseDoesNotSpendTheLaunchOrCauseHiddenDamage()
        {
            var health = _player.Combat.Health.Current;
            Cue(3);
            Cue(9);
            Tick(32);
            var age = _fight.Attacks.Current.Age;
            _player.Suspended = true;
            Tick(100);
            Assert.That(_fight.Attacks.Current.Age, Is.EqualTo(age));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(health));
            _player.Suspended = false;
            Tick(245);
            Assert.That(_player.Combat.Health.Current, Is.LessThan(health));
        }


        private void Dodge(DeadAirThreatFrame mark, int ticks, TemporalMode mode)
        {
            var foot=mark.Club.Metres((mark.Target-_fight.Center).normalized);
            var exit=DeadAirHighway.Escape(mark,foot,_fight.StageMoves.OrbitMask);
            var dest=_fight.Center+mark.Club.Unit(exit.x,0f)*mark.Club.Radius;
            for(int t=0;t<ticks;t++){
                var up=_player.Motor.Up;var f=GravityFrame.Tangent(_player.CameraRig.Heading,up);
                var delta=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(dest-_player.transform.position,up)*2f,1f);
                Tick(1,new Vector2(Vector3.Dot(Vector3.Cross(up,f),delta),Vector3.Dot(f,delta)),mode);
            }
        }

        private void Cue(int offset) =>
            _fight.SampleQaClock(DeadAirBeatGrid.Time(offset, DeadAirPhase.Carrier));

        private void Tick(int count, Vector2 move = default, TemporalMode mode = TemporalMode.Normal)
        {
            var selection = new TemporalSelection();
            selection.Press(mode);
            for (var i = 0; i < count; ++i)
                _director.Advance(TemporalTimeline.TickDuration, new TemporalInput(move, default, false, false, false, selection));
        }
    }
}
#endif
