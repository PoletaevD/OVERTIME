using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class PerkVisorTests
    {
        [TestCase(30)] [TestCase(60)] [TestCase(144)]
        public void LookingRightPullsVisorLeftRegardlessOfRate(int hz)
        {
            var result=default(HelmetInertia);
            for (int i=0;i<hz;i++) result.Step(new Vector2(90f/hz,0),0,0,0,0,1f/hz,false);
            Assert.That(result.Offset.x,Is.EqualTo(-4.6f*90f/170f).Within(.01f));
            Assert.That(result.Offset.y,Is.EqualTo(0f));
            Assert.That(result.Roll,Is.InRange(-.7f,0f));
        }

        [Test]
        public void SteadyModeClearsStoredMomentumAndAdsReducesNewMotion()
        {
            var hip=default(HelmetInertia); var ads=default(HelmetInertia);
            for (int i=0;i<30;i++)
            {
                hip.Step(new Vector2(24,7),.7f,.8f,-.2f,0,1f/60f,false);
                ads.Step(new Vector2(24,7),.7f,.8f,-.2f,1,1f/60f,false);
            }
            Assert.That(hip.Offset.magnitude,Is.GreaterThan(.5f));
            Assert.That(ads.Offset.magnitude,Is.EqualTo(hip.Offset.magnitude*.43f).Within(.001f));
            hip.Step(Vector2.one,1,1,1,0,1f/60f,true);
            Assert.That(hip.Offset,Is.EqualTo(Vector2.zero));
            Assert.That(hip.Roll,Is.Zero);
        }

        [TestCase(45,150,.3f)] [TestCase(0,0,0f)] [TestCase(-1,20,0f)] [TestCase(60,40,1f)]
        public void ReserveArcRepresentsModifiedCapacity(float current,float capacity,float ratio)
        {
            Assert.That(ChronoReserveArc.Ratio(current,capacity),Is.EqualTo(ratio).Within(.0001f));
            Assert.That(ChronoReserveArc.Ink(.01f),Is.Not.EqualTo(ChronoReserveArc.Ink(.95f)));
        }
    }
}
