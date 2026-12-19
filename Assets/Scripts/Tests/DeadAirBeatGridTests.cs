using NUnit.Framework;

namespace Overtime.Tests
{
    public sealed class DeadAirBeatGridTests
    {
        private DeadAirBeatGrid _grid;

        [SetUp]
        public void Prepare() => _grid = new DeadAirBeatGrid(12d);

        [TestCase(-.102d, false, 0f, (int)DeadAirFeedback.Early)]
        [TestCase(-.100d, false, 0f, (int)DeadAirFeedback.Perfect)]
        [TestCase(.120d, false, 0f, (int)DeadAirFeedback.Late)]
        [TestCase(.120d, true, 0f, (int)DeadAirFeedback.Perfect)]
        [TestCase(.120d, false, .05f, (int)DeadAirFeedback.Perfect)]
        [TestCase(-.600d, false, 0f, (int)DeadAirFeedback.OffGrid)]
        public void ActualBeatOnlyObeysSignedLatencyAndWindow(double offset, bool assist, float latency, int expected)
        {
            var time = DeadAirBeatGrid.Time(2, DeadAirPhase.Carrier) + offset;
            Assert.That(_grid.Ask(time, DeadAirPhase.Carrier, 0, long.MaxValue, latency, assist, true, true, out _),
                Is.EqualTo((DeadAirFeedback)expected));
        }

        [Test]
        public void SilentBeatsAreScoredOnceWithoutDependingOnSoundPlayback()
        {
            Assert.That(DeadAirBeatGrid.IsSilent(DeadAirPhase.Blackout, 15), Is.True);
            Assert.That(DeadAirBeatGrid.IsSilent(DeadAirPhase.Blackout, 31), Is.True);
            Assert.That(DeadAirBeatGrid.IsSilent(DeadAirPhase.Carrier, 15), Is.False);
            foreach (var beat in new long[] { 15, 31, 47 })
            {
                var time = DeadAirBeatGrid.Time(beat, DeadAirPhase.Blackout);
                Assert.That(_grid.Ask(time, DeadAirPhase.Blackout, 0, long.MaxValue, 0f, false, true, true, out var token), Is.EqualTo(DeadAirFeedback.SilentPerfect));
                _grid.Commit(token);
                Assert.That(_grid.Ask(time, DeadAirPhase.Blackout, 0, long.MaxValue, 0f, false, true, true, out _), Is.EqualTo(DeadAirFeedback.Repeat));
            }
        }

        [Test]
        public void FreezePreservesPositionAndSpentTokenThroughLongPause()
        {
            _grid.Commit(8);
            _grid.Freeze(16.837d);
            Assert.That(_grid.Seconds(104.15d), Is.EqualTo(4.837d).Within(1e-8));
            Assert.That(_grid.Ask(4.837d, DeadAirPhase.Carrier, 0, long.MaxValue, 0, true, true, true, out _), Is.EqualTo(DeadAirFeedback.Locked));
            _grid.Resume(105d);
            Assert.That(_grid.Epoch, Is.EqualTo(12d));
            Assert.That(_grid.Seconds(105.1d), Is.EqualTo(4.837d).Within(1e-8));
            Assert.That(_grid.Ask(4.837d, DeadAirPhase.Carrier, 0, long.MaxValue, 0, true, true, true, out _), Is.EqualTo(DeadAirFeedback.Repeat));
            Assert.That(DeadAirBeatGrid.LoopSample(4.837d, DeadAirPhase.Carrier), Is.EqualTo(232176));
        }

        [Test]
        public void BarChangeRejectsPretriggerAndLeavesFirstNewBeatAvailable()
        {
            var carrierBar = DeadAirBeatGrid.Time(32, DeadAirPhase.Carrier);
            Assert.That(DeadAirBeatGrid.NextBar(carrierBar - .04d, 32, DeadAirPhase.Carrier), Is.EqualTo(36));
            Assert.That(DeadAirBeatGrid.NextBar(carrierBar - .30d, 32, DeadAirPhase.Carrier), Is.EqualTo(32));
            Assert.That(_grid.Ask(DeadAirBeatGrid.Time(32, DeadAirPhase.Blackout) - .06d, DeadAirPhase.Blackout, 0, 32, 0f, false, true, true, out _), Is.EqualTo(DeadAirFeedback.Locked));
            Assert.That(_grid.Ask(0d, DeadAirPhase.Reprise, 32, long.MaxValue, 0f, false, true, true, out var token), Is.EqualTo(DeadAirFeedback.Perfect));
            Assert.That(token, Is.EqualTo(32));
        }
        [Test]
        public void NativeVibrantCadenceAndExactAuthoredSampleCountsAgree()
        {
            foreach (var phase in new[] { DeadAirPhase.Carrier, DeadAirPhase.Blackout, DeadAirPhase.Reprise })
            {
                const int count = 921600;
                const double quarter = .6d;
                var spot = DeadAirBeatGrid.Time(2, phase);
                Assert.That(DeadAirBeatGrid.SecondsPerBeat(phase), Is.EqualTo(quarter).Within(1e-10d));
                Assert.That(DeadAirBeatGrid.Time(32, phase) * 48000d, Is.EqualTo(count).Within(1e-8));
                Assert.That(DeadAirBeatGrid.LoopSample(DeadAirBeatGrid.Time(32, phase), phase), Is.Zero);
                Assert.That(_grid.Ask(spot - .115d, phase, 0, long.MaxValue, 0, false, true, true, out _), Is.EqualTo(DeadAirFeedback.Early));
                Assert.That(_grid.Ask(spot + .115d, phase, 0, long.MaxValue, 0, false, true, true, out _), Is.EqualTo(DeadAirFeedback.Late));
                Assert.That(_grid.Ask(spot + .115d, phase, 0, long.MaxValue, 0, true, true, true, out _), Is.EqualTo(DeadAirFeedback.Perfect));
                var warning = DeadAirThreatRules.IntroBeats + DeadAirThreatRules.WarningBeat;
                var launch = DeadAirThreatRules.IntroBeats + DeadAirThreatRules.LaunchBeat;
                Assert.That(DeadAirBeatGrid.Time(warning, phase), Is.GreaterThanOrEqualTo(4d));
                Assert.That(DeadAirBeatGrid.Time(launch - warning, phase), Is.EqualTo(1.2d).Within(1e-10d));
            }
        }
    }
}

