using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Overtime.Editor
{
    public sealed partial class ExecutorAssetBuilder
    {
        private const string Art = "Assets/Art/Security Route/Executor";
        private const string RoutePrefabs = "Assets/Prefabs/Security Route";
        private const string Chamber = RoutePrefabs + "/Rooms/Temporal Containment Chamber";
        private const string Model = Art + "/Executor_EX01.fbx";
        private const string BossPrefab = RoutePrefabs + "/Executor_EX01.prefab";
        private const string RouteScene = "Assets/Scenes/Security Route Stage 05B.unity";
        private const string TestScene = "Assets/Scenes/Boss_Executor_Test.unity";
        private const float Scale = 1.65f;

        [MenuItem("OVERTIME/Build Executor Encounter")]
        private static void BuildFromMenu() => Build();

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetSceneByPath(RouteScene).isDirty || SceneManager.GetSceneByPath(TestScene).isDirty)
                throw new InvalidOperationException("Finish Play Mode and save the route and test scenes before rebuilding the encounter.");
            var builder = new ExecutorAssetBuilder();
            var boss = builder.BuildBoss();
            var chamber = builder.BuildArena(boss);
            builder.WireScene(RouteScene, chamber, false);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScene) == null && !AssetDatabase.CopyAsset(RouteScene, TestScene))
                throw new InvalidOperationException("The standalone Executor scene could not be created.");
            builder.WireScene(TestScene, chamber, true);
            AssetDatabase.SaveAssets();
            return BossPrefab + " | " + Chamber + " | " + TestScene;
        }

        private GameObject BuildBoss()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var clip = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Single(item => !item.name.StartsWith("__", StringComparison.Ordinal));
            var tuning = AssetDatabase.LoadAssetAtPath<ExecutorTuning>(Art + "/Executor Tuning.asset");
            if (tuning == null)
            {
                tuning = ScriptableObject.CreateInstance<ExecutorTuning>();
                AssetDatabase.CreateAsset(tuning, Art + "/Executor Tuning.asset");
            }
            var surfaces = ImportSurfaces();
            var root = new GameObject("Executor_EX01");
            try
            {
                var chassis = Child(root.transform, "Chassis");
                var roll = Child(chassis, "Roll Pivot");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, roll);
                instance.name = model.name;
                instance.transform.localScale *= Scale;
                var modelScale = instance.transform.localScale;
                var modelRotation = instance.transform.localRotation;
                var boss = root.AddComponent<ExecutorBossController>();
                boss.Tuning = tuning;
                boss.Vitality = root.AddComponent<CombatHealth>();
                Set(boss.Vitality, "_maximum", tuning.MaximumHealth);
                boss.Rig = root.AddComponent<ExecutorRig>();
                var rig = boss.Rig;
                rig.Chassis = chassis;
                rig.Ballast = roll;
                rig.ModelRoot = instance.transform;
                var parts = instance.GetComponentsInChildren<Transform>().ToDictionary(part => part.name);
                rig.Body = parts["Body_Rotation_Pivot"];
                rig.Laser = parts["Socket_Laser_Core"];
                rig.Bombardment = parts["Socket_Bombardment_Top"];
                rig.LowerLeftEmitter = parts["Socket_Shockwave_L"];
                rig.LowerRightEmitter = parts["Socket_Shockwave_R"];
                rig.Radial = Enumerable.Range(0, 8).Select(index => parts[$"Socket_Radial_{index:00}"]).ToArray();
                rig.Rings = new[] { "Ring_Inner", "Ring_Middle", "Ring_Outer", "Core_Inner_Ring", "Core_Outer_Ring" }.Select(name => parts[name]).ToArray();

                var nodeParents = new[] { "WeakPoint_Core", "WeakPoint_Side_L", "WeakPoint_Side_R", "WeakPoint_Top", "WeakPoint_Bottom_L", "WeakPoint_Bottom_R" };
                var nodeParts = new[]
                {
                    new[] { "Core_Armor_Shutter", "Core_Emitter", "Armor_Front_Lower", "Gyroscope" },
                    new[] { "Side_Armor_Hinge_L", "Side_Cartridge_Travel_L", "Cartridge_Guide_Tube_L_0", "Cartridge_Guide_Tube_L_1", "Cartridge_Guide_Tube_L_2" },
                    new[] { "Side_Armor_Hinge_R", "Side_Cartridge_Travel_R", "Cartridge_Guide_Tube_R_0", "Cartridge_Guide_Tube_R_1", "Cartridge_Guide_Tube_R_2" },
                    new[] { "Top_Armor", "Top_Extension_Mechanism", "WeakPoint_Top" },
                    new[] { "Bottom_Armor_L", "WeakPoint_Bottom_L" },
                    new[] { "Bottom_Armor_R", "WeakPoint_Bottom_R" }
                };
                var tracks = ClipTracks(clip, parts, nodeParts);
                var rigParts = tracks.Select(track => track.Part).ToArray();
                var sampled = new Dictionary<int, ExecutorRig.Pose[]>();
                foreach (var frame in new[] { 1, 49, 120, 140, 161, 299, 311, 325, 360 })
                {
                    clip.SampleAnimation(instance, (frame - 1f) / 24f);
                    instance.transform.localScale = modelScale;
                    instance.transform.localRotation = modelRotation;
                    sampled[frame] = rigParts.Select(part => new ExecutorRig.Pose(part)).ToArray();
                    if (frame == 49)
                    {
                        AimUpperEmitter(sampled[frame], rigParts, parts, chassis);
                        AimLowerEmitters(sampled[frame], rigParts, parts, chassis);
                    }
                }
                clip.SampleAnimation(instance, 160f / 24f);
                instance.transform.localScale = modelScale;
                instance.transform.localRotation = modelRotation;
                rig.FoldedSupport = FoldedEnvelope(instance, chassis, rig.Body.position);
                clip.SampleAnimation(instance, 0f);
                instance.transform.localScale = modelScale;
                instance.transform.localRotation = modelRotation;
                rig.CenterRest = chassis.InverseTransformPoint(rig.Body.position);
                rig.BodyLocalRest = rig.Body.localPosition;
                rig.BodyRest = Quaternion.Inverse(chassis.rotation) * rig.Body.rotation;
                rig.RingRest = rig.Rings.Select(ring => ring.localRotation).ToArray();
                var crown = Array.IndexOf(rigParts, parts["Top_Armor"]);
                var crownParent = rigParts[crown].parent;
                // The authored lift clears lateral fire. Slide the cap rearward on its drawbar for ceiling fire.
                sampled[49][crown].Position += crownParent.InverseTransformVector(-chassis.forward * .97f);
                rig.Joints = tracks.Select((track, i) => new ExecutorRig.Joint
                {
                    Part = track.Part, Node = track.Node, Travel = track.Travel,
                    Rest = sampled[1][i], PreFold = sampled[120][i], HalfFold = sampled[140][i], Fold = sampled[161][i],
                    Crouch = sampled[299][i], Launch = sampled[311][i], Air = sampled[325][i], Land = sampled[360][i], Open = sampled[49][i]
                }).ToArray();
                rig.Legs = new[] { "FL", "FR", "RL", "RR" }.Select(suffix => new ExecutorRig.Leg
                {
                    Mount = parts["Leg_" + suffix], Hip = parts["Hip_Pivot_" + suffix], Knee = parts["Knee_Pivot_" + suffix],
                    Foot = parts["Foot_Pivot_" + suffix], RestAnchor = chassis.InverseTransformPoint(parts["Foot_Pivot_" + suffix].position)
                }).ToArray();

                foreach (var decal in new[] { "Decal_MERIDIAN", "Decal_EX-01" })
                    parts[decal].position += chassis.forward * .056f;

                var renderers = instance.GetComponentsInChildren<MeshRenderer>();
                foreach (var surface in renderers)
                {
                    var materials = surface.sharedMaterials;
                    for (var index = 0; index < materials.Length; index++)
                    {
                        if (materials[index] != null && surfaces.TryGetValue(materials[index].name, out var replacement)) materials[index] = replacement;
                    }
                    surface.sharedMaterials = materials;
                    if (surface.bounds.size.sqrMagnitude < .24f)
                        surface.shadowCastingMode = ShadowCastingMode.Off;
                }
                rig.HotSurfaces = renderers.Where(r => r.sharedMaterials.Any(m => m != null && m.name is "M_Meridian_Emission_Red" or "M_Executor_Core_Emission")).ToArray();
                rig.NodeSurfaces = new Renderer[6];
                rig.Nodes = new Collider[6];
                var apertures = new List<ExecutorRig.Aperture>(3);
                var colors = new[] { "Core_Emission", "WeakPoint_Side_L", "WeakPoint_Side_R", "WeakPoint_Top", "WeakPoint_Bottom_L", "WeakPoint_Bottom_R" };
                for (var index = 0; index < nodeParents.Length; index++)
                {
                    var part = parts[nodeParents[index]];
                    var emitterRenderer = part.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.sharedMaterials.Any(m => m != null && m.name.EndsWith(colors[index], StringComparison.Ordinal)));
                    rig.NodeSurfaces[index] = emitterRenderer;
                    var host = Child(emitterRenderer != null ? emitterRenderer.transform : part, "Energy node hitbox");
                    host.gameObject.layer = 8;
                    var mesh = host.parent.GetComponent<MeshFilter>()?.sharedMesh;
                    var scale = Mathf.Max(.0001f, Mathf.Abs(host.lossyScale.x));
                    if (index == 3)
                    {
                        host.position = host.parent.TransformPoint(mesh != null ? mesh.bounds.center : Vector3.zero) - chassis.up * .028f;
                        host.rotation = chassis.rotation;
                        var upper = host.gameObject.AddComponent<BoxCollider>();
                        upper.size = new Vector3(.69f, .19f, .69f) / scale;
                        rig.Nodes[index] = upper;
                        apertures.Add(new ExecutorRig.Aperture
                        {
                            Node = ExecutorNodes.Upper, Collider = upper, ClosedDimensions = upper.size,
                            OpenDimensions = new Vector3(1.02f, .56f, 1.02f) / scale
                        });
                    }
                    else
                    {
                        var hitbox = host.gameObject.AddComponent<SphereCollider>();
                        hitbox.center = mesh != null ? mesh.bounds.center : Vector3.zero;
                        hitbox.radius = (index == 0 ? .29f : index >= 4 ? .21f : .19f) / scale;
                        rig.Nodes[index] = hitbox;
                        if (index >= 4)
                        {
                            apertures.Add(new ExecutorRig.Aperture
                            {
                                Node = (ExecutorNodes)(1 << index), Collider = hitbox, ClosedDimensions = Vector3.one * hitbox.radius,
                                OpenDimensions = Vector3.one * (.42f / scale)
                            });
                        }
                    }
                }
                rig.Apertures = apertures.ToArray();
                var plates = renderers.Where(IsArmor).ToArray();
                var armor = new List<Collider>(plates.Length + 4);
                foreach (var renderer in plates)
                {
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    var hit = Child(renderer.transform, "Armor hitbox");
                    hit.gameObject.layer = 8;
                    if (renderer.name is "Crown_Lid" or "Bottom_Armor_Plug_L" or "Bottom_Armor_Plug_R")
                    {
                        var collision = hit.gameObject.AddComponent<BoxCollider>();
                        collision.center = mesh.bounds.center;
                        collision.size = mesh.bounds.size * .96f;
                        armor.Add(collision);
                    }
                    else
                    {
                        var collision = hit.gameObject.AddComponent<MeshCollider>();
                        collision.sharedMesh = mesh;
                        armor.Add(collision);
                    }
                }
                // The bearing and mechanical bulk provide an armored explosion sample inside the physical shell.
                var bearing = Child(rig.Body, "Armored bearing");
                bearing.gameObject.layer = 8;
                var bearingCollider = bearing.gameObject.AddComponent<BoxCollider>();
                var bearingScale = Mathf.Abs(bearing.lossyScale.x);
                bearingCollider.size = new Vector3(1.75f, 1.43f, 1.48f) / bearingScale;
                armor.Insert(0, bearingCollider);
                foreach (var leg in rig.Legs)
                {
                    var hit = Child(leg.Knee, "Armored knee");
                    hit.gameObject.layer = 8;
                    var collider = hit.gameObject.AddComponent<BoxCollider>();
                    collider.size = Vector3.one * (.56f / Mathf.Abs(hit.lossyScale.x));
                    armor.Add(collider);
                }
                rig.Armor = armor.ToArray();
                Physics.SyncTransforms();
                boss.BreakableArmor = BuildFracture(root, rig, parts);

                boss.Vfx = root.AddComponent<ExecutorVfx>();
                var shader = Shader.Find("Overtime/Executor/Temporal Plasma");
                boss.Vfx.Energy = Material("Plasma Envelope", shader);
                boss.Vfx.Core = Material("Plasma Ignition", shader);
                boss.Vfx.Core.SetFloat("_Core", 1f);
                EditorUtility.SetDirty(boss.Vfx.Core);
                boss.Audio = root.AddComponent<ExecutorAudio>();
                boss.Audio.Clips = Enum.GetNames(typeof(ExecutorCue)).Select(name => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Art}/Audio/{name}.wav")).ToArray();
                if (boss.Audio.Clips.Any(clipAsset => clipAsset == null)) throw new InvalidOperationException("Executor spatial audio bank is incomplete.");
                boss.Audio.Impulse = root.AddComponent<CinemachineImpulseSource>();
                boss.Audio.Impulse.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
                boss.Audio.Impulse.ImpulseDefinition.ImpulseDuration = .42f;
                boss.Audio.Impulse.ImpulseDefinition.ImpulseChannel = 16;
                return PrefabUtility.SaveAsPrefabAsset(root, BossPrefab);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private Vector3[] FoldedEnvelope(GameObject model, Transform reference, Vector3 pivot)
        {
            var samples = new List<Vector3>(42000);
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                foreach (var vertex in filter.sharedMesh.vertices)
                    samples.Add(reference.InverseTransformDirection(filter.transform.TransformPoint(vertex) - pivot));
            }
            var envelope = new HashSet<Vector3>();
            for (var sample = 0; sample < 90; sample++)
            {
                var y = 1f - 2f * sample / 89f;
                var angle = sample * 2.39996323f;
                var r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                var direction = new Vector3(r * Mathf.Cos(angle), y, r * Mathf.Sin(angle));
                var extreme = float.NegativeInfinity;
                var candidate = Vector3.zero;
                foreach (var vertex in samples)
                {
                    var projection = Vector3.Dot(direction, vertex);
                    if (projection <= extreme) continue;
                    extreme = projection;
                    candidate = vertex;
                }
                envelope.Add(candidate);
            }
            return envelope.ToArray();
        }

        private bool IsArmor(MeshRenderer entry)
        {
            var name = entry.name;
            return name.Contains("_Housing", StringComparison.Ordinal) || name.StartsWith("Armor_Top_", StringComparison.Ordinal)
                || name.Contains("Shutter_Plate", StringComparison.Ordinal) || name.Contains("Plate_Core_Shutter", StringComparison.Ordinal)
                || name.Contains("Cap_Plate", StringComparison.Ordinal)
                || name.StartsWith("Side_Door_Backing", StringComparison.Ordinal)
                || (entry.transform.parent.name is "Core_Armor_Shutter" or "Top_Armor" or "Bottom_Armor_L" or "Bottom_Armor_R" or "Side_Armor_Hinge_L" or "Side_Armor_Hinge_R"
                    && entry.GetComponent<MeshFilter>().sharedMesh.vertexCount > 23);
        }

        private void AimUpperEmitter(ExecutorRig.Pose[] poses, Transform[] tracks, Dictionary<string, Transform> parts, Transform chassis)
        {
            var carriage = parts["Top_Extension_Mechanism"];
            var node = parts["WeakPoint_Top"];
            var socket = parts["Socket_Bombardment_Top"];
            var carriageIndex = Array.IndexOf(tracks, carriage);
            var nodeIndex = Array.IndexOf(tracks, node);
            var outward = (chassis.forward + chassis.up * .5f).normalized;
            var tilt = Quaternion.FromToRotation(socket.forward, outward);
            poses[carriageIndex].Position += carriage.parent.InverseTransformVector(chassis.forward * .50f + chassis.up * .19f);
            poses[nodeIndex].Position += node.parent.InverseTransformVector(chassis.forward * .35f);
            poses[nodeIndex].Rotation = Quaternion.Inverse(node.parent.rotation) * tilt * node.rotation;
        }

        private void AimLowerEmitters(ExecutorRig.Pose[] poses, Transform[] tracks, Dictionary<string, Transform> parts, Transform chassis)
        {
            foreach (var suffix in new[] { "L", "R" })
            {
                var node = parts["WeakPoint_Bottom_" + suffix];
                var shutter = parts["Bottom_Armor_" + suffix];
                var socket = parts["Socket_Shockwave_" + suffix];
                var nodeIndex = Array.IndexOf(tracks, node);
                var shutterIndex = Array.IndexOf(tracks, shutter);
                var side = Mathf.Sign(Vector3.Dot(node.position - chassis.position, chassis.right));
                var desired = (chassis.forward + chassis.up * .19f + chassis.right * (.12f * side)).normalized;
                var aim = Quaternion.FromToRotation(socket.forward, desired);
                poses[nodeIndex].Rotation = Quaternion.Inverse(node.parent.rotation) * aim * node.rotation;
                poses[nodeIndex].Position += node.parent.InverseTransformVector(chassis.forward * .53f + chassis.up * .26f);
                var swing = Quaternion.AngleAxis(side * 40f, chassis.up);
                poses[shutterIndex].Rotation = Quaternion.Inverse(shutter.parent.rotation) * swing * shutter.rotation;
                poses[shutterIndex].Position += shutter.parent.InverseTransformVector(chassis.right * (side * .49f) + chassis.up * .29f - chassis.forward * .18f);
            }
        }

        private List<(Transform Part, ExecutorNodes Node, bool Travel)> ClipTracks(AnimationClip clip, Dictionary<string, Transform> parts, string[][] nodeParts)
        {
            var tracks = new Dictionary<Transform, (ExecutorNodes Node, bool Travel)>();
            for (var index = 0; index < nodeParts.Length; index++)
                foreach (var name in nodeParts[index]) tracks[parts[name]] = ((ExecutorNodes)(1 << index), false);

            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                var part = binding.path.Split('/').Last();
                if (!parts.TryGetValue(part, out var target) || tracks.ContainsKey(target)) continue;
                if (part.StartsWith("Leg_", StringComparison.Ordinal) || part.StartsWith("Hip_Pivot", StringComparison.Ordinal) ||
                    part.StartsWith("Knee_Pivot", StringComparison.Ordinal) || part.StartsWith("Foot_Pivot", StringComparison.Ordinal) ||
                    part.StartsWith("Mount_Telescope", StringComparison.Ordinal)) tracks[target] = (ExecutorNodes.None, true);
            }
            return tracks.Select(track => (track.Key, track.Value.Node, track.Value.Travel)).ToList();
        }

        private Dictionary<string, Material> ImportSurfaces()
        {
            var source = JsonUtility.FromJson<SourceMaterials>(File.ReadAllText(Art + "/ExecutorSurfaceSource.json"));
            var result = new Dictionary<string, Material>();
            foreach (var entry in source.Materials)
            {
                var material = Material(entry.Name, Shader.Find("Universal Render Pipeline/Lit"));
                material.SetColor("_BaseColor", ColorFrom(entry.Color));
                material.SetFloat("_Metallic", entry.Metallic);
                material.SetFloat("_Smoothness", entry.Smoothness);
                if (entry.Intensity > 0f)
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", ColorFrom(entry.Emission) * entry.Intensity);
                }
                if (entry.Name is "M_Meridian_Logo" or "M_Executor_EX01_Marking")
                {
                    var texture = entry.Name == "M_Meridian_Logo" ? "Decal_MERIDIAN_Albedo" : "EX-01_Albedo";
                    material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{texture}.png"));
                    material.SetColor("_BaseColor", Color.white);
                    material.SetFloat("_AlphaClip", 1f);
                    material.SetFloat("_Cutoff", .42f);
                    material.SetFloat("_Cull", (float)CullMode.Off);
                    material.doubleSidedGI = true;
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.renderQueue = (int)RenderQueue.AlphaTest;
                }
                EditorUtility.SetDirty(material);
                result.Add(entry.Name, material);
            }
            return result;
        }

        private Material Material(string title, Shader shader)
        {
            var folder = Art + "/Materials";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Art, "Materials");
            var path = folder + "/" + title + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = title };
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        private Color ColorFrom(float[] rgba) => new(rgba[0], rgba[1], rgba[2], rgba[3]);

        private Transform Child(Transform parent, string title, Vector3 position = default)
        {
            var child = new GameObject(title).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        private void Set(Object target, string field, object data)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field) ?? throw new InvalidOperationException(target.name + "." + field);
            switch (data)
            {
                case int number: property.intValue = number; break;
                case string label: property.stringValue = label; break;
                case Object[] objects:
                    property.arraySize = objects.Length;
                    for (var index = 0; index < objects.Length; index++) property.GetArrayElementAtIndex(index).objectReferenceValue = objects[index];
                    break;
                case Object reference: property.objectReferenceValue = reference; break;
                case null: property.objectReferenceValue = null; break;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private void WireScene(string path, RoomDefinition chamber, bool test)
        {
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(path);
            var opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var roots = scene.GetRootGameObjects();
                var route = roots.Select(root => root.GetComponentInChildren<SectorRoute>(true)).First(value => value != null);
                var director = roots.Select(root => root.GetComponentInChildren<TemporalDirector>(true)).First(value => value != null);
                var ui = roots.Select(root => root.GetComponentInChildren<SectorHud>(true)).First(value => value != null);
                var camera = roots.Select(root => root.GetComponentInChildren<CinemachineCamera>(true)).First(value => value != null);
                var listener = camera.GetComponent<CinemachineImpulseListener>() ?? camera.gameObject.AddComponent<CinemachineImpulseListener>();
                listener.ChannelMask |= 16;
                Set(route, "_executorChamber", chamber);
                var canvas = ui.GetComponentInParent<Canvas>();
                BuildHud(ui.gameObject, canvas, route);
                if (test)
                {
                    var placed = route.GetComponentInChildren<ExecutorArena>(true);
                    if (placed == null) placed = ((GameObject)PrefabUtility.InstantiatePrefab(chamber.Prefab.gameObject, route.transform)).GetComponent<ExecutorArena>();
                    Set(route, "_executorTestRoom", placed.GetComponent<RoomRuntime>());
                    var debug = route.GetComponent<ExecutorDebugPanel>() ?? route.gameObject.AddComponent<ExecutorDebugPanel>();
                    debug.Director = director;
                    debug.Route = route;
                    var legacyDebug = ui.GetComponent<UpgradeDebugHud>();
                    if (legacyDebug != null) Object.DestroyImmediate(legacyDebug);
                }

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                if (previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        private void BuildHud(GameObject host, Canvas canvas, SectorRoute route)
        {
            var existing = canvas.transform.Find("Executor Readout");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            var hud = host.GetComponent<ExecutorBossHud>() ?? host.AddComponent<ExecutorBossHud>();
            hud.Route = route;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            var panel = Rect(canvas.transform, "Executor Readout", new Vector2(0f, -23f), new Vector2(698f, 84f), new Vector2(.5f, 1f));
            panel.pivot = new Vector2(.5f, 1f);
            hud.Panel = panel.gameObject.AddComponent<CanvasGroup>();
            hud.Panel.interactable = false;
            hud.Panel.blocksRaycasts = false;
            Shade(panel, "Graphite / back plate", new Vector2(0f, -42f), new Vector2(698f, 84f), new Color(.028f, .039f, .047f, .94f));
            Shade(panel, "Upper hairline", new Vector2(0f, -1f), new Vector2(698f, 2f), new Color(.31f, .38f, .41f));
            Shade(panel, "Lower hairline", new Vector2(0f, -83f), new Vector2(698f, 2f), new Color(.18f, .23f, .28f));
            Shade(panel, "Meridian red key", new Vector2(-344f, -41f), new Vector2(9f, 78f), new Color(.87f, .19f, .13f));
            Label(panel, "MERIDIAN EXECUTOR", new Vector2(-171f, -19f), new Vector2(325f, 28f), 25f, TextAlignmentOptions.Left);
            var designation = Label(panel, "EX-01", new Vector2(278f, -19f), new Vector2(118f, 28f), 22f, TextAlignmentOptions.Right);
            designation.color = new Color(.88f, .35f, .28f);
            hud.Protocol = Label(panel, "LOCKDOWN", new Vector2(-197f, -67f), new Vector2(272f, 22f), 15f, TextAlignmentOptions.Left);
            hud.Transition = Label(panel, "", new Vector2(0f, -115f), new Vector2(720f, 28f), 23f, TextAlignmentOptions.Center);
            hud.HitType = Label(panel, "", new Vector2(0f, -501f), new Vector2(260f, 24f), 16f, TextAlignmentOptions.Center);
            hud.HitMarker = Label(panel, "", new Vector2(0f, -517f), new Vector2(42f, 42f), 31f, TextAlignmentOptions.Center);
            hud.Segments = new Image[3];
            hud.PhaseMarkers = new Image[3];
            var x = -333f;
            for (var index = 0; index < 3; index++)
            {
                var width = index == 0 ? 190f : 226f;
                var center = x + width * .5f;
                Shade(panel, "Health track", new Vector2(center, -43f), new Vector2(width, 10f), new Color(.12f, .16f, .20f));
                var fill = Shade(panel, "Health segment " + index, new Vector2(center, -43f), new Vector2(width, 8f), Color.red);
                fill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Right;
                hud.Segments[index] = fill;
                hud.PhaseMarkers[index] = Shade(panel, "Phase indicator " + index, new Vector2(272f + index * 24f, -67f), new Vector2(15f, 4f), Color.red);
                x += width + 10f;
            }
            panel.gameObject.SetActive(false);
        }

        private RectTransform Rect(Transform parent, string title, Vector2 position, Vector2 size, Vector2 anchor)
        {
            var rect = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private Image Shade(Transform parent, string title, Vector2 position, Vector2 size, Color tint)
        {
            var graphic = Rect(parent, title, position, size, new Vector2(.5f, 1f)).gameObject.AddComponent<Image>();
            graphic.color = tint;
            graphic.raycastTarget = false;
            return graphic;
        }

        private TMP_Text Label(Transform parent, string title, Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            var label = Rect(parent, title.Length == 0 ? "Dynamic text" : title, position, size, new Vector2(.5f, 1f)).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = title;
            label.font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            label.fontSize = fontSize;
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 4;
            label.alignment = align;
            label.color = new Color(.92f, .95f, .96f);
            label.raycastTarget = false;
            return label;
        }

        [Serializable] private sealed class SourceMaterials { public SourceMaterial[] Materials = null; }
        [Serializable] private sealed class SourceMaterial
        {
            public string Name = null;
            public float[] Color = null, Emission = null;
            public float Metallic = 0f, Smoothness = 0f, Intensity = 0f;
        }
    }
}

