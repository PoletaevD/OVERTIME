using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirCounterplayTests
    {
        private const float BodyRadius = 18.128f;

        [Test]
        public void EchoPunishesCarryingOnIntoTheLockedRevisitButNotTurningBack()
        {
            var at = new Vector3(.73f, -.62f, .29f).normalized;
            var move = GravityFrame.Tangent(Vector3.right, at);
            var trail = DeadAirCounterplay.SnapEcho(at, move * 9f, BodyRadius);
            var reverse = DeadAirCounterplay.SnapEcho(at, -move * 9f, BodyRadius);
            var fr = new DeadAirThreatFrame { Kind = DeadAirThreat.Echo, Echo = trail, Radius = BodyRadius, Age = DeadAirCounterplay.EchoStrike };
            Assert.That(DeadAirCounterplay.EchoTouches(fr, fr.Age - .008f, trail), Is.True);
            Assert.That(DeadAirCounterplay.EchoTouches(fr, fr.Age - .008f, reverse), Is.False);
            Assert.That(DeadAirCounterplay.EchoTouches(fr, fr.Age - .008f, at), Is.False);
            Assert.That(DeadAirCounterplay.EchoTouches(fr, fr.Age + .001f, trail), Is.False, "one strike, not a lingering hit");
        }

        [Test]
        public void StationaryDangerLobeHurtsButSharedSafeSectorSurvivesItsRotation()
        {
            var at = Vector3.down;
            DeadAirThreatRules.AimRing(at, Vector3.right, 1, BodyRadius, out var pole, out var gap);
            var frame = new DeadAirThreatFrame { Kind = DeadAirThreat.Sector, Radius = BodyRadius, Token = 1, Pole = pole, Gap = gap };
            var angle = DeadAirThreatRules.AimAngle(frame);
            var stable = DeadAirThreatRules.OnRing(pole, gap, angle, 0f);
            var opposite = DeadAirThreatRules.OnRing(pole, gap, angle, Mathf.PI);
            frame.Age = 0f;
            Assert.That(DeadAirCounterplay.SectorTouches(frame, at), Is.False);
            for (var tick = 0; tick <= 26; tick++)
            {
                frame.Age = Mathf.Lerp(.11f, .52f, tick / 26f);
                Assert.That(DeadAirCounterplay.SectorTouches(frame, at), Is.True);
                Assert.That(DeadAirCounterplay.SectorTouches(frame, stable), Is.False);
                Assert.That(DeadAirCounterplay.SectorTouches(frame, opposite), Is.False);
            }
            frame.Age = .59f;
            Assert.That(DeadAirCounterplay.SectorTouches(frame, at), Is.False);
        }

        [Test]
        public void ReverseWavePassesOutAndInButIsHarmlessWhileHoldingAndThroughItsCommonGap()
        {
            var at = Vector3.down;
            DeadAirThreatRules.AimRing(at, Vector3.forward, 0, BodyRadius, out var pole, out var gap);
            var frame = new DeadAirThreatFrame { Kind = DeadAirThreat.Reverse, Radius = BodyRadius, Token = 0, Pole = pole, Gap = gap };
            var safe = DeadAirThreatRules.OnRing(pole, gap, 4.5f / BodyRadius, 0f);
            frame.Age = (4.5f - DeadAirThreatRules.WaveStart) / (DeadAirCounterplay.ReverseMax - DeadAirThreatRules.WaveStart) *
                DeadAirCounterplay.ReverseOut;
            Assert.That(DeadAirCounterplay.ReverseTouches(frame, frame.Age - .008f, at, out var dir), Is.True);
            Assert.That(dir, Is.Zero);
            Assert.That(DeadAirCounterplay.ReverseTouches(frame, frame.Age - .008f, safe, out _), Is.False);
            frame.Age = DeadAirCounterplay.ReverseOut + .14f;
            var quietRim = DeadAirThreatRules.OnRing(pole, GravityFrame.Tangent(at, pole), DeadAirCounterplay.ReverseMax / BodyRadius, 0f);
            Assert.That(DeadAirCounterplay.ReverseTouches(frame, frame.Age - .008f, quietRim, out _), Is.False);
            frame.Age = DeadAirCounterplay.ReverseOut + DeadAirCounterplay.ReverseHold +
                (DeadAirCounterplay.ReverseMax - 4.5f) / (DeadAirCounterplay.ReverseMax - DeadAirThreatRules.WaveStart) * DeadAirCounterplay.ReverseIn;
            Assert.That(DeadAirCounterplay.ReverseTouches(frame, frame.Age - .008f, at, out dir), Is.True);
            Assert.That(dir, Is.EqualTo(1));
            Assert.That(DeadAirCounterplay.ReverseTouches(frame, frame.Age - .008f, safe, out _), Is.False);
        }

        [TestCase(DeadAirCounterplay.SectorTurn)]
        [TestCase(DeadAirCounterplay.ReverseTurn)]
        public void EvenReversingFullSprintCanReachTheSafeGapWithinTheRealPreview(float gapTurn)
        {
            var radians = (90f - DeadAirThreatRules.GapHalfAngle + gapTurn + 2f) * Mathf.Deg2Rad;
            var distance = radians * Mathf.Sin(4.5f / BodyRadius) * BodyRadius;
            var velocity = -9f;
            var covered = 0f;
            for (var i = 0; i < 89; i++)
            {
                velocity = Mathf.MoveTowards(velocity, 9f, 60f / 120f);
                covered += velocity / 120f;
            }
            // Release requires >=.74s of prior visible warning. The clean gap can
            // also be reached faster diagonally or simply by leaving the patch.
            Assert.That(covered, Is.GreaterThan(distance));
        }

        [Test]
        public void CosmeticSplashUsesActualSphereIntersectionNeverOutsideTheWall()
        {
            var origin = new Vector3(3f, -4f, 1f);
            var target = new Vector3(-3f, -16f, 7f);
            var endpoint = DeadAirCounterplay.ShellIntersection(origin, target, Vector3.zero, 18.955f);
            Assert.That(endpoint.magnitude, Is.EqualTo(18.955f).Within(.0001f));
            Assert.That(Vector3.Dot((endpoint - origin).normalized, (target - origin).normalized), Is.GreaterThan(.9999));
        }
    }
}
