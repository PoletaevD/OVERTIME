using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirStageMovesTests
    {
        private const float BodyRadius = 18.128f;

        [Test]
        public void EveryLearnedMoveCarriesForwardBeforeAnExpertCanEndTheNewPhase()
        {
            for (var phase = DeadAirPhase.Carrier; phase <= DeadAirPhase.Reprise; phase++)
            {
                var moves = new HashSet<DeadAirStageMove>();
                var firstSeen = new Dictionary<DeadAirStageMove, double>();
                var firstScoreWinBeat = DeadAirBeatGrid.NextBar((DeadAirRules.Hits(phase) - 1) * 1.2d,
                    DeadAirRules.MinBeats(phase), phase);
                for (var beat = 0d; beat < firstScoreWinBeat; beat += .025d)
                {
                    if (!DeadAirStageWords.TryRead(phase, beat * .6d, out var word)) continue;
                    if (moves.Add(word.Kind)) firstSeen.Add(word.Kind, word.Commit / .6d);
                    Assert.That(word.Commit - word.Warning, Is.GreaterThanOrEqualTo(1.05d - 1e-8d));
                }
                Assert.That(moves.Contains(DeadAirStageMove.Scrape), Is.True);
                Assert.That(moves.Contains(DeadAirStageMove.Amps), Is.EqualTo(phase >= DeadAirPhase.Blackout));
                Assert.That(moves.Contains(DeadAirStageMove.Shelter), Is.EqualTo(phase == DeadAirPhase.Reprise));
                foreach (var t in firstSeen.Values) Assert.That(t, Is.LessThan(firstScoreWinBeat));
            }
        }

        [Test]
        public void OldIntroductionsStayAndReserveOnlyConflictingRepriseRepetitions()
        {
            foreach (var (phase, warn) in new[]
            {
                (DeadAirPhase.Carrier, 9d), (DeadAirPhase.Carrier, 16.5d),
                (DeadAirPhase.Blackout, 9d), (DeadAirPhase.Blackout, 18.5d),
                (DeadAirPhase.Reprise, 9d), (DeadAirPhase.Reprise, 14.25d)
            })
                Assert.That(DeadAirStageWords.Reserves(phase, warn * .6), Is.False);
            foreach (var warn in new[] { 23d, 28.25d, 42.25d })
                Assert.That(DeadAirStageWords.Reserves(DeadAirPhase.Reprise, warn * .6), Is.True);
            for (var t = 0d; t < 84d * .6d; t += 1d / 120d)
                if (DeadAirStageWords.TryRead(DeadAirPhase.Reprise, t, out var slot))
                    Assert.That(DeadAirHazardPhrases.ProtectEncoreEntries(DeadAirPhase.Reprise,
                        slot.Commit + DeadAirStageShape.DamageEnd(slot.Kind)), Is.False);
        }

        [TestCase(0f, 1f, 0f)]
        [TestCase(0f, -1f, 0f)]
        [TestCase(.54f, .32f, -.77f)]
        public void ScrapeFitsInsideAndSideDodgeDoesNotEnterItsActualSweptCapsule(float x, float y, float z)
        {
            var f = Make(new Vector3(x, y, z).normalized, DeadAirStageMove.Scrape);
            var baseline = Vector3.left * 6f;
            var dodge = DeadAirStageShape.Along(f.Radial, f.Side, 2.15f, BodyRadius);
            bool stood = false;
            for (var i = 0; i <= 88; ++i)
            {
                f.Age = i / 120f;
                var body = DeadAirStageShape.FlightDisplacement(f, f.Age, baseline);
                Assert.That(body.magnitude, Is.LessThanOrEqualTo(DeadAirStageShape.DiveRadius + 1e-4f));
                if (i == 0 || f.Age >= DeadAirStageShape.ScrapeRest)
                    Assert.That(Vector3.Distance(body, baseline), Is.LessThan(.0001f));
                if (DeadAirStageShape.ScrapeTouches(f, f.Age - 1f / 120f, f.Radial)) stood = true;
                Assert.That(DeadAirStageShape.ScrapeTouches(f, f.Age - 1f / 120f, dodge), Is.False);
            }
            Assert.That(stood, Is.True);
        }

        [Test]
        public void AmpsHaveClaimableSmallIndependentTargetsAndShelterIsLocalNotAWholeSector()
        {
            var f = Make(Vector3.down, DeadAirStageMove.Amps);
            var eye = f.Radial * (BodyRadius - .57f);
            var a = DeadAirStageShape.AmpPosition(f, 0);
            var b = DeadAirStageShape.AmpPosition(f, 1);
            Assert.That(Vector3.Distance(a, b), Is.GreaterThan(5f));
            var aim = new Ray(eye, (a - eye).normalized);
            Assert.That(DeadAirStageShape.TryAmpDistance(aim, a, out _), Is.True);
            Assert.That(DeadAirStageShape.TryAmpDistance(aim, b, out _), Is.False);
            Assert.That(DeadAirStageShape.Protected(f, f.Radial), Is.False);
            foreach (var lane in new[] { 0, 1 })
            {
                var mark = DeadAirStageShape.Shelter(f, lane);
                Assert.That(DeadAirStageShape.Protected(f, mark), Is.True);
                var far = DeadAirStageShape.Along(mark, f.Along, 2.65f, BodyRadius);
                Assert.That(DeadAirStageShape.Protected(f, far), Is.False);
                var opposite = -mark;
                Assert.That(DeadAirStageShape.Protected(f, opposite), Is.False);
            }
        }

        [Test]
        public void GroundedCounterplaysAreReachableEvenFromAdverseVelocity()
        {
            // 120 Hz, 9m/s and 60m/s²: reverses a sprint, then reaches
            // the nearest shelter lip with extra input latency already spent.
            var velocity = -9f;
            var position = 0f;
            for (var tick = 0; tick < 101; ++tick)
            {
                velocity = Mathf.MoveTowards(velocity, 9f, .5f);
                position += velocity / 120f;
            }
            Assert.That(position, Is.GreaterThan(DeadAirStageShape.ShelterDistance - DeadAirStageShape.ShelterSafe + .50f));
            Assert.That(position, Is.GreaterThan(DeadAirStageShape.ScrapeHalf + .50f));
        }

        private static DeadAirStageFrame Make(Vector3 radial, DeadAirStageMove move)
        {
            var along = GravityFrame.Tangent(Vector3.forward, radial);
            return new DeadAirStageFrame
            {
                Kind = move, Radial = radial, Along = along, Radius = BodyRadius,
                Side = Vector3.Cross(radial, along).normalized
            };
        }
    }
}
