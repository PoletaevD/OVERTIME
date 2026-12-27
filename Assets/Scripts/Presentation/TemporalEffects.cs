using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Overtime
{
    internal sealed class TemporalEffects : MonoBehaviour
    {
        [SerializeField] private TemporalDirector _director;
        [SerializeField] private GravityCamera _cameraRig;
        [SerializeField] private Volume _volume;
        [SerializeField] private CanvasGroup _pulse;
        [SerializeField] private LineRenderer _playerTrace;

        // Separate inks for shadows and lit surfaces; applied by the existing URP color
        // pass, not an opaque wash over the HUD. Mid-grey is neutral for split toning.
        private static readonly Color[] Shadows = {
            new(.20f,.52f,.67f), new(.40f,.25f,.63f), new(.60f,.39f,.27f), new(.23f,.58f,.39f)
        };
        private static readonly Color[] Lights = {
            new(.46f,.65f,.73f), new(.69f,.49f,.65f), new(.76f,.60f,.43f), new(.61f,.66f,.43f)
        };

        private VolumeProfile _ownedProfile;
        private SplitToning _inks;
        private readonly Image[] _marks = new Image[16];
        private Vector4 _mix;
        private float _strength = 1f;

        private void Awake()
        {
            // Own only this upper-layer profile: room, boss, accessibility and HUD
            // settings continue to be authored independently beneath/after this pass.
            _ownedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _ownedProfile.name = "Temporal / shadow and highlight inks";
            _inks = _ownedProfile.Add<SplitToning>();
            _inks.shadows.Override(Color.gray);
            _inks.highlights.Override(Color.gray);
            _volume.profile = _ownedProfile;
            _volume.weight = 0f;
            _pulse.alpha = 0f; // retired full-screen flash
            for (int i = 0; i < _marks.Length; ++i)
            {
                int mode = i / 4, side = i % 2, row = i % 4 / 2;
                float sign = side == 0 ? 1f : -1f;
                var mark = new GameObject("Temporal edge / " + (TemporalMode)(mode + 1), typeof(RectTransform)).AddComponent<Image>();
                var rect = mark.rectTransform;
                rect.SetParent(_pulse.transform.parent, false);
                rect.SetSiblingIndex(_pulse.transform.GetSiblingIndex() + 1);
                mark.raycastTarget = false;
                mark.enabled = false;
                // Reset: paired brackets, world rewind: horizontal index bars,
                // player rewind: inward chevrons, slow: parallel slanted shutter marks.
                rect.anchorMin = rect.anchorMax = new Vector2(side, mode switch {
                    0 => row == 0 ? .25f : .75f, 1 => .48f + row * .024f,
                    2 => .5f, _ => .43f + row * .14f
                });
                rect.anchoredPosition = new Vector2(sign * (mode == 3 ? 18f : 14f), mode == 2 ? (row == 0 ? 5f : -5f) : 0f);
                rect.sizeDelta = new Vector2(mode switch { 0 => 26f, 1 => row == 0 ? 24f : 12f, 2 => 16f, _ => 22f }, 2.5f);
                rect.localRotation = Quaternion.Euler(0, 0, mode switch {
                    0 => sign * (row == 0 ? -58f : 58f), 2 => sign * (row == 0 ? -34f : 34f),
                    3 => sign * 67f, _ => 0f
                });
                _marks[i] = mark;
            }
        }

        private void LateUpdate()
        {
            var target = Vector4.zero;
            int mode = (int)_director.Mode - 1;
            if (mode >= 0) target[mode] = 1f;
            bool reduced = _cameraRig.ReducedMotion || ShiftSettings.ReduceMotion;
            float strength = reduced ? .76f : 1f;
            if (!_mix.Equals(target) || _strength != strength)
            {
                // Shared, bounded time constant. Interrupted transitions start at the
                // mixture actually on screen. Cap one-frame travel after an editor hitch.
                float gain = 1f - Mathf.Exp(-Mathf.Min(.04f, Time.unscaledDeltaTime) * (mode >= 0 ? 8f : 6.5f));
                _mix = Vector4.Lerp(_mix, target, gain);
                _strength = Mathf.Lerp(_strength, strength, gain);
                if (Mathf.Abs(_strength - strength) < .001f) _strength = strength;
                if ((_mix - target).sqrMagnitude < .000001f) _mix = target;
                Apply();
            }
            if (_playerTrace != null && _director.PlayerTimeline != null)
                _director.PresentPlayerTrace(_playerTrace);
        }

        private void Apply()
        {
            float sum = _mix.x + _mix.y + _mix.z + _mix.w;
            _volume.weight = sum * .84f * _strength;
            var shadows = Color.clear;
            var lights = Color.clear;
            for (int i = 0; i < 4; ++i)
            {
                shadows += Shadows[i] * _mix[i];
                lights += Lights[i] * _mix[i];
                var accent = ModeColor((TemporalMode)(i + 1));
                accent.a = _mix[i] * .58f * _strength;
                for (int j = 0; j < 4; ++j)
                {
                    var mark = _marks[4 * i + j];
                    mark.enabled = accent.a > .003f;
                    if (mark.enabled) mark.color = accent;
                }
            }
            // Normalized palette + single coverage weight keeps the first visible
            // frame, every interruption and the last frame continuous.
            if (sum > 0f)
            {
                _inks.shadows.value = shadows / sum;
                _inks.highlights.value = lights / sum;
            }
        }

        private void OnDisable()
        {
            _mix = Vector4.zero;
            if (_volume) _volume.weight = 0f;
            if (_pulse) _pulse.alpha = 0f;
            if (_playerTrace) _playerTrace.enabled = false;
            foreach (var mark in _marks) if (mark) mark.enabled = false;
        }

        private void OnDestroy()
        {
            foreach (var mark in _marks) if (mark) Destroy(mark.gameObject);
            if (!_ownedProfile) return;
            if (_volume) _volume.profile = null;
            foreach (var component in _ownedProfile.components) Destroy(component);
            Destroy(_ownedProfile);
        }

        internal static Color ModeColor(TemporalMode mode) => mode switch
        {
            TemporalMode.Override => new Color(.76f,.53f,1f),
            TemporalMode.Recall => new Color(1f,.62f,.32f),
            TemporalMode.BulletTime => new Color(.36f,.94f,.73f),
            _ => new Color(.44f,.83f,.91f)
        };
    }
}
