using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Overtime.Editor
{
    public sealed partial class ExecutorAssetBuilder
    {
        private const float Radius = 20f;
        private const float Ceiling = 16f;
        private const float Aperture = 2.4f;
        private const float GateHeight = 3.6f;
        private readonly Vector3 _center = Vector3.forward * Radius;

        private RoomDefinition BuildArena(GameObject bossPrefab)
        {
            var room = new GameObject("Temporal Containment Chamber");
            try
            {
                var architecture = Child(room.transform, "Architecture");
                var visual = Child(architecture, "Porcelain, graphite and containment rails");
                var colliders = Child(architecture, "Continuous gravity envelope");
                var arena = room.AddComponent<ExecutorArena>();
                arena.Center = Child(room.transform, "Chamber Center", _center);
                arena.Radius = Radius;
                arena.Height = Ceiling;
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                var shell = Finish("Chamber Porcelain", lit, new Color(.56f, .60f, .63f), .19f, .49f);
                var tile = Finish("Chamber Deck", lit, new Color(.34f, .39f, .43f), .34f, .48f);
                var graphite = Finish("Chamber Graphite", lit, new Color(.038f, .051f, .067f), .65f, .55f);
                var metal = Finish("Chamber Titanium", lit, new Color(.19f, .23f, .26f), .71f, .47f);
                var light = Finish("Chamber Light Guides", lit, new Color(.79f, .89f, 1f), .1f, .36f, new Color(.62f, .79f, 1f) * 2.7f);
                var red = Finish("Chamber Alert Rails", lit, new Color(.31f, .035f, .022f), .18f, .53f, new Color(1f, .026f, .012f));
                var glass = Finish("Chamber Observation Glass", lit, new Color(.055f, .095f, .12f), .63f, .84f, new Color(.03f, .10f, .14f));
                var shellGeo = new Surface();
                var floorGeo = new Surface();
                var roofGeo = new Surface();
                var tileGeo = new Surface();
                var whiteGeo = new Surface();
                var darkGeo = new Surface();
                var steelGeo = new Surface();
                var railGeo = new Surface();
                var alertGeo = new Surface();
                var glassGeo = new Surface();
                var wallHalf = Radius * Mathf.Tan(Mathf.PI / ExecutorArena.Sides);
                var step = 360f / ExecutorArena.Sides;

                for (var section = 0; section < ExecutorArena.Sides; section++)
                {
                    var rotation = Quaternion.Euler(0f, section * step, 0f);
                    var normal = rotation * Vector3.forward;
                    var tangent = rotation * Vector3.right;
                    var middle = _center + normal * Radius;
                    var left = middle - tangent * wallHalf;
                    var right = middle + tangent * wallHalf;
                    var port = section == 0 || section == ExecutorArena.Sides / 2;
                    FloorFan(floorGeo, left, right, 0f, false);
                    FloorFan(roofGeo, left, right, Ceiling, true);
                    if (port)
                    {
                        var openingLeft = middle - tangent * Aperture;
                        var openingRight = middle + tangent * Aperture;
                        Wall(shellGeo, left, openingLeft, 0f, GateHeight);
                        Wall(shellGeo, openingRight, right, 0f, GateHeight);
                        Wall(shellGeo, left, right, GateHeight, Ceiling);
                        darkGeo.Panel(middle - normal * .13f + Vector3.up * 3.85f, rotation, new Vector3(5.3f, .38f, .43f), .11f);
                        railGeo.Panel(middle - normal * .36f + Vector3.up * 3.87f, rotation, new Vector3(4.7f, .047f, .02f), .01f);
                    }
                    else
                    {
                        Wall(shellGeo, left, right, 0f, Ceiling);
                        darkGeo.Panel(middle - normal * .06f + Vector3.up * 7.7f, rotation, new Vector3(wallHalf * 2f - .04f, 14.8f, .09f), .04f);
                        for (var row = 0; row < 3; row++)
                        {
                            var y = 2.56f + row * 4.93f;
                            whiteGeo.Panel(middle - normal * .145f + Vector3.up * y, rotation, new Vector3(wallHalf * 2f - .29f, 4.72f, .19f), .09f);
                            steelGeo.Panel(middle - normal * .248f + Vector3.up * (y - 2.11f), rotation, new Vector3(wallHalf * 2f - .59f, .061f, .017f), .006f);
                        }
                        darkGeo.Panel(middle - normal * .255f + Vector3.up * 6.85f - tangent * 1.75f, rotation, new Vector3(.70f, 10.1f, .14f), .065f);
                        alertGeo.Panel(middle - normal * .337f + Vector3.up * 7.5f - tangent * 1.75f, rotation, new Vector3(.12f, 10.1f, .023f), .011f);
                        railGeo.Panel(middle - normal * .269f + Vector3.up * 13.95f + tangent * 1.7f, rotation, new Vector3(.10f, 1.1f, .022f), .01f);
                        if (section % 3 == 1)
                        {
                            darkGeo.Panel(middle - normal * .27f + Vector3.up * 8.25f, rotation, new Vector3(2.5f, 2.3f, .17f), .08f);
                            glassGeo.Panel(middle - normal * .365f + Vector3.up * 8.25f, rotation, new Vector3(2.19f, 1.94f, .047f), .022f);
                            railGeo.Panel(middle - normal * .404f + Vector3.up * 7.33f, rotation, new Vector3(1.7f, .027f, .014f), .006f);
                        }
                        if (section % 3 == 0)
                        {
                            for (var rib = 0; rib < 5; rib++)
                                darkGeo.Panel(middle - normal * .25f + Vector3.up * (1f + rib * .135f) + tangent * .92f, rotation, new Vector3(1.8f, .037f, .056f), .016f);
                        }
                    }

                    var p0 = section * step - step * .5f + .17f;
                    var p1 = p0 + step - .34f;
                    Annulus(tileGeo, 6.8f, 13.8f, p0, p1, .013f, false);
                    Annulus(steelGeo, 13.82f, 14.02f, p0, p1, .021f, false);
                    Annulus(railGeo, 14.12f, 14.16f, p0, p1, .023f, false);
                    Annulus(darkGeo, 17.3f, 17.56f, p0, p1, .02f, false);
                    Annulus(alertGeo, 17.38f, 17.47f, p0, p1, .025f, false);
                    Annulus(darkGeo, 5.2f, 6.6f, p0, p1, Ceiling - .04f, true);
                    Annulus(railGeo, 5.57f, 5.68f, p0, p1, Ceiling - .055f, true);
                    Annulus(steelGeo, 10.5f, 10.8f, p0, p1, Ceiling - .056f, true);
                    Annulus(railGeo, 15f, 15.18f, p0, p1, Ceiling - .065f, true);
                    if (section % 2 == 0)
                    {
                        darkGeo.Panel(_center + normal * 12.65f + Vector3.up * (Ceiling - .09f), rotation, new Vector3(.43f, .19f, 8.3f), .07f);
                        railGeo.Panel(_center + normal * 12.54f + Vector3.up * (Ceiling - .198f), rotation, new Vector3(.113f, .042f, 7.18f), .018f);
                    }
                }

                Annulus(darkGeo, 0f, 5.7f, 0f, 360f, .015f, false);
                Annulus(steelGeo, 4.65f, 5.44f, 0f, 360f, .026f, false);
                Annulus(alertGeo, 4.58f, 4.73f, 0f, 360f, .027f, false);
                Annulus(railGeo, 3.67f, 3.71f, 0f, 360f, .027f, false);
                Annulus(darkGeo, 0f, 3.8f, 0f, 360f, Ceiling - .08f, true);
                Annulus(railGeo, 3.67f, 3.77f, 0f, 360f, Ceiling - .085f, true);
                for (var mark = 0; mark < 48; mark++)
                {
                    var angle = mark * 7.5f;
                    Annulus(railGeo, 5.75f, mark % 4 == 0 ? 6.23f : 5.99f, angle, angle + (mark % 4 == 0 ? .98f : .52f), .027f, false);
                }

                Bake(colliders, "Deck", floorGeo, shell, true);
                Bake(colliders, "Ceiling", roofGeo, shell, true);
                Bake(colliders, "Polygon Wall", shellGeo, graphite, true).gameObject.AddComponent<ExecutorGravityEnvelope>();
                arena.WallCladding = Bake(visual, "Coated Structural Panels", whiteGeo, shell);
                Bake(visual, "Conductive Deck Tile", tileGeo, tile);
                Bake(visual, "Actuator Ribs and Crowns", darkGeo, graphite);
                Bake(visual, "Titanium Bracing", steelGeo, metal);
                Bake(visual, "Observation Panels", glassGeo, glass);
                Bake(visual, "Embedded Light Guides", railGeo, light);
                arena.AlertRails = new[] { Bake(visual, "Phase-Contingent Alert Bus", alertGeo, red) };

                var emergency = new List<Light>();
                for (var index = 0; index < 8; index++)
                {
                    var offset = Quaternion.Euler(0f, index * 45f, 0f) * Vector3.forward;
                    AddLight(visual, "Pendant", _center + Vector3.up * 13.7f + offset * 11.6f, new Color(.81f, .89f, 1f), 3.4f, 23f);
                    if (index % 2 == 0)
                        emergency.Add(AddLight(visual, "Overload Rail Spill", _center + Vector3.up * 5.7f + offset * 15.7f, new Color(1f, .12f, .055f), .3f, 17f));
                }
                AddLight(visual, "Central inspection key", _center + new Vector3(-3.3f, 8f, -3.2f), new Color(.94f, .96f, 1f), 4.9f, 18f);
                AddLight(visual, "Central inspection fill", _center + new Vector3(5.1f, 5.4f, 3.9f), new Color(.69f, .82f, 1f), 2.15f, 14f);
                arena.EmergencyLights = emergency.ToArray();

                WallText(visual, "MERIDIAN", _center + new Vector3(0f, 5.12f, 19.7f), Quaternion.identity, 6.3f, 7.8f);
                WallText(visual, "TEMPORAL CONTAINMENT SYSTEMS", _center + new Vector3(0f, 4.51f, 19.68f), Quaternion.identity, 2.15f, 8f);
                WallText(visual, "MERIDIAN  /  EX-01", _center + new Vector3(0f, 5.12f, -19.7f), Quaternion.Euler(0f, 180f, 0f), 4f, 10f);
                WallText(visual, "08   /   AUTHORIZED ACCESS", _center + new Vector3(-19.68f, 5.4f, 0f), Quaternion.Euler(0f, -90f, 0f), 2.4f, 9f);

                var door = Child(architecture, "Arrival Door", new Vector3(0f, GateHeight * .5f, .15f));
                var doorGeo = new Surface();
                doorGeo.Panel(Vector3.zero, Quaternion.identity, new Vector3(Aperture * 2f + .04f, GateHeight, .30f), .13f);
                Bake(door, "Entry bulkhead", doorGeo, graphite);
                var doorHit = door.gameObject.AddComponent<BoxCollider>();
                doorHit.size = new Vector3(Aperture * 2f + .04f, GateHeight, .30f);
                door.gameObject.SetActive(false);

                var airlock = AssetDatabase.LoadAssetAtPath<GameObject>(RoutePrefabs + "/MERIDIAN Transfer Airlock.prefab");
                var terminal = (GameObject)PrefabUtility.InstantiatePrefab(airlock, room.transform);
                terminal.transform.localPosition = Vector3.forward * (2f * Radius);
                var boss = ((GameObject)PrefabUtility.InstantiatePrefab(bossPrefab, room.transform)).GetComponent<ExecutorBossController>();
                boss.transform.localPosition = _center;
                boss.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var sockets = Child(room.transform, "Room Sockets");
                var entry = Child(sockets, "Entry Point", new Vector3(0f, .89f, 1.7f));
                var exit = Child(sockets, "Exit Point", new Vector3(0f, .89f, 2f * Radius));
                var arrival = Zone(room.transform, "Safe Arrival", new Vector3(0f, 2.2f, 5.1f), new Vector3(11.4f, 4.4f, 3.3f));
                var combat = Zone(room.transform, "Engagement Volume", new Vector3(0f, Ceiling / 2f, 23.275f), new Vector3(2f * Radius, Ceiling + .08f, 33.45f));
                var encounter = room.AddComponent<EncounterController>();
                Set(encounter, "_combatZone", combat);
                Set(encounter, "_exitZone", terminal.transform.Find("Exit Zone").GetComponent<BoxCollider>());
                Set(encounter, "_gate", terminal.GetComponentInChildren<EncounterGate>());
                Set(encounter, "_boss", boss);
                Set(encounter, "_roomName", room.name);
                Set(encounter, "_enemies", Array.Empty<Object>());
                var runtime = room.AddComponent<RoomRuntime>();
                Set(runtime, "_encounter", encounter);
                Set(runtime, "_entry", entry);
                Set(runtime, "_exit", exit);
                Set(runtime, "_arrivalZone", arrival);
                Set(runtime, "_worldActors", new TemporalActor[] { boss });
                Set(runtime, "_markers", Array.Empty<Object>());
                var ammo = new[]
                {
                    new Vector3(-4.3f, .52f, 9.5f), new Vector3(4.3f, .52f, 9.5f),
                    new Vector3(-14.6f, .52f, 20f), new Vector3(14.6f, .52f, 20f), new Vector3(0f, .52f, 33.5f)
                };
                Set(runtime, "_ammoSockets", Array.ConvertAll(ammo, point => Child(sockets, "Supply berth", point)));

                var prefab = PrefabUtility.SaveAsPrefabAsset(room, Chamber + ".prefab");
                var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(Chamber + ".asset");
                if (definition == null)
                {
                    definition = ScriptableObject.CreateInstance<RoomDefinition>();
                    AssetDatabase.CreateAsset(definition, Chamber + ".asset");
                }
                Set(definition, "_id", "temporal-containment");
                Set(definition, "_title", room.name);
                Set(definition, "_description", "An isolated MERIDIAN installation for field diagnostics and temporal containment.");
                Set(definition, "_prefab", prefab.GetComponent<RoomRuntime>());
                var data = new SerializedObject(definition);
                data.FindProperty("_category").enumValueIndex = (int)RoomCategory.Executor;
                data.FindProperty("_geometry").intValue = (int)(RoomGeometry.Open | RoomGeometry.Vertical);
                data.FindProperty("_minDepth").intValue = 6;
                data.FindProperty("_maxDepth").intValue = 6;
                data.FindProperty("_difficulty").intValue = 6;
                var variants = data.FindProperty("_variants");
                variants.arraySize = 1;
                var variant = variants.GetArrayElementAtIndex(0);
                variant.FindPropertyRelative("_title").stringValue = "Temporal Containment";
                variant.FindPropertyRelative("_markers").arraySize = 0;
                variant.FindPropertyRelative("_difficulty").intValue = 6;
                data.ApplyModifiedPropertiesWithoutUndo();
                return definition;
            }
            finally
            {
                Object.DestroyImmediate(room);
            }
        }

        private Material Finish(string title, Shader shader, Color color, float metal, float smooth, Color energy = default)
        {
            var surface = Material(title, shader);
            surface.SetColor("_BaseColor", color);
            surface.SetFloat("_Metallic", metal);
            surface.SetFloat("_Smoothness", smooth);
            if (energy.maxColorComponent > 0f)
            {
                surface.EnableKeyword("_EMISSION");
                surface.SetColor("_EmissionColor", energy);
            }
            EditorUtility.SetDirty(surface);
            return surface;
        }

        private BoxCollider Zone(Transform parent, string title, Vector3 position, Vector3 size)
        {
            var box = Child(parent, title, position).gameObject.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            return box;
        }

        private Light AddLight(Transform parent, string title, Vector3 position, Color color, float intensity, float range)
        {
            var light = Child(parent, title, position).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        private void WallText(Transform parent, string title, Vector3 position, Quaternion rotation, float size, float width)
        {
            var text = Child(parent, title, position).gameObject.AddComponent<TextMeshPro>();
            text.transform.localRotation = rotation;
            text.text = title;
            text.font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            text.fontSize = size;
            text.rectTransform.sizeDelta = new Vector2(width, 1.3f);
            text.characterSpacing = 6;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(.77f, .84f, .88f);
        }

        private void FloorFan(Surface mesh, Vector3 a, Vector3 b, float level, bool ceiling)
        {
            var y = Vector3.up * level;
            if (ceiling) mesh.Triangle(_center + y, b + y, a + y);
            else mesh.Triangle(_center + y, a + y, b + y);
        }

        private void Wall(Surface mesh, Vector3 a, Vector3 b, float low, float high)
        {
            var start = Vector3.up * low;
            var end = Vector3.up * high;
            mesh.Quad(b + start, a + start, a + end, b + end);
        }

        private void Annulus(Surface mesh, float inner, float outer, float angleA, float angleB, float level, bool downward)
        {
            var segments = Mathf.Max(1, Mathf.CeilToInt((angleB - angleA) / 5f));
            var center = _center + Vector3.up * level;
            for (var index = 0; index < segments; index++)
            {
                var a = Quaternion.Euler(0f, Mathf.Lerp(angleA, angleB, index / (float)segments), 0f) * Vector3.forward;
                var b = Quaternion.Euler(0f, Mathf.Lerp(angleA, angleB, (index + 1f) / segments), 0f) * Vector3.forward;
                if (downward) mesh.Quad(center + a * inner, center + b * inner, center + b * outer, center + a * outer);
                else mesh.Quad(center + a * inner, center + a * outer, center + b * outer, center + b * inner);
            }
        }

        private MeshRenderer Bake(Transform parent, string title, Surface geometry, Material material, bool collision = false)
        {
            var folder = Art + "/Chamber Geometry";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Art, "Chamber Geometry");
            var path = folder + "/" + title + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = title };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.indexFormat = geometry.VertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            geometry.Fill(mesh);
            EditorUtility.SetDirty(mesh);
            var child = Child(parent, title).gameObject;
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (collision) child.AddComponent<MeshCollider>().sharedMesh = mesh;
            return renderer;
        }

        private sealed class Surface
        {
            private readonly List<Vector3> _points = new();
            private readonly List<Vector2> _uv = new();
            private readonly List<int> _indices = new();
            internal int VertexCount => _points.Count;

            internal void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < .000000001f) return;
                _indices.Add(_points.Count);
                _indices.Add(_points.Count + 1);
                _indices.Add(_points.Count + 2);
                _points.Add(a); _points.Add(b); _points.Add(c);
                _uv.Add(Vector2.zero); _uv.Add(Vector2.right); _uv.Add(Vector2.up);
            }

            internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Triangle(a, b, c);
                Triangle(a, c, d);
            }

            internal void Panel(Vector3 center, Quaternion rotation, Vector3 size, float bevel)
            {
                var x = size.x * .5f;
                var y = size.y * .5f;
                var z = size.z * .5f;
                var b = Mathf.Min(bevel, x * .49f, y * .49f);
                var outline = new[]
                {
                    new Vector2(-x + b, -y), new Vector2(x - b, -y), new Vector2(x, -y + b), new Vector2(x, y - b),
                    new Vector2(x - b, y), new Vector2(-x + b, y), new Vector2(-x, y - b), new Vector2(-x, -y + b)
                };
                Vector3 At(int index, float depth) => center + rotation * new Vector3(outline[index].x, outline[index].y, depth);
                for (var index = 0; index < outline.Length; index++)
                {
                    var next = (index + 1) % outline.Length;
                    var a = At(index, -z);
                    var c = At(next, -z);
                    var aBack = At(index, z);
                    var cBack = At(next, z);
                    Triangle(center - rotation * Vector3.forward * z, c, a);
                    Triangle(center + rotation * Vector3.forward * z, aBack, cBack);
                    Quad(a, c, cBack, aBack);
                }
            }

            internal void Fill(Mesh mesh)
            {
                mesh.SetVertices(_points);
                mesh.SetUVs(0, _uv);
                mesh.SetTriangles(_indices, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
        }
    }
}

