using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class ProjectileInkTests
    {
        [Test]
        public void ArcFlightFamiliesAreNotTheSamePrintInDifferentColours()
        {
            var forms = new[]
            {
                ProjectileFlightVisual.Form.MicroPulse,
                ProjectileFlightVisual.Form.ReformCharge,
                ProjectileFlightVisual.Form.CommandPulse,
                ProjectileFlightVisual.Form.Disk,
                ProjectileFlightVisual.Form.OvertimePulse
            };
            var stamps = forms.Select(form => ProjectileFlightVisual.Lens(form, true)).ToArray();
            Assert.That(stamps.Distinct().Count(), Is.EqualTo(forms.Length));
            Assert.That(ProjectileFlightVisual.Lens(ProjectileFlightVisual.Form.Drone, false), Is.EqualTo(7));
            var film = Resources.Load<Shader>("MERIDIAN Contact Print");
            Assert.That(film, Is.Not.Null);
            Assert.That(film.isSupported, Is.True);
        }

        [Test]
        public void AReusedProjectileKeepsItsOwnFamilyAfterBankAndDoesNotLeaveARewindRibbonInReducedMotion()
        {
            var home = new GameObject("Optical flight validation");
            try
            {
                using var materials = new ProjectileFlightVisual.Assets();
                var visual = new ProjectileFlightVisual(home.transform, materials, true);
                var view = new Ray(Vector3.zero,Vector3.forward);
                var position = Vector3.forward * 6f;
                var line = home.GetComponent<LineRenderer>();
                var block = new MaterialPropertyBlock();
                visual.SetStyle(ProjectileFlightVisual.Form.Disk,.1f,.1f,false,WeaponPayload.Echo);
                visual.Present(position,Vector3.forward,5f,28f,view,true,true,false,Vector3.zero,0f);
                line.GetPropertyBlock(block);
                Assert.That(line.enabled, Is.True);
                Assert.That(line.sharedMaterial, Is.SameAs(materials.Wake));
                Assert.That(block.GetVector("_FlightStyle"), Is.EqualTo(new Vector4(5f,1f,0f,-1f)));
                Assert.That(block.GetVector("_FlightAccent").w, Is.EqualTo((float)WeaponPayload.Echo));
                visual.Present(position,Vector3.forward,.001f,28f,view,true,false,false,Vector3.zero,0f);
                Assert.That(line.enabled, Is.False,"The bank starts a new segment and leaves no previous trail.");

                visual.SetStyle(ProjectileFlightVisual.Form.CommandPulse,.1f,.1f,false,WeaponPayload.None);
                visual.Present(position,Vector3.forward,4f,30f,view,false,true,false,Vector3.zero,0f);
                line.GetPropertyBlock(block);
                Assert.That(block.GetVector("_FlightStyle"), Is.EqualTo(new Vector4(4f,1f,1f,0f)));
                Assert.That(block.GetVector("_FlightAccent").w, Is.Zero);
                Assert.That(line.enabled, Is.False);
                var halo = home.GetComponentsInChildren<MeshRenderer>().Single(draw => draw.name == "Flight Halo");
                halo.GetPropertyBlock(block);
                Assert.That(block.GetVector("_FlightStyle").z, Is.EqualTo(1f));
            }
            finally
            {
                Object.DestroyImmediate(home);
            }
        }

        [Test]
        public void BlockingAndWeakPointsCannotBeRecolouredIntoSuccessfulPayloadImpacts()
        {
            var blocked = new ProjectileImpact(Vector3.zero,Vector3.up,default,false,true,true,
                ricochet:true,piercing:true,look:ProjectileFlightVisual.Form.Disk,payloadInk:WeaponPayload.Echo);
            var paid = new ProjectileImpact(Vector3.zero,Vector3.up,default,true,false,true,
                piercing:true,look:ProjectileFlightVisual.Form.CommandPulse,payloadInk:WeaponPayload.Thermic);
            var wall = new ProjectileImpact(Vector3.zero,Vector3.up,default,false,false,true,look:ProjectileFlightVisual.Form.MicroPulse);
            var bank = new ProjectileImpact(Vector3.zero,Vector3.up,default,false,false,true,ricochet:true,look:ProjectileFlightVisual.Form.Disk);
            Assert.That(CombatImpact.ReadSignature(blocked), Is.EqualTo(CombatImpact.Signature.Block));
            Assert.That(CombatImpact.ReadSignature(paid), Is.EqualTo(CombatImpact.Signature.Weak));
            Assert.That(CombatImpact.ReadSignature(wall), Is.EqualTo(CombatImpact.Signature.Surface));
            Assert.That(CombatImpact.ReadSignature(bank), Is.EqualTo(CombatImpact.Signature.Bank));
        }
    }
}
