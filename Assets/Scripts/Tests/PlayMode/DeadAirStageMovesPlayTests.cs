#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DeadAirStageMovesPlayTests
    {
        private DeadAirEncounter _fight;
        private PlaygroundPlayer _player;
        private TemporalDirector _director;
        private DeadAirArena _arena;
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
            _fight = route.Current.DeadAir;
            _arena = route.ActiveRoom.GetComponent<DeadAirArena>();
            _fight.Attacks.ScoreSeed = DeadAirClubQaSeed.Find(false);
            _fight.SampleQaClock(0d);
            Tick(70);
            Assert.That(_fight.AttackDamageAllowed, Is.True);
        }

        [Test]
        public void ActualRoomRecordsOneStageActorAndWorldRewindDoesNotReplayItsDspLaunch()
        {
            var membership = 0;
            foreach (var actor in _director.WorldActors)
                if (ReferenceEquals(actor, _fight.StageMoves)) membership++;
            Assert.That(membership, Is.EqualTo(1), "Only the actual room actor list is simulated and snapshotted.");

            Assert.That(System.Array.Exists(System.Linq.Enumerable.ToArray(_director.WorldActors), a=>ReferenceEquals(a,_fight.Attacks)),Is.True);
            const double launch = 9d * .6d + .001d;
            _fight.SampleQaClock(3d * .6d + .001d);
            _fight.SampleQaClock(launch);
            Tick(20);
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.NeedleSweep));
            var overrideWorld = new TemporalSelection();
            overrideWorld.Press(TemporalMode.Override);
            for (var tick = 0; tick < 34; ++tick)
                _director.Advance(TemporalTimeline.TickDuration, new TemporalInput(default, default, false, false, false, overrideWorld));
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.None),
                "Stage world history must rewind through its launch.");
            _fight.SampleQaClock(launch);
            Tick(42);
            Assert.That(_fight.Attacks.Current.Kind, Is.EqualTo(DeadAirThreat.None),
                "The same irreversible DSP phrase may not spawn the movement twice.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CarrierSignalsFromItsActualCoreAndOnlyTheMarkedStripMakesContact(bool dodge)
        {
            var health=Hp;_fight.SampleQaClock(1.801d);Tick(2);var f=_fight.Attacks.Forecast;
            Assert.That(f.Kind,Is.EqualTo(DeadAirThreat.NeedleSweep));var m=f.Club;
            if(dodge)MoveToward(_fight.Center+m.Unit(.1f,0f)*m.Radius);
            var paint=TransformNamed("DEAD AIR / stamped club score").GetComponent<MeshRenderer>();
            Assert.That(paint.enabled && paint.GetComponent<MeshFilter>().sharedMesh.vertexCount>90,Is.True);
            _fight.SampleQaClock(5.401d);Tick(16);
            Assert.That(_fight.Attacks.Current.Kind,Is.EqualTo(DeadAirThreat.NeedleSweep));
            var boss = TransformNamed("Station engineer / flight root");
            var flightRadius=Vector3.Distance(boss.position,_fight.Center);
            Assert.That(flightRadius,Is.GreaterThan(DeadAirFlight.MaxRootRadius-1.1f));
            Assert.That(flightRadius,Is.LessThan(DeadAirFlight.MaxRootRadius+.001f));
            var visible=TransformNamed("BeatTarget");Assert.That(Vector3.Distance(visible.position,_fight.Target),Is.LessThan(.00031f));
            Assert.That(_fight.StageMoves.Current.Kind,Is.EqualTo(DeadAirStageMove.None),"Do not layer a legacy attack on first showing.");
            Tick(450);
            Assert.That(_fight.Attacks.Current.Kind,Is.EqualTo(DeadAirThreat.None));Assert.That(paint.enabled,Is.False);
            if(dodge)Assert.That(Hp,Is.EqualTo(health));else Assert.That(Hp,Is.LessThan(health));
        }

        [Test]
        public void OrbitingAmpsPersistUntilDestroyedAndTheirRealBoonFallsOneSlotAtATime()
        {
            var rig=_fight.StageMoves;
            _fight.SampleQaClock(3.61d);
            Assert.That(rig.OrbitMask,Is.EqualTo(3));
            var initial=rig.OrbitPosition(0)-_fight.Target;
            var boon=rig.AmpBoon(100);
            _fight.SampleQaClock(7.21d);
            Assert.That((rig.OrbitPosition(0)-_fight.Target-initial).magnitude,Is.GreaterThan(1f));
            Assert.That(TransformNamed("Feedback amplifier 1").gameObject.activeInHierarchy,Is.True);
            var origin=_player.AimRay.origin;
            Assert.That(rig.FindAmp(new Ray(origin,(rig.OrbitPosition(0)-origin).normalized),out var lane,out var distance),Is.True);
            Assert.That(distance,Is.GreaterThan(0f));
            Assert.That(rig.CounterAmp(lane),Is.True);
            Assert.That(rig.AmpBoon(100),Is.LessThan(boon).And.GreaterThan(100));
            _fight.SampleQaClock(16d);
            Assert.That(rig.CounterAmp(lane),Is.False,"A surviving phrase doesn't revive an unpaid summon.");
            Assert.That(rig.CounterAmp(1-lane),Is.True);
            Assert.That(rig.AmpBoon(100),Is.EqualTo(100));
            Assert.That(_fight.Hits,Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RemovingSourceDuringItsTellCutsOnlyThatLaneAndPreventsThatHit(bool dodge)
        {
            var start=Blackout();_fight.SampleQaClock(start+1.801);Tick(2);
            var mark=_fight.Attacks.Forecast;var m=mark.Club;
            Assert.That(mark.Kind,Is.EqualTo(DeadAirThreat.AmpGate));
            var actual=_fight.StageMoves;var ui=TransformNamed("DEAD AIR / stamped club score").GetComponent<MeshRenderer>();
            Assert.That(ui.enabled,Is.True);var initial=ui.GetComponent<MeshFilter>().sharedMesh.vertexCount;var health=Hp;
            var point=_fight.Center+m.Unit(0f,m.Lane(0))*m.Radius;MoveToward(point);
            _fight.SampleQaClock(start+2.491);Tick(2);
            Assert.That(Vector3.Distance(actual.OrbitPosition(0),m.PodA),Is.LessThan(.001f),"No moving the origin after showing it.");
            if(dodge){Assert.That(actual.CounterAmp(0),Is.True);Tick(2);
                Assert.That(ui.GetComponent<MeshFilter>().sharedMesh.vertexCount,Is.LessThan(initial));}
            Assert.That(Hp,Is.EqualTo(health));
            _fight.SampleQaClock(start+4.801);
            var dt=(float)TemporalTimeline.TickDuration;
            var damageTicks=Mathf.CeilToInt(DeadAirClubScore.End(mark)/dt)+1;
            Tick(damageTicks);
            if(dodge)Assert.That(Hp,Is.EqualTo(health));else Assert.That(Hp,Is.LessThan(health));
            Assert.That(ui.enabled,Is.True,"The last tail is deliberately visual-only.");
            var live=_fight.Attacks.Current;
            var realEnd=DeadAirClubScore.End(live);
            var realTail=DeadAirClubScore.Tail(live);
            Assert.That(live.Age,Is.GreaterThan(realEnd).And.LessThan(realTail),"A measured non-damaging active frame is required.");
            var occupied=new Vector2(.17f,live.Club.Lane(1));
            Assert.That(DeadAirClubScore.Footprint(live,occupied,actual.OrbitMask),Is.EqualTo(1),
                "Probe the remaining live lane, not the destroyed speaker's dark lane.");
            var pointInSurvivingLane=live.Club.Unit(occupied.x,occupied.y)*live.Club.Radius;
            Assert.That(DeadAirClubScore.Touches(live,realEnd+dt*.20f,pointInSurvivingLane,actual.OrbitMask,out _),
                Is.False,"Actual contact predicate is quiet even for a fresh target in the painted live lane.");
            var afterImpact=Hp;
            var retiredTicks=Mathf.CeilToInt(DeadAirClubScore.Tail(mark)/dt)+1;
            Tick(retiredTicks-damageTicks);
            Assert.That(Hp,Is.EqualTo(afterImpact),"Tail cannot add contact after damage window.");
            Assert.That(actual.OrbitMask,Is.EqualTo(dodge?2:3));Assert.That(_fight.Attacks.Current.Kind,Is.EqualTo(DeadAirThreat.None));Assert.That(ui.enabled,Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RepriseCellsOfferATwoPassSafeRouteAndDoNotIntroduceSpiderAdds(bool shelter)
        {
            var p2=Blackout();var ends=DeadAirPulseQa.PlayPhase(_fight,_player,DeadAirPhase.Blackout,p2);
            var p3=ends+DeadAirBeatGrid.BridgeSeconds;_fight.SampleQaClock(ends+.001);_fight.SampleQaClock(p3+.001);
            Assert.That(_fight.Phase,Is.EqualTo(DeadAirPhase.Reprise));
            _fight.SampleQaClock(p3+1.801d);Tick(2);var f=_fight.Attacks.Forecast;
            Assert.That(f.Kind,Is.EqualTo(DeadAirThreat.DropCells));var health=Hp;
            var at=f.Club.Metres((f.Target-_fight.Center).normalized);
            if(shelter)MoveToward(_fight.Center+f.Club.Unit(at.x,0f)*f.Club.Radius);
            _fight.SampleQaClock(p3+4.801d);
            Tick(Mathf.CeilToInt(DeadAirHighway.TransferStart(f.Club)/(float)TemporalTimeline.TickDuration)+2);
            if(shelter)Assert.That(Hp,Is.EqualTo(health));else Assert.That(Hp,Is.LessThan(health));
            Assert.That(DeadAirHighway.InTransfer(_fight.Attacks.Current),Is.True);
            if(shelter)MoveToward(_fight.Center+f.Club.Unit(at.x,DeadAirHighway.Shift(f.Club))*f.Club.Radius);
            Tick(Mathf.CeilToInt(DeadAirClubScore.Tail(f)/(float)TemporalTimeline.TickDuration)+2);
            if(shelter)Assert.That(Hp,Is.EqualTo(health));
            Assert.That(_fight.StageMoves.ReservesForeground,Is.False);
            Assert.That(_fight.Attacks.Current.Kind,Is.EqualTo(DeadAirThreat.None));Assert.That(_fight.Spiders,Is.Null);
        }

        [Test]
        public void TheRealBossBarLosesFiveFourOrThreeUnitsAndPaidCutsDoNotCountAsBossHits()
        {
            DeadAirSettings.Assist=false;DeadAirSettings.LatencyMilliseconds=0;
            _fight.SampleQaClock(3.61d);
            Assert.That(_fight.StageMoves.OrbitMask,Is.EqualTo(3));
            for(int state=2;state>=0;state--)
            {
                double at=4.8d+(2-state)*2.4d;
                _fight.SampleQaClock(at-.024d);
                float before=_fight.PhaseHealth01;
                Assert.That(DeadAirPulseQa.HitCore(_fight,_player,at),Is.True);
                Assert.That(before-_fight.PhaseHealth01,Is.EqualTo((5f-state)/_fight.PhaseBudget).Within(.00003f));
                Assert.That(_fight.Hits,Is.EqualTo(3-state));
                if(state>0)Assert.That(_fight.StageMoves.CounterAmp(state-1),Is.True);
            }
        }

        [Test]
        public void EachDestroyedPodHasItsOwnCooldownAndCannotReturnMidWarning()
        {
            _fight.SampleQaClock(3.61d);
            Assert.That(_fight.StageMoves.CounterAmp(0),Is.True);
            _fight.SampleQaClock(7.2d);
            Assert.That(_fight.StageMoves.CounterAmp(1),Is.True);
            // A real warning is displayed on beat 19. A slot becomes due during
            // that phrase but is not suddenly present in already marked geometry.
            _fight.SampleQaClock(11.401d);Tick(2);
            Assert.That(_fight.Attacks.Forecast.Kind,Is.EqualTo(DeadAirThreat.NeedleSweep));
            _fight.SampleQaClock(15.001d);Tick(2);
            Assert.That(_fight.Attacks.Current.Kind,Is.EqualTo(DeadAirThreat.NeedleSweep));
            _fight.SampleQaClock(18.04d);Assert.That(_fight.StageMoves.OrbitMask,Is.Zero);
            Tick(474);_fight.SampleQaClock(18.90d);
            Assert.That(_fight.StageMoves.OrbitMask,Is.EqualTo(1));
            _fight.SampleQaClock(21.65d);
            Assert.That(_fight.StageMoves.OrbitMask,Is.EqualTo(3),"The second slot comes back on its own clock.");
            Assert.That(_fight.StageMoves.CounterAmp(0),Is.True);
            _fight.SampleQaClock(21.7d);
            Assert.That(_fight.StageMoves.OrbitMask,Is.EqualTo(2),"New destruction starts its own full cooldown.");
        }

        private double Blackout()
        {
            DeadAirSettings.Assist = false;
            DeadAirSettings.LatencyMilliseconds = 0;
            var ends=DeadAirPulseQa.PlayPhase(_fight,_player,DeadAirPhase.Carrier,0);
            var p2=ends+DeadAirBeatGrid.BridgeSeconds;
            _fight.SampleQaClock(ends+.001);_fight.SampleQaClock(p2+.001);
            Assert.That(_fight.Phase, Is.EqualTo(DeadAirPhase.Blackout));
            return p2;
        }

        private void ShootAt(double song, Vector3 target)
        {
            var eye = _player.AimRay.origin;
            var ray = new Ray(eye, (target - eye).normalized);
            var hits = _fight.Hits;
            Assert.That(_fight.SampleQaAim(song, ray), Is.True);
            DeadAirPulseQa.WaitForImpact(_fight, song);
            Assert.That(_fight.Hits, Is.EqualTo(hits), "An amp shot isn't a boss hit.");
        }

        private void MoveToward(Vector3 point)
        {
            for (var tick = 0; tick < 300 && Vector3.Distance(_player.transform.position, point) > .25f; ++tick)
            {
                var up = _player.Motor.Up;
                var ahead = GravityFrame.Tangent(_player.CameraRig.Heading, up);
                var move = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(point - _player.transform.position, up) * 2f, 1f);
                Tick(1, new Vector2(Vector3.Dot(Vector3.Cross(up, ahead), move), Vector3.Dot(ahead, move)));
            }
            Assert.That(Vector3.Distance(_player.transform.position, point), Is.LessThan(.25f));
        }

        private Transform TransformNamed(string name)
        {
            foreach (var t in _arena.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            Assert.Fail("Authentic attack object missing by name: " + name);
            return null;
        }

        private void Tick(int count, Vector2 move = default)
        {
            for (var i = 0; i < count; ++i)
                _director.Advance(TemporalTimeline.TickDuration, new TemporalInput(move, default, false, false, false, default));
        }
    }
}
#endif
