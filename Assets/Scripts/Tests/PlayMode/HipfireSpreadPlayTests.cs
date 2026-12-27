#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class HipfireSpreadPlayTests
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private CombatWeapon Gun => _player.Combat.Weapon;
        private TemporalProjectileEmitter Pool => _director.PlayerProjectiles;
        private static readonly Ray Sight = new(new Vector3(180, 130, -192), Vector3.forward);
        private const double Tick = TemporalTimeline.TickDuration;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05A.1");
            yield return null;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = _director.ControlledPlayer;
            _player.enabled = false;
            _director.SetRewardSelection(false);
            // Campaign guards must not inject a second wound into the recovery sample.
            _director.ExecutorTestInvulnerable = true;
            Advance(40);
            Assert.That(_player.Motor.Grounded, Is.True);
        }

        private void Advance(int ticks, Vector2 move = default, bool jump = false, bool ads = false)
        {
            for (int i = 0; i < ticks; i++)
                _director.Advance(Tick, new TemporalInput(move, default, jump && i == 0, false, false,
                    default(TemporalSelection), aimHeld: ads));
        }

        private void Equip(string name)
        {
            var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/" + name + ".asset");
            Gun.DebugEquipInstance(new WeaponInstance(503 + (int)def.Id, def, WeaponRarity.Common));
        }

        private Vector3 Fire(int index = 0)
        {
            Pool.ClearProjectiles();
            Gun.Simulate(Tick, true, false, true, Sight, Vector3.up, Pool);
            Assert.That(Pool.TryReadFlight(index, out var flight, out _, out _), Is.True);
            return flight.direction;
        }

        [TestCase("ARC-01 Compliance")]
        [TestCase("ARC-02 Termination")]
        public void ActualVolleyRespondsToDamageAndReplaysTheSamePattern(string name)
        {
            Equip(name);
            var native = Gun.ActiveDefinition.Tuning.Pellets > 1 ? Gun.ActiveDefinition.Tuning.Spread : 0f;
            Assert.That(Gun.CurrentSpreadHalfAngle, Is.EqualTo(native).Within(.001f));
            var baseline = Gun.Capture();
            var idle = Fire();
            var hasPellets = Gun.ActiveDefinition.Tuning.Pellets > 1;
            Pool.TryReadFlight(1, out var idleOuter, out _, out _);
            Gun.Restore(baseline);
            Assert.That(_player.Combat.TakeDamage(2), Is.True);
            Assert.That(Gun.CurrentSpreadHalfAngle, Is.EqualTo(native + 2f).Within(.001f));
            var hurt = Gun.Capture();
            var perturbed = Fire();
            Assert.That(Vector3.Angle(perturbed, idle), Is.GreaterThan(.1f),
                "Actual emitted direction must differ from the idle shot, not just the HUD.");
            if (hasPellets)
            {
                Assert.That(Pool.TryReadFlight(1, out var outer, out _, out _), Is.True);
                Assert.That(Vector3.Angle(outer.direction, perturbed),
                    Is.EqualTo(Vector3.Angle(idleOuter.direction, idle)).Within(.01f));
            }
            Gun.Restore(hurt);
            Assert.That(Vector3.Distance(Fire(), perturbed), Is.LessThan(.00001f));
        }

        [Test]
        public void AllTenProductionLoadoutsKeepTheirNativeCountAndFitTheirReportedCone()
        {
            var defs = AssetDatabase.FindAssets("t:WeaponDefinition", new[]{"Assets/Settings/Weapons", "Assets/Resources/ARC Armory"})
                .Select(guid => AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            Assert.That(defs.Length, Is.EqualTo(10));
            foreach (var def in defs)
            {
                Gun.DebugEquipInstance(new WeaponInstance(503 + (int)def.Id, def, WeaponRarity.Common));
                Assert.That(Gun.ActiveDefinition, Is.SameAs(def));
                Assert.That(_player.Combat.TakeDamage(1), Is.True);
                Pool.ClearProjectiles();
                for (int tick = 0; tick < 240 && Pool.ActiveCount == 0; tick++)
                    Gun.Simulate(Tick, tick == 0, false, true, Sight, Vector3.up, Pool, fireHeld: def.Type == WeaponType.Charged);
                Assert.That(Pool.ActiveCount, Is.EqualTo(def.Tuning.Pellets + (def.Id == WeaponId.Overtime ? 1 : 0)), def.name);
                for (int i = 0; i < def.Tuning.Pellets; i++)
                {
                    Assert.That(Pool.TryReadFlight(i, out var flight, out _, out _), Is.True);
                    var deviation = Vector3.Angle(Sight.direction, flight.direction);
                    Assert.That(deviation, Is.InRange(.001f, Gun.CurrentSpreadHalfAngle + .01f), def.name);
                }
            }
        }

        private static IEnumerator CaptureReticleProof(string label)
        {
            Canvas.ForceUpdateCanvases();
            var mark = Object.FindAnyObjectByType<PlaygroundPlayer>().GetComponentInChildren<WeaponAimMark>(true);
            var ink = mark.canvasRenderer.GetMesh().colors32;
            Assert.That(ink.Any(c => c.r == 255 && c.a > 0), Is.True, label);
            Assert.That(ink.All(c => c.r == c.g && c.g == c.b && (c.r == 0 || c.r == 255)),
                Is.True, $"{label}: only white strokes and a black contrast outline are allowed");

            // Optional visual proof from the same Game View and simulation as the assertions.
            var folder = SessionState.GetString("Overtime.ReticleProofDirectory", string.Empty);
            if (string.IsNullOrEmpty(folder)) yield break;
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, label + ".png"));
            for (int frame = 0; frame < 4; frame++) yield return null;
        }

        [UnityTest]
        public IEnumerator LiveReticlesHaveDistinctSilhouettesAndMatchProjectedShotCone()
        {
            var mark = _player.GetComponentInChildren<WeaponAimMark>(true);
            Assert.That(mark, Is.Not.Null);
            var view = _player.GetComponentInChildren<Camera>();
            _player.CameraRig.ReducedMotion = true;
            var profiles = AssetDatabase.FindAssets("t:WeaponDefinition", new[]{"Assets/Settings/Weapons", "Assets/Resources/ARC Armory"})
                .Select(guid => AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            Assert.That(profiles.Length, Is.EqualTo(10));
            var shapes = new System.Collections.Generic.HashSet<string>();
            foreach (var def in profiles)
            {
                Gun.DebugEquipInstance(new WeaponInstance(810 + (int)def.Id, def, WeaponRarity.Common));
                yield return null;
                Canvas.ForceUpdateCanvases();
                Assert.That(mark.enabled, Is.True, def.name);
                var mesh = mark.canvasRenderer.GetMesh();
                Assert.That(mesh, Is.Not.Null);
                var vertices = mesh.vertices;
                // Measure the rendered stroke, not just the configured UI color.
                var ink = mesh.colors32;
                int core = System.Array.FindIndex(ink, c => c.r == 255);
                Assert.That(core, Is.GreaterThanOrEqualTo(4), def.name);
                float scale = mark.canvas.scaleFactor;
                float corePx = Vector2.Distance(vertices[core], vertices[core+1]) * scale;
                float outlinePx = (Vector2.Distance(vertices[0], vertices[1])*scale - corePx) * .5f;
                Assert.That(corePx, Is.GreaterThanOrEqualTo(1.95f), def.name + " white stroke");
                Assert.That(outlinePx, Is.GreaterThanOrEqualTo(.97f), def.name + " contrast on either side");
                Assert.That(ink[0].a, Is.GreaterThanOrEqualTo(235), def.name + " outline opacity");
                var triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector2 a = vertices[triangles[i]], b = vertices[triangles[i+1]], c = vertices[triangles[i+2]];
                    float ab = Vector3.Cross(b-a, -a).z, bc = Vector3.Cross(c-b, -b).z, ca = Vector3.Cross(a-c, -c).z;
                    Assert.That((ab > .001f || bc > .001f || ca > .001f) && (ab < -.001f || bc < -.001f || ca < -.001f),
                        Is.True, $"{def.name}: center must not be covered by any reticle triangle");
                }
                var geometry = string.Join(";",vertices.Select(v => $"{v.x:F1}/{v.y:F1}"));
                Assert.That(shapes.Add(geometry), Is.True, $"Repeated silhouette: {def.name}");
                var ray = _player.AimRay;
                var center = view.WorldToScreenPoint(ray.GetPoint(1000f));
                var origin = RectTransformUtility.WorldToScreenPoint(null,mark.rectTransform.position);
                Assert.That(Vector2.Distance(origin,center), Is.LessThan(1.1f), def.name);
                var rim = Quaternion.AngleAxis(Gun.CurrentSpreadHalfAngle, view.transform.up) * ray.direction;
                var edge = view.WorldToScreenPoint(ray.origin + rim*1000f);
                Assert.That(mark.SpreadRadius * mark.canvas.scaleFactor, Is.EqualTo(Vector2.Distance(center,edge)).Within(1.1f), def.name);
                yield return CaptureReticleProof("gun-" + def.Id);
            }
        }

        [UnityTest]
        public IEnumerator LiveReticleTracksMotionHitAndStopsCoveringOpticsOrMenus()
        {
            Equip("ARC-01 Compliance");
            var mark = _player.GetComponentInChildren<WeaponAimMark>(true);
            Assert.That(mark, Is.Not.Null);
            yield return null;
            yield return CaptureReticleProof("state-idle");
            float idle = mark.SpreadRadius;
            Advance(16, Vector2.up);
            yield return null;
            yield return CaptureReticleProof("state-run");
            float moving = mark.SpreadRadius;
            Assert.That(moving, Is.GreaterThan(idle));
            Advance(2, Vector2.up, jump:true);
            yield return null;
            Assert.That(mark.SpreadRadius, Is.GreaterThan(moving));
            yield return CaptureReticleProof("state-air");
            float air = mark.SpreadRadius;
            Assert.That(_player.Combat.TakeDamage(2), Is.True);
            yield return null;
            Assert.That(mark.SpreadRadius, Is.GreaterThan(air));
            yield return CaptureReticleProof("state-hit");
            Advance(240);
            yield return null;
            Assert.That(mark.SpreadRadius, Is.EqualTo(idle).Within(.3f));
            yield return CaptureReticleProof("state-land");
            Gun.Simulate(Tick, true, false, true, _player.AimRay, _player.AimUp, Pool);
            yield return null;
            yield return CaptureReticleProof("state-fire");
            Gun.Simulate(Tick, false, true, true, _player.AimRay, _player.AimUp, Pool);
            Advance(35);
            yield return null;
            yield return CaptureReticleProof("state-reload");
            Assert.That(Gun.IsReloading, Is.True);
            Advance(240);
            var oldSlot = Gun.ActiveSlot;
            Gun.Simulate(Tick,false,false,true,_player.AimRay,_player.AimUp,Pool,selection:WeaponSlotInput.Toggle);
            Advance(9);
            yield return null;
            Assert.That(Gun.ActiveSlot, Is.EqualTo(oldSlot));
            yield return CaptureReticleProof("state-swap-out");
            Assert.That(mark.canvasRenderer.GetMesh().colors32.Max(c => c.a), Is.InRange(110, 145));
            Advance(9);
            yield return null;
            Assert.That(Gun.ActiveSlot, Is.Not.EqualTo(oldSlot));
            Assert.That(mark.enabled, Is.False, "The reticle is invisible when the weapon identity changes.");
            Advance(9);
            yield return null;
            yield return CaptureReticleProof("state-swap-in");
            Assert.That(mark.canvasRenderer.GetMesh().colors32.Max(c => c.a), Is.InRange(110, 145));
            Advance(9);
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(Gun.IsSwitching, Is.False);
            Assert.That(mark.canvasRenderer.GetMesh().colors32.Max(c => c.a), Is.EqualTo(255));
            Advance(35, ads:true);
            yield return null;
            Assert.That(mark.enabled, Is.False);
            Advance(35);
            yield return null;
            Assert.That(mark.enabled, Is.True);
            _director.SetRewardSelection(true);
            yield return null;
            Assert.That(mark.enabled, Is.False);
        }

        [Test]
        public void MovementJumpDamageRecoveryAndAdsUseTheFiredCone()
        {
            Equip("ARC-01 Compliance");
            var snapshot = Gun.Capture();
            var idle = Fire();
            Gun.Restore(snapshot);
            Advance(18, Vector2.up);
            var run = Fire();
            Assert.That(Vector3.Angle(idle, run), Is.GreaterThan(.1f), "Running shot must deviate.");
            Gun.Restore(snapshot);
            Advance(3, Vector2.up, jump: true);
            Assert.That(_player.Motor.Grounded, Is.False);
            Assert.That(Gun.CurrentSpreadHalfAngle, Is.GreaterThan(2.5f));
            var jump = Fire();
            Assert.That(Vector3.Angle(idle, jump), Is.GreaterThan(Vector3.Angle(idle, run)));
            Gun.Restore(snapshot);
            Assert.That(_player.Combat.TakeDamage(2), Is.True);
            Assert.That(Gun.CurrentSpreadHalfAngle, Is.EqualTo(5f).Within(.001f), "Combined states cap.");
            Assert.That(Vector3.Angle(idle, Fire()), Is.GreaterThan(Vector3.Angle(idle, jump)));
            Advance(240);
            Assert.That(_player.Motor.Grounded, Is.True, "After the jump the witness must actually land.");
            Assert.That(Gun.Capture().DamageBloom, Is.Zero, "A single accepted hit decays on forward player ticks.");
            Assert.That(Gun.CurrentSpreadHalfAngle, Is.LessThan(.02f), $"Settled velocity {_player.Motor.Velocity}.");
            Assert.That(Vector3.Angle(idle, Fire()), Is.LessThan(.02f), "Settled player recovers idle aim.");
            Advance(35, ads:true);
            Assert.That(_player.Combat.TakeDamage(2), Is.True);
            Assert.That(Gun.AimBlend, Is.EqualTo(1f));
            Assert.That(Vector3.Angle(idle, Fire()), Is.LessThan(.02f), "Full ADS is unchanged.");
        }
    }
}
#endif
