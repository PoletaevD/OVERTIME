#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class ReloadViewportPlayTests
    {
        private const double Step = TemporalTimeline.TickDuration;
        private static string[] RegisteredArcs => System.Enum.GetNames(typeof(WeaponId));

        [UnityTest]
        public IEnumerator RegisteredArcMovesItsActualDetachableAssemblyBelowTheViewAndReseats(
            [ValueSource(nameof(RegisteredArcs))] string serial)
        {
            var id = (WeaponId)System.Enum.Parse(typeof(WeaponId), serial);
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B");
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = director.ControlledPlayer;
            player.enabled = false;
            director.ExecutorTestInvulnerable = true;
            var gun = route.Weapon;
            var input = new TemporalInput(default, default, false, false, false, default);
            var request = new TemporalInput(default, default, false, false, false, default, reloadPressed: true);
            var view = player.WeaponView;
            var camera = view.GetComponentInParent<Camera>();
            Assert.That(route.DebugLootWeapon(id, WeaponRarity.Common, 0, 17051, true), Is.True, id.ToString());
            yield return null;
            yield return null;
            Assert.That(gun.ActiveDefinition.Id, Is.EqualTo(id), "Check the actual equipped definition.");
            var assembly = view.ReloadDetachable;
            Assert.That(assembly, Is.Not.Null, id + " must expose the actual detachable art.");
            if (id == WeaponId.Compliance)
                Assert.That(assembly.name, Is.EqualTo("PowerCell").Or.EqualTo("Power Cell"),
                    "Use the ARC-01 FBX cell, not a second or synthetic mesh.");
            Assert.That(assembly.GetComponentsInChildren<MeshRenderer>().Length, Is.Positive, id + " visible mesh");
            var original = assembly.localPosition;
            var before = Project(camera, assembly);
            var beforeExtent = VisibleVerticalExtent(before);
            Assert.That(InWidth(before) && beforeExtent > .006f, Is.True,
                id + $" must actually start in frame; viewport {before}");
            var state = gun.Capture();
            if (state.ActiveSlot == 0) state.Primary.Magazine--;
            else state.Secondary.Magazine--;
            gun.Restore(state);

            for (var i = 0; i < 4 && !gun.IsReloading; i++) director.Advance(Step, request);
            Assert.That(gun.IsReloading, Is.True, id + " real manual reload");
            for (var i = 0; i < 600 && gun.ReloadProgress < .50f && gun.IsReloading; i++)
                director.Advance(Step, input);
            Assert.That(gun.IsReloading && gun.ReloadProgress < .56f, Is.True, id + " middle sample");
            yield return null;
            yield return null;
            var exchange = Project(camera, assembly);
            Assert.That(exchange.yMax, Is.LessThan(-.012f), id + " all corners of all actual mesh bounds must be below frame");
            Assert.That(assembly.gameObject.activeInHierarchy, Is.True, id + " animation must not disable mesh nodes");

            for (var i = 0; i < 780 && gun.IsReloading; i++) director.Advance(Step, input);
            Assert.That(gun.IsReloading, Is.False, id + " finishes through the stock clock");
            Assert.That(gun.Magazine, Is.EqualTo(gun.Capacity(gun.ActiveSlot)), id + " stock refill");
            yield return null;
            yield return null;
            var seatError = Vector3.Distance(assembly.localPosition, original);
            Assert.That(seatError, Is.LessThan(.0025f), id + " exact return in rig space");
            var after = Project(camera, assembly);
            Assert.That(InWidth(after) && VisibleVerticalExtent(after) >= Mathf.Max(.006f, beforeExtent * .45f), Is.True,
                id + $" returns to the actually visible area; before {before}, after {after}");
            Assert.That(after.yMax, Is.EqualTo(before.yMax).Within(.024f),
                id + " must return to the same viewport edge, not another plausible visible position");
            TestContext.WriteLine(System.FormattableString.Invariant(
                $"{id},beforeYmax={before.yMax:F6},middleYmax={exchange.yMax:F6},afterYmax={after.yMax:F6},seatError={seatError:F6}"));
        }

        [UnityTest]
        public IEnumerator BeatCassetteClearsTheSameFrustumAndRestoresWithoutExtendingNativeService()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = director.ControlledPlayer;
            player.enabled = false;
            director.ExecutorTestInvulnerable = true;
            Assert.That(route.DebugTravelCampaign(route.RoomCount - 1, 0), Is.True);
            while (route.Transferring) yield return null;
            DeadAirWalkIn.FromRoomEntry(director, route, player);
            var fight = route.Current.DeadAir;
            Assert.That(fight.Active, Is.True);
            DeadAirSettings.Assist = false;
            DeadAirSettings.LatencyMilliseconds = 0;
            Assert.That(fight.SampleQaClock(0d, shoot: true), Is.True);
            yield return null;
            yield return null;
            var view = player.WeaponView;
            var assembly = view.ReloadDetachable;
            var camera = view.GetComponentInParent<Camera>();
            Assert.That(assembly, Is.Not.Null);
            var original = assembly.localPosition;
            Assert.That(Project(camera, assembly).yMax, Is.GreaterThan(.02f));

            const double start = .30d;
            fight.SampleQaClock(start, reload: true);
            Assert.That(fight.Reloading, Is.True);
            fight.SampleQaClock(start + .50d);
            yield return null;
            yield return null;
            Assert.That(Project(camera, assembly).yMax, Is.LessThan(-.012f));
            fight.SampleQaClock(start + 1d);
            Assert.That(fight.Reloading, Is.False, "The cassette transport stays exactly one second.");
            yield return null;
            yield return null;
            Assert.That(Vector3.Distance(assembly.localPosition, original), Is.LessThan(.0025f));
            Assert.That(Project(camera, assembly).yMax, Is.GreaterThan(.02f));
        }

        [Test]
        public void CorrectionCoversAllVisibleCornersAndUndoIsExactWhileRootMoves()
        {
            var cameraObject = new GameObject("Test weapon camera", typeof(Camera));
            var root = new GameObject("Rotated host");
            var child = GameObject.CreatePrimitive(PrimitiveType.Cube);
            child.transform.SetParent(root.transform, false);
            var camera = cameraObject.GetComponent<Camera>();
            try
            {
                camera.fieldOfView = 52f;
                camera.transform.SetPositionAndRotation(new Vector3(15f, 4f, -21f), Quaternion.Euler(12f, -43f, 37f));
                root.transform.SetPositionAndRotation(camera.transform.TransformPoint(new Vector3(.055f, -.06f, .61f)),
                    camera.transform.rotation * Quaternion.Euler(22f, 17f, -12f));
                child.transform.localPosition = new Vector3(.05f, .02f, .12f);
                child.transform.localScale = new Vector3(.25f,.19f,.15f);
                var renderer = child.GetComponent<MeshRenderer>();
                var start = root.transform.localPosition;
                var pose = new ReloadViewportMotion();
                Assert.That(Project(camera, root.transform).yMax, Is.GreaterThan(0f));
                pose.Apply(camera, root.transform, 1f);
                Assert.That(Project(camera, root.transform).yMax, Is.LessThan(-.035f));
                Assert.That(renderer.enabled && root.activeSelf, Is.True);
                pose.Apply(camera, root.transform, 1f);
                Assert.That(Project(camera, root.transform).yMax, Is.InRange(-.09f, -.035f));
                pose.Restore();
                Assert.That(root.transform.localPosition, Is.EqualTo(start));
                Assert.That(Project(camera, root.transform).yMax, Is.GreaterThan(0f));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(cameraObject);
            }
        }

        private static bool InWidth(Rect projected) => projected.xMax > 0f && projected.xMin < 1f;
        private static float VisibleVerticalExtent(Rect projected) =>
            Mathf.Min(1f, projected.yMax) - Mathf.Max(0f, projected.yMin);

        // Independent acceptance uses the actual Unity camera projection on every
        // live renderer's world-space corners. It does not call production's fit.
        private static Rect Project(Camera camera, Transform part)
        {
            var lo = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var hi = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            var meshes = part.GetComponentsInChildren<MeshRenderer>();
            foreach (var renderer in meshes)
            {
                if (!renderer.enabled || renderer.forceRenderingOff) continue;
                var bounds = renderer.localBounds;
                for (var j = 0; j < 8; j++)
                {
                    var sign = new Vector3((j & 1) == 0 ? -1f : 1f, (j & 2) == 0 ? -1f : 1f, (j & 4) == 0 ? -1f : 1f);
                    var projected = camera.WorldToViewportPoint(renderer.localToWorldMatrix.MultiplyPoint3x4(
                        bounds.center + Vector3.Scale(sign, bounds.extents)));
                    if (projected.z <= camera.nearClipPlane) continue;
                    lo = Vector2.Min(lo, projected);
                    hi = Vector2.Max(hi, projected);
                }
            }
            Assert.That(float.IsFinite(hi.y), Is.True, "The real assembly must have at least one enabled, in-depth mesh.");
            return Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        }
    }
}
#endif

