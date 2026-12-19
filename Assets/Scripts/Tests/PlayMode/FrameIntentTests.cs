using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class FrameIntentTests
    {
        private const double Tick = TemporalTimeline.TickDuration;
        private TemporalDirector _clock;
        private PlaygroundPlayer _player;
        private CombatWeapon _item;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B", LoadSceneMode.Single);
            yield return null;
            _clock = Object.FindAnyObjectByType<TemporalDirector>();
            _player = _clock.ControlledPlayer;
            _player.enabled = false;
            _item = _player.Combat.Weapon;
            Assert.That(_item.ActiveType, Is.EqualTo(WeaponType.SemiAutomatic));
            Run(40);
        }

        [TestCase((int)TemporalMode.Reset)]
        [TestCase((int)TemporalMode.Recall)]
        public void FreshLookAndPressAtReleaseUseFirstForwardTick(int mode)
        {
            var selection = new TemporalSelection();
            selection.Press((TemporalMode)mode);
            var count = _item.Magazine;
            Run(5, new TemporalInput(default, Vector2.left * 80f, false, false, true, selection));
            Assert.That(_clock.Mode, Is.EqualTo((TemporalMode)mode));
            Assert.That(_item.Magazine, Is.EqualTo(count));
            float yaw = _player.CameraRig.Capture().Yaw;
            var accepted = _clock.Advance(Tick, new TemporalInput(default, Vector2.right * 27f, false, false, true, default(TemporalSelection)));
            Assert.That(accepted, Is.True, "Released the time button and pressed a new action in one input frame.");
            Assert.That(_clock.Mode, Is.EqualTo(TemporalMode.Normal));
            Assert.That(Mathf.DeltaAngle(yaw, _player.CameraRig.Capture().Yaw), Is.GreaterThan(.1f));
            Assert.That(_item.Magazine, Is.EqualTo(count - 1));
            Run(44);
            Assert.That(_item.Magazine, Is.EqualTo(count - 1));
        }

        [TestCase((int)TemporalMode.Reset)]
        [TestCase((int)TemporalMode.Override)]
        [TestCase((int)TemporalMode.Recall)]
        public void PressDuringPlaybackCannotLeakThroughAsSustainedAction(int mode)
        {
            var route = Object.FindAnyObjectByType<SectorRoute>();
            Assert.That(route.DebugLootWeapon(WeaponId.Compliance, WeaponRarity.Epic, 17536, 131, true), Is.True);
            Run(48);
            var selection = new TemporalSelection();
            selection.Press((TemporalMode)mode);
            int rounds = _item.Magazine;
            Run(4, new TemporalInput(default, default, false, false, true, selection, fireHeld: true));
            Assert.That(_clock.Mode, Is.EqualTo((TemporalMode)mode));
            Run(15, new TemporalInput(default, default, false, false, false, default(TemporalSelection), fireHeld: true));
            Assert.That(_item.Magazine, Is.EqualTo(rounds), "A held action born in playback must wait for release.");
            Run(1);
            Run(1, new TemporalInput(default, default, false, false, true, default(TemporalSelection), fireHeld: true));
            Assert.That(_item.Magazine, Is.EqualTo(rounds - 1));
        }

        [UnityTest]
        public IEnumerator ResetReadoutTracksTheLongerHistoryWhenWorldTimeHasRunOut()
        {
            _clock.SealHistory();
            var label = _player.GetComponentInChildren<PlaygroundHud>().transform.Find("Live indicators/Temporal status").GetComponent<TMPro.TMP_Text>();
            TemporalInput Hold(TemporalMode mode)
            {
                var selection = new TemporalSelection();
                selection.Press(mode);
                return new TemporalInput(default, default, false, false, false, selection);
            }

            // Two player seconds at quarter speed leave half a world second.
            Run(240, Hold(TemporalMode.BulletTime));
            var reset = Hold(TemporalMode.Reset);
            Run(30, reset);
            yield return null;
            Assert.That(_clock.WorldTimeline.AtStart, Is.True);
            Assert.That(_clock.PlayerTimeline.AtStart, Is.False);
            label.ForceMeshUpdate();
            StringAssert.Contains("1.5", label.GetParsedText());

            Run(60, reset);
            yield return null;
            Assert.That(_clock.WorldTimeline.AtStart, Is.True);
            Assert.That(_clock.PlayerTimeline.AtStart, Is.False);
            label.ForceMeshUpdate();
            StringAssert.Contains("0.5", label.GetParsedText());
        }

        [TestCase(5, 2)]
        [TestCase(12, 1)]
        public void SingleActionHasOneShortGraceWindow(int ticksBeforeReady, int expected)
        {
            int rounds = _item.Magazine;
            Run(1, Tap);
            Assert.That(_item.Magazine, Is.EqualTo(rounds - 1));
            while (_item.Capture().Cooldown > ticksBeforeReady * Tick + .00001) Run(1);
            Run(1, Tap);
            Assert.That(_item.Magazine, Is.EqualTo(rounds - 1), "Cadence must never speed up.");
            Run(40);
            Assert.That(_item.Magazine, Is.EqualTo(rounds - expected));
        }

        [Test]
        public void ModalLossAndPlaybackDiscardTheGraceWindow()
        {
            int rounds = _item.Magazine;
            Run(1, Tap);
            while (_item.Capture().Cooldown > 5 * Tick + .00001) Run(1);
            Run(1, Tap);
            Run(1, new TemporalInput(default, default, false, false, false, default(TemporalSelection), focused:false));
            Run(40);
            Assert.That(_item.Magazine, Is.EqualTo(rounds - 1));
            Run(1, Tap);
            while (_item.Capture().Cooldown > 5 * Tick + .00001) Run(1);
            Run(1, Tap);
            var selection = new TemporalSelection();
            selection.Press(TemporalMode.Recall);
            Run(1, new TemporalInput(default, default, false, false, false, selection));
            Run(40);
            Assert.That(_item.Magazine, Is.EqualTo(rounds - 2));
        }

        private static TemporalInput Tap => new(default,default,false,false,true,default(TemporalSelection));

        private void Run(int ticks, TemporalInput input = default)
        {
            for (int i=0;i<ticks;i++) _clock.Advance(Tick,input);
        }
    }
}
