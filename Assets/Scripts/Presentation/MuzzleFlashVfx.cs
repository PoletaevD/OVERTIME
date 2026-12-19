using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One fixed viewmodel fixture. All profiles use the same material and four
    // cards; no spawned lights, trails, materials or GameObjects on discharge.
    internal sealed class MuzzleFlashVfx
    {
        private static readonly int s_flash = Shader.PropertyToID("_Flash");
        private static readonly int s_labels = Shader.PropertyToID("_MeridianLabels");
        private static readonly int s_chamber = Shader.PropertyToID("_ChamberInk");
        private static readonly int s_payload = Shader.PropertyToID("_PayloadInk");

        internal readonly struct Discharge
        {
            internal readonly int Mark;
            internal readonly Color Tint;
            internal readonly float Width;
            internal readonly float Length;
            internal readonly float Core;
            internal readonly float Life;
            internal readonly float Light;
            internal readonly int Sparks;

            internal Discharge(int mark, Color tint, float width, float length, float core, float life, float light, int sparks)
            {
                Mark = mark;
                Tint = tint;
                Width = width;
                Length = length;
                Core = core;
                Life = life;
                Light = light;
                Sparks = sparks;
            }
        }

        // Match the native body ink; payload colours annotate the tail, never erase
        // the mechanism's native shape. The tight feeds have the shortest pulses.
        internal static Discharge Profile(WeaponId id) => id switch
        {
            WeaponId.Compliance => new(0, new Color(.40f,.87f,.97f), .22f,.33f,.049f,.140f,1.55f,7),
            WeaponId.Termination => new(1, new Color(1f,.66f,.31f), .41f,.42f,.061f,.204f,2.44f,14),
            WeaponId.Deadline => new(2, new Color(1f,.76f,.40f), .29f,.65f,.067f,.232f,2.62f,10),
            WeaponId.Directive => new(3, new Color(.62f,.93f,.83f), .25f,.31f,.056f,.172f,1.77f,8),
            WeaponId.Micromanagement => new(4, ArcProfile.Read(id).Color, .18f,.24f,.033f,.095f,.97f,4),
            WeaponId.Restructuring => new(5, ArcProfile.Read(id).Color, .42f,.31f,.063f,.258f,2.34f,11),
            WeaponId.ChainOfCommand => new(6, ArcProfile.Read(id).Color, .32f,.47f,.052f,.188f,1.98f,9),
            WeaponId.Severance => new(7, ArcProfile.Read(id).Color, .39f,.39f,.056f,.211f,2.17f,9),
            WeaponId.Overtime => new(8, ArcProfile.Read(id).Color, .37f,.55f,.062f,.241f,2.30f,12),
            WeaponId.SeveranceMkII => new(9, ArcProfile.Read(id).Color, .40f,.69f,.056f,.188f,2.45f,9),
            _ => new(0, new Color(.40f,.87f,.97f), .22f,.33f,.049f,.140f,1.55f,7)
        };

        private readonly Transform _root;
        private readonly Mesh _quad;
        private readonly MeshRenderer _front;
        private readonly MeshRenderer _jetA;
        private readonly MeshRenderer _jetB;
        private readonly MeshRenderer _rim;
        private readonly MaterialPropertyBlock _ink = new();
        private readonly Light _light;
        private readonly DischargeParticles _sparks;

        private Transform _muzzle;
        private Discharge _profile;
        private Color _annotation;
        private float _age;
        private double _started;
        private readonly bool _hostile;
        private float _phase;
        private bool _reduced;
        private bool _newFlash;
        private bool _boosted;
        private float _scope;

        internal MuzzleFlashVfx(Transform parent, int layer, string name = "Player Muzzle Flash VFX", bool hostile = false)
        {
            _hostile = hostile;
            _root = new GameObject(name) { layer = layer }.transform;
            _root.SetParent(parent, false);
            _quad = new Mesh
            {
                name = "MERIDIAN discharge aperture",
                vertices = new[] { new Vector3(-.5f,-.5f), new Vector3(.5f,-.5f), new Vector3(-.5f,.5f), new Vector3(.5f,.5f) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0, 2, 1, 2, 3, 1 }
            };
            var material = Resources.Load<Material>("Player Muzzle Flash");
            _front = Make("Flash Core", layer, material);
            _jetA = Make("Discharge tongue A", layer, material);
            _jetB = Make("Discharge tongue B", layer, material);
            _rim = Make("Discharge pressure shell", layer, material);
            _sparks = new DischargeParticles(_root, layer, _hostile ? 1 : 48, velocityStretch: .027f,
                simulationSpace: ParticleSystemSimulationSpace.Local);

            var lamp = new GameObject("Muzzle Light") { layer = layer };
            lamp.transform.SetParent(_root, false);
            lamp.transform.localPosition = Vector3.forward * .18f;
            _light = lamp.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.range = 2.45f;
            _light.shadows = LightShadows.None;
            _light.enabled = false;
        }

        // The brief receiver/reload cue shouldn't stay hot while the quiet ring dissolves.
        internal bool IsFlashing => _muzzle != null && (_newFlash || _age < _profile.Core);

        internal void Play(Transform muzzle, uint shot, bool reducedMotion, WeaponId weapon,
            WeaponPayload payload = WeaponPayload.None, bool boosted = false, float scope = 0f)
        {
            if (muzzle == null) return;
            _muzzle = muzzle;
            _profile = Profile(weapon);
            _phase = Mathf.Repeat(shot * 2.399963f, 6.283185f);
            _annotation = payload == WeaponPayload.None ? _profile.Tint : WeaponModCatalog.Color(payload);
            _boosted = boosted;
            _scope = Mathf.Clamp01(scope);
            _reduced = reducedMotion;
            _newFlash = true;
        }

        internal void Present(Camera camera, double seconds)
        {
            if (_muzzle == null) return;

            // The common fixture stays outside renderers hidden by the scope.
            _root.SetPositionAndRotation(_muzzle.position, _muzzle.rotation);
            if (_newFlash)
            {
                _age = 0f;
                _started = seconds;
                _newFlash = false;
                _light.color = Color.Lerp(_profile.Tint, new Color(1f,.96f,.86f), .48f);
                if (!_hostile && !_reduced && _scope < .66f)
                {
                    var color = Color.Lerp(_profile.Tint, _annotation, .26f);
                    _sparks.Burst(Vector3.forward * .074f, Vector3.forward, color,
                        _profile.Sparks, _profile.Mark is 1 or 5 ? .96f : .52f,
                        _profile.Mark is 2 or 7 ? 4.35f : 2.74f, .012f);
                }
            }
            else
            {
                if (seconds < _started)
                {
                    Clear();
                    return;
                }
                _age = (float)(seconds - _started);
            }

            var life = _reduced ? _profile.Core : _profile.Life;
            if (_age >= life)
            {
                Hide();
                if (!_sparks.HasParticles) _muzzle = null;
                return;
            }

            var age = _age / life;
            var coreAge = Mathf.Clamp01(_age / _profile.Core);
            var core = (1f - coreAge) * (1f - coreAge);
            var weight = Mathf.Lerp(1f, .43f, _scope) * (_reduced ? .55f : 1f);
            var size = _profile.Width * Mathf.Lerp(1f, .55f, _scope) * (_reduced ? .69f : 1f);
            if (_hostile)
            {
                // A short, source-local cap, not a room light or a screen flash.
                size *= _reduced ? 1.16f : 1.64f;
            }
            var roll = _profile.Mark < 3 || _profile.Mark == 5 ? _phase * Mathf.Rad2Deg * .12f : 0f;
            var view = camera != null ? camera.transform.rotation : _root.rotation;
            var aperture = view * Quaternion.Euler(0f, 0f, roll);
            var hot = 0.92f * weight * (_boosted ? 1.12f : 1f) * (_hostile ? 1.06f : 1f);
            var forward = _root.forward;

            _front.transform.SetPositionAndRotation(_root.position + forward * .055f, aperture);
            _front.transform.localScale = new Vector3(size, size, 1f);
            Draw(_front, coreAge, hot * core, 0);

            var stem = _profile.Length * weight;
            if (_profile.Mark == 9 && !_hostile)
            {
                // Unequal diagonal exhaust sheets leave the centre open after the initial pressure tick.
                var side = Mathf.Sin(_phase) * 7f;
                Jet(_jetA, stem, size * 1.18f, 34f + side, coreAge, hot * core * .83f, -23f);
                Jet(_jetB, stem * .59f, size * .72f, 141f + side, coreAge, hot * core * .58f, 31f);
            }
            else
            {
                Jet(_jetA, stem, size, roll, coreAge, hot * core * .67f);
                Jet(_jetB, stem, size, roll + 90f, coreAge, hot * core * .45f);
            }

            var afterglow = (1f - age) * (1f - age);
            var rimSize = size * Mathf.Lerp(.83f, 1.95f, Mathf.Sqrt(age));
            if (!_reduced && _scope < .83f)
            {
                _rim.transform.SetPositionAndRotation(_root.position + forward * (.093f + stem * age * .43f), aperture);
                _rim.transform.localScale = new Vector3(rimSize, rimSize, 1f);
                Draw(_rim, age, weight * afterglow * .54f, 2);
            }
            else _rim.enabled = false;

            // No additional camera shake or exposure changes. One small, short lamp.
            _light.intensity = _profile.Light * core * weight;
            _light.enabled = !_hostile && !_reduced && _scope < .61f && core > .04f;
        }

        internal void Clear()
        {
            _muzzle = null;
            _newFlash = false;
            Hide();
            _sparks.Clear();
        }

        internal void Dispose()
        {
            Object.Destroy(_root.gameObject);
            Object.Destroy(_quad);
        }

        private void Hide()
        {
            _front.enabled = _jetA.enabled = _jetB.enabled = _rim.enabled = _light.enabled = false;
        }

        private MeshRenderer Make(string name, int layer, Material material)
        {
            var card = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = layer };
            card.transform.SetParent(_root, false);
            card.GetComponent<MeshFilter>().sharedMesh = _quad;
            var draw = card.GetComponent<MeshRenderer>();
            draw.sharedMaterial = material;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.lightProbeUsage = LightProbeUsage.Off;
            draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
            draw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            draw.enabled = false;
            return draw;
        }

        private void Jet(MeshRenderer card, float length, float width, float roll, float age, float energy, float cant = 0f)
        {
            var t = card.transform;
            var tilt = Quaternion.Euler(0f,0f,roll) * Quaternion.Euler(0f,cant,0f);
            t.SetLocalPositionAndRotation(Vector3.forward * .048f + tilt * (Vector3.forward * (length * .5f)),
                tilt * Quaternion.Euler(90f,0f,0f));
            var narrow = _profile.Mark is 2 or 4 or 7 ? .48f : .79f;
            t.localScale = new Vector3(width * narrow, length, 1f);
            Draw(card, age, energy, 1);
        }

        private void Draw(MeshRenderer card, float age, float energy, int plane)
        {
            var visible = energy > .012f && card.sharedMaterial != null;
            card.enabled = visible;
            if (!visible) return;

            _ink.SetVector(s_flash, new Vector4(_phase, age, energy, plane));
            _ink.SetVector(s_labels, new Vector4(_profile.Mark, _reduced ? 1f : 0f, _boosted ? 1f : 0f, _scope));
            var threatInk = new Color(1f, .19f, .046f);
            _ink.SetColor(s_chamber, _hostile ? Color.Lerp(_profile.Tint, threatInk, .82f) : _profile.Tint);
            _ink.SetColor(s_payload, _hostile ? threatInk : _annotation);
            card.SetPropertyBlock(_ink);
        }
    }
}
