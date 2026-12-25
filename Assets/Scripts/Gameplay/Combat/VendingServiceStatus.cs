using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Audio;

namespace Overtime
{
    internal sealed class VendingServiceStatus : MonoBehaviour
    {
        private static readonly int s_base = Shader.PropertyToID("_BaseColor");
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        private static readonly Color s_red = new(.85f, .025f, .038f);
        private static readonly Color s_green = new(.09f, .59f, .29f);
        private static AudioClip s_denied, s_beckon;
        private bool _welcomed;
        private static Material s_lens;
        private readonly List<Material> _rigMaterials = new();
        private MaterialPropertyBlock _ink;
        private AudioSource _speaker;
        private MeshRenderer _led;
        private bool _inside;
        private float _nextDeniedAt;

        internal bool Locked { get; private set; }
        internal int DeniedCues { get; private set; }
        internal int ReadyCues { get; private set; }

        internal static VendingServiceStatus Bind(GameObject art, Transform coinSlot, Vector3 forward)
        {
            var status = art.AddComponent<VendingServiceStatus>();
            status.Wire(art, coinSlot, forward);
            return status;
        }

        private void Wire(GameObject art, Transform coinSlot, Vector3 forward)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null) NormalizeArt(art, lit);
            var indicator = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            indicator.name = "Shift Supply service lamp";
            indicator.transform.SetParent(coinSlot, false);
            indicator.transform.position = coinSlot.position + forward * .055f + art.transform.up * .092f;
            indicator.transform.rotation = Quaternion.LookRotation(forward, art.transform.up);
            indicator.transform.localScale = new Vector3(.039f, .039f, .027f);
            indicator.GetComponent<Collider>().enabled = false;
            _led = indicator.GetComponent<MeshRenderer>();
            _led.shadowCastingMode = ShadowCastingMode.Off;
            _led.receiveShadows = false;
            if (s_lens == null && lit != null)
            {
                s_lens = new Material(lit) { name = "Shift Supply / service lamp", hideFlags = HideFlags.HideAndDontSave };
                s_lens.EnableKeyword("_EMISSION");
                s_lens.SetFloat("_Metallic", 0f);
                s_lens.SetFloat("_Smoothness", .34f);
            }
            if (s_lens != null) _led.sharedMaterial = s_lens;
            _ink = new MaterialPropertyBlock();

            _speaker = coinSlot.gameObject.AddComponent<AudioSource>();
            _speaker.playOnAwake = false;
            _speaker.spatialBlend = 1f;
            _speaker.spatialize = false;
            _speaker.dopplerLevel = 0f;
            _speaker.rolloffMode = AudioRolloffMode.Linear;
            _speaker.minDistance = .7f;
            _speaker.maxDistance = 4f;
            _speaker.volume = .36f;
            var mixer = Resources.Load<AudioMixer>("Meridian SFX");
            if (mixer != null && mixer.FindMatchingGroups("Environment") is { Length: > 0 } groups)
                _speaker.outputAudioMixerGroup = groups[0];
            Paint(true, false);
        }

        private void NormalizeArt(GameObject art, Shader lit)
        {
            var converted = new Dictionary<Material, Material>();
            foreach (var renderer in art.GetComponentsInChildren<Renderer>(true))
            {
                var old = renderer.sharedMaterials;
                for (var index = 0; index < old.Length; index++)
                {
                    var imported = old[index];
                    if (imported == null || imported.shader == lit) continue;
                    if (!converted.TryGetValue(imported, out var output))
                    {
                        output = new Material(lit)
                        {
                            name = imported.name + " / Meridian Vending",
                            hideFlags = HideFlags.DontSave,
                            enableInstancing = true
                        };
                        var pigment = imported.HasProperty(s_base) ? imported.GetColor(s_base)
                            : imported.HasProperty("_Color") ? imported.GetColor("_Color") : Color.grey;
                        output.SetColor(s_base, pigment);
                        if (imported.HasProperty("_MainTex") && imported.GetTexture("_MainTex") is { } texture)
                            output.SetTexture("_BaseMap", texture);
                        output.SetFloat("_Metallic", imported.HasProperty("_Metallic") ? imported.GetFloat("_Metallic") : .1f);
                        output.SetFloat("_Smoothness", imported.HasProperty("_Glossiness") ? imported.GetFloat("_Glossiness") : .39f);
                        if (imported.HasProperty(s_emission) && imported.GetColor(s_emission).maxColorComponent > .003f)
                        {
                            output.SetColor(s_emission, imported.GetColor(s_emission));
                            output.EnableKeyword("_EMISSION");
                        }
                        converted.Add(imported, output);
                        _rigMaterials.Add(output);
                    }
                    old[index] = output;
                }
                renderer.sharedMaterials = old;
            }
        }

        internal void Present(bool locked, bool near, bool pressed, bool reduced, bool audioAllowed)
        {
            if (!locked && Locked && _speaker != null)
            {
                _speaker.Stop();
                if (!_welcomed)
                {
                    _welcomed = true;
                    if (audioAllowed)
                    {
                        s_beckon ??= Resources.Load<AudioClip>("Vending/MeridianVendorReady");
                        if (s_beckon != null)
                        {
                            _speaker.PlayOneShot(s_beckon, .92f);
                            ReadyCues++;
                        }
                    }
                }
            }
            Paint(locked, reduced);
            if (locked && near && (!_inside || pressed) && audioAllowed && Time.unscaledTime >= _nextDeniedAt)
            {
                _nextDeniedAt = Time.unscaledTime + 1.65f;
                s_denied ??= Resources.Load<AudioClip>("Vending/MeridianVendorDenied") ?? BuildDenied();
                _speaker.PlayOneShot(s_denied, .68f);
                DeniedCues++;
            }
            _inside = near;
        }

        private void Paint(bool locked, bool reduced)
        {
            Locked = locked;
            if (_led == null || _ink == null) return;
            var pulse = locked && !reduced ? .55f + .45f *
                        (Mathf.Sin(Time.unscaledTime * (2f * Mathf.PI * .72f)) * .5f + .5f) : .83f;
            var hue = locked ? s_red : s_green;
            _ink.SetColor(s_base, hue * (.54f + pulse * .32f));
            _ink.SetColor(s_emission, hue * (1.35f * pulse));
            _led.SetPropertyBlock(_ink);
        }

        private static AudioClip BuildDenied()
        {
            const int hz = 22050;
            var points = new float[Mathf.RoundToInt(hz * .19f)];
            for (var i = 0; i < points.Length; i++)
            {
                var t = i / (float)hz;
                var u = t < .09f ? t : t - .104f;
                if (u < 0f || u > .076f) continue;
                var frequency = t < .09f ? 541f : 413f;
                var envelope = Mathf.Clamp01(u * 260f) * Mathf.Pow(1f - u / .076f, 1.6f);
                points[i] = envelope * (.62f * Mathf.Sin(2f * Mathf.PI * frequency * u) +
                                        .24f * Mathf.Sin(2f * Mathf.PI * frequency * 1.506f * u));
            }
            var clip = AudioClip.Create("Shift Supply / locked cue", points.Length, 1, hz, false);
            clip.hideFlags = HideFlags.HideAndDontSave;
            clip.SetData(points, 0);
            return clip;
        }

        private void OnDestroy()
        {
            foreach (var paint in _rigMaterials)
                if (paint != null) Destroy(paint);
        }
    }
}
