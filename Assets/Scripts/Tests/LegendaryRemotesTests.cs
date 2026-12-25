using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class LegendaryRemotesTests
    {
        [TestCase(0f, 1f, 0f)]
        [TestCase(0f, -1f, 0f)]
        [TestCase(1f, 0f, 0f)]
        public void ControlledBankStaysOnTheOutgoingSideAndCannotTurnPastThirtyDegrees(float x, float y, float z)
        {
            var normal = new Vector3(x, y, z);
            var tangent = Vector3.forward;
            var stock = (.5f * normal + Mathf.Sqrt(.75f) * tangent).normalized;
            var right = Quaternion.AngleAxis(88f, normal) * tangent;
            // Deliberately point into the face. Only the valid tangent intention is used.
            var corrected = TemporalProjectileEmitter.LegendaryBankDirection(stock, normal, right - normal);
            Assert.That(corrected.sqrMagnitude, Is.EqualTo(1f).Within(.00001f));
            Assert.That(Vector3.Dot(corrected, normal), Is.EqualTo(.5f).Within(.00001f));
            var yaw = Vector3.SignedAngle(tangent, Vector3.ProjectOnPlane(corrected, normal), normal);
            Assert.That(yaw, Is.EqualTo(30f).Within(.01f));
        }

        [Test]
        public void NoTangentOrNoLegalOutwardReflectionLeavesOriginalDirectionUntouched()
        {
            var normal = Vector3.up;
            var sideways = (normal + Vector3.forward).normalized;
            Assert.That(TemporalProjectileEmitter.LegendaryBankDirection(normal, normal, Vector3.right), Is.EqualTo(normal));
            Assert.That(TemporalProjectileEmitter.LegendaryBankDirection(sideways, normal, -normal), Is.EqualTo(sideways));
            Assert.That(TemporalProjectileEmitter.LegendaryBankDirection(-sideways, normal, Vector3.right), Is.EqualTo(-sideways));
            Assert.That(TemporalProjectileEmitter.LegendaryBankDirection(sideways, Vector3.zero, Vector3.right), Is.EqualTo(sideways));
        }
    }
}
