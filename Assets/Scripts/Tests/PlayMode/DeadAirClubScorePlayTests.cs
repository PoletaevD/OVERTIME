#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    internal static class DeadAirClubQaSeed
    {
        internal static int Find(bool safe,DeadAirPhase? phase=null)
        {
            for(int i=0;i<4000;i++)
            {
                var ok=phase.HasValue
                    ? DeadAirClubScore.StartsInSafePocket(i,phase.Value,0)==safe
                    : DeadAirClubScore.StartsInSafePocket(i,DeadAirPhase.Carrier,0)==safe &&
                      DeadAirClubScore.StartsInSafePocket(i,DeadAirPhase.Blackout,0)==safe &&
                      DeadAirClubScore.StartsInSafePocket(i,DeadAirPhase.Reprise,0)==safe;
                if(ok)return i;
            }
            throw new System.InvalidOperationException("No seed exhibited the requested spatial variant.");
        }
    }
    public sealed class DeadAirClubScorePlayTests
    {
        private TemporalDirector _director; private PlaygroundPlayer _player; private DeadAirEncounter _boss;
        [UnitySetUp]
        public IEnumerator OpenUpperAnnexAndWalkThroughEntry()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route=Object.FindAnyObjectByType<SectorRoute>();_player=Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director=Object.FindAnyObjectByType<TemporalDirector>();_player.enabled=false;_director.ExecutorTestInvulnerable=false;
            Assert.That(route.DebugTravelCampaign(route.RoomCount-1,0),Is.True);while(route.Transferring)yield return null;
            DeadAirWalkIn.FromRoomEntry(_director,route,_player);
            _boss=route.Current.DeadAir;_boss.SampleQaClock(0);
            Assert.That(_boss.Active && _boss.AttackDamageAllowed && _player.Motor.SurfaceLock.Active,Is.True);
        }
        private void Tick(int count,Vector3? dest=null)
        {
            for(int i=0;i<count;i++){
                var move=Vector2.zero;
                if(dest.HasValue){
                    var up=_player.Motor.Up;var f=GravityFrame.Tangent(_player.CameraRig.Heading,up);
                    var delta=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(dest.Value-_player.transform.position,up)*2f,1f);
                    move=new Vector2(Vector3.Dot(Vector3.Cross(up,f),delta),Vector3.Dot(f,delta));
                }
                _director.Advance(TemporalTimeline.TickDuration,new TemporalInput(move,default,false,false,false,default));
            }
        }
        private double NextPhase(DeadAirPhase phase,double origin)
        {
            var ends=DeadAirPulseQa.PlayPhase(_boss,_player,phase,origin,phase==DeadAirPhase.Blackout?2:0);
            _boss.SampleQaClock(ends+.001);var start=ends+DeadAirBeatGrid.BridgeSeconds;
            _boss.SampleQaClock(start+.001);return start;
        }
        [TestCase(1,0,false)][TestCase(1,1,false)][TestCase(1,-1,true)][TestCase(1,2,true)]
        [TestCase(2,0,false)][TestCase(2,1,false)][TestCase(2,-1,true)][TestCase(2,2,true)]
        [TestCase(3,0,false)][TestCase(3,1,false)][TestCase(3,-1,true)][TestCase(3,2,true)]
        public void NativeHealthOnlyChangesOnAnnouncedParts(int phaseNumber,int path,bool reduced)
        {
            var phase=(DeadAirPhase)phaseNumber;double origin=0;
            var safePocket=path==2;_player.CameraRig.ReducedMotion=reduced;
            _boss.Attacks.ScoreSeed=DeadAirClubQaSeed.Find(safePocket,phase);
            if(phaseNumber>1)origin=NextPhase(DeadAirPhase.Carrier,0);
            if(phaseNumber>2)origin=NextPhase(DeadAirPhase.Blackout,origin);
            Assert.That(_boss.Phase,Is.EqualTo(phase));var beat=DeadAirBeatGrid.SecondsPerBeat(phase);
            _boss.SampleQaClock(origin+3*beat+.001);Tick(2);
            var tell=_boss.Attacks.Forecast;var m=tell.Club;
            var expected=phaseNumber==1?DeadAirThreat.NeedleSweep:phaseNumber==2?DeadAirThreat.AmpGate:DeadAirThreat.DropCells;
            Assert.That(tell.Kind,Is.EqualTo(expected));
            Assert.That(m.SafePocket,Is.EqualTo(safePocket));var hp=_player.Combat.Health.PreciseCurrent;
            bool leave=path is -1 or 1;
            var foot=m.Metres((tell.Target-_boss.Center).normalized);
            var c=leave?new Vector2(foot.x,0f):foot;
            Assert.That(m.Highway,Is.True);
            Assert.That(DeadAirClubScore.Footprint(tell,foot,3)>=0,Is.EqualTo(!safePocket));
            Assert.That(DeadAirClubScore.Footprint(tell,c,3)<0,Is.EqualTo(safePocket || leave));
            var dt=DeadAirHighway.Lead(phase)*beat;
            Assert.That(dt,Is.GreaterThanOrEqualTo(DeadAirHighway.Need(foot,c,_player.Motor.MovementSpeed)));
            var dest=_boss.Center+m.Unit(c.x,c.y)*m.Radius;
            Tick(60); // actual half-second reaction at the original support.
            Tick((int)(dt/TemporalTimeline.TickDuration)-62,dest);
            Assert.That(Vector3.Distance(_player.transform.position,dest),Is.LessThan(.36f));
            Assert.That(_player.Combat.Health.PreciseCurrent,Is.EqualTo(hp),"No tell damage");
            _boss.SampleQaClock(origin+(3+DeadAirHighway.Lead(phase))*beat+.001);Tick(2,dest);
            Assert.That(_boss.Attacks.Current.Kind,Is.EqualTo(expected));
            if(phase==DeadAirPhase.Reprise && leave)
            {
                Tick(Mathf.CeilToInt(DeadAirHighway.TransferStart(m)/(float)TemporalTimeline.TickDuration)+1,dest);
                var next=_boss.Center+m.Unit(c.x,DeadAirHighway.Shift(m))*m.Radius;
                Tick(60);
                Tick(Mathf.FloorToInt((DeadAirHighway.TransferEnd(m)-DeadAirHighway.TransferStart(m))/(float)TemporalTimeline.TickDuration)-63,next);
                Assert.That(Vector3.Distance(_player.transform.position,next),Is.LessThan(.45f));
                dest=next;
            }
            Tick(Mathf.CeilToInt(DeadAirClubScore.Tail(tell)/(float)TemporalTimeline.TickDuration)+2,dest);
            if(safePocket || leave)Assert.That(_player.Combat.Health.PreciseCurrent,Is.EqualTo(hp));
            else Assert.That(_player.Combat.Health.PreciseCurrent,Is.LessThan(hp));
            Assert.That(_boss.Attacks.Current.Kind,Is.EqualTo(DeadAirThreat.None));
        }
    }
}
#endif
