using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class GravityRampTests
    {
        private const float StepTime = 1f / 120f;
        private const float Radius = .37f;
        private readonly Vector3 _origin = new(137f, 142f, -109f);
        private readonly List<GameObject> _owned = new();
        private GravityMotor _motor;
        private Quaternion _frame;
        private Vector3 Local => Quaternion.Inverse(_frame) * (_motor.transform.position - _origin);

        [SetUp]
        public void SetUp()
        {
            _frame = Quaternion.identity;
            var player = Own("Ramp motor");
            var capsule = player.AddComponent<CapsuleCollider>();
            capsule.radius = Radius;
            capsule.height = 1.7f;
            _motor = player.AddComponent<GravityMotor>();
            typeof(GravityMotor).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_motor, null);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _owned)
            {
                Object.DestroyImmediate(go);
            }

            _owned.Clear();
        }

        [TestCase(12f, 0f, 1f)]
        [TestCase(30f, 90f, 1f)]
        [TestCase(44f, 180f, 1f)]
        [TestCase(36f, 0f, .35f)]
        [TestCase(-30f, 0f, 1f)]
        public void RunsAtAnalogSpeedOnLocalInclineThenStopsWithoutDrifting(float angle, float roll, float input)
        {
            SetSlope(angle, roll);
            var up = _motor.Up;
            Step(Vector2.up * input, 48);
            Assert.That(_motor.Grounded, Is.True);
            Assert.That(_motor.Speed, Is.EqualTo(_motor.MovementSpeed * input).Within(.05f));
            var position = Local;
            Step(Vector2.up * input, 60);
            var delta = Local - position;
            var expected = Quaternion.Euler(-angle, 0f, 0f) * Vector3.forward * (.5f * _motor.MovementSpeed * input);
            Assert.That((delta - expected).magnitude, Is.LessThan(.035f), $"Actual {delta:F3}, expected {expected:F3}");
            Assert.That(_motor.Up, Is.EqualTo(up));
            Assert.That(_motor.Grounded, Is.True);
            Step(Vector2.zero, 30);
            var stopped = Local;
            Step(Vector2.zero, 180);
            Assert.That((Local - stopped).magnitude, Is.LessThan(.002f));
            Assert.That(_motor.Speed, Is.LessThan(.001f));
        }

        [Test]
        public void CanRunFromAssessmentFloorToReviewPlatformAndBackWithoutJumping()
        {
            // Same dimensions and relative offsets as the authored Tactical Assessment shell.
            Box(new Vector3(0f, -.5f, 0f), new Vector3(20f, 1f, 30f));
            Box(new Vector3(0f, .42f, 0f), new Vector3(3.6f, .56f, 7.05f), 12f);
            var platform = Box(new Vector3(.05f, .72f, 6.25f), new Vector3(4.4f, 1.44f, 5.8f));
            Place(new Vector3(0f, .88f, -5f));
            Step(Vector2.up, 155);
            Assert.That(_motor.Surface, Is.SameAs(platform), $"At {Local:F3}");
            Assert.That(Local.z, Is.GreaterThan(5f));
            Assert.That(Local.y, Is.EqualTo(2.31f).Within(.03f));
            Step(Vector2.down, 190);
            Assert.That(Local.z, Is.LessThan(-4f), $"At {Local:F3}");
            Assert.That(Local.y, Is.EqualTo(.87f).Within(.03f));
            Assert.That(_motor.Grounded, Is.True);
        }

        [Test]
        public void DiagonalHeadingAndRewindRoundTripStayOnTheSlope()
        {
            SetSlope(40f);
            var diagonal = new Vector2(1f, 1f).normalized;
            Step(diagonal, 36);
            var snapshot = _motor.Capture();
            var start = Local;
            Step(diagonal, 56);
            var end = Local;
            Assert.That(end.x - start.x, Is.GreaterThan(2f));
            Assert.That(end.z - start.z, Is.EqualTo(end.x - start.x).Within(.02f));
            _motor.Restore(snapshot);
            Physics.SyncTransforms();
            Step(diagonal, 56);
            Assert.That((Local - end).magnitude, Is.LessThan(.005f));
            Assert.That(_motor.Grounded, Is.True);
        }

        [Test]
        public void WalkableRampDoesNotConsumeJumpAsGravityAttachment()
        {
            SetSlope(43f);
            _motor.QueueJump();
            Step(Vector2.up, 1, true);
            Assert.That(_motor.JumpInFlight, Is.True);
            Assert.That(_motor.ManualCandidate, Is.Null);
            Assert.That(_motor.Velocity.y, Is.GreaterThan(8f));
            Step(Vector2.up, 15, true);
            Assert.That(_motor.Magnetic, Is.False);
            Assert.That(_motor.Grounded, Is.False);
        }

        [Test]
        public void SteepFaceIsNotFootingAndCannotBeRunUpFromRest()
        {
            SetSlope(59f);
            Assert.That(_motor.Grounded, Is.False);
            var start = Local;
            Step(Vector2.up, 48);
            Assert.That(_motor.Grounded, Is.False);
            Assert.That(Local.y, Is.LessThan(start.y + .02f));
            Assert.That(_motor.Magnetic, Is.False);
        }

        private void SetSlope(float angle, float roll = 0f)
        {
            _frame = Quaternion.AngleAxis(roll, Vector3.forward);
            var plane = Quaternion.Euler(-angle, 0f, 0f);
            Box(plane * Vector3.down * .5f, new Vector3(32f, 1f, 40f), angle);
            var centerHeight = .85f - Radius + (Radius + CapsuleCollision.Skin) / Mathf.Cos(angle * Mathf.Deg2Rad);
            Place(Vector3.up * centerHeight);
            Step(Vector2.zero, 3);
        }

        private void Place(Vector3 position)
        {
            _motor.ResetAt(_origin + _frame * position, _frame);
            Physics.SyncTransforms();
        }

        private void Step(Vector2 input, int count, bool held = false)
        {
            var heading = _frame * Vector3.forward;
            for (var i = 0; i < count; ++i)
            {
                _motor.Step(input, heading, held, StepTime);
            }
        }

        private GameObject Own(string name)
        {
            var go = new GameObject(name);
            _owned.Add(go);
            return go;
        }

        private BoxCollider Box(Vector3 position, Vector3 size, float angle = 0f)
        {
            var box = Own("Ramp QA").AddComponent<BoxCollider>();
            box.transform.SetPositionAndRotation(_origin + _frame * position, _frame * Quaternion.Euler(-angle, 0f, 0f));
            box.size = size;
            return box;
        }
    }
}
