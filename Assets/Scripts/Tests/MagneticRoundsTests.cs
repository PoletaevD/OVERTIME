using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class MagneticRoundsTests
    {
        [Test]
        public void BodyLockStartsAndLandsSmoothlyAndBendsInTheFirstQuarter()
        {
            var c = new TemporalProjectileEmitter.BodyLockCurve(new Vector3(1f, 0f, 0f),Vector3.forward,4f,3f);
            Assert.That(c.Offset(3.9f), Is.EqualTo(Vector3.zero));
            Assert.That(c.Slope(4f), Is.EqualTo(Vector3.zero));
            Assert.That(c.Offset(5.5f).x, Is.EqualTo(.5f).Within(.00001f));
            Assert.That(c.Offset(4.75f).x, Is.InRange(.1f,.2f));
            Assert.That(c.Slope(5.5f).x, Is.GreaterThan(c.Slope(6.5f).x));
            Assert.That(c.Offset(9f), Is.EqualTo(Vector3.right));
            Assert.That(c.Slope(7f), Is.EqualTo(Vector3.zero));
        }

        [TestCase(1f,0f,0f)]
        [TestCase(0f,-1f,0f)]
        [TestCase(.6f,.8f,0f)]
        public void CurveTranslationIsStableInAnyViewOrGravity(float x,float y,float z)
        {
            var offset=new Vector3(x,y,z);
            var c=new TemporalProjectileEmitter.BodyLockCurve(offset,Vector3.forward,2f,3f);
            // No camera or gravity is used for the magnet offset; any native
            // gravity/Arc Rounds motion uses the independent sum of chords.
            Assert.That(Vector3.Distance(c.Offset(5f),offset), Is.LessThan(.00001f));
            for(var i=0;i<60;i++)
            {
                float a=2f+.05f*i;
                Assert.That(c.Offset(a+.05f).sqrMagnitude+.000001f, Is.GreaterThanOrEqualTo(c.Offset(a).sqrMagnitude));
                Assert.That(Vector3.Dot(c.Slope(a),Vector3.forward), Is.EqualTo(0f));
            }
        }

        [Test]
        public void NoAmmoChangesForAnAbsentPath()
        {
            var missing=default(TemporalProjectileEmitter.BodyLockCurve);
            Assert.That(missing.Valid, Is.False);
            Assert.That(missing.Offset(11f), Is.EqualTo(Vector3.zero));
            Assert.That(missing.Slope(11f), Is.EqualTo(Vector3.zero));
            Assert.That(TemporalProjectileEmitter.SmartAmmoDamage, Is.EqualTo(.70f));
        }
    }
}
