using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class VisorSwayTests
    {
        [UnityTest]
        public IEnumerator LivePeripheralReadoutsFollowLookButAimAndOverlayStayPut()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var hud = Object.FindAnyObjectByType<PlaygroundHud>();
            var clock = Object.FindAnyObjectByType<TemporalDirector>();
            var player = clock.ControlledPlayer;
            player.enabled = false; // Drive the real input path without the physical mouse.
            player.Input.SendMessage("OnApplicationFocus", true);
            hud.ApplyReducedMotion(false);
            MeridianReadouts.Active.SelectDisplay(true);
            RectTransform Rect(string path) => (RectTransform)hud.transform.Find(path);
            var life = Rect("Live indicators/Condition");
            var reserve = Rect("Live indicators/Chrono reserve");
            var wallet = Rect("Live indicators/Wallet");
            var mods = Rect("Live indicators/On issue");
            var scope = Rect("Deadline Optical Sight");
            var recovery = Rect("Recovery Screen");
            var scopeRest = scope.anchoredPosition;
            var overlayRest = recovery.anchoredPosition;
            var rest = life.anchoredPosition;
            var energyRest = reserve.anchoredPosition;
            var walletRest = wallet.anchoredPosition;
            var modsRest = mods.anchoredPosition;

            IEnumerator Drive(Vector2 move, bool turn = false, bool aim = false, float seconds = .45f)
            {
                double end = Time.realtimeSinceStartupAsDouble + seconds;
                // The input simulation and the rendered visor use separate clocks.
                for (int tick = 0; tick < seconds * TemporalTimeline.TicksPerSecond || Time.realtimeSinceStartupAsDouble < end; tick++)
                {
                    var look = turn ? Vector2.right * (3400f * Time.unscaledDeltaTime) : Vector2.zero;
                    clock.Advance(TemporalTimeline.TickDuration, new TemporalInput(move, look, false, false, false, default, aimHeld: aim));
                    yield return null;
                    Assert.That(scope.anchoredPosition, Is.EqualTo(scopeRest));
                    Assert.That(recovery.anchoredPosition, Is.EqualTo(overlayRest));
                }
            }

            yield return Drive(Vector2.zero, turn: true);
            var hip = rest.x - life.anchoredPosition.x;
            Assert.That(hip, Is.GreaterThan(8f), "Design pixels at 1080p during a sustained turn.");
            Assert.That(Mathf.Min(energyRest.x-reserve.anchoredPosition.x,
                walletRest.x-wallet.anchoredPosition.x, modsRest.x-mods.anchoredPosition.x), Is.GreaterThan(3f));
            yield return Drive(Vector2.zero, turn: true, aim: true);
            Assert.That(player.Combat.Weapon.AimBlend, Is.GreaterThan(.95f));
            Assert.That(rest.x - life.anchoredPosition.x, Is.InRange(.1f, hip * .85f));
            yield return Drive(Vector2.left);
            yield return Drive(Vector2.zero, seconds: 1.2f);
            Assert.That(Vector2.Distance(life.anchoredPosition,rest), Is.LessThan(.7f));

            MeridianReadouts.Active.SelectDisplay(false);
            yield return Drive(Vector2.left, turn: true);
            Assert.That(Rect("Live indicators/Recordable time").anchoredPosition, Is.EqualTo(Vector2.zero));
            MeridianReadouts.Active.SelectDisplay(true);
            hud.ApplyReducedMotion(true);
            yield return Drive(Vector2.left, turn: true);
            Assert.That(life.anchoredPosition, Is.EqualTo(rest));
            Assert.That(reserve.anchoredPosition, Is.EqualTo(energyRest));
        }
    }
}
