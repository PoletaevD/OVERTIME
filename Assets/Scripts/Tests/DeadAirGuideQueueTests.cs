using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirGuideQueueTests
    {
        private const long Start = 64;
        private const float Calibration = .073f;

        [Test]
        public void ConsecutiveQueuedCuesUseTheSameCalibratedNativeHundredBpmGrid()
        {
            var clock = new DeadAirBeatGrid(12d);
            var shot = Read(clock, DeadAirPhase.Carrier, .2d + Calibration);
            Assert.That(DeadAirBeatGrid.NativeSamplesPerBeat, Is.EqualTo(28800));
            Assert.That(shot.Guides.Count, Is.EqualTo(2));
            Assert.That(shot.Guides[0].Token, Is.EqualTo(Start + 2));
            Assert.That(shot.Guides[0].OffsetFromCue, Is.EqualTo(-1d).Within(1e-8d));
            Assert.That(shot.Guides[1].Token, Is.EqualTo(Start + 4));
            Assert.That(shot.Guides[1].OffsetFromCue, Is.EqualTo(-2.2d).Within(1e-8d));
            Assert.That(shot.HasGuide, Is.False, "The original in-weapon screen remains on its short forecast.");

            var first = DeadAirBeatGrid.Time(2,DeadAirPhase.Carrier) + Calibration;
            var exact = Read(clock,DeadAirPhase.Carrier,first);
            Assert.That(exact.HasGuide && exact.Open && exact.Guides[0].Open,Is.True);
            Assert.That(exact.Token, Is.EqualTo(exact.Guides[0].Token));
            Assert.That(clock.Ask(first, DeadAirPhase.Carrier, Start, long.MaxValue, Calibration,
                false,true,true,out var token), Is.EqualTo(DeadAirFeedback.Perfect));
            Assert.That(token, Is.EqualTo(exact.Token));

            clock.Commit(token);
            var follow = Read(clock,DeadAirPhase.Carrier,first);
            Assert.That(follow.Guides[0].Token, Is.EqualTo(Start + 4));
            Assert.That(follow.Guides[0].OffsetFromCue, Is.EqualTo(-1.2d).Within(1e-8d));
        }

        [Test]
        public void SilentBeatsHaveTheirOwnSlotsAndNoForecastCanCrossThePhaseStop()
        {
            var clock = new DeadAirBeatGrid(0d);
            var phase = DeadAirPhase.Blackout;
            var t = DeadAirBeatGrid.Time(14,phase) - .035d + Calibration;
            var cluster = Read(clock,phase,t);
            Assert.That(cluster.Guides.Count, Is.EqualTo(3));
            Assert.That(cluster.Guides[0].Token, Is.EqualTo(Start+14));
            Assert.That(cluster.Guides[1].Token, Is.EqualTo(Start+15));
            Assert.That(cluster.Guides[2].Token, Is.EqualTo(Start+16));
            Assert.That(cluster.Guides[0].Silent || cluster.Guides[2].Silent, Is.False);
            Assert.That(cluster.Guides[1].Silent, Is.True);

            var wrap = Read(clock,phase,DeadAirBeatGrid.Time(31,phase) - .016d + Calibration);
            Assert.That(wrap.Guides.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(wrap.Guides[0].Silent, Is.True);
            Assert.That(wrap.Guides[1].Token, Is.EqualTo(Start+32));
            var settled = Read(clock,phase,DeadAirBeatGrid.Time(31,phase) - .016d + Calibration,Start+32);
            Assert.That(settled.Guides.Count, Is.EqualTo(1));
            Assert.That(settled.Guides[0].Token, Is.EqualTo(Start+31));
        }

        [Test]
        public void PauseAndBridgeDoNotAdvanceOrShowOldForecastInTheNewPhase()
        {
            var grid = new DeadAirBeatGrid(33d);
            var phase = DeadAirPhase.Carrier;
            var t = .2d + Calibration;
            var before = Read(grid,phase,t);
            var freezeAt = grid.Dsp(t);
            grid.Freeze(freezeAt);
            var frozen = Read(grid,phase,grid.Seconds(freezeAt+9d));
            Assert.That(frozen.Active || frozen.HasGuide,Is.False);
            Assert.That(frozen.Guides.Count, Is.Zero);

            grid.Resume(freezeAt+10d);
            var resumed = Read(grid,phase,grid.Seconds(grid.Dsp(t)));
            Assert.That(resumed.Guides.Count, Is.EqualTo(before.Guides.Count));
            Assert.That(resumed.Guides[0].Token, Is.EqualTo(before.Guides[0].Token));
            Assert.That(resumed.Guides[0].OffsetFromCue, Is.EqualTo(before.Guides[0].OffsetFromCue).Within(1e-8d));
            var bridge = new DeadAirCueFrame(true,false,false,false,false,long.MinValue,0d,0f,phase,
                DeadAirFeedback.OffGrid,1,true);
            Assert.That(bridge.Transition && bridge.Guides.Count==0 && bridge.GuideResult==DeadAirGuideResult.None,Is.True);
            var next = grid.Describe(0d,DeadAirPhase.Blackout,Start+12,long.MaxValue,0f,
                false,true,true,DeadAirFeedback.None,0d);
            Assert.That(next.Guides[0].Token, Is.EqualTo(Start+12));
            Assert.That(next.Guides[0].Open, Is.True);
        }

        [Test]
        public void ForecastFadeAndSpacingCannotOverlapAt720pOr1080p()
        {
            var a = DeadAirHud.GuideShape(false,true);
            var b = DeadAirHud.GuideShape(true,true);
            var aHalf = DeadAirHud.HalfWidth(a.Size,a.Angle,DeadAirHud.GuideStroke);
            var bHalf = DeadAirHud.HalfWidth(b.Size,b.Angle,DeadAirHud.GuideStroke);
            Assert.That(a.Size,Is.EqualTo(new Vector2(5.55f,43f)));
            Assert.That(DeadAirHud.GuideShape(false,false).Size,Is.EqualTo(new Vector2(5.55f,38f)));
            Assert.That(b.Size,Is.EqualTo(new Vector2(5.75f,21.3f)));
            Assert.That(aHalf,Is.EqualTo(8.25f).Within(.002f));
            Assert.That(bHalf,Is.EqualTo(aHalf).Within(.002f));
            Assert.That(DeadAirHud.GuideStroke,Is.EqualTo(2.75f));
            Assert.That(DeadAirHud.GuideInset(0d),Is.EqualTo(11.5f));
            Assert.That(DeadAirHud.GuideInset(-DeadAirGuideQueue.LeadSeconds),Is.EqualTo(185.5f));
            Assert.That(DeadAirHud.GuideInset(-1.35d),Is.GreaterThan(120f));
            for (var i = 0; i <= 18; i++)
            {
                var near = DeadAirHud.GuideInset(-i*.1d);
                var far = DeadAirHud.GuideInset(-(i*.1d+.6d));
                var gap = far - near - Mathf.Max(aHalf,bHalf)*2f;
                Assert.That(gap*(720f / 1080f), Is.GreaterThan(3f), "Closest valid spacing must leave a distinguishable dark gap.");
            }
            Assert.That((11.5f - 9.15f)*720f/1080f,Is.GreaterThan(1.5f));
            Assert.That(DeadAirHud.GuideOpacity(-2.4d,false,true,.1d),Is.Zero);
            Assert.That(DeadAirHud.GuideOpacity(-2.31d,false,true,.1d),Is.GreaterThan(.03f));
            Assert.That(DeadAirHud.GuideOpacity(-1.83d,false,true,.1d),Is.GreaterThan(.45f));
            Assert.That(DeadAirHud.GuideOpacity(0d,true,true,.1d),Is.EqualTo(1f).Within(.0001f));
            Assert.That(DeadAirHud.GuideOpacity(.1d,true,true,.1d),Is.Zero);
            Assert.That(DeadAirHud.GuideOpacity(-.1d,false,false,.1d),Is.LessThan(.5f));
        }

        [Test]
        public void LandingTicksStayOutsideTheAimApertureAndMatchEveryBladeCenter()
        {
            foreach (var silent in new[] { false, true })
            foreach (var open in new[] { false, true })
            {
                var blade = DeadAirHud.GuideShape(silent,open);
                var center = DeadAirHud.GuideInset(0d) + DeadAirHud.HalfWidth(blade.Size,blade.Angle,DeadAirHud.GuideStroke);
                Assert.That(center,Is.EqualTo(DeadAirHud.TargetCenter).Within(.001f));
            }

            var targetInner = DeadAirHud.TargetCenter - DeadAirHud.HalfWidth(DeadAirHud.TargetSize,0f,DeadAirHud.TargetStroke);
            Assert.That(targetInner,Is.GreaterThan(DeadAirHud.AimInset));
            Assert.That((targetInner - 9.15f) * 720f/1080f,Is.GreaterThan(4f));

            var grid = new DeadAirBeatGrid(12d);
            var far = Read(grid, DeadAirPhase.Carrier,.2d+Calibration);
            var near = Read(grid, DeadAirPhase.Carrier,1.2d+Calibration);
            Assert.That(DeadAirHud.TargetOpacity(far),Is.InRange(.4f,.55f));
            Assert.That(DeadAirHud.TargetOpacity(near),Is.InRange(.55f,.69f));
            Assert.That(DeadAirHud.TargetOpacity(far),Is.LessThan(DeadAirHud.TargetOpacity(near)));
            var locked = grid.Describe(1.2d+Calibration,DeadAirPhase.Carrier,Start,long.MaxValue,Calibration,
                false,true,false,DeadAirFeedback.None,0d);
            Assert.That(locked.Guides.Count,Is.Positive,"A reload does not erase the advance pattern.");
            Assert.That(DeadAirHud.TargetOpacity(locked),Is.Zero,"A reload does not promise a playable landing.");
            var noBeat = Read(grid, DeadAirPhase.Carrier,.2d+Calibration,Start+2);
            Assert.That(noBeat.Active && noBeat.Guides.Count==0,Is.True);
            Assert.That(DeadAirHud.TargetOpacity(noBeat),Is.Zero);
            Assert.That(DeadAirHud.TargetOpacity(default),Is.Zero);
            var bridge = new DeadAirCueFrame(true,false,false,false,true,long.MinValue,0d,0f,DeadAirPhase.Carrier,
                DeadAirFeedback.None,0f,true,near.Guides);
            Assert.That(DeadAirHud.TargetOpacity(bridge),Is.Zero);
        }

        [TestCase((int)DeadAirPhase.Carrier)]
        [TestCase((int)DeadAirPhase.Blackout)]
        [TestCase((int)DeadAirPhase.Reprise)]
        public void ReceiverClosesOnlyOnTheAcceptedTapWindow(int which)
        {
            var phase = (DeadAirPhase)which;
            var grid = new DeadAirBeatGrid(12d);
            foreach (var assist in new[] { false, true })
            foreach (var beat in phase == DeadAirPhase.Blackout ? new[] { 2L, 15L } : new[] { 2L })
            {
                var window = assist ? DeadAirBeatGrid.AssistWindow : DeadAirBeatGrid.StandardWindow;
                foreach (double offset in new[] { -window-.004, -window+.004, -.026, 0, .026, window-.004, window+.004 })
                {
                    var second = DeadAirBeatGrid.Time(beat, phase) + Calibration + offset;
                    var frame = grid.Describe(second, phase, Start, long.MaxValue, Calibration, assist, true, true, DeadAirFeedback.None, 1d);
                    var actual = grid.Ask(second, phase, Start, long.MaxValue, Calibration, assist, true, true, out _);
                    var accepted = actual is DeadAirFeedback.Perfect or DeadAirFeedback.SilentPerfect;
                    Assert.That(DeadAirHud.CanLockTiming(frame), Is.EqualTo(accepted), $"{phase} beat {beat}; {offset:F3}s");
                    if (accepted)
                        Assert.That(DeadAirHud.LockStrength(offset,window, false), Is.InRange(.57f, 1f));
                }
                Assert.That(DeadAirHud.LockStrength(-.026d,window,true), Is.EqualTo(1f));
                Assert.That(DeadAirHud.LockStrength(.026d,window,true), Is.EqualTo(1f));
                Assert.That(DeadAirHud.LockStrength(window+.004d,window,true), Is.Zero);
            }

            var odd = DeadAirBeatGrid.Time(1, phase) + Calibration;
            var idle = grid.Describe(odd, phase, Start, long.MaxValue, Calibration, false, true, true, DeadAirFeedback.None, 1d);
            Assert.That(idle.Guides.Count, Is.Positive, "Coming bars remain without suggesting an invalid tap.");
            Assert.That(DeadAirHud.CanLockTiming(idle), Is.False);
            var valid = DeadAirBeatGrid.Time(2, phase) + Calibration;
            var locked = grid.Describe(valid, phase, Start, long.MaxValue, Calibration, false, true, false, DeadAirFeedback.None, 1d);
            Assert.That(DeadAirHud.CanLockTiming(locked), Is.False);
            grid.Commit(Start + 2);
            var repeat = grid.Describe(valid,phase,Start,long.MaxValue,Calibration,false,true,true,DeadAirFeedback.None,1d);
            Assert.That(DeadAirHud.CanLockTiming(repeat), Is.False, "Committed beat cannot indicate fire a second time.");
            Assert.That(DeadAirHud.CanLockTiming(default), Is.False);
        }

        [TestCase((int)DeadAirFeedback.Perfect, (int)DeadAirGuideResult.Good)]
        [TestCase((int)DeadAirFeedback.SilentPerfect, (int)DeadAirGuideResult.Good)]
        [TestCase((int)DeadAirFeedback.Early, (int)DeadAirGuideResult.Timing)]
        [TestCase((int)DeadAirFeedback.Late, (int)DeadAirGuideResult.Timing)]
        [TestCase((int)DeadAirFeedback.OffGrid, (int)DeadAirGuideResult.Timing)]
        [TestCase((int)DeadAirFeedback.Aim, (int)DeadAirGuideResult.Aim)]
        [TestCase((int)DeadAirFeedback.Locked, (int)DeadAirGuideResult.None)]
        [TestCase((int)DeadAirFeedback.Repeat, (int)DeadAirGuideResult.None)]
        public void FeedbackRoutesOnlyJudgedTimingToRed(int response, int expected)
        {
            var grid = new DeadAirBeatGrid(12d);
            var result = grid.Describe(.54d,DeadAirPhase.Carrier,0,long.MaxValue,0f,
                false,true,true,(DeadAirFeedback)response,.03d);
            Assert.That(result.Guides.Count, Is.GreaterThan(0));
            Assert.That(result.GuideResult,Is.EqualTo((DeadAirGuideResult)expected));
            var ink = DeadAirHud.ResultInk(result.GuideResult,response==(int)DeadAirFeedback.SilentPerfect);
            if (result.GuideResult == DeadAirGuideResult.Timing)
                Assert.That(ink.r,Is.GreaterThan(ink.g*2));
            else
                Assert.That(ink.r,Is.LessThanOrEqualTo(ink.g*2));
        }

        [Test]
        public void RetiredGuideTokensStayRetiredThroughResumeButNeverSpillIntoTheNextPhase()
        {
            var grid = new DeadAirBeatGrid(12d);
            var phase = DeadAirPhase.Blackout;
            const double at = 8.818d;
            const float latency = .037f;
            double local = at + latency;
            DeadAirCueFrame Paint(double time) => grid.Describe(time,phase,Start,Start+22,
                latency,true,true,true,DeadAirFeedback.None,0d);

            var before = Paint(local);
            Assert.That(before.Guides.Count, Is.EqualTo(3));
            Assert.That(grid.RetireTravelling(local,phase,Start,Start+22,latency,true), Is.True);
            Assert.That(Paint(local).Guides.Count, Is.Zero);
            Assert.That(Paint(local+.015d).Guides.Count, Is.Zero);
            Assert.That(grid.Epoch, Is.EqualTo(12d));
            var dsp = grid.Dsp(local + .025d);
            grid.Freeze(dsp);
            Assert.That(grid.Seconds(dsp + 10d), Is.EqualTo(local + .025d).Within(1e-8d));
            Assert.That(grid.RetireTravelling(local,phase,Start,Start+22,latency,true), Is.False);
            grid.Resume(dsp + 10d);
            Assert.That(Paint(grid.Seconds(grid.Dsp(local+.03d))).Guides.Count, Is.Zero);
            Assert.That(grid.Ask(9.60d+latency,phase,Start,Start+22,latency,true,true,true,out var hidden),
                Is.EqualTo(DeadAirFeedback.Locked));
            Assert.That(hidden,Is.EqualTo(long.MinValue));
            var fresh = Paint(12d + latency);
            Assert.That(fresh.Open && fresh.Guides[0].Open,Is.True);
            Assert.That(fresh.Guides[0].Token,Is.EqualTo(Start+20));
            Assert.That(grid.Ask(12d+latency,phase,Start,Start+22,latency,true,true,true,out var valid),
                Is.EqualTo(DeadAirFeedback.Perfect));
            Assert.That(valid, Is.EqualTo(fresh.Token));
            var next = grid.Describe(0d,DeadAirPhase.Reprise,Start+22,long.MaxValue,0f,
                false,true,true,DeadAirFeedback.None,0d);
            Assert.That(next.Guides[0].Open && next.Token==Start+22,Is.True);
        }

        private static DeadAirCueFrame Read(DeadAirBeatGrid clock,DeadAirPhase phase,double time,long stop = long.MaxValue)
            => clock.Describe(time,phase,Start,stop,Calibration,false,true,true,DeadAirFeedback.None,1d);
    }
}
