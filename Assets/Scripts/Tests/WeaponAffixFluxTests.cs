#if UNITY_INCLUDE_TESTS
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class WeaponAffixFluxTests
    {
        [Test]
        public void EveryRegisteredModifierHasAnIndependentMeaningfulVisualRecipe()
        {
            var styles = new HashSet<string>();
            var muzzle = 0;
            var aura = 0;
            foreach (WeaponModifier modifier in Enum.GetValues(typeof(WeaponModifier)))
            {
                var fx = WeaponAffixVfx.Describe(modifier);
                var slot = WeaponModCatalog.Slot(modifier);
                var declared = slot is WeaponModSlot.Optic or WeaponModSlot.Handling or
                    WeaponModSlot.ReloadDamage or WeaponModSlot.ReloadImpulse ?
                    AffixFluxChannel.Aura : AffixFluxChannel.Muzzle;
                Assert.That(fx.Channel, Is.EqualTo(declared), modifier.ToString());
                Assert.That(fx.Profile, Is.Not.Null.And.Not.Empty, modifier.ToString());
                Assert.That(styles.Add(fx.Profile), Is.True, modifier.ToString());
                Assert.That(fx.Pace, Is.InRange(.20f, .98f), modifier.ToString());
                Assert.That(fx.Highlight, Is.Not.EqualTo(fx.Main), modifier.ToString());
                if (declared == AffixFluxChannel.Muzzle)
                {
                    muzzle++;
                }
                else
                {
                    aura++;
                }
            }

            Assert.That(styles.Count, Is.EqualTo(WeaponAffixVfx.IdCount));
            Assert.That(muzzle, Is.EqualTo(15));
            Assert.That(aura, Is.EqualTo(9));
            Assert.That(WeaponAffixVfx.Describe((WeaponModifier)99).Channel, Is.EqualTo(AffixFluxChannel.None));
            var shader = Resources.Load<Shader>("MERIDIAN Affix Flux");
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.isSupported, Is.True);
        }
    }
}
#endif
