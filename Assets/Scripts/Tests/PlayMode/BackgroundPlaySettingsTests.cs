using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class BackgroundPlaySettingsTests
    {
        private const string SettingKey = "Overtime.Shift.RunInBackground";
        private const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly MethodInfo ReloadCache = typeof(ShiftSettings)
            .GetMethod("ResetCache", BindingFlags.Static | BindingFlags.NonPublic);
        private bool _hadPreference;
        private int _originalPreference;
        private bool _originalOption, _originalEngineBackground;
        private float _originalTimeScale;

        [SetUp]
        public void PreserveProfile()
        {
            ShiftSettings.Load();
            _hadPreference = PlayerPrefs.HasKey(SettingKey);
            _originalPreference = PlayerPrefs.GetInt(SettingKey);
            _originalOption = ShiftSettings.RunInBackground;
            _originalEngineBackground = Application.runInBackground;
            _originalTimeScale = Time.timeScale;
        }

        [TearDown]
        public void RestoreProfile()
        {
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            if (shell != null && shell.Page == MeridianShell.Sheet.Paused) shell.Cancel();
            Time.timeScale = _originalTimeScale;
            if (_hadPreference) PlayerPrefs.SetInt(SettingKey, _originalPreference);
            else PlayerPrefs.DeleteKey(SettingKey);
            PlayerPrefs.Save();
            ShiftSettings.RunInBackground = _originalOption;
            Application.runInBackground = _originalEngineBackground;
        }

        [UnityTest]
        public IEnumerator ExistingProfileDefaultsOffAndTitleCheckboxPersistsAcrossRunLoading()
        {
            PlayerPrefs.DeleteKey(SettingKey);
            ShiftSettings.RunInBackground = true;
            ReloadCache.Invoke(null, null);
            ShiftSettings.Load();
            Assert.That(ShiftSettings.RunInBackground, Is.False);
            Assert.That(Application.runInBackground, Is.False);
            Assert.That(PlayerPrefs.HasKey(SettingKey), Is.False, "Opening a legacy profile alone does not migrate it.");

            yield return SceneManager.LoadSceneAsync(MeridianShell.TitleScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            shell.Choose(2);
            shell.Accept();
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Settings));
            var text = shell.GetComponentsInChildren<TMP_Text>().Single(label => label.text == "RUN IN BACKGROUND");
            var row = text.transform.parent;
            Assert.That(row.GetComponentsInChildren<TMP_Text>().Any(label => label.text == "[ ]  OFF"), Is.True);
            Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width));

            shell.Choose(5);
            shell.Accept();
            Assert.That(row.GetComponentsInChildren<TMP_Text>().Any(label => label.text == "[X]  ON"), Is.True);
            Assert.That(ShiftSettings.RunInBackground && Application.runInBackground, Is.True);
            Assert.That(PlayerPrefs.GetInt(SettingKey), Is.EqualTo(1), "Immediate persistence even while settings is open.");
            ShiftSettings.RunInBackground = false;
            ReloadCache.Invoke(null, null);
            ShiftSettings.Load();
            Assert.That(ShiftSettings.RunInBackground && Application.runInBackground, Is.True);
            shell.Cancel();
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            Assert.That(ShiftSettings.RunInBackground && Application.runInBackground, Is.True);
            shell = Object.FindAnyObjectByType<MeridianShell>();
            shell.Cancel();
            shell.Choose(2);
            shell.Accept();
            shell.Choose(6);
            shell.Accept();
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.DeadAirSettings));
            shell.Cancel();
            Assert.That(shell.Selection, Is.EqualTo(6));
            shell.Choose(5);
            shell.Change(-1);
            Assert.That(ShiftSettings.RunInBackground || Application.runInBackground, Is.False);
            Assert.That(PlayerPrefs.GetInt(SettingKey), Is.Zero);
            shell.Choose(7);
            shell.Accept();
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Paused));
        }

        [UnityTest]
        public IEnumerator BlurredSimulationIsOptInAndDiscardsCommandsWhilePauseStillWins()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            var player = director.ControlledPlayer;
            var input = player.Input;
            var fire = player.Combat.Weapon;
            var hadFocus = input.Focused;
            var ammo = fire.Magazine;
            var yaw = player.CameraRig.Yaw;
            var world = director.WorldTimeline.Cursor;
            var personal = director.PlayerTimeline.Cursor;

            ShiftSettings.RunInBackground = false;
            input.SendMessage("OnApplicationFocus", false);
            yield return new WaitForSecondsRealtime(.18f);
            Assert.That(director.WorldTimeline.Cursor, Is.EqualTo(world));
            Assert.That(director.PlayerTimeline.Cursor, Is.EqualTo(personal));
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));

            ShiftSettings.RunInBackground = true;
            var rewind = new TemporalSelection();
            rewind.Press(TemporalMode.Reset);
            director.Advance(0d, new TemporalInput(Vector2.one, Vector2.one * 100f, true, true, true, rewind,
                focused: false, fireHeld: true, reloadPressed: true, meleePressed: true, aimHeld: true));
            yield return new WaitForSecondsRealtime(.18f);
            Assert.That(director.WorldTimeline.Cursor, Is.GreaterThan(world));
            Assert.That(director.PlayerTimeline.Cursor, Is.GreaterThan(personal));
            Assert.That(director.Mode, Is.EqualTo(TemporalMode.Normal));
            Assert.That(fire.Magazine, Is.EqualTo(ammo));
            Assert.That(player.CameraRig.Yaw, Is.EqualTo(yaw).Within(.0001f));
            Assert.That(input.FirePressed || input.FireHeld, Is.False);

            shell.Cancel();
            Assert.That(player.Suspended, Is.True);
            world = director.WorldTimeline.Cursor;
            personal = director.PlayerTimeline.Cursor;
            yield return new WaitForSecondsRealtime(.18f);
            Assert.That(director.WorldTimeline.Cursor, Is.EqualTo(world));
            Assert.That(director.PlayerTimeline.Cursor, Is.EqualTo(personal));
            shell.Accept();
            Assert.That(player.Suspended, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None), "Resuming a blurred window must not capture.");
            yield return new WaitForSecondsRealtime(.18f);
            Assert.That(director.WorldTimeline.Cursor, Is.GreaterThan(world));
            input.SendMessage("OnApplicationFocus", true);
            yield return null;
            Assert.That(fire.Magazine, Is.EqualTo(ammo), "Focus return may not release a buffered burst.");
            input.SendMessage("OnApplicationFocus", hadFocus);
        }

        [UnityTest]
        public IEnumerator GamepadAndKeyboardEventsWhileBlurredCannotOpenTheTerminalOrCaptureInput()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var input = player.Input;
            var hadFocus = input.Focused;
            var previousKeyboard = Keyboard.current;
            var previousPad = Gamepad.current;
            var pad = InputSystem.AddDevice<Gamepad>();
            using var keyboard = new SyntheticKeyboard();
            try
            {
                ShiftSettings.RunInBackground = true;
                input.SendMessage("OnApplicationFocus", false);
                InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState(Key.Escape, Key.R, Key.Space));
                InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1f, leftStick = Vector2.one }
                    .WithButton(GamepadButton.Start).WithButton(GamepadButton.South));
                InputSystem.Update();
                keyboard.Device.MakeCurrent();
                pad.MakeCurrent();
                // Explicit invocation keeps the raw-device edge in the same frame.
                typeof(MeridianShell).GetMethod("Update", InstancePrivate).Invoke(shell, null);
                input.Poll();
                Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Closed));
                Assert.That(input.Move, Is.EqualTo(Vector2.zero));
                Assert.That(input.FirePressed || input.FireHeld || input.ReloadPressed || input.JumpPressed, Is.False);
                Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
                Assert.That(Cursor.visible, Is.True);
                yield return null;
                input.SendMessage("OnApplicationFocus", true);
                input.Poll();
                Assert.That(input.FirePressed || input.FireHeld, Is.False, "Held in another app is not a new game press.");
            }
            finally
            {
                input.SendMessage("OnApplicationFocus", hadFocus);
                InputSystem.RemoveDevice(pad);
                previousKeyboard?.MakeCurrent();
                previousPad?.MakeCurrent();
            }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator DeadAirKeepsLiveDspAndAttacksInBackgroundButStopsForPauseAndDisabledOption()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            var player = director.ControlledPlayer;
            var hadFocus = player.Input.Focused;
            player.enabled = false;
            director.ExecutorTestInvulnerable = true;
            ShiftSettings.RunInBackground = true;
            player.Input.SendMessage("OnApplicationFocus", true);
            Assert.That(route.DebugTravelCampaign(route.RoomCount - 1, 0), Is.True);
            var giveUp = Time.realtimeSinceStartup + 20f;
            while (route.Transferring && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.That(route.Transferring, Is.False);
            DeadAirWalkIn.FromRoomEntry(director, route, player);
            var fight = route.Current.DeadAir;
            Assert.That(fight.Active, Is.True);
            var grid = (DeadAirBeatGrid)typeof(DeadAirEncounter).GetField("_grid", InstancePrivate).GetValue(fight);
            double ReadClock() => fight.PhaseSeconds(AudioSettings.dspTime);
            var now = AudioSettings.dspTime;
            while (ReadClock() <= .15d && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.That(AudioSettings.dspTime, Is.GreaterThan(now), "Real audio DSP must be available to execute this test.");
            Assert.That(ReadClock(), Is.GreaterThan(.15d));

            var voice = fight.GetComponentsInChildren<AudioSource>()
                .FirstOrDefault(source => source.loop && source.isPlaying && source.clip != null);
            Assert.That(voice, Is.Not.Null, "The real carrier sound is playing, not just the virtual grid.");
            var blurSamples = voice.timeSamples;
            player.Input.SendMessage("OnApplicationFocus", false);
            fight.SendMessage("OnApplicationFocus", false);
            var blurStart = ReadClock();
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(ReadClock(), Is.GreaterThan(blurStart + .08d));
            Assert.That(grid.Frozen, Is.False);
            Assert.That(voice.isPlaying, Is.True, "Keep the same running source when blurred.");
            var advancedSamples = (voice.timeSamples - blurSamples + voice.clip.samples) % voice.clip.samples;
            Assert.That(advancedSamples, Is.InRange(2500, 34000), "Playback must advance without a loop seek.");
            Assert.That(fight.AttackDamageAllowed, Is.True);
            Assert.That(fight.RequestReload(AudioSettings.dspTime), Is.False, "Blurred clients cannot issue new PhaseRail commands.");

            shell.Cancel();
            Assert.That(player.Suspended, Is.True);
            yield return null;
            Assert.That(grid.Frozen, Is.True);
            Assert.That(fight.AttackDamageAllowed, Is.False);
            Assert.That(voice.isPlaying, Is.False, "Manual pause stops the carrier.");
            var paused = ReadClock();
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(ReadClock(), Is.EqualTo(paused).Within(.000001d));
            shell.Accept();
            yield return new WaitForSecondsRealtime(.27f);
            Assert.That(grid.Frozen, Is.False);
            Assert.That(ReadClock(), Is.GreaterThan(paused + .05d));
            Assert.That(ReadClock(), Is.LessThan(paused + .46d), "Do not jump over the suspended portion of the score.");

            ShiftSettings.RunInBackground = false;
            fight.SendMessage("OnApplicationFocus", false);
            Assert.That(grid.Frozen, Is.True, "Freeze synchronously before Unity can suspend Update.");
            var disabled = ReadClock();
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(ReadClock(), Is.EqualTo(disabled).Within(.000001d));
            player.Input.SendMessage("OnApplicationFocus", true);
            yield return new WaitForSecondsRealtime(.27f);
            Assert.That(grid.Frozen, Is.False);
            Assert.That(ReadClock(), Is.GreaterThan(disabled + .05d));
            Assert.That(ReadClock(), Is.LessThan(disabled + .46d));
            player.Input.SendMessage("OnApplicationFocus", hadFocus);
        }
#endif
    }
}

