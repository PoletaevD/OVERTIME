using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirStageMarkersTests
    {
        [TestCase(1f, 4f, 1f)]
        [TestCase(1f, -4f, 1f)]
        [TestCase(-1f, 4f, -1f)]
        [TestCase(-1f, -4f, -1f)]
        public void BearingStaysOnThePhysicalSideInFrontOfOrBehindTheEye(float x, float depth, float sign)
        {
            var p = DeadAirStageMarkers.Edge(new Vector3(x, .05f, depth), .64f, 16f / 9f, out var arrow);
            Assert.That((p.x - .5f) * sign, Is.GreaterThan(.26f));
            Assert.That(arrow.x * sign, Is.GreaterThan(.82f));
            Assert.That(p.x, Is.InRange(.0719f, .9281f));
            Assert.That(p.y, Is.InRange(.1519f, .8921f));
        }

        [Test]
        public void HiAimGroundWarningNeverDrawsInsideTheNaturalReticleAperture()
        {
            var p = DeadAirStageMarkers.Edge(new Vector3(0f, -4f, .22f), .68f, 16f / 9f, out var arrow);
            Assert.That(p.y, Is.EqualTo(.152f).Within(.0001f));
            Assert.That(Vector2.Dot(arrow, Vector2.down), Is.GreaterThan(.999f));
        }
    }
}
