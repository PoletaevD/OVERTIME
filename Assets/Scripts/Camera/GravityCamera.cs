using DG.Tweening;
using Unity.Cinemachine;
using UnityEngine;

namespace Overtime
{
    [DefaultExecutionOrder(-50)]
    internal sealed class GravityCamera : MonoBehaviour
    {
        [SerializeField] private GravityMotor _motor;
        [SerializeField] private CinemachineCamera _cinemachineCamera;
        [SerializeField] private Transform _gravityFrame;
        [SerializeField] private Transform _yawPivot;
        [SerializeField] private Transform _pitchPivot;
        [SerializeField] private Transform _effectsPivot;
        [SerializeField, Min(0f)] private float _eyeHeight = 0.57f;
        [SerializeField, Min(0f)] private float _mouseSensitivity = 0.105f;
        [SerializeField, Range(50f, 105f)] private float _fieldOfView = 75f;
        [SerializeField, Min(0f)] private float _bobIntensity = 0.021f;
        [SerializeField, Min(0f)] private float _rollIntensity = 1.4f;
        [SerializeField, Min(0f)] private float _landingResponse = 0.055f;
        [SerializeField, Min(0f)] private float _jumpResponse = 0.024f;
        [SerializeField, Min(0f)] private float _gravityResponse = 0.68f;
        [SerializeField, Min(0f)] private float _fovKick = 2.2f;
        [SerializeField, Min(0.01f)] private float _gravitySmoothing = 0.22f;
        [SerializeField] private bool _motionEffects = true;

        private Quaternion _reference = Quaternion.identity;
        private Quaternion _display = Quaternion.identity;
        private Quaternion _transitionStart = Quaternion.identity;
        // Body and eye continue through the motor's original safe arc. On release,
        // roll the image about the last world gaze instead of flinging it skyward.
        private Quaternion? _releaseSight;
        private Quaternion Sight => _releaseSight is { } start
            ? Quaternion.Slerp(start, _reference, Mathf.SmoothStep(0f, 1f, _transition)) : _display;
        private float _transition = 1f;
        private float _yaw;
        private float _pitch;
        private Vector2 _pendingRecoil;
        private float _recoilRemaining;
        private float _phase;
        private float _speed;
        private float _lateral;
        private float _verticalKick;
        private float _gravityKick;
        private float _fovOffset;
        private double _phaseRailShotAt = double.NegativeInfinity;
        private bool _moving;
        private bool _simulationClock;
        private CombatWeapon _weapon;
        private bool _hasPreview;
        private Vector3 _previewPosition;
        private Quaternion _previewDisplay;
        private float _previewYaw;
        private float _previewPitch;
        private float _motionWeight = 1f;
        private Tween _verticalTween;
        private Tween _gravityTween;
        private Tween _fovTween;

        internal Vector3 Heading => _reference * (Quaternion.AngleAxis(_yaw, Vector3.up) * Vector3.forward);
        internal float Yaw => _yaw;
        internal float Pitch => _pitch;
        internal Vector2 PendingRecoil => _pendingRecoil;
        internal Vector2 LookDelta { get; private set; }
        internal float BobPhase => _phase;
        internal float MovementWeight => _speed;
        internal float Lateral => _lateral;
        internal bool ReducedMotion { get; set; }
        internal bool IsRewinding { get; private set; }
        internal float PhaseRailLensScale { get; private set; } = 1f;
        internal float PhaseRailShotWeight => _motionEffects && !ReducedMotion && !IsRewinding &&
            _weapon?.HasBeatGun == true && Time.timeScale > 0f
            ? PhaseRailShotEnvelope(Time.unscaledTimeAsDouble - _phaseRailShotAt) : 0f;

        internal static float PhaseRailShotEnvelope(double age)
        {
            if (!(age >= 0d && age < .132d)) return 0f;
            // Put most of the accent on the accepted shot's very first frame.
            // A short shoulder reads as one punch before the return, not a second bounce.
            if (age < .014d) return Mathf.SmoothStep(.84f, 1f, (float)(age / .014d));
            if (age < .036d) return Mathf.SmoothStep(1f, .84f, (float)((age - .014d) / .022d));
            return .84f * (1f - Mathf.SmoothStep(0f, 1f, (float)((age - .036d) / .096d)));
        }

        // Visual only: starts after the accepted ray is committed. Never stacks
        // or enters aim, camera rewind snapshots or the encounter's DSP clock.
        internal void PhaseRailShot()
        {
            if (!ReducedMotion && !IsRewinding) _phaseRailShotAt = Time.unscaledTimeAsDouble;
        }

        internal void ClearPhaseRailShot()
        {
            _phaseRailShotAt = double.NegativeInfinity;
            PhaseRailLensScale = 1f;
        }
        internal Vector3 AimUp => _display * Vector3.up;
        internal Ray AimRay
        {
            get
            {
                var look = Sight * LocalLook(_yaw, _pitch);
                var eye = _motor.transform.position + _display * Vector3.up * _eyeHeight;
                return new Ray(eye, look * Vector3.forward);
            }
        }

        private void OnEnable()
        {
            _motor.GravityChanged += OnGravityChanged;
            _motor.Landed += OnLanded;
            _motor.Jumped += OnJumped;
        }

        private void OnDisable()
        {
            _motor.GravityChanged -= OnGravityChanged;
            _motor.Landed -= OnLanded;
            _motor.Jumped -= OnJumped;
            ClearPhaseRailShot();
            KillTweens();
        }

        internal bool GravityTransition => _transition < 1f;

        internal void BindWeapon(CombatWeapon weapon)
        {
            _weapon = weapon;
        }

        internal void ResetView(Quaternion rotation)
        {
            ClearPhaseRailShot();
            KillTweens();
            ClearPreview();
            _yaw = 0f;
            _pitch = 0f;
            _pendingRecoil = Vector2.zero;
            _recoilRemaining = 0f;
            _transition = 1f;
            _reference = rotation;
            _display = rotation;
            _transitionStart = rotation;
            _releaseSight = null;
            _verticalKick = 0f;
            _gravityKick = 0f;
            _fovOffset = 0f;
            _moving = false;
            _phase = 0f;
            _speed = 0f;
            _lateral = 0f;
            LookDelta = Vector2.zero;
        }

        internal void Look(Vector2 input)
        {
            LookDelta = input * _mouseSensitivity;
            ApplyLook(LookDelta);
        }

        internal void AddRecoil(Vector2 degrees, float duration)
        {
            _pendingRecoil += degrees;
            _recoilRemaining = Mathf.Max(_recoilRemaining, duration);
        }

        internal void KickFromDamage(int amount, Vector3? source)
        {
            if (ReducedMotion || IsRewinding || amount <= 0) return;

            var gaze = Sight * LocalLook(_yaw, _pitch);
            var toward = source.HasValue ? (source.Value - AimRay.origin).normalized : Vector3.zero;
            var side = Vector3.Dot(toward, gaze * Vector3.right);
            var strength = Mathf.Lerp(.75f, 2.4f, Mathf.Clamp01(amount / 30f));
            AddRecoil(new Vector2(-side * strength * .75f, strength), .045f);
        }

        // A radial target can be straight overhead. Heading remains a yaw-only tangent,
        // never the horizontal projection of the pitched view, even at exactly 90 degrees.
        private float PitchLimit => _motor != null && _motor.SurfaceLock != null ? 90f : 88f;

        private void ApplyLook(Vector2 degrees)
        {
            _yaw = Mathf.Repeat(_yaw + degrees.x, 360f);
            _pitch = Mathf.Clamp(_pitch - degrees.y, -PitchLimit, PitchLimit);
        }

        internal void BeginSurfaceFrame(Quaternion frame)
        {
            ClearPreview();
            KillTweens();
            _gravityKick = _verticalKick = _fovOffset = 0f;
            _transitionStart = _display = Sight;
            _releaseSight = null;
            _transition = Quaternion.Angle(_transitionStart, frame) < .1f ? 1f : 0f;
            FollowSurfaceFrame(frame);
        }

        internal void FollowSurfaceFrame(Quaternion frame)
        {
            // This is continuous transport, not a series of discrete magnet impacts.
            // Keep yaw, pitch and recoil; don't restart a tween on every simulation step.
            _reference = frame;
            if (!GravityTransition) _transitionStart = _display = frame;
        }

        internal void UseSimulationClock()
        {
            _simulationClock = true;
        }

        internal void AdvanceView(float step)
        {
            if (_recoilRemaining > 0f)
            {
                var elapsed = Mathf.Min(step, _recoilRemaining);
                var applied = _pendingRecoil * (elapsed / _recoilRemaining);
                _recoilRemaining -= elapsed;
                _pendingRecoil -= applied;
                ApplyLook(applied);

                if (_pitch <= -PitchLimit && _pendingRecoil.y > 0f)
                {
                    _pendingRecoil.y = 0f;
                }
            }

            float duration = _releaseSight.HasValue ? Mathf.Max(.315f, _gravitySmoothing) : _gravitySmoothing;
            _transition = Mathf.Min(1f, _transition + step / duration);
            if (_transition >= 1f) _releaseSight = null;
            _display = Quaternion.Slerp(_transitionStart, _reference, Mathf.SmoothStep(0f, 1f, _transition));
        }

        internal ArcPose ReadArcPose(Vector3 position, in Snapshot frame)
        {
            var up = frame.Display * Vector3.up;
            var heading = frame.Sight * LocalLook(frame.Yaw, frame.Pitch) * Vector3.forward;
            return new ArcPose(new Ray(position + up * _eyeHeight, heading), up);
        }

        internal Snapshot Capture()
        {
            return new Snapshot(_reference, _display, _transitionStart, _transition, _yaw, _pitch, _pendingRecoil, _recoilRemaining, _releaseSight);
        }

        internal void Restore(in Snapshot snapshot)
        {
            _reference = snapshot.Reference;
            _display = snapshot.Display;
            _transitionStart = snapshot.TransitionStart;
            _releaseSight = snapshot.ReleaseSight;
            _transition = snapshot.Transition;
            _yaw = snapshot.Yaw;
            _pitch = snapshot.Pitch;
            _pendingRecoil = snapshot.PendingRecoil;
            _recoilRemaining = snapshot.RecoilRemaining;
            LookDelta = Vector2.zero;
        }

        internal void SetPlayback(bool active)
        {
            IsRewinding = active;
            if (active) ClearPhaseRailShot();
            ClearPreview();
            LookDelta = Vector2.zero;
            KillTweens();

            if (!active)
            {
                _verticalKick = 0f;
                _gravityKick = 0f;
                _fovOffset = 0f;
                _moving = false;
            }
        }

        internal void Preview(Vector3 olderPosition, in Snapshot older, float fraction)
        {
            _hasPreview = true;
            _previewDisplay = Quaternion.Slerp(_display, older.Display, fraction);
            _previewPosition = Vector3.Lerp(_motor.transform.position, olderPosition, fraction) + _previewDisplay * Vector3.up * _eyeHeight;
            _previewYaw = Mathf.LerpAngle(_yaw, older.Yaw, fraction);
            _previewPitch = Mathf.Lerp(_pitch, older.Pitch, fraction);
            if (_releaseSight.HasValue || older.ReleaseSight.HasValue)
            {
                var from = Sight * LocalLook(_yaw, _pitch);
                var to = older.Sight * LocalLook(older.Yaw, older.Pitch);
                _previewDisplay = Quaternion.Slerp(from, to, fraction)
                    * Quaternion.Inverse(LocalLook(_previewYaw, _previewPitch));
            }
        }

        internal void ClearPreview()
        {
            _hasPreview = false;
        }

        private Quaternion LocalLook(float yaw, float pitch)
        {
            return Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.right);
        }

        private void LateUpdate()
        {
            var deltaTime = Time.unscaledDeltaTime;
            if (!_simulationClock)
            {
                AdvanceView(deltaTime);
            }

            var blend = 1f - Mathf.Exp(-deltaTime * 12f);
            _motionWeight = Mathf.Lerp(_motionWeight, IsRewinding ? 0f : 1f, blend);
            _speed = Mathf.Lerp(_speed, _motor.Grounded && !IsRewinding ? _motor.SpeedRatio : 0f, blend);
            if (!IsRewinding)
            {
                _phase = Mathf.Repeat(_phase + deltaTime * Mathf.Lerp(5f, 16f, _motor.SpeedRatio), Mathf.PI * 2f);
            }

            var right = Vector3.Cross(_motor.Up, Heading);
            var lateral = IsRewinding ? 0f : Mathf.Clamp(Vector3.Dot(_motor.Velocity, right) / 9f, -1f, 1f);
            _lateral = Mathf.Lerp(_lateral, lateral, blend);

            var position = _hasPreview ? _previewPosition : _motor.transform.position + _display * Vector3.up * _eyeHeight;
            _gravityFrame.SetPositionAndRotation(position, _hasPreview ? _previewDisplay : Sight);
            var yaw = _hasPreview ? _previewYaw : _yaw;
            var pitch = _hasPreview ? _previewPitch : _pitch;
            _yawPivot.localRotation = Quaternion.AngleAxis(yaw, Vector3.up);
            _pitchPivot.localRotation = Quaternion.AngleAxis(pitch, Vector3.right);
            ApplyEffects();
        }

        private void ApplyEffects()
        {
            var weight = _motionEffects && !ReducedMotion ? _motionWeight : 0f;
            var bob = new Vector3(Mathf.Cos(_phase) * 0.38f, Mathf.Sin(_phase * 2f), 0f) * (_speed * _bobIntensity);
            _effectsPivot.localPosition = _weapon != null ? Vector3.zero : weight * (bob + Vector3.up * _verticalKick);
            _effectsPivot.localRotation = Quaternion.AngleAxis(weight * (-_lateral * _rollIntensity + _gravityKick), Vector3.forward);

            var moving = _moving ? _motor.SpeedRatio > 0.53f : _motor.SpeedRatio > 0.7f;
            if (!IsRewinding && moving != _moving)
            {
                _moving = moving;
                _fovTween?.Kill();
                _fovTween = DOTween.To(() => _fovOffset, value => _fovOffset = value, moving ? _fovKick : 0f, 0.25f).SetEase(Ease.OutQuad).SetUpdate(true);
            }

            var lens = _cinemachineCamera.Lens;
            var aim = _weapon?.AimBlend ?? 0f;
            var targetFov = _weapon?.ActiveDefinition != null ? _weapon.AimProfile.FieldOfView : _fieldOfView;
            var steadyFov = Mathf.Lerp(_fieldOfView + _fovOffset * weight, targetFov, aim);
            var shot = PhaseRailShotWeight * Mathf.Lerp(3.05f, 1.86f, aim);
            lens.FieldOfView = steadyFov + shot;
            PhaseRailLensScale = shot > 0f
                ? Mathf.Tan(lens.FieldOfView * Mathf.Deg2Rad * .5f) / Mathf.Tan(steadyFov * Mathf.Deg2Rad * .5f)
                : 1f;
            _cinemachineCamera.Lens = lens;
        }

        private void OnLanded(float intensity)
        {
            VerticalImpulse(-_landingResponse * intensity);
        }

        private void OnJumped()
        {
            VerticalImpulse(_jumpResponse);
        }

        private void VerticalImpulse(float amount)
        {
            _verticalTween?.Kill();
            _verticalTween = DOTween.Sequence().SetUpdate(true)
                .Append(DOTween.To(() => _verticalKick, value => _verticalKick = value, amount, 0.055f))
                .Append(DOTween.To(() => _verticalKick, value => _verticalKick = value, 0f, 0.21f).SetEase(Ease.OutCubic));
        }

        private void OnGravityChanged(Quaternion transport)
        {
            var before = Sight;
            var ceiling = Vector3.Dot(_reference * Vector3.up, Vector3.down) > .98f;
            _transitionStart = _display;
            _reference = transport * _reference;
            if (ceiling && _motor.CurrentTransitionReason is GravityMotor.TransitionReason.EdgeRelease or GravityMotor.TransitionReason.ManualRelease)
            {
                var look = before * LocalLook(_yaw, _pitch);
                var local = Quaternion.Inverse(_reference) * (look * Vector3.forward);
                _yaw = Mathf.Repeat(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, 360f);
                _pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg, -88f, 88f);
                // Keep input live. No target lock, no world point tracking, no damping of new deltas.
                _releaseSight = look * Quaternion.Inverse(LocalLook(_yaw, _pitch));
            }
            else if (_releaseSight.HasValue)
            {
                // A second surface can interrupt a roll before it has settled.
                _releaseSight = before;
            }
            _transition = 0f;
            _gravityTween?.Kill();
            _gravityTween = DOTween.Sequence().SetUpdate(true)
                .Append(DOTween.To(() => _gravityKick, value => _gravityKick = value, _gravityResponse, 0.045f).SetEase(Ease.OutQuad))
                .Append(DOTween.To(() => _gravityKick, value => _gravityKick = value, 0f, 0.275f).SetEase(Ease.OutCubic));
        }

        internal readonly struct Snapshot
        {
            internal readonly Quaternion Reference;
            internal readonly Quaternion Display;
            internal readonly Quaternion TransitionStart;
            internal readonly float Transition;
            internal readonly float Yaw;
            internal readonly float Pitch;

            internal readonly Vector2 PendingRecoil;
            internal readonly float RecoilRemaining;
            internal readonly Quaternion? ReleaseSight;
            internal Quaternion Sight => ReleaseSight is { } start
                ? Quaternion.Slerp(start, Reference, Mathf.SmoothStep(0f, 1f, Transition)) : Display;

            internal Snapshot(Quaternion reference, Quaternion display, Quaternion transitionStart, float transition, float yaw, float pitch, Vector2 pendingRecoil = default, float recoilRemaining = 0f, Quaternion? releaseSight = null)
            {
                Reference = reference;
                Display = display;
                TransitionStart = transitionStart;
                Transition = transition;
                Yaw = yaw;
                Pitch = pitch;
                PendingRecoil = pendingRecoil;
                RecoilRemaining = recoilRemaining;
                ReleaseSight = releaseSight;
            }
        }

        private void KillTweens()
        {
            _verticalTween?.Kill();
            _gravityTween?.Kill();
            _fovTween?.Kill();
        }
    }
}
