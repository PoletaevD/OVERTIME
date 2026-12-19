using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class GravityIntentTests
    {
        private const float Dt = 1f / 120f;
        private readonly Vector3 _origin = new(100f, 150f, 100f);
        private readonly List<GameObject> _owned = new();
        private GravityMotor _motor;

        [SetUp]
        public void Setup()
        {
            Box(new Vector3(0f, -.5f, 0f), new Vector3(24f, 1f, 24f));
            var player = Owned();
            var capsule = player.AddComponent<CapsuleCollider>();
            capsule.radius = .37f;
            capsule.height = 1.7f;
            _motor = player.AddComponent<GravityMotor>();
            typeof(GravityMotor).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_motor, null);
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var go in _owned) Object.DestroyImmediate(go);
            _owned.Clear();
        }

        [Test]
        public void BaselineMetrics()
        {
            var approach = ObserveStrafeIntent();
            TestContext.WriteLine($"STRIDE headingSelected={approach} strafeInput=(1,0)");
            foreach (var go in _owned) if (go.TryGetComponent<BoxCollider>(out var block)) block.enabled = false;
            TestContext.WriteLine($"STRIDE reverseSpeedAfter100ms={AirReverse():F3} initialSpeed=9.0");
            var seam = ObserveSeam();
            TestContext.WriteLine($"STRIDE seamProgressTick14={seam.Progress:F3} crossed={seam.Crossed} attachTick={seam.AttachmentTick}");
        }

        [Test]
        public void StrafingDoesNotStealDeliberateAttachment()
        {
            Assert.That(ObserveStrafeIntent(), Is.True);
        }

        [Test]
        public void CoplanarPanelSeamDoesNotResetHoldOrShortenThreshold()
        {
            var seam = ObserveSeam();
            Assert.That(seam.Crossed, Is.True);
            Assert.That(seam.Progress, Is.EqualTo(14f * Dt / .12f).Within(.003f));
            Assert.That(seam.AttachmentTick, Is.EqualTo(15));
        }

        private (bool Crossed, float Progress, int AttachmentTick) ObserveSeam()
        {
            Box(new Vector3(-2f, 2f, 4.5f), new Vector3(4f, 4f, 1f));
            Box(new Vector3(2f, 2f, 4.5f), new Vector3(4f, 4f, 1f));
            Place(new Vector3(-.15f, .88f, 2.85f));
            _motor.AddImpulse(Vector3.right * 6f);
            _motor.QueueJump();
            var progress = 0f;
            var crossed = false;
            for (var tick = 1; tick <= 32; tick++)
            {
                _motor.Step(Vector2.up, Vector3.forward, true, Dt);
                if (tick == 14)
                {
                    progress = _motor.ManualAttachmentProgress;
                    crossed = _motor.transform.position.x > _origin.x;
                }
                if (_motor.Up == Vector3.back) return (crossed, progress, tick);
            }
            return (crossed, progress, -1);
        }


        [Test]
        public void AirCounterSteerBrakesWithoutTeleportingOrRaisingSpeed()
        {
            Assert.That(AirReverse(), Is.EqualTo(6.12f).Within(.025f));
        }

        private bool ObserveStrafeIntent()
        {
            var intended = Box(new Vector3(0f, 2f, 4.5f), new Vector3(8f, 4f, 1f));
            Box(new Vector3(1.5f, 2f, 0f), new Vector3(1f, 4f, 8f));
            Place(new Vector3(0f, .88f, 2.85f));
            _motor.QueueJump();
            _motor.Step(Vector2.right, Vector3.forward, true, Dt);
            return _motor.ManualCandidate == intended;
        }

        private float AirReverse()
        {
            Place(new Vector3(0f, 3.5f, 0f));
            _motor.AddImpulse(Vector3.forward * 9f);
            for (var tick = 0; tick < 12; tick++) _motor.Step(Vector2.down, Vector3.forward, false, Dt);
            return _motor.Speed;
        }

        private void Place(Vector3 p)
        {
            _motor.ResetAt(_origin + p, Quaternion.identity);
            Physics.SyncTransforms();
        }

        private GameObject Owned()
        {
            var go = new GameObject("Gravity intent QA");
            _owned.Add(go);
            return go;
        }

        private BoxCollider Box(Vector3 at, Vector3 size)
        {
            var go = Owned();
            go.transform.position = _origin + at;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }
    }
}


