using NUnit.Framework;
using UnityEngine;

namespace Overtime
{
    internal sealed class DeadAirHouseRigTests
    {
        [Test]
        public void ProjectedGlassMovesWithTransportAndNotWithFrameCount()
        {
            foreach (var phase in new[] { DeadAirPhase.Carrier, DeadAirPhase.Blackout, DeadAirPhase.Reprise })
            {
                var beat = DeadAirBeatGrid.SecondsPerBeat(phase);
                var a = DeadAirAfterlife.Expression(phase, 0, false, 0, default);
                var b = DeadAirAfterlife.Expression(phase, beat * 4, false, 0, default);
                Assert.That((a - b).sqrMagnitude, Is.LessThan(.000001f));
                Assert.That((a - DeadAirAfterlife.Expression(phase, beat, false, 0, default)).magnitude,
                    Is.GreaterThan(.06f));
                Assert.That(DeadAirAfterlife.Expression(phase, beat, true, 0, default), Is.EqualTo(a));
            }
        }

        [Test]
        public void ExpressionBridgesLandExactlyOnNextDownbeat()
        {
            foreach (var p in new[] { DeadAirPhase.Carrier, DeadAirPhase.Blackout })
            {
                var start = DeadAirAfterlife.Expression(p, 1.94d, false, 0, default);
                var end = DeadAirAfterlife.Expression(p + 1, 0d, false, 0, default);
                var mid = DeadAirAfterlife.Expression(p, 1.94d, false, .5f, p + 1);
                var land = DeadAirAfterlife.Expression(p, 1.94d, false, 1f, p + 1);
                Assert.That((end - start).magnitude, Is.GreaterThan(.45f));
                Assert.That((mid - (start + end) * .5f).magnitude, Is.LessThan(.00001f));
                Assert.That((end - land).magnitude, Is.LessThan(.00001f));
            }
        }

        [Test]
        public void SixPhysicalRacksHaveNoPhysicsOrLightAndMatchBothApertureMarkers()
        {
            var venue = Resources.Load<GameObject>("DeadAir/DeadAirVenue38");
            var liner = Resources.Load<GameObject>("DeadAir/DeadAirBoothRig");
            Assert.That(venue, Is.Not.Null);
            Assert.That(liner, Is.Not.Null);
            Assert.That(liner.GetComponentsInChildren<MeshRenderer>(true).Length, Is.EqualTo(6));
            Assert.That(liner.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(liner.GetComponentsInChildren<Light>(true), Is.Empty);
            Vector3 Probe(GameObject asset, string key)
            {
                foreach (var t in asset.GetComponentsInChildren<Transform>(true))
                    if (t.name == key) return t.position;
                Assert.Fail(key);
                return default;
            }

            var a = Probe(venue,"IngressPole");
            var b = Probe(venue,"IngressStart");
            var c = Probe(venue,"AcousticGallery_01_OptionalLight");
            var f = Probe(liner,"RigPole");
            var g = Probe(liner,"RigMouth");
            var h = Probe(liner,"RigFirstBay");
            var q = Quaternion.LookRotation(b-a,-a) * Quaternion.Inverse(Quaternion.LookRotation(g-f,-f));
            Assert.That(Vector3.Distance(a, q*f), Is.LessThan(.003f));
            Assert.That(Vector3.Distance(b, q*g), Is.LessThan(.003f));
            Assert.That(Vector3.Distance(c, q*h), Is.LessThan(.003f));
            Assert.That(Resources.Load<Shader>("DeadAir/DA_AfterlifeExpression"), Is.Not.Null);
        }

        [Test]
        public void OnlyTheGraphiteFillIsLoweredAndRemainsCoolAndNonBlack()
        {
            var ink = DeadAirReadabilityLighting.GraphiteResponse;
            Assert.That(ink.grayscale, Is.InRange(.40f,.48f));
            Assert.That(ink.b, Is.GreaterThan(ink.g));
            Assert.That(ink.g, Is.GreaterThan(ink.r));
            Assert.That(DeadAirReadabilityLighting.IsAsh("DA_Retro_Cyan / broadcast"), Is.False);
        }
    }
}
