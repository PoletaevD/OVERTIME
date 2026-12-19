using NUnit.Framework;
namespace Overtime.Tests
{
    public sealed class DeadAirRaveTests
    {
        [Test] public void ClubLightingMakesRoomForActualCombat()
        {
            var clear = DeadAirRave.Score(DeadAirPhase.Blackout,.12d,false,0,false,false,0f);
            var busy = DeadAirRave.Score(DeadAirPhase.Blackout,.12d,false,0,false,true,0f);
            Assert.That(clear.Level,Is.GreaterThan(busy.Level));
            Assert.That(clear.Accent,Is.GreaterThan(busy.Accent));
        }

        [Test] public void ReducedPresentationIsStableOverThreeVeryDifferentActs()
        {
            for (int p=1;p<=3;++p)
            for(var i=0;i<100;++i)
            {
                var quiet=DeadAirRave.Score((DeadAirPhase)p,i*.133d,i%4==0,1,true,i%5==0,i%9*.1f);
                Assert.That(quiet.Level,Is.EqualTo(.25f));
                Assert.That(quiet.Motion,Is.Zero);
                Assert.That(quiet.Accent,Is.Zero);
            }
        }

        [Test] public void CarrierBuildsAndBlackoutOpensBrightBeforeYieldingToSilentCue()
        {
            var intro=DeadAirRave.Score(DeadAirPhase.Carrier,.12d,false,0,false,false,0f);
            var turn=DeadAirRave.Score(DeadAirPhase.Carrier,8.3d*.6d,false,0,false,false,0f);
            var drop=DeadAirRave.Score(DeadAirPhase.Blackout,.12d,false,0,false,false,0f);
            var silence=DeadAirRave.Score(DeadAirPhase.Blackout,9.3d,true,0,false,false,0f);
            Assert.That(turn.Level,Is.GreaterThan(intro.Level*1.6f));
            Assert.That(drop.Level,Is.GreaterThan(silence.Level*1.4f));
            Assert.That(DeadAirRave.VertexBudget,Is.LessThan(3100));
        }

        [Test] public void HouseTakesABreathThenLetsTheSameDropCrossTheWholeShell()
        {
            var hold=DeadAirRave.CueBreak(DeadAirPhase.Carrier,24.5f,.64f,false);
            var arrival=DeadAirRave.CueBreak(DeadAirPhase.Blackout,.22f,0f,false);
            var later=DeadAirRave.CueBreak(DeadAirPhase.Blackout,1.71f,0f,false);
            var spent=DeadAirRave.CueBreak(DeadAirPhase.Blackout,3.2f,0f,false);
            Assert.That(hold.Hush,Is.GreaterThan(.94f));
            Assert.That(hold.Power,Is.Zero);
            Assert.That(arrival.Power,Is.GreaterThan(.9f));
            Assert.That(later.Travel,Is.GreaterThan(arrival.Travel+.46f));
            Assert.That(spent.Power,Is.Zero);
        }

        [Test] public void DropGivesPrecedenceToDangerAndNeverMovesReducedMode()
        {
            var clear=DeadAirRave.CueBreak(DeadAirPhase.Reprise,.65f,0f,false);
            var tense=DeadAirRave.CueBreak(DeadAirPhase.Reprise,.65f,0f,false,true);
            var reduced=DeadAirRave.CueBreak(DeadAirPhase.Reprise,.65f,0f,true);
            Assert.That(tense.Power,Is.LessThan(clear.Power*.4f));
            Assert.That(reduced.Hush,Is.Zero);
            Assert.That(reduced.Power,Is.Zero);
            Assert.That(reduced.Travel,Is.Zero);
        }

        [Test] public void OriginalStemsMatchTheNativeDspTransport()
        {
            foreach(var k in new[]{"RaveCarrier","RaveBlackout","RaveReprise","RaveBridge12","RaveBridge23"})
            {
                var track=UnityEngine.Resources.Load<UnityEngine.AudioClip>("DeadAir/Audio/Rave/"+k);
                Assert.That(track,Is.Not.Null,k);
                Assert.That(track.frequency,Is.EqualTo(DeadAirBeatGrid.SampleRate));
                Assert.That(track.samples,Is.EqualTo(k.StartsWith("RaveBridge") ?
                    DeadAirBeatGrid.BridgeSamples : DeadAirBeatGrid.NativeSamplesPerBeat*DeadAirBeatGrid.LoopBeats));
            }
        }
    }
}
