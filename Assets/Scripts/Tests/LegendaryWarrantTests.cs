using NUnit.Framework;

namespace Overtime.Tests
{
    public sealed class LegendaryWarrantTests
    {
        [Test]
        public void FreezeUsesOnlyItsShotClockAndReturnsExactUnfrozenRemainder()
        {
            var a = .72f;
            var b = 0f;
            var travelled = 0f;
            for (var i = 0; i < 10; i++)
            {
                travelled += TemporalProjectileEmitter.SpendWarrantTime(ref a, .1f);
                Assert.That(TemporalProjectileEmitter.SpendWarrantTime(ref b, .1f), Is.EqualTo(.1f));
            }

            Assert.That(a, Is.Zero);
            Assert.That(b, Is.Zero);
            Assert.That(travelled, Is.EqualTo(.28f).Within(.00001f));
        }

        [Test]
        public void AZeroWorldTickNeverAdvancesTheFreeze()
        {
            var remaining = .72f;
            Assert.That(TemporalProjectileEmitter.SpendWarrantTime(ref remaining, 0f), Is.Zero);
            Assert.That(remaining, Is.EqualTo(.72f));
        }
    }
}
