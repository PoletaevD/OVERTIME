using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime.Editor
{
    public sealed partial class ExecutorAssetBuilder
    {
        private ExecutorBreakableArmor BuildFracture(GameObject boss, ExecutorRig rig, Dictionary<string, Transform> parts)
        {
            var armor = boss.AddComponent<ExecutorBreakableArmor>();
            armor.Glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Security Playground/WallCrawler/Claw Trail.mat");
            if (armor.Glow == null) throw new InvalidOperationException("The shared shield fracture material is missing.");
            var names = new[]
            {
                "Armor_Front_Upper_Housing", "Armor_Front_Lower_Housing", "Armor_Back_Housing",
                "Armor_Back_Lower_Housing", "Armor_Side_Upper_L_Housing", "Armor_Side_Upper_R_Housing"
            };
            var folder = Art + "/Armor Fracture";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Art, "Armor Fracture");
            armor.Panels = names.Select(name => BuildFracturePanel(rig, parts[name], folder)).ToArray();
            return armor;
        }

        private ExecutorBreakableArmor.Panel BuildFracturePanel(ExecutorRig rig, Transform panel, string folder)
        {
            var surface = panel.GetComponent<MeshRenderer>();
            var hardware = panel.GetComponentsInChildren<Renderer>(true).Where(renderer => renderer != surface).ToArray();
            var hitbox = rig.Armor.Single(hit => hit.transform.parent == panel);
            var shape = panel.GetComponent<MeshFilter>().sharedMesh;
            var anchor = Child(panel, "Fracture origin");
            anchor.position = surface.bounds.center;
            var outward = (anchor.position - rig.Center).normalized;
            var up = Mathf.Abs(Vector3.Dot(outward, rig.Chassis.up)) > .92f ? rig.Chassis.forward : rig.Chassis.up;
            anchor.rotation = Quaternion.LookRotation(outward, up);
            anchor.localScale /= Mathf.Abs(anchor.lossyScale.x);
            var fragments = Child(anchor, "Armor fragments source");
            var fromPanel = anchor.worldToLocalMatrix * panel.localToWorldMatrix;
            var vertices = shape.vertices.Select(fromPanel.MultiplyPoint3x4).ToArray();
            var surfaceBounds = new Bounds(vertices[0], Vector3.zero);
            foreach (var vertex in vertices) surfaceBounds.Encapsulate(vertex);

            var groups = new ShardGeometry[8];
            for (var index = 0; index < groups.Length; index++) groups[index] = new ShardGeometry(shape.subMeshCount);
            var seeds = new Vector2[groups.Length];
            for (var index = 0; index < seeds.Length; index++)
            {
                var angle = index * 2.399963f;
                seeds[index] = new Vector2(Mathf.Sin(angle) * surfaceBounds.extents.x, Mathf.Cos(angle) * surfaceBounds.extents.y) * (.31f + .06f * index);
            }
            var uv = shape.uv;
            for (var submesh = 0; submesh < shape.subMeshCount; submesh++)
            {
                var triangles = shape.GetTriangles(submesh);
                for (var index = 0; index < triangles.Length; index += 3)
                {
                    var first = triangles[index];
                    var second = triangles[index + 1];
                    var third = triangles[index + 2];
                    var centroid = (vertices[first] + vertices[second] + vertices[third]) / 3f;
                    var patch = 0;
                    var distance = float.PositiveInfinity;
                    for (var candidate = 0; candidate < seeds.Length; candidate++)
                    {
                        var local = new Vector2(centroid.x, centroid.y) - seeds[candidate];
                        if (local.sqrMagnitude >= distance) continue;
                        patch = candidate;
                        distance = local.sqrMagnitude;
                    }
                    groups[patch].Add(vertices, uv, first, second, third, submesh);
                }
            }

            var meshPath = $"{folder}/{panel.name}.asset";
            var asset = AssetDatabase.LoadMainAssetAtPath(meshPath);
            var prior = asset != null ? AssetDatabase.LoadAllAssetsAtPath(meshPath).OfType<Mesh>().ToDictionary(mesh => mesh.name) : new Dictionary<string, Mesh>();
            var retained = new List<string>();
            for (var index = 0; index < groups.Length; index++)
            {
                if (groups[index].VertexCount == 0) continue;
                var title = "Fragment " + (index + 1);
                retained.Add(title);
                if (!prior.TryGetValue(title, out var mesh))
                {
                    mesh = new Mesh { name = title };
                    if (asset == null)
                    {
                        AssetDatabase.CreateAsset(mesh, meshPath);
                        asset = mesh;
                    }
                    else AssetDatabase.AddObjectToAsset(mesh, asset);
                }
                groups[index].Write(mesh);
                EditorUtility.SetDirty(mesh);
                var shard = Child(fragments, title).gameObject;
                shard.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = shard.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = surface.sharedMaterials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (var obsolete in prior.Where(pair => !retained.Contains(pair.Key))) UnityEngine.Object.DestroyImmediate(obsolete.Value, true);

            var cracksPath = $"{folder}/{panel.name}.json";
            var lines = new CrackLine[9];
            var reach = Mathf.Min(surfaceBounds.extents.x, surfaceBounds.extents.y);
            var middle = surfaceBounds.center;
            var viewDistance = surfaceBounds.size.z + 1f;
            for (var index = 0; index < lines.Length; index++)
            {
                var angle = index * 2.399963f;
                var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                var cross = Vector3.Cross(direction, Vector3.forward);
                var start = middle + cross * reach * (index % 2 == 0 ? -.14f : .16f);
                var points = new Vector3[5];
                for (var point = 0; point < points.Length; point++)
                {
                    var progress = point / (float)(points.Length - 1);
                    var sample = start + direction * progress * reach * .86f + cross * (point % 2 == 0 ? .032f : -.055f) * reach;
                    var ray = new Ray(anchor.TransformPoint(sample) + outward * viewDistance, -outward);
                    if (hitbox.Raycast(ray, out var contact, viewDistance * 2f))
                        sample = anchor.InverseTransformPoint(contact.point + outward * .018f);
                    else sample.z = surfaceBounds.max.z + .009f;
                    points[point] = sample;
                }
                lines[index] = new CrackLine { points = points };
            }
            File.WriteAllText(cracksPath, JsonUtility.ToJson(new CrackLines { lines = lines }));
            AssetDatabase.ImportAsset(cracksPath, ImportAssetOptions.ForceSynchronousImport);
            fragments.gameObject.SetActive(false);

            var backing = Child(panel, "Exposed inner composite");
            backing.gameObject.layer = 8;
            backing.localScale = Vector3.one * .91f;
            backing.position = panel.position - outward * .12f + panel.TransformVector(shape.bounds.center * .09f);
            backing.gameObject.AddComponent<MeshFilter>().sharedMesh = shape;
            var innerSurface = backing.gameObject.AddComponent<MeshRenderer>();
            var innerMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/M_Meridian_Mechanics.mat");
            innerSurface.sharedMaterials = Enumerable.Repeat(innerMaterial, shape.subMeshCount).ToArray();
            innerSurface.enabled = false;
            var backingHitbox = backing.gameObject.AddComponent<MeshCollider>();
            backingHitbox.sharedMesh = shape;
            backingHitbox.convex = true;
            backingHitbox.enabled = false;

            return new ExecutorBreakableArmor.Panel
            {
                Surface = surface, Hardware = hardware, Hitbox = hitbox, Anchor = anchor, Fragments = fragments,
                Backing = innerSurface, BackingHitbox = backingHitbox,
                Cracks = AssetDatabase.LoadAssetAtPath<TextAsset>(cracksPath)
            };
        }

        [Serializable]
        private sealed class CrackLines { public CrackLine[] lines; }

        [Serializable]
        private sealed class CrackLine { public Vector3[] points; }

        private sealed class ShardGeometry
        {
            private readonly List<Vector3> _positions = new();
            private readonly List<Vector2> _uv = new();
            private readonly List<int>[] _triangles;
            internal int VertexCount => _positions.Count;

            internal ShardGeometry(int submeshes)
            {
                _triangles = new List<int>[submeshes];
                for (var index = 0; index < submeshes; index++) _triangles[index] = new List<int>();
            }

            internal void Add(Vector3[] vertices, Vector2[] uv, int first, int second, int third, int submesh)
            {
                AddCorner(vertices, uv, first, submesh);
                AddCorner(vertices, uv, second, submesh);
                AddCorner(vertices, uv, third, submesh);
            }

            private void AddCorner(Vector3[] vertices, Vector2[] uv, int corner, int submesh)
            {
                _triangles[submesh].Add(_positions.Count);
                _positions.Add(vertices[corner]);
                _uv.Add(uv.Length == vertices.Length ? uv[corner] : Vector2.zero);
            }

            internal void Write(Mesh mesh)
            {
                mesh.Clear();
                mesh.SetVertices(_positions);
                mesh.SetUVs(0, _uv);
                mesh.subMeshCount = _triangles.Length;
                for (var index = 0; index < _triangles.Length; index++) mesh.SetTriangles(_triangles[index], index);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
        }
    }
}

