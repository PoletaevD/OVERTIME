using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class PerkVisorTests
    {
        [TestCase(1.33f)] [TestCase(1.78f)] [TestCase(3.55f)]
        public void WeaponMotionDrivesTheSameVisorPoseRegardlessOfFrameRate(float aspect)
        {
            var right=new Pose(new Vector3(-.03f,-.015f,0f),Quaternion.Euler(2f,-6f,2f));
            var hip=MeridianReadouts.GlassPose(right,aspect,0f);
            var ads=MeridianReadouts.GlassPose(right,aspect,1f);
            Assert.That(hip.position.x,Is.LessThan(-8f));
            Assert.That(Mathf.DeltaAngle(0,hip.rotation.eulerAngles.y),Is.InRange(-3.41f,-1f));
            Assert.That(ads.position.x,Is.EqualTo(hip.position.x*.42f).Within(.001f));
            Assert.That(MeridianReadouts.GlassPose(Pose.identity,aspect,0).position,Is.EqualTo(Vector3.zero));
        }

        [TestCase(45,150,.3f)] [TestCase(0,0,0f)] [TestCase(-1,20,0f)] [TestCase(60,40,1f)]
        public void ReserveArcRepresentsModifiedCapacity(float current,float capacity,float ratio)
        {
            Assert.That(ChronoReserveArc.Ratio(current,capacity),Is.EqualTo(ratio).Within(.0001f));
            Assert.That(ChronoReserveArc.Ink(.01f),Is.Not.EqualTo(ChronoReserveArc.Ink(.95f)));
        }
    }
}
