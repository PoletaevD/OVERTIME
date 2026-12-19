using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class AnnexWreckMotionTests
    {
        [Test]
        public void FallLosesLiftAtWorldRateWithoutUnboundedDescent()
        {
            var v = new Vector3(1.86f, -.44f, .52f);
            var at = Vector3.zero;
            var spin = Quaternion.identity;
            for (var tick = 0; tick < 60; tick++)
            {
                at += AnnexWreckMotion.TickVelocity(ref v, 1f / 120f);
                spin = AnnexWreckMotion.Tumble(spin, new Vector3(164f, 46f, -116f), 1f / 120f);
            }
            Assert.That(at.y, Is.InRange(-2.09f, -2.04f));
            Assert.That(at.x, Is.InRange(.73f, .84f));
            Assert.That(Quaternion.Angle(Quaternion.identity, spin), Is.GreaterThan(45f));
            for (var tick = 0; tick < 490; tick++) AnnexWreckMotion.TickVelocity(ref v, 1f / 120f);
            Assert.That(v.y, Is.EqualTo(-19f));
        }

        [Test]
        public void ContactReboundLosesEnergyAndRevivalKeepsAnUprightAimFrame()
        {
            var aim = new Vector3(.45f, -.87f, .26f);
            var up = new Vector3(.3f, .95f, 0f).normalized;
            var restored = AnnexWreckMotion.Yaw(aim, Vector3.up);
            var rebound = AnnexWreckMotion.Rebound(new Vector3(2f, -10f, .2f), up);
            Assert.That(Vector3.Dot(rebound, up), Is.GreaterThan(.8f));
            Assert.That(rebound.sqrMagnitude, Is.LessThan(16f));
            Assert.That(Vector3.Dot(restored * Vector3.up, Vector3.up), Is.GreaterThan(.999f));
            Assert.That(Vector3.Dot(AnnexWreckMotion.Rest(aim, up, 1) * Vector3.up, up), Is.InRange(.93f, .99f));
        }
    }
}
