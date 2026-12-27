using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    [DefaultExecutionOrder(10)]
    internal sealed class WeaponPresentation : MonoBehaviour
    {
        [SerializeField] private GravityMotor _motor;
        [SerializeField] private GravityCamera _cameraRig;
        [SerializeField] private Transform _movementPivot;
        [SerializeField] private Transform _swayPivot;
        [SerializeField] private Transform _recoilPivot;
        [SerializeField] private Transform _muzzleFlash;
        [SerializeField] private Renderer[] _chargeStrips;
        [SerializeField] private WeaponViewmodel[] _alternatives;

        [Header("Motion")]
        [SerializeField, Min(0f)] private float _idleSway = 0.005f;
        [SerializeField, Min(0f)] private float _movementBob = 0.033f;
        [SerializeField, Min(0f)] private float _mouseSway = 1.05f;
        [SerializeField, Min(0f)] private float _strafeLean = 6f;
        [SerializeField, Min(0f)] private float _jumpOffset = 0.055f;
        [SerializeField, Min(0f)] private float _fallOffset = 0.035f;
        [SerializeField, Min(0f)] private float _landingOffset = 0.055f;
        [SerializeField, Min(0f)] private float _gravityLean = 5f;
        [SerializeField, Range(0f, 1f)] private float _adsMotion = 0.23f;
        [SerializeField, Range(0f, 1f)] private float _adsIdleMotion = 0.25f;
        [SerializeField, Range(0f, 1f)] private float _adsLocomotion = 0.35f;
        [SerializeField, Range(0f, 1f)] private float _adsLookMotion = 0.50f;
        [SerializeField, Min(0f)] private float _adsLookRoll = 0.85f;

        private const float SpringStep = 1f / 240f;

        private readonly ViewmodelRecoil _fallbackRecoil = new();
        private readonly ReloadViewportMotion _reloadViewport = new();

        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock _chargeProperties;
        private float _glow = -1f;
        private bool _glowBoosted;
        private GameObject _primaryReceiver;
        private WeaponViewmodel _primaryViewmodel;
        private Transform _primaryModule;
        private Vector3 _primaryModuleRest;
        private WeaponViewmodel _viewmodel;
        private GameObject _beatReceiver;
        private DeadAirBeatGunDisplay _beatDisplay;
        private DeadAirCueFrame _beatCue;
        private DeadAirCassetteFrame _beatCassette;
        private DeadAirPhaseRailPose _phaseRail;
        private DeadAirR02Reflex _r02Reflex;
        private bool _showingBeatGun;
        private Transform _activeFlash;
        private WeaponId _displayedWeapon = WeaponId.Compliance;
        private float _idlePhase;
        private float _stridePhase;
        private float _strideWeight;
        private float _airOffset;
        private float _motionImpulse;
        private float _gravityImpulse;
        private Vector3 _recoilPosition;
        private Vector3 _recoilVelocity;
        private Vector3 _recoilAngles;
        private Vector3 _recoilAngularVelocity;
        private float _springCredit;
        private uint _confirmedShots;
        private PlaygroundPlayer _player;
        private CombatWeapon _weapon;
        private LegendarySkinRig _signatureFoil;
        private Camera _viewCamera;
        private Camera _worldCamera;
        private float _steadyOverlayFov;
        private bool _overlayShotLens;
        private bool _hasShotPose;
        private Ray _shotSight;
        private Pose _visualHandlingMovement, _visualHandlingRecoil;
        private Pose _rawHandlingMovement, _rawHandlingRecoil;
        private Matrix4x4 _visualHandlingDelta;
        private int _visualHandlingFrame = -1;
        private bool _visualHandlingApplied;
        private Vector3 _shotMuzzle;
        private WeaponReadout _readout;
        private WeaponModules _modules;
        private ArcFieldArt.Display _field;
        private MuzzleFlashVfx _flashVfx;
        private GlyphTracer _glyphTracer;
        private GlyphShotFrame _glyphLocal;
        private WeaponInstance _glyphInstance;
        private WeaponInstance _glyphRenderItem;
        private Matrix4x4 _glyphViewMatrix, _glyphWorldMatrix, _glyphViewProjection, _glyphWorldProjection;
        private int _glyphRenderFrame = -1;
        private DeadAirEncounter _beatTracerTarget;
        private float _resetKick;
        private bool _wasRewinding;
        private bool _actionCyclePosePending;
        private Vector2 _sway;
        private Tween _motionTween;
        private Tween _gravityTween;
        private Tween _resetTween;

        // Only dynamic viewmodel motion: the calibrated ADS socket is an alignment, not an impulse.
        internal Pose VisorMotion { get; private set; } = Pose.identity;
        internal Camera VisorCamera => _viewCamera;
        internal int VisorLayer => _muzzleFlash.gameObject.layer;
        internal uint ConfirmedShots => _confirmedShots;
        internal Transform ReloadDetachable
        {
            get
            {
                if (_showingBeatGun) return _phaseRail != null ? _phaseRail.ReloadCassette : null;
                if (_displayedWeapon == WeaponId.SeveranceMkII) return _field?.ChronoDrum;
                if (_displayedWeapon == WeaponId.Compliance)
                {
                    if (_primaryModule == null) BindComplianceReceiver();
                    return _primaryModule;
                }
                return _viewmodel != null ? _viewmodel.Module : null;
            }
        }
        internal Vector2 ScopeAimOffset { get; private set; }
        internal bool FieldSight => _modules?.Optics.Installed == true;
        private bool Fullscreen => _weapon?.AimProfile.Fullscreen == true;

        internal bool IsActionCyclePosePending(WeaponId? weapon) =>
            isActiveAndEnabled && _displayedWeapon == weapon && _actionCyclePosePending;

        private void OnEnable()
        {
            _player = GetComponentInParent<PlaygroundPlayer>();
            _weapon = _player.Combat?.Weapon;
            _viewCamera = GetComponentInParent<Camera>();
            var cameraParent = _viewCamera != null ? _viewCamera.transform.parent : null;
            _worldCamera = cameraParent != null ? cameraParent.GetComponentInParent<Camera>() : _viewCamera;
            if (_worldCamera == null)
            {
                _worldCamera = _viewCamera;
            }
            BindComplianceReceiver();
            if (_weapon != null && _viewCamera != null)
            {
                _readout ??= new WeaponReadout(_recoilPivot, _muzzleFlash.gameObject.layer);
                _readout.SetVisible(true);
                _modules ??= new WeaponModules(_recoilPivot,
                    _primaryViewmodel?.AttachmentMaterial ?? _recoilPivot.GetComponentInChildren<MeshRenderer>(true).sharedMaterial);
            }

            _field ??= new ArcFieldArt.Display(_recoilPivot);
            _chargeProperties ??= new MaterialPropertyBlock();
            _flashVfx ??= new MuzzleFlashVfx(_recoilPivot, _muzzleFlash.gameObject.layer);

            if (_displayedWeapon == WeaponId.Compliance)
            {
                _viewmodel = _primaryViewmodel;
                _activeFlash = _viewmodel != null ? _viewmodel.Flash : _muzzleFlash;
            }

            SyncViewmodel();
            if (_weapon != null)
            {
                _weapon.ShotFired += Fire;
            }
            else
            {
                _player.LegacyShotFired += Fire;
            }

            _motor.Jumped += OnJumped;
            _motor.Landed += OnLanded;
            _motor.GravityChanged += OnGravityChanged;
            RenderPipelineManager.beginCameraRendering += RefreshGlyphForRender;
            RenderPipelineManager.beginCameraRendering += BeginVisualHandling;
            RenderPipelineManager.endCameraRendering += EndVisualHandling;
        }

        private void OnDisable()
        {
            LegendarySkinRig.Release(ref _signatureFoil);
            RestorePhaseRailLens();
            RestoreReloadGeometry();
            _hasShotPose = false;
            _actionCyclePosePending = false;
            ScopeAimOffset = Vector2.zero;
            _flashVfx?.Clear();
            RenderPipelineManager.beginCameraRendering -= RefreshGlyphForRender;
            RenderPipelineManager.beginCameraRendering -= BeginVisualHandling;
            RenderPipelineManager.endCameraRendering -= EndVisualHandling;
            RestoreVisualHandling();
            _visualHandlingFrame = -1;
            _glyphRenderFrame = -1;
            _glyphInstance = _glyphRenderItem = null;
            _glyphTracer?.Hide();
            _viewmodel?.SetScopeView(false);
            _modules?.Equip(null);
            _readout?.SetVisible(false);
            if (_weapon != null)
            {
                _weapon.ShotFired -= Fire;
            }
            else
            {
                _player.LegacyShotFired -= Fire;
            }

            _motor.Jumped -= OnJumped;
            _motor.Landed -= OnLanded;
            _motor.GravityChanged -= OnGravityChanged;
            SetChargeGlow(0f, false);
            _motionTween?.Kill();
            _gravityTween?.Kill();
            _resetTween?.Kill();
            _resetKick = 0f;
            _wasRewinding = false;
            _motionImpulse = 0f;
            _gravityImpulse = 0f;
            ClearRecoil();
        }

        private void OnDestroy()
        {
            _flashVfx?.Dispose();
            _glyphTracer?.Dispose();
        }

        private void LateUpdate()
        {
            RestoreVisualHandling();
            _visualHandlingFrame = -1;
            _reloadViewport.Restore();
            if (_cameraRig.IsRewinding != _wasRewinding)
            {
                _wasRewinding = _cameraRig.IsRewinding;
                SyncTemporalMotion();
            }

            SyncViewmodel();
            MatchPhaseRailLens();
            var item = _weapon?.Instance(_weapon.ActiveSlot);
            _modules?.Equip(item, firstPerson: true, nativeModel: _viewmodel != null ? _viewmodel.transform : null, beat: _showingBeatGun);
            var showModules = !Fullscreen || DeadlineScope.Blend(_weapon.AimBlend) < 0.68f;
            var charge = _weapon?.ChargeProgress ?? 0f;
            var flashing = _flashVfx.IsFlashing;
            _modules?.PresentOptics(showModules);
            _field.Present(item, charge, _cameraRig.ReducedMotion || _cameraRig.IsRewinding, !showModules);
            _field.PresentChrono(_weapon, _cameraRig.ReducedMotion || _cameraRig.IsRewinding);
            var energized = _weapon?.LastShotBoosted == true && flashing;
            var discharge = _displayedWeapon == WeaponId.Deadline
                ? (flashing ? 1f : Mathf.Clamp01(-_recoilPosition.z * 8f) * 0.65f)
                : 0f;
            SetChargeGlow(Mathf.Max(charge, discharge), _weapon?.HasQueuedBoost == true || energized);
            var deltaTime = Time.unscaledDeltaTime;
            var heavy = _displayedWeapon is WeaponId.Termination or WeaponId.Deadline or WeaponId.Restructuring or WeaponId.Overtime or WeaponId.SeveranceMkII;
            var blend = 1f - Mathf.Exp(-deltaTime * (heavy ? 6.8f : 9f));
            var aim = _weapon?.AimBlend ?? 0f;
            _modules?.Optics.SetAim(aim);
            if (_showingBeatGun && _beatReceiver != null)
            {
                _phaseRail?.Present(_beatCassette, _beatCue, _cameraRig.ReducedMotion);
                if (_phaseRail == null)
                    _beatReceiver.transform.localPosition = new Vector3(.012f + .038f * aim, -.018f - .016f * aim, -.025f + .01f * aim);
            }
            var aimTuning = _weapon?.ActiveDefinition?.Aim;
            var motionScale = _cameraRig.ReducedMotion ? 0.25f : 1f;
            var motion = motionScale * Mathf.Lerp(1f, _adsMotion, aim);
            var idleMotion = motionScale * Mathf.Lerp(1f, _adsIdleMotion, aim);
            var locomotion = motion * Mathf.Lerp(1f, _adsLocomotion, aim);
            _strideWeight = Mathf.Lerp(_strideWeight, _cameraRig.MovementWeight, 1f - Mathf.Exp(-deltaTime * 5f));
            _stridePhase = Mathf.Repeat(_stridePhase + deltaTime * Mathf.Lerp(5f, 16f, _motor.SpeedRatio) * 0.62f, Mathf.PI * 2f);
            var phase = _stridePhase;
            _idlePhase = Mathf.Repeat(_idlePhase + deltaTime * 1.25f, Mathf.PI * 2f);

            var idle = new Vector3(Mathf.Cos(_idlePhase), Mathf.Sin(_idlePhase), 0f) * _idleSway;
            var bob = new Vector3(Mathf.Sin(phase), Mathf.Cos(phase * 2f) * 0.65f, 0f) * (1.65f * _movementBob * _strideWeight);
            var fall = _motor.Grounded ? 0f : _fallOffset * Mathf.Clamp01(Vector3.Dot(-_motor.Up, _motor.Velocity) / 8f);
            _airOffset = Mathf.Lerp(_airOffset, fall, blend);
            var aimedPose = DOVirtual.EasedValue(0f, 1f, aim, Ease.InOutSine);
            if (_showingBeatGun && _beatReceiver != null) _phaseRail?.PlaceViewmodel(aim, aimedPose);
            var calibrated = (FieldSight || _viewmodel?.AimSocket != null || aimTuning?.HasSight == true) && _viewCamera != null;
            var motionPosition = idleMotion * idle + locomotion * (bob + Vector3.up * (_airOffset + _motionImpulse));
            var strideAngles = new Vector2(Mathf.Cos(phase * 2f) * 1.4f, -Mathf.Sin(phase) * 1.2f) * (_strideWeight * aimedPose);
            var motionRotation = Quaternion.Euler(
                idleMotion * Mathf.Sin(_idlePhase) * 0.35f + locomotion * (strideAngles.x + _motionImpulse * 30f),
                locomotion * strideAngles.y,
                locomotion * (-_cameraRig.Lateral * _strafeLean + _gravityImpulse));

            // The authored pose still runs at the simulation sample. The alternate
            // pose below is only a displayed transform in the weapon overlay camera.
            var visualHandling = default(WeaponHandlingRenderClock.Sample);
            var useVisualHandling = _displayedWeapon == WeaponId.Directive && !_showingBeatGun &&
                item?.HasGlyph == true && _worldCamera != null && _viewCamera != null && _worldCamera != _viewCamera &&
                _player.TryReadWeaponHandlingRender(out visualHandling) &&
                (Mathf.Abs(visualHandling.Aim - aim) > 0.00001f ||
                 Mathf.Abs(visualHandling.Reload - (_weapon?.ReloadProgress ?? 0f)) > 0.00001f);
            var visualMovement = default(Pose);
            if (calibrated && (aimedPose > 0f || useVisualHandling && visualHandling.Aim > 0f))
            {
                var alignment = ResolveAlignment(aimTuning);
                if (aimedPose > 0f)
                    SetPose(_movementPivot, CalibratedPose(alignment, aimedPose, motionPosition, motionRotation));
                else
                    _movementPivot.SetLocalPositionAndRotation(motionPosition,
                        Quaternion.Slerp(Quaternion.identity, aimTuning?.Rotation ?? Quaternion.identity, aim) * motionRotation);
                if (useVisualHandling)
                    visualMovement = CalibratedPose(alignment,
                        DOVirtual.EasedValue(0f, 1f, visualHandling.Aim, Ease.InOutSine), motionPosition, motionRotation);
            }
            else
            {
                _movementPivot.SetLocalPositionAndRotation(motionPosition + (aimTuning?.Position ?? Vector3.zero) * aimedPose,
                    Quaternion.Slerp(Quaternion.identity, aimTuning?.Rotation ?? Quaternion.identity, aim) * motionRotation);
                if (useVisualHandling)
                    visualMovement = new Pose(motionPosition + (aimTuning?.Position ?? Vector3.zero) *
                        DOVirtual.EasedValue(0f, 1f, visualHandling.Aim, Ease.InOutSine),
                        Quaternion.Slerp(Quaternion.identity, aimTuning?.Rotation ?? Quaternion.identity, visualHandling.Aim) * motionRotation);
            }

            _sway = Vector2.Lerp(_sway, Vector2.ClampMagnitude(_cameraRig.LookDelta * (1.22f * _mouseSway) / Mathf.Max(deltaTime * 60f, 0.3f), 7f), blend);
            var lookMotion = motionScale * Mathf.Lerp(1f, _adsLookMotion, aim);
            var lookRoll = -_sway.x * _adsLookRoll * aim;
            _swayPivot.localPosition = new Vector3(-_sway.x, -_sway.y, 0f) * (0.0045f * lookMotion);
            _swayPivot.localRotation = Quaternion.Euler(_sway.y * lookMotion, -_sway.x * lookMotion, lookRoll * lookMotion);
            var temporal = _cameraRig.ReducedMotion ? 0f : _resetKick;
            var reload = _weapon?.ReloadProgress ?? 0f;
            var switchProgress = _weapon?.SwitchProgress ?? 0f;
            var knife = _player.Combat?.Knife;
            var melee = knife?.Active == true ? ActionDip(knife.Progress, 0.10f, 0.72f) : 0f;
            var actionCycle = UsesActionCycle;
            var cycling = actionCycle && _weapon.IsCycling;
            var cycleProgress = cycling ? _weapon.ActionCycleProgress : 0f;
            if (_actionCyclePosePending && !cycling)
            {
                ClearRecoil();
            }

            var reloadPose = ActionDip(reload, 0.28f, 0.72f);
            var directive = _displayedWeapon == WeaponId.Directive && _viewmodel != null;
            var directiveBrace = directive ? ActionDip(reload, 0.24f, 0.88f) : 0f;
            var reloadDip = directive ? 0f : reloadPose * motion;
            var animatedReload = _viewmodel?.HasReloadAnimation == true;
            var terminationReload = animatedReload && _displayedWeapon == WeaponId.Termination;
            var deadlineReload = animatedReload && _displayedWeapon == WeaponId.Deadline;
            var fieldReload = ArcFieldArt.Supports(_displayedWeapon) || _displayedWeapon == WeaponId.SeveranceMkII;
            var action = Mathf.Max(melee, Mathf.Max(animatedReload || fieldReload ? 0f : reloadDip, ActionDip(switchProgress, 0.5f, 0.5f) * motion));
            var servicePose = animatedReload ? (terminationReload ? reloadPose : reloadDip) : 0f;
            var moduleMotion = directive
                ? ActionDip(Mathf.InverseLerp(0.12f, 0.88f, reload), 0.35f, 0.60f)
                : ActionDip(reload, 0.48f, 0.55f) * motion;
            if (_viewmodel != null)
            {
                _viewmodel.PresentReload(_weapon?.IsReloading == true, reload, moduleMotion);
            }
            else if (_primaryModule != null)
            {
                _primaryModule.localPosition = _primaryModuleRest + new Vector3(0.014f, -0.14f, -0.043f) * moduleMotion;
            }

            var style = _weapon?.ActiveDefinition?.VisualRecoil ?? _fallbackRecoil;
            _springCredit += Mathf.Min(deltaTime, 0.1f);
            while (_springCredit >= SpringStep)
            {
                style.Advance(SpringStep, ref _recoilPosition, ref _recoilVelocity, ref _recoilAngles, ref _recoilAngularVelocity);
                _springCredit -= SpringStep;
            }

            if (actionCycle)
            {
                _viewmodel?.PresentActionCycle(cycleProgress);
            }
            else
            {
                _viewmodel?.AdvanceSlide(deltaTime);
            }

            var recoilWeight = (_cameraRig.ReducedMotion ? 0.25f : 1f) * Mathf.Lerp(1.18f, 0.82f, aim);
            recoilWeight *= Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.72f, 1f, cycleProgress));
            var vibration = new Vector3(Mathf.Sin(Time.unscaledTime * 119f), Mathf.Cos(Time.unscaledTime * 103f), 0f) * (charge * motion * 0.0022f);
            var servicePosition = new Vector3(-0.08f, -0.085f, 0.18f) * servicePose;
            var serviceAngles = new Vector3(9f, -13f, -24f) * servicePose;
            if (directiveBrace > 0f)
            {
                DirectiveService(reload, directiveBrace, out servicePosition, out serviceAngles);
            }
            else if (_displayedWeapon == WeaponId.SeveranceMkII)
            {
                // Separate the unlock, exchange and lock poses. The short seat
                // impulse follows the same normalized clock as the loading chime.
                var brace = ActionDip(reload, 0.21f, 0.92f);
                var exchange = ActionDip(Mathf.InverseLerp(0.17f, 0.87f, reload), 0.34f, 0.67f);
                var register = ActionDip(Mathf.InverseLerp(0.40f, 0.79f, reload), 0.49f, 0.66f);
                var seat = ActionDip(Mathf.InverseLerp(0.81f, 0.95f, reload), 0.52f, 0.53f);
                var handling = _cameraRig.ReducedMotion ? 0.48f : 1f;
                servicePosition = (new Vector3(-0.09f, 0.135f, 0.16f) * brace + new Vector3(-0.032f, 0.024f, -0.02f) * exchange
                    + new Vector3(0.025f, -0.014f, 0.028f) * register + new Vector3(0.01f, -0.027f, -0.035f) * seat) * handling;
                serviceAngles = (new Vector3(-7f, -14f, -24f) * brace + new Vector3(-5f, -9f, -12f) * exchange
                    + new Vector3(6f, 9f, 11f) * register + new Vector3(5f, -5f, 8f) * seat) * handling;
            }
            else if (fieldReload)
            {
                // Cant the instrument so its independent element and time layers stay visible during the exchange.
                var brace = ActionDip(reload, 0.23f, 0.82f);
                var seat = ActionDip(Mathf.InverseLerp(0.7f, 0.94f, reload), 0.35f, 0.55f);
                var handling = _cameraRig.ReducedMotion ? 0.5f : 1f;
                servicePosition = (new Vector3(-0.109f, 0.141f, 0.139f) * brace + new Vector3(0f, -0.024f, 0.018f) * seat) * handling;
                serviceAngles = (new Vector3(-6f, -18f, -28f) * brace + new Vector3(4f, -3f, 7f) * seat) * handling;
            }
            else if (terminationReload)
            {
                var release = ActionDip(Mathf.InverseLerp(0.16f, 0.53f, reload), 0.50f, 0.67f);
                var insert = ActionDip(Mathf.InverseLerp(0.59f, 0.91f, reload), 0.51f, 0.62f);
                var seat = ActionDip(Mathf.InverseLerp(0.87f, 0.99f, reload), 0.24f, 0.38f);
                var handlingMotion = _cameraRig.ReducedMotion ? 0.55f : 1f;
                servicePosition = new Vector3(-0.12f, 0.147f, 0.13f) * servicePose
                    + new Vector3(0.025f * insert, -0.014f * release - 0.018f * seat, 0.022f * insert) * handlingMotion;
                serviceAngles = (new Vector3(-12f, -15f, -21f) * servicePose
                    + new Vector3(-2f * release + 4f * insert + 4f * seat, -4f * release + 3f * insert, -6f * release + 9f * insert))
                    * handlingMotion;
            }
            else if (deadlineReload)
            {
                var brace = ActionDip(reload, 0.23f, 0.80f);
                var release = ActionDip(Mathf.InverseLerp(0.13f, 0.48f, reload), 0.47f, 0.59f);
                var insert = ActionDip(Mathf.InverseLerp(0.56f, 0.88f, reload), 0.55f, 0.70f);
                var seat = ActionDip(Mathf.InverseLerp(0.84f, 0.98f, reload), 0.30f, 0.45f);
                var handling = _cameraRig.ReducedMotion ? 0.65f : 1f;
                servicePosition = (new Vector3(-0.12f, 0.19f, 0.13f) * brace
                    + new Vector3(0.025f * insert, 0.021f * release + 0.018f * insert - 0.024f * seat, 0.025f * insert)) * handling;
                serviceAngles = (new Vector3(-14f, -18f, -22f) * brace
                    + new Vector3(-4f * release + 4f * insert + 5f * seat, -5f * release + 5f * insert, -6f * release + 9f * insert)) * handling;
            }

            _recoilPivot.localPosition = _recoilPosition * recoilWeight + Vector3.back * (temporal * 0.035f) + Vector3.down * (action * 0.27f) + vibration
                + servicePosition;
            var rawRecoilAngles = _recoilAngles * recoilWeight + new Vector3(temporal * 4f + action * 28f, -action * 9f, action * 7f)
                + serviceAngles;
            _recoilPivot.localRotation = Quaternion.Euler(rawRecoilAngles);
            if (actionCycle)
            {
                var lift = ActionDip(cycleProgress, 0.29f, 0.72f) * (_cameraRig.ReducedMotion ? 0.5f : 1f);
                // The MK II handling lift exposes the mechanism in hip view.
                // Keep it out of an engaged optic; drum motion and real recoil
                // remain separate and continue through the locked cycle.
                if (_displayedWeapon == WeaponId.SeveranceMkII)
                {
                    // A small vertical mechanism reset; yaw/roll already come from the signed shot impulse.
                    // A second, fixed rifle-style side flourish made every hip shot swing left for half a second.
                    var settle = lift * (1f - aimedPose);
                    _recoilPivot.localPosition += new Vector3(0f, .013f, -.011f) * settle;
                    _recoilPivot.localRotation *= Quaternion.Euler(-2.2f * settle, 0f, 0f);
                    lift = 0f;
                }
                _recoilPivot.localPosition += new Vector3(-0.035f, 0.095f, -0.025f) * lift;
                _recoilPivot.localRotation *= Quaternion.Euler(new Vector3(-10f, -22f, -18f) * lift);
            }

            if (directiveBrace > 0f)
            {
                var exchange = ActionDip(Mathf.InverseLerp(0.22f, 0.82f, reload), 0.31f, 0.64f);
                _viewmodel.FrameReloadExchange(_viewCamera, _recoilPivot, directiveBrace, exchange);
            }
            else if (deadlineReload)
            {
                var exit = Mathf.InverseLerp(0.30f, 0.48f, reload);
                var enter = Mathf.InverseLerp(0.73f, 0.56f, reload);
                _viewmodel.PresentModuleOffscreen(_viewCamera, Mathf.SmoothStep(0f, 1f, Mathf.Min(exit, enter)));
            }

            var serviceActive = _showingBeatGun ? _beatCassette.Active && _beatCassette.Reloading : _weapon?.IsReloading == true;
            if (serviceActive)
            {
                var progress = _showingBeatGun ? _beatCassette.ReloadProgress : reload;
                _reloadViewport.Apply(_viewCamera, ReloadDetachable,
                    ReloadViewportMotion.Weight(_displayedWeapon, _showingBeatGun, progress));
            }

            // The borrowed R02 optic aligns to the real aim point without feeding
            // that cosmetic projection back into the gameplay ray or beat judge.
            if (_showingBeatGun && _r02Reflex != null && _worldCamera != null && _viewCamera != null)
            {
                _beatDisplay?.SetFocus(aimedPose);
                var onAim = _worldCamera.WorldToViewportPoint(_player.AimRay.GetPoint(40f));
                if (onAim.z > 0f)
                    _r02Reflex.Present(_viewCamera, new Vector2(onAim.x,onAim.y), aimedPose,
                        _beatCassette.Reloading || _player.Suspended || Time.timeScale <= 0f, _beatCassette.Reloading);
            }

            if (useVisualHandling)
            {
                // Approximate only the measured dominant receiver service pose.
                // The authored module/viewport/cycle and sound state remains raw.
                var visualBrace = ActionDip(visualHandling.Reload, 0.24f, 0.88f);
                DirectiveService(visualHandling.Reload, visualBrace, out var visualService, out var visualAngles);
                var visualRecoil = new Pose(_recoilPivot.localPosition + visualService - servicePosition,
                    Quaternion.Euler(rawRecoilAngles + visualAngles - serviceAngles));
                PrepareVisualHandling(visualMovement, visualRecoil);
            }
            var service = useVisualHandling ? _visualHandlingRecoil : ReadPose(_recoilPivot);
            VisorMotion = new Pose(motionPosition + _swayPivot.localPosition + service.position,
                motionRotation * _swayPivot.localRotation * service.rotation);
            CacheShotPose(aimTuning, calibrated ? aimedPose : 0f);
            SealGlyphFrame(item);
            // Simulation can run several ticks before the finished pose is applied here.
            _actionCyclePosePending = cycling;
            if (_player?.Suspended == true || Time.timeScale <= 0f) _flashVfx.Clear();
            else _flashVfx.Present(_viewCamera, Time.unscaledTimeAsDouble);
            var restrainedFx = _cameraRig.ReducedMotion || _cameraRig.IsRewinding || _player.Suspended || Time.timeScale <= 0f;
            _modules?.PresentEffects(_activeFlash, _viewCamera, _player.CosmeticWorldTime, aim,
                flashing ? .55f : charge * .65f, restrainedFx, showModules, _confirmedShots);
            _readout?.Present(_weapon, _viewCamera, _cameraRig.ReducedMotion || _cameraRig.IsRewinding);
            _viewmodel?.SetScopeView(!showModules);
            LegendarySkinRig.Held(ref _signatureFoil, _viewmodel != null ? _viewmodel.transform : _primaryReceiver?.transform,
                _showingBeatGun ? null : item, _weapon, _viewCamera, _player.CosmeticWorldTime, _confirmedShots, restrainedFx, showModules);
        }

        internal void SetBeatTracerTarget(DeadAirEncounter encounter) => _beatTracerTarget = encounter;

        private Transform _beatGlyphRail;

        // A world-only lens pulse would bend the projected off-axis GLYPH.
        // Match the tangent-plane scale before calibrating either camera so
        // their rendered zoom breathes together without changing the aim ray.
        private void MatchPhaseRailLens()
        {
            var scale = _cameraRig.PhaseRailLensScale;
            if (!_showingBeatGun || scale <= 1f || _viewCamera == null || _viewCamera == _worldCamera)
            {
                RestorePhaseRailLens();
                return;
            }

            if (!_overlayShotLens)
            {
                _steadyOverlayFov = _viewCamera.fieldOfView;
                _overlayShotLens = true;
            }
            _viewCamera.fieldOfView = 2f * Mathf.Rad2Deg *
                Mathf.Atan(Mathf.Tan(_steadyOverlayFov * Mathf.Deg2Rad * .5f) * scale);
        }

        private void RestorePhaseRailLens()
        {
            if (!_overlayShotLens) return;
            if (_viewCamera != null) _viewCamera.fieldOfView = _steadyOverlayFov;
            _overlayShotLens = false;
        }

        private void SealGlyphFrame(WeaponInstance item)
        {
            _glyphRenderFrame = -1;
            if (item?.HasGlyph != true || !_hasShotPose || _player.Suspended || Time.timeScale <= 0f ||
                _worldCamera == null || _viewCamera == null)
            {
                _glyphRenderItem = _glyphInstance = null;
                _glyphTracer?.Hide();
                return;
            }

            // After camera and all weapon pivots/lens/reload: save the pose
            // that a shot triggered in the next simulation update can use.
            _glyphRenderItem = item;
            _glyphRenderFrame = Time.frameCount;
            SampleGlyphProjection();
        }

        private void SampleGlyphProjection()
        {
            _glyphViewMatrix = _viewCamera.worldToCameraMatrix;
            _glyphWorldMatrix = _worldCamera.worldToCameraMatrix;
            _glyphViewProjection = _viewCamera.projectionMatrix;
            _glyphWorldProjection = _worldCamera.projectionMatrix;
            CacheGlyphPose(_glyphRenderItem);
            PresentGlyphTracer();
        }

        private void RefreshGlyphForRender(ScriptableRenderContext context, Camera camera)
        {
            // Normally LateUpdate has the final matrices. If a render-side
            // camera override ran later, refresh only this live player view,
            // once per actual matrix change, before the world beam is culled.
            if (camera != _worldCamera || _glyphRenderFrame != Time.frameCount || _glyphRenderItem == null ||
                _viewCamera == null || !_hasShotPose) return;
            if (_glyphViewMatrix.Equals(_viewCamera.worldToCameraMatrix) &&
                _glyphWorldMatrix.Equals(camera.worldToCameraMatrix) &&
                _glyphViewProjection.Equals(_viewCamera.projectionMatrix) &&
                _glyphWorldProjection.Equals(camera.projectionMatrix)) return;

            SampleGlyphProjection();
        }

        private void CacheGlyphPose(WeaponInstance item)
        {
            _glyphInstance = null;
            var aperture = _modules?.GlyphAperture;
            if (!_hasShotPose || item?.HasGlyph != true || aperture == null || _viewCamera == null) return;
            if (_showingBeatGun && _beatReceiver != null)
                GlyphModule.FollowBeatRail(aperture, _beatGlyphRail);
            var socket = GlyphModule.Frame(aperture);
            if (socket == null) return;

            // Convert both points through the view and world cameras. ADS can put
            // the two cameras at different FOVs; a raw world-space axis is wrong.
            var start = ProjectIntoWorld(aperture.position);
            var forward = ProjectIntoWorld(aperture.position + socket.forward * .50f) - start;
            if (forward.sqrMagnitude < .00001f) return;
            if (!GlyphShotFrame.Capture(_player.AimRay, _player.AimUp, start, forward, out _glyphLocal)) return;
            _glyphInstance = item;
        }

        internal bool TrySampleGlyph(in Ray view, Vector3 up, out Ray aim, out Vector3 start)
        {
            aim = view;
            start = default;
            if (_glyphInstance == null || _weapon?.Instance(_weapon.ActiveSlot) != _glyphInstance) return false;
            _glyphLocal.Along(view, up, out aim, out start);
            return true;
        }

        private void PresentGlyphTracer()
        {
            if (_player.Suspended || Time.timeScale <= 0f ||
                !TrySampleGlyph(_player.AimRay, _player.AimUp, out var aim, out var start))
            {
                _glyphTracer?.Hide();
                return;
            }

            var end = aim.GetPoint(GlyphModule.HeldRange);
            var surface = _showingBeatGun && _beatTracerTarget != null && _beatTracerTarget.Active
                ? _beatTracerTarget.TraceBeatGlyph(aim, out end)
                : _weapon.TraceHeldGlyph(_player.Projectiles, aim, out end);
            // Paint the physical simulated contact. Only the rendered beginning
            // comes from the displayed hardware. Near cover stays fully raw to
            // preserve the existing no-backwards-shaft and clipped muzzle rules.
            if (_visualHandlingFrame == Time.frameCount && _modules?.GlyphAperture is { } visualAperture)
            {
                var displayStart = ProjectIntoWorld(_visualHandlingDelta.MultiplyPoint3x4(visualAperture.position));
                if (surface && Vector3.Dot(end-start, aim.direction) < .9f ||
                    (displayStart-start).sqrMagnitude > .0025f ||
                    Vector3.Dot(end-displayStart,aim.direction) <= .05f)
                    _visualHandlingFrame = -1;
                else
                    start = displayStart;
            }
            _glyphTracer ??= new GlyphTracer(_player.transform);
            _glyphTracer.Present(start, end, aim.direction, _worldCamera.transform.right, surface);
        }

        private static void SetPose(Transform pivot, in Pose pose) =>
            pivot.SetLocalPositionAndRotation(pose.position, pose.rotation);

        private static Pose ReadPose(Transform pivot) => new Pose(pivot.localPosition,pivot.localRotation);

        private static Matrix4x4 PreviewDelta(Transform pivot, in Pose pose) =>
            pivot.parent.localToWorldMatrix * Matrix4x4.TRS(pose.position,pose.rotation,pivot.localScale) * pivot.worldToLocalMatrix;

        private void PrepareVisualHandling(in Pose movement, in Pose recoil)
        {
            _visualHandlingMovement = movement;
            _visualHandlingRecoil = recoil;
            _visualHandlingDelta = PreviewDelta(_movementPivot, movement) * PreviewDelta(_recoilPivot, recoil);
            _visualHandlingFrame = Time.frameCount;
        }

        private void BeginVisualHandling(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _viewCamera || camera == _worldCamera || _visualHandlingFrame != Time.frameCount ||
                _visualHandlingApplied || !_hasShotPose)
                return;
            _rawHandlingMovement = ReadPose(_movementPivot);
            _rawHandlingRecoil = ReadPose(_recoilPivot);
            SetPose(_movementPivot, _visualHandlingMovement);
            SetPose(_recoilPivot, _visualHandlingRecoil);
            _visualHandlingApplied = true;
        }

        private void EndVisualHandling(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _viewCamera) RestoreVisualHandling();
        }

        private void RestoreVisualHandling()
        {
            if (!_visualHandlingApplied) return;
            if (_movementPivot != null) SetPose(_movementPivot, _rawHandlingMovement);
            if (_recoilPivot != null) SetPose(_recoilPivot, _rawHandlingRecoil);
            _visualHandlingApplied = false;
        }

        private void DirectiveService(float reload,float brace,out Vector3 position,out Vector3 angles)
        {
            var exchangePose = ActionDip(Mathf.InverseLerp(0.27f, 0.79f, reload), 0.40f, 0.60f);
            var seat = ActionDip(Mathf.InverseLerp(0.77f, 0.95f, reload), 0.44f, 0.56f);
            var handling = _cameraRig.ReducedMotion ? 0.6f : 1f;
            position = new Vector3(-0.14f, 0.17f, 0.10f) * brace
                + (new Vector3(-0.018f, 0.016f, 0f) * exchangePose
                    + new Vector3(0.012f, -0.021f, 0.022f) * seat) * handling;
            angles = (new Vector3(-10f, -19f, -27f) * brace
                + new Vector3(3f, -5f, -7f) * exchangePose
                + new Vector3(6f, 3f, 4f) * seat) * handling;
        }

        private static Pose CalibratedPose(in Pose alignment, float weight, Vector3 motionPosition, Quaternion motionRotation)
            => new Pose(alignment.position * weight + motionPosition,
                motionRotation * Quaternion.Slerp(Quaternion.identity, alignment.rotation, weight));

        private Pose ResolveAlignment(WeaponAimTuning tuning)
        {
            // Calibrate the neutral pose in recoil-pivot space, before adding sway, slide travel and kick.
            var frame = _viewmodel != null ? _viewmodel.transform : _recoilPivot;
            var field = FieldSight;
            var localRear = field ? _modules.Optics.Centre : _recoilPivot.InverseTransformPoint(frame.TransformPoint(tuning.RearSight));
            var localFront = field ? _modules.Optics.Forward : _recoilPivot.InverseTransformPoint(frame.TransformPoint(tuning.FrontSight));
            var relief = field ? _modules.Optics.Relief : tuning.EyeRelief;
            if (!field && _viewmodel?.AimSocket is { } aim)
            {
                localRear = _recoilPivot.InverseTransformPoint(aim.position);
                localFront = _viewmodel.FrontSight != null
                    ? _recoilPivot.InverseTransformPoint(_viewmodel.FrontSight.position)
                    : localRear + _recoilPivot.InverseTransformDirection(aim.forward) * .14f;
                relief = _viewmodel.AimRelief;
            }
            var sightRotation = Quaternion.LookRotation(localFront - localRear, Vector3.up);
            var camera = _viewCamera.transform;
            var parent = _movementPivot.parent;
            var rotation = Quaternion.Inverse(parent.rotation) * camera.rotation * Quaternion.Inverse(sightRotation);
            var position = parent.InverseTransformPoint(camera.position + camera.forward * relief) - rotation * localRear;
            return new Pose(position,rotation);
        }

        internal void SightPoints(WeaponAimTuning tuning, out Vector3 rear, out Vector3 front)
        {
            var frame = _viewmodel != null ? _viewmodel.transform : _recoilPivot;
            if (FieldSight)
            {
                rear = _recoilPivot.TransformPoint(_modules.Optics.Centre);
                front = _recoilPivot.TransformPoint(_modules.Optics.Forward);
                return;
            }

            if (_viewmodel?.AimSocket is { } aim)
            {
                rear = aim.position;
                front = _viewmodel.FrontSight != null ? _viewmodel.FrontSight.position : rear + aim.forward * .14f;
                return;
            }

            var slide = _viewmodel != null && !UsesActionCycle ? _viewmodel.SlideOffset : Vector3.zero;
            rear = frame.TransformPoint(tuning.RearSight) + slide;
            front = frame.TransformPoint(tuning.FrontSight) + slide;
        }

        private void CacheShotPose(WeaponAimTuning tuning, float sightWeight)
        {
            _hasShotPose = _worldCamera != null && _activeFlash != null;
            ScopeAimOffset = Vector2.zero;
            if (!_hasShotPose)
            {
                return;
            }

            var worldView = _worldCamera.transform;
            var aimFrame = Quaternion.Inverse(Quaternion.LookRotation(_cameraRig.AimRay.direction, _cameraRig.AimUp));
            _shotMuzzle = aimFrame * (ProjectIntoWorld(_activeFlash.position) - worldView.position);
            _shotSight = new Ray(Vector3.zero, Vector3.forward);
            if (sightWeight <= 0f)
            {
                return;
            }

            SightPoints(tuning, out var rear, out var front);
            var worldRear = ProjectIntoWorld(rear);
            var worldFront = ProjectIntoWorld(front);
            var direction = aimFrame * (worldFront - worldRear).normalized;
            if (direction.z <= 0.001f)
            {
                return;
            }

            var sightDirection = Vector3.Slerp(Vector3.forward, direction, sightWeight);
            var origin = Vector3.zero;
            if (Fullscreen || FieldSight)
            {
                var point = _worldCamera.WorldToViewportPoint(worldView.position + Quaternion.Inverse(aimFrame) * sightDirection);
                ScopeAimOffset = (Vector2)point - Vector2.one * 0.5f;
            }

            if (!Fullscreen)
            {
                // Extend the sight line back to eye depth so close cover still intercepts the shot.
                var localRear = aimFrame * (worldRear - worldView.position);
                origin = (localRear - direction * (localRear.z / direction.z)) * sightWeight;
            }

            _shotSight = new Ray(origin, sightDirection);
        }

        private Vector3 ProjectIntoWorld(Vector3 viewmodelPoint) =>
            _worldCamera.ViewportToWorldPoint(_viewCamera.WorldToViewportPoint(viewmodelPoint));

        internal void SetBeatCue(in DeadAirCueFrame frame)
        {
            _beatCue = frame;
            _beatDisplay?.Present(frame, _beatCassette);
        }

        internal void SetPhaseRail(in DeadAirCueFrame frame, in DeadAirCassetteFrame cassette)
        {
            _beatCassette = cassette;
            SetBeatCue(frame);
        }

        // Cosmetic only: project the actual long viewmodel into the world camera.
        // Never rotate or translate the player's aim/collision ray to match the weapon.
        internal Vector3? SampleBeatMuzzle(Ray aim, Vector3 up)
        {
            if (!_showingBeatGun || !_hasShotPose) return null;
            return aim.origin + Quaternion.LookRotation(aim.direction, up) * _shotMuzzle;
        }

        internal Vector3? SampleShot(WeaponId weapon, ref Ray aim, Vector3 aimUp)
        {
            if (!_hasShotPose || _displayedWeapon != weapon)
            {
                return null;
            }

            // Keep the visible weapon offset while applying the current simulation tick's look and recoil.
            var frame = Quaternion.LookRotation(aim.direction, aimUp);
            var muzzle = aim.origin + frame * _shotMuzzle;
            if (TrySampleGlyph(aim, aimUp, out var glyphAim, out _))
                aim = glyphAim;
            else
                aim = ShotSight(aim, frame);
            return muzzle;
        }

        // Unmodified weapons retain the existing eye-origin / ADS sight solve.
        private Ray ShotSight(Ray aim, Quaternion frame) =>
            new Ray(aim.origin + frame * _shotSight.origin, frame * _shotSight.direction);

        private float ActionDip(float progress, float downEnd, float upStart)
        {
            var dip = Mathf.Min(progress / downEnd, (1f - progress) / (1f - upStart));
            return DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01(dip), Ease.InOutSine);
        }

        private void BindComplianceReceiver()
        {
            if (_primaryReceiver == null && _recoilPivot != null)
            {
                var direct = _recoilPivot.Find("ARC-01 Receiver");
                if (direct != null) _primaryReceiver = direct.gameObject;
                else
                {
                    foreach (var t in _recoilPivot.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name != "ARC-01 Receiver") continue;
                        _primaryReceiver = t.gameObject;
                        break;
                    }
                }
            }

            if (_primaryReceiver == null) return;
            if (_primaryViewmodel == null) _primaryViewmodel = _primaryReceiver.GetComponent<WeaponViewmodel>();
            if (_primaryModule != null) return;

            var serialized = _primaryViewmodel != null ? _primaryViewmodel.Module : null;
            // A Unity serialized empty Transform can be a managed wrapper
            // that compares equal to null. CLR coalescing skips this fallback.
            var cell = serialized != null ? serialized : FindComplianceCell(_primaryReceiver);
            if (cell == null) return;
            _primaryModule = cell;
            _primaryModuleRest = cell.localPosition;
        }

        private static Transform FindComplianceCell(GameObject receiver)
        {
            if (receiver == null) return null;
            // The authored ARC-01 prefab has no serialized module link.
            // Its FBX PowerCell is nested under the model mount. Older
            // prototype scenes use the visible Power Cell mesh in its place.
            foreach (var t in receiver.GetComponentsInChildren<Transform>(true))
            {
                if ((t.name is "PowerCell" or "Power Cell") &&
                    t.GetComponentInChildren<MeshRenderer>(true) != null)
                    return t;
            }
            return null;
        }

        private void RestoreReloadGeometry()
        {
            _reloadViewport.Restore();
            _viewmodel?.PresentReload(false, 0f, 0f);
            if (_showingBeatGun) _phaseRail?.Present(default, default, _cameraRig.ReducedMotion);
            if (_primaryModule != null) _primaryModule.localPosition = _primaryModuleRest;
        }

        private void SyncViewmodel()
        {
            var id = _weapon?.ActiveDefinition?.Id ?? WeaponId.Compliance;
            var beat = _weapon?.HasBeatGun == true;
            if (!beat && id == WeaponId.Compliance &&
                (id != _displayedWeapon || _primaryModule == null))
                BindComplianceReceiver();

            if (id == _displayedWeapon && beat == _showingBeatGun)
            {
                if (!beat && id == WeaponId.Compliance && _viewmodel == null && _primaryViewmodel != null)
                {
                    _viewmodel = _primaryViewmodel;
                    _activeFlash = _viewmodel.Flash != null ? _viewmodel.Flash : _muzzleFlash;
                }
                return;
            }

            RestoreReloadGeometry();
            SetChargeGlow(0f, false);
            _flashVfx.Clear();
            ClearRecoil();
            _actionCyclePosePending = false;
            _viewmodel?.SetScopeView(false);
            _displayedWeapon = id;
            _showingBeatGun = beat;
            if (beat && _beatReceiver == null)
            {
                var art = Resources.Load<GameObject>("DeadAir/DeadAirBeatGun");
                if (art != null)
                {
                    _beatReceiver = Instantiate(art, _recoilPivot, false);
                    DeadAirMaterials.Apply(_beatReceiver);
                    _beatDisplay = DeadAirBeatGunDisplay.Bind(_beatReceiver);
                    _beatDisplay?.Present(_beatCue, _beatCassette);
                    _beatReceiver.transform.localPosition = new Vector3(.012f, -.018f, -.025f);
                    Transform grip = null, bore = null;
                    foreach (var t in _beatReceiver.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "GripAnchor") grip = t;
                        else if (t.name == "Muzzle") bore = t;
                    }
                    if (grip != null && bore != null)
                    {
                        var forward = _recoilPivot.InverseTransformVector(bore.position - grip.position);
                        if (forward.z < 0f) _beatReceiver.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    }
                    _phaseRail = DeadAirPhaseRailPose.Bind(_beatReceiver);
                    _phaseRail.PlaceViewmodel(0f, 0f);
                    foreach (var rail in _beatReceiver.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (rail.name != "Doubled_Emitter_Rails_Geometry") continue;
                        _beatGlyphRail = rail.transform;
                        break;
                    }
                    foreach (var t in _beatReceiver.GetComponentsInChildren<Transform>(true))
                        t.gameObject.layer = _muzzleFlash.gameObject.layer;
                    foreach (var collider in _beatReceiver.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                    _r02Reflex = DeadAirR02Reflex.Bind(_beatReceiver);
                }
            }

            var custom = beat && _beatReceiver != null;
            if (_beatReceiver != null) _beatReceiver.SetActive(custom);
            var index = (int)id - 1;
            var fieldModel = _field.Select(id);
            _viewmodel = fieldModel != null ? fieldModel : id == WeaponId.Compliance ? _primaryViewmodel
                : _alternatives != null && index >= 0 && index < _alternatives.Length ? _alternatives[index] : null;
            if (_alternatives != null)
            {
                foreach (var alternative in _alternatives)
                {
                    if (alternative != null)
                    {
                        alternative.gameObject.SetActive(alternative == _viewmodel);
                    }
                }
            }

            if (_primaryReceiver != null)
            {
                _primaryReceiver.SetActive(!custom && (id == WeaponId.Compliance || _viewmodel == null));
            }

            if (custom) _viewmodel = null;
            _activeFlash = _viewmodel != null ? _viewmodel.Flash : _muzzleFlash;
            if (custom)
            {
                foreach (var part in _beatReceiver.GetComponentsInChildren<Transform>(true))
                    if (part.name == "Muzzle") { _activeFlash = part; break; }
            }
            _glow = -1f;
        }

        private void SetChargeGlow(float brightness, bool boosted)
        {
            var strips = _viewmodel != null ? _viewmodel.ChargeRails : _chargeStrips;
            if (strips == null || (Mathf.Approximately(_glow, brightness) && _glowBoosted == boosted))
            {
                return;
            }

            _glow = brightness;
            _glowBoosted = boosted;
            _chargeProperties.Clear();
            if (_displayedWeapon == WeaponId.Deadline && (boosted || brightness > 0f))
            {
                _chargeProperties.SetColor(s_emission, new Color(1f, 0.92f, 0.76f) * (boosted ? 6f : 1.3f + brightness * 4f));
            }
            else if (boosted)
            {
                _chargeProperties.SetColor(s_emission, _viewmodel != null ? _viewmodel.BoostEmission : WeaponViewmodel.DefaultBoostEmission);
            }
            else if (brightness > 0f)
            {
                _chargeProperties.SetColor(s_emission, new Color(0.24f, 1.8f, 3.5f) * (0.35f + brightness * 1.6f));
            }

            foreach (var strip in strips)
            {
                if (strip != null) strip.SetPropertyBlock(_chargeProperties);
            }
        }

        private void SyncTemporalMotion()
        {
            _flashVfx.Clear();
            _resetTween?.Kill();
            if (!_wasRewinding)
            {
                _resetTween = DOTween.To(() => _resetKick, value => _resetKick = value, 0f, 0.2f).SetUpdate(true).SetEase(Ease.OutCubic);
                return;
            }

            _motionTween?.Kill();
            _gravityTween?.Kill();
            _motionImpulse = 0f;
            _gravityImpulse = 0f;
            ClearRecoil();
            if (!_cameraRig.ReducedMotion)
            {
                _resetTween = DOTween.Sequence().SetUpdate(true)
                    .Append(DOTween.To(() => _resetKick, value => _resetKick = value, 1f, 0.10f).SetEase(Ease.OutQuad))
                    .Append(DOTween.To(() => _resetKick, value => _resetKick = value, 0.32f, 0.26f).SetEase(Ease.OutCubic));
            }
        }

        private void Fire()
        {
            SyncViewmodel();
            if (_wasRewinding && !_cameraRig.IsRewinding)
            {
                _wasRewinding = false;
                SyncTemporalMotion();
            }

            _confirmedShots++;
            _field.Pulse();
            var style = _weapon?.ActiveDefinition?.VisualRecoil ?? _fallbackRecoil;
            var variation = (_confirmedShots % 5 - 2f) * style.ShotVariation * 0.5f;
            var side = _weapon?.LastRecoilSide ?? (_confirmedShots % 3 - 1f);
            _recoilVelocity += Vector3.Scale(style.PositionImpulse, new Vector3(side, 1f + variation, 1f + variation));
            _recoilAngularVelocity += Vector3.Scale(style.RotationImpulse, new Vector3(1f + variation, side, -side));
            _actionCyclePosePending = UsesActionCycle;
            if (!_actionCyclePosePending)
            {
                _viewmodel?.CycleSlide();
            }

            var item = _weapon?.Instance(_weapon.ActiveSlot);
            // The rhythm instrument owns its muzzle's purple oscilloscope cue
            // in the world pass; retain its recoil but not the ordinary ARC flash.
            if (!_showingBeatGun && !_cameraRig.IsRewinding && _player?.Suspended != true)
            {
                _flashVfx.Play(_activeFlash, _confirmedShots, _cameraRig.ReducedMotion, _displayedWeapon,
                    item?.Payload ?? WeaponPayload.None, _weapon?.LastShotBoosted == true,
                    _weapon != null ? _weapon.AimBlend * (Fullscreen ? 1f : .45f) : 0f);
            }
        }

        private bool UsesActionCycle => _weapon?.ActiveDefinition?.Tuning.ActionCycle > 0f;

        private void ClearRecoil()
        {
            _recoilPosition = _recoilVelocity = _recoilAngles = _recoilAngularVelocity = Vector3.zero;
            _springCredit = 0f;
            _viewmodel?.ResetSlide();
        }

        private void OnJumped()
        {
            Kick(-_jumpOffset, 0.30f);
        }

        private void OnLanded(float strength)
        {
            Kick(-_landingOffset * strength, 0.22f);
        }

        private void Kick(float offset, float recovery)
        {
            _motionTween?.Kill();
            _motionTween = DOTween.Sequence().SetUpdate(true)
                .Append(DOTween.To(() => _motionImpulse, value => _motionImpulse = value, offset, 0.06f))
                .Append(DOTween.To(() => _motionImpulse, value => _motionImpulse = value, 0f, recovery).SetEase(Ease.OutCubic));
        }

        private void OnGravityChanged(Quaternion transport)
        {
            _gravityTween?.Kill();
            var turn = Vector3.Dot(transport * _cameraRig.Heading, _motor.Up);
            _gravityImpulse = (turn < 0f ? -1f : 1f) * _gravityLean;
            _gravityTween = DOTween.To(() => _gravityImpulse, value => _gravityImpulse = value, 0f, 0.30f).SetUpdate(true).SetEase(Ease.OutCubic);
        }
    }
}
