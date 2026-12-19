using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class MeridianDischargeVfxTests
    {
        [Test]
        public void AllArcsHaveDistinctBoundedApertures()
        {
            var arsenal = (WeaponId[])Enum.GetValues(typeof(WeaponId));
            var flashes = arsenal.Select(MuzzleFlashVfx.Profile).ToArray();
            Assert.That(flashes.Select(f => f.Mark).Distinct().Count(), Is.EqualTo(arsenal.Length));
            Assert.That(flashes, Has.Length.EqualTo(10));
            foreach (var flash in flashes)
            {
                Assert.That(flash.Core, Is.InRange(.025f, .075f));
                Assert.That(flash.Life, Is.InRange(flash.Core, .30f));
                Assert.That(flash.Sparks, Is.InRange(1, 16));
                Assert.That(flash.Light, Is.LessThan(3f));
            }

            var material = Resources.Load<Material>("Player Muzzle Flash");
            Assert.That(material, Is.Not.Null);
            Assert.That(material.shader.isSupported, Is.True);
            Assert.That(material.HasProperty("_MeridianLabels"), Is.True);
        }

        [UnityTest]
        public IEnumerator DischargeClocksCanHoldPauseAndClearOnReversedTime()
        {
            var mount = new GameObject("Discharge clock mount");
            var flash = new MuzzleFlashVfx(mount.transform, 0);
            try
            {
                var core = mount.transform.Find("Player Muzzle Flash VFX/Flash Core").GetComponent<Renderer>();
                var rim = mount.transform.Find("Player Muzzle Flash VFX/Discharge pressure shell").GetComponent<Renderer>();
                var lamp = mount.GetComponentInChildren<Light>(true);

                flash.Play(mount.transform, 11, false, WeaponId.Overtime, WeaponPayload.Cryo);
                flash.Present(null, 5d);
                Assert.That(core.enabled && rim.enabled, Is.True);
                var ink = new MaterialPropertyBlock();
                core.GetPropertyBlock(ink);
                Assert.That(ink.GetVector("_MeridianLabels").x, Is.EqualTo(8f));
                Assert.That(ink.GetColor("_ChamberInk"), Is.Not.EqualTo(ink.GetColor("_PayloadInk")));

                flash.Present(null, 5.079d);
                Assert.That(core.enabled || flash.IsFlashing, Is.False);
                Assert.That(rim.enabled, Is.True);
                var held = rim.transform.localScale;
                flash.Present(null, 5.079d);
                Assert.That(rim.transform.localScale, Is.EqualTo(held));
                flash.Present(null, 4.99d);
                Assert.That(rim.enabled || lamp.enabled, Is.False);

                flash.Play(mount.transform, 12, true, WeaponId.Deadline, scope: 1f);
                flash.Present(null, 6d);
                Assert.That(core.enabled, Is.True, "Keep a compact cue when scoped and reduced motion is enabled.");
                Assert.That(rim.enabled || lamp.enabled, Is.False);
            }
            finally
            {
                flash.Dispose();
                Object.Destroy(mount);
            }

            yield return null;
        }

        [Test]
        public void GeometryCanBreakWithoutClaimingAnEnemyHit()
        {
            var pane = new ProjectileImpact(Vector3.zero, Vector3.up, new DamageResult(32f, true),
                false, false, true, surface: ImpactSurface.Optical, surfaceOnly: true);
            var direct = new ProjectileImpact(Vector3.zero, Vector3.up, new DamageResult(32f, false),
                false, false, true, surface: ImpactSurface.Alloy);
            var guarded = new ProjectileImpact(Vector3.zero, Vector3.up, default,
                false, true, true, payloadInk: WeaponPayload.Cryo, surface: ImpactSurface.Alloy);
            var focus = new ProjectileImpact(Vector3.zero, Vector3.up, new DamageResult(32f, false),
                true, false, true, surface: ImpactSurface.Alloy);

            Assert.That(CombatImpact.ReadSignature(pane), Is.EqualTo(CombatImpact.Signature.Surface));
            Assert.That(CombatImpact.Substrate(pane), Is.EqualTo(ImpactSurface.Optical));
            Assert.That(CombatImpact.ReadSignature(direct), Is.EqualTo(CombatImpact.Signature.Confirmed));
            Assert.That(CombatImpact.Substrate(direct), Is.EqualTo(ImpactSurface.Unknown));
            Assert.That(CombatImpact.ReadSignature(guarded), Is.EqualTo(CombatImpact.Signature.Block));
            Assert.That(CombatImpact.Substrate(guarded), Is.EqualTo(ImpactSurface.Unknown));
            Assert.That(CombatImpact.ReadSignature(focus), Is.EqualTo(CombatImpact.Signature.Weak));
            Assert.That(CombatImpact.Substrate(focus), Is.EqualTo(ImpactSurface.Unknown));
        }

        [TestCase("Optical service screen", 3)]
        [TestCase("Sacrificial wall enamel", 1)]
        [TestCase("Optical enclosure fin", 2)]
        [TestCase("Room Deck", 1)]
        [TestCase("Non-slip pad", 4)]
        [TestCase("Merged Art Shell", 0)]
        public void SurfaceNamingIsConservative(string part, int substrate)
        {
            Assert.That((int)CombatImpactSurface.FromName(part), Is.EqualTo(substrate));
        }
    }
}
