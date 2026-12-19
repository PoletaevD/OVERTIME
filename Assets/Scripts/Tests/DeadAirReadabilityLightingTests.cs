using NUnit.Framework;
using UnityEngine;

namespace Overtime
{
    internal sealed class DeadAirReadabilityLightingTests
    {
        [TestCase(0f, 1f, 0f)]
        [TestCase(0f, -1f, 0f)]
        [TestCase(.017f, .999f, -.021f)]
        [TestCase(-.821f, -.215f, -.601f)]
        [TestCase(1f, 0f, 0f)]
        public void GrazingFrameRemainsOrthogonalWhenPlayerIsInvertedOrAtEitherPole(float x, float y, float z)
        {
            var toward = new Vector3(x, y, z).normalized;
            DeadAirReadabilityLighting.ResolveFrame(toward, Vector3.up, Vector3.right, Vector3.left, out var side, out var up);
            Assert.That(side.magnitude, Is.EqualTo(1).Within(1e-4));
            Assert.That(up.magnitude, Is.EqualTo(1).Within(1e-4));
            Assert.That(Mathf.Abs(Vector3.Dot(toward, side)), Is.LessThan(1e-4f));
            Assert.That(Mathf.Abs(Vector3.Dot(toward, up)), Is.LessThan(1e-4f));
            Assert.That(Mathf.Abs(Vector3.Dot(up, side)), Is.LessThan(1e-4f));
        }

        [Test]
        public void SteadyShellLiftIsBelowBrightPatchesAndNeverRetintsCueMaterials()
        {
            Assert.That(DeadAirReadabilityLighting.IsAsh("DA_AshMedium / broadcast"), Is.True);
            Assert.That(DeadAirReadabilityLighting.IsAsh("DA_CRT_Eye / broadcast"), Is.False);
            Assert.That(DeadAirReadabilityLighting.IsAsh("Ivory / left safety rail"), Is.False);
            Assert.That(DeadAirReadabilityLighting.IsAsh("DA_Retro_Cyan / broadcast"), Is.False);
            Assert.That(DeadAirReadabilityLighting.AshLift("DA_AshDark"), Is.LessThan(DeadAirReadabilityLighting.AshLift("DA_Ash")));
            Assert.That(DeadAirReadabilityLighting.AshLift("DA_Ash"), Is.LessThan(DeadAirReadabilityLighting.AshLift("DA_AshLight")));
            Assert.That(DeadAirReadabilityLighting.BossLightLayer & 1u, Is.EqualTo(0u));
        }

        [Test]
        public void VenueBounceHasContinuousPolesAndSeamAndNeverClipsTheLinearMap()
        {
            for (int lat = -90; lat <= 90; lat += 5)
            {
                var seam = DeadAirReadabilityLighting.VenueBounce(lat, 0f);
                var wrap = DeadAirReadabilityLighting.VenueBounce(lat, 360f);
                Assert.That(((Vector4)(wrap - seam)).sqrMagnitude, Is.LessThan(1e-8f));
                for (int lon = 0; lon < 360; lon += 5)
                {
                    var c = DeadAirReadabilityLighting.VenueBounce(lat, lon);
                    Assert.That(c.maxColorComponent, Is.LessThan(.25f));
                    Assert.That(c.grayscale, Is.InRange(.055f, .14f));
                    if (Mathf.Abs(lat) == 90)
                        Assert.That(((Vector4)(c - seam)).sqrMagnitude, Is.LessThan(1e-8f));
                }
            }
        }

        [Test]
        public void BayFillIsScopedAndSeparatesTrimFromUnlitJoints()
        {
            Assert.That(DeadAirReadabilityLighting.TryBayBounce("DA_Frame / broadcast", out var trim), Is.True);
            Assert.That(DeadAirReadabilityLighting.TryBayBounce("DA_CaseBlack / broadcast", out var deep), Is.True);
            Assert.That(trim.grayscale, Is.GreaterThan(deep.grayscale));
            foreach (var name in new[] { "DA_Retro_Cyan", "DA_Seam", "DA_CRT_Eye", "DA_Rubber", "DA_FrameDisplay" })
                Assert.That(DeadAirReadabilityLighting.TryBayBounce(name + " / broadcast", out _), Is.False);
            var lit = DeadAirReadabilityLighting.VenueBounce(-14f, 47f);
            var quiet = DeadAirReadabilityLighting.VenueBounce(-14f, 0f);
            Assert.That(lit.grayscale, Is.GreaterThan(quiet.grayscale + .02f));
        }

        [Test]
        public void PigmentFloorKeepsOriginalAccentAndTransparencyValues()
        {
            var q = DeadAirReadabilityLighting.LiftPigment(new Color(.03f, .51f, .04f, .78f));
            Assert.That(q.r, Is.GreaterThan(.03f));
            Assert.That(q.g, Is.EqualTo(.51f));
            Assert.That(q.b, Is.GreaterThan(.04f));
            Assert.That(q.a, Is.EqualTo(.78f));
        }

        [Test]
        public void RasterGeometryNeverReceivesClassifiedBodyLight()
        {
            var root = new GameObject("DJ");
            try
            {
                var shell = new GameObject("CRT deck chassis").transform;
                var screen = new GameObject("CRT_L_GlassPivot").transform;
                var raster = new GameObject("slanted glass mesh").transform;
                shell.SetParent(root.transform, false);
                screen.SetParent(root.transform, false);
                raster.SetParent(screen, false);
                Assert.That(DeadAirReadabilityLighting.IsSignalRenderer(shell, root.transform), Is.False);
                Assert.That(DeadAirReadabilityLighting.IsSignalRenderer(raster, root.transform), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}

