using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Overtime.Editor
{
    internal static class ComplianceEnforcerAssets
    {
        private const string ModelPath = "Assets/Models/Compliance Enforcer";
        private const string PrefabPath = "Assets/Prefabs/Security/Compliance Enforcer.prefab";
        private const string ShotgunPath = "Assets/Art/Weapons/MERIDIAN ARC-02/ARC02 Termination.fbx";
        private const float ShotgunScale = 0.51f;
        internal static readonly Vector3 SightOrigin = new(0f, 0.70f, 0.18f);
        internal const float YawSpeed = 180f;

        [MenuItem("OVERTIME/Update Compliance Enforcer Shield")]
        public static void UpdatePrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                if (root.GetComponent<ComplianceEnforcerRig>() is { } existingRig)
                {
                    var currentShield = root.transform.Find("Front Shield");
                    var shieldModel = currentShield.GetChild(0).gameObject;
                    FitShield(currentShield.GetComponent<BoxCollider>(), shieldModel.transform);
                    var mount = root.transform.Find("ARC-02 Termination");
                    FitShotgun(mount, mount.Find("ARC02 Termination").gameObject, Find(shieldModel, "Muzzle_Point_Unity"));
                    WireFracture(existingRig, currentShield, shieldModel.GetComponentInChildren<MeshRenderer>());
                    var settings = new SerializedObject(root.GetComponent<SecurityEnemy>());
                    settings.FindProperty("_yawSpeed").floatValue = YawSpeed;
                    settings.FindProperty("_shieldDurability").floatValue = 360f;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                    return;
                }

                var model = root.transform.Find("Model");
                ClearChildren(model);
                var shield = root.transform.Find("Front Shield");
                ClearChildren(shield);
                Object.DestroyImmediate(shield.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(shield.GetComponent<MeshFilter>());
                var wreck = root.transform.Find("Wreck");
                if (wreck != null)
                {
                    Object.DestroyImmediate(wreck.gameObject);
                }

                var rig = Build(root.transform, model, out var armor, out var hitbox, out var feedback, out var weakPoint);
                var enemy = root.GetComponent<SecurityEnemy>();
                PlaygroundSceneBuilder.Wire(enemy, "_enforcer", rig, "_shield", hitbox, "_shieldFeedback", feedback, "_weakPoint", weakPoint);
                var data = new SerializedObject(enemy);
                data.FindProperty("_attackOrigin").vector3Value = SightOrigin;
                data.FindProperty("_yawSpeed").floatValue = YawSpeed;
                data.ApplyModifiedPropertiesWithoutUndo();
                PlaygroundSceneBuilder.Wire(root.GetComponent<SecurityEnemyPresentation>(), "_enforcer", rig, "_shell", armor,
                    "_aimPivot", null, "_recoilPivot", null, "_wreck", null, "_lens", null);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        internal static ComplianceEnforcerRig Build(Transform root, Transform model, out Renderer armor, out Collider shieldHitbox,
            out CombatShield feedback, out Collider weakPoint)
        {
            var actor = Instantiate($"{ModelPath}/ComplianceEnforcer.fbx", model);
            actor.transform.localPosition = Vector3.down;
            var animator = actor.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            armor = actor.GetComponentInChildren<SkinnedMeshRenderer>();
            armor.sharedMaterial = Load<Material>($"{ModelPath}/M_Compliance Enforcer.mat");

            var shield = root.Find("Front Shield") ?? PlaygroundSceneBuilder.Child("Front Shield", root);
            shield.gameObject.layer = root.gameObject.layer;
            shield.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            shield.localScale = Vector3.one;
            var shieldAsset = Instantiate($"{ModelPath}/Shield/Compliance Enforcer Shield.fbx", shield);
            var surface = shieldAsset.GetComponentInChildren<MeshRenderer>();
            var materials = new Material[surface.sharedMaterials.Length];
            var armorIndex = 0;
            for (var index = 0; index < materials.Length; index++)
            {
                var name = surface.sharedMaterials[index].name;
                var materialName = name.Contains("glass", StringComparison.OrdinalIgnoreCase) ? "Shield Glass"
                    : name.Contains("indicators", StringComparison.OrdinalIgnoreCase) ? "Shield Indicators" : "Shield Armor";
                if (materialName == "Shield Armor")
                {
                    armorIndex = index;
                }
                materials[index] = Load<Material>($"{ModelPath}/Shield/{materialName}.mat");
            }
            surface.sharedMaterials = materials;

            var leftHand = PlaygroundSceneBuilder.Child("Left Shield Grip IK", shield);
            var grip = Find(shieldAsset, "Hand_Grip_Point_Unity");
            leftHand.SetLocalPositionAndRotation(shield.InverseTransformPoint(grip.position) + new Vector3(-0.18f, 0.018f, -0.035f),
                Quaternion.LookRotation(Vector3.forward, Vector3.up));
            var port = Find(shieldAsset, "Muzzle_Point_Unity");
            var hitbox = shield.GetComponent<BoxCollider>() ?? shield.gameObject.AddComponent<BoxCollider>();
            FitShield(hitbox, shieldAsset.transform);
            shieldHitbox = hitbox;
            feedback = shield.GetComponent<CombatShield>() ?? shield.gameObject.AddComponent<CombatShield>();
            PlaygroundSceneBuilder.Wire(feedback, "_surface", surface);
            var shieldData = new SerializedObject(feedback);
            shieldData.FindProperty("_materialIndex").intValue = armorIndex;
            shieldData.ApplyModifiedPropertiesWithoutUndo();

            var rear = root.Find("Exposed Rear Power Cell") ?? PlaygroundSceneBuilder.Child("Exposed Rear Power Cell", root);
            rear.gameObject.layer = root.gameObject.layer;
            rear.SetLocalPositionAndRotation(new Vector3(0f, 0.53f, -0.43f), Quaternion.identity);
            rear.localScale = Vector3.one;
            var cell = rear.GetComponent<BoxCollider>() ?? rear.gameObject.AddComponent<BoxCollider>();
            cell.size = new Vector3(0.45f, 0.34f, 0.23f);
            weakPoint = cell;

            var weapon = Load<WeaponDefinition>("Assets/Settings/Weapons/ARC-02 Termination.asset");
            var gun = PlaygroundSceneBuilder.Child("ARC-02 Termination", root);
            var shotgun = Instantiate(ShotgunPath, gun);
            var source = weapon.Viewmodel.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var renderer in shotgun.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.sharedMaterials = Array.Find(source, part => part.name == renderer.name).sharedMaterials;
            }

            var muzzle = PlaygroundSceneBuilder.Child("Shotgun Muzzle", gun);
            var trigger = PlaygroundSceneBuilder.Child("Right Trigger Grip IK", gun);
            FitShotgun(gun, shotgun, port);

            var rig = root.gameObject.AddComponent<ComplianceEnforcerRig>();
            PlaygroundSceneBuilder.Wire(rig, "_animator", animator, "_idle", Clip("Enforcer Idle"), "_walk", Clip("Enforcer Walk"),
                "_shield", shield, "_shieldGrip", leftHand, "_port", port, "_shieldCollider", hitbox,
                "_shotgun", gun, "_triggerGrip", trigger, "_muzzle", muzzle, "_weapon", weapon,
                "_strikeMaterial", Load<Material>("Assets/Art/Security Playground/WallCrawler/Claw Trail.mat"));
            WireFracture(rig, shield, surface);
            return rig;
        }

        private static void WireFracture(ComplianceEnforcerRig rig, Transform shield, Renderer surface)
        {
            var fragments = shield.Find("Fractured Shield");
            if (fragments == null)
            {
                var asset = Instantiate($"{ModelPath}/Shield/Fractured Shield.fbx", shield);
                fragments = asset.transform;
                fragments.localScale = Vector3.Scale(fragments.localScale, new Vector3(1.31f, 1f, 1f));
                foreach (var renderer in asset.GetComponentsInChildren<MeshRenderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (var index = 0; index < materials.Length; index++)
                    {
                        var name = materials[index] != null ? materials[index].name : string.Empty;
                        var material = name.Contains("glass", StringComparison.OrdinalIgnoreCase) ? "Shield Glass"
                            : name.Contains("indicators", StringComparison.OrdinalIgnoreCase) ? "Shield Indicators" : "Shield Armor";
                        materials[index] = Load<Material>($"{ModelPath}/Shield/{material}.mat");
                    }
                    renderer.sharedMaterials = materials;
                }
                asset.SetActive(false);
            }
            PlaygroundSceneBuilder.Wire(rig, "_shieldSurface", surface, "_shieldFragments", fragments,
                "_shieldCracks", Load<TextAsset>($"{ModelPath}/Shield/Shield Cracks.json"));
        }

        private static AnimationClip Clip(string name) =>
            Array.Find(AssetDatabase.LoadAllAssetsAtPath($"{ModelPath}/Animations/{name}.fbx"), asset => asset is AnimationClip && asset.name == name) as AnimationClip
            ?? throw new InvalidOperationException($"Missing Enforcer animation {name}.");

        private static Transform Find(GameObject asset, string name) =>
            Array.Find(asset.GetComponentsInChildren<Transform>(true), part => part.name == name)
            ?? throw new InvalidOperationException($"Missing {name} in {asset.name}.");

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException($"Missing Enforcer asset {path}.");

        private static GameObject Instantiate(string path, Transform parent) =>
            (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(path), parent);

        private static void FitShield(BoxCollider hitbox, Transform asset)
        {
            hitbox.transform.localPosition = new Vector3(0f, 0.465f, 0.56f);
            var importedScale = Load<GameObject>($"{ModelPath}/Shield/Compliance Enforcer Shield.fbx").transform.localScale;
            asset.localScale = Vector3.Scale(importedScale, new Vector3(1.31f, 1f, 1f));
            hitbox.center = new Vector3(0f, -0.265f, 0.266f);
            hitbox.size = new Vector3(1.96f, 2.30f, 0.19f);
        }

        private static void FitShotgun(Transform gun, GameObject model, Transform port)
        {
            model.transform.localScale = Load<GameObject>(ShotgunPath).transform.localScale * ShotgunScale;
            var muzzle = gun.Find("Shotgun Muzzle");
            muzzle.localPosition = gun.InverseTransformPoint(Find(model, "Emitter_Origin_Unity").position);
            var trigger = gun.Find("Right Trigger Grip IK");
            var chassis = gun.InverseTransformPoint(Find(model, "Chassis_Unity").position);
            trigger.SetLocalPositionAndRotation(chassis + ShotgunScale * new Vector3(0f, 0.13f, -0.28f) + new Vector3(0.06f, -0.052f, -0.088f),
                Quaternion.LookRotation(Vector3.left, new Vector3(0f, 0.42f, 0.91f)));
            gun.position += port.position + port.up * ComplianceEnforcerRig.MuzzleHeight
                + port.forward * ComplianceEnforcerRig.MuzzleProtrusion - muzzle.position;
        }

        private static void ClearChildren(Transform parent)
        {
            for (var index = parent.childCount - 1; index >= 0; index--)
            {
                Object.DestroyImmediate(parent.GetChild(index).gameObject);
            }
        }
    }
}
