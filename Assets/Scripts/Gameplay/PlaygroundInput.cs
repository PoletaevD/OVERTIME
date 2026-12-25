using UnityEngine;
using UnityEngine.InputSystem;

namespace Overtime
{
    internal sealed class PlaygroundInput : MonoBehaviour
    {
        [SerializeField] private InputActionAsset _actions;

        private InputActionAsset _instance;
        private InputAction _move;
        private InputAction _look;
        private InputAction _jump;
        private InputAction _attack;
        private InputAction _reload;
        private InputAction _interact;
        private InputAction _melee;
        private InputAction _aim;
        private InputAction _swapWeapon;
        private InputAction _signature;
        private WeaponSlotInput _weaponSelection;
        private InputAction _combatRestart;
        private InputAction _rechargeChrono;
        private InputAction _rewind;
        private InputAction _override;
        private InputAction _recall;
        private InputAction _bulletTime;
        private InputActionMap _playerActions;
        private TemporalSelection _temporalSelection;
        private int _focusBlockedButtons;
        private bool _focused;
        private bool _captured;
        private bool _discardLook;
        private bool _combatBindings;
        private bool _blockFireHold;
        private bool _gameOver;
        private bool _rewardSelection;
        private bool _blockJumpHold;
        private bool _captureRequested;
        private bool _padCaptureRequested;
        private bool _padCaptured;
        private bool _aimBlocked;
        private bool _interactBlocked;
        private bool _meleeBlocked;
        private bool _interactRequested;
        private bool _meleeRequested;
        private bool _signatureRequested;
        private Gamepad _activePad;
        private bool _preferPad;

        internal bool UsingGamepad => _preferPad && _activePad != null && _activePad.added;
        private bool _fireRequested;
        private bool _reloadRequested;
        private bool _restartRequested;
        private bool _rechargeRequested;

        internal Vector2 Move => _captured ? _move.ReadValue<Vector2>() : Vector2.zero;
        internal bool JumpPressed => _captured && !_blockJumpHold && _jump.WasPressedThisFrame();
        internal bool JumpHeld => _captured && !_blockJumpHold && _jump.IsPressed();
        internal bool Focused => _focused;
        internal bool PauseManaged { get; set; }
        internal bool FirePressed { get; private set; }
        internal bool FireHeld => _captured && !_blockFireHold && _attack.IsPressed();
        internal bool ResetPressed => _focused && (_combatBindings ? _restartRequested : Keyboard.current?.rKey.wasPressedThisFrame == true);
        internal WeaponSlotInput WeaponSelection => _captured && !_rewardSelection ? _weaponSelection : WeaponSlotInput.None;
        internal bool ReloadPressed => _captured && _reloadRequested;
        internal bool InteractPressed => _captured && !_rewardSelection && !_interactBlocked && _interactRequested;
        internal bool MeleePressed => _captured && !_rewardSelection && !_meleeBlocked && _meleeRequested;
        internal bool SignaturePressed => _captured && _combatBindings && !_gameOver && !_rewardSelection && _signatureRequested;
        internal bool AimHeld => _captured && !_rewardSelection && !_aimBlocked && _aim.IsPressed();
        internal bool RechargePressed => _captured && _rechargeRequested;
        internal bool DebugPressed => _focused && Keyboard.current?.f3Key.wasPressedThisFrame == true;
        internal bool HintsPressed => _focused && Keyboard.current?.hKey.wasPressedThisFrame == true;
        internal bool ReducedMotionPressed => _focused && Keyboard.current?.f4Key.wasPressedThisFrame == true;

        internal string OrientationLabel(string name)
        {
            var action = name switch
            {
                "Move" => _move, "Jump" => _jump, "Attack" => _attack,
                "Reload" => _reload, "Interact" => _interact, "WeaponSignature" => _signature, _ => null
            };
            if (action == null) return "?";
            var prefix = UsingGamepad ? "<Gamepad>" : "<Keyboard>";
            if (name == "Move" && !UsingGamepad)
            {
                string directions = "";
                for (int i=0;i<action.bindings.Count;i++)
                    if (action.bindings[i].isPartOfComposite && action.bindings[i].effectivePath != null &&
                        action.bindings[i].effectivePath.StartsWith(prefix,System.StringComparison.OrdinalIgnoreCase))
                        directions += (directions.Length==0 ? "" : "/")+action.GetBindingDisplayString(i);
                if (directions.Length!=0) return directions;
            }
            for (int i=0;i<action.bindings.Count;i++)
            {
                var path=action.bindings[i].effectivePath;
                if (string.IsNullOrEmpty(path)) continue;
                if (path.StartsWith(prefix,System.StringComparison.OrdinalIgnoreCase) ||
                    (!UsingGamepad && path.StartsWith("<Mouse>",System.StringComparison.OrdinalIgnoreCase)))
                {
                    var label = action.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions);
                    if (path.StartsWith("<Keyboard>/", System.StringComparison.OrdinalIgnoreCase) && path.Length == 12)
                    {
                        var physical = path.Substring(11).ToUpperInvariant();
                        if (!string.Equals(physical,label,System.StringComparison.OrdinalIgnoreCase))
                            label = physical + " / " + label;
                    }
                    return label;
                }
            }
            return action.GetBindingDisplayString(InputBinding.DisplayStringOptions.DontIncludeInteractions);
        }

        internal string TemporalLabel(TemporalMode mode)
        {
            var binding = mode switch
            {
                TemporalMode.Reset => _rewind,
                TemporalMode.Override => _override,
                TemporalMode.Recall => _recall,
                TemporalMode.BulletTime => _bulletTime,
                _ => null
            };
            if (binding == null || binding.bindings.Count == 0) return "-";
            var index = 0;
            for (var i = 0; i < binding.bindings.Count; ++i)
            {
                var path = binding.bindings[i].effectivePath;
                var layout = UsingGamepad ? "<Gamepad>" : "<Keyboard>";
                if (string.IsNullOrEmpty(path) || !path.StartsWith(layout,System.StringComparison.OrdinalIgnoreCase)) continue;
                index = i;
                if (path.EndsWith("Shift",System.StringComparison.OrdinalIgnoreCase)) return "SHIFT";
                break;
            }
            return binding.GetBindingDisplayString(index).ToUpperInvariant();
        }

        private void Awake()
        {
            _instance = Instantiate(_actions);
            var map = _instance.FindActionMap("Player", true);
            _move = map.FindAction("Move", true);
            _look = map.FindAction("Look", true);
            _jump = map.FindAction("Jump", true);
            _attack = map.FindAction("Attack", true);
            _reload = map.FindAction("Reload", true);
            _interact = map.FindAction("Interact", true);
            _melee = map.FindAction("Melee", true);
            _aim = map.FindAction("Aim", true);
            _swapWeapon = map.FindAction("SwapWeapon", true);
            _signature = map.FindAction("WeaponSignature") ?? map.AddAction("WeaponSignature", InputActionType.Button);
            if (!HasPath(_signature, "<Keyboard>/g")) _signature.AddBinding("<Keyboard>/g");
            AddPad(_signature, "rightStickPress");
            _combatRestart = map.FindAction("CombatRestart", true);
            _rechargeChrono = map.FindAction("RechargeChrono", true);
            _playerActions = map;
            _rewind = map.FindAction("Rewind", true);
            _override = map.FindAction("OverrideTime", true);
            _recall = map.FindAction("RecallTime", true);
            _bulletTime = map.FindAction("BulletTime", true);
            // Replace only the authored Xbox-X attack slot, preserving explicit binding overrides.
            var authoredPadAttack = false;
            for (var i = 0; i < _attack.bindings.Count; i++)
            {
                var binding = _attack.bindings[i];
                if (binding.path == "<Gamepad>/buttonWest")
                {
                    authoredPadAttack = true;
                    if (binding.overridePath == null) _attack.ChangeBinding(i).WithPath("<Gamepad>/rightTrigger");
                    break;
                }
            }
            if (!authoredPadAttack) AddPad(_attack, "rightTrigger");
            if (!HasPath(_attack, "<Gamepad>/buttonWest")) AddPad(_reload, "buttonWest");
            AddPad(_aim, "leftTrigger");
            AddPad(_melee, "buttonEast");
            AddPad(_swapWeapon, "dpad/left");
            AddPad(_rechargeChrono, "dpad/down");
            AddPad(_rewind, "leftShoulder");
            AddPad(_bulletTime, "rightShoulder");
            AddPad(_recall, "dpad/up");
            AddPad(_override, "dpad/right");
        }

        private static bool HasPath(InputAction action, string path)
        {
            foreach (var binding in action.bindings)
                if (binding.effectivePath == path) return true;
            return false;
        }

        private static void AddPad(InputAction action, string control)
        {
            var path = "<Gamepad>/" + control;
            if (!HasPath(action, path)) action.AddBinding(path);
        }

        private void OnEnable()
        {
            _playerActions.actionTriggered += OnActionTriggered;
            _instance.Enable();
            _focused = Application.isFocused;
#if !UNITY_WEBGL || UNITY_EDITOR
            SetCapture(_focused && !Application.isEditor);
#endif
        }

        private void OnDisable()
        {
            _playerActions.actionTriggered -= OnActionTriggered;
            _temporalSelection = default;
            _focusBlockedButtons = 0;
            ClearCombatCommands();
            SetCapture(false);
            _instance.Disable();
        }

        private void OnDestroy()
        {
            Destroy(_instance);
        }

        private void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            if (!focused)
            {
                _focusBlockedButtons |= _temporalSelection.Held;
                BlockHeldActions();
                _temporalSelection = default;
                FirePressed = false;
                ClearCombatCommands();
                SetCapture(false);
            }
        }

        internal void UseCombatBindings(bool active)
        {
            _combatBindings = active;
        }

        internal void SetGameOver(bool active)
        {
            _gameOver = active;
            if (active)
            {
                SetCapture(false);
            }
        }

        internal void SetRewardSelection(bool active)
        {
            _rewardSelection = active;
            _focusBlockedButtons |= _temporalSelection.Held;
            _temporalSelection = default;
            FirePressed = false;
            ClearCombatCommands();
            _blockFireHold = true;
            _blockJumpHold = true;
            BlockHeldActions();
            SetCapture(!active && _focused && !_gameOver, UsingGamepad);
        }

        internal void ClearCombatCommands()
        {
            _captureRequested = _padCaptureRequested = _interactRequested = _meleeRequested = false;
            _fireRequested = false;
            _reloadRequested = false;
            _signatureRequested = false;
            _weaponSelection = WeaponSlotInput.None;
            _restartRequested = false;
            _rechargeRequested = false;
        }

        internal TemporalSelection TakeTemporalSelection()
        {
            var selection = _temporalSelection;
            _temporalSelection.ClearReleases();
            return selection;
        }

        private void OnActionTriggered(InputAction.CallbackContext context)
        {
            if (!_focused)
            {
                return;
            }

            var action = context.action;
            if (context.performed && !_rewardSelection && !_gameOver)
            {
                if (context.control.device is Gamepad gamepad)
                {
                    _activePad = gamepad;
                    _preferPad = true;
                    _padCaptureRequested = true;
                }
                else if (context.control.device is Keyboard or Mouse)
                {
                    _preferPad = false;
                }
            }
            // Interact keeps its historical immediate edge despite the action's Hold interaction.
            _interactRequested |= context.started && action == _interact && !_rewardSelection && !_gameOver;

            if (_combatBindings && context.performed && action == _combatRestart)
            {
                _restartRequested = true;
            }

            if (_combatBindings && context.performed && !_rewardSelection)
            {
                var attack = action == _attack;
                _captureRequested |= attack && context.control.device is Mouse;
                _fireRequested |= attack;

                _meleeRequested |= action == _melee;
                _signatureRequested |= action == _signature && !_gameOver;
                _reloadRequested |= action == _reload;
                _rechargeRequested |= action == _rechargeChrono;
                if (action == _swapWeapon && Mathf.Abs(context.ReadValue<float>()) > 0.01f)
                {
                    _weaponSelection = WeaponSlotInput.Toggle;
                }
            }

            var mode = action == _rewind ? TemporalMode.Reset : action == _override ? TemporalMode.Override : action == _recall ? TemporalMode.Recall : action == _bulletTime ? TemporalMode.BulletTime : TemporalMode.Normal;
            if (mode == TemporalMode.Normal)
            {
                return;
            }

            var button = 1 << (int)mode;
            if (context.canceled)
            {
                _focusBlockedButtons &= ~button;
                _temporalSelection.Release(mode);
            }
            else if (context.performed && _rewardSelection)
            {
                _focusBlockedButtons |= button;
            }
            else if (context.performed && (_focusBlockedButtons & button) == 0)
            {
                _temporalSelection.Press(mode);
            }
        }

        internal void Poll()
        {
            FirePressed = false;
            if (!_focused || _gameOver || _rewardSelection)
            {
                return;
            }

            // The shift menu runs before the player. Don't unlock again on the same Esc that resumed play.
            if (!PauseManaged && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                SetCapture(false);
                ClearCombatCommands();
                return;
            }

            ReleaseNeutralPowers();

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                _captured = _padCaptured && _activePad != null && _activePad.added;
            }

            if ((!_captured || _padCaptured) && (_captureRequested || Mouse.current?.leftButton.wasPressedThisFrame == true))
            {
                SetCapture(true);
                BlockHeldActions();
                _blockFireHold = true;
                ClearCombatCommands();
                _temporalSelection = default;
                return;
            }

            if (!_captured && _padCaptureRequested && UsingGamepad)
            {
                SetCapture(true, gamepad: true);
                BlockHeldActions();
                _temporalSelection = default;
                ClearCombatCommands();
                return;
            }

            if (!_aim.IsPressed()) _aimBlocked = false;
            if (!_interact.IsPressed() && !_interactRequested) _interactBlocked = false;
            if (!_melee.IsPressed() && !_meleeRequested) _meleeBlocked = false;

            if (!_jump.IsPressed())
            {
                _blockJumpHold = false;
            }

            if (!_attack.IsPressed())
            {
                _blockFireHold = false;
            }

            FirePressed = _captured && !_blockFireHold && (_combatBindings ? _fireRequested : _attack.WasPressedThisFrame());
        }

        internal void SuppressFire()
        {
            FirePressed = false;
        }

        internal float LookMultiplier { get; set; } = 1f;

        internal Vector2 ReadLook(float deltaTime)
        {
            if (!_captured || _discardLook)
            {
                _discardLook = false;
                return Vector2.zero;
            }

            var look = _look.ReadValue<Vector2>() * LookMultiplier;
            if (_look.activeControl?.device is not Gamepad) return look;
            // Input System supplies a radially dead-zoned stick. Keep full tilt speed, soften fine corrections.
            var radius = Mathf.Clamp01(look.magnitude / Mathf.Max(0.001f, LookMultiplier));
            return look * (Mathf.Lerp(0.48f, 1f, radius) * 900f * deltaTime);
        }

        private void BlockHeldActions()
        {
            _blockFireHold |= _attack.IsPressed();
            _blockJumpHold |= _jump.IsPressed();
            _aimBlocked |= _aim.IsPressed();
            _interactBlocked |= _interact.IsPressed();
            _meleeBlocked |= _melee.IsPressed();
            if (_rewind.IsPressed()) _focusBlockedButtons |= 1 << (int)TemporalMode.Reset;
            if (_override.IsPressed()) _focusBlockedButtons |= 1 << (int)TemporalMode.Override;
            if (_recall.IsPressed()) _focusBlockedButtons |= 1 << (int)TemporalMode.Recall;
            if (_bulletTime.IsPressed()) _focusBlockedButtons |= 1 << (int)TemporalMode.BulletTime;
        }

        private void ReleaseNeutralPowers()
        {
            if (!_rewind.IsPressed()) _focusBlockedButtons &= ~(1 << (int)TemporalMode.Reset);
            if (!_override.IsPressed()) _focusBlockedButtons &= ~(1 << (int)TemporalMode.Override);
            if (!_recall.IsPressed()) _focusBlockedButtons &= ~(1 << (int)TemporalMode.Recall);
            if (!_bulletTime.IsPressed()) _focusBlockedButtons &= ~(1 << (int)TemporalMode.BulletTime);
        }

        private void SetCapture(bool active, bool gamepad = false)
        {
            _captured = active;
            _padCaptured = active && gamepad;
            _discardLook = true;
            Cursor.lockState = active && !gamepad ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !active;
        }
    }
}
