using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class ControllerInputPlayTests
    {
        private Gamepad _pad;
        private PlaygroundInput _input;
        private CursorLockMode _lock;
        private bool _visible;

        [UnitySetUp]
        public IEnumerator Open()
        {
            _lock = Cursor.lockState;
            _visible = Cursor.visible;
            yield return SceneManager.LoadSceneAsync("Combat Playground", LoadSceneMode.Single);
            yield return null;
            Object.FindAnyObjectByType<PlaygroundPlayer>().enabled = false;
            // Restrict the scene's cloned actions to this synthetic device, without
            // touching the shared UI map, editor routing or real controller state.
            _input = Object.FindAnyObjectByType<PlaygroundInput>();
            _pad = InputSystem.AddDevice<Gamepad>();
            var actions = (InputActionAsset)typeof(PlaygroundInput)
                .GetField("_instance", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_input);
            actions.devices = new InputDevice[] { _pad };
            SetFocus(true);
            Push(new GamepadState { leftStick = new Vector2(.65f, 0f) });
            Push(default);
            Assert.That(_input.UsingGamepad, Is.True, "Expected the simulated pad to take over on movement.");
        }

        [TearDown]
        public void Clean()
        {
            try
            {
                if (_input != null) _input.enabled = false;
                if (_pad != null && _pad.added) InputSystem.RemoveDevice(_pad);
            }
            finally
            {
                Cursor.lockState = _lock;
                Cursor.visible = _visible;
            }
        }

        [Test]
        public void EdgeRailShortensOnlyTheActualPadDirection()
        {
            var world = _input.TemporalLabel(TemporalMode.Override);
            var player = _input.TemporalLabel(TemporalMode.Recall);
            Assert.That(MeridianReadouts.EdgePadLabel(world), Is.EqualTo("D-RIGHT"));
            Assert.That(MeridianReadouts.EdgePadLabel(player), Is.EqualTo("D-UP"));
            Assert.That(MeridianReadouts.EdgePadLabel("D-PAD/LEFT"), Is.EqualTo("D-LEFT"));
            Assert.That(MeridianReadouts.EdgePadLabel("D-PAD DOWN"), Is.EqualTo("D-DOWN"));
            Assert.That(MeridianReadouts.EdgePadLabel("L1"), Is.EqualTo("L1"));
            Assert.That(MeridianReadouts.EdgePadLabel("RB"), Is.EqualTo("RB"));
            Assert.That(MeridianReadouts.EdgePadLabel("RIGHT STICK"), Is.EqualTo("RIGHT STICK"));
            Assert.That(_input.TemporalLabel(TemporalMode.Override), Is.EqualTo(world));
            Assert.That(_input.TemporalLabel(TemporalMode.Recall), Is.EqualTo(player));
        }

        [Test]
        public void ControllerBindingsExposeAimFireReloadAndConsumeSwapOnce()
        {
            Assert.That(_input.OrientationLabel("Interact"), Is.Not.Empty.And.Not.EqualTo("?"));
            Assert.That(_input.OrientationLabel("Jump"), Is.Not.Empty.And.Not.EqualTo("?"));
            Push(new GamepadState { leftTrigger = 1f });
            Assert.That(_input.AimHeld, Is.True);
            Assert.That(_input.FireHeld, Is.False);
            Push(default);
            Push(new GamepadState { rightTrigger = 1f });
            Assert.That(_input.FirePressed && _input.FireHeld, Is.True);
            _input.ClearCombatCommands();
            _input.Poll();
            Assert.That(_input.FirePressed, Is.False);
            Assert.That(_input.FireHeld, Is.True);
            Push(default);
            Push(new GamepadState().WithButton(GamepadButton.West));
            Assert.That(_input.ReloadPressed, Is.True);
            Assert.That(_input.FirePressed, Is.False);
            Push(default);
            Push(new GamepadState().WithButton(GamepadButton.DpadLeft));
            Assert.That(_input.WeaponSelection, Is.EqualTo(WeaponSlotInput.Toggle));
            _input.ClearCombatCommands();
            _input.Poll();
            Assert.That(_input.WeaponSelection, Is.EqualTo(WeaponSlotInput.None));
        }

        [Test]
        public void ModalExitRequiresFreshButtonsButHonorsTheVeryNextPress()
        {
            Push(new GamepadState { rightTrigger = 1f }.WithButton(GamepadButton.LeftShoulder));
            Assert.That(_input.FireHeld, Is.True);
            Assert.That(_input.TakeTemporalSelection().Held & (1 << (int)TemporalMode.Reset), Is.Not.Zero);
            _input.SetRewardSelection(true);
            _input.SetRewardSelection(false);
            _input.Poll();
            Assert.That(_input.FirePressed || _input.FireHeld, Is.False);
            Assert.That(_input.TakeTemporalSelection().Held, Is.Zero);
            Push(default);
            Push(new GamepadState { rightTrigger = 1f }.WithButton(GamepadButton.LeftShoulder));
            Assert.That(_input.FirePressed, Is.True);
            Assert.That(_input.TakeTemporalSelection().Held & (1 << (int)TemporalMode.Reset), Is.Not.Zero);
        }

        [Test]
        public void ControllerCameraRejectsStickDriftAndIntegratesSteadyTurnAcrossFrameRates()
        {
            Push(new GamepadState { rightStick = new Vector2(.05f, -.05f) });
            Assert.That(_input.ReadLook(1f / 60f), Is.EqualTo(Vector2.zero));
            Push(new GamepadState { rightStick = new Vector2(.6f, .15f) });
            _input.ReadLook(0f);
            var slowFrames = Sum(30);
            var fastFrames = Sum(144);
            Assert.That(slowFrames.magnitude, Is.GreaterThan(100f));
            Assert.That(Vector2.Distance(slowFrames, fastFrames), Is.LessThan(.003f));
        }

        private Vector2 Sum(int ticks)
        {
            var angle = Vector2.zero;
            for (var index = 0; index < ticks; index++) angle += _input.ReadLook(1f / ticks);
            return angle;
        }

        private void Push(GamepadState state)
        {
            _input.ClearCombatCommands();
            // Route a state to this pad's action monitors directly. The editor routes
            // posted OS events away from a Game View which has lost foreground focus.
            InputState.Change(_pad, state, InputUpdateType.Dynamic);
            _input.Poll();
        }

        private void SetFocus(bool active) => typeof(PlaygroundInput)
            .GetMethod("OnApplicationFocus", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_input, new object[] { active });
    }
}
