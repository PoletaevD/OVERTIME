using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class ArcOrdnanceTests
    {
        [Test]
        public void RequisitionsHaveDistinctSparseSerialsAndExistingWeaponIdsStayStable()
        {
            Assert.That(new[] { (int)WeaponId.Compliance, (int)WeaponId.Termination, (int)WeaponId.Deadline, (int)WeaponId.Directive },
                Is.EqualTo(new[] { 0, 1, 2, 3 }));
            var manifest = ArcArmory.AppendTo().Where(data => data.Id != WeaponId.SeveranceMkII).ToArray();
            Assert.That(manifest.Select(data => (int)data.Id), Is.EqualTo(new[] { 4, 6, 7, 9, 13 }));
            Assert.That(manifest.Select(data => ArcProfile.Read(data.Id).Kind), Is.EqualTo(new[]
                { ArcKind.Micro, ArcKind.Fuse, ArcKind.Command, ArcKind.Disk, ArcKind.Echo }));
            Assert.That(ArcArmory.AppendTo(manifest[0], manifest[0]).Count(data => data.Id == manifest[0].Id), Is.EqualTo(1));
        }

        [Test]
        public void AnySurfaceReflectionKeepsTheDiskCrossSectionOrthogonal()
        {
            foreach (var normal in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.forward })
            {
                var inPlane = ArcProfile.SafeUp(normal, Vector3.forward);
                var incoming = (-normal * .35f + inPlane).normalized;
                var outgoing = Vector3.Reflect(incoming, normal);
                var up = ArcProfile.ReframeUp(ArcProfile.SafeUp(incoming, normal), incoming, outgoing);
                Assert.That(Vector3.Dot(incoming, normal), Is.LessThan(0f));
                Assert.That(Vector3.Dot(outgoing, normal), Is.EqualTo(-Vector3.Dot(incoming, normal)).Within(.00001f));
                Assert.That(up.magnitude, Is.EqualTo(1f).Within(.00001f));
                Assert.That(Vector3.Dot(up, outgoing), Is.EqualTo(0f).Within(.00001f));
            }
        }

        [Test]
        public void AllAmmoStockChannelsReconcileWithoutSharingTheirAmmo()
        {
            var definitions = ArcArmory.AppendTo();
            var owned = new AmmoStock();
            var pickupTime = new AmmoStock();
            for (var index = 0; index < definitions.Length; index++)
            {
                var id = definitions[index].Id;
                owned.Add(id, 40 + index * 2);
                pickupTime.Add(id, 10 + index);
            }

            var restored = new AmmoStock();
            restored.Add(WeaponId.Directive, 3);
            restored.Reconcile(owned, pickupTime);
            Assert.That(restored.Get(WeaponId.Directive), Is.EqualTo(3));
            for (var index = 0; index < definitions.Length; index++)
            {
                var id = definitions[index].Id;
                Assert.That(restored.Get(id), Is.EqualTo(30 + index));
                Assert.That(EncounterLoot.AmmoName(id), Is.Not.EqualTo("PISTOL CELLS"));
            }
        }
    }
}
