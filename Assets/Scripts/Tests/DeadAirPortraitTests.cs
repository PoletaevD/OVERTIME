using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirPortraitTests
    {
        private const float Step = 1f / 120f;

        [TestCase(0f, 1f, 0f)]
        [TestCase(0f, -1f, 0f)]
        [TestCase(1f, 0f, 0f)]
        [TestCase(-.3f, .85f, .4f)]
        [TestCase(.17f, -.96f, -.02f)]
        public void FirstFrameHasTrueFullPitchAndOrthonormalAxes(float x, float y, float z)
        {
            var portrait = new DeadAirPortrait();
            var view = new Vector3(x, y, z).normalized;
            var up = -view;
            var heading = DeadAirPortrait.StableUp(view, Vector3.up, Vector3.right);
            Assert.That(portrait.Follow(view * 14f, up, heading, Vector3.up, Vector3.right, Step, out var q), Is.True);
            Assert.That(Vector3.Dot(q * Vector3.forward, view), Is.GreaterThan(.99999f));
            var actualCameraUp = Vector3.Cross(-view, Vector3.Cross(up, heading)).normalized;
            Assert.That(Vector3.Dot(q * Vector3.up, actualCameraUp), Is.GreaterThan(.99999f), "Pole uses projected physical camera-right.");
            Assert.That(Mathf.Abs(Vector3.Dot(q * Vector3.right, view)), Is.LessThan(1e-4f));
        }

        [Test]
        public void CirclingThroughBothPolesDoesNotFlipOrChooseWorldUp()
        {
            var portrait = new DeadAirPortrait();
            var previous = Quaternion.identity;
            for (var i = 0; i <= 1440; ++i)
            {
                var swing = Quaternion.AngleAxis(i * .5f, Vector3.right);
                var view = swing * Vector3.forward;
                var heading = swing * Vector3.down;
                Assert.That(portrait.Follow(view * 15f, -view, heading, Vector3.up, Vector3.right, Step, out var q), Is.True);
                Assert.That(Vector3.Dot(q * Vector3.forward, view), Is.GreaterThan(.99994f));
                var actualCameraUp = Vector3.Cross(-view, Vector3.Cross(-view, heading)).normalized;
                Assert.That(Vector3.Dot(q * Vector3.up, actualCameraUp), Is.GreaterThan(.997f));
                if (i > 0) Assert.That(Quaternion.Angle(previous, q), Is.LessThan(1.03f));
                previous = q;
            }
        }

        [Test]
        public void NormalOrbitAcquiresEveryBearingEvenOnSparsePortraitSamples()
        {
            var portrait = new DeadAirPortrait();
            for (var i = 0; i <= 105; i++)
            {
                var swing = Quaternion.AngleAxis(i * 6.25f, Vector3.right);
                var view = swing * Vector3.forward;
                var heading = swing * Vector3.down;
                portrait.Follow(view * 18f, -view, heading, Vector3.up, Vector3.right, .001f, out var q);
                Assert.That(Vector3.Dot(q * Vector3.forward, view), Is.GreaterThan(.99994f),
                    "A continuous observer position must not trail a fixed slew at each sparse sample.");
            }
        }

        [Test]
        public void InvertedViewerRollsTheViewButNeverSnapsOrTurnsTheFrontAway()
        {
            var portrait = new DeadAirPortrait();
            portrait.Follow(Vector3.forward * 10f, Vector3.up, Vector3.back, Vector3.up, Vector3.right, Step, out var previous);
            for (var i = 0; i < 245; i++)
            {
                portrait.Follow(Vector3.forward * 10f, Vector3.down, Vector3.back, Vector3.up, Vector3.right, Step, out var q);
                Assert.That(Quaternion.Angle(previous, q), Is.LessThan(1.025f));
                Assert.That(Vector3.Dot(q * Vector3.forward, Vector3.forward), Is.GreaterThan(.99999f));
                previous = q;
            }
            Assert.That(Vector3.Dot(previous * Vector3.up, Vector3.down), Is.GreaterThan(.999f));
        }

        [Test]
        public void CoincidentAndPausedSamplesDoNotCorruptTheLastBasisAndAbruptRewindIsBounded()
        {
            var portrait = new DeadAirPortrait();
            Assert.That(portrait.Follow(Vector3.zero, default, default, Vector3.up, Vector3.right, Step, out _), Is.False);
            portrait.Follow(Vector3.forward * 10f, Vector3.up, Vector3.back, Vector3.up, Vector3.right, Step, out var q);
            portrait.Follow(Vector3.zero, Vector3.down, Vector3.forward, Vector3.up, Vector3.right, Step, out var coincident);
            Assert.That(Quaternion.Angle(q, coincident), Is.LessThan(.04f));
            portrait.Follow(Vector3.back * 10f, Vector3.down, Vector3.forward, Vector3.up, Vector3.right, 0f, out var paused);
            Assert.That(Quaternion.Angle(q, paused), Is.LessThan(.04f));

            var old = paused;
            for (var i = 0; i < 142; i++)
            {
                portrait.Follow(Vector3.back * 10f, Vector3.down, Vector3.forward, Vector3.up, Vector3.right, Step, out var next);
                Assert.That(Quaternion.Angle(old, next), Is.LessThan(3.75f));
                old = next;
            }
            Assert.That(Vector3.Dot(old * Vector3.forward, Vector3.back), Is.GreaterThan(.99994f));
        }
    }
}
