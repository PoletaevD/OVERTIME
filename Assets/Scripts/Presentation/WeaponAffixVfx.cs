using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal enum AffixFluxChannel : byte { None, Muzzle, Aura }

    // One retained, collider-free display mesh per equipped gun or pickup.
    // Recipes generate soft light strokes, not models, shots, lights or live projectiles.
    internal sealed partial class WeaponAffixVfx : MonoBehaviour
    {
        internal const string ObjectName = "MERIDIAN / Affix Flux";
        internal const int IdCount = 24;
        private const float Tau = Mathf.PI * 2f;
        private static Material s_light;
        private static Camera s_worldCamera;

        private readonly WeaponModifier[] _muzzle = new WeaponModifier[IdCount];
        private readonly WeaponModifier[] _aura = new WeaponModifier[IdCount];
        private readonly List<Vector3> _points = new(2048);
        private readonly List<Color> _ink = new(2048);
        private readonly List<Vector2> _uv = new(2048);
        private readonly List<Vector4> _shape = new(2048);
        private readonly List<int> _indices = new(3072);
        private Transform _mount;
        private Transform _pickupBore;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private Vector3 _fallback;
        private Vector3 _auraAnchor;
        private Vector3 _origin;
        private Vector3 _eye;
        private Color _primary, _accent;
        private float _size;
        private float _opacity;
        private float _motion;
        private float _energy;
        private int _muzzles, _auras;
        private bool _inHand;
        private int _signature;
        private uint _shot;
        private bool _acceptShot;
        private double _lastTick = double.NaN;
        private double _discharge = double.NegativeInfinity;
        private Vector3 _previousMount;
        private Vector3 _previousFacing;
        private Vector3 _wake;
        private float _pulse;

        internal float ShotLight => _pulse;
        internal float WakeLength => _wake.magnitude;

        internal int MuzzleMask { get; private set; }
        internal int AuraMask { get; private set; }
        internal int ProfileCount => _muzzles + _auras;
        internal int StrokeCount => _points.Count / 4;
        internal bool Visible => _renderer != null && _renderer.enabled && gameObject.activeInHierarchy;
        internal Vector3 BoreCentre { get; private set; }
        internal Vector3 AuraCentre { get; private set; }

        internal static WeaponAffixVfx Mount(Transform owner)
        {
            var display = new GameObject(ObjectName) { layer = owner.gameObject.layer };
            display.transform.SetParent(owner, false);
            var view = display.AddComponent<WeaponAffixVfx>();
            view._mount = owner;
            return view;
        }

        internal void Bind(WeaponInstance item, bool inHand, Transform pickupBore, Vector3 fallback, Vector3 receiver)
        {
            _inHand = inHand;
            _pickupBore = pickupBore;
            _fallback = fallback;
            _auraAnchor = receiver;
            _muzzles = _auras = 0;
            _signature = item?.InstanceId ?? 0;
            _acceptShot = false;
            _lastTick = double.NaN;
            _discharge = double.NegativeInfinity;
            _wake = Vector3.zero;
            MuzzleMask = AuraMask = 0;
            if (item != null)
            {
                foreach (var affix in item.Affixes)
                {
                    var kind = affix.Kind;
                    var index = (int)kind;
                    if ((uint)index >= IdCount)
                    {
                        continue;
                    }

                    var bit = 1 << index;
                    if (((MuzzleMask | AuraMask) & bit) != 0)
                    {
                        continue;
                    }

                    var channel = Describe(kind).Channel;
                    if (channel == AffixFluxChannel.Muzzle)
                    {
                        MuzzleMask |= bit;
                        _muzzle[_muzzles++] = kind;
                    }
                    else if (channel == AffixFluxChannel.Aura)
                    {
                        AuraMask |= bit;
                        _aura[_auras++] = kind;
                    }
                }
            }

            // Stable physical layers even if equivalent affixes were rolled in a different order.
            for (var i = 1; i < _muzzles; i++)
            {
                var j = i;
                while (j > 0 && Priority(_muzzle[j]) < Priority(_muzzle[j - 1]))
                {
                    (_muzzle[j], _muzzle[j - 1]) = (_muzzle[j - 1], _muzzle[j]);
                    j--;
                }
            }

            if (ProfileCount == 0)
            {
                Hide();
                return;
            }

            EnsureMesh();
        }

        internal void PresentPickup(double seconds, bool reduced)
        {
            if (_inHand || ProfileCount == 0)
            {
                return;
            }

            if (s_worldCamera == null || !s_worldCamera.isActiveAndEnabled)
            {
                s_worldCamera = Camera.main;
            }

            Draw(_pickupBore, s_worldCamera, seconds, 0f, 0f, reduced, true, 0u);
        }

        internal void PresentHeld(Transform bore, Camera camera, double seconds, float ads, float energy, bool reduced, bool visible, uint shots)
        {
            if (_inHand)
            {
                Draw(bore, camera, seconds, ads, energy, reduced, visible, shots);
            }
        }

        private void EnsureMesh()
        {
            if (_renderer != null)
            {
                return;
            }

            if (s_light == null)
            {
                var shader = Resources.Load<Shader>("MERIDIAN Affix Flux");
                if (shader == null || !shader.isSupported)
                {
                    return;
                }

                s_light = new Material(shader) { name = "MERIDIAN / continuous affix light", hideFlags = HideFlags.HideAndDontSave };
            }

            _mesh = new Mesh { name = "MERIDIAN affix strokes", hideFlags = HideFlags.HideAndDontSave };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = s_light;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _renderer.enabled = false;
        }

        private void Hide()
        {
            if (_renderer != null)
            {
                _renderer.enabled = false;
            }

            _points.Clear();
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
            }
        }

        private void Draw(Transform anchor, Camera camera, double seconds, float ads, float energy, bool reduced, bool visible, uint shots)
        {
            if (_renderer == null || ProfileCount == 0 || !visible)
            {
                Hide();
                return;
            }

            BoreCentre = anchor != null ? _mount.InverseTransformPoint(anchor.position) : _fallback;
            AuraCentre = _auraAnchor;
            var at = camera != null ? _mount.InverseTransformPoint(camera.transform.position) : Vector3.back;
            _eye = (at - Vector3.Lerp(AuraCentre, BoreCentre, .62f)).normalized;
            if (_eye.sqrMagnitude < .0001f)
            {
                _eye = Vector3.back;
            }

            SampleFlow(seconds, reduced, shots);
            _points.Clear();
            _ink.Clear();
            _uv.Clear();
            _shape.Clear();
            _indices.Clear();
            _motion = reduced ? 0f : 1f;
            _energy = reduced ? 0f : Mathf.Clamp01(Mathf.Max(energy * .52f, _pulse));
            var aim = Mathf.SmoothStep(0f, 1f, ads);
            var muzzleScale = (_inHand ? .081f : .09f) * Mathf.Lerp(1f, .62f, aim);
            var auraScale = (_inHand ? .079f : .089f) * Mathf.Lerp(1f, .80f, aim);
            var strength = Mathf.Lerp(.96f, .43f, aim) * (reduced ? .78f : 1f);
            var stablePhase = (_signature & 31) * .067f;
            var time = (float)(seconds % 1024d);

            for (var index = 0; index < _muzzles; index++)
            {
                var lane = (index - (_muzzles - 1) * .5f) * .045f;
                _origin = BoreCentre + new Vector3(index == 0 ? 0f : (index % 2 == 0 ? .028f : -.028f),
                    -.022f - aim * .036f, .044f + lane);
                _size = muzzleScale * Mathf.Pow(.78f, Mathf.Min(3, index));
                _opacity = strength * Mathf.Lerp(1f, .83f, Mathf.Clamp01(index * .38f));
                DrawRecipe(_muzzle[index], time, stablePhase);
            }

            for (var index = 0; index < _auras; index++)
            {
                var side = index % 2 == 0 ? -1f : 1f;
                _origin = AuraCentre + new Vector3(side * (.071f + aim * .023f), -.029f,
                    (index - (_auras - 1) * .5f) * .086f);
                _size = auraScale * Mathf.Pow(.84f, Mathf.Min(3, index));
                _opacity = strength * Mathf.Lerp(.84f, .69f, Mathf.Clamp01(index * .45f));
                DrawRecipe(_aura[index], time, stablePhase);
            }

            _mesh.Clear(true);
            _mesh.SetVertices(_points);
            _mesh.SetColors(_ink);
            _mesh.SetUVs(0, _uv);
            _mesh.SetUVs(1, _shape);
            _mesh.SetTriangles(_indices, 0, false);
            var min = Vector3.Min(BoreCentre, AuraCentre) - Vector3.one * .55f;
            var max = Vector3.Max(BoreCentre, AuraCentre) + Vector3.one * .55f;
            _mesh.bounds = new Bounds((min + max) * .5f, max - min);
            _renderer.enabled = _indices.Count > 0;
        }

        private void SampleFlow(double now, bool reduced, uint shots)
        {
            var dt = now - _lastTick;
            var reset = reduced || double.IsNaN(dt) || dt < -.0001d || dt > .21d;
            if (reset)
            {
                _wake = Vector3.zero;
                _discharge = double.NegativeInfinity;
            }
            else if (_inHand && dt > .0001d)
            {
                // Impulse is measured from the real rendered hand rig, in its
                // current basis. Ghosts lag a hard turn then damp smoothly.
                var dtVisual = Mathf.Clamp((float)dt, .008f, .070f);
                var carry = _mount.InverseTransformDirection(_previousMount - _mount.position);
                var swing = _mount.InverseTransformDirection(_previousFacing - _mount.forward);
                var delta = Vector3.ClampMagnitude(carry * (.092f / dtVisual) + swing * .43f, .16f);
                _wake = Vector3.Lerp(_wake, delta, 1f - Mathf.Exp(-8.0f * dtVisual));
                if (_acceptShot && shots != _shot)
                {
                    _discharge = now;
                }
            }

            var age = now - _discharge;
            _pulse = reduced || age < 0d || age > .48d ? 0f :
                Mathf.Exp(-6.3f * (float)age) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, .48f, (float)age)));
            _lastTick = now;
            _previousMount = _mount.position;
            _previousFacing = _mount.forward;
            _shot = shots;
            _acceptShot = _inHand && !reduced;
        }

        // Different layered media in the same mesh: ragged filaments, volumetric
        // wisps, crystalline grit, glowing embers, and thin phase membranes.
        private enum Medium : byte { Thread, Haze, Crystal, Spark, Membrane }

        private void Filament(Vector3 from, Vector3 to, float weight, float light, bool core, float noise)
        {
            if ((to - from).sqrMagnitude <= .00005f)
            {
                return;
            }

            var a = _origin + from * _size;
            var b = _origin + to * _size;
            var cross = Vector3.Cross(b - a, _eye);
            if (cross.sqrMagnitude < .00000001f)
            {
                cross = Vector3.Cross(b - a, Vector3.up);
                if (cross.sqrMagnitude < .00000001f)
                {
                    cross = Vector3.right;
                }
            }

            var side = cross.normalized * (weight * _size);
            var ink = Ink(core, light, Medium.Thread);
            Quad(a - side, a + side, b - side, b + side, ink, new Vector4((float)Medium.Thread, noise, 0f, 0f));
        }

        private void MediumAt(Vector3 at, Vector2 size, float angle, float light, Medium form, bool core, float noise, float salt)
        {
            var planeX = Vector3.Cross(Vector3.up, _eye).normalized;
            if (planeX.sqrMagnitude < .00001f)
            {
                planeX = Vector3.right;
            }

            var planeY = Vector3.Cross(_eye, planeX).normalized;
            var tilt = Mathf.Sin(angle);
            var c = Mathf.Cos(angle);
            var right = (planeX * c + planeY * tilt) * (size.x * _size);
            var up = (planeY * c - planeX * tilt) * (size.y * _size);
            var center = _origin + at * _size;
            Quad(center - right - up, center + right - up, center - right + up, center + right + up,
                Ink(core, light, form), new Vector4((float)form, noise, salt, 0f));
        }

        private Color Ink(bool core, float light, Medium form)
        {
            var color = core ? _accent : _primary;
            var amplification = form == Medium.Haze ? 1f : .88f + _energy * .38f;
            color.a = Mathf.Clamp01(light * _opacity * amplification);
            return color;
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ink, Vector4 data)
        {
            if (_points.Count >= 2028)
            {
                return;
            }

            var index = _points.Count;
            _points.Add(a);
            _points.Add(b);
            _points.Add(c);
            _points.Add(d);
            _uv.Add(Vector2.zero);
            _uv.Add(Vector2.right);
            _uv.Add(Vector2.up);
            _uv.Add(Vector2.one);
            _ink.Add(ink);
            _ink.Add(ink);
            _ink.Add(ink);
            _ink.Add(ink);
            _shape.Add(data);
            _shape.Add(data);
            _shape.Add(data);
            _shape.Add(data);
            _indices.Add(index);
            _indices.Add(index + 1);
            _indices.Add(index + 2);
            _indices.Add(index + 2);
            _indices.Add(index + 1);
            _indices.Add(index + 3);
        }

        private static Vector3 Polar(float r, float theta, float z, float aspect = 1f) =>
            new(r * Mathf.Cos(theta), r * Mathf.Sin(theta) * aspect, z);
    }
}
