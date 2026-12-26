#if UNITY_EDITOR
using System;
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

        [Test]
        public void LegendaryCommandListsAndSpawnsEveryLegendaryWithoutEquipping()
        {
            var room = _route.ActiveRoom.transform;
            var weapon = _route.Weapon;
            var first = weapon.Instance(0);
            var second = weapon.Instance(1);
            var list = _execute("legendary");
            var count = room.childCount;
            var legendaryCount = 0;

            foreach (WeaponId id in Enum.GetValues(typeof(WeaponId)))
            {
                var signature = LegendaryArmory.SignatureOf(id);
                if (signature == WeaponSignature.None) continue;
                legendaryCount++;
                StringAssert.Contains(id.ToString(), list);
                StringAssert.Contains(LegendaryArmory.Name(signature), list);
                StringAssert.Contains("Pickup", _execute($"legendary {id}"));
            }

            Assert.That(legendaryCount, Is.Positive);
            Assert.That(room.childCount - count, Is.EqualTo(legendaryCount));
            Assert.That(weapon.Instance(0), Is.SameAs(first));
            Assert.That(weapon.Instance(1), Is.SameAs(second));
            count = room.childCount;
            StringAssert.Contains("Unknown legendary", _execute("legendary not-a-weapon"));
            StringAssert.Contains("Unknown legendary", _execute("legendary 1"));
            Assert.That(room.childCount, Is.EqualTo(count));
        }

        [Test]
        public void LegendaryCommandCreatesAVisiblePickupThePlayerCanCollect()
        {
            var player = _director.ControlledPlayer;
            var room = _route.ActiveRoom.transform;
            var weapon = _route.Weapon;
            StringAssert.Contains("Equipped", _execute("equip Severance Epic ReflexSight"));
            var slot = weapon.ActiveSlot;
            var previous = weapon.Instance(slot);
            Assert.That(previous.Definition.Id, Is.EqualTo(WeaponId.Severance));
            Assert.That(previous.Optic, Is.EqualTo(WeaponModCatalog.Optic(WeaponModifier.ReflexSight)));
            Assert.That(_route.InPassage, Is.False);
            StringAssert.Contains("Pickup", _execute("LEGENDARY termination"));
            Assert.That(weapon.Instance(slot), Is.SameAs(previous));
            var model = room.GetChild(room.childCount - 1);
            Assert.That(model.GetComponentInChildren<Renderer>(), Is.Not.Null);
            Assert.That(Vector3.Dot(player.CameraRig.Heading, model.position - player.AimRay.origin), Is.GreaterThan(.9f));
            var direction = (model.position - player.AimRay.origin).normalized;
            var yaw = Vector3.SignedAngle(player.CameraRig.Heading, Vector3.ProjectOnPlane(direction, Vector3.up), Vector3.up);
            var pitch = Mathf.Asin(direction.y) * Mathf.Rad2Deg + player.CameraRig.Pitch;
            player.CameraRig.Look(new Vector2(yaw, pitch) / .105f);
            _director.Advance(0d, default);
            var pickup = _route.HoveredWeapon;
            Assert.That(pickup, Is.Not.Null);
            Assert.That(pickup.Definition.Id, Is.EqualTo(WeaponId.Termination));
            Assert.That(pickup.Rarity, Is.EqualTo(WeaponRarity.Legendary));
            Assert.That(pickup.Signature, Is.EqualTo(WeaponSignature.Backdraft));

            using var keyboard = new SyntheticKeyboard();
            var input = player.Input;
            input.SendMessage("OnApplicationFocus", true);
            input.SetRewardSelection(false);
            input.ClearCombatCommands();
            InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState(Key.E));
            InputSystem.Update();
            Assert.That(input.InteractPressed, Is.True);
            _director.Advance(TemporalTimeline.TickDuration,
                new TemporalInput(default, default, false, false, false, default, interactPressed: input.InteractPressed));
            Assert.That(weapon.Instance(slot), Is.SameAs(pickup));
            Assert.That(model.gameObject.activeSelf, Is.False);
            Assert.That(_director.PlayerTimeline.Count, Is.EqualTo(1));
            _director.Advance(0d, default);
            Assert.That(_route.HoveredWeapon, Is.SameAs(previous));
        }

        [Test]
        public void LegendaryCommandDoesNotPlacePickupThroughAWall()
        {
            var player = _director.ControlledPlayer;
            var room = _route.ActiveRoom.transform;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(room);
            wall.transform.SetPositionAndRotation(player.AimRay.origin + player.CameraRig.Heading * .85f,
                Quaternion.LookRotation(player.CameraRig.Heading));
            wall.transform.localScale = new Vector3(3f, 4f, .15f);
            try
            {
                StringAssert.Contains("No clear pickup spot", _execute("legendary Severance"));
                Assert.That(room.GetChild(room.childCount - 1).gameObject, Is.SameAs(wall));
            }
            finally
            {
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void LegendaryCommandDoesNotMutateTheShiftDuringAReward()
        {
            StringAssert.Contains("opened", _execute("reward"));
            var room = _route.ActiveRoom.transform;
            var count = room.childCount;
            StringAssert.Contains("Finish", _execute("legendary Termination"));
            Assert.That(room.childCount, Is.EqualTo(count));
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
