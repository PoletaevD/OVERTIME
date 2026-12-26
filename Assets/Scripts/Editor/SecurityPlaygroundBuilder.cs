using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Overtime.Editor
{
    public sealed class SecurityPlaygroundBuilder
    {
        private const string ScenePath = "Assets/Scenes/Security Playground.unity";
        private const string ArtPath = "Assets/Art/Security Playground";
        private const string PrefabPath = "Assets/Prefabs/Security";
        private const int SecurityLayer = 8;
        private static readonly string[] s_names = { "Security Unit", "Surveillance Drone", "Laser Auditor", "Compliance Enforcer" };

        private readonly PlaygroundArt _art;
        private readonly Transform _room;
        private readonly Material _graphite = Load("Graphite Alloy");
        private readonly Material _shell = Load("Porcelain Shell");
        private readonly Material _cyan = Load("Cyan Guide");
        private readonly Material _orange = Load("Safety Orange");
        private readonly Material _violet = Load("Violet Guide");
        private readonly Material _trace = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Temporal Playground/Temporal Trace.mat");

        internal SecurityEnemy[] Enemies { get; private set; }

        internal SecurityPlaygroundBuilder(PlaygroundArt art, Transform room)
        {
            _art = art;
            _room = room;
        }

        [MenuItem("OVERTIME/Create Security Playground")]
        public static void Create()
        {
            CombatPlaygroundBuilder.Create(ScenePath, true);
        }

        internal TemporalActor[] Build(TemporalDirector director, bool crawlerTrial = false)
        {
            RegisterLayer();
            Directory.CreateDirectory(PrefabPath);
            AssetDatabase.Refresh();

            BuildArena(crawlerTrial);
            if (crawlerTrial)
            {
                var crawler = PlaceEnemy(GetPrefab(SecurityEnemyKind.WallCrawler), "WallCrawler", 105,
                    new Vector3(-2.2f, 7f - WallCrawlerNavigation.Clearance, 1.6f), director, null);
                crawler.transform.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.down);
                PrefabUtility.RecordPrefabInstancePropertyModifications(crawler.transform);
                Enemies = new[] { crawler };
                return new TemporalActor[] { crawler };
            }

            var projectiles = BuildPool(director);
            var guard = GetPrefab(SecurityEnemyKind.Guard);
            var drone = GetPrefab(SecurityEnemyKind.Drone);
            var auditor = GetPrefab(SecurityEnemyKind.Auditor);
            Enemies = new[]
            {
                PlaceEnemy(guard, "Security Unit 01", 101, new Vector3(-3.95f, 0.92f, 2.5f), director, projectiles,
                    new Vector3(-4.7f, 0.92f, 1.9f), new Vector3(-5.25f, 0.92f, 5.8f), new Vector3(-3.05f, 0.92f, 5.3f), new Vector3(-3.4f, 0.92f, 0.5f)),
                PlaceEnemy(guard, "Security Unit 02", 102, new Vector3(4.75f, 0.92f, 4.1f), director, projectiles,
                    new Vector3(5.35f, 0.92f, 2.1f), new Vector3(3.9f, 0.92f, 1.2f), new Vector3(2.7f, 0.92f, 5.9f), new Vector3(5.35f, 0.92f, 6.5f)),
                PlaceEnemy(drone, "Surveillance Drone", 103, new Vector3(-0.7f, 3.9f, 7.9f), director, projectiles,
                    new Vector3(-2.2f, 4.5f, 4.2f), new Vector3(-0.8f, 5.2f, 8.9f), new Vector3(2.2f, 3.7f, 8.4f), new Vector3(0.9f, 3.1f, 5.1f)),
                PlaceEnemy(auditor, "Laser Auditor", 104, new Vector3(3.15f, 2.86f, 10.1f), director, null)
            };

            var actors = new TemporalActor[Enemies.Length + 1];
            actors[0] = projectiles;
            Enemies.CopyTo(actors, 1);
            return actors;
        }

        private void BuildArena(bool crawlerTrial)
        {
            var geometry = PlaygroundSceneBuilder.Child("Live Trial Structures", _room);
            var elevated = PlaygroundSceneBuilder.Child("Upper Gallery", geometry);
            var cover = PlaygroundSceneBuilder.Child("Floor Cover", geometry);
            Barrier(cover, "Entry Blast Screen", 0f, -4.4f, 4.2f, crawlerTrial ? 4.6f : 1.8f, 0.87f);
            Barrier(cover, "West Load Rack", -1.55f, 0.55f, 1.65f, 2.28f, 1.1f);
            Barrier(cover, "East Checkpoint", 3.05f, -2.65f, 1.84f, 1.25f, 1.2f);
            Barrier(cover, "Central Inspection Pylon", -0.35f, 5.35f, 1.52f, 2.65f, 1.35f);
            Barrier(cover, "West Service Bench", -4.6f, 9.6f, 2.35f, 1.24f, 1.3f);

            Block(elevated, "Auditor Gallery", 3.65f, 0.975f, 10f, 3.9f, 1.95f, 4.05f, _graphite, true);
            Block(elevated, "Gallery Fascia", 3.65f, 1.64f, 7.96f, 3.82f, 0.22f, 0.055f, _orange);
            Block(elevated, "Gallery Step", 4.75f, 0.42f, 7.37f, 1.56f, 0.84f, 1.15f, _shell, true);
            Barrier(elevated, "Escape Hatch Housing", 3.0f, 12.68f, 2.1f, 1.12f, 0.86f);

            Block(elevated, "Overhead Line-of-Sight Baffle", 4.67f, 5.86f, 5.6f, 4.66f, 2.28f, 0.9f, _graphite, true);
            Block(elevated, "Baffle Safety Light", 4.65f, 4.78f, 5.13f, 4.55f, 0.10f, 0.07f, _orange);
            Block(elevated, "Ceiling Junction", -4.98f, 6.44f, 8.15f, 4.04f, 1.12f, 1.75f, _graphite, true);
            Block(elevated, "Junction Luminous Edge", -4.98f, 5.92f, 7.25f, 3.94f, 0.11f, 0.055f, _cyan);

            for (var index = 0; index < 4; index++)
            {
                var z = -6.9f + index * 1.1f;
                Block(geometry, "Ascent Route / Wall", -6.97f, 3.5f, z, 0.034f, 6.85f, 0.105f, _cyan);
                Block(geometry, "Ascent Route / Ceiling", -4.5f, 6.973f, z, 4.95f, 0.034f, 0.105f, _cyan);
            }

            Block(geometry, "Overhead Service Track", -1.3f, 6.971f, 5f, 0.085f, 0.034f, 14f, _violet);
            Block(geometry, "Overhead Service Track", -2.2f, 6.971f, 5f, 0.085f, 0.034f, 14f, _violet);
            var wallSign = PlaygroundArt.Label(_room, "WALL ACCESS   /   HOLD SPACE", new Vector3(-6.94f, 2.63f, -5.8f), 0.23f, new Color(0.37f, 0.91f, 0.97f));
            wallSign.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            PlaygroundArt.Label(elevated, "AUDITOR  /  CONTROLLED AREA", new Vector3(3.65f, 1.41f, 7.944f), 0.25f, Color.white);
            AddFill("Entry Fill", new Vector3(-3f, 5.3f, -4.5f), new Color(0.76f, 0.88f, 1f), 18f);
            AddFill("Arena Fill", new Vector3(2.1f, 5.15f, 2.05f), new Color(0.89f, 0.94f, 1f), 22f);
            AddFill("Gallery Fill", new Vector3(0.2f, 5.3f, 9.7f), new Color(1f, 0.87f, 0.74f), 17f);
        }

        private void Barrier(Transform parent, string name, float x, float z, float width, float height, float depth)
        {
            var shell = Block(parent, name, x, height * 0.5f, z, width, height, depth, _shell, true);
            var edge = depth * 0.5f + 0.026f;
            Block(parent, $"{shell.name} / Fascia", x, height * 0.34f, z - edge, width * 0.88f, height * 0.52f, 0.06f, _graphite);
            Block(parent, $"{shell.name} / Warning Edge", x, height * 0.88f, z - edge, width * 0.92f, 0.08f, 0.06f, _orange);
        }

        private void AddFill(string name, Vector3 position, Color color, float intensity)
        {
            var light = PlaygroundSceneBuilder.Child(name, _room).gameObject.AddComponent<Light>();
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.range = 12f;
            light.intensity = intensity;
            light.color = color;
        }

        internal TemporalProjectileEmitter BuildPool(TemporalDirector director, int capacity = 20)
        {
            var root = PlaygroundSceneBuilder.Child("Enemy Projectile Pool", _room);
            var slots = new Transform[capacity];
            for (var index = 0; index < slots.Length; index++)
            {
                var slot = PlaygroundSceneBuilder.Child($"Projectile Slot {index + 1:00}", root);
                slot.gameObject.SetActive(false);
                slots[index] = slot;
            }

            var pool = root.gameObject.AddComponent<TemporalProjectileEmitter>();
            PlaygroundSceneBuilder.Wire(pool, "_projectiles", slots, "_combatDirector", director);
            var data = new SerializedObject(pool);
            data.FindProperty("_automatic").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
            return pool;
        }

        internal GameObject GetPrefab(SecurityEnemyKind kind)
        {
            if (kind == SecurityEnemyKind.WallCrawler)
            {
                return WallCrawlerAssets.GetPrefab();
            }

            var name = s_names[(int)kind];
            var path = $"{PrefabPath}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            var root = new GameObject(name) { layer = SecurityLayer };
            var model = PlaygroundSceneBuilder.Child("Model", root.transform);
            var aim = kind is SecurityEnemyKind.Guard or SecurityEnemyKind.Enforcer ? null : PlaygroundSceneBuilder.Child("Aim Pivot", model);
            var recoil = aim == null ? null : PlaygroundSceneBuilder.Child("Recoil Pivot", aim);
            var wreck = aim == null ? null : PlaygroundSceneBuilder.Child("Wreck", root.transform);
            var rupture = BuildRupture(root.transform);
            var health = root.AddComponent<CombatHealth>();
            var presentation = root.AddComponent<SecurityEnemyPresentation>();
            var enemy = root.AddComponent<SecurityEnemy>();
            var body = root.AddComponent<BoxCollider>();
            Collider weak = null;
            Collider shield = null;
            CombatShield shieldFeedback = null;
            ComplianceEnforcerRig enforcer = null;
            Renderer shell;
            Renderer lens;
            var attackOrigin = kind == SecurityEnemyKind.Drone ? Vector3.zero : new Vector3(0f, 0.36f, 0f);
            if (kind == SecurityEnemyKind.Enforcer)
            {
                attackOrigin = ComplianceEnforcerAssets.SightOrigin;
            }

            if (aim != null)
            {
                aim.localPosition = attackOrigin;
                BuildWreck(wreck);
            }
            LineRenderer line = null;
            SecurityGuardRig guard = null;
            Configure(kind, enemy, presentation, health, attackOrigin);

            switch (kind)
            {
                case SecurityEnemyKind.Guard:
                    body.size = new Vector3(0.98f, 1.76f, 0.86f);
                    guard = BuildGuard(model, attackOrigin, out shell);
                    lens = null;
                    break;
                case SecurityEnemyKind.Drone:
                    shell = BuildDrone(model, recoil, wreck, body, enemy, out lens);
                    wreck.localPosition = new Vector3(0f, -0.68f, 0f);
                    break;
                case SecurityEnemyKind.Enforcer:
                    body.center = new Vector3(0f, 0.04f, 0f);
                    body.size = new Vector3(1.18f, 1.95f, 0.94f);
                    enforcer = ComplianceEnforcerAssets.Build(root.transform, model, out shell, out shield, out shieldFeedback, out weak);
                    lens = null;
                    break;
                default:
                    // Keep the body bottom flush with the model plinth (-0.915); preserve the head clearance.
                    body.center = new Vector3(0f, -0.115f, 0f);
                    body.size = new Vector3(1.48f, 1.60f, 1.38f);
                    var core = PlaygroundSceneBuilder.Child("Exposed Rear Power Cell", root.transform);
                    core.gameObject.layer = SecurityLayer;
                    var rearCell = core.gameObject.AddComponent<BoxCollider>();
                    weak = rearCell;
                    var fixedBase = PlaygroundSceneBuilder.Child("Fixed Base", root.transform);
                    shell = BuildAuditor(fixedBase, recoil, wreck, rearCell, out lens, out var beamMuzzleOffset);
                    var laserPresentation = new SerializedObject(presentation);
                    laserPresentation.FindProperty("_fixedBase").objectReferenceValue = fixedBase;
                    laserPresentation.FindProperty("_beamMuzzleOffset").floatValue = beamMuzzleOffset;
                    laserPresentation.ApplyModifiedPropertiesWithoutUndo();
                    line = AddLine(PlaygroundSceneBuilder.Child("Laser", root.transform).gameObject, 2);
                    line.transform.SetAsFirstSibling();
                    break;
            }

            PlaygroundSceneBuilder.Wire(presentation, "_model", model, "_aimPivot", aim, "_recoilPivot", recoil, "_wreck", wreck, "_rupture", rupture, "_shell", shell, "_lens", lens, "_beam", line, "_guard", guard, "_enforcer", enforcer);
            PlaygroundSceneBuilder.Wire(enemy, "_health", health, "_body", body, "_weakPoint", weak, "_shield", shield, "_shieldFeedback", shieldFeedback, "_presentation", presentation, "_enforcer", enforcer);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab != null ? prefab : throw new InvalidOperationException($"Failed to save {path}.");
        }

        internal static SecurityGuardRig BuildGuard(Transform model, Vector3 attackOrigin, out Renderer shell)
        {
            const string guardPath = "Assets/Models/Security Guard";
            var actor = InstantiateModel($"{guardPath}/SecurityGuard.fbx", model);
            actor.transform.localPosition = Vector3.down * 0.91f;
            var animator = actor.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            shell = actor.GetComponentInChildren<SkinnedMeshRenderer>();
            shell.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{guardPath}/M_SecurityGuard.mat");

            var rig = model.gameObject.AddComponent<SecurityGuardRig>();
            PlaygroundSceneBuilder.Wire(rig, "_animator", animator, "_idle", LoadClip("Rifle Idle"), "_run", LoadClip("Rifle Run"));
            rig.SetLoadout(new[]
            {
                BuildWeapon("ARC-01 Compliance", "MERIDIAN ARC-01/MERIDIAN ARC-01.fbx", "Muzzle_Point", "PowerCell", 0.85f, 0.66f, 0.16f),
                BuildWeapon("ARC-00 Directive", "MERIDIAN Directive 20261127/MERIDIAN Directive 20261127.fbx", "Socket_Emitter", "PowerCell", 1.15f, 0.44f, 0.13f),
                BuildWeapon("ARC-02 Termination", "MERIDIAN ARC-02/ARC02 Termination.fbx", "Emitter_Origin_Unity", "EnergyCell_Unity", 0.60f, 0.72f, 0.16f)
            });
            return rig;

            static GameObject InstantiateModel(string path, Transform parent)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                return (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            }

            static AnimationClip LoadClip(string name)
            {
                return Array.Find(AssetDatabase.LoadAllAssetsAtPath($"{guardPath}/Animations/{name}.fbx"),
                    asset => asset is AnimationClip && asset.name == name) as AnimationClip;
            }

            SecurityGuardRig.WeaponMount BuildWeapon(string definitionName, string modelPath, string muzzleName, string cellName, float scale, float reach, float cellTravel)
            {
                var definition = AssetDatabase.LoadAssetAtPath<WeaponDefinition>($"Assets/Settings/Weapons/{definitionName}.asset");
                var mount = PlaygroundSceneBuilder.Child(definitionName, model);
                var weapon = InstantiateModel($"Assets/Art/Weapons/{modelPath}", mount);
                weapon.transform.localScale *= scale;
                var sidearm = definition.Id == WeaponId.Directive;
                if (sidearm)
                {
                    weapon.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
                else if (definition.Id == WeaponId.Termination)
                {
                    var source = definition.Viewmodel.GetComponentsInChildren<MeshRenderer>(true);
                    foreach (var renderer in weapon.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        renderer.sharedMaterials = Array.Find(source, part => part.name == renderer.name).sharedMaterials;
                    }
                }

                var sockets = weapon.GetComponentsInChildren<Transform>(true);
                var emitter = Part(muzzleName);
                weapon.transform.localPosition += Vector3.forward * reach - InMount(emitter);
                var muzzle = emitter;
                if (definition.Id != WeaponId.Compliance)
                {
                    muzzle = PlaygroundSceneBuilder.Child("Muzzle_Point", mount);
                    muzzle.localPosition = InMount(emitter);
                }

                var grip = definition.Id switch
                {
                    WeaponId.Directive => InMount(Part("Socket_Grip")) + new Vector3(0.05f, -0.069f, -0.086f),
                    WeaponId.Termination => InMount(Part("Chassis_Unity")) + scale * new Vector3(0f, 0.13f, -0.28f) + new Vector3(0.06f, -0.052f, -0.088f),
                    _ => InMount(Part("GripSocket")) + new Vector3(0.054f, -0.085f, -0.086f)
                };
                var supportGrip = definition.Id switch
                {
                    WeaponId.Directive => InMount(Part("Socket_Grip")) + new Vector3(-0.065f, -0.047f, -0.044f),
                    WeaponId.Termination => InMount(Part("Chassis_Unity")) + scale * new Vector3(0f, 0.16f, 0.24f) + new Vector3(-0.084f, -0.034f, -0.133f),
                    _ => InMount(Part("SupportHandSocket")) + new Vector3(-0.075f, -0.079f, -0.089f)
                };
                var trigger = Hand("Trigger Hand IK", grip, Vector3.left, new Vector3(0f, 0.42f, 0.91f));
                var support = Hand("Support Hand IK", supportGrip,
                    sidearm ? new Vector3(0.86f, 0.50f, 0f) : new Vector3(0.35f, 0.94f, 0f),
                    sidearm ? new Vector3(0.25f, 0.25f, 0.93f) : new Vector3(0.48f, -0.18f, 0.86f));
                var cell = Part(cellName);
                var reload = Hand("Reload Hand IK", InMount(cell) + new Vector3(-0.063f, sidearm ? -0.029f : -0.061f, -0.045f),
                    new Vector3(0.75f, 0.66f, 0f), new Vector3(0.35f, -0.33f, 0.88f));
                mount.localPosition = attackOrigin + Vector3.right * SecurityGuardRig.BarrelSideOffset;
                mount.gameObject.SetActive(definition.Id == WeaponId.Compliance);
                return new SecurityGuardRig.WeaponMount(definition, mount, muzzle, trigger, support, reload, cell, cellTravel);

                Transform Part(string name) => Array.Find(sockets, part => part.name == name);
                Vector3 InMount(Transform part) => mount.InverseTransformPoint(part.position);
                Transform Hand(string name, Vector3 position, Vector3 palm, Vector3 fingers)
                {
                    var target = PlaygroundSceneBuilder.Child(name, mount);
                    target.SetLocalPositionAndRotation(position, Quaternion.LookRotation(palm, fingers));
                    return target;
                }
            }
        }

        private static Renderer BuildDrone(Transform model, Transform recoil, Transform wreck, BoxCollider body, SecurityEnemy enemy, out Renderer lens)
        {
            var path = $"{ArtPath}/Surveillance Drone.fbx";
            var imported = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (imported == null)
            {
                throw new InvalidOperationException($"Missing drone model at {path}.");
            }

            var armor = imported.transform.Find("Marked Armor")?.GetComponent<MeshRenderer>();
            var optic = imported.transform.Find("Active Optic")?.GetComponent<MeshRenderer>();
            if (armor == null || optic == null || optic.bounds.center.z <= 0f)
            {
                throw new InvalidOperationException($"Missing drone armor or forward optic in {path}.");
            }

            var armorMesh = armor.GetComponent<MeshFilter>().sharedMesh;
            var fallenShell = wreck.Find("Fallen Shell").GetComponent<MeshFilter>();
            fallenShell.sharedMesh = armorMesh;
            fallenShell.GetComponent<MeshRenderer>().sharedMaterial = armor.sharedMaterial;
            var armorSize = armorMesh.bounds.size;
            fallenShell.transform.localScale = new Vector3(0.62f / armorSize.x, 0.24f / armorSize.y, 0.68f / armorSize.z);

            var attackOrigin = optic.bounds.center;
            recoil.parent.localPosition = attackOrigin;
            Renderer shell = null;
            lens = null;
            var bounds = armor.bounds;
            foreach (var part in imported.GetComponentsInChildren<MeshRenderer>())
            {
                var gimballed = part == optic || part.name == "Optic Glass";
                var renderer = Object.Instantiate(part, gimballed ? recoil : model, false);
                renderer.name = part.name;
                if (gimballed)
                {
                    renderer.transform.localPosition -= attackOrigin;
                }

                if (part == armor)
                {
                    shell = renderer;
                }

                if (part == optic)
                {
                    lens = renderer;
                }

                if (part.name != "Antenna")
                {
                    bounds.Encapsulate(part.bounds);
                }
            }

            var settings = new SerializedObject(enemy);
            settings.FindProperty("_attackOrigin").vector3Value = attackOrigin;
            settings.FindProperty("_projectileMuzzleOffset").floatValue = optic.bounds.max.z - attackOrigin.z;
            settings.ApplyModifiedPropertiesWithoutUndo();
            body.center = bounds.center;
            body.size = bounds.size + Vector3.up * 0.15f;
            return shell;
        }

        private static Renderer BuildAuditor(Transform fixedBase, Transform recoil, Transform wreck, BoxCollider weakPoint, out Renderer lens, out float beamMuzzleOffset)
        {
            const float scale = 1.1f;
            const float floorHeight = -0.915f;
            var path = $"{ArtPath}/Laser Auditor/Laser Auditor.fbx";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null)
            {
                throw new InvalidOperationException($"Missing turret model at {path}.");
            }

            var plinth = source.transform.Find("Plinth")?.GetComponent<MeshRenderer>();
            var aperture = source.transform.Find("Laser Emitter Lens")?.GetComponent<MeshRenderer>();
            if (plinth == null || aperture == null)
            {
                throw new InvalidOperationException($"Missing turret plinth or emitter in {path}.");
            }

            fixedBase.localPosition = Vector3.up * floorHeight;
            var floorOffset = Vector3.down * (plinth.bounds.min.y * scale);
            var headOffset = Vector3.down * (aperture.bounds.center.y * scale);
            beamMuzzleOffset = aperture.bounds.max.z * scale;

            Renderer shell = null;
            lens = null;
            foreach (var part in source.GetComponentsInChildren<MeshRenderer>())
            {
                var fixedToBase = part.name is "Plinth" or "Pedestal" or "Rear Power Cell";
                var renderer = Object.Instantiate(part, fixedToBase ? fixedBase : recoil, false);
                renderer.name = part.name;
                renderer.transform.localPosition = part.transform.localPosition * scale + (fixedToBase ? floorOffset : headOffset);
                renderer.transform.localScale = part.transform.localScale * scale;

                switch (part.name)
                {
                    case "Upper Ceramic Shell":
                        shell = renderer;
                        break;
                    case "Laser Emitter Lens":
                        lens = renderer;
                        break;
                    case "Rear Power Cell":
                        weakPoint.transform.localPosition = fixedBase.localPosition + renderer.transform.localPosition;
                        weakPoint.transform.localScale = Vector3.one;
                        weakPoint.size = new Vector3(0.36f, 0.19f, 0.15f);
                        break;
                }
            }

            if (shell == null || lens == null)
            {
                throw new InvalidOperationException($"Missing turret shell or emitter in {path}.");
            }

            var fallenShell = wreck.Find("Fallen Shell");
            wreck.localPosition = Vector3.up * (plinth.bounds.size.y * scale - 0.08f);
            fallenShell.GetComponent<MeshFilter>().sharedMesh = shell.GetComponent<MeshFilter>().sharedMesh;
            fallenShell.GetComponent<MeshRenderer>().sharedMaterial = shell.sharedMaterial;
            fallenShell.localRotation *= shell.transform.localRotation;
            fallenShell.localScale = Vector3.one * (scale * 0.66f);
            return shell;
        }

        private Renderer Lens(Transform parent, string name, Vector3 position, float diameter, Material material)
        {
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = $"{name} / Aperture";
            rim.transform.SetParent(parent, false);
            rim.transform.localPosition = position;
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rim.transform.localScale = new Vector3(diameter * 1.35f, 0.11f, diameter * 1.35f);
            rim.GetComponent<Renderer>().sharedMaterial = _graphite;
            Object.DestroyImmediate(rim.GetComponent<Collider>());

            var glass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            glass.name = name;
            glass.transform.SetParent(parent, false);
            glass.transform.localPosition = position + Vector3.forward * 0.097f;
            glass.transform.localRotation = rim.transform.localRotation;
            glass.transform.localScale = new Vector3(diameter, 0.035f, diameter);
            var renderer = glass.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            Object.DestroyImmediate(glass.GetComponent<Collider>());
            return renderer;
        }

        private Transform BuildRupture(Transform root)
        {
            var burst = PlaygroundSceneBuilder.Child("Circuit Rupture", root);
            for (var index = 0; index < 4; index++)
            {
                var spark = Block(burst, "Arc", 0f, 0f, 0f, 0.082f, 0.67f, 0.08f, index < 2 ? _orange : _cyan);
                spark.localRotation = Quaternion.Euler(index * 47f, index * 41f, index * 53f);
            }

            burst.gameObject.SetActive(false);
            return burst;
        }

        private void BuildWreck(Transform wreck)
        {
            Block(wreck, "Fallen Shell", 0.25f, -0.66f, 0.03f, 0.62f, 0.24f, 0.68f, _shell).localRotation = Quaternion.Euler(13f, 28f, 20f);
            Block(wreck, "Drive Fragment", -0.29f, -0.75f, -0.19f, 0.5f, 0.22f, 0.39f, _graphite).localRotation = Quaternion.Euler(7f, -38f, -11f);
            Block(wreck, "Hot Core", 0.05f, -0.59f, -0.18f, 0.23f, 0.094f, 0.25f, _orange).localRotation = Quaternion.Euler(12f, 30f, 0f);
            wreck.gameObject.SetActive(false);
        }

        private void Configure(SecurityEnemyKind kind, SecurityEnemy enemy, SecurityEnemyPresentation presentation, CombatHealth health, Vector3 attackOrigin)
        {
            var drone = kind == SecurityEnemyKind.Drone;
            var turret = kind == SecurityEnemyKind.Auditor;
            var heavy = kind == SecurityEnemyKind.Enforcer;
            var healthData = new SerializedObject(health);
            healthData.FindProperty("_maximum").intValue = heavy ? 160 : turret ? 90 : drone ? 45 : 70;
            healthData.ApplyModifiedPropertiesWithoutUndo();

            var visualData = new SerializedObject(presentation);
            visualData.FindProperty("_kind").enumValueIndex = (int)kind;
            visualData.ApplyModifiedPropertiesWithoutUndo();

            var data = new SerializedObject(enemy);
            data.FindProperty("_kind").enumValueIndex = (int)kind;
            data.FindProperty("_attackOrigin").vector3Value = attackOrigin;
            data.FindProperty("_moveRadius").floatValue = heavy ? 0.62f : drone ? 0.80f : 0.48f;
            data.FindProperty("_moveSpeed").floatValue = heavy ? 3f : turret ? 0f : drone ? 4.5f : 5.25f;
            data.FindProperty("_detectionRange").floatValue = heavy ? 20f : turret ? 25f : drone ? 22f : 18f;
            data.FindProperty("_yawSpeed").floatValue = heavy ? ComplianceEnforcerAssets.YawSpeed : turret ? 500f : drone ? 420f : 320f;
            data.FindProperty("_pitchSpeed").floatValue = heavy ? 160f : turret ? 340f : drone ? 360f : 120f;
            data.FindProperty("_damage").intValue = heavy ? 18 : turret ? 30 : drone ? 13 : 8;
            data.FindProperty("_burstSize").intValue = drone || heavy ? 1 : 3;
            data.FindProperty("_cooldownSeconds").floatValue = heavy ? 1.8f : turret ? 2.2f : drone ? 1.65f : 1.3f;
            data.FindProperty("_projectileSpeed").floatValue = heavy ? 10f : drone ? 13.5f : 16f;
            data.FindProperty("_projectileRadius").floatValue = heavy ? 0.24f : drone ? 0.19f : 0.13f;
            data.FindProperty("_projectileLifetime").floatValue = heavy ? 2.7f : drone ? 2.6f : 2.2f;
            data.FindProperty("_flightHalfExtents").vector3Value = new Vector3(5.35f, 2.12f, 12f);
            if (heavy)
            {
                data.FindProperty("_preferredRange").floatValue = 4.5f;
                data.FindProperty("_weakPointMultiplier").floatValue = 2f;
                data.FindProperty("_reactionSeconds").floatValue = 0.50f;
            }

            data.ApplyModifiedPropertiesWithoutUndo();
        }

        internal SecurityEnemy PlaceEnemy(GameObject prefab, string name, int id, Vector3 position, TemporalDirector director, TemporalProjectileEmitter projectiles, params Vector3[] points)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _room);
            instance.name = name;
            instance.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, 180f, 0f));
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            var route = new Transform[points.Length];
            if (route.Length > 0)
            {
                var group = PlaygroundSceneBuilder.Child($"{name} Patrol", _room);
                for (var index = 0; index < route.Length; index++)
                {
                    route[index] = PlaygroundSceneBuilder.Child($"Waypoint {index + 1}", group);
                    route[index].localPosition = points[index];
                }
            }

            var enemy = instance.GetComponent<SecurityEnemy>();
            PlaygroundSceneBuilder.Wire(enemy, "_director", director, "_projectiles", projectiles, "_patrol", route);
            var data = new SerializedObject(enemy);
            data.FindProperty("_rewardId").intValue = id;
            data.ApplyModifiedPropertiesWithoutUndo();
            return enemy;
        }

        private Renderer Armor(Transform parent, string name, Vector3 position, Vector3 scale)
        {
            var part = PlaygroundSceneBuilder.Child(name, parent);
            part.SetLocalPositionAndRotation(position, Quaternion.identity);
            part.localScale = scale;
            var filter = part.gameObject.AddComponent<MeshFilter>();
            var path = $"{ArtPath}/{name}.obj";
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Mesh mesh)
                {
                    filter.sharedMesh = mesh;
                    break;
                }
            }

            if (filter.sharedMesh == null)
            {
                throw new InvalidOperationException($"Missing armor mesh at {path}.");
            }

            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _shell;
            return renderer;
        }

        private LineRenderer AddLine(GameObject host, int positions)
        {
            var line = host.AddComponent<LineRenderer>();
            line.sharedMaterial = _trace;
            line.positionCount = positions;
            line.useWorldSpace = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCapVertices = 3;
            line.enabled = false;
            return line;
        }

        private Transform Block(Transform parent, string name, float x, float y, float z, float width, float height, float depth, Material material, bool collision = false)
        {
            return _art.Block(parent, name, x, y, z, width, height, depth, material, collision);
        }

        private static Material Load(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Gravity Playground/{name}.mat");
        }

        private static void RegisterLayer()
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layer = tags.FindProperty("layers").GetArrayElementAtIndex(SecurityLayer);
            if (layer.stringValue.Length > 0 && layer.stringValue != "Security Enemy")
            {
                throw new InvalidOperationException($"Layer {SecurityLayer} is already assigned to {layer.stringValue}.");
            }

            layer.stringValue = "Security Enemy";
            tags.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
