#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class CrossfirePilotPlayTests
    {
        private TemporalDirector _director;
        private SectorRoute _route;
        private PlaygroundPlayer _player;
        private Transform _room;

        [UnitySetUp]
        public IEnumerator Enter()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = _director.ControlledPlayer;
            _player.enabled = false;
            _director.ExecutorTestInvulnerable = true; // Traversal mechanics only, not a balance/clear claim.
            Assert.That(_route.DebugTravelCrossfire(), Is.True);
            var end = Time.realtimeSinceStartupAsDouble + 12d;
            while (_route.Transferring && Time.realtimeSinceStartupAsDouble < end)
            {
                _director.Advance(.05d, default);
                yield return null;
            }
            Assert.That(_route.Transferring, Is.False);
            _room = _route.ActiveRoom.transform;
        }

        [Test]
        public void DebugCutUsesRealAtriumAndThreeLiveActorsWithoutReplacingTheRunPlan()
        {
            var template = _route.DebugLibrary.Single(room => room.Id == "atrium");
            var pilot = _route.CurrentNode;
            Assert.That(pilot.Title, Is.EqualTo("Dispatch / Split Angle"));
            Assert.That(pilot.Room, Is.Not.SameAs(template));
            Assert.That(template.Variants[0].Markers.Length, Is.GreaterThan(3));
            Assert.That(pilot.Room.Prefab, Is.SameAs(template.Prefab));
            Assert.That(_route.Plan.At(_route.RoomIndex).Contains(pilot), Is.False);
            Assert.That(_route.Current.Enemies.Select(enemy => enemy.Kind),
                Is.EqualTo(new[] { SecurityEnemyKind.Guard, SecurityEnemyKind.Guard, SecurityEnemyKind.Auditor }));
            Assert.That(_route.Current.Enemies.All(enemy => enemy.Health.Alive), Is.True);
            var positions = _route.Current.Enemies.Select(enemy => Local(enemy.transform.position)).ToArray();
            Assert.That(positions[0].x, Is.LessThan(-3f));
            Assert.That(positions[1].x, Is.GreaterThan(3f));
            Assert.That(positions[2].y, Is.GreaterThan(Mathf.Max(positions[0].y, positions[1].y) + 2f));
        }

        [Test]
        public void ActualLoadWallCeilingAndGalleryAreSeparateSolidPlanes()
        {
            var gallery = Probe(new Vector3(-8.8f, 4.65f, 11.6f), -_room.up, 2.2f);
            var wall = Probe(new Vector3(10.75f, 2.2f, 4.2f), _room.right, 1.6f);
            var ceiling = Probe(new Vector3(0f, 9.2f, 11.6f), _room.up, 1.7f);
            Assert.That(Local(gallery.point).y, Is.EqualTo(3.06f).Within(.08f));
            Assert.That(Local(wall.point).x, Is.EqualTo(12f).Within(.08f));
            Assert.That(Local(ceiling.point).y, Is.EqualTo(10.5f).Within(.08f));
            Assert.That(Vector3.Dot(gallery.normal, _room.up), Is.GreaterThan(.96f));
            Assert.That(Vector3.Dot(wall.normal, -_room.right), Is.GreaterThan(.96f));
            Assert.That(Vector3.Dot(ceiling.normal, -_room.up), Is.GreaterThan(.96f));
        }

        [Test]
        public void RealDropFromWestGalleryRecallsThePlayerWithoutRollingBackTheWorld()
        {
            const float shelf = 3.06f;
            // Stage only the beginning of this single physical action on the authored gallery.
            // Movement off the edge, falling, and the Recall are all real Director inputs.
            _player.PlaceAt(World(-8.85f, shelf + .89f, 11.6f), Quaternion.LookRotation(_room.right, _room.up));
            Physics.SyncTransforms();
            _director.SealHistory();
            for (var i = 0; i < 24; i++) Step();
            Assert.That(_player.Motor.Grounded, Is.True);
            var start = Local(_player.transform.position);
            Assert.That(start.y, Is.GreaterThan(3.65f));
            for (var i = 0; i < 100 && Local(_player.transform.position).y > 2.35f; i++)
                Step(Vector2.up);
            var drop = Local(_player.transform.position);
            Assert.That(drop.x, Is.GreaterThan(-7.20f));
            Assert.That(drop.y, Is.LessThan(2.40f));

            var oldPlayerTick = _director.PlayerTimeline.Cursor;
            var oldWorldTick = _director.WorldTimeline.Cursor;
            var oldCharge = _director.Energy.Current;
            var recall = new TemporalSelection();
            recall.Press(TemporalMode.Recall);
            for (var i = 0; i < 70 && Local(_player.transform.position).x > -8.45f; i++)
                Step(default, recall);

            Assert.That(_director.Mode, Is.EqualTo(TemporalMode.Recall));
            Assert.That(_director.PlayerTimeline.Cursor, Is.LessThan(oldPlayerTick));
            Assert.That(_director.WorldTimeline.Cursor, Is.GreaterThan(oldWorldTick));
            Assert.That(_director.Energy.Current, Is.LessThan(oldCharge));
            var returned = Local(_player.transform.position);
            Assert.That(returned.x, Is.LessThanOrEqualTo(-8.43f));
            Assert.That(returned.y, Is.GreaterThan(3.70f));
            Step();
            Assert.That(_director.Mode, Is.EqualTo(TemporalMode.Normal));
        }

        [Test]
        public void NormalHoldTakenNearEastWallCanReachAndRunAcrossActualCeiling()
        {
            // Begin near the lower wall, not on it. Use ordinary look/move/jump triggers only.
            _player.PlaceAt(World(10.80f, .89f, 4.20f), Quaternion.LookRotation(_room.right, _room.up));
            Physics.SyncTransforms();
            _director.SealHistory();
            for (var i = 0; i < 12; i++) Step();
            bool wallSeen = false;
            for (var i = 0; i < 90; i++)
            {
                _director.Advance(TemporalTimeline.TickDuration,
                    new TemporalInput(Vector2.up, default, i == 0, true, false, default(TemporalSelection)));
                wallSeen = _player.Motor.Magnetic && Vector3.Dot(_player.Motor.Up, -_room.right) > .94f;
                if (wallSeen) break;
            }
            Assert.That(wallSeen, Is.True, "Use the physical east load wall, not direct attachment.");
            Step();
            var reachedCeiling = false;
            for (var tick = 0; tick < 420; tick++)
            {
                Step(MoveOnSurface(_room.up));
                reachedCeiling = Vector3.Dot(_player.Motor.Up, -_room.up) > .96f;
                if (reachedCeiling) break;
            }
            Assert.That(reachedCeiling, Is.True, "The wall-to-ceiling seam must support magnetic cornering.");
            for (var i = 0; i < 20; i++) Step();
            var start = Local(_player.transform.position);
            Assert.That(start.y, Is.GreaterThan(9.25f));
            for (var i = 0; i < 105; i++) Step(MoveOnSurface(-_room.right));
            var final = Local(_player.transform.position);
            Assert.That(start.x - final.x, Is.GreaterThan(3f), "Cross the roof inward, not just turn orientation in place.");
            Assert.That(final.y, Is.GreaterThan(9.25f));
            Assert.That(Vector3.Dot(_player.Motor.Up, -_room.up), Is.GreaterThan(.96f));
        }

        private Vector2 MoveOnSurface(Vector3 direction)
        {
            var up = _player.Motor.Up;
            var forward = Vector3.ProjectOnPlane(_player.CameraRig.Heading, up).normalized;
            var tangent = Vector3.ProjectOnPlane(direction, up).normalized;
            return new Vector2(Vector3.Dot(tangent, Vector3.Cross(up, forward)), Vector3.Dot(tangent, forward));
        }

        private RaycastHit Probe(Vector3 origin, Vector3 direction, float distance)
        {
            Assert.That(Physics.Raycast(World(origin.x, origin.y, origin.z), direction, out var hit, distance,
                1, QueryTriggerInteraction.Ignore), Is.True);
            return hit;
        }

        private Vector3 Local(Vector3 world) => _room.InverseTransformPoint(world);
        private Vector3 World(float x, float y, float z) => _room.TransformPoint(x, y, z);

        private void Step(Vector2 movement = default, TemporalSelection selection = default) =>
            _director.Advance(TemporalTimeline.TickDuration, new TemporalInput(movement, default, false, false, false, selection));
    }
}
#endif
