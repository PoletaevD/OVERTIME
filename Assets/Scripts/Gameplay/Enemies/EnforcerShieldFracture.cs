using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed class EnforcerShieldFracture
    {
        private readonly Transform _shield;
        private readonly Renderer _surface;
        private readonly Transform _shardRoot;
        private readonly Shard[] _shards;
        private readonly LineRenderer[] _cracks;
        private EnforcerShieldFall[,] _frames;
        private const int LastFrame = 2 * TemporalTimeline.TicksPerSecond;

        internal EnforcerShieldFracture(Transform shield, Renderer surface, Transform fragments, TextAsset pattern, Material glow)
        {
            _shield = shield;
            _surface = surface;
            _shardRoot = new GameObject("Shield fragments").transform;
            _shardRoot.SetParent(shield, false);
            _shardRoot.gameObject.SetActive(false);
            var renderers = fragments.GetComponentsInChildren<MeshRenderer>(true);
            _shards = new Shard[renderers.Length];
            for (var index = 0; index < renderers.Length; index++)
            {
                var part = renderers[index];
                var localBounds = part.localBounds;
                var matrix = shield.worldToLocalMatrix * part.transform.localToWorldMatrix;
                var extents = localBounds.extents;
                var size = Abs(matrix.MultiplyVector(Vector3.right * extents.x))
                    + Abs(matrix.MultiplyVector(Vector3.up * extents.y)) + Abs(matrix.MultiplyVector(Vector3.forward * extents.z));
                _shards[index] = new Shard(part.transform, matrix.MultiplyPoint3x4(localBounds.center), size,
                    localBounds.center, Quaternion.Inverse(shield.rotation) * part.transform.rotation);
                part.transform.SetParent(_shardRoot, true);
            }

            var lines = JsonUtility.FromJson<CrackPattern>(pattern.text).lines;
            _cracks = new LineRenderer[lines.Length];
            for (var index = 0; index < lines.Length; index++)
            {
                var crack = new GameObject("Shield fracture seam").AddComponent<LineRenderer>();
                crack.transform.SetParent(shield, false);
                crack.useWorldSpace = false;
                crack.sharedMaterial = glow;
                crack.shadowCastingMode = ShadowCastingMode.Off;
                crack.receiveShadows = false;
                crack.positionCount = lines[index].points.Length;
                crack.SetPositions(lines[index].points);
                crack.enabled = false;
                _cracks[index] = crack;
            }
        }

        internal void Begin(in EnforcerShieldFall shield)
        {
            _frames ??= new EnforcerShieldFall[_shards.Length, LastFrame + 1];
            for (var index = 0; index < _shards.Length; index++)
            {
                var center = _shards[index].Center - new Vector3(0f, -0.265f, 0.266f);
                var outward = new Vector3(center.x * 2.7f, center.y * 1.15f + 0.62f, 0.9f + 0.24f * (index % 3));
                _frames[index, 0] = new EnforcerShieldFall
                {
                    Position = _shield.TransformPoint(_shards[index].Center),
                    Rotation = shield.Rotation,
                    Velocity = shield.Velocity * 0.65f + shield.Rotation * outward,
                    AngularVelocity = shield.Rotation * new Vector3(2f + index * 0.4f, index % 2 == 0 ? 3f : -3f, -2f * Mathf.Sign(center.x))
                };
            }
        }

        internal void Advance(float age, float step, int geometry)
        {
            var frame = Mathf.Clamp(Mathf.RoundToInt(age * TemporalTimeline.TicksPerSecond), 1, LastFrame);
            for (var index = 0; index < _shards.Length; index++)
            {
                var fragment = _frames[index, frame - 1];
                fragment.Advance(_shards[index].Extents, step, geometry);
                _frames[index, frame] = fragment;
            }
        }

        internal void Present(bool shattered, float frameTime, float damage, bool reducedMotion)
        {
            _surface.enabled = !shattered;
            for (var index = 0; index < _cracks.Length; index++)
            {
                var line = _cracks[index];
                var start = Mathf.Lerp(0.10f, 0.84f, index / (float)_cracks.Length);
                var strength = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, start + 0.15f, damage));
                line.enabled = !shattered && strength > 0f;
                if (line.enabled)
                {
                    line.widthMultiplier = Mathf.Lerp(0.005f, 0.022f, damage) * strength;
                    var glow = new Color(1f, 0.33f, 0.09f, strength * (reducedMotion ? 0.45f : 0.95f));
                    line.startColor = line.endColor = glow;
                }
            }

            _shardRoot.gameObject.SetActive(shattered);

            if (!shattered || _frames == null)
            {
                return;
            }

            var time = Mathf.Clamp(frameTime, 0f, LastFrame);
            var frame = Mathf.FloorToInt(time);
            var next = Mathf.Min(frame + 1, LastFrame);
            for (var index = 0; index < _shards.Length; index++)
            {
                var part = _shards[index];
                var a = _frames[index, frame];
                var b = _frames[index, next];
                var blend = time - frame;
                var rotation = Quaternion.Slerp(a.Rotation, b.Rotation, blend) * part.Rotation;
                part.Transform.rotation = rotation;
                part.Transform.position = Vector3.Lerp(a.Position, b.Position, blend) - part.Transform.TransformVector(part.MeshCenter);
            }
        }

        private static Vector3 Abs(Vector3 vector) => new(Mathf.Abs(vector.x), Mathf.Abs(vector.y), Mathf.Abs(vector.z));

        private readonly struct Shard
        {
            internal readonly Transform Transform;
            internal readonly Vector3 Center;
            internal readonly Vector3 Extents;
            internal readonly Vector3 MeshCenter;
            internal readonly Quaternion Rotation;

            internal Shard(Transform transform, Vector3 center, Vector3 extents, Vector3 meshCenter, Quaternion rotation)
            {
                Transform = transform;
                Center = center;
                Extents = extents;
                MeshCenter = meshCenter;
                Rotation = rotation;
            }
        }

        [Serializable]
        private sealed class CrackPattern { public Crack[] lines; }

        [Serializable]
        private sealed class Crack { public Vector3[] points; }
    }
}
