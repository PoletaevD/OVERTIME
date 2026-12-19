#if UNITY_STANDALONE_WIN
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Overtime
{
    // Deliberately opt-in and batch-only. This follows the actual shell and ordinary scene
    // loads in a release Player (no Editor, test framework, debug travel or saved changes).
    internal static class MeridianPlayerCheck
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Schedule()
        {
            if (Application.isEditor || !Application.isBatchMode) return;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--meridian-check") < 0) return;
            Check();
        }

        private static async void Check()
        {
            int errors = 0;
            void Error(string _, string trace, LogType severity)
            {
                if (severity is LogType.Error or LogType.Exception or LogType.Assert) errors++;
            }
            Application.logMessageReceived += Error;
            int result = 1;
            try
            {
                await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
                var shell = Object.FindAnyObjectByType<MeridianShell>();
                Verify(shell != null && shell.Page == MeridianShell.Sheet.Title, "missing lobby");
                Verify(SceneManager.GetActiveScene().name == MeridianShell.TitleScene, "wrong entry scene");
                Verify(Object.FindAnyObjectByType<MeridianCalibre>() != null, "clock absent");
                Select(shell, 1, MeridianShell.Sheet.Manual);
                shell.Cancel();
                Select(shell, 2, MeridianShell.Sheet.Settings);
                shell.Cancel();
                Debug.Log("[MERIDIAN] Lobby, manual and settings OK");

                Select(shell, 3, MeridianShell.Sheet.Loading);
                shell = await Arrive(shell, MeridianShell.RunScene);
                var route = Object.FindAnyObjectByType<SectorRoute>();
                var director = Object.FindAnyObjectByType<TemporalDirector>();
                var hall = route.ActiveRoom.GetComponent<MeridianHall>();
                Verify(route.Orientation != null, "orientation room absent");
                shell.DepartOrientation();
                shell = await Arrive(shell, MeridianShell.RunScene);
                route = Object.FindAnyObjectByType<SectorRoute>();
                director = Object.FindAnyObjectByType<TemporalDirector>();
                hall = route.ActiveRoom.GetComponent<MeridianHall>();
                Verify(route.Orientation == null && route.RoomCount == 18, "campaign did not start fresh");
                Verify(hall != null && hall.StructureTriangles > 0, "missing floor geometry");
                Verify(director.HasLivingPlayer && route.Weapon.ActiveDefinition != null, "invalid opening loadout");
                Verify(MeridianReadouts.Active != null, "HUD absent");
                int seed = route.Progression.Seed;
                int plan = hall.Layout;
                int side = hall.Orientation;
                Debug.Log($"[MERIDIAN] Shift ready / seed {seed}, plan {plan}, {hall.StructureTriangles} triangles, EDGE {MeridianReadouts.Active.Edge}");
                shell.Cancel();
                Verify(shell.Page == MeridianShell.Sheet.Paused, "pause refused");
                var cursor = director.WorldTimeline.Cursor;
                await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
                Verify(director.WorldTimeline.Cursor == cursor, "world advanced while paused");
                Select(shell, 0, MeridianShell.Sheet.Closed);
                double due = Time.realtimeSinceStartupAsDouble + 3d;
                while (director.WorldTimeline.Cursor == cursor && Time.realtimeSinceStartupAsDouble < due)
                    await Awaitable.NextFrameAsync();
                Verify(director.WorldTimeline.Cursor != cursor, "world did not resume");
                Debug.Log("[MERIDIAN] Pause and resume OK");

                shell.Cancel();
                Select(shell, 3, MeridianShell.Sheet.Leave);
                Select(shell, 1, MeridianShell.Sheet.Loading);
                shell = await Arrive(shell, MeridianShell.RunScene);
                route = Object.FindAnyObjectByType<SectorRoute>();
                hall = route.ActiveRoom.GetComponent<MeridianHall>();
                Verify(route.Progression.Seed == seed && hall.Layout == plan && hall.Orientation == side, "seed replay mismatch");
                Verify(Object.FindObjectsByType<ShiftScore>(FindObjectsSortMode.None).Length == 1, "duplicate transport");
                Verify(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 1, "duplicate listener");
                shell.Cancel();
                Select(shell, 3, MeridianShell.Sheet.Leave);
                Select(shell, 3, MeridianShell.Sheet.Loading);
                shell = await Arrive(shell, MeridianShell.TitleScene);
                Verify(shell.Page == MeridianShell.Sheet.Title, "did not return to title");
                Verify(errors == 0, $"{errors} runtime errors");
                Debug.Log("[MERIDIAN] PASS / replay, single transport and return to title OK");
                result = 0;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MERIDIAN] FAIL / {ex}");
            }
            finally
            {
                Application.logMessageReceived -= Error;
                Application.Quit(result);
            }
        }

        private static void Select(MeridianShell shell, int index, MeridianShell.Sheet expected)
        {
            shell.Choose(index);
            shell.Accept();
            Verify(shell.Page == expected, $"expected {expected}, saw {shell.Page}");
        }

        private static async Awaitable<MeridianShell> Arrive(MeridianShell previous, string scene)
        {
            double due = Time.realtimeSinceStartupAsDouble + 25d;
            while (previous != null && Time.realtimeSinceStartupAsDouble < due) await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            Verify(previous == null && SceneManager.GetActiveScene().name == scene, $"could not load {scene}");
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            Verify(shell != null, $"missing terminal in {scene}");
            return shell;
        }

        private static void Verify(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }
    }
}
#endif
