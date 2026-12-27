using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    [DefaultExecutionOrder(20)]
    internal sealed class PlaygroundHud : MonoBehaviour
    {
        [SerializeField] private PlaygroundInput _input;
        [SerializeField] private GravityMotor _motor;
        [SerializeField] private GravityCamera _cameraRig;
        [SerializeField] private RectTransform _movementPanel;
        [SerializeField] private RectTransform[] _reticleArms;
        [SerializeField] private RectTransform _chargeReticle;
        [SerializeField] private DeadlineScope _deadlineScope;
        [SerializeField] private Image _gravityIndicator;
        [SerializeField] private Image _speedFill;
        [SerializeField] private TMP_Text _speed;
        [SerializeField] private TMP_Text _state;
        [SerializeField] private TMP_Text _gravity;
        [SerializeField] private TMP_Text _debug;
        [SerializeField] private CanvasGroup _hints;
        [SerializeField] private GameObject _debugPanel;
        [SerializeField] private TemporalDirector _temporalDirector;

        [Header("Motion")]
        [SerializeField, Min(0f)] private float _swayIntensity = 1.9f;
        [SerializeField, Min(0f)] private float _bobIntensity = 3.1f;
        [SerializeField, Min(0f)] private float _crosshairJump = 4f;
        [SerializeField, Min(0f)] private float _crosshairRecoil = 5f;
        [SerializeField, Min(0f)] private float _landingFeedback = 6f;
        [SerializeField, Range(0f, 1f)] private float _gravityFeedback = 0.95f;
        [SerializeField, Min(0.1f)] private float _minimumPanelScale = 0.53f;
        [SerializeField] private bool _reducedMotion;

        private Canvas _canvas;
        private PlaygroundPlayer _player;
        private Vector2 _panelOrigin;
        private RectTransform _vitals;
        private Vector2 _vitalsRest;
        private Vector2 _sway;
        private float _damageKick;
        private float _landing;
        private float _gravityPulse;
        private float _shot;
        private float _jump;
        private float _nextReadout;
        private float _fillAmount;
        private Tween _landingTween;
        private Tween _gravityTween;
        private Tween _shotTween;
        private CombatWeapon _weapon;
        private WeaponAimMark _aimMark;
        private Camera _worldCamera;
        private CombatHealth _health;
        private Tween _jumpTween;
        private Tween _hintsTween;
        private bool _showHints;

        internal void ApplyReducedMotion(bool reduced)
        {
            _reducedMotion = reduced;
            _cameraRig.ReducedMotion = reduced;
        }

        private void Awake()
        {
            _canvas = GetComponent<Canvas>();
            // Hide legacy serialized markers in existing scenes; newly built
            // HUDs do not instantiate them. Weapon optics remain in-world.
            if (_reticleArms != null)
            {
                foreach (var arm in _reticleArms)
                {
                    if (arm == null) continue;
                    arm.gameObject.SetActive(false);
                    var group = arm.parent;
                    if (group != null && group.name == "Reticle") group.gameObject.SetActive(false);
                }
            }
            if (_chargeReticle != null) _chargeReticle.gameObject.SetActive(false);
            _panelOrigin = _movementPanel.anchoredPosition;
            _cameraRig.ReducedMotion = _reducedMotion;
            _player = GetComponentInParent<PlaygroundPlayer>();
            _weapon = _player?.Combat?.Weapon;
            _health = _player?.Combat?.Health;
            if (_weapon != null)
            {
                _worldCamera = _player.GetComponentInChildren<Camera>();
                _aimMark = WeaponAimMark.Create(transform);
            }
            _vitals = transform.Find("Combat Vitals") as RectTransform;
            if (_vitals != null)
            {
                _vitalsRest = _vitals.anchoredPosition;
            }

            _showHints = _hints.alpha > 0f;
            if (_weapon != null && _deadlineScope == null)
            {
                _deadlineScope = DeadlineScope.Create(transform);
            }
            _shotTween = DOTween.To(() => _shot, value => _shot = value, 0f, 0.18f).From(_crosshairRecoil, false).SetUpdate(true).SetAutoKill(false).SetEase(Ease.OutCubic).Pause();
        }

        private void OnEnable()
        {
            _motor.Jumped += OnJumped;
            _motor.Landed += OnLanded;
            _motor.GravityChanged += OnGravityChanged;
            if (_weapon != null)
            {
                _weapon.ShotFired += OnShot;
                _health.Damaged += OnHit;
            }
        }

        private void OnDisable()
        {
            _motor.Jumped -= OnJumped;
            _motor.Landed -= OnLanded;
            _motor.GravityChanged -= OnGravityChanged;
            _landingTween?.Kill();
            _gravityTween?.Kill();
            if (_weapon != null)
            {
                _weapon.ShotFired -= OnShot;
                _health.Damaged -= OnHit;
            }

            _shotTween?.Pause();
            _shot = 0f;
            _jumpTween?.Kill();
            _hintsTween?.Kill();
        }

        private void OnDestroy()
        {
            _shotTween?.Kill();
        }

        private void OnHit(DamageResult damage)
        {
            _damageKick = Mathf.Clamp(damage.Amount * 0.14f, 1f, 6f);
        }

        private void OnShot()
        {
            _shot = _crosshairRecoil;
            _shotTween.Restart();
        }

        private void LateUpdate()
        {
            ProcessInput();
            UpdatePanelScale();
            var blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f);
            var motion = _reducedMotion ? 0f : 1f;
            _sway = Vector2.Lerp(_sway, -Vector2.ClampMagnitude(_cameraRig.LookDelta, 5f) * _swayIntensity, blend);
            var bob = Mathf.Sin(_cameraRig.BobPhase * 2f) * _bobIntensity * _cameraRig.MovementWeight;
            _movementPanel.anchoredPosition = _panelOrigin + motion * (_sway + Vector2.up * (bob - _landing));
            if (_vitals != null)
            {
                _damageKick *= Mathf.Exp(-Time.unscaledDeltaTime * 13f);
                _vitals.anchoredPosition = _vitalsRest + motion * (0.64f * _sway + Vector2.up * (bob - _landing + _jump + _shot - _gravityPulse * 3f - _damageKick));
            }

            PresentScopeHousing();
            if (_aimMark != null)
            {
                bool blocked = _player.Suspended || !_player.Combat.Alive || Time.timeScale <= 0f ||
                    _temporalDirector?.RewardSelection == true || _temporalDirector?.VendingOpen == true;
                _aimMark.Present(_weapon, _player, _worldCamera, _canvas, blocked,
                    _shot / Mathf.Max(.01f, _crosshairRecoil), _jump / Mathf.Max(.01f, _crosshairJump),
                    _landing / Mathf.Max(.01f, _landingFeedback));
            }

            var color = _motor.Magnetic ? new Color(0.27f, 0.88f, 0.90f) : new Color(1f, 0.42f, 0.17f);
            _gravityIndicator.color = Color.Lerp(color, Color.white, Mathf.Max(_gravityPulse * _gravityFeedback, _shot * 0.05f) * (0.35f + 0.65f * motion));
            _fillAmount = Mathf.Lerp(_fillAmount, _motor.SpeedRatio, blend);
            _speedFill.rectTransform.localScale = new Vector3(_fillAmount, 1f, 1f);
            if (Time.unscaledTime >= _nextReadout)
            {
                RefreshReadout();
            }
        }

        private void PresentScopeHousing()
        {
            var scope = _weapon?.AimProfile.Fullscreen == true ? DeadlineScope.Blend(_weapon.AimBlend) : 0f;
            _deadlineScope?.Present(scope, _weapon?.ChargeProgress ?? 0f, _player?.WeaponView?.ScopeAimOffset ?? Vector2.zero);
        }

        private void UpdatePanelScale()
        {
            var minimum = Mathf.Min(_minimumPanelScale, Mathf.Min(Screen.width / 880f, Screen.height / 520f));
            var scale = Mathf.Max(1f, minimum / Mathf.Max(_canvas.scaleFactor, 0.01f));
            var localScale = Vector3.one * scale;
            if (_movementPanel.localScale == localScale)
            {
                return;
            }

            _movementPanel.localScale = localScale;
            _hints.transform.localScale = localScale;
            _debugPanel.transform.localScale = localScale;
        }

        private void ProcessInput()
        {
            if (_weapon == null && _input.FirePressed)
            {
                OnShot();
            }

            if (_input.DebugPressed)
            {
                _debugPanel.SetActive(!_debugPanel.activeSelf);
                if (_vitals != null)
                {
                    _movementPanel.gameObject.SetActive(_debugPanel.activeSelf);
                    _panelOrigin = new Vector2(44f, 215f);
                }
            }

            if (_input.HintsPressed)
            {
                _showHints = !_showHints;
                _hintsTween?.Kill();
                _hintsTween = DOTween.To(() => _hints.alpha, value => _hints.alpha = value, _showHints ? 1f : 0f, 0.22f).SetUpdate(true);
            }

            if (_input.ReducedMotionPressed && (_player == null || !_player.Suspended))
            {
                ApplyReducedMotion(!_reducedMotion);
                if (gameObject.scene.name == MeridianShell.RunScene)
                {
                    ShiftSettings.ReduceMotion = _reducedMotion;
                    ShiftSettings.Save();
                }
            }
        }

        private void RefreshReadout()
        {
            _nextReadout = Time.unscaledTime + 0.1f;
            _speed.SetText("{0:1} <size=50%>M/S</size>", _motor.Speed);
            _state.SetText(_motor.Grounded ? (_motor.Magnetic ? "ATTACHED  /  MAG LOCK" : "GROUNDED  /  STANDARD") : (_motor.Magnetic ? "AIRBORNE  /  MAG ACTIVE" : "AIRBORNE  /  STANDARD"));
            var up = _motor.Up;
            _gravity.SetText("UP  [{0:1}  {1:1}  {2:1}]", up.x, up.y, up.z);

            if (_debugPanel.activeSelf)
            {
                var readout = $"MOTOR TELEMETRY\nGravity up  {up:F2}\nCurrent surface  {_motor.Surface?.name ?? "-"}\nManual candidate  {_motor.ManualCandidate?.name ?? "-"}\nManual attachment  {_motor.ManualAttachmentProgress:P0}\nAutomatic candidate  {_motor.AutomaticCandidate?.name ?? "-"}\nJump detached  {_motor.JumpInFlight}    Rotating  {_motor.Transitioning}\nTransition  {_motor.CurrentTransitionReason}\nVelocity  {_motor.Velocity:F2}    Collision  {_motor.Obstructed}";
                if (_temporalDirector != null)
                {
                    var player = _temporalDirector.PlayerTimeline;
                    var world = _temporalDirector.WorldTimeline;
                    var collision = _temporalDirector.IsPlayerProtected ? "Playback / protected" : _motor.Obstructed ? "Obstructed" : "Active";
                    readout += $"\n\nTEMPORAL TELEMETRY  /  {_temporalDirector.Mode}\nPlayer  {player.Direction} {player.Rate:0.##}x  /  Cursor {player.Cursor}\nWorld   {world.Direction} {world.Rate:0.##}x  /  Cursor {world.Cursor}\nHistory P {player.Duration:F2} s / W {world.Duration:F2} s\nDepth   P {player.Depth:F2} s / W {world.Depth:F2} s\nSteps/frame  P {_temporalDirector.PlayerSteps} / W {_temporalDirector.WorldSteps}\nCapsule  {collision}\nDynamic overlap {_temporalDirector.DynamicOverlaps} / Phased {_temporalDirector.PhasedColliders}";
                }

                _debug.SetText(readout);
            }
        }

        private void OnJumped()
        {
            _jumpTween?.Kill();
            _jump = _crosshairJump;
            _jumpTween = DOTween.To(() => _jump, value => _jump = value, 0f, 0.29f).SetUpdate(true);
        }

        private void OnLanded(float strength)
        {
            _landingTween?.Kill();
            _landing = strength * _landingFeedback;
            _landingTween = DOTween.To(() => _landing, value => _landing = value, 0f, 0.28f).SetUpdate(true).SetEase(Ease.OutCubic);
        }

        private void OnGravityChanged(Quaternion transport)
        {
            _gravityTween?.Kill();
            _gravityPulse = 1f;
            _gravityTween = DOTween.To(() => _gravityPulse, value => _gravityPulse = value, 0f, 0.42f).SetUpdate(true).SetEase(Ease.OutCubic);
        }
    }
}
