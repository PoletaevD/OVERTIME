#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DeadAirR02AssetPlayTests
    {
        [UnityTest]
        public IEnumerator LiveOfficialR02BindsOneAngledReadableCrtAndCassetteAheadOfGrip()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            player.enabled = false;
            player.CameraRig.ReducedMotion = true;
            director.ExecutorTestInvulnerable = true;
            Assert.That(route.DebugTravelCampaign(route.RoomCount - 1, 0), Is.True);
            while (route.Transferring) yield return null;
            DeadAirWalkIn.FromRoomEntry(director, route, player);
            var boss = route.Current.DeadAir;
            Assert.That(boss.Active, Is.True);
            boss.SampleQaClock(0d);
            yield return null;
            var display = player.GetComponentInChildren<DeadAirBeatGunDisplay>(true);
            Assert.That(display, Is.Not.Null, "Production R02 must rebind the actual in-game weapon camera instrument.");
            Assert.That(display.HasScreen, Is.True);
            var model = display.transform;
            var anchors = model.GetComponentsInChildren<Transform>(true);
            Transform Find(string exact) => anchors.Single(t => t.name == exact);
            var screen = Find("BeatScreen");
            var face = Find("ScreenFaceAnchor");
            var normal = Find("ScreenNormalAnchor");
            var grip = Find("GripAnchor");
            var muzzle = Find("Muzzle");
            var lowerMuzzle = Find("Muzzle_Secondary");
            var cassette = Find("MagPivot");
            var camera = screen.GetComponentInParent<Camera>();
            Assert.That(camera, Is.Not.Null);
            Assert.That(camera.name, Is.EqualTo("Weapon Camera"));
            Assert.That(camera.fieldOfView, Is.EqualTo(64f).Within(.1f));
            var captured = screen.GetComponent<MeshRenderer>();
            Assert.That(captured, Is.Not.Null);
            Assert.That(captured.sharedMaterial.shader.name, Is.EqualTo("OVERTIME/BeatGun Meter"));
            Assert.That(captured.sharedMaterial.GetFloat("_ShellPalette"), Is.EqualTo(1f), "Approved R02 amber phosphor.");
            var forward = (muzzle.position - grip.position).normalized;
            Assert.That(Vector3.Dot(cassette.position - grip.position, forward), Is.InRange(.12f, .19f));
            Assert.That(Vector3.Distance(lowerMuzzle.position, muzzle.position), Is.InRange(.020f, .036f));
            Assert.That(Find("Muzzle").GetComponent<Collider>(), Is.Null);
            Assert.That(model.GetComponent<DeadAirPhaseRailPose>().HasCassette, Is.True);
            Assert.That(model.GetComponent<DeadAirPhaseRailPose>().HasCarrier, Is.True);
            Assert.That(screen.gameObject.activeInHierarchy, Is.True);
            var side = Find("ViewmodelLeftAnchor");
            var rearThickness = grip.parent.InverseTransformPoint(side.position) - grip.parent.InverseTransformPoint(grip.position);
            Assert.That(rearThickness.magnitude, Is.EqualTo(.045f).Within(.0007f));
            var edges = new[] { Find("ScreenLeftAnchor"), Find("ScreenRightAnchor"), Find("ScreenTopAnchor"), Find("ScreenBottomAnchor") };
            Assert.That(Vector3.Distance(edges[0].position, edges[1].position), Is.InRange(.046f,.050f));
            Assert.That(Vector3.Distance(edges[2].position, edges[3].position), Is.InRange(.030f,.033f));
            Assert.That(captured.sharedMaterial.HasProperty("_DisplayFocus"), Is.True);
            Assert.That(captured.sharedMaterial.GetFloat("_DisplayFocus"), Is.Zero, "Full amber instrument in hip.");
            AssertCrt(camera, face, normal, "hip");
            AssertHipEdges(camera, edges);

            var look = player.AimRay.direction;
            for (var n = 0; n < 28; n++)
                director.Advance(.015d, new TemporalInput(Vector2.zero, Vector2.zero, false, false, false, default, aimHeld: true));
            yield return null;
            Assert.That(Vector3.Dot(player.AimRay.direction, look), Is.GreaterThan(.999f), "ADS is visual, not a rotated scoring ray.");
            var optic = player.GetComponentInChildren<DeadAirR02Reflex>(true);
            Assert.That(optic, Is.Not.Null);
            Assert.That(optic.OpticRoot != null, Is.True, "ADS is owned by the open single-dot collimator, not the rear instrument.");
            Assert.That(optic.DotVisible, Is.True);
            Assert.That(captured.sharedMaterial.GetFloat("_DisplayFocus"), Is.EqualTo(1f), "Timing belongs to HUD in ADS.");
            var dot = camera.WorldToViewportPoint(optic.DotPosition);
            DeadAirR02ReflexTests.AssertAperture(camera, model, dot);

            var hits = boss.Hits;
            Assert.That(DeadAirPulseQa.HitCore(boss, player, 0d), Is.True);
            Assert.That(boss.Hits, Is.EqualTo(hits + 1));
            boss.SampleQaClock(.31d, reload: true);
            var seated = cassette.localPosition;
            boss.SampleQaClock(.784d);
            yield return null;
            Assert.That(Vector3.Distance(seated, cassette.localPosition), Is.GreaterThan(.12f));
            boss.SampleQaClock(1.31d);
            yield return null;
            Assert.That(Vector3.Distance(seated, cassette.localPosition), Is.LessThan(.0002f));
            for (var n = 0; n < 28; n++) director.Advance(.015d, default);
            yield return null;
            Assert.That(captured.sharedMaterial.GetFloat("_DisplayFocus"), Is.Zero, "Full phosphor restored after ADS and service.");
            AssertCrt(camera, face, normal, "reseated hip");
            AssertHipEdges(camera, edges);
        }

        private static void AssertHipEdges(Camera camera, Transform[] points)
        {
            foreach (var edge in points)
            {
                var uv = camera.WorldToViewportPoint(edge.position);
                Assert.That(uv.x, Is.InRange(.025f,.975f), edge.name);
                Assert.That(uv.y, Is.InRange(.085f,.80f), edge.name);
                Assert.That(uv.z, Is.GreaterThan(.158f), edge.name);
            }
        }

        private static void AssertCrt(Camera camera, Transform face, Transform normal, string pose)
        {
            var lens = camera.WorldToViewportPoint(face.position);
            Assert.That(lens.z, Is.GreaterThan(camera.nearClipPlane * 3f), pose);
            Assert.That(lens.x, Is.InRange(.47f, .91f), pose);
            Assert.That(lens.y, Is.InRange(.16f, .68f), pose);
            var facing = Vector3.Dot((normal.position - face.position).normalized,
                                     (camera.transform.position - face.position).normalized);
            Assert.That(facing, Is.GreaterThan(.29f), pose);
        }
    }
}
#endif

