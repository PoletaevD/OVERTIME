using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class SecurityDispatchTests
    {
        private static MeshRenderer Mark(SecurityEnemy enemy, string label) =>
            enemy.GetComponentsInChildren<MeshRenderer>(true).Single(renderer => renderer.name == label);

        private static Vector4 Ink(MeshRenderer draw)
        {
            var block = new MaterialPropertyBlock();
            draw.GetPropertyBlock(block);
            return block.GetVector("_DispatchInk");
        }

        private static void Tick(TemporalDirector director, int ticks, TemporalMode mode = TemporalMode.Normal)
        {
            var selection = new TemporalSelection();
            selection.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, selection);
            for (var i = 0; i < ticks; i++) director.Advance(TemporalTimeline.TickDuration, input);
        }

        [Test]
        public void HostileFlightKeepsAMinimumHeadOnMarkAndResetsItsRibbonOnRewind()
        {
            using var flight = new ProjectileFlightVisual.Assets();
            var host = new GameObject("Threat fixture");
            try
            {
                var bolt = new ProjectileFlightVisual(host.transform, flight, false);
                var view = new Ray(Vector3.zero, Vector3.forward);
                var ribbon = host.GetComponent<LineRenderer>();
                var halo = host.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "Flight Halo");
                var block = new MaterialPropertyBlock();
                foreach (var form in new[] { ProjectileFlightVisual.Form.Directive, ProjectileFlightVisual.Form.Compliance,
                    ProjectileFlightVisual.Form.Drone, ProjectileFlightVisual.Form.Pellet, ProjectileFlightVisual.Form.Sentinel,
                    ProjectileFlightVisual.Form.ExecutorLance, ProjectileFlightVisual.Form.ExecutorPulse })
                {
                    bolt.SetStyle(form, .13f, .13f, false);
                    bolt.Present(Vector3.forward * 10f, Vector3.back, 4f, 16f, view, true, false, false, Vector3.zero, 0f);
                    Assert.That(ribbon.enabled, Is.True, form.ToString());
                    Assert.That(Vector3.Distance(ribbon.GetPosition(0), ribbon.GetPosition(1)), Is.GreaterThan(1.16f));
                    Assert.That(halo.transform.localScale.x, Is.GreaterThanOrEqualTo(.29f));
                    halo.GetPropertyBlock(block);
                    Assert.That(block.GetVector("_FlightStyle"), Is.EqualTo(new Vector4(7,0,0,0)));
                    bolt.Present(Vector3.forward * 10f, Vector3.back, .001f, 16f, view, true, true, false, Vector3.zero, 0f);
                    Assert.That(ribbon.enabled, Is.False);
                    bolt.Present(Vector3.forward * 10f, Vector3.back, 4f, 16f, view, false, true, false, Vector3.zero, 0f);
                    Assert.That(ribbon.enabled, Is.False);
                    Assert.That(halo.enabled, Is.True, "Quiet mode still identifies an incoming hit.");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [UnityTest]
        public IEnumerator OpeningWavePrintsAtItsSocketAndCannotAttackThroughTheShutter()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B", LoadSceneMode.Single);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            player.enabled = false;
            player.CameraRig.ReducedMotion = true;
            var arrivals = 0;
            director.FieldSound += (cue, point) => { if (cue == FieldCue.Dispatch) arrivals++; };
            player.PlaceAt(route.ActiveRoom.transform.TransformPoint(new Vector3(0f,.89f,4.15f)), Quaternion.identity);
            Physics.SyncTransforms();
            director.Advance(0d, default);
            Tick(director, 1);
            var active = route.Current.Enemies.Where(enemy => enemy.EncounterReady).ToArray();
            Assert.That(active, Is.Not.Empty);
            Assert.That(arrivals, Is.EqualTo(1));
            var sources = director.GetComponentsInChildren<AudioSource>(true);
            var arrival = sources.Single(voice => voice.clip != null && voice.clip.name == "Dispatch");
            Assert.That(arrival.spatialBlend, Is.EqualTo(1f));
            Assert.That(arrival.clip.channels, Is.EqualTo(1));
            Assert.That(arrival.clip.length, Is.InRange(.46f,.52f));
            Assert.That(arrival.outputAudioMixerGroup, Is.Not.Null);
            var actor = active.First(enemy => enemy.Kind == SecurityEnemyKind.WallCrawler);
            var seal = Mark(actor, "Dispatch / registration");
            Assert.That(seal.enabled, Is.True);
            Assert.That(seal.sharedMaterial.shader.isSupported, Is.True);
            Assert.That(Ink(seal).w, Is.EqualTo(1f));
            var center = seal.transform.position;
            Tick(director, 39);
            Assert.That(Vector3.Distance(center, seal.transform.position), Is.LessThan(.001f));
            Assert.That(seal.enabled, Is.True);
            Assert.That(Ink(seal).y, Is.InRange(.6f, .8f));
            Tick(director, 21);
            Assert.That(active.All(enemy => enemy.Attacks == 0), Is.True);
            Assert.That(seal.enabled, Is.False);
            director.Energy.Recharge();
            var arrivalsBeforeRestore = arrivals;
            Tick(director, 14, TemporalMode.Override);
            Assert.That(seal.enabled, Is.True);
            Assert.That(arrivals, Is.EqualTo(arrivalsBeforeRestore), "Restore must not replay an arrival.");
        }

        [UnityTest]
        public IEnumerator ReinforcementsWarnAtEachBayAndRewindWithoutDuplicatingTheSound()
        {
            void Prepare(Scene scene, LoadSceneMode mode) => Object.FindAnyObjectByType<SectorRoute>()?.DebugUseLegacyFlow();
            SceneManager.sceneLoaded += Prepare;
            try
            {
                yield return SceneManager.LoadSceneAsync("Security Route Stage 05A.1", LoadSceneMode.Single);
                yield return null;
            }
            finally
            {
                SceneManager.sceneLoaded -= Prepare;
            }

            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            player.enabled = false;
            Assert.That(route.ConfirmSecondary(2) && route.ConfirmUpgrade(0), Is.True);
            var number = Array.FindIndex(route.DebugLibrary, room => room.Id == "containment");
            Assert.That(route.DebugTravel(number, 2), Is.True);
            for (var n = 0; route.Transferring && n < 100; n++)
            {
                director.Advance(.05d, default);
                yield return null;
            }
            Assert.That(route.Transferring, Is.False);
            var encounter = route.Current;
            player.Motor.ResetAt(new Vector3(0f,.89f,encounter.CombatZone.bounds.min.z + .5f), Quaternion.identity);
            Physics.SyncTransforms();
            director.Advance(0d, default);
            Assert.That(encounter.State, Is.EqualTo(EncounterState.Active));
            var count = encounter.ActiveEnemies;
            var batch = route.DebugLibrary[number].Variants[2].ReinforcementBatch;
            var next = encounter.Enemies[count];
            var shutter = Mark(next, "Dispatch / security shutter");
            Assert.That(shutter.enabled, Is.False);
            var arrivals = 0;
            var warnings = new System.Collections.Generic.List<Vector3>();
            director.FieldSound += (cue, point) =>
            {
                if (cue == FieldCue.Dispatch) arrivals++;
                if (cue == FieldCue.Reinforcement) warnings.Add(point);
            };
            player.Motor.ResetAt(route.ActiveRoom.Entry.position, Quaternion.identity);
            Physics.SyncTransforms();
            foreach (var enemy in encounter.Enemies.Where(e => e.EncounterReady))
                director.DamageTarget(enemy, enemy.Body, 1000f, out _);
            director.Advance(0d, default);
            Tick(director, 108);
            Assert.That(warnings.Count, Is.EqualTo(batch));
            Assert.That(warnings[0], Is.EqualTo(next.transform.position));
            Assert.That(next.Body.enabled, Is.False);
            Assert.That(shutter.enabled, Is.True);
            Assert.That(Ink(shutter).z, Is.Zero);
            Assert.That(Ink(shutter).y, Is.GreaterThan(.5f));
            Tick(director, 28);
            Assert.That(arrivals, Is.EqualTo(batch));
            Assert.That(next.EncounterReady && next.Body.enabled, Is.True);
            Assert.That(Ink(shutter).z, Is.EqualTo(1f));
            director.Energy.Recharge();
            Tick(director, 26, TemporalMode.Override);
            Assert.That(next.EncounterReady || next.Body.enabled, Is.False);
            Assert.That(shutter.enabled, Is.True);
            Assert.That(Ink(shutter).z, Is.Zero);
            Assert.That(arrivals, Is.EqualTo(batch));
            Assert.That(warnings.Count, Is.EqualTo(batch));
        }

        [UnityTest]
        public IEnumerator AVisibleGuardLocksBeforeItsFirstShotAndStopsOnDeath()
        {
            yield return SceneManager.LoadSceneAsync("Security Playground", LoadSceneMode.Single);
            yield return null;
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            player.enabled = false;
            director.RequestRestart();
            director.Advance(0d, default);
            var guard = GameObject.Find("Security Unit 01").GetComponent<SecurityEnemy>();
            player.Motor.ResetAt(new Vector3(-4.5f,.89f,-2.8f), Quaternion.identity);
            Physics.SyncTransforms();
            var tell = Mark(guard, "Hostile / aperture lock");
            var marked = 0;
            for (var n = 0; n < 120 && guard.Attacks == 0; n++)
            {
                Tick(director, 1);
                if (tell.enabled && guard.Attacks == 0) marked++;
            }
            Assert.That(marked, Is.GreaterThan(4));
            Assert.That(guard.Attacks, Is.GreaterThan(0u));
            director.DamageTarget(guard, guard.Body, 1000f, out _);
            Assert.That(tell.enabled, Is.False);
        }
    }
}
