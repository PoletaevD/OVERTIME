using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirThreatInkLayoutTests
    {
        private const float BodyRadius = 18.128f;

        [TestCase(0)]
        [TestCase(1)]
        public void ForecastOpeningsAreSafeThroughEveryRealSectorSweep(int token)
        {
            var frame = new DeadAirThreatFrame { Kind = DeadAirThreat.Sector, Radius = BodyRadius,
                Pole = Vector3.up, Gap = Vector3.right, Token = token };
            var gap = (DeadAirThreatInkLayout.ForecastSectorGap - DeadAirThreatInkLayout.SafePaintInset) * Mathf.Deg2Rad;
            var middle = (DeadAirThreatInkLayout.SectorFar + DeadAirThreatInkLayout.SectorNear) * .5f / BodyRadius;
            for (var i = 0; i <= 20; i++)
            {
                frame.Age = Mathf.Lerp(DeadAirCounterplay.SectorStart, DeadAirCounterplay.SectorEnd, i / 20f);
                for (var lobe = 0; lobe < 2; lobe++)
                    foreach (var edge in new[] { -gap, 0f, gap })
                    {
                        var safe = DeadAirThreatRules.OnRing(frame.Pole, frame.Gap, middle, lobe * Mathf.PI + edge);
                        Assert.That(DeadAirCounterplay.SectorTouches(frame, safe), Is.False);
                    }
                var inDanger = DeadAirThreatRules.OnRing(frame.Pole, frame.Gap, middle, Mathf.PI * .5f);
                Assert.That(DeadAirCounterplay.SectorTouches(frame, inDanger), Is.True);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        public void ActiveSectorBoundariesUseTheSameGeometryAsDamage(int token)
        {
            var frame = new DeadAirThreatFrame { Kind = DeadAirThreat.Sector, Radius = BodyRadius,
                Pole = Vector3.right, Gap = Vector3.up, Token = token, Age = .34f };
            var basis = DeadAirCounterplay.GapAt(frame, frame.Age);
            var border = DeadAirThreatInkLayout.GapDegrees(frame.Kind, false) * Mathf.Deg2Rad;
            var y = (DeadAirThreatInkLayout.SectorFar + DeadAirThreatInkLayout.SectorNear) * .5f / BodyRadius;
            Vector3 At(float metres, float bearing) => DeadAirThreatRules.OnRing(frame.Pole, basis, metres / BodyRadius, bearing);
            Assert.That(DeadAirCounterplay.SectorTouches(frame, At(y * BodyRadius, border + .01f)), Is.True);
            Assert.That(DeadAirCounterplay.SectorTouches(frame, At(y * BodyRadius, border - .01f)), Is.False);
            Assert.That(DeadAirCounterplay.SectorTouches(frame, At(DeadAirThreatInkLayout.SectorNear - .10f, Mathf.PI / 2f)), Is.False);
            Assert.That(DeadAirCounterplay.SectorTouches(frame, At(DeadAirThreatInkLayout.SectorFar + .10f, Mathf.PI / 2f)), Is.False);
        }

        [Test]
        public void FoldbackChangesPatternOnlyAtAuthoritativeStagesAndReturnsOverTheSameLane()
        {
            var outAt = DeadAirCounterplay.ReverseOut;
            var inAt = outAt + DeadAirCounterplay.ReverseHold;
            Assert.That(DeadAirThreatInkLayout.FoldAt(outAt - .01f), Is.EqualTo(DeadAirThreatInkLayout.Fold.Out));
            Assert.That(DeadAirThreatInkLayout.FoldAt(outAt + .01f), Is.EqualTo(DeadAirThreatInkLayout.Fold.Hold));
            Assert.That(DeadAirThreatInkLayout.FoldAt(inAt), Is.EqualTo(DeadAirThreatInkLayout.Fold.In));
            Assert.That(DeadAirThreatInkLayout.FoldAt(DeadAirCounterplay.ReverseFinish + .02f),
                Is.EqualTo(DeadAirThreatInkLayout.Fold.Residue));
            Assert.That(DeadAirCounterplay.ReverseDistance(.13f), Is.LessThan(DeadAirCounterplay.ReverseDistance(.28f)));
            Assert.That(DeadAirCounterplay.ReverseDistance(inAt + .3f), Is.LessThan(DeadAirCounterplay.ReverseDistance(inAt + .11f)));
            var live = new DeadAirThreatFrame { Kind = DeadAirThreat.Reverse, Radius = BodyRadius, Age = .34f,
                Pole = Vector3.up, Gap = Vector3.right };
            var ring = DeadAirThreatRules.RingAngle(live);
            var band = DeadAirThreatInkLayout.FoldHalfWidth / BodyRadius;
            var ok = DeadAirThreatRules.OnRing(live.Pole, live.Gap, ring + band * .85f, Mathf.PI * .5f);
            var outside = DeadAirThreatRules.OnRing(live.Pole, live.Gap, ring + band * 1.15f, Mathf.PI * .5f);
            Assert.That(DeadAirCounterplay.ReverseTouches(live, live.Age, ok, out _), Is.True);
            Assert.That(DeadAirCounterplay.ReverseTouches(live, live.Age, outside, out _), Is.False);
        }

        [Test]
        public void EchoHasFixedDamageRimAndIndependentlyContractingInnerSignal()
        {
            var a = DeadAirCounterplay.EchoObserve;
            var b = DeadAirCounterplay.EchoStrike;
            var actual = DeadAirThreatInkLayout.EchoAngle(BodyRadius);
            var previous = actual;
            for (var i = 0; i <= 32; i++)
            {
                var contracted = DeadAirThreatInkLayout.EchoContract(Mathf.Lerp(a, b, i / 32f), BodyRadius);
                Assert.That(contracted, Is.LessThanOrEqualTo(previous));
                previous = contracted;
            }
            var frame = new DeadAirThreatFrame { Kind = DeadAirThreat.Echo, Echo = Vector3.forward,
                Age = b + .01f, Radius = BodyRadius };
            var inner = DeadAirThreatRules.OnRing(frame.Echo, Vector3.up, actual - .001f, .4f);
            var outer = DeadAirThreatRules.OnRing(frame.Echo, Vector3.up, actual + .001f, .4f);
            Assert.That(DeadAirCounterplay.EchoTouches(frame, b - .01f, inner), Is.True);
            Assert.That(DeadAirCounterplay.EchoTouches(frame, b - .01f, outer), Is.False);
        }
    }
}

