using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // Bounded presentation. No particle simulation, coroutines or real-time timers to continue
    // during pause or leave cues from a future that the world timeline has thrown away.
    internal sealed class ArcWorldSignals
    {
        private const int Capacity = 12;
        private const int RingSides = 36;
        private static readonly int s_phase = Shader.PropertyToID("_Phase");
        private readonly MeshRenderer[] _blooms = new MeshRenderer[Capacity];
        private Material _bloomMaterial;
        private static readonly int s_tint = Shader.PropertyToID("_Tint");
        private static readonly int s_lens = Shader.PropertyToID("_FlightStyle");
        private readonly MaterialPropertyBlock _block = new();
        private readonly Signal[] _live = new Signal[Capacity];
        private readonly LineRenderer[] _lines = new LineRenderer[Capacity];
        private Signal[] _history;

        internal enum Effect { Bank, ChargeBounce, Fuse, Link, Echo }
        private struct Signal
        {
            internal Effect Kind;
            internal Vector3 Start, End, Up;
            internal float Remaining, Duration, Radius;
        }

        internal ArcWorldSignals(Transform parent, Material material, int historyCapacity)
        {
            ResetHistory(historyCapacity);
            for (var index = 0; index < Capacity; index++)
            {
                var node = new GameObject("ARC transient tell");
                node.transform.SetParent(parent, false);
                var ribbon = node.AddComponent<LineRenderer>();
                ribbon.sharedMaterial = material;
                ribbon.useWorldSpace = true;
                ribbon.alignment = LineAlignment.View;
                ribbon.textureMode = LineTextureMode.Stretch;
                ribbon.shadowCastingMode = ShadowCastingMode.Off;
                ribbon.receiveShadows = false;
                ribbon.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                ribbon.enabled = false;
                _lines[index] = ribbon;
            }
        }

        internal void Show(Effect kind, Vector3 start, Vector3 end, Vector3 up, float radius = ArcProfile.FuseRadius)
        {
            var next = 0;
            for (var i = 1; i < Capacity; i++)
                if (_live[i].Remaining < _live[next].Remaining) next = i;
            var duration = kind switch { Effect.Link => .17f, Effect.Fuse => .62f, Effect.Echo => .27f, _ => .21f };
            _live[next] = new Signal { Kind = kind, Start = start, End = end, Up = up, Remaining = duration, Duration = duration, Radius = radius };
        }

        internal void Advance(float step)
        {
            for (var i = 0; i < Capacity; i++) _live[i].Remaining = Mathf.Max(0f, _live[i].Remaining - step);
        }

        internal void ResetHistory(int capacity) => _history = new Signal[capacity * Capacity];

        internal void Capture(int slot) => Array.Copy(_live, 0, _history, slot * Capacity, Capacity);
        internal void Restore(int slot) => Array.Copy(_history, slot * Capacity, _live, 0, Capacity);
        internal void ReleaseHistory() => _history = null;

        internal void Reset()
        {
            Array.Clear(_live, 0, Capacity);
            foreach (var line in _lines) line.enabled = false;
            foreach (var bloom in _blooms) if (bloom != null) bloom.enabled = false;
        }

        internal void Dispose()
        {
            if (_bloomMaterial != null) UnityEngine.Object.Destroy(_bloomMaterial);
        }

        // One pooled world-space sheet per simultaneous blast, plus its true-radius ring.
        // Animation is derived from the recorded signal; pause/rewind cannot leave embers.
        private void PresentBloom(int index, in Signal signal, bool reduced)
        {
            var bloom = _blooms[index];
            if (signal.Kind != Effect.Fuse || signal.Remaining <= 0f)
            {
                if (bloom != null) bloom.enabled = false;
                return;
            }

            if (bloom == null)
            {
                if (_bloomMaterial == null)
                    _bloomMaterial = new Material(Resources.Load<Shader>("Projectile Forms/Meridian Implosion"))
                        { hideFlags = HideFlags.HideAndDontSave };
                var node = new GameObject("Restructuring / compression front");
                node.transform.SetParent(_lines[index].transform, false);
                node.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                bloom = _blooms[index] = node.AddComponent<MeshRenderer>();
                bloom.sharedMaterial = _bloomMaterial;
                bloom.shadowCastingMode = ShadowCastingMode.Off;
                bloom.receiveShadows = false;
                bloom.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

            }

            bloom.enabled = true;
            bloom.localBounds = new Bounds(Vector3.zero, Vector3.one * (signal.Radius * 2f));
            bloom.transform.position = signal.Start;
            var phase = 1f - Mathf.Clamp01(signal.Remaining / signal.Duration);
            var seed = Mathf.Repeat(Vector3.Dot(signal.Start, new Vector3(.37f, .59f, .29f)), 1f);
            _block.Clear();
            _block.SetVector(s_phase, new Vector4(phase, signal.Radius, reduced ? 1f : 0f, seed));
            bloom.SetPropertyBlock(_block);
        }

        internal void Present(bool reduced)
        {
            for (var index = 0; index < Capacity; index++)
            {
                ref readonly var signal = ref _live[index];
                PresentBloom(index, signal, reduced);
                var line = _lines[index];
                line.enabled = signal.Remaining > 0f;
                if (!line.enabled) continue;

                var fraction = Mathf.Clamp01(signal.Remaining / signal.Duration);
                var progress = 1f - fraction;
                var color = signal.Kind switch
                {
                    Effect.Link => new Color(.37f, .83f, 1f),
                    Effect.Bank => new Color(1f, .71f, .39f),
                    Effect.Echo => new Color(1f, .62f, .45f),
                    _ => new Color(1f, .37f, .12f)
                };
                var lens = signal.Kind switch { Effect.Link => 4f, Effect.Bank => 5f, Effect.Echo => 6f, _ => 3f };
                _block.Clear();
                _block.SetVector(s_tint, new Vector4(color.r,color.g,color.b, fraction * (reduced ? .62f : .89f)));
                _block.SetVector(s_lens, new Vector4(lens, 2f, reduced ? 1f : 0f, 0f));
                line.SetPropertyBlock(_block);
                line.widthMultiplier = Mathf.Lerp(.011f, signal.Kind == Effect.Fuse ? .13f : .042f, fraction);
                line.startColor = Color.white;
                line.endColor = Color.white;

                if (signal.Kind == Effect.Link)
                {
                    var delta = signal.End - signal.Start;
                    var tangent = Vector3.Cross(delta.normalized, signal.Up);
                    if (tangent.sqrMagnitude < .01f) tangent = Vector3.Cross(delta.normalized, Vector3.right);
                    tangent = tangent.normalized;
                    var count = reduced ? 2 : 7;
                    line.loop = false;
                    line.positionCount = count;
                    for (var node = 0; node < count; node++)
                    {
                        var t = (float)node / (count - 1);
                        var bend = (node % 2 == 0 ? 1f : -1f) * .27f * Mathf.Sin(Mathf.PI * t) * fraction;
                        line.SetPosition(node, signal.Start + delta * t + tangent * bend);
                    }
                    continue;
                }

                var up = signal.Up.sqrMagnitude > .5f ? signal.Up.normalized : Vector3.up;
                var tangentA = ArcProfile.SafeUp(up, Vector3.forward);
                var tangentB = Vector3.Cross(tangentA, up).normalized;
                var radius = signal.Kind == Effect.Fuse ? Mathf.Lerp(.26f, signal.Radius, 1f - fraction * fraction * fraction)
                    : signal.Kind == Effect.Echo ? Mathf.Lerp(.55f, .12f, progress) : Mathf.Lerp(.07f, .54f, progress);
                if (reduced) radius = signal.Kind == Effect.Fuse ? signal.Radius : .27f;
                line.loop = true;
                line.positionCount = RingSides;
                for (var node = 0; node < RingSides; node++)
                {
                    var angle = node * Mathf.PI * 2f / RingSides;
                    line.SetPosition(node, signal.Start + (tangentA * Mathf.Sin(angle) + tangentB * Mathf.Cos(angle)) * radius);
                }
            }
        }
    }
}
