using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One world-space BeatGun discharge at a time; even adjacent valid music
    // windows are longer than this cue. No lights or particles touch the arena.
    internal sealed class DeadAirDischarge : IDisposable
    {
        internal const string ResourcePath = "DeadAir/DeadAir Violet Discharge";
        internal const float RayHold = .127f;
        internal const float MissHold = .111f;
        internal const float MuzzleHold = .122f;
        internal const float ImpactHold = .203f;
        internal static readonly Vector4 VioletPeak = new(4.85f, .29f, 9.20f, 0f);
        internal static readonly Vector4 SilentPeak = new(4.37f, .48f, 9.65f, 0f);
        private static readonly int s_wave = Shader.PropertyToID("_ShotWave");
        private static readonly int s_peak = Shader.PropertyToID("_ShotPeak");
        private readonly MaterialPropertyBlock _ink = new();
        private readonly GameObject _host;
        private readonly LineRenderer _ray;
        private readonly MeshRenderer _muzzle, _impact;
        private readonly Material _phosphor;
        private double _born = double.NegativeInfinity;
        private bool _hit, _silent, _reduced;
        private bool _live;
        private Vector3 _from, _to, _heading;

        internal bool RayVisible => _ray != null && _ray.enabled;
        internal bool MuzzleVisible => _muzzle != null && _muzzle.enabled;
        internal bool ImpactVisible => _impact != null && _impact.enabled;

        internal DeadAirDischarge(Transform parent)
        {
            _host = new GameObject("DEAD AIR / BeatGun violet discharge");
            _host.transform.SetParent(parent, false);
            _host.layer = parent.gameObject.layer;
            var shader = Resources.Load<Shader>(ResourcePath);
            var custom = shader != null && shader.isSupported;
            if (!custom) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            _phosphor = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "DEAD AIR / purple waveform ink" };
            if (!custom) _phosphor.SetColor("_BaseColor", new Color(.56f, .05f, .97f));

            var body = Part("DEAD AIR / violet ray").gameObject;
            _ray = body.AddComponent<LineRenderer>();
            _ray.positionCount = 2;
            _ray.useWorldSpace = true;
            _ray.alignment = LineAlignment.View;
            _ray.textureMode = LineTextureMode.Stretch;
            _ray.widthCurve = AnimationCurve.Constant(0f,1f,1f);
            Configure(_ray);
            _muzzle = Sheet("DEAD AIR / violet muzzle");
            _impact = Sheet("DEAD AIR / violet impact");
            // If shader stripping or an unsupported graphics device breaks the
            // optional shader, leave only the plain purple ray, not flat quads.
            if (!custom)
            {
                _muzzle.gameObject.SetActive(false);
                _impact.gameObject.SetActive(false);
            }
        }

        internal void Fire(Vector3 from, Vector3 to, bool hit, bool reduced, bool silent, double now)
        {
            var path = to - from;
            if (path.sqrMagnitude < .0004f || double.IsNaN(now)) return;
            _hit = hit;
            _silent = hit && silent;
            _reduced = reduced;
            _born = now;
            _live = true;
            _from = from;
            _to = to;
            _heading = path.normalized;
            Present(now);
        }

        internal void Present(double now)
        {
            if (!_live) return;
            var age = (float)(now - _born);
            if (age < 0f || age >= (_hit ? ImpactHold : MuzzleHold))
            {
                Clear();
                return;
            }

            var rayAge = age / (_hit ? RayHold : MissHold);
            _ray.enabled = rayAge < 1f;
            if (_ray.enabled)
            {
                var clip = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.39f, 1f, rayAge));
                var travelled = Mathf.Min(.87f, .14f * Vector3.Distance(_from, _to)) * clip;
                _ray.SetPosition(0, _from + _heading * travelled);
                _ray.SetPosition(1, _to);
                _ray.widthMultiplier = Mathf.Lerp(.144f, .094f, rayAge) * (_reduced ? .78f : 1f);
                Paint(_ray, 0f, rayAge);
            }

            var muzzleAge = age / MuzzleHold;
            _muzzle.enabled = muzzleAge < 1f && _muzzle.gameObject.activeSelf;
            if (_muzzle.enabled)
            {
                var settle = Mathf.SmoothStep(0f,1f,muzzleAge);
                _muzzle.transform.position = _from + _heading * (.018f + .035f * settle);
                var diameter = Mathf.Lerp(.260f, .324f, settle) * (_reduced ? .76f : 1f);
                _muzzle.transform.localScale = Vector3.one * diameter;
                Paint(_muzzle, 1f, muzzleAge);
            }

            var contactAge = age / ImpactHold;
            _impact.enabled = _hit && _impact.gameObject.activeSelf && contactAge < 1f;
            if (_impact.enabled)
            {
                _impact.transform.position = _to - _heading * .047f;
                _impact.transform.localScale = Vector3.one * Mathf.Lerp(.44f, .85f,
                    Mathf.SmoothStep(0f,1f,contactAge)) * (_reduced ? .78f : 1f);
                Paint(_impact, 2f, contactAge);
            }
        }

        internal void Clear()
        {
            _live = false;
            if (_ray != null) _ray.enabled = false;
            if (_muzzle != null) _muzzle.enabled = false;
            if (_impact != null) _impact.enabled = false;
        }

        private void Paint(Renderer shape, float variant, float age)
        {
            _ink.Clear();
            _ink.SetVector(s_wave, new Vector4(variant, age, _reduced ? 1f : 0f, _silent ? 1f : 0f));
            var peak = (_silent ? SilentPeak : VioletPeak) * (_reduced ? .68f : 1f);
            _ink.SetVector(s_peak, peak);
            shape.SetPropertyBlock(_ink);
        }

        private Transform Part(string name)
        {
            var item = new GameObject(name) { layer = _host.layer };
            item.transform.SetParent(_host.transform,false);
            return item.transform;
        }

        private MeshRenderer Sheet(string name)
        {
            var item = Part(name);
            item.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var draw = item.gameObject.AddComponent<MeshRenderer>();
            // Shader faces the camera; use a rotation-agnostic cull bound.
            draw.localBounds = new Bounds(Vector3.zero, Vector3.one * 1.65f);
            Configure(draw);
            return draw;
        }

        private void Configure(Renderer draw)
        {
            draw.sharedMaterial = _phosphor;
            draw.enabled = false;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.lightProbeUsage = LightProbeUsage.Off;
            draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
            draw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        public void Dispose()
        {
            Clear();
            if (_phosphor != null) Release(_phosphor);
            if (_host != null) Release(_host);
        }

        private static void Release(UnityEngine.Object item)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }
    }
}
