using NUnit.Framework;
using UnityEngine;

namespace Overtime
{
    internal sealed class DeadAirAfterlifeTests
    {
        [TestCase(1f)]
        [TestCase(-1f)]
        public void BlenderAxesAndBothHandednessesRegisterToAuthoredIngress(float handedness)
        {
            var axis = Quaternion.Euler(16f, 130f, -72f);
            Assert.That(DeadAirAfterlife.TryBasis(axis * (19f * Vector3.forward), axis * (19f * Vector3.up),
                axis * (handedness * 19f * Vector3.right), out var fix, out var mirror), Is.True);
            Assert.That(mirror, Is.EqualTo(handedness < 0f));
            Assert.That(Vector3.Distance(fix * (axis * Vector3.forward), Vector3.forward), Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(fix * (axis * Vector3.up), Vector3.up), Is.LessThan(.0001f));
        }

        [Test]
        public void WrongUnitsOrCollapsedAxesLeaveOriginalVenueAlone()
        {
            var f = Vector3.forward * 19f;
            var u = Vector3.up * 19f;
            var r = Vector3.right * 19f;
            Assert.That(DeadAirAfterlife.TryBasis(f * .01f, u, r, out _, out _), Is.False);
            Assert.That(DeadAirAfterlife.TryBasis(f, f, r, out _, out _), Is.False);
            Assert.That(DeadAirAfterlife.TryBasis(f, u, f, out _, out _), Is.False);
            Assert.That(DeadAirAfterlife.TrySurvey(null, out _, out _), Is.False);
        }

        [Test]
        public void ActualImportedSkullIsOnFarWallAndReadableBeforeCommitWithoutChangingPitch()
        {
            var art = Resources.Load<GameObject>(DeadAirAfterlife.Asset);
            Assert.That(DeadAirAfterlife.TrySurvey(art, out var turn, out _), Is.True);
            var boss = DeadAirFlight.Sample(DeadAirPhase.Carrier, 0d, false);
            var count = 0;
            foreach (var t in art.GetComponentsInChildren<Transform>(true))
            {
                if (t.name is not ("AfterlifeEyes" or "AfterlifeNotch" or "AfterlifeJaw")) continue;
                count++;
                var point = turn * t.position;
                Assert.That(point.magnitude, Is.InRange(19.0005f, 19.027f));
                Assert.That(point.z, Is.GreaterThan(boss.z + 3f));
                foreach (var advance in new[] { -2f, -.6f, DeadAirIngress.SeamBehind, .25f })
                {
                    var eye = DeadAirIngress.EntryLocal - DeadAirIngress.CenterLocal +
                        new Vector3(0f, .57f, advance);
                    var ray = point - eye;
                    var elevation = Mathf.Atan2(ray.y, ray.z) * Mathf.Rad2Deg;
                    Assert.That(elevation, Is.InRange(4f, 36.5f));
                    Assert.That(Mathf.Atan2(boss.y - eye.y, boss.z - eye.z) * Mathf.Rad2Deg,
                        Is.GreaterThan(elevation + 17f));
                }
            }
            Assert.That(count, Is.EqualTo(3));
        }
    }
}
