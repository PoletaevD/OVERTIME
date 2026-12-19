using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Overtime.Editor
{
    internal static class WallCrawlerAssets
    {
        private const string Art = "Assets/Art/Security Playground/WallCrawler/";
        private const string PrefabPath = "Assets/Prefabs/Security/WallCrawler.prefab";
        private const string ScenePath = "Assets/Scenes/WallCrawler Playground.unity";

        [MenuItem("OVERTIME/Create WallCrawler Playground")]
        public static void CreateArena()
        {
            CombatPlaygroundBuilder.Create(ScenePath, true, true);
        }

        internal static GameObject GetPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null)
            {
                return existing;
            }

            var importer = (ModelImporter)AssetImporter.GetAtPath(Art + "WallCrawler.fbx");
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            var take = importer.defaultClipAnimations.Single().takeName;
            importer.clipAnimations = new[]
            {
                Clip("Idle", 1f, 2f, false),
                Clip("Run", 10f, 26f, true),
                Clip("Melee", 40f, 65f, false)
            };
            importer.SaveAndReimport();

            ModelImporterClipAnimation Clip(string name, float start, float end, bool loop) => new()
            {
                name = name,
                takeName = take,
                firstFrame = start,
                lastFrame = end,
                loopTime = loop,
                wrapMode = loop ? WrapMode.Loop : WrapMode.Once
            };

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(importer.assetPath);
            var animations = AssetDatabase.LoadAllAssetsAtPath(importer.assetPath).OfType<AnimationClip>().ToDictionary(clip => clip.name);
            var armor = SurfaceMaterial();
            var slash = Material("Claw Trail", "Overtime/WallCrawler Trail");
            var root = new GameObject("WallCrawler") { layer = LayerMask.NameToLayer("Security Enemy") };
            try
            {
                var model = (GameObject)Object.Instantiate(modelAsset, root.transform, false);
                model.name = "WallCrawler Model";
                model.transform.localPosition = Vector3.up * (0.537f - WallCrawlerNavigation.Clearance);
                var animation = model.GetComponent<Animation>();
                animation.playAutomatically = false;
                animation.enabled = false;
                var renderers = model.GetComponentsInChildren<MeshRenderer>();
                foreach (var renderer in renderers)
                {
                    renderer.sharedMaterials = Enumerable.Repeat(armor, renderer.sharedMaterials.Length).ToArray();
                }

                var health = root.AddComponent<CombatHealth>();
                var enemy = root.AddComponent<SecurityEnemy>();
                var presentation = root.AddComponent<WallCrawlerPresentation>();
                var body = root.AddComponent<BoxCollider>();
                body.center = new Vector3(0f, 0.02f, 0.04f);
                body.size = new Vector3(0.92f, 0.64f, 1.07f);
                var core = new GameObject("Rear Energy Module") { layer = root.layer };
                core.transform.SetParent(root.transform, false);
                core.transform.localPosition = new Vector3(0f, 0.06f, -0.57f);
                var weakPoint = core.AddComponent<BoxCollider>();
                weakPoint.size = new Vector3(0.54f, 0.28f, 0.17f);

                PlaygroundSceneBuilder.Wire(presentation, "_model", model, "_idle", animations["Idle"],
                    "_run", animations["Run"], "_melee", animations["Melee"], "_armor", renderers, "_effectMaterial", slash);
                PlaygroundSceneBuilder.Wire(enemy, "_health", health, "_body", body, "_weakPoint", weakPoint, "_crawler", presentation);
                var data = new SerializedObject(enemy);
                data.FindProperty("_kind").enumValueIndex = (int)SecurityEnemyKind.WallCrawler;
                data.FindProperty("_moveSpeed").floatValue = 3.8f;
                data.FindProperty("_yawSpeed").floatValue = 620f;
                data.FindProperty("_cooldownSeconds").floatValue = 0.45f;
                data.FindProperty("_damage").intValue = 18;
                data.FindProperty("_attackOrigin").vector3Value = new Vector3(0f, -0.035f, 0.68f);
                data.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Material SurfaceMaterial()
        {
            var material = Material("WallCrawler Armor", "Universal Render Pipeline/Lit");
            material.SetTexture("_BaseMap", Texture("BaseColor", true));
            material.SetTexture("_BumpMap", Texture("Normal", false, TextureImporterType.NormalMap));
            material.SetTexture("_MetallicGlossMap", Texture("Metallic Smoothness", false));
            material.SetTexture("_OcclusionMap", Texture("AO", false));
            material.SetTexture("_EmissionMap", Texture("Emission", true));
            material.SetFloat("_Smoothness", 1f);
            material.SetColor("_EmissionColor", new Color(1.7f, 1.7f, 1.7f));
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D Texture(string file, bool sRgb, TextureImporterType type = TextureImporterType.Default)
        {
            var path = Art + file + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = type;
            importer.sRGBTexture = sRgb;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material Material(string file, string shader)
        {
            var path = Art + file + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }
    }
}

