using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Overtime
{
    // One lease per encounter. The conductor owns the lifetime; neither clock nor input
    // can open or close it. Save locomotion only, never combat, health or the beat clock.
    internal sealed class DeadAirSurfaceLock : IDisposable
    {
        private readonly PlaygroundPlayer _player;
        private readonly GravityMotor.Snapshot _entryMotor;
        private readonly GravityCamera.Snapshot _entryCamera;
        private readonly bool _entryAttachmentLock;
        private readonly Mesh _mesh;

        internal bool Active => _player != null && _player.Motor != null && _player.Motor.SurfaceLock == this;
        internal Vector3 Center { get; }
        internal float InnerRadius { get; }
        internal float BodyRadius { get; }
        internal MeshCollider Hull { get; }

        internal static DeadAirSurfaceLock Enter(PlaygroundPlayer player, Vector3 center, float innerRadius, bool seamless = false)
        {
            if (player == null || player.Motor == null || player.CameraRig == null)
                throw new ArgumentException("A bound player is required.", nameof(player));
            if (player.Motor.SurfaceLock != null)
                throw new InvalidOperationException("The player is already on an arena surface.");
            var capsule = player.Motor.GetComponent<CapsuleCollider>();
            if (!float.IsFinite(innerRadius) || innerRadius < capsule.height + 1f)
                throw new ArgumentOutOfRangeException(nameof(innerRadius));
            if (!float.IsFinite(center.sqrMagnitude))
                throw new ArgumentOutOfRangeException(nameof(center));

            return new DeadAirSurfaceLock(player, center, innerRadius, capsule.height * .5f, seamless);
        }

        private DeadAirSurfaceLock(PlaygroundPlayer player, Vector3 center, float innerRadius, float halfHeight, bool seamless)
        {
            _player = player;
            _entryMotor = player.Motor.Capture();
            _entryCamera = player.CameraRig.Capture();
            _entryAttachmentLock = player.Motor.EncounterAttachmentLocked;
            Center = center;
            InnerRadius = innerRadius;
            BodyRadius = innerRadius - halfHeight - CapsuleCollision.Skin;

            _mesh = DeadAirHull.Build(innerRadius);
            var shell = new GameObject("DEAD AIR | Inner hull");
            shell.transform.position = center;
            Hull = shell.AddComponent<MeshCollider>();
            Hull.sharedMesh = _mesh;
            player.Motor.AttachToSurface(this, seamless);
            player.CameraRig.BeginSurfaceFrame(player.Motor.transform.rotation);
        }

        // Exact great-circle advance. The same rotation carries the capsule, velocity and
        // no-yaw camera basis. There is no longitude, world-up cross or pole special case.
        internal Quaternion Travel(Quaternion frame, ref Vector3 tangent, float radius, float step)
        {
            var speed = tangent.magnitude;
            if (speed < .00001f || step <= 0f) return frame;
            var axis = Vector3.Cross(tangent, frame * Vector3.up);
            var arc = Quaternion.AngleAxis(speed * step / radius * Mathf.Rad2Deg, axis);
            var next = Quaternion.Normalize(arc * frame);
            tangent = Vector3.ProjectOnPlane(arc * tangent, next * Vector3.up);
            _player.CameraRig.FollowSurfaceFrame(next);
            return next;
        }

        // Exit poses are capsule centers, as for the normal room entry. The route commits
        // its new timeline baseline only after the loadout and pose have both changed.
        internal void End(Transform exitPose)
        {
            if (exitPose == null) Dispose();
            else End(exitPose.position, exitPose.rotation);
        }

        internal void End(Vector3 position, Quaternion rotation)
        {
            if (!Active) return;
            _player.PlaceAt(position, rotation); // ResetAt tears down the old lease.
        }

        public void Dispose()
        {
            if (!Active) return;
            _player.Motor.DetachFromSurface();
            _player.Motor.Restore(_entryMotor);
            _player.Motor.SetEncounterAttachmentLock(_entryAttachmentLock);
            _player.CameraRig.ClearPreview();
            _player.CameraRig.Restore(_entryCamera);
        }

        internal void ReleaseHull()
        {
            if (Hull != null)
            {
                Hull.enabled = false; // Destroy is deferred, but the exit must work this frame.
                Hull.sharedMesh = null;
                Release(Hull.gameObject);
            }
            if (_mesh != null) Release(_mesh);
        }

        private static void Release(Object item)
        {
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
    }
}
