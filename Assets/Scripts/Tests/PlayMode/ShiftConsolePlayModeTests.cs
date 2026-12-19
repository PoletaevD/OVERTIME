#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class ShiftConsolePlayModeTests
    {
        private SectorRoute _route;
        private TemporalDirector _director;
        private Func<string, string> _execute;

        [UnitySetUp]
        public IEnumerator StartShift()
        {
            // The test assembly must not acquire a reference to a tool that only exists in Editor.
            var type = Type.GetType("Overtime.Editor.ShiftConsoleCommands, Overtime.Editor", true);
            var method = type.GetMethod("Execute", BindingFlags.Static | BindingFlags.NonPublic);
            _execute = (Func<string, string>)Delegate.CreateDelegate(typeof(Func<string, string>), method);
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _route = Object.FindFirstObjectByType<SectorRoute>();
            _director = Object.FindFirstObjectByType<TemporalDirector>();
            _director.ControlledPlayer.enabled = false;
        }

        [UnityTest]
        public IEnumerator ShiftCommandsRespectBoundsAndLockDuringRewardSelection()
        {
            StringAssert.Contains("boss", _execute("help"));
            StringAssert.Contains(_route.CurrentNode.Room.Title, _execute("status"));
            StringAssert.Contains(_route.CurrentNode.Room.Title, _execute("rooms"));
            StringAssert.Contains("tactical", _execute("templates"));
            StringAssert.Contains("Usage", _execute("test tactical 0"));
            StringAssert.Contains("Usage", _execute("room 0"));
            StringAssert.Contains("Usage", _execute("room 1 77"));
            Assert.That(_route.Transferring, Is.False);
            _execute("CHRONO   25");
            Assert.That(_director.Energy.Current, Is.EqualTo(25f));
            _execute("chrono -10");
            _execute("chrono NaN");
            _execute("chrono 50 extra");
            Assert.That(_director.Energy.Current, Is.EqualTo(25f));
            var health = _director.ControlledPlayer.Combat.Health;
            health.ApplyDamage(6);
            _execute("heal");
            Assert.That(health.Current, Is.EqualTo(health.Maximum));
            StringAssert.Contains("Pickup", _execute("drop med"));
            StringAssert.Contains("Pickup", _execute("drop chrono"));
            StringAssert.Contains("ExtendedBattery", _execute("perks"));
            var previous = _director.Energy.Maximum;
            _execute("perk ExtendedBattery");
            Assert.That(_director.Energy.Maximum, Is.GreaterThan(previous));
            _execute("chrono");
            Assert.That(_director.Energy.Current, Is.EqualTo(_director.Energy.Maximum));
            StringAssert.Contains("Unknown", _execute("equip 1234"));
            StringAssert.Contains("Equipped", _execute("equip Severance Epic ReflexSight"));
            Assert.That(_route.Weapon.Instance(_route.Weapon.ActiveSlot).Optic, Is.EqualTo(WeaponModCatalog.Optic(WeaponModifier.ReflexSight)));
            _execute("reward");
            Assert.That(_director.RewardSelection, Is.True);
            _execute("chrono 0");
            _execute("boss 1");
            Assert.That(_director.Energy.Current, Is.EqualTo(_director.Energy.Maximum));
            Assert.That(_route.Transferring, Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BossShortcutsUseTheCurrentCampaignAndRespectTransit()
        {
            StringAssert.Contains("Queued", _execute("boss 1"));
            Assert.That(_route.Transferring, Is.True);
            StringAssert.Contains("Finish", _execute("boss 2"));
            yield return WaitForArrival();
            Assert.That(_route.Current.Boss, Is.Not.Null);
            StringAssert.Contains("Queued", _execute("boss 2"));
            yield return WaitForArrival();
            Assert.That(_route.CurrentNode.Room.Id, Is.EqualTo(DeadAirArena.RoomId));
            Assert.That(_route.Current.DeadAir, Is.Not.Null);
            Assert.That(_route.Current.Registrar, Is.Null);
            StringAssert.Contains("Queued", _execute("boss registrar"));
            yield return WaitForArrival();
            Assert.That(_route.Current.Registrar, Is.Not.Null);
            Assert.That(_route.Current.DeadAir, Is.Null);
        }

        private IEnumerator WaitForArrival()
        {
            var limit = Time.realtimeSinceStartup + 10f;
            while (_route.Transferring && Time.realtimeSinceStartup < limit)
            {
                _director.Advance(.02d, default);
                yield return null;
            }

            Assert.That(_route.Transferring, Is.False);
        }
    }
}
#endif
