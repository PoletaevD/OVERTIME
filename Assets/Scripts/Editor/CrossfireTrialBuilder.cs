using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Overtime.Editor
{
    internal static class CrossfireTrialBuilder
    {
        internal const string Path = "Assets/Scenes/BH01 - Cross Index.unity";

        [MenuItem("Tools/OVERTIME/Prototypes/Play Cross Index (BH01)")]
        private static void Play()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Path);
            // Play this room even when a campaign start-scene override is configured.
            var previous = EditorSceneManager.playModeStartScene;
            SessionState.SetString("OT.BH01.Restore", previous == null ? "" : AssetDatabase.GetAssetPath(previous));
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Path);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void HookRestore() => EditorApplication.playModeStateChanged += state =>
        {
            var previous = SessionState.GetString("OT.BH01.Restore", "#");
            if (state != PlayModeStateChange.EnteredEditMode || previous == "#") return;
            EditorSceneManager.playModeStartScene = previous.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
            SessionState.EraseString("OT.BH01.Restore");
        };

        // Authoring recipe for the checked-in scene; not part of either campaign level.
        internal static TemporalActor[] Build(PlaygroundArt art, Transform room, CombatPlaygroundBuilder.Chamber chamber, TemporalDirector director)
        {
            var pool = new SecurityPlaygroundBuilder(art, room).BuildPool(director, 42);
            var nodes = new CombatTarget[4];
            var signals = new Transform[4];
            var orange = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Gravity Playground/Safety Orange.mat");
            var violet = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Gravity Playground/Violet Guide.mat");
            for (var n = 0; n < nodes.Length; n++)
            {
                var comb = n < 2;
                var p = comb ? new Vector3(n == 0 ? -3.4f : 3.4f, 4.65f, 8f) : new Vector3(-6.48f, 1.2f, n == 2 ? .5f : 8.5f);
                var node = nodes[n] = chamber.BuildDummy(comb ? "Ceiling comb" : "West fan", 201 + n, p, ceiling: comb);
                if (!comb) node.transform.rotation = Quaternion.Euler(0, -90, 0);
                var tag = node.GetComponentInChildren<TextMeshPro>();
                tag.text = comb ? "COMB" : "FAN";
                if (comb) tag.transform.localRotation = Quaternion.Euler(0, 0, 180f);
                var signal = signals[n] = PlaygroundSceneBuilder.Child("Charging tell", node.transform);
                for (var mark = -1; mark <= 1; mark++)
                {
                    var strip = art.Block(signal, "Charge bar", mark * .46f, .02f, -.22f, .12f, .70f, .04f, comb ? orange : violet, false);
                    if (!comb) strip.localRotation = Quaternion.Euler(0f, 0f, -mark * 28f);
                }
                signal.gameObject.SetActive(false);
            }
            var clear = PlaygroundArt.Label(room, "CROSS INDEX   /   CLEAR", new Vector3(0f, 3.5f, 1.85f), .46f, Color.cyan).gameObject;
            clear.SetActive(false);
            var trial = PlaygroundSceneBuilder.Child("Alternating banks", room).gameObject.AddComponent<CrossfireTrial>();
            PlaygroundSceneBuilder.Wire(trial, "_pool", pool, "_nodes", nodes, "_signals", signals, "_clear", clear);
            return new TemporalActor[] { trial, pool, nodes[0], nodes[1], nodes[2], nodes[3] };
        }
    }
}
