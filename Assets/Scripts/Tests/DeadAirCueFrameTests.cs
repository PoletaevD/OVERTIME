using NUnit.Framework;

namespace Overtime.Tests
{
    public sealed class DeadAirCueFrameTests
    {
        [Test]
        public void BothVisualTargetsUseCalibratedShotWindowAtEveryTempo()
        {
            foreach (var phase in new[] { DeadAirPhase.Carrier, DeadAirPhase.Blackout, DeadAirPhase.Reprise })
            {
                var clock = new DeadAirBeatGrid(31d);
                const float latency = .075f;
                const long absoluteStart = 64;
                var hit = DeadAirBeatGrid.Time(2, phase) + latency;
                var early = Draw(clock, phase, hit - .25d, absoluteStart, latency, false);
                var closer = Draw(clock, phase, hit - .12d, absoluteStart, latency, false);
                var center = Draw(clock, phase, hit, absoluteStart, latency, false);
                Assert.That(early.HasGuide && closer.HasGuide && center.HasGuide, Is.True);
                Assert.That(early.Convergence, Is.LessThan(closer.Convergence));
                Assert.That(closer.Open, Is.False);
                Assert.That(center.Open, Is.True);
                Assert.That(center.Convergence, Is.EqualTo(1f).Within(.00001f));
                Assert.That(center.Token, Is.EqualTo(66));
                Assert.That(center.OffsetFromCue, Is.EqualTo(0d).Within(1e-8));
                foreach (var offset in new[] { -.159d, -.101d, -.099d, 0d, .099d, .101d, .159d })
                {
                    foreach (var assist in new[] { false, true })
                    {
                        var frame = Draw(clock, phase, hit + offset, absoluteStart, latency, assist);
                        var result = clock.Ask(hit + offset, phase, absoluteStart, long.MaxValue, latency, assist, true, true, out _);
                        Assert.That(frame.Open, Is.EqualTo(result == DeadAirFeedback.Perfect), $"{phase}: {offset:+0.000;-0.000} s");
                    }
                }
            }
        }

        [Test]
        public void SilentBeatsUseSeparateGeometryAndDisappearAfterSingleUse()
        {
            var clock = new DeadAirBeatGrid(0d);
            var phase = DeadAirPhase.Blackout;
            foreach (var beat in new[] { 15, 31 })
            {
                var time = DeadAirBeatGrid.Time(beat, phase);
                var charge = Draw(clock, phase, time - .16d, 0, 0f, false);
                Assert.That(charge.Silent && charge.HasGuide, Is.True);
                Assert.That(charge.Open, Is.False);
                Assert.That(clock.Ask(time, phase, 0, long.MaxValue, 0f, false, true, true, out var token), Is.EqualTo(DeadAirFeedback.SilentPerfect));
                var before = Draw(clock, phase, time, 0, 0f, false);
                Assert.That(before.Open, Is.True);
                Assert.That(before.Token, Is.EqualTo(token));
                clock.Commit(token);
                var after = clock.Describe(time, phase, 0, long.MaxValue, 0f, false, true, true, DeadAirFeedback.SilentPerfect, .04d);
                Assert.That(after.Token, Is.Not.EqualTo(token));
                Assert.That(after.Open, Is.False);
                Assert.That(after.Successful && after.ShapeCode == 1, Is.True);
            }
        }

        [Test]
        public void BridgeRejectsOldBeatAndPausedTailPreservesExactIncomingEpoch()
        {
            var old = DeadAirPhase.Blackout;
            var incoming = DeadAirPhase.Reprise;
            const long boundary = 32;
            var oldBar = DeadAirBeatGrid.Time(boundary, old);
            var start = oldBar + DeadAirBeatGrid.BridgeSeconds;
            Assert.That(DeadAirBeatGrid.BridgeSeconds * DeadAirBeatGrid.SampleRate, Is.EqualTo(38400d));
            var grid = new DeadAirBeatGrid(9d);
            var stopped = grid.Describe(oldBar - .02d, old, 0, boundary, 0f, false, true, true, DeadAirFeedback.None, 1d);
            Assert.That(stopped.HasGuide || stopped.Open, Is.False);
            var pauseAt = grid.Dsp(oldBar + .32d);
            grid.Freeze(pauseAt);
            Assert.That(Draw(grid, old, oldBar + .32d, 0, 0f, false).Active, Is.False);
            grid.Resume(pauseAt + 5d);
            var release = grid.Dsp(start);
            Assert.That(release - grid.Dsp(oldBar), Is.EqualTo(.8d).Within(1e-8d));
            Assert.That(grid.Seconds(release - .001d) - start, Is.LessThan(0d));
            var reappear = Draw(grid, incoming, grid.Seconds(release) - start, boundary, 0f, false);
            Assert.That(reappear.Active && reappear.Open && !reappear.Silent, Is.True);
            Assert.That(reappear.Token, Is.EqualTo(boundary));
        }

        [Test]
        public void FeedbackShapeDoesNotDependOnHue()
        {
            var grid = new DeadAirBeatGrid(5d);
            var phase = DeadAirPhase.Carrier;
            var cue = DeadAirBeatGrid.Time(2, phase);
            var early = grid.Describe(cue - .15d,phase,0,long.MaxValue,0f,false,true,true,DeadAirFeedback.Early,.04d);
            var late = grid.Describe(cue + .13d,phase,0,long.MaxValue,0f,false,true,true,DeadAirFeedback.Late,.04d);
            var hit = grid.Describe(cue,phase,0,long.MaxValue,0f,false,true,true,DeadAirFeedback.Perfect,.04d);
            Assert.That(early.ShapeCode, Is.EqualTo(2));
            Assert.That(late.ShapeCode, Is.EqualTo(3));
            Assert.That(hit.ShapeCode, Is.EqualTo(1));
            Assert.That(DeadAirCueFrame.Response(DeadAirCueFrame.ResultSeconds + .01d), Is.Zero);
        }

        private static DeadAirCueFrame Draw(DeadAirBeatGrid clock, DeadAirPhase phase,double time,long first,float latency,bool assist)
            => clock.Describe(time,phase,first,long.MaxValue,latency,assist,true,true,DeadAirFeedback.None,1d);
    }
}
