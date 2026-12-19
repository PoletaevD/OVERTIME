#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirDischargeTests
    {
        private GameObject _anchor;
        private DeadAirDischarge _effect;
        private LineRenderer Beam => _anchor.GetComponentsInChildren<LineRenderer>(true).Single();
        private static readonly Vector3 s_muzzle = new(.13f,-.21f,.61f);
        private static readonly Vector3 s_end = new(0f,.45f,8.52f);

        [SetUp]
        public void SetUp()
        {
            _anchor = new GameObject("BeatGun v6 test");
            _effect = new DeadAirDischarge(_anchor.transform);
        }

        [TearDown]
        public void TearDown()
        {
            _effect.Dispose();
            Object.DestroyImmediate(_anchor);
        }

        [Test]
        public void TimedMissStartsAtAuthoredNoseAndStillOpensPurpleWaveformButNoHitStamp()
        {
            _effect.Fire(s_muzzle,s_end,false,false,false,7d);
            Assert.That(_effect.RayVisible && _effect.MuzzleVisible, Is.True);
            Assert.That(_effect.ImpactVisible, Is.False);
            Assert.That(Beam.GetPosition(0),Is.EqualTo(s_muzzle));
            Assert.That(Beam.GetPosition(1),Is.EqualTo(s_end));
            var muzzle = _anchor.GetComponentsInChildren<MeshRenderer>().Single(draw => draw.name == "DEAD AIR / violet muzzle");
            Assert.That(Vector3.Distance(muzzle.transform.position,s_muzzle), Is.LessThan(.03f));
            var block = new MaterialPropertyBlock();
            Beam.GetPropertyBlock(block);
            Assert.That(block.GetVector("_ShotPeak").z, Is.GreaterThan(8f));
            Assert.That(block.GetVector("_ShotWave").w, Is.Zero);
            _effect.Present(7d+.03d);
            Beam.GetPropertyBlock(block);
            var held = block.GetVector("_ShotWave");
            _effect.Present(7d+.03d);
            Beam.GetPropertyBlock(block);
            Assert.That(block.GetVector("_ShotWave"), Is.EqualTo(held));
            _effect.Present(7.14d);
            Assert.That(_effect.RayVisible || _effect.MuzzleVisible || _effect.ImpactVisible, Is.False);
        }

        [Test]
        public void SilentHitUsesTheSameVioletFamilyAndSmallerReducedMotionFootprint()
        {
            _effect.Fire(s_muzzle,s_end,true,false,false,1d);
            Assert.That(_effect.ImpactVisible, Is.True);
            var width = Beam.widthMultiplier;
            var block = new MaterialPropertyBlock();
            _effect.Fire(s_muzzle,s_end,true,true,true,2d);
            Beam.GetPropertyBlock(block);
            var peak = block.GetVector("_ShotPeak");
            Assert.That(block.GetVector("_ShotWave").w, Is.EqualTo(1f));
            Assert.That(peak.z, Is.GreaterThan(peak.x));
            Assert.That(peak.x, Is.GreaterThan(peak.y * 5f));
            Assert.That(Beam.widthMultiplier, Is.LessThan(width));
            Assert.That(_anchor.GetComponentsInChildren<Renderer>(true).Length, Is.EqualTo(3), "Only three reusable world draws.");
            Assert.That(_anchor.GetComponentsInChildren<Light>(true).Length, Is.Zero, "A note does not flash the arena.");
            _effect.Present(2.16d);
            Assert.That(_effect.RayVisible || _effect.MuzzleVisible, Is.False);
            Assert.That(_effect.ImpactVisible, Is.True);
            _effect.Present(2.24d);
            Assert.That(_effect.ImpactVisible, Is.False);
        }

        [Test]
        public void ActualUnlitShaderWritesVioletAboveTheProjectBloomThresholdInHdr()
        {
            var shader = Resources.Load<Shader>(DeadAirDischarge.ResourcePath);
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.isSupported, Is.True);
            Assert.That(Beam.sharedMaterial.shader, Is.SameAs(shader), "Test the real shader, never a fallback ribbon.");
            if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
                Assert.Ignore("The test graphics device has no half-float render target.");

            var old = RenderTexture.active;
            var target = RenderTexture.GetTemporary(72,40,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
            var buffer = new Texture2D(72,40,TextureFormat.RGBAFloat,false,true);
            var mat = new Material(shader);
            try
            {
                mat.SetVector("_ShotPeak",DeadAirDischarge.VioletPeak);
                mat.SetVector("_ShotWave",new Vector4(0f,.03f,0f,0f));
                RenderTexture.active = target;
                GL.Clear(false,true,Color.black);
                Graphics.Blit(Texture2D.blackTexture,target,mat);
                RenderTexture.active = target;
                buffer.ReadPixels(new Rect(0,0,72,40),0,0);
                var center = buffer.GetPixel(36,20);
                Assert.That(center.r, Is.GreaterThan(2.1f));
                Assert.That(center.b, Is.GreaterThan(center.r));
                Assert.That(center.g, Is.LessThan(.85f));
                Assert.That(center.maxColorComponent, Is.GreaterThan(1.35f));
            }
            finally
            {
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(mat);
                Object.DestroyImmediate(buffer);
            }
        }
    }
}
#endif
