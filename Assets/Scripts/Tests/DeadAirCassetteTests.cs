using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirCassetteTests
    {
        [Test]
        public void SixthPulseStartsAnExactTwoSecondServiceWithNoReserveCounter()
        {
            var cassette = new DeadAirCassette();
            for (var n = 0; n < DeadAirCassette.Capacity; n++)
            {
                Assert.That(cassette.TryPulse(n * .1d, out var automatic), Is.True);
                Assert.That(automatic, Is.EqualTo(n == DeadAirCassette.Capacity - 1));
                Assert.That(cassette.Pulses, Is.EqualTo(DeadAirCassette.Capacity - 1 - n));
            }

            Assert.That(cassette.Reloading, Is.True);
            Assert.That(cassette.TryPulse(1.5d, out _), Is.False, "The previous one-second check is now the midpoint.");
            Assert.That(cassette.View(1.5d).ReloadProgress, Is.EqualTo(.5f).Within(.00001f));
            Assert.That(cassette.TryPulse(2.499d, out _), Is.False);
            var view = cassette.View(2.499d);
            Assert.That(view.ReloadProgress, Is.EqualTo(.9995f).Within(.0001f));
            var completed = cassette.View(2.5d);
            Assert.That(completed.Reloading, Is.False);
            Assert.That(completed.Pulses, Is.EqualTo(6));
            Assert.That(cassette.TryPulse(2.5d, out var anotherReload), Is.True);
            Assert.That(anotherReload, Is.False);
        }

        [Test]
        public void PartialManualServiceDoesNotRestartAndNeverRewindsAsWorldMovesBack()
        {
            var cassette = new DeadAirCassette();
            Assert.That(cassette.TryReload(0d), Is.False, "A full cassette is not ejected.");
            Assert.That(cassette.TryPulse(0d, out _), Is.True);
            Assert.That(cassette.TryReload(.12d), Is.True);
            Assert.That(cassette.TryReload(.27d), Is.False);
            Assert.That(cassette.View(1.12d).ReloadProgress, Is.EqualTo(.5f).Within(.0001f));
            Assert.That(cassette.View(1.12d).ReloadProgress, Is.EqualTo(.5f).Within(.0001f), "A paused DSP position freezes pose.");
            Assert.That(cassette.TryPulse(.11d, out _), Is.False, "An older world sample does not refill or shoot.");
            Assert.That(cassette.View(1.12d).Pulses, Is.EqualTo(5), "No refill at the old deadline.");
            Assert.That(cassette.TryPulse(2.1199d, out _), Is.False);
            Assert.That(cassette.View(2.12d).Pulses, Is.EqualTo(6));
            Assert.That(cassette.TryReload(2.13d), Is.False);
            Assert.That(cassette.TryPulse(2.14d, out _), Is.True);
            Assert.That(cassette.TryReload(2.21d), Is.True);
            cassette.Refill(2.71d);
            Assert.That(cassette.Pulses, Is.EqualTo(6), "Incoming phase cannot inherit an almost empty cassette.");
            Assert.That(cassette.Reloading, Is.False);
        }

        [Test]
        public void IndependentImportedAnchorAdapterTraversesAndRestoresWithoutAnFbx()
        {
            var root = new GameObject("Synthetic cassette instrument");
            try
            {
                var grip = Marker(root.transform, "GripAnchor", Vector3.zero);
                Marker(root.transform, "Muzzle", grip.position + .70f * Vector3.forward);
                var mag = Marker(root.transform, "MagPivot", new Vector3(.02f, -.06f, .20f));
                var bolt = Marker(root.transform, "BoltCarrier", new Vector3(.04f, .075f, .27f));
                var latch = Marker(root.transform, "LatchPivot", new Vector3(-.03f, -.061f, .18f));
                Marker(root.transform, "LatchOpenAnchor", latch.position + Vector3.down * .035f);
                Marker(root.transform, "CassetteOutAnchor", mag.position + new Vector3(-.028f, -.158f, -.016f));
                Marker(root.transform, "BoltTravelAnchor", bolt.position - .022f * Vector3.forward);
                var pose = DeadAirPhaseRailPose.Bind(root);
                var magRest = mag.localPosition;
                var boltRest = bolt.localPosition;
                Assert.That(pose.HasCassette && pose.HasCarrier, Is.True);
                pose.Present(new DeadAirCassetteFrame(true, true, 0, .474f, 1f), default, false);
                Assert.That(Vector3.Distance(mag.localPosition, magRest), Is.InRange(.156f, .166f));
                Assert.That(Quaternion.Angle(root.transform.localRotation, Quaternion.identity), Is.GreaterThan(8f));
                Assert.That(Quaternion.Angle(latch.localRotation, Quaternion.identity), Is.GreaterThan(12f));
                pose.Present(new DeadAirCassetteFrame(true, true, 0, .854f, 1f), default, true);
                Assert.That(Vector3.Distance(bolt.localPosition, boltRest), Is.EqualTo(.022f).Within(.0002f));
                Assert.That(mag.localPosition, Is.EqualTo(magRest));
                Assert.That(root.transform.localRotation, Is.EqualTo(Quaternion.identity), "Reduce-motion keeps the viewmodel stable.");
                pose.Present(new DeadAirCassetteFrame(true, false, 6, 0f, 1f), default, false);
                Assert.That(mag.localPosition, Is.EqualTo(magRest));
                Assert.That(bolt.localPosition, Is.EqualTo(boltRest));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RearGripStaysAtMountInHipAimAndServiceWithAnOffsetImportOrigin()
        {
            var parent = new GameObject("Viewmodel mounting root");
            try
            {
                var art = Marker(parent.transform, "Offset rig", new Vector3(.12f, -.21f, .14f));
                art.localRotation = Quaternion.Euler(0f, 180f, 0f);
                art.localScale = Vector3.one * 1.18f;
                var grip = Marker(art, "GripAnchor", new Vector3(.013f, -.055f, .21f));
                var muzzle = Marker(art, "Muzzle", new Vector3(.013f, .06f, -.57f));
                var screen = Marker(art, "BeatScreen", new Vector3(-.052f, .089f, .29f));
                var ads = Marker(art, "ADSAnchor", new Vector3(.013f, .118f, .09f));
                var mag = Marker(art, "MagPivot", new Vector3(.013f, -.11f, -.11f));
                var cassette = Marker(mag, "Cassette", new Vector3(.01f, -.02f, .01f));
                var outOffset = new Vector3(.012f, -.146f, .020f);
                Marker(art, "CassetteOutAnchor", mag.localPosition + outOffset);
                var pose = DeadAirPhaseRailPose.Bind(art.gameObject);
                var magRest = mag.localPosition;
                var screenRest = screen.localPosition;
                var adsRest = ads.localPosition;
                var muzzleRest = muzzle.localPosition;
                var hip = new Vector3(.012f, -.018f, -.025f);
                var aimed = new Vector3(.05f, -.034f, -.015f);

                pose.Present(new DeadAirCassetteFrame(true, false, 6, 0f, 1f), default, false);
                pose.PlaceGrip(hip);
                Assert.That(Vector3.Distance(grip.position, parent.transform.TransformPoint(hip)), Is.LessThan(.0001f));
                Assert.That(muzzle.position.z - grip.position.z, Is.GreaterThan(.85f));
                var cassetteRest = cassette.position;

                pose.Present(new DeadAirCassetteFrame(true, true, 0, .474f, 1f), default, false);
                pose.PlaceGrip(aimed);
                Assert.That(Vector3.Distance(grip.position, parent.transform.TransformPoint(aimed)), Is.LessThan(.0001f));
                Assert.That(Vector3.Distance(mag.localPosition, magRest), Is.EqualTo(outOffset.magnitude).Within(.0001f));
                Assert.That(Vector3.Distance(cassette.position, cassetteRest), Is.GreaterThan(.08f));
                Assert.That(screen.localPosition, Is.EqualTo(screenRest));
                Assert.That(ads.localPosition, Is.EqualTo(adsRest));
                Assert.That(muzzle.localPosition, Is.EqualTo(muzzleRest));

                pose.Present(new DeadAirCassetteFrame(true, false, 6, 0f, 1f), default, false);
                pose.PlaceGrip(hip);
                Assert.That(Vector3.Distance(cassette.position, cassetteRest), Is.LessThan(.0001f));
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void ImportedParityPutsTheSingleCrtOnTheLeftWithoutMovingTheBore(int side)
        {
            var mount = new GameObject("Rotated camera mount");
            mount.transform.SetPositionAndRotation(new Vector3(3f, 4f, -2f), Quaternion.Euler(13f, 32f, 6f));
            try
            {
                var art = Marker(mount.transform, "Imported R02", new Vector3(.012f, -.018f, -.025f));
                var grip = Marker(art, "GripAnchor", Vector3.zero);
                var muzzle = Marker(art, "Muzzle", new Vector3(0f, .047f, .45f));
                var face = Marker(art, "ScreenFaceAnchor", new Vector3(side * .052f, .091f, -.118f));
                var normal = Marker(art, "ScreenNormalAnchor", new Vector3(side * .086f, .099f, -.136f));
                var mag = Marker(art, "MagPivot", new Vector3(0f, -.032f, .16f));
                Marker(art, "CassetteOutAnchor", new Vector3(.017f, -.161f, .15f));
                var pose = DeadAirPhaseRailPose.Bind(art.gameObject);
                Assert.That(pose.HasCassette, Is.True);
                var originalGrip = grip.position;
                var originalBore = muzzle.position;
                var originalMag = mag.position;
                var localFace = mount.transform.InverseTransformPoint(face.position);
                var localGrip = mount.transform.InverseTransformPoint(grip.position);
                var localNormal = mount.transform.InverseTransformPoint(normal.position);
                Assert.That(localFace.x - localGrip.x, Is.EqualTo(-.052f).Within(.0001f));
                Assert.That((localNormal - localFace).normalized.x, Is.LessThan(-.75f));
                Assert.That(art.localScale.x, Is.EqualTo(-side));
                pose.Present(new DeadAirCassetteFrame(true, false, 6, 0f, 1f), default, false);
                pose.PlaceGrip(localGrip);
                Assert.That(Vector3.Distance(grip.position, originalGrip), Is.LessThan(.0001f));
                Assert.That(Vector3.Distance(muzzle.position, originalBore), Is.LessThan(.0001f));
                Assert.That(Vector3.Distance(mag.position, originalMag), Is.LessThan(.0001f));
            }
            finally
            {
                Object.DestroyImmediate(mount);
            }
        }

        private static Transform Marker(Transform parent, string name, Vector3 position)
        {
            var item = new GameObject(name).transform;
            item.SetParent(parent, false);
            item.localPosition = position;
            return item;
        }
    }
}
