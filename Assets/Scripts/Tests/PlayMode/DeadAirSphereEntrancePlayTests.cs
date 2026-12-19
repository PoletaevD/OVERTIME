#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    internal static class DeadAirWalkIn
    {
        internal static void FromRoomEntry(TemporalDirector director, SectorRoute route, PlaygroundPlayer player)
        {
            var fight = route.Current.DeadAir;
            Assert.That(fight, Is.Not.Null);
            Assert.That(fight.Active, Is.False, "Loading any normal/debug entry must not skip the threshold.");
            var initial = player.transform.position;
            var target = fight.Entry + route.ActiveRoom.transform.forward * .9f;
            var radius = fight.FlightBounds.extents.x;
            var previous = initial;
            var farthestFrame = 0f;
            for (var tick = 0; tick < 650 && !fight.Active; tick++)
            {
                var up = player.Motor.Up;
                var forward = GravityFrame.Tangent(player.CameraRig.Heading, up);
                var along = GravityFrame.Tangent(target - player.transform.position, up);
                var move = new Vector2(Vector3.Dot(Vector3.Cross(up, forward), along), Vector3.Dot(forward, along));
                director.Advance(TemporalTimeline.TickDuration, new TemporalInput(move, default, false, false, false, default));
                var current = player.transform.position;
                farthestFrame = Mathf.Max(farthestFrame, Vector3.Distance(previous, current));
                previous = current;
            }

            Assert.That(fight.Active, Is.True, $"Continuous walk stuck at {route.ActiveRoom.transform.InverseTransformPoint(player.transform.position)}.");
            Assert.That(farthestFrame, Is.LessThan(.14f), "Reject a one-frame position change larger than motor travel and skin.");
            Assert.That(Vector3.Distance(initial, previous), Is.GreaterThan(17f));
            Assert.That(radius, Is.EqualTo(19f));
            Assert.That(fight.EntryCorrection, Is.LessThan(.0045f), "No teleport or snap across the seam.");
            Assert.That(fight.EntryVelocityBefore.magnitude, Is.GreaterThan(5f));
            Assert.That(Vector3.Dot(fight.EntryVelocityAfter, fight.EntryVelocityBefore.normalized), Is.GreaterThan(5f));
            Assert.That(Vector3.Dot(fight.EntryAimBefore, fight.EntryAimAfter), Is.GreaterThan(.999f));
            Assert.That(player.Motor.SurfaceLock?.BodyRadius, Is.EqualTo(18.128f).Within(.002f));
        }
    }

    public sealed class DeadAirSphereEntrancePlayTests
    {
        [UnityTest]
        public IEnumerator SignalSleeveRemainsOutsideTheCommitAndMountedToTheExistingLift()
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

            var room = route.ActiveRoom.transform;
            var approach = room.Find("Approach collision and footing");
            var authoredLift = room.Find("MERIDIAN Transfer Airlock");
            var sleeve = AssertCladding(approach.Find("Signal sleeve skin"));
            var lining = AssertCladding(authoredLift.Find("Transfer lining"));
            Assert.That(sleeve.sharedMaterial, Is.SameAs(lining.sharedMaterial));
            var ductBounds = sleeve.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.That(ductBounds.min.z, Is.GreaterThan(0f));
            Assert.That(ductBounds.max.z, Is.LessThan(13.7f), "Coating never reaches the open reveal or hatch.");
            var liftBounds = lining.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.That(liftBounds.min.z, Is.GreaterThan(.96f), "The sliding panel clears the lining.");
            Assert.That(liftBounds.max.z, Is.LessThan(4.85f), "Keep the original return sign readable.");
            Assert.That(approach.Find("Recessed narrow ceiling wayfinder"), Is.Null);
            var solids = 0;
            foreach (var collider in approach.GetComponentsInChildren<Collider>())
                if (collider.enabled) solids++;
            Assert.That(solids, Is.EqualTo(8), "Render dressing must not change any approach solids.");
            DeadAirWalkIn.FromRoomEntry(director, route, player);
        }

        private static MeshRenderer AssertCladding(Transform skin)
        {
            Assert.That(skin, Is.Not.Null);
            Assert.That(skin.GetComponentsInChildren<Collider>(true), Is.Empty);
            var batch = skin.GetComponent<MeshRenderer>();
            Assert.That(batch.sharedMaterials, Has.Length.EqualTo(1));
            Assert.That(batch.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
            Assert.That(skin.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0), Is.LessThan(10000u));
            return batch;
        }

        [UnityTest]
        public IEnumerator LiveAtriumArrivalWalksThroughThePhysicalApproachThenTravelsAroundTheThirtyEightMetreShell()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            player.enabled = false;
            director.ExecutorTestInvulnerable = true;
            Assert.That(route.DebugTravelCampaign(route.RoomCount - 1, 0), Is.True);
            while (route.Transferring) yield return null;
            DeadAirWalkIn.FromRoomEntry(director, route, player);

            var fight = route.Current.DeadAir;
            fight.SampleQaClock(0d);
            var room = route.ActiveRoom.transform;
            var backOfSphere = fight.FlightBounds.extents.z + DeadAirIngress.CenterZ;
            Assert.That(room.InverseTransformPoint(route.Current.Gate.transform.position).z, Is.GreaterThan(backOfSphere + 3f));
            var transfer = room.Find("MERIDIAN Transfer Airlock");
            Assert.That(transfer, Is.Not.Null);
            Assert.That(route.Current.Gate.transform.IsChildOf(transfer), Is.True);
            Assert.That(route.Current.ExitZone.transform.IsChildOf(transfer), Is.True);
            const string authoredTitle = "VERTICAL TRANSFER  /  MERIDIAN";
            var titleCount = 0;
            foreach (Transform child in room)
            {
                if (child.name != authoredTitle) continue;
                titleCount++;
                Assert.That(child.GetComponent<TMPro.TMP_Text>()?.text, Is.EqualTo(authoredTitle));
                Assert.That(room.InverseTransformPoint(child.position).z, Is.GreaterThan(backOfSphere + 2f));
            }
            Assert.That(titleCount, Is.EqualTo(1), "Retain the authored sign, relocated outside the sphere.");
            var forward = room.forward;
            var projection = new Vector3(Mathf.Abs(forward.x), Mathf.Abs(forward.y), Mathf.Abs(forward.z));
            foreach (var oldPart in transfer.GetComponentsInChildren<MeshRenderer>())
            {
                var bounds = oldPart.bounds;
                if (bounds.size.sqrMagnitude < .0001f) continue;
                Assert.That(room.InverseTransformPoint(bounds.center).z - Vector3.Dot(bounds.extents, projection),
                    Is.GreaterThan(backOfSphere + .6f), $"Old Atrium module protrudes: {oldPart.name}");
            }
            Assert.That(room.InverseTransformPoint(route.Current.ExitZone.bounds.center).z, Is.GreaterThan(backOfSphere + 3f));
            for (var i = 0; i < 32; ++i)
                director.Advance(TemporalTimeline.TickDuration, default); // normal acceleration decay from the entry
            var gaze = player.AimRay.direction;
            var frameUp = player.AimUp;
            var point = player.transform.position;
            for (var i = 0; i < 240; ++i)
            {
                director.Advance(TemporalTimeline.TickDuration, default);
                Assert.That(Vector3.Dot(player.AimRay.direction, gaze), Is.GreaterThan(.99994f));
                Assert.That(Vector3.Dot(player.AimUp, frameUp), Is.GreaterThan(.99994f));
            }
            Assert.That(Vector3.Distance(player.transform.position, point), Is.LessThan(.019f));
            var yawInput = new TemporalInput(default, new Vector2(24f, 0f), false, false, false, default);
            director.Advance(TemporalTimeline.TickDuration, yawInput);
            Assert.That(Vector3.Angle(player.AimRay.direction, gaze), Is.InRange(.8f, 4f));
            Assert.That(Vector3.Dot(player.AimUp, frameUp), Is.GreaterThan(.99999f));
            var bossBefore = fight.Target;
            fight.SampleQaClock(2.2d);
            Assert.That(Vector3.Distance(fight.Target, bossBefore), Is.GreaterThan(2f));
            for (var i = 0; i < 690; i++)
            {
                director.Advance(TemporalTimeline.TickDuration,
                    new TemporalInput(Vector2.up, default, false, false, false, default));
                if (i >= 25 && i % 25 == 0)
                    Assert.That(Vector3.Distance(player.transform.position, fight.Center), Is.EqualTo(18.128f).Within(.012f));
            }
            Assert.That(Vector3.Dot(player.Motor.Up, Vector3.up), Is.LessThan(-.88f));
            Assert.That(player.Motor.JumpInFlight, Is.False);
            var lease = player.Motor.SurfaceLock;
            Assert.That(lease.Active, Is.True);

            var launchUp = player.Motor.Up;
            var launchPosition = player.transform.position;
            director.Advance(TemporalTimeline.TickDuration, new TemporalInput(Vector2.up, default, true, true, false, default));
            Assert.That(player.Motor.JumpInFlight && !player.Motor.Grounded, Is.True);
            Assert.That(Vector3.Dot(player.transform.position - launchPosition, launchUp), Is.GreaterThan(.02f));
            var lift = 0f;
            for (var i = 0; i < 145; ++i)
            {
                director.Advance(TemporalTimeline.TickDuration, new TemporalInput(Vector2.up, default, false, true, false, default));
                var inward = fight.Center - player.transform.position;
                lift = Mathf.Max(lift, lease.BodyRadius - inward.magnitude);
                Assert.That(player.Motor.SurfaceLock, Is.SameAs(lease));
                Assert.That(player.Motor.EncounterAttachmentLocked, Is.True);
                Assert.That(inward.magnitude, Is.LessThanOrEqualTo(lease.BodyRadius + .012f));
                Assert.That(Vector3.Dot(inward.normalized, player.Motor.Up), Is.GreaterThan(.9999f));
            }

            Assert.That(lift, Is.InRange(.35f, 1.65f));
            Assert.That(player.Motor.Grounded && !player.Motor.JumpInFlight, Is.True);
            Assert.That(player.Motor.Surface, Is.SameAs(lease.Hull));
        }
    }
}
#endif
