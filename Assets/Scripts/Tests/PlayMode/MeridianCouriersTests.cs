using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Form = Overtime.ProjectileFlightVisual.Form;
using Sole = Overtime.MeridianFootfalls.Sole;
using Motion = Overtime.MeridianFootfalls.Motion;

namespace Overtime.Tests
{
    public sealed class MeridianCouriersTests
    {
        [Test]
        public void AllNineProfilesAreDistinctInFlightAndReuseTheirPoolMesh()
        {
            var forms = new[] { Form.Directive, Form.Compliance, Form.Pellet, Form.Deadline, Form.MicroPulse,
                Form.ReformCharge, Form.CommandPulse, Form.Disk, Form.OvertimePulse };
            var slots = forms.Select(f => ProjectileFlightVisual.Lens(f, true)).ToArray();
            Assert.That(slots.Distinct().Count(), Is.EqualTo(forms.Length));
            Assert.That(forms.All(f => ProjectileFlightVisual.Lens(f, false) == 7), Is.True);
            using var pack = new ProjectileFlightVisual.Assets();
            pack.WarmCouriers();
            Assert.That(pack.Courier.shader.isSupported, Is.True);
            var unique = new HashSet<Mesh>();
            foreach (var form in forms)
            {
                var sculpt = pack.MeshFor(form, true);
                Assert.That(unique.Add(sculpt), Is.True, form.ToString());
                Assert.That(sculpt.vertexCount, Is.InRange(24, 3200));
                Assert.That(pack.MeshFor(form, true), Is.SameAs(sculpt));
            }
            Assert.That(pack.MeshFor(Form.Compliance, false), Is.SameAs(pack.Forms[0]));
        }

        [Test]
        public void CappedFlightHasNoPoseHistoryBeyondItsCurrentSegment()
        {
            var instance = new GameObject("Courier slot");
            try
            {
                using var pack = new ProjectileFlightVisual.Assets();
                var visual = new ProjectileFlightVisual(instance.transform, pack, true);
                visual.SetStyle(Form.Disk, .15f, .15f, true, WeaponPayload.Cryo);
                var view = new Ray(Vector3.zero, Vector3.forward);
                var line = instance.GetComponent<LineRenderer>();
                var props = new MaterialPropertyBlock();
                void At(float d, bool rewind = false, bool slow = false, bool quiet = false)
                {
                    visual.Present(view.GetPoint(6f), view.direction, d, 34f, view, !quiet, rewind,
                        slow, Vector3.zero, 0f, Vector3.up);
                }

                At(3f);
                var pose = instance.transform.rotation;
                At(5f);
                Assert.That(Quaternion.Angle(instance.transform.rotation, pose), Is.GreaterThan(25f));
                At(3f, true);
                Assert.That(Quaternion.Angle(instance.transform.rotation, pose), Is.LessThan(.05f));
                Assert.That(line.sharedMaterial, Is.SameAs(pack.Wake));
                At(0f);
                Assert.That(line.enabled, Is.False);
                At(3f, slow: true);
                line.GetPropertyBlock(props);
                Assert.That(props.GetVector("_FlightStyle").w, Is.EqualTo(1f));
                Assert.That(props.GetVector("_FlightAccent").w, Is.EqualTo((float)WeaponPayload.Cryo));
                At(3f, quiet: true);
                Assert.That(line.enabled, Is.False);
                Assert.That(Quaternion.Angle(instance.transform.rotation, Quaternion.identity), Is.LessThan(.05f));
                At(3f);
                var count = instance.GetComponentsInChildren<Renderer>(true).Length;
                for (var i = 0; i < 30; i++) At(3f);
                Assert.That(Quaternion.Angle(instance.transform.rotation, pose), Is.LessThan(.05f));
                Assert.That(instance.GetComponentsInChildren<Renderer>(true).Length, Is.EqualTo(count));
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void EveryFootContactHasFourTakesAndEverySparseIdHasThreeDischarges()
        {
            var feet = new HashSet<AudioClip>();
            foreach (Sole sole in System.Enum.GetValues(typeof(Sole)))
            foreach (Motion motion in System.Enum.GetValues(typeof(Motion)))
            for (var i = 1; i <= 4; i++)
            {
                var clip = Resources.Load<AudioClip>($"Meridian Audio/Pulse/Feet/{sole}{motion}{i}");
                Assert.That(clip, Is.Not.Null);
                Assert.That(clip.channels, Is.EqualTo(1));
                Assert.That(clip.length, Is.InRange(.085f, .7f));
                Assert.That(feet.Add(clip), Is.True);
            }
            Assert.That(feet.Count, Is.EqualTo(64));
            var authored = new[] { WeaponId.Compliance, WeaponId.Termination, WeaponId.Deadline, WeaponId.Directive,
                WeaponId.Micromanagement, WeaponId.Restructuring, WeaponId.ChainOfCommand, WeaponId.Severance,
                WeaponId.Overtime, WeaponId.SeveranceMkII };
            var registered = (WeaponId[])System.Enum.GetValues(typeof(WeaponId));
            Assert.That(registered, Is.EquivalentTo(authored), "Every authored ARC must have its own audio ID.");
            Assert.That(authored.Select(id => (int)id).Distinct().Count(), Is.EqualTo(authored.Length),
                "A new weapon must not alias the original sparse identifier.");

            var voices = new HashSet<AudioClip>();
            foreach (var id in authored)
            for (var i = 1; i <= 3; i++)
            {
                var asset = $"{id} {i}";
                var sound = Resources.Load<AudioClip>("Meridian Audio/" + asset);
                Assert.That(sound, Is.Not.Null, asset);
                Assert.That(sound.name, Is.EqualTo(asset));
                Assert.That(voices.Add(sound), Is.True, asset + " must not reuse another take or weapon's asset.");
            }
            Assert.That(voices.Count, Is.EqualTo(authored.Length * 3));
            foreach (var name in new[] { "OvertimeCharge", "OvertimeEcho", "GuardFire", "DroneFire", "EnforcerFire",
                "AuditorFire", "Jump", "Landing", "Footstep", "RestructuringBurst" })
                Assert.That(Resources.Load<AudioClip>("Meridian Audio/" + name), Is.Not.Null, name);
        }

        [Test]
        public void FeetAreDistanceDrivenFrameIndependentAndCannotBankPausedOrAirborneTravel()
        {
            int Count(int hz, float speed)
            {
                var rhythm = new MeridianFootfalls.Stride();
                var count = 0;
                for (var i = 0; i < hz * 4; i++)
                    if (rhythm.Advance(speed / hz, speed / 9f, 1f / hz)) count++;
                return count;
            }

            var walk = Count(60, 3f);
            var run = Count(60, 9f);
            Assert.That(walk, Is.InRange(6, 9));
            Assert.That(run, Is.InRange(14, 17));
            Assert.That(Count(30, 9f), Is.EqualTo(run));
            Assert.That(Count(120, 9f), Is.EqualTo(run));
            var hold = new MeridianFootfalls.Stride();
            for (var i = 0; i < 60; i++) Assert.That(hold.Advance(0f, 1f, 1f/60f), Is.False);
            Assert.That(hold.Advance(22f, 1f, .033f), Is.False);
            hold.Reset(.118f);
            for (var i = 0; i < 6; i++) Assert.That(hold.Advance(.22f, 1f, 1f/60f), Is.False);
            Assert.That(hold.Advance(1f, 1f, 0f), Is.False);
            Assert.That(MeridianFootfalls.Resolve(ImpactSurface.Ceramic, false, Vector3.up), Is.EqualTo(Sole.Ceramic));
            Assert.That(MeridianFootfalls.Resolve(ImpactSurface.Alloy, false, Vector3.up), Is.EqualTo(Sole.Metal));
            Assert.That(MeridianFootfalls.Resolve(ImpactSurface.Optical, false, Vector3.up), Is.EqualTo(Sole.Glass));
            Assert.That(MeridianFootfalls.Resolve(ImpactSurface.Ceramic, false, Vector3.right), Is.EqualTo(Sole.Magnet));
            Assert.That(MeridianFootfalls.Resolve(ImpactSurface.Alloy, false, Vector3.down), Is.EqualTo(Sole.Magnet));
        }

        [Test]
        public void IncomingBurstsKeepTheFirstHitAndImmediateCriticalEscalation()
        {
            var mix = new CombatAudio.IncomingMix();
            Assert.That(mix.Damage(false, 0d), Is.True);
            for (var i = 0; i < 8; i++)
            {
                Assert.That(mix.Damage(false, i * .006d), Is.False);
            }

            Assert.That(mix.Damage(true, .042d), Is.True);
            Assert.That(mix.Damage(true, .042d), Is.False);
            Assert.That(mix.Damage(false, .046d), Is.True);
            Assert.That(mix.Damage(true, .091d), Is.True);
            Assert.That(mix.Damage(false, 0d), Is.True, "DSP clock restarted.");
        }

        [Test]
        public void IncomingPelletsKeepSeparateLocationsAndAttackDirections()
        {
            var mix = new CombatAudio.IncomingMix();
            ProjectileImpact Hit(Vector3 point, Vector3 direction) => new ProjectileImpact(point, -direction, default, false, false, false, incoming: direction, look: Form.Pellet);
            var front = Hit(Vector3.zero, Vector3.forward);
            Assert.That(mix.Pellet(front, 1d), Is.True);
            Assert.That(mix.Pellet(Hit(Vector3.up * .3f, Vector3.forward), 1.021d), Is.False);
            Assert.That(mix.Pellet(Hit(Vector3.up * 2f, Vector3.forward), 1.021d), Is.True);
            Assert.That(mix.Pellet(Hit(Vector3.up * 2f, Vector3.back), 1.021d), Is.True);
            Assert.That(mix.Pellet(Hit(Vector3.up * 2f, Vector3.back), 1.07d), Is.True);
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator IncomingVolleyKeepsEveryDamagePacketWithoutClippingTheListener()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var listener = Object.FindAnyObjectByType<AudioListener>();
            var health = player.Combat.Health;
            var enabled = player.enabled;
            var meter = listener.gameObject.AddComponent<ShiftAudioMeter>();
            try
            {
                player.enabled = false;
                meter.Arm(3);
                yield return new WaitForSecondsRealtime(.25f);
                if (meter.Frames == 0 || AudioListener.pause || AudioListener.volume == 0f)
                {
                    Assert.Ignore("Requires an active, audible Unity listener.");
                }

                var start = meter.Samples;
                var hp = health.Current;
                var at = listener.transform.position + listener.transform.forward * .25f;
                var impact = new ProjectileImpact(at, Vector3.forward, default, false, false, false, incoming: Vector3.back, look: Form.Pellet);
                for (var i = 0; i < 8; i++)
                {
                    health.ApplyDamage(2);
                    director.PublishImpact(impact);
                }

                yield return new WaitForSecondsRealtime(.30f);
                meter.Finish();
                Assert.That(health.Current, Is.EqualTo(hp - 16));
                Assert.That(meter.Samples, Is.GreaterThan(start));
                var peak = 0f;
                for (var i = start; i < meter.Samples; i++)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(meter.SamplesBuffer[i]));
                }

                Assert.That(peak, Is.GreaterThan(0f).And.LessThan(1f));
            }
            finally
            {
                meter.Finish();
                Object.Destroy(meter);
                player.enabled = enabled;
            }
        }
#endif

        [UnityTest]
        public IEnumerator LivePlayerChannelsUseTheMixerAndFallSilentAcrossPauseAndReverse()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var owner = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            owner.enabled = false;
            var audio = Object.FindAnyObjectByType<CombatAudio>();
            var channels = audio.GetComponents<AudioSource>();
            var effects = channels.Where(source => source.priority is 93 or 154).ToArray();
            Assert.That(effects.Length, Is.EqualTo(9));
            Assert.That(effects.All(s => s.outputAudioMixerGroup != null && !s.ignoreListenerVolume), Is.True);
            var shot = new TemporalInput(default, default, false, false, true, default, fireHeld: true);
            director.Advance(.025d, shot);
            Assert.That(effects.Any(s => s.priority == 93 && s.clip != null), Is.True);
            owner.Suspended = true;
            yield return null;
            yield return null;
            Assert.That(effects.Any(s => s.isPlaying), Is.False);
            owner.Suspended = false;
            for (var i = 0; i < 16; i++) director.Advance(.025d, default);
            var selection = new TemporalSelection();
            selection.Press(TemporalMode.Reset);
            director.Advance(.025d, new TemporalInput(Vector2.up, default, false, false, false, selection));
            yield return null;
            Assert.That(director.IsRewinding, Is.True);
            Assert.That(effects.Any(s => s.isPlaying), Is.False);
        }
    }
}
