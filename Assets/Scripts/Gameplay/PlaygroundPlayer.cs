using System;
using UnityEngine;

namespace Overtime
{
    [DefaultExecutionOrder(-100)]
    internal sealed class PlaygroundPlayer : MonoBehaviour
    {
        private const float StepDuration = (float)TemporalTimeline.TickDuration;

        [SerializeField] private PlaygroundInput _input;
        [SerializeField] private GravityMotor _motor;
        [SerializeField] private GravityCamera _cameraRig;

        internal GravityCamera CameraRig => _cameraRig;
        [SerializeField] private TemporalDirector _temporalDirector;
        [SerializeField] private PlayerCombat _combat;

        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private float _accumulator;
        private bool _skipSuspendedDelta;
        private CapsuleCollider _capsule;
        private bool _capsuleWasTrigger;

        internal event Action LegacyShotFired;
        internal PlayerCombat Combat => _combat;
        internal GravityMotor Motor => _motor;
        internal PlaygroundInput Input => _input;
        internal bool Suspended { get; set; }
        internal CapsuleCollider Capsule => _capsule;
        internal WeaponPresentation WeaponView { get; private set; }

        internal TemporalProjectileEmitter Projectiles => _temporalDirector?.PlayerProjectiles;
        internal bool TryReadWeaponHandlingRender(out WeaponHandlingRenderClock.Sample sample)
        {
            sample = default;
            return _temporalDirector != null && _temporalDirector.TryReadWeaponHandlingRender(out sample);
        }
        internal Ray AimRay => _cameraRig.AimRay;
        internal Vector3 AimUp => _cameraRig.AimUp;
        internal bool ReducedMotion => _cameraRig.ReducedMotion;
        internal double CosmeticWorldTime => _temporalDirector?.WorldTimeline?.Position ?? Time.unscaledTimeAsDouble;

        private void Start()
        {
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _cameraRig.ResetView(_spawnRotation);
            _input.UseCombatBindings(_combat != null);
            _combat?.ResetState();
            WeaponView = GetComponentInChildren<WeaponPresentation>();

            if (_temporalDirector != null)
            {
                _cameraRig.UseSimulationClock();
                _cameraRig.BindWeapon(_combat?.Weapon);
                _combat?.Weapon?.BindLegendaryMotor(_motor);
                _motor.Jumped += OnLegendaryJump;
                _temporalDirector.Initialize(this);
            }
        }

        private void OnDestroy()
        {
            if (_motor != null) _motor.Jumped -= OnLegendaryJump;
        }

        private void OnLegendaryJump()
        {
            if (Suspended || _combat?.Weapon is not { IsSwitching: false } gun ||
                gun.ActiveSignature != WeaponSignature.ChainOfCustody) return;
            _temporalDirector?.PlayerProjectiles?.TryLegendaryCustodyJump(gun.Instance(gun.ActiveSlot).InstanceId);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            _combat?.Weapon?.CancelLegendaryTrigger();
            // In a standalone build the next Update may be after the user returns.
            _skipSuspendedDelta = !ShiftSettings.RunInBackground;
            _temporalDirector?.ReleaseWindowInput();
        }

        private void Update()
        {
            if (Suspended) return;
            _input.Poll();
            var elapsed = _skipSuspendedDelta && !ShiftSettings.RunInBackground ? 0f : Time.unscaledDeltaTime;
            if (ShiftSettings.AllowsSimulation(_input.Focused)) _skipSuspendedDelta = false;
            var deltaTime = Mathf.Min(elapsed, 0.05f);
            if (_temporalDirector != null)
            {
                var look = _input.ReadLook(deltaTime);
                var input = new TemporalInput(Vector2.ClampMagnitude(_input.Move, 1f), look, _input.JumpPressed, _input.JumpHeld, _input.FirePressed, _input.TakeTemporalSelection(), _input.ResetPressed, _input.Focused, _input.FireHeld, _input.ReloadPressed, _input.RechargePressed, _input.WeaponSelection, _input.InteractPressed, _input.MeleePressed, _input.AimHeld);
                var useSignature = _input.SignaturePressed && _input.WeaponSelection == WeaponSlotInput.None;
                _input.ClearCombatCommands();
                if (!_temporalDirector.Advance(elapsed, input))
                {
                    _input.SuppressFire();
                }
                else if (useSignature && !Suspended)
                {
                    _combat?.Weapon?.TryUseLegendaryRemote(_temporalDirector.PlayerProjectiles, AimRay);
                }

                return;
            }

            if (!ShiftSettings.AllowsSimulation(_input.Focused)) return;
            if (_input.ResetPressed)
            {
                ResetAtSpawn();
            }

            if (_input.FirePressed)
            {
                ConfirmLegacyShot();
            }

            _cameraRig.Look(_input.ReadLook(deltaTime));
            if (_input.JumpPressed)
            {
                _motor.QueueJump();
            }

            _accumulator += deltaTime;
            var move = Vector2.ClampMagnitude(_input.Move, 1f);
            while (_accumulator >= StepDuration)
            {
                _motor.Step(move, _cameraRig.Heading, _input.JumpHeld, StepDuration);
                _accumulator -= StepDuration;
            }
        }

        internal void ConfirmLegacyShot()
        {
            LegacyShotFired?.Invoke();
        }

        internal void SealLoadout()
        {
            _temporalDirector.SealHistory();
        }

        internal void SetRewardSelection(bool active)
        {
            if (active) _combat?.Weapon?.CancelLegendaryTrigger();
            _input.SetRewardSelection(active);
        }

        internal void SetGameOver(bool active)
        {
            if (active) _combat?.Weapon?.CancelLegendaryTrigger();
            _input.SetGameOver(active);
        }

        internal void ResetAtSpawn()
        {
            PlaceAt(_spawnPosition, _spawnRotation);
        }

        internal void PlaceAt(Vector3 position, Quaternion orientation)
        {
            _accumulator = 0f;
            _motor.ResetAt(position, orientation);
            _cameraRig.ResetView(orientation);
        }

        internal void Simulate(Vector2 move, Vector2 look, bool jumpPressed, bool jumpHeld, float step)
        {
            _cameraRig.Look(look);
            if (jumpPressed)
            {
                _motor.QueueJump();
            }

            _motor.Step(move, _cameraRig.Heading, jumpHeld, step);
            _cameraRig.AdvanceView(step);
        }

        internal Snapshot Capture()
        {
            return new Snapshot(_motor.Capture(), _cameraRig.Capture(), _combat?.Capture() ?? default);
        }

        internal void Restore(in Snapshot snapshot)
        {
            if (!_motor.Restore(snapshot.Motor)) return;
            _cameraRig.Restore(snapshot.Camera);
            _combat?.Restore(snapshot.Combat);
        }

        internal void Preview(in Snapshot older, float fraction)
        {
            if (older.Motor.Lock != _motor.SurfaceLock)
            {
                _cameraRig.ClearPreview();
                return;
            }
            _cameraRig.Preview(older.Motor.Position, older.Camera, fraction);
        }

        internal void ClearPreview()
        {
            _cameraRig.ClearPreview();
        }

        internal void SetPlayback(bool active)
        {
            _cameraRig.SetPlayback(active);
            _capsule.isTrigger = active || _capsuleWasTrigger;
        }

        internal void SetTemporalCollision(TemporalCollision collision)
        {
            if (_capsule == null)
            {
                _capsule = GetComponent<CapsuleCollider>();
                _capsuleWasTrigger = _capsule.isTrigger;
            }

            _motor.SetTemporalCollision(collision);
        }

        internal readonly struct Snapshot
        {
            internal readonly GravityMotor.Snapshot Motor;
            internal readonly GravityCamera.Snapshot Camera;

            internal readonly PlayerCombat.Snapshot Combat;

            internal Snapshot(GravityMotor.Snapshot motor, GravityCamera.Snapshot camera, PlayerCombat.Snapshot combat)
            {
                Motor = motor;
                Camera = camera;
                Combat = combat;
            }
        }
    }
}
