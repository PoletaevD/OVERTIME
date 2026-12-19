
#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DeadAirEqualizerPlayTests
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private DeadAirEncounter _boss;
        private Transform _room;
        private static float Dt=>(float)TemporalTimeline.TickDuration;

        [UnitySetUp]
        public IEnumerator EnterAnnexByTheAuthoredRunDoor()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route=Object.FindAnyObjectByType<SectorRoute>();_player=Object.FindAnyObjectByType<PlaygroundPlayer>();_player.enabled=false;
            _director=Object.FindAnyObjectByType<TemporalDirector>();_director.ExecutorTestInvulnerable=false;
            Assert.That(route.DebugTravelCampaign(route.RoomCount-1,0),Is.True);
            while(route.Transferring)yield return null;
            _room=route.ActiveRoom.transform;
            DeadAirWalkIn.FromRoomEntry(_director,route,_player);
            _boss=route.Current.DeadAir;_boss.SampleQaClock(0d);
            DeadAirSettings.Assist=false;DeadAirSettings.LatencyMilliseconds=0;
        }

        [Test]
        public void StockIngressHopCanTravelAlongFloorWhileRetainingActualSphereUp()
        {
            // Same phase advance and immediately jumping with the preserved walk-in
            // momentum. No wave, no forced mover state or HP. This isolates an
            // absolute axis moving apart from a perfectly valid radial gravity frame.
            _ = Next(DeadAirPhase.Blackout,Next(DeadAirPhase.Carrier,0d));
            var lease=_player.Motor.SurfaceLock;
            var nominalFloor=-_room.up;
            var start=_player.transform.position;
            var travel=Vector3.ProjectOnPlane(_player.Motor.Velocity,_player.Motor.Up);
            var initialNominal=Vector3.Dot(_player.Motor.Up,-nominalFloor);
            Assert.That(initialNominal,Is.GreaterThan(.996f));
            Assert.That(travel.magnitude,Is.GreaterThan(5f));
            var hp=_player.Combat.Health.PreciseCurrent;
            var minActual=1f;
            for(int j=0;j<90;j++)
            {
                AssertQuiet();
                Step(j==0);
                minActual=Mathf.Min(minActual,AssertRadial(lease));
            }
            var end=_player.transform.position;
            var arc=Vector3.Angle((start-lease.Center).normalized,(end-lease.Center).normalized)*Mathf.Deg2Rad*lease.BodyRadius;
            var finalNominal=Vector3.Dot(_player.Motor.Up,-nominalFloor);
            Debug.Log($"DEAD_AIR_EQ_STOCK_INGRESS start={start:F4} end={end:F4} center={lease.Center:F4} entrySpeed={travel.magnitude:F4}m/s arc={arc:F4}m nominal={initialNominal:F7}>{finalNominal:F7} actualMinDot={minActual:F8}");
            Assert.That(arc,Is.GreaterThan(1.2f));
            Assert.That(Vector3.Dot(end-start,travel.normalized),Is.GreaterThan(arc*.8f));
            Assert.That(_player.Motor.Grounded,Is.True);
            Assert.That(_player.Combat.Health.PreciseCurrent,Is.EqualTo(hp));
        }

        [TestCase(0,false,false)][TestCase(0,true,false)]
        [TestCase(1,false,true)][TestCase(1,true,true)]
        [TestCase(2,false,false)][TestCase(2,true,true)]
        public void EqualizerOnlyHitsLowClearanceUnderTheRealRadialJump(int pose,bool hop,bool reduced)
        {
            _player.CameraRig.ReducedMotion=reduced;
            int seed=0;while(DeadAirClubScore.StartsInSafePocket(seed,DeadAirPhase.Reprise,1))seed++;
            _boss.Attacks.ScoreSeed=seed;
            var origin=Next(DeadAirPhase.Blackout,Next(DeadAirPhase.Carrier,0d));
            var lease=_player.Motor.SurfaceLock;
            var radial=pose==0?-_room.up:pose==1?_room.right:_room.up;
            var target=lease.Center+radial*lease.BodyRadius;

            // Establish the exact same quiet waypoint on all three poses. In
            // particular, floor is not the still-moving initial entry step.
            for(int i=0;i<1180;i++)
            {
                Step(false,target);
                if(Vector3.Distance(_player.transform.position,target)<.019f && _player.Motor.Velocity.magnitude<.044f)
                    break;
            }
            for(int i=0;i<25;i++)Step();
            var settled=_player.transform.position;
            Assert.That(Vector3.Distance(settled,target),Is.LessThan(.05f));
            Assert.That(Vector3.Dot((settled-lease.Center).normalized,radial),Is.GreaterThan(.996f));
            Assert.That(_player.Motor.Grounded,Is.True);
            Assert.That(_player.Motor.Velocity.magnitude,Is.LessThan(.01f));
            float minActual=AssertRadial(lease);
            var stockHp=_player.Combat.Health.PreciseCurrent;
            var stock=new float[90];
            int firstClear=-1,lastClear=-1;float stockPeak=0f;
            for(int j=0;j<stock.Length;j++)
            {
                AssertQuiet();
                Step(j==0);
                stock[j]=lease.BodyRadius-Vector3.Distance(_player.transform.position,lease.Center);
                if(stock[j]>.571f){if(firstClear<0)firstClear=j;lastClear=j;}
                stockPeak=Mathf.Max(stockPeak,stock[j]);
                minActual=Mathf.Min(minActual,AssertRadial(lease));
            }

            float crestSeconds=DeadAirEqualizer.Half*2f/(Mathf.PI*2f*lease.BodyRadius)*
                DeadAirEqualizer.Beats*(float)DeadAirBeatGrid.SecondsPerBeat(DeadAirPhase.Reprise);
            float timing=(lastClear-firstClear+1)*Dt-crestSeconds;
            Assert.That(stockPeak,Is.GreaterThan(.82f),"Normal jump needs measurable clearance beyond the lip.");
            Assert.That(timing,Is.GreaterThan(.22f),"Usable hop input interval after subtracting the whole moving edge.");
            Assert.That(_player.Motor.Grounded,Is.True);
            Assert.That(Vector3.Distance(_player.transform.position,settled),Is.LessThan(.02f));
            Assert.That(_player.Combat.Health.PreciseCurrent,Is.EqualTo(stockHp));
            Debug.Log($"DEAD_AIR_EQ_NATIVE support={pose} reduced={reduced} alphaHeight57_peak={stockPeak:F4}m clearFirst={firstClear*Dt:F4}s clearLast={lastClear*Dt:F4}s lethalCrest={crestSeconds:F4}s usableWindow={timing:F4}s");
            var delay=(3d+DeadAirHighway.Period(DeadAirPhase.Reprise))*DeadAirBeatGrid.SecondsPerBeat(DeadAirPhase.Reprise);
            _boss.SampleQaClock(origin+delay+.001d);
            Step();
            var tell=_boss.Attacks.Forecast;
            Assert.That(tell.Kind,Is.EqualTo(DeadAirThreat.EqualizerJump));
            Assert.That(tell.Club.Highway,Is.True);
            var before=_player.Combat.Health.PreciseCurrent;
            for(int i=0;i<98;i++)Step();
            Assert.That(_player.Combat.Health.PreciseCurrent,Is.EqualTo(before));
            _boss.SampleQaClock(origin+delay+DeadAirHighway.Lead(DeadAirPhase.Reprise)*tell.Club.Beat+.001d);
            Step();
            var support=tell.Club.Metres((_player.transform.position-lease.Center).normalized);
            var jumpTime=DeadAirEqualizer.At(tell.Club,support.x)-DeadAirEqualizer.HopBefore;
            bool fired=false,window=false;
            float peak=0f,matchedDrift=0f;
            int matched=0;
            for(int i=0;i<500;i++)
            {
                var f=_boss.Attacks.Current;
                var leap=hop && !fired && f.Kind!=DeadAirThreat.None && f.Age>=jumpTime;
                if(leap)
                {
                    fired=true;
                    Assert.That(Vector3.Distance(_player.transform.position,settled),Is.LessThan(.02f));
                    Assert.That(_player.Motor.Velocity.magnitude,Is.LessThan(.01f));
                }
                Step(leap);
                float withdraw=lease.BodyRadius-Vector3.Distance(_player.transform.position,lease.Center);
                if(withdraw>peak)peak=withdraw;
                if(fired && matched<stock.Length)
                    matchedDrift=Mathf.Max(matchedDrift,Mathf.Abs(withdraw-stock[matched++]));
                if(f.Kind==DeadAirThreat.EqualizerJump && Mathf.Abs(f.Age-DeadAirEqualizer.At(tell.Club,support.x))<.021f)
                    window=withdraw>DeadAirEqualizer.Height+.2f;
                minActual=Mathf.Min(minActual,AssertRadial(lease));
                if(f.Kind==DeadAirThreat.None)break;
            }
            if(hop)
            {
                Assert.That(fired && window,Is.True);
                Assert.That(peak,Is.GreaterThan(DeadAirEqualizer.Height+.24f));
                Assert.That(_player.Combat.Health.PreciseCurrent,Is.EqualTo(before));
                Assert.That(matched,Is.EqualTo(stock.Length));
                Assert.That(matchedDrift,Is.LessThan(.013f),"Stock and live lip takeoffs have matching radial height curves.");
            }
            else Assert.That(_player.Combat.Health.PreciseCurrent,Is.LessThan(before));
            Assert.That(_player.Motor.Grounded,Is.True);
            Assert.That(Vector3.Distance(_player.transform.position,target),Is.LessThan(.06f));
            var endRadial=(_player.transform.position-lease.Center).normalized;
            Assert.That(Vector3.Dot(endRadial,radial),Is.GreaterThan(.996f));
            Assert.That(Vector3.Dot(_player.Motor.Up,-radial),Is.GreaterThan(.99f));
            Debug.Log($"DEAD_AIR_EQ_MATCH support={pose} hop={hop} start={settled:F4} end={_player.transform.position:F4} center={lease.Center:F4} actualMinDot={minActual:F8} nominalEndDot={Vector3.Dot(_player.Motor.Up,-radial):F8} matchedTicks={matched} heightDeltaMax={matchedDrift:F5}m");
        }

        private void AssertQuiet()
        {
            Assert.That(_boss.Attacks.Forecast.Kind,Is.EqualTo(DeadAirThreat.None),"Control has no armed telegraph.");
            Assert.That(_boss.Attacks.Current.Kind,Is.EqualTo(DeadAirThreat.None),"Control has no live contact wave.");
        }

        private float AssertRadial(DeadAirSurfaceLock lease)
        {
            var motor=_player.Motor;
            Assert.That(motor.SurfaceLock,Is.SameAs(lease));
            Assert.That(Vector3.Distance(_boss.Center,lease.Center),Is.LessThan(.0001f));
            var inward=lease.Center-_player.transform.position;
            var ratio=Vector3.Dot(inward.normalized,motor.Up);
            Assert.That(ratio,Is.GreaterThan(.999f),"Motor up is radial to the actual capsule center.");
            if(motor.Grounded)
            {
                Assert.That(motor.Surface,Is.SameAs(lease.Hull));
                Assert.That(Vector3.Dot(inward.normalized,motor.ContactNormal),Is.GreaterThan(.999f));
                Assert.That(inward.magnitude,Is.EqualTo(lease.BodyRadius).Within(.011f));
            }
            return ratio;
        }

        private double Next(DeadAirPhase phase,double origin)
        {
            var end=DeadAirPulseQa.PlayPhase(_boss,_player,phase,origin);
            _boss.SampleQaClock(end+.001d);
            var next=end+DeadAirBeatGrid.BridgeSeconds;
            _boss.SampleQaClock(next+.001d);return next;
        }
        private void Step(bool jump=false,Vector3? destination=null)
        {
            var move=Vector2.zero;
            if(destination.HasValue)
            {
                var up=_player.Motor.Up;var ahead=GravityFrame.Tangent(_player.CameraRig.Heading,up);
                var delta=Vector3.ProjectOnPlane(destination.Value-_player.transform.position,up);
                if(delta.sqrMagnitude<.02f && Vector3.Distance(_player.transform.position,destination.Value)>3f)
                    delta=Vector3.ProjectOnPlane(_room.forward,up);
                delta=Vector3.ClampMagnitude(delta*2f,1f);
                move=new Vector2(Vector3.Dot(Vector3.Cross(up,ahead),delta),Vector3.Dot(ahead,delta));
            }
            _director.Advance(TemporalTimeline.TickDuration,new TemporalInput(move,default,jump,jump,false,default));
        }
    }
}
#endif

