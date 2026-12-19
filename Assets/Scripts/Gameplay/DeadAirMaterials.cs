using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    // Unity's FBX importer can leave legacy Standard materials in a URP scene.
    // Normalize only these three Dead Air models; never mutate imported shared assets.
    internal sealed class DeadAirMaterials : MonoBehaviour
    {
        private readonly Dictionary<Material, Material> _palette = new();
        private Texture2D _concrete;
        private Texture2D _normal;
        private Texture2D _eye;
        private Texture2D _signal;
        private Texture2D _horizon;
        private Texture2D _emitterGlyph;
        private Shader _lit;
        private bool _venue;

        internal static void Apply(GameObject model, bool venue = false)
        {
            var binder = model.AddComponent<DeadAirMaterials>();
            binder._venue = venue;
            binder.Prepare();
        }

        private void Prepare()
        {
            _lit = Shader.Find("Universal Render Pipeline/Lit");
            if (_lit == null) return;
            _concrete = Map("DA_Concrete_Formwork");
            _normal = Map("DA_Concrete_Formwork_Normal");
            _eye = Map("DA_CRT_Eye");
            _signal = Map("DA_CRT_Signal");
            _horizon = Map("DA_CRT_Horizon");
            _emitterGlyph = Map("DA_R02_EmitterGlyph");
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var old = renderer.sharedMaterials;
                for (var i = 0; i < old.Length; ++i)
                {
                    if (old[i] == null) continue;
                    if (!_palette.TryGetValue(old[i], out var mapped))
                    {
                        mapped = Translate(old[i]);
                        _palette.Add(old[i], mapped);
                    }
                    old[i] = mapped;
                }
                renderer.sharedMaterials = old;
            }
        }

        private static Texture2D Map(string tile) => Resources.Load<Texture2D>("DeadAir/Textures/" + tile);

        private Material Translate(Material source)
        {
            var name = source.name;
            var surface = new Material(_lit)
            {
                name = source.name + " / broadcast",
                hideFlags = HideFlags.DontSave,
                enableInstancing = true
            };
            var ink = ReadColor(source);
            var concrete = name.Contains("DA_Ash");
            var monitor = name.Contains("DA_CRT_");
            var emitter = name.Contains("DA_R02_EmitterGlyph");
            var diffuse = monitor ? name.Contains("Horizon") ? _horizon : name.Contains("Eye") ? _eye : _signal
                : emitter && _emitterGlyph != null ? _emitterGlyph : concrete ? _concrete : ReadTexture(source);
            var monolithic = _venue && concrete;
            if (diffuse != null) surface.SetTexture("_BaseMap", diffuse);
            if (concrete)
            {
                ink = monolithic
                    ? name.Contains("Dark") ? new Color(.81f, .805f, .86f)
                        : name.Contains("Light") ? new Color(.96f, .955f, .99f) : new Color(.90f, .89f, .94f)
                    : name.Contains("Dark") ? new Color(.57f, .52f, .63f) : new Color(.82f, .79f, .91f);
                surface.SetFloat("_Metallic", monolithic ? .06f : .035f);
                surface.SetFloat("_Smoothness", monolithic ? .43f : .25f);
                // V3 venue has one planet-wide UV atlas, not repeating concrete.
                if (!monolithic) surface.SetTextureScale("_BaseMap", Vector2.one * .93f);
                if (_normal != null)
                {
                    surface.SetTexture("_BumpMap", _normal);
                    surface.SetFloat("_BumpScale", monolithic ? .20f : .29f);
                    surface.EnableKeyword("_NORMALMAP");
                }
            }
            else
            {
                surface.SetFloat("_Metallic", monitor ? .1f : .45f);
                surface.SetFloat("_Smoothness", monitor ? .44f : .34f);
            }

            var emission = emitter && diffuse != null ? new Color(1.42f, 1.15f, 1.60f) : Emission(name, monitor);
            if (_venue && !monitor && emission.maxColorComponent > .48f) emission *= .48f / emission.maxColorComponent;
            var painted = _venue && !monitor && !monolithic ? Color.Lerp(ink, new Color(.19f, .184f, .223f), .45f) : ink;
            surface.SetColor("_BaseColor", monitor || emitter ? Color.white : emission.maxColorComponent > 0f ? emission * .6f + painted * .4f : painted);
            if (emission.maxColorComponent > 0f)
            {
                surface.EnableKeyword("_EMISSION");
                surface.SetColor("_EmissionColor", emission);
                if ((monitor || emitter) && diffuse != null) surface.SetTexture("_EmissionMap", diffuse);
                surface.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return surface;
        }

        private static Color ReadColor(Material m)
        {
            var value = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : new Color(.22f, .24f, .29f);
            value.a = 1f;
            return value;
        }

        private static Texture ReadTexture(Material m)
            => m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;

        private static Color Emission(string name, bool monitor)
        {
            if (monitor) return Color.white * 1.31f;
            if (name.Contains("Retro_Cyan")) return new Color(.24f, 1.43f, 1.54f);
            if (name.Contains("Retro_Magenta")) return new Color(1.54f, .21f, .81f);
            if (name.Contains("Retro_Violet")) return new Color(.55f, .34f, 1.45f);
            if (name.Contains("Retro_Sunline")) return new Color(1.55f, .71f, .49f);
            if (name.Contains("Retro_Grid")) return new Color(.28f, .19f, .65f);
            if (name.Contains("IvoryLit") || name.Contains("Nixie")) return new Color(1.3f, 1.21f, .87f);
            if (name.Contains("RedLit")) return new Color(1.3f, .19f, .13f);
            if (name.Contains("InkLit")) return new Color(.16f, .94f, .65f);
            return Color.black;
        }

        private void OnDestroy()
        {
            foreach (var item in _palette.Values) if (item != null) Destroy(item);
        }
    }
}
