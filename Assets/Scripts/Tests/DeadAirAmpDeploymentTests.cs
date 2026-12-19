using NUnit.Framework;

namespace Overtime.Tests
{
    internal sealed class DeadAirAmpDeploymentTests
    {
        [TestCase(0)]
        [TestCase(1)]
        public void ApertureArrivesBeforeTheHousingAndTheBodyFitsTheActualExistingShotWindow(int lane)
        {
            Assert.That(DeadAirStageLook.AmpAperture(0f), Is.GreaterThan(.3f));
            Assert.That(DeadAirStageLook.AmpBodyScale(.012f, lane), Is.Zero);
            Assert.That(DeadAirStageLook.AmpBodyScale(.092f, lane), Is.InRange(.31f, .84f));
            Assert.That(DeadAirStageLook.AmpBodyScale(.15f, lane), Is.EqualTo(1f).Within(.00001f));
            Assert.That(DeadAirStageLook.AmpBodyScale(.65f, lane), Is.EqualTo(1f).Within(.00001f));
            Assert.That(DeadAirStageLook.AmpAperture(.46f), Is.Zero);
        }

        [Test]
        public void LaterPodStaggersVisuallyWithoutChangingEitherGameplayGate()
        {
            Assert.That(DeadAirStageLook.AmpBodyScale(.075f, 0), Is.GreaterThan(DeadAirStageLook.AmpBodyScale(.075f, 1)));
            Assert.That(DeadAirStageLook.AmpBodyScale(.15f, 0), Is.EqualTo(DeadAirStageLook.AmpBodyScale(.15f, 1)));
        }
    }
}
