using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class MeridianFlowTests
    {
        [UnityTest]
        public IEnumerator TheLobbyStartsAPlayableShiftPauseActuallyStopsItsClockAndReplayUsesTheSameSeed()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.TitleScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Title));
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindAnyObjectByType<MeridianCalibre>().GetComponentsInChildren<MeshFilter>().Length, Is.GreaterThanOrEqualTo(7));
            shell.Choose(1);
            shell.Accept();
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Manual));
            yield return null;
            foreach (var t in shell.GetComponentsInChildren<TMP_Text>())
            {
                if (t.enabled && !t.enableAutoSizing && t.text.Length > 0)
                    Assert.That(t.preferredWidth, Is.LessThanOrEqualTo(t.rectTransform.rect.width + 2f), t.text);
            }
            shell.Cancel();
            shell.Choose(2);
            shell.Accept();
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Settings));
            AssertSettingsBounds(shell);
            shell.Cancel();
            shell.Choose(3);
            shell.Accept();
            yield return LoadNext(shell);
            Assert.That(Object.FindAnyObjectByType<SectorRoute>().Orientation, Is.Not.Null);
            shell = Object.FindAnyObjectByType<MeridianShell>();
            shell.DepartOrientation();
            yield return LoadNext(shell);
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var seed = route.Progression.Seed;
            var first = route.ActiveRoom.GetComponent<MeridianHall>();
            Assert.That(first.District, Is.EqualTo(MeridianHall.Wing.Intake));
            Assert.That(route.ActiveRoom.Punch, Is.Null);
            var originalPlan = first.Layout;
            var direction = first.Orientation;
            shell = Object.FindAnyObjectByType<MeridianShell>();
            shell.Cancel();
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Paused));
            Assert.That(player.Suspended, Is.True);
            var cursor = director.WorldTimeline.Cursor;
            yield return null;
            yield return null;
            Assert.That(director.WorldTimeline.Cursor, Is.EqualTo(cursor));
            shell.Accept();
            Assert.That(player.Suspended, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            shell.Cancel();
            shell.Choose(3);
            shell.Accept();
            shell.Choose(1);
            shell.Accept();
            yield return LoadNext(shell);
            var replay = Object.FindAnyObjectByType<SectorRoute>();
            Assert.That(replay.Progression.Seed, Is.EqualTo(seed));
            var hall = replay.ActiveRoom.GetComponent<MeridianHall>();
            Assert.That(hall.Layout, Is.EqualTo(originalPlan));
            Assert.That(hall.Orientation, Is.EqualTo(direction));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(Object.FindObjectsByType<ShiftScore>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ResumeConsumesEscapeAndFlushesOnlyPrePauseCommands()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = director.ControlledPlayer;
            player.enabled = false;
            var input = player.Input;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var tickMenu = typeof(MeridianShell).GetMethod("Update", flags);
            var actions = (InputActionAsset)typeof(PlaygroundInput).GetField("_instance", flags).GetValue(input);
            var previousDevices = actions.devices;
            var previousPad = Gamepad.current;
            var previousKeyboard = Keyboard.current;
            var focused = input.Focused;
            var mode = Cursor.lockState;
            var visible = Cursor.visible;
            using var keyboard = new SyntheticKeyboard();
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                actions.devices = new InputDevice[] { pad, keyboard.Device };
                input.SendMessage("OnApplicationFocus", true);
                void Frame(KeyboardState keys, GamepadState buttons)
                {
                    InputSystem.QueueStateEvent(keyboard.Device, keys);
                    InputSystem.QueueStateEvent(pad, buttons);
                    InputSystem.Update();
                    keyboard.Device.MakeCurrent();
                    pad.MakeCurrent();
                    // Match execution order: menu (-160), then player (-100) in the same input frame.
                    tickMenu.Invoke(shell, null);
                    if (!player.Suspended) input.Poll();
                }

                const double tick = TemporalTimeline.TickDuration;
                for (var i = 0; i < 40; i++) director.Advance(tick, default);
                var stick = new GamepadState { leftStick = Vector2.right * .84f };
                var trigger = new GamepadState { leftStick = stick.leftStick, rightTrigger = 1f };
                var esc = new KeyboardState(Key.Escape);
                Frame(default, stick);
                Frame(default, trigger);
                Assert.That(input.FirePressed && input.FireHeld, Is.True);
                var ammo = player.Combat.Weapon.Magazine;
                var yaw = player.CameraRig.Yaw;
                var jumps = 0;
                player.Motor.Jumped += () => jumps++;
                director.Advance(0d, new TemporalInput(default, Vector2.right * 43f, true, true, true, default, fireHeld: true));
                Assert.That(director.PlayerSteps, Is.Zero);
                Frame(esc, trigger);
                Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Paused));
                Frame(esc, trigger);
                Assert.That(player.Suspended, Is.True, "Held Escape must not close the menu.");
                Frame(default, trigger);
                Frame(esc, trigger);
                Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Closed));
                Assert.That(input.Move.x, Is.GreaterThan(.4f), "Resuming by Esc must not require a second capture click.");
                Assert.That(input.FirePressed || input.FireHeld, Is.False);
                director.Advance(tick, default);
                Assert.That(jumps, Is.Zero);
                Assert.That(player.Combat.Weapon.Magazine, Is.EqualTo(ammo));
                Assert.That(player.CameraRig.Yaw, Is.EqualTo(yaw).Within(.001f));
                Frame(default, stick);
                Frame(default, trigger);
                Assert.That(input.FirePressed, Is.True);
                director.Advance(tick, new TemporalInput(default, Vector2.right * 20f, false, false, input.FirePressed, default));
                Assert.That(player.CameraRig.Yaw, Is.GreaterThan(yaw + .1f));
                Assert.That(player.Combat.Weapon.Magazine, Is.EqualTo(ammo - 1));

                Frame(default, new GamepadState().WithButton(GamepadButton.Start));
                Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Paused));
                shell.Choose(3);
                shell.Accept();
                Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Leave));
                Frame(default, new GamepadState().WithButton(GamepadButton.East));
                Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Paused));
                Frame(default, default);
                Frame(default, new GamepadState().WithButton(GamepadButton.East));
                Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Closed));
                Assert.That(input.MeleePressed, Is.False, "Controller Back is not a melee command.");
            }
            finally
            {
                if (shell.Page == MeridianShell.Sheet.Leave) shell.Cancel();
                if (shell.Page == MeridianShell.Sheet.Paused) shell.Cancel();
                actions.devices = previousDevices;
                input.SendMessage("OnApplicationFocus", focused);
                InputSystem.RemoveDevice(pad);
                previousPad?.MakeCurrent();
                previousKeyboard?.MakeCurrent();
                Cursor.lockState = mode;
                Cursor.visible = visible;
            }
        }

        [UnityTest]
        public IEnumerator DeathAndReplayResetBuildHealthAndChargeWithoutLeavingPauseActive()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var seed = route.Progression.Seed;
            director.ControlledPlayer.enabled = false;
            Assert.That(route.DebugOffer() && route.ConfirmUpgrade(0), Is.True);
            director.Energy.Spend(director.Energy.Maximum);
            Assert.That(director.DamagePlayer(10000), Is.True);
            director.Advance(0d, default);
            Assert.That(director.ControlledPlayer.Combat.GameOver, Is.True);
            var end = Time.realtimeSinceStartup + 10f;
            while (shell.Page == MeridianShell.Sheet.Closed && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Finished));
            shell.Choose(1);
            shell.Accept();
            yield return LoadNext(shell);
            var replay = Object.FindAnyObjectByType<SectorRoute>();
            var next = Object.FindAnyObjectByType<TemporalDirector>();
            Assert.That(replay.Progression.Seed, Is.EqualTo(seed));
            Assert.That(replay.Orientation, Is.Null);
            Assert.That(replay.RoomIndex, Is.Zero);
            Assert.That(replay.Progression.Build.Revision, Is.Zero);
            Assert.That(next.ControlledPlayer.Combat.Health.Current, Is.EqualTo(next.ControlledPlayer.Combat.Health.Maximum));
            Assert.That(next.Energy.Current, Is.EqualTo(next.Energy.Maximum));
            Assert.That(next.HasLivingPlayer && !next.ControlledPlayer.Suspended, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator ACompletedCampaignHasOneResultLayerAndKeepsSameSeedReplay()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var shell = route.GetComponent<MeridianShell>();
            var player = director.ControlledPlayer;
            player.enabled = false;
            var canvas = player.GetComponentInChildren<PlaygroundHud>().GetComponent<Canvas>();
            var legacy = canvas.transform.Find("Sector Success").GetComponent<CanvasGroup>();
            Assert.That(route.UsesTerminalResults, Is.True);
            Assert.That(canvas.enabled, Is.True);
            var seed = route.Progression.Seed;

            // Trigger the production exit's terminal transition, not its UI.
            typeof(SectorRoute).GetMethod("CompleteSector", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(route, null);
            Assert.That(route.Finished, Is.True);
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Closed));
            director.Advance(0d, new TemporalInput(default, default, false, false, false, default, debugReset: true));

            var end = Time.realtimeSinceStartup + 10f;
            while (shell != null && shell.Page == MeridianShell.Sheet.Closed && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.That(shell != null, Is.True, "F5 during the victory delay must not replace the run.");
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Finished));
            yield return null;
            Assert.That(legacy.alpha, Is.Zero, "The old sector result is reserved for fallback runs.");
            Assert.That(canvas.enabled, Is.False, "Combat readouts must not leak through the result sheet.");
            Assert.That(shell.GetComponentsInChildren<TMP_Text>().Any(t => t.enabled && t.text == "CLOCKED OUT"), Is.True);
            shell.Choose(1);
            shell.Accept();
            yield return LoadNext(shell);
            var replay = Object.FindAnyObjectByType<SectorRoute>();
            Assert.That(replay.Progression.Seed, Is.EqualTo(seed));
            Assert.That(replay.RoomIndex, Is.Zero);
            Assert.That(Object.FindAnyObjectByType<PlaygroundHud>().GetComponent<Canvas>().enabled, Is.True);
        }

        private static void AssertSettingsBounds(MeridianShell shell)
        {
            var labels = shell.GetComponentsInChildren<TMP_Text>();
            var footer = labels.Single(t => t.text.Contains("to adjust")).rectTransform;
            var subtitle = labels.Single(t => t.text == "Changes apply immediately.").rectTransform;
            var mark = shell.GetComponentsInChildren<ShiftPrint>().Single(p => p.Shape == ShiftPrint.Cut.Selection).rectTransform;
            var boxes = shell.GetComponentsInChildren<RectTransform>().Where(r => r.name.StartsWith("Option "))
                .OrderBy(r => r.anchoredPosition.y).ToArray();
            Assert.That(boxes.Length, Is.EqualTo(8));
            var top = footer.anchoredPosition.y + footer.rect.height;
            foreach (var box in boxes)
            {
                Assert.That(box.anchoredPosition.y, Is.GreaterThan(top), box.name);
                Assert.That(box.rect.height, Is.EqualTo(mark.rect.height));
                foreach (var text in box.GetComponentsInChildren<TMP_Text>())
                    Assert.That(text.rectTransform.rect.height, Is.EqualTo(box.rect.height));
                top = box.anchoredPosition.y + box.rect.height;
            }
            Assert.That(top, Is.LessThan(subtitle.anchoredPosition.y));
            Assert.That(mark.anchoredPosition, Is.EqualTo(boxes[boxes.Length - 1].anchoredPosition));
        }

        private static IEnumerator LoadNext(MeridianShell previous)
        {
            var limit = Time.realtimeSinceStartup+25f;
            while (previous != null && Time.realtimeSinceStartup < limit) yield return null;
            Assert.That(previous == null, Is.True,"Shift transition was not completed");
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(MeridianShell.RunScene));
        }

        [UnityTest]
        public IEnumerator EveryFloorAndMultipleSeedsPreserveEntryClearanceAndOfferRealAlternatePaths()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route=Object.FindAnyObjectByType<SectorRoute>();
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            var owner=Object.FindAnyObjectByType<PlaygroundPlayer>();
            owner.enabled=false;
            var districts=new HashSet<MeridianHall.Wing>();
            var seeds=new[]{58731, 31, 92802, 24447};
            var count=0;
            var alternate=0;
            var ground=0;
            var max=0;
            foreach (var def in route.DebugLibrary)
            {
                if (def.Category == RoomCategory.Executor) continue;
                foreach (var seed in seeds)
                {
                    var node = new RouteNode(105, 3, def,seed%def.Variants.Length,RoomReward.None);
                    var room = Object.Instantiate(def.Prefab, Vector3.right*150f,Quaternion.Euler(0,90,0));
                    try
                    {
                        MeridianHall.Fit(room,node,seed,director);
                        var hall = room.GetComponent<MeridianHall>();
                        Assert.That(hall,Is.Not.Null,def.Id);
                        districts.Add(hall.District);
                        if (hall.AddedPaths > 0) alternate++;
                        if (hall.AddedGround > 0) ground++;
                        max=Mathf.Max(max,hall.StructureTriangles);
                        count++;
                        var shell=room.transform.Cast<Transform>().SingleOrDefault(t => t.name == "MERIDIAN / "+def.Id.ToUpperInvariant());
                        Assert.That(shell,Is.Not.Null,def.Id);
                        foreach(var box in shell.GetComponentsInChildren<BoxCollider>())
                        {
                            var b=new Bounds(box.transform.localPosition,box.size);
                            Assert.That(b.min.z,Is.GreaterThanOrEqualTo(4.75f),def.Id+" entry");
                            Assert.That(b.max.z,Is.LessThan(room.transform.InverseTransformPoint(room.Exit.position).z-2.67f),def.Id+" exit");
                            foreach(var spawn in room.Markers)
                            {
                                var p=room.transform.InverseTransformPoint(spawn.Point.position);
                                Assert.That(b.Intersects(new Bounds(p,new Vector3(1.5f,2f,1.5f))),Is.False,def.Id+" spawn "+p);
                            }
                        }
                    }
                    finally { Object.Destroy(room.gameObject); }
                    yield return null;
                }
            }
            Debug.Log($"MERIDIAN coverage / {count} plans; {districts.Count} districts; {alternate} gallery plans; {ground} ground plans; {max} peak baked triangles.");
            Assert.That(count,Is.GreaterThanOrEqualTo(60));
            Assert.That(districts.Count,Is.EqualTo(7));
            Assert.That(alternate,Is.GreaterThan(count/2));
            Assert.That(ground,Is.GreaterThan(count/5));
            Assert.That(max,Is.LessThan(90000));
        }

        [UnityTest]
        public IEnumerator ClockPunchWarnsBeforeContactChargesOnceAndRestoresWithGrace()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var owner = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            owner.enabled = false;
            owner.CameraRig.ReducedMotion = true;
            int index = System.Array.FindIndex(route.DebugLibrary, d => d.Id == "atrium");
            Assert.That(index, Is.GreaterThanOrEqualTo(0));
            Assert.That(route.DebugTravel(index, 0));
            var deadline = Time.realtimeSinceStartup + 8f;
            while (route.Transferring && Time.realtimeSinceStartup < deadline)
            {
                director.Advance(.05d, default);
                yield return null;
            }
            Assert.That(route.Transferring, Is.False);
            var room = route.ActiveRoom;
            var clock = room.Punch;
            Assert.That(clock, Is.Not.Null);
            Assert.That(clock.HistoryCapacity, Is.GreaterThan(0));
            Assert.That(route.Progression.DebugGrant(System.Array.Find(route.Progression.DebugDefinitions, definition => definition.Id == UpgradeId.EnergyCapacity)), Is.True);
            void Place(Vector3 point)
            {
                owner.PlaceAt(room.transform.TransformPoint(point), room.transform.rotation);
                Physics.SyncTransforms();
            }
            Place(new Vector3(0f,.86f,7.42f));
            director.Advance(TemporalTimeline.TickDuration, default);
            Assert.That(route.Current.State, Is.EqualTo(EncounterState.Active));
            var hp = owner.Combat.Health.Current;
            const float tick = 1f / 120f;
            for (int i = 0; i < 640 && clock.State.Phase != HazardPhase.Warning; i++)
                clock.Simulate(tick);
            Assert.That(clock.State.Phase, Is.EqualTo(HazardPhase.Warning));
            Assert.That(clock.State.Remaining, Is.GreaterThan(1.34f));
            var centre = clock.State.Center;
            var target = centre + Vector3.up * .83f + (clock.Pattern == PunchDie.Split ? Vector3.right * 2f : Vector3.zero);
            Place(target);
            Assert.That(clock.OnTarget, Is.True);
            clock.Capture(0);
            for (int i = 0; i < 174 && clock.State.Remaining > tick * 1.05f; i++)
                clock.Simulate(tick);
            Assert.That(owner.Combat.Health.Current, Is.EqualTo(hp));
            Assert.That(clock.State.Center, Is.EqualTo(centre));
            clock.Capture(1);
            for (int i = 0; i < 24; ++i) clock.Simulate(tick);
            Assert.That(clock.State.Hit, Is.True);
            Assert.That(owner.Combat.Health.Current, Is.EqualTo(hp - 7));
            clock.Restore(1);
            for (int i = 0; i < 39; ++i) clock.Simulate(tick);
            Assert.That(clock.State.Hit, Is.False);
            Assert.That(clock.State.Phase, Is.EqualTo(HazardPhase.Recovery));
            clock.Restore(0);
            Place(target + Vector3.up);
            Assert.That(clock.OnTarget, Is.False);
            for (int i = 0; i < 210; ++i) clock.Simulate(tick);
            Assert.That(clock.State.Phase, Is.EqualTo(HazardPhase.Recovery));
            Assert.That(clock.State.Hit, Is.False);
            Assert.That(owner.Combat.Health.Current, Is.EqualTo(hp - 7));

            // A wall transfer pays five independently of the acquired energy capacity.
            director.Energy.Spend(20f);
            var before = director.Energy.Current;
            owner.PlaceAt(room.transform.TransformPoint(target + Vector3.up), room.transform.rotation * Quaternion.Euler(0f, 0f, 90f));
            Physics.SyncTransforms();
            for (int visit = 0; visit < 2; ++visit)
            {
                clock.Restore(0);
                for (int i = 0; i < 210; ++i) clock.Simulate(tick);
                Assert.That(clock.State.Phase, Is.EqualTo(HazardPhase.Recovery));
                Assert.That(clock.Refunded, Is.EqualTo(visit == 0));
                Assert.That(director.Energy.Current, Is.EqualTo(before + 5f).Within(.0001f));
            }
            room.DisableHazards();
            Assert.That(clock.State.Armed, Is.False);
        }
    }
}
