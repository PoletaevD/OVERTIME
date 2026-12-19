using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirSpiderMarchTests
    {
        [Test]
        public void PortWarningsHaveFourBeatsGraceAndTwoBeatsLeadAtNativeTempo()
        {
            Assert.That(DeadAirSpiderMarch.Phrase(2.399d, out _, out _, out _), Is.False);
            Assert.That(DeadAirSpiderMarch.Phrase(2.400d, out var first, out var warn, out var parade), Is.True);
            Assert.That(first, Is.Zero);
            Assert.That(warn, Is.EqualTo(2.4d).Within(.00001d));
            Assert.That(parade, Is.EqualTo(3.6d).Within(.00001d));
            Assert.That(DeadAirSpiderMarch.Phrase(warn + 14 * .6d, out var next, out var nextWarn, out var nextParade), Is.True);
            Assert.That(next, Is.EqualTo(1));
            Assert.That(nextParade - nextWarn, Is.EqualTo(1.2d).Within(.00001d));
            Assert.That(DeadAirSpiderMarch.Cap, Is.EqualTo(2));
        }

        [TestCase(0, 0)]
        [TestCase(1, 0)]
        [TestCase(0, 1)]
        public void MarchAndReturnAreRadialClearOfPlayerAndNeverUseTheIngress(int token, int bank)
        {
            const float radius = 19f;
            for (var lane = 0; lane < DeadAirSpiderMarch.Cap; lane++)
            {
                var spawn = DeadAirSpiderMarch.Port(lane, token, bank);
                Assert.That(DeadAirSpiderMarch.SafePort(spawn, Vector3.down, Vector3.down, radius), Is.True);
                Assert.That(DeadAirSpiderMarch.SafePort(spawn, spawn, Vector3.down, radius), Is.False);
                var previous = spawn;
                var displacement = 0f;
                for (var tick = 0; tick <= 648; ++tick)
                {
                    var q = DeadAirSpiderMarch.Walk(spawn, radius, tick / 120f, lane);
                    Assert.That(q.magnitude, Is.EqualTo(1f).Within(.00005f));
                    Assert.That(Vector3.Distance(q, previous) * radius, Is.LessThan(.06f));
                    displacement = Mathf.Max(displacement, Vector3.Distance(q, spawn) * radius);
                    previous = q;
                }

                Assert.That(displacement, Is.GreaterThan(2.85f));
                Assert.That(Vector3.Distance(previous, spawn) * radius, Is.LessThan(.015f));
            }
        }
    }
}
