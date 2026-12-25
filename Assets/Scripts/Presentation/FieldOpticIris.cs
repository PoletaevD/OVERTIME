using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // The reticle is part of the optic's 3D glass assembly, on the same
    // layers and motion as the receiver. It never uses a Canvas or an overlay.
    internal static class FieldOpticIris
    {
        internal const string Name = "Etched optical iris";
        private static readonly Dictionary<WeaponOptic, Mesh> s_shapes = new();
        private static Material s_emission;

        internal static MeshRenderer Mount(Transform optic, WeaponOptic kind, Bounds glass)
        {
            var radius = Mathf.Clamp(Mathf.Min(glass.extents.x, glass.extents.y), .019f, .045f);
            return Mount(optic, kind, glass.min.z - .0008f, radius);
        }

        // ARC Field Standard is an open emitter, not a glass optic. This mark is
        // inside that authored notch, on the same model, and does not create HUD.
        internal static MeshRenderer MountOpenStandard(Transform optic) =>
            Mount(optic, WeaponOptic.Standard, -.012f, .037f);

        private static MeshRenderer Mount(Transform optic, WeaponOptic kind, float depth, float radius)
        {
            var mark = FieldMesh.Child(optic, Name);
            mark.localPosition = new Vector3(0f, 0f, depth);
            mark.localScale = Vector3.one * radius;
            var filter = mark.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = Shape(kind);
            var renderer = mark.gameObject.AddComponent<MeshRenderer>();
            if (s_emission == null)
            {
                var shader = Resources.Load<Shader>("DeadAir/NeonPulse");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                s_emission = new Material(shader) { name = "MERIDIAN / etched iris" };
                s_emission.SetFloat("_Strength", 1.65f);
            }
            renderer.sharedMaterial = s_emission;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.enabled = false;
            return renderer;
        }

        private static Mesh Shape(WeaponOptic kind)
        {
            if (s_shapes.TryGetValue(kind, out var cached) && cached != null) return cached;
            var points = new List<Vector3>(112);
            var ink = new List<Color>(112);
            var triangles = new List<int>(168);
            var tint = kind switch
            {
                WeaponOptic.Reflex => new Color(.40f, .91f, .96f, .89f),
                WeaponOptic.Vane => new Color(.62f, 1f, .79f, .86f),
                WeaponOptic.Orbit => new Color(1f, .56f, .25f, .91f),
                WeaponOptic.Index => new Color(.52f, .73f, 1f, .89f),
                _ => new Color(1f, .83f, .52f, .92f)
            };

            if (kind == WeaponOptic.Standard)
            {
                const int segments = 16;
                const float dotRadius = .049f;
                points.Add(Vector3.zero);
                ink.Add(new Color(1f, .60f, .16f, 1f));
                for (var i = 0; i < segments; ++i)
                {
                    var theta = i * (2f * Mathf.PI / segments);
                    points.Add(new Vector3(Mathf.Cos(theta), Mathf.Sin(theta), 0f) * dotRadius);
                    ink.Add(new Color(1f, .37f, .055f, .94f));
                    triangles.Add(0);
                    triangles.Add(i + 1);
                    triangles.Add((i + 1) % segments + 1);
                }
            }
            else if (kind == WeaponOptic.Prism)
            {
                Stroke(new Vector2(-.21f,-.15f), Vector2.zero);
                Stroke(Vector2.zero, new Vector2(.21f,-.15f));
                Stroke(new Vector2(-.54f,0f), new Vector2(-.36f,0f));
                Stroke(new Vector2(.36f,0f), new Vector2(.54f,0f));
            }
            else
            {
                Stroke(new Vector2(-.043f,0f), new Vector2(.043f,0f), .076f);
                for (var side = -1; side <= 1; side += 2)
                {
                    if (kind == WeaponOptic.Vane)
                    {
                        Stroke(new Vector2(side * .48f,.19f), new Vector2(side * .25f,-.06f));
                        Stroke(new Vector2(side * .25f,-.06f), new Vector2(side * .25f,-.19f));
                    }
                    else if (kind == WeaponOptic.Index)
                    {
                        Stroke(new Vector2(side * .34f,-.23f), new Vector2(side * .34f,.23f));
                        Stroke(new Vector2(side * .34f,-.23f), new Vector2(side * .20f,-.23f));
                        Stroke(new Vector2(side * .34f,.23f), new Vector2(side * .20f,.23f));
                    }
                    else if (kind is WeaponOptic.Orbit or WeaponOptic.Reflex)
                    {
                        var radius = kind == WeaponOptic.Orbit ? .47f : .31f;
                        var segments = kind == WeaponOptic.Orbit ? 14 : 8;
                        for (var i = 0; i < segments; ++i)
                        {
                            if (kind == WeaponOptic.Orbit && i % 7 == 0) continue;
                            var a = (side * 90f + (i - segments * .5f) * 11f) * Mathf.Deg2Rad;
                            var b = a + 11f * Mathf.Deg2Rad;
                            Stroke(radius * new Vector2(Mathf.Sin(a), Mathf.Cos(a)),
                                radius * new Vector2(Mathf.Sin(b), Mathf.Cos(b)), .041f);
                        }
                    }
                }
            }

            var mesh = new Mesh { name = "MERIDIAN / Iris / " + kind };
            mesh.SetVertices(points);
            mesh.SetColors(ink);
            mesh.SetTriangles(triangles, 0);
            mesh.UploadMeshData(true);
            return s_shapes[kind] = mesh;

            void Stroke(Vector2 a, Vector2 b, float width = .046f)
            {
                var offset = Vector2.Perpendicular((b - a).normalized) * (width * .5f);
                var index = points.Count;
                points.Add((Vector3)(a - offset));
                points.Add((Vector3)(a + offset));
                points.Add((Vector3)(b + offset));
                points.Add((Vector3)(b - offset));
                for (var i = 0; i < 4; ++i) ink.Add(tint);
                triangles.Add(index); triangles.Add(index + 1); triangles.Add(index + 2);
                triangles.Add(index); triangles.Add(index + 2); triangles.Add(index + 3);
            }
        }
    }
}

