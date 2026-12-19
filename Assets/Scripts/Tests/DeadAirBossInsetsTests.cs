using NUnit.Framework;
using UnityEngine;

namespace Overtime
{
    internal sealed class DeadAirBossInsetsTests
    {
        [Test]
        public void CalibratedOpticalFrameKeepsArtInBodyUpAndForward()
        {
            var up = new Vector3(.2f, .8f, -.3f);
            var forward = new Vector3(-.6f, .3f, .65f);
            Assert.That(DeadAirBossInsets.TryBasis(up, forward, out var frame), Is.True);
            Assert.That(Vector3.Dot(frame * Vector3.up, up.normalized), Is.GreaterThan(.999f));
            Assert.That(Vector3.Dot(frame * Vector3.forward, Vector3.ProjectOnPlane(forward, up).normalized), Is.GreaterThan(.999f));
            Assert.That(DeadAirBossInsets.TryBasis(Vector3.up, Vector3.up, out _), Is.False);
        }

        [TestCase(0d, 0f)]
        [TestCase(449d, .72f)]
        [TestCase(83.1d, -.3f)]
        [TestCase(double.NaN, 0f)]
        public void OrnamentMotionIsBoundedDeterministicAndBeatCyclic(double seconds, float beat)
        {
            var sampled = DeadAirBossInsets.OrnamentGain(seconds, beat, .27f);
            Assert.That(sampled, Is.InRange(0f, 1f));
            Assert.That(DeadAirBossInsets.OrnamentGain(seconds, beat + 1f, .27f), Is.EqualTo(sampled).Within(1e-5f));
        }
    }
}

