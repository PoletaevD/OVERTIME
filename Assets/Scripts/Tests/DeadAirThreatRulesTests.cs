using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirThreatRulesTests
    {
        [TestCase(1, 9.0, DeadAirThreat.Note, 11.0)]
        [TestCase(1, 16.5, DeadAirThreat.Echo, 19.0)]
        [TestCase(2, 9.0, DeadAirThreat.Bass, 11.25)]
        [TestCase(2, 18.5, DeadAirThreat.Sector, 21.0)]
        [TestCase(3, 9.0, DeadAirThreat.Reverse, 11.5)]
        [TestCase(3, 14.25, DeadAirThreat.Note, 16.5)]
        public void AuthoredAccentSchedulesKeepNativeTempoAndDifferentMechanics(int phase, double warning, DeadAirThreat kind, double strike)
        {
            Assert.That(DeadAirHazardPhrases.TryRead((DeadAirPhase)phase, warning * .60d + .001d, out var word), Is.True);
            Assert.That(word.Kind, Is.EqualTo(kind));
            Assert.That(word.Warning, Is.EqualTo(warning * .60d).Within(.00001d));
            Assert.That(word.Launch, Is.EqualTo(strike * .60d).Within(.00001d));
            Assert.That(word.Launch - word.Warning, Is.GreaterThanOrEqualTo(1.1d));
            if (phase == 3)
                Assert.That(DeadAirHazardPhrases.ProtectEncoreEntries((DeadAirPhase)phase, word.Launch), Is.False);
        }

        [TestCase(0, .8f)]
        [TestCase(1, .6f)]
        public void BassCrossesTheCampPointButBothOpeningsStayClearAtArbitraryPoles(long token, float x)
        {
            var radial = new Vector3(x, .12f, -.3f).normalized;
            const float radius = 18.128f;
            DeadAirThreatRules.AimRing(radial, Vector3.up, token, radius, out var pole, out var gap);
            var frame = new DeadAirThreatFrame { Kind = DeadAirThreat.Bass, Token = token, Radius = radius, Pole = pole, Gap = gap };
            var target = DeadAirThreatRules.AimAngle(frame);
            frame.Age = (DeadAirThreatRules.WaveSetback - DeadAirThreatRules.WaveStart) / DeadAirThreatRules.WaveSpeed(frame.Kind, token);
            Assert.That(DeadAirThreatRules.RingHits(frame, target - .01f, radial), Is.True);
            Assert.That(DeadAirThreatRules.RingHits(frame, target - .01f, DeadAirThreatRules.OnRing(pole, gap, target, 0f)), Is.False);
            Assert.That(DeadAirThreatRules.RingHits(frame, target - .01f, DeadAirThreatRules.OnRing(pole, gap, target, Mathf.PI)), Is.False);
            Assert.That(DeadAirThreatRules.RingHits(frame, target - .01f, pole), Is.False);
            Assert.That(DeadAirThreatRules.RingHits(frame, target - .01f, -pole), Is.False);
        }

        [Test]
        public void RingGapReachableOnFootEvenWhenInitiallyRunningTheWrongWay()
        {
            const float bodyRadius = 18.128f, accel = 60f, speed = 9f, step = 1f / 120f;
            // A 90° offset at the charge latitude is only ~2.3 m from an open edge.
            var heading = (.5f * Mathf.PI - DeadAirThreatRules.GapHalfAngle * Mathf.Deg2Rad + .08f);
            var distance = heading * Mathf.Sin(DeadAirThreatRules.WaveSetback / bodyRadius) * bodyRadius;
            var covered = 0f;
            var velocity = -speed;
            var budget = .74f; // Minimum visible warning before even the quickest wave is emitted.
            for (var units = 0; units < Mathf.FloorToInt(budget / step); ++units)
            {
                velocity = Mathf.MoveTowards(velocity, speed, accel * step);
                covered += velocity * step;
            }

            Assert.That(covered, Is.GreaterThan(distance));
        }

        [Test]
        public void FlightRoutesKeepTheirClearanceAndAreNotJumpsBetweenStages()
        {
            foreach (var phase in new[] { DeadAirPhase.Carrier, DeadAirPhase.Blackout, DeadAirPhase.Reprise })
            {
                var min = DeadAirFlight.Sample(phase, 0d, false);
                var maxX = min.x;
                var previous = min;
                for (var tick = 1; tick < 3600; ++tick)
                {
                    var point = DeadAirFlight.Sample(phase, tick / 120d, false);
                    Assert.That(point.magnitude, Is.LessThanOrEqualTo(DeadAirFlight.MaxRootRadius));
                    Assert.That(Vector3.Distance(previous, point), Is.LessThan(.075f));
                    previous = point;
                    min = Vector3.Min(min, point);
                    maxX = Mathf.Max(maxX, point.x);
                }
                Assert.That(maxX - min.x, Is.GreaterThan(6f));
            }

            var bridgeEnd = DeadAirFlight.Glide(DeadAirPhase.Carrier, 18.2d, true, 1f, DeadAirPhase.Blackout);
            Assert.That(bridgeEnd, Is.EqualTo(DeadAirFlight.Sample(DeadAirPhase.Blackout, 0d, true)));
        }

        [TestCase(8f, .37f)]
        [TestCase(20f, .47619f)]
        [TestCase(29f, .61f)]
        public void NewNoteFlightKeepsAReadableTravelWindowAtBothRanges(float metres, float expected)
        {
            var frame = new DeadAirThreatFrame { Origin = Vector3.zero, Target = Vector3.forward * metres };
            Assert.That(DeadAirThreatRules.NoteFlight(frame), Is.EqualTo(expected).Within(.0001f));
            Assert.That(DeadAirThreatRules.NotePosition(frame, expected, false).z, Is.EqualTo(metres).Within(.002f));
        }

        [Test]
        public void SweptNoteUsesFullRadialCapsuleAndDoesNotHitAfterSideStep()
        {
            var old = new Vector3(-2, .4f, 0);
            var next = new Vector3(2, .4f, 0);
            Assert.That(DeadAirThreatRules.NoteHits(old, next, Vector3.zero, Vector3.up, .48f, .37f), Is.True);
            Assert.That(DeadAirThreatRules.NoteHits(old, next, Vector3.forward * 1.04f, Vector3.up, .48f, .37f), Is.False);
            Assert.That(DeadAirThreatRules.NoteHits(Vector3.down * 2f, Vector3.up * 2f, Vector3.zero, Vector3.up, .48f, .37f), Is.True);
        }
    }
}
