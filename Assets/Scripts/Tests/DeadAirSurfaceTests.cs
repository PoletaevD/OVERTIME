using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirSurfaceTests
    {
        private const float Step = 1f / 120f;
        private const float Height = 1.7f;
        private const float Radius = 9.5f;
        private const float Offset = Height * .5f + CapsuleCollision.Skin;
        private static readonly Vector3 Center = new(137f, 142f, -109f);
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private PlaygroundPlayer _player;
        private GravityMotor _motor;
        private GravityCamera _camera;
        private DeadAirSurfaceLock _lock;

        [SetUp]
        public void SetUp()
        {
            var obj = new GameObject("Radial player");
            var capsule = obj.AddComponent<CapsuleCollider>();
            capsule.height = Height;
            capsule.radius = .37f;
            _motor = obj.AddComponent<GravityMotor>();
            typeof(GravityMotor).GetMethod("Awake", Private).Invoke(_motor, null);
            _camera = obj.AddComponent<GravityCamera>();
            typeof(GravityCamera).GetField("_motor", Private).SetValue(_camera, _motor);
            _player = obj.AddComponent<PlaygroundPlayer>();
            typeof(PlaygroundPlayer).GetField("_motor", Private).SetValue(_player, _motor);
            typeof(PlaygroundPlayer).GetField("_cameraRig", Private).SetValue(_player, _camera);
            Spawn(Radius);
        }

        [TearDown]
        public void TearDown()
        {
            _lock?.Dispose();
            if (_player != null) Object.DestroyImmediate(_player.gameObject);
        }

        private void Spawn(float radius)
        {
            _player.PlaceAt(Center + Vector3.down * (radius - Offset), Quaternion.identity);
            Physics.SyncTransforms();
        }

        private void Enter(float radius = Radius)
        {
            _lock = DeadAirSurfaceLock.Enter(_player, Center, radius);
            Physics.SyncTransforms();
        }

        private void Move(int count, Vector2 direction, bool jump = false)
        {
            for (var i = 0; i < count; ++i)
                _player.Simulate(direction, Vector2.zero, jump && i == 0, jump, Step);
        }

        [TestCase(9.5f, 0f, 1f)]
        [TestCase(9.5f, -1f, 0f)]
        [TestCase(19f, .8f, -.6f)]
        public void TwoLapsCrossBothPolesWithContinuousAimAndNoImpactSpam(float radius, float x, float y)
        {
            Spawn(radius);
            var position = _player.transform.position;
            var impacts = 0;
            _motor.GravityChanged += _ => ++impacts;
            _motor.SurfaceChanged += () => ++impacts;
            _motor.Jumped += () => ++impacts;
            Enter(radius);
            Assert.That((_player.transform.position - position).magnitude, Is.LessThan(.0001f));
            _camera.Look(new Vector2(0f, 2000f));
            var previous = _camera.Heading;
            var axis = Vector3.Cross(new Vector3(x, 0f, y), Vector3.up);
            var degrees = 0f;
            var direction = new Vector2(x, y);
            var ticks = Mathf.CeilToInt(4.05f * Mathf.PI * _lock.BodyRadius / _motor.MovementSpeed / Step) + 32;
            for (var i = 0; i < ticks; ++i)
            {
                _player.Simulate(direction, Vector2.zero, false, false, Step);
                degrees += _motor.Speed * Step * Mathf.Rad2Deg / _lock.BodyRadius;
                if (Vector3.Dot(previous, _camera.Heading) < .9998f) Assert.Fail($"Heading flipped at tick {i}");
                previous = _camera.Heading;
                if (i % 11 != 0) continue;
                var expected = Quaternion.AngleAxis(degrees, axis);
                var inward = Center - _player.transform.position;
                Assert.That(inward.magnitude, Is.EqualTo(radius - Offset).Within(.0001f));
                Assert.That(Vector3.Dot(_motor.Up, expected * Vector3.up), Is.GreaterThan(.99999f));
                Assert.That(Vector3.Dot(_camera.Heading, expected * Vector3.forward), Is.GreaterThan(.99999f));
                Assert.That(Vector3.Dot(_player.AimRay.direction, inward.normalized), Is.GreaterThan(.99999f));
                Assert.That(Vector3.Dot(_motor.Velocity, _motor.Up), Is.EqualTo(0f).Within(.0001f));
                Assert.That(_motor.Grounded && _motor.Magnetic && !_motor.Transitioning && !_motor.JumpInFlight, Is.True);
                Assert.That(_camera.GravityTransition, Is.False);
            }

            Assert.That(degrees, Is.GreaterThan(720f));
            Assert.That(impacts, Is.Zero);
        }

        [TestCase(0, 9.5f)]
        [TestCase(178, 9.5f)]
        [TestCase(358, 9.5f)]
        [TestCase(0, 3f)]
        public void RadialJumpKeepsLeaseAndLandsOnSameHull(int pretravelSteps, float radius)
        {
            Spawn(radius);
            Enter(radius);
            Move(pretravelSteps, Vector2.up);
            var startUp = _motor.Up;
            if (pretravelSteps == 178) Assert.That(Mathf.Abs(Vector3.Dot(startUp, Vector3.up)), Is.LessThan(.15f));
            if (pretravelSteps == 358) Assert.That(Vector3.Dot(startUp, Vector3.up), Is.LessThan(-.9f));

            var jumps = 0;
            var landings = 0;
            _motor.Jumped += () => ++jumps;
            _motor.Landed += _ => ++landings;
            _motor.SetEncounterAttachmentLock(false); // Normal per-tick director update.
            Assert.That(_motor.EncounterAttachmentLocked, Is.True);
            Assert.That(_motor.DropFromMagneticSurface(_camera.Heading), Is.False);
            Assert.That(_motor.TryStartShove(_motor.Up, 3f, null), Is.False);
            _motor.AddImpulse(_motor.Up * 52f);
            Assert.That(Vector3.Dot(_motor.Velocity, _motor.Up), Is.EqualTo(0f).Within(.0001f));

            var paused = _player.transform.position;
            _motor.QueueJump();
            _motor.Step(Vector2.right, _camera.Heading, true, 0f);
            Assert.That(_player.transform.position, Is.EqualTo(paused));
            Assert.That(jumps, Is.Zero);

            _player.Simulate(Vector2.right, Vector2.zero, false, true, Step);
            Assert.That(_motor.JumpInFlight, Is.True);
            Assert.That(_motor.Grounded, Is.False);
            Assert.That(_motor.Surface, Is.Null);
            Assert.That(Vector3.Dot(_motor.Velocity, _motor.Up), Is.GreaterThan(0f));
            Assert.That(Vector3.Dot(_player.transform.position - paused, startUp), Is.GreaterThan(0f));
            Assert.That(_motor.DropFromMagneticSurface(_camera.Heading), Is.False);

            var maxLift = 0f;
            for (var i = 0; i < 145; ++i)
            {
                // Hold is not an auto-repeat or detach gesture, even across a landing.
                _player.Simulate(Vector2.right, Vector2.zero, false, true, Step);
                var inward = Center - _player.transform.position;
                maxLift = Mathf.Max(maxLift, _lock.BodyRadius - inward.magnitude);
                Assert.That(_motor.SurfaceLock, Is.SameAs(_lock));
                Assert.That(_motor.EncounterAttachmentLocked, Is.True);
                Assert.That(inward.magnitude, Is.InRange(_lock.BodyRadius * .5f - .0001f, _lock.BodyRadius + .0001f));
                Assert.That(Vector3.Dot(inward.normalized, _motor.Up), Is.GreaterThan(.99999f));
            }

            Assert.That(maxLift, Is.InRange(.25f, 1.45f));
            Assert.That(jumps, Is.EqualTo(1));
            Assert.That(landings, Is.EqualTo(1));
            Assert.That(_motor.Magnetic && _motor.Grounded && !_motor.JumpInFlight, Is.True);
            Assert.That(_motor.Surface, Is.SameAs(_lock.Hull));
        }

        [Test]
        public void RewindResumesRadialJumpWithoutReplayingTakeoff()
        {
            Enter();
            var jumps = 0;
            _motor.Jumped += () => ++jumps;
            Move(23, Vector2.up, true);
            Assert.That(_motor.JumpInFlight, Is.True);
            var airborne = _player.Capture();
            Move(15, Vector2.right);
            var position = _player.transform.position;
            var velocity = _motor.Velocity;
            var aim = _player.AimRay.direction;
            Move(110, Vector2.right);
            Assert.That(_motor.Grounded, Is.True);

            _player.Restore(airborne);
            Assert.That(_motor.JumpInFlight, Is.True);
            Move(15, Vector2.right);
            Assert.That(Vector3.Distance(position, _player.transform.position), Is.LessThan(.0002f));
            Assert.That(Vector3.Distance(velocity, _motor.Velocity), Is.LessThan(.0002f));
            Assert.That(Vector3.Dot(aim, _player.AimRay.direction), Is.GreaterThan(.99999f));
            Assert.That(jumps, Is.EqualTo(1));
        }

        [Test]
        public void RewindCarriesBasisButNeverReplaysTheEntryExitOrAnotherLease()
        {
            _camera.Look(new Vector2(180f, 120f));
            var before = _player.Capture();
            var initial = _player.AimRay.direction;
            Enter();
            Move(218, Vector2.right);
            var inside = _player.Capture();
            var mid = _player.transform.position;
            _player.Restore(before);
            Assert.That(_player.transform.position, Is.EqualTo(mid));
            _player.Preview(before, .5f);
            Assert.That(typeof(GravityCamera).GetField("_hasPreview", Private).GetValue(_camera), Is.False);
            Move(82, Vector2.down);
            var end = _player.transform.position;
            var aim = _player.AimRay.direction;
            _player.Restore(inside);
            Move(82, Vector2.down);
            Assert.That((_player.transform.position - end).magnitude, Is.LessThan(.0002f));
            Assert.That(Vector3.Dot(_player.AimRay.direction, aim), Is.GreaterThan(.99999f));

            var old = _lock;
            old.Dispose();
            Assert.That(_motor.SurfaceLock, Is.Null);
            _player.Restore(inside);
            Assert.That(_player.transform.position, Is.EqualTo(before.Motor.Position));
            Assert.That(Vector3.Dot(_player.AimRay.direction, initial), Is.GreaterThan(.99999f));
            Enter();
            _player.Restore(inside);
            old.End(Vector3.zero, Quaternion.identity);
            Assert.That(_player.transform.position, Is.EqualTo(before.Motor.Position));
            Assert.That(_lock.Active, Is.True);
        }

        [Test]
        public void VictoryReturnsToFlatExitAndOrdinaryJumpAndPitchLimits()
        {
            Enter();
            Move(280, Vector2.up);
            var exit = new GameObject("Flat exit");
            var floor = new GameObject("Exit deck");
            try
            {
                exit.transform.position = Center + Vector3.forward * 20f;
                exit.transform.rotation = Quaternion.AngleAxis(47f, Vector3.up);
                floor.transform.position = exit.transform.position - Vector3.up * (Offset + .5f);
                floor.AddComponent<BoxCollider>().size = new Vector3(8f, 1f, 8f);
                _lock.End(exit.transform);
                _lock.Dispose();
                Physics.SyncTransforms();
                Assert.That(_lock.Active, Is.False);
                Assert.That(_lock.Hull == null || !_lock.Hull.enabled, Is.True);
                Assert.That(_motor.Magnetic || _motor.EncounterAttachmentLocked, Is.False);
                Assert.That(_player.transform.position, Is.EqualTo(exit.transform.position));
                Assert.That(Vector3.Dot(_camera.Heading, exit.transform.forward), Is.GreaterThan(.99999f));
                _camera.Look(new Vector2(0f, 2000f));
                Assert.That(_camera.Pitch, Is.EqualTo(-88f));
                Move(5, Vector2.zero);
                Assert.That(_motor.Grounded, Is.True);
                Move(1, Vector2.zero, true);
                Assert.That(_motor.JumpInFlight, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(floor);
                Object.DestroyImmediate(exit);
            }
        }

        [Test]
        public void HardResetTearsDownLeaseEvenIfTheOldEncounterDisposesLate()
        {
            Enter();
            Assert.Throws<System.InvalidOperationException>(() => DeadAirSurfaceLock.Enter(_player, Center, Radius));
            var target = Center + Vector3.forward * 30f;
            _player.PlaceAt(target, Quaternion.identity);
            _lock.Dispose();
            Assert.That(_player.transform.position, Is.EqualTo(target));
            Assert.That(_motor.SurfaceLock, Is.Null);
            Assert.That(_lock.Hull == null || !_lock.Hull.enabled, Is.True);
        }

        [Test]
        public void HullHasNoSeamsAndFacesIncomingRaysFromInside()
        {
            Enter();
            var hull = _lock.Hull;
            var mesh = hull.sharedMesh;
            var vertices = mesh.vertices;
            var indices = mesh.triangles;
            var edges = new Dictionary<(int, int), int>();
            var clearance = float.PositiveInfinity;
            for (var i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                var normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).normalized;
                clearance = Mathf.Min(clearance, -Vector3.Dot(vertices[a], normal));
                Edge(a, b);
                Edge(b, c);
                Edge(c, a);
            }

            Assert.That(clearance, Is.GreaterThan(Radius - CapsuleCollision.Skin));
            foreach (var edge in edges) if (edge.Value != 2) Assert.Fail($"Open hull edge {edge.Key}");
            for (var i = 0; i < 72; ++i)
            {
                var direction = Quaternion.Euler(i * 5.31f, i * 31.7f, 0f) * Vector3.forward;
                Assert.That(hull.Raycast(new Ray(Center, direction), out var hit, Radius + .2f), Is.True);
                Assert.That(hit.distance, Is.EqualTo(Radius).Within(CapsuleCollision.Skin));
                Assert.That(Vector3.Dot(hit.normal, direction), Is.LessThan(-.99f));
            }

            void Edge(int a, int b)
            {
                var pair = a < b ? (a, b) : (b, a);
                edges.TryGetValue(pair, out var count);
                edges[pair] = count + 1;
            }
        }
    }
}
