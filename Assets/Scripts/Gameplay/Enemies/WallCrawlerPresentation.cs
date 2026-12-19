using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed class WallCrawlerPresentation : MonoBehaviour
    {
        internal const float WindupSeconds = 0.40f;
        internal const float SwingSeconds = 0.43f;
        internal const float Reach = 0.90f;
        private const float StrikeFrame = 0.48f;
        private const float StrideLength = 0.87f;
        private const int ArcPoints = 13;
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        private static readonly Color s_warning = new(3.2f, 0.58f, 0.09f);
        private static readonly Color s_strike = new(4.4f, 1.65f, 0.46f);

        [SerializeField] private GameObject _model;
        [SerializeField] private AnimationClip _idle;
        [SerializeField] private AnimationClip _run;
        [SerializeField] private AnimationClip _melee;
        [SerializeField] private Renderer[] _armor;
        [SerializeField] private Material _effectMaterial;

        private MaterialPropertyBlock _properties;
        private LineRenderer[] _arcs;
        private LineRenderer[] _sparks;
        private Light _light;
        private Color _emission;
        private Vector3 _rest;
        private Quaternion _rotation;

        private void Awake()
        {
            _rest = _model.transform.localPosition;
            _rotation = _model.transform.localRotation;
            _properties = new MaterialPropertyBlock();
            _emission = _armor[0].sharedMaterial.GetColor(s_emission);
            _arcs = new[] { MakeLine("Left claw trail", ArcPoints, false), MakeLine("Right claw trail", ArcPoints, false) };
            _sparks = new LineRenderer[7];
            for (var index = 0; index < _sparks.Length; index++)
            {
                _sparks[index] = MakeLine("Contact spark", 2, true);
            }

            var lamp = new GameObject("Melee flash");
            lamp.transform.SetParent(transform, false);
            _light = lamp.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.41f, 0.11f);
            _light.range = 2.5f;
            _light.enabled = false;
        }

        internal void SetDeployed(bool deployed)
        {
            _model.SetActive(deployed);
            if (!deployed && _arcs != null)
            {
                PresentEffects(0f, false, default);
            }
        }

        internal void Present(in SecurityEnemy.AiState state, bool reducedMotion)
        {
            var dead = state.State == SecurityEnemyState.Dead;
            var winding = state.State == SecurityEnemyState.Aiming;
            var swinging = state.State == SecurityEnemyState.Attacking;
            var charge = winding ? Mathf.Clamp01(1f - state.PhaseRemaining / WindupSeconds) : 0f;
            var elapsed = swinging ? Mathf.Max(0f, SwingSeconds - state.PhaseRemaining) : SwingSeconds;
            if (winding || swinging || dead)
            {
                var clipTime = dead ? Mathf.Lerp(0f, StrikeFrame, Mathf.Clamp01(state.DeathTime * 3f))
                    : winding ? charge * StrikeFrame : Mathf.Lerp(StrikeFrame, 1f, elapsed / SwingSeconds);
                _melee.SampleAnimation(_model, clipTime * _melee.length);
            }
            else if (state.State == SecurityEnemyState.Moving)
            {
                _run.SampleAnimation(_model, Mathf.Repeat(state.StrideDistance / StrideLength, 1f) * _run.length);
            }
            else
            {
                _idle.SampleAnimation(_model, 0f);
            }

            var collapse = dead ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(state.DeathTime * 3f)) : 0f;
            _model.transform.localPosition = _rest + Vector3.down * (0.12f * collapse);
            _model.transform.localRotation = _rotation * Quaternion.Euler(12f * collapse, 0f, 13f * collapse);

            var flash = dead ? 0f : Mathf.Clamp01(state.CrawlerHitFlash * 7f);
            var intensity = reducedMotion ? 0.48f : 1f;
            var emission = dead ? Color.black : _emission + s_warning * ((charge * charge + flash) * intensity);
            _properties.SetColor(s_emission, emission);
            foreach (var renderer in _armor)
            {
                renderer.SetPropertyBlock(_properties);
            }

            var trail = Mathf.Clamp01(1f - elapsed / 0.18f);
            PresentEffects(trail, swinging && state.CrawlerImpact, state.CrawlerImpactPoint, intensity, charge);
        }

        private LineRenderer MakeLine(string label, int points, bool worldSpace)
        {
            var instance = new GameObject(label);
            instance.transform.SetParent(transform, false);
            var line = instance.AddComponent<LineRenderer>();
            line.useWorldSpace = worldSpace;
            line.sharedMaterial = _effectMaterial;
            line.positionCount = points;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.widthCurve = points == 2 ? AnimationCurve.Linear(0f, 1f, 1f, 0.1f)
                : new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.55f, 1f), new Keyframe(1f, 0f));
            line.enabled = false;
            return line;
        }

        private void PresentEffects(float trail, bool contact, Vector3 hit, float intensity = 1f, float charge = 0f)
        {
            var power = trail * intensity;
            for (var side = 0; side < _arcs.Length; side++)
            {
                var arc = _arcs[side];
                arc.enabled = power > 0f;
                if (!arc.enabled)
                {
                    continue;
                }

                var sign = side == 0 ? -1f : 1f;
                arc.widthMultiplier = 0.085f * power;
                arc.startColor = Color.clear;
                var end = s_strike;
                end.a = power;
                arc.endColor = end;
                for (var index = 0; index < ArcPoints; index++)
                {
                    var t = (float)index / (ArcPoints - 1);
                    var angle = Mathf.Lerp(1.13f, 0.13f, t);
                    var radius = 1.02f + 0.18f * (1f - trail);
                    arc.SetPosition(index, new Vector3(sign * Mathf.Sin(angle) * radius, -0.22f + 0.43f * t, Mathf.Cos(angle) * radius));
                }
            }

            for (var index = 0; index < _sparks.Length; index++)
            {
                var spark = _sparks[index];
                spark.enabled = power > 0f && contact;
                if (!spark.enabled)
                {
                    continue;
                }

                var angle = index * 2.4f;
                var direction = transform.up * Mathf.Sin(angle) + transform.right * Mathf.Cos(angle) - transform.forward * 0.42f;
                var travel = hit + direction * ((1f - trail) * (0.42f + index * 0.025f));
                spark.startColor = s_strike;
                spark.endColor = Color.clear;
                spark.widthMultiplier = 0.034f * power;
                spark.SetPosition(0, travel);
                spark.SetPosition(1, travel + direction * (0.11f + power * 0.14f));
            }

            _light.enabled = power > 0f || charge > 0f;
            if (_light.enabled)
            {
                _light.transform.position = contact ? hit : transform.position + transform.forward * 0.86f;
                _light.intensity = power * 2.5f + charge * charge * 0.85f * intensity;
            }
        }
    }
}

