using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Overtime
{
    // The shell controls local illumination. This restrained last pass protects player
    // and hazard contrast without baking a directional room grade into every material.
    internal sealed class MeridianLuminance : MonoBehaviour
    {
        private VolumeProfile _owned;
        private MeridianVolumeMix _lookMix;
        private Volume _post;
        private VolumeProfile _previous;
        private TemporalDirector _director;
        private SectorRoute _route;
        private ColorAdjustments _print;
        private WhiteBalance _balance;
        private LiftGammaGain _levels;
        private Bloom _bloom;
        private ChromaticAberration _railFringe;
        private Vignette _frame;
        private float _deck, _reverse, _slow, _boss;

        internal static void Attach(GameObject owner, SectorRoute route, TemporalDirector director)
        {
            foreach (var volume in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (volume.name != "PP" || volume.gameObject.scene != owner.scene) continue;
                var grade = owner.AddComponent<MeridianLuminance>();
                grade._route = route;
                grade._director = director;
                grade.Bind(volume);
                break;
            }
        }

        private T Set<T>() where T : VolumeComponent
        {
            if (!_owned.TryGet<T>(out var part)) part = _owned.Add<T>();
            part.active = true;
            return part;
        }

        private void Disable<T>() where T : VolumeComponent
        {
            if (_owned.TryGet<T>(out var part)) part.active = false;
        }

        private void Bind(Volume volume)
        {
            _post = volume;
            _previous = volume.HasInstantiatedProfile() ? volume.profile : null;
            var source = _previous != null ? _previous : volume.sharedProfile;
            _owned = ScriptableObject.CreateInstance<VolumeProfile>();
            _owned.name = "MERIDIAN / two stock types";
            if (source != null)
                foreach (var item in source.components) _owned.components.Add(Instantiate(item));
            volume.profile = _owned;

            Disable<MotionBlur>();
            Disable<DepthOfField>();
            Disable<LensDistortion>();
            _railFringe = Set<ChromaticAberration>();
            _railFringe.intensity.Override(0f);
            Disable<ColorLookup>();
            Disable<FilmGrain>();
            Disable<ColorCurves>();
            Disable<ShadowsMidtonesHighlights>();
            Set<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            _print = Set<ColorAdjustments>();
            _balance = Set<WhiteBalance>();
            _levels = Set<LiftGammaGain>();
            _bloom = Set<Bloom>();
            _bloom.highQualityFiltering.Override(false);
            _bloom.threshold.Override(1.35f);
            _bloom.clamp.Override(8.0f);
            _bloom.scatter.Override(.37f);
            _frame = Set<Vignette>();
            _frame.color.Override(new Color(.055f,.075f,.105f));
            _frame.smoothness.Override(.55f);
            _frame.rounded.Override(true);
            if (Camera.main != null && Camera.main.TryGetComponent<UniversalAdditionalCameraData>(out var camera))
                camera.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            _deck = Annex ? 1f : 0f;
            Paint();
            if(gameObject.scene.name==MeridianShell.RunScene)
                _lookMix=MeridianVolumeMix.Create(transform,_post,_route);
        }

        private bool Annex => _route != null && _route.Generated && _route.ActiveRoom != null && _route.CurrentNode.Deck == 2;
        private bool Chamber => _route != null && _route.ActiveRoom != null &&
            (_route.Current.Boss != null || _route.Current.Registrar != null);

        private void LateUpdate()
        {
            float ease = 1f - Mathf.Exp(-Mathf.Min(.085f, Time.unscaledDeltaTime) * 7f);
            _deck = Mathf.Lerp(_deck, Annex ? 1f : 0f, ease);
            _boss = Mathf.Lerp(_boss, Chamber ? 1f : 0f, ease);
            var mode = _director.Mode;
            float restraint = ShiftSettings.ReduceMotion ? .32f : 1f;
            _slow = Mathf.Lerp(_slow, mode == TemporalMode.BulletTime ? restraint : 0f, ease);
            _reverse = Mathf.Lerp(_reverse, mode is TemporalMode.Reset or TemporalMode.Override or TemporalMode.Recall ? restraint : 0f, ease);
            Paint();
            var player=_director.ControlledPlayer;
            bool reduced=ShiftSettings.ReduceMotion || player && player.ReducedMotion;
            float dt=Time.timeScale>0f && player && !player.Suspended?Time.unscaledDeltaTime:0f;
            _lookMix?.Step(_route,dt,_slow,_reverse,reduced,Mathf.Lerp(13f,18f,_deck),Mathf.Lerp(-7f,-11f,_deck),
                Mathf.Lerp(8f,-4f,_deck),Mathf.Lerp(1f,5f,_deck),.26f+_boss*.055f);
        }

        private void Paint()
        {
            _print.postExposure.Override(Mathf.Lerp(.16f,.11f,_deck) + .05f * _boss);
            _print.contrast.Override(Mathf.Lerp(13f,18f,_deck) + _slow * 2f - _reverse * 4f);
            _print.saturation.Override(Mathf.Lerp(-7f,-11f,_deck) - _reverse*15f - _slow*5f);
            _balance.temperature.Override(Mathf.Lerp(8f,-4f,_deck) - _slow * 6f + _reverse * 6f);
            _balance.tint.Override(Mathf.Lerp(1f,5f,_deck) + _reverse * 5f);
            _levels.lift.Override(Vector4.Lerp(new Vector4(.988f,1f,1.023f,-.012f),
                new Vector4(.981f,.997f,1.019f,-.009f), _deck));
            _levels.gamma.Override(Vector4.Lerp(new Vector4(1.022f,1.004f,.975f,.053f),
                new Vector4(.994f,1.004f,1.012f,.063f), _deck));
            _levels.gain.Override(Vector4.Lerp(new Vector4(1.031f,1.01f,.969f,.011f),
                new Vector4(1.023f,.998f,.982f,.018f), _deck));
            _bloom.intensity.Override((.26f + _boss * .055f + _slow * .025f) * (ShiftSettings.ReduceMotion ?.81f:1f));
            _frame.intensity.Override(ShiftSettings.ReduceMotion ? .09f : .125f + _reverse * .017f);
            // PP owns a cloned runtime profile. No static profile or camera asset
            // changes, and URP's vignetted channel separation leaves centre aim clean.
            var beatImpact = _director.ControlledPlayer?.CameraRig.PhaseRailShotWeight ?? 0f;
            // Keep the existing peak fringe strength, but clear colour separation
            // ahead of the lens so the next aim read is already clean.
            _railFringe.intensity.Override(.19f * beatImpact * beatImpact);
        }

        private void OnEnable()=>_lookMix?.SetVisible(true);
        private void OnDisable()=>_lookMix?.SetVisible(false);

        private void OnDestroy()
        {
            _lookMix?.Dispose();
            _lookMix=null;
            if (_owned == null) return;
            if (_post != null && _post.HasInstantiatedProfile() && _post.profile == _owned) _post.profile = _previous;
            foreach (var item in _owned.components) if (item != null) Destroy(item);
            Destroy(_owned);
        }
    }
}
