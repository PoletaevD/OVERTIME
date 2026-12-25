using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal static class MeridianCreditModel
    {
        internal const string ResourcePath = "Vending/MERIDIAN-Shift-Credit";
        private static readonly Dictionary<Material, Material> s_lit = new();
        private static GameObject s_prefab;

        internal static Transform Attach(Transform root)
        {
            if (s_prefab == null) s_prefab = Resources.Load<GameObject>(ResourcePath);
            if (s_prefab == null) return null;
            var spin = new GameObject("Shift Credit spin").transform;
            spin.SetParent(root, false);
            spin.localScale = Vector3.one * 2f;
            var art = Object.Instantiate(s_prefab, spin, false);
            art.name = "MERIDIAN / Shift Credit";
            art.transform.localPosition = Vector3.zero;
            // Keep the FBX root axis conversion. The approved token starts in
            // the Blender XZ plane and only faces the player's billboard in the
            // imported orientation. Spin is owned by its separate parent.
            foreach (var collider in art.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null)
            {
                foreach (var renderer in art.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    var materials = renderer.sharedMaterials;
                    for (var index = 0; index < materials.Length; index++)
                    {
                        var source = materials[index];
                        if (source == null) continue;
                        var enamel = source.name.Contains("acid-yellow denomination enamel");
                        if (source.shader == lit && !enamel) continue;
                        if (!s_lit.TryGetValue(source, out var copy) || copy == null)
                        {
                            copy = new Material(lit) { hideFlags = HideFlags.HideAndDontSave, name = source.name + " / credit" };
                            var pigment = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor")
                                : source.HasProperty("_Color") ? source.GetColor("_Color") : Color.grey;
                            // The FBX publishes a distinct lime enamel slot. Keep it
                            // emissive even if the Unity material importer drops Phong
                            // emission while mapping the six imported material slots.
                            if (enamel) pigment = new Color(.73f, .81f, .106f);
                            copy.SetColor("_BaseColor", pigment);
                            copy.SetFloat("_Metallic", source.HasProperty("_Metallic") ? source.GetFloat("_Metallic") : .8f);
                            copy.SetFloat("_Smoothness", source.HasProperty("_Glossiness") ? source.GetFloat("_Glossiness") : .44f);
                            if (enamel || source.HasProperty("_EmissionColor") && source.GetColor("_EmissionColor").maxColorComponent > .003f)
                            {
                                copy.EnableKeyword("_EMISSION");
                                copy.SetColor("_EmissionColor", enamel ? pigment * 1.05f : source.GetColor("_EmissionColor"));
                            }
                            s_lit[source] = copy;
                        }
                        materials[index] = copy;
                    }
                    renderer.sharedMaterials = materials;
                }
            }
            return spin;
        }
    }
}
