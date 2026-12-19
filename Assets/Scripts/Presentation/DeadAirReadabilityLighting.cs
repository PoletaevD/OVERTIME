using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Overtime
{
    // One room-local photographic lighting rig, not a phase effect. Two separately masked
    // steady lights give the actual geometry edge light; no post outline or camera exposure.
    [DisallowMultipleComponent]
    internal sealed class DeadAirReadabilityLighting : MonoBehaviour
    {
        internal const uint BossLightLayer = 1u << 6;
        private static readonly int s_base = Shader.PropertyToID("_BaseColor");
        private static readonly int s_emissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int s_emissionMap = Shader.PropertyToID("_EmissionMap");
        private const float ViewFollowDegreesPerSecond = 135f;

        private readonly List<Binding> _bindings = new();
        private readonly Dictionary<Material, Material> _chassis = new();
        private readonly Dictionary<Material, Material> _shell = new();
        private Texture2D _venueBounce;
        private readonly Dictionary<Material, Vector4> _plasterFloor = new();
        private float _curtain;
        private Transform _boss;
        private Vector3 _portraitPoint;
        private Light _graze;
        private Light _bounce;
        private Vector3 _toward;
        private Vector3 _side;
        private bool _presentationEnabled = true;

        internal static DeadAirReadabilityLighting Attach(Transform sphere)
            => sphere.gameObject.AddComponent<DeadAirReadabilityLighting>();

        internal void BindVenue(GameObject venue, Texture2D satinAtlas, bool night = false)
        {
            if (venue == null || satinAtlas == null && !night) return;
            foreach (var renderer in venue.GetComponentsInChildren<Renderer>(true))
            {
                var old = renderer.sharedMaterials;
                Material[] next = null;
                for (var i = 0; i < old.Length; ++i)
                {
                    var src = old[i];
                    if (src == null || !src.HasProperty(s_emissionMap) || !night && src.IsKeywordEnabled("_EMISSION")) continue;
                    bool plate = IsAsh(src.name);
                    Color light = default;
                    if (!plate && !TryBayBounce(src.name, out light) && !night) continue;
                    if (!_shell.TryGetValue(src, out var dst))
                    {
                        dst = new Material(src) { name = src.name + " / steady graphite lift", hideFlags = HideFlags.DontSave };
                        if (night)
                        {
                            // This is the decorative imported bowl only; attacks / telegraphs / avatars
                            // are separate renderers. No global ambient or camera-volume edits.
                            var tint = dst.GetColor(s_base);
                            var materialFloor = new Color(.073f,.084f,.12f);
                            dst.SetColor(s_base,Color.Lerp(tint,materialFloor,.52f)*.38f);
                            dst.SetFloat("_Smoothness",.19f);
                            dst.SetFloat("_EnvironmentReflections",0f);
                            dst.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                            var emitter = src.IsKeywordEnabled("_EMISSION");
                            dst.SetVector(s_emissionColor, emitter
                                ? (Vector4)(src.GetColor(s_emissionColor)*.235f)
                                : (Vector4)(light*.135f));
                            dst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                        }
                        else if (plate)
                        {
                            // Leave the graphite grain on the base layer. Its mean sRGB value of
                            // 40/255 is not an irradiance map, especially in the upper hemisphere.
                            if (_venueBounce == null) _venueBounce = MakeVenueBounce();
                            dst.SetTexture(s_emissionMap, _venueBounce);
                            dst.SetTextureScale(s_emissionMap, Vector2.one);
                            var stable = (Vector4)(GraphiteResponse * (AshLift(src.name) / BounceScale));
                            dst.SetVector(s_emissionColor,stable);
                            _plasterFloor.Add(dst,stable);
                        }
                        else
                        {
                            dst.SetVector(s_emissionColor, (Vector4)light);
                        }
                        dst.EnableKeyword("_EMISSION");
                        // The material is a readability floor only; no lightmaps or realtime-GI spill.
                        dst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                        _shell.Add(src, dst);
                    }
                    next ??= (Material[])old.Clone();
                    next[i] = dst;
                }
                if (next != null) AddBinding(renderer, old, next, renderer.renderingLayerMask);
            }
        }

        // The large plaster panels have continuous equirectangular UVs. These are the six
        // surveyed latitudes/azimuths of Venue38's four acoustic bays and two transmitter decks.
        // Generate one soft, fixed fill at room setup, reusing Lit's existing emission sample:
        // no per-frame material writes, shadow maps or additional per-pixel lights.
        // Preserve the gallery trims and the boss key. Only the broad pale plaster returns less light.
        // 43 -> 88 sRGB in the matched room: ~43 percent of the linear difference lands near 67.
        internal static Color GraphiteResponse => new(.405f, .43f, .477f);
        private const float BounceScale = 4f;
        private static readonly Vector3[] s_ports =
        {
            Direction(-14f, 47f), Direction(-10f, 138f), Direction(-13f, 228f),
            Direction(-10f, 317f), Direction(16f, 98f), Direction(18f, 279f)
        };

        private static Vector3 Direction(float latitude, float azimuth)
        {
            float a = latitude * Mathf.Deg2Rad, b = azimuth * Mathf.Deg2Rad;
            float radius = Mathf.Cos(a);
            return new Vector3(radius * Mathf.Sin(b), Mathf.Sin(a), radius * Mathf.Cos(b));
        }

        internal static Color VenueBounce(float latitude, float azimuth)
        {
            var n = Direction(latitude, azimuth);
            // Twilight at the crown keeps the silver chassis legible when tracking straight up.
            var fill = new Color(.049f, .061f, .110f) +
                new Color(.012f, .018f, .023f) * (1f - n.y * n.y);
            for (int i = 0; i < s_ports.Length; ++i)
            {
                float t = Mathf.Clamp01((Vector3.Dot(n, s_ports[i]) - .84f) / .145f);
                var spill = (i & 1) == 0 ? new Color(.013f, .037f, .048f) : new Color(.044f, .018f, .042f);
                fill += spill * (t * t * (3f - 2f * t));
            }
            fill.a = 1f;
            return fill;
        }

        private static Texture2D MakeVenueBounce()
        {
            const int width = 128, height = width / 2;
            var map = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true, linear: true)
            {
                name = "DEAD AIR / gallery bounce", hideFlags = HideFlags.DontSave,
                wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var texels = new Color32[width * height];
            for (int y = 0; y < height; ++y)
            for (int x = 0; x < width; ++x)
            {
                // Bias the linear map upward to retain subtle gradients in eight bits.
                float latitude = 180f * ((y + .5f) / height - .5f);
                texels[y * width + x] = VenueBounce(latitude, 360f * (x + .5f) / width) * BounceScale;
            }
            map.SetPixels32(texels);
            map.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return map;
        }

        internal static bool TryBayBounce(string material, out Color bounce)
        {
            // Different depths remain distinct. Seams, rubber, display glass and authored
            // neon stay untouched. These exact names belong to the imported venue only.
            bounce = material switch
            {
                "DA_CaseBlack / broadcast" => new Color(.012f, .016f, .026f),
                "DA_Frame / broadcast" => new Color(.039f, .049f, .075f),
                "DA_Galvanized / broadcast" => new Color(.077f, .092f, .127f),
                "DA_Cassette / broadcast" => new Color(.034f, .030f, .056f),
                "DA_ColdChannel / broadcast" => new Color(.056f, .095f, .131f),
                "DA_HotChannel / broadcast" => new Color(.125f, .062f, .042f),
                _ => default
            };
            return bounce.a > 0f;
        }

        internal void BindBoss(GameObject machine, Transform flightRoot, bool night = false)
        {
            if (machine == null || flightRoot == null) return;
            _boss = flightRoot;
            var usableLayer = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.useRenderingLayers;
            var hasBounds = false;
            var bounds = default(Bounds);

            foreach (var renderer in machine.GetComponentsInChildren<Renderer>(true))
            {
                if (IsSignalRenderer(renderer.transform, machine.transform)) continue;
                var old = renderer.sharedMaterials;
                Material[] next = null;
                for (var i = 0; i < old.Length; ++i)
                {
                    var src = old[i];
                    if (src == null || !IsChassis(src)) continue;
                    if (!_chassis.TryGetValue(src, out var dst))
                    {
                        dst = new Material(src) { name = src.name + " / steel readability", hideFlags = HideFlags.DontSave };
                        var pigment = src.GetColor(s_base);
                        dst.SetColor(s_base, LiftPigment(pigment));
                        dst.SetColor(s_emissionColor, night ? new Color(.043f,.052f,.075f) : new Color(.103f, .117f, .138f));
                        dst.EnableKeyword("_EMISSION");
                        dst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                        _chassis.Add(src, dst);
                    }
                    next ??= (Material[])old.Clone();
                    next[i] = dst;
                }
                if (next == null) continue;
                AddBinding(renderer, old, next, usableLayer ? renderer.renderingLayerMask | BossLightLayer : renderer.renderingLayerMask);
                if (renderer.enabled && renderer.gameObject.activeInHierarchy)
                {
                    var bodyBounds = renderer.bounds;
                    if (hasBounds) bounds.Encapsulate(bodyBounds);
                    else { bounds = bodyBounds; hasBounds = true; }
                }
            }

            // With a custom URP config lacking light layers, the slightly raised material floor
            // remains, but don't introduce unrestricted spotlights in the rest of the scene.
            _portraitPoint = hasBounds ? _boss.InverseTransformPoint(bounds.center) : Vector3.zero;
            if (!usableLayer || !hasBounds) return;
            _graze = MakeLight("DEAD AIR / steady silver edge key", new Color(.78f, .85f, .95f), 44f, 19f, 70f, 56f);
            _bounce = MakeLight("DEAD AIR / neutral steel fill", new Color(.89f, .88f, .90f), 17.5f, 18f, 80f, 61f);
            var centre = _boss.TransformPoint(_portraitPoint);
            Present(centre - transform.forward * 12f - transform.up * 10f);
        }

        internal void MixNight(in DeadAirNightclub.Look look)
        {
            // Light layer six only: readable charcoal chassis with shaped coloured edges.
            if (_graze != null)
            {
                _graze.color = Color.Lerp(new Color(.64f,.75f,.91f),look.Key,.52f);
                _graze.intensity = 24f + 3.2f*look.Themes.z;
            }
            if (_bounce != null)
            {
                _bounce.color = Color.Lerp(new Color(.65f,.73f,.85f),look.Echo,.22f);
                _bounce.intensity = 9.5f;
            }
        }

        private void AddBinding(Renderer renderer, Material[] original, Material[] revised, uint revisedMask)
        {
            var binding = new Binding(renderer, original, revised, renderer.renderingLayerMask, revisedMask);
            _bindings.Add(binding);
            Apply(binding, _presentationEnabled);
        }

        // Turns only room effects and lets QA capture a matched before/after without any
        // changes to the camera, boss flight, exposure, attack or time progression.
        internal void SetPresentation(bool enabled)
        {
            if (_presentationEnabled == enabled) return;
            _presentationEnabled = enabled;
            foreach (var binding in _bindings) Apply(binding, enabled);
            if (_graze != null) _graze.enabled = enabled;
            if (_bounce != null) _bounce.enabled = enabled;
        }

        internal void SetCurtain(float breath)
        {
            breath = Mathf.Clamp01(breath);
            // Only our private plaster material copies. Boss fill, warning ink,
            // room guides, pit edges and all global rendering state stay intact.
            if (Mathf.Abs(breath - _curtain) < .008f && !(breath == 0f && _curtain > 0f)) return;
            _curtain=breath;
            foreach (var paint in _plasterFloor)
                paint.Key.SetVector(s_emissionColor,paint.Value*(1f-.65f*breath));
        }

        private static void Apply(in Binding binding, bool enabled)
        {
            if (binding.Renderer == null) return;
            binding.Renderer.sharedMaterials = enabled ? binding.Revised : binding.Original;
            binding.Renderer.renderingLayerMask = enabled ? binding.RevisedMask : binding.OriginalMask;
        }

        internal void Present(Vector3 playerEye)
        {
            if (!_presentationEnabled || _boss == null || _graze == null || _bounce == null) return;
            var centre = _boss.TransformPoint(_portraitPoint);
            var offset = playerEye - centre;
            if (offset.sqrMagnitude < .04f) offset = -transform.forward;
            var requested = offset.normalized;
            var dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, .05f);
            var step = ViewFollowDegreesPerSecond * Mathf.Deg2Rad * dt;
            _toward = _toward.sqrMagnitude > .5f
                ? Vector3.RotateTowards(_toward, requested, step, 0f).normalized
                : requested;

            ResolveFrame(_toward, transform.up, transform.right, _side, out var desired, out _);
            // Parallel-transport the current side across the pole before taking a gentle
            // step toward the room's upper-right side. No snap looking straight up or down.
            var previous = Vector3.ProjectOnPlane(_side, _toward);
            var swing = ViewFollowDegreesPerSecond * dt;
            _side = previous.sqrMagnitude > .04f
                ? (Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(previous, desired, _toward), -swing, swing),
                    _toward) * previous.normalized).normalized
                : desired;
            var up = Vector3.Cross(_toward, _side).normalized;
            var grazing = (-_toward * .30f + _side * .83f + up * .45f).normalized;
            var fill = (_toward * .63f - _side * .54f - up * .20f).normalized;
            Place(_graze, centre + grazing * 7.5f, centre);
            Place(_bounce, centre + fill * 8.6f, centre);
        }

        internal static void ResolveFrame(Vector3 sight, Vector3 roomUp, Vector3 roomRight, Vector3 previousSide,
            out Vector3 side, out Vector3 up)
        {
            sight = sight.sqrMagnitude > .01f ? sight.normalized : Vector3.forward;
            var candidate = Vector3.Cross(roomUp, sight);
            if (candidate.sqrMagnitude < .09f && previousSide.sqrMagnitude > .14f)
                candidate = Vector3.ProjectOnPlane(previousSide, sight);
            if (candidate.sqrMagnitude < .012f)
                candidate = Vector3.ProjectOnPlane(roomRight, sight);
            if (candidate.sqrMagnitude < .012f)
                candidate = Vector3.ProjectOnPlane(Mathf.Abs(sight.y) < .85f ? Vector3.up : Vector3.right, sight);
            side = candidate.normalized;
            up = Vector3.Cross(sight, side).normalized;
        }

        private Light MakeLight(string itemName, Color tint, float intensity, float range, float outer, float inner)
        {
            var node = new GameObject(itemName);
            node.transform.SetParent(transform, false);
            var light = node.AddComponent<Light>();
            light.type = LightType.Spot;
#if UNITY_EDITOR
            light.lightmapBakeType = LightmapBakeType.Realtime;
#endif
            light.renderMode = LightRenderMode.ForcePixel;
            light.shadows = LightShadows.None;
            light.color = tint;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = outer;
            light.innerSpotAngle = inner;
            light.GetUniversalAdditionalLightData().renderingLayers = BossLightLayer;
            light.enabled = _presentationEnabled;
            return light;
        }

        private static void Place(Light light, Vector3 from, Vector3 aim)
        {
            var forward = (aim - from).normalized;
            var up = Mathf.Abs(forward.y) < .96f ? Vector3.up : Vector3.forward;
            light.transform.SetPositionAndRotation(from, Quaternion.LookRotation(forward, up));
        }

        internal static Color LiftPigment(Color raw)
            => new(Mathf.Max(raw.r, .175f), Mathf.Max(raw.g, .186f), Mathf.Max(raw.b, .205f), raw.a);

        internal static bool IsAsh(string name)
            => !string.IsNullOrEmpty(name) && name.StartsWith("DA_Ash", System.StringComparison.Ordinal);
        internal static float AshLift(string name)
            => name.Contains("Dark") ? .73f : name.Contains("Light") ? 1.10f : 1f;
        internal static bool IsSignalRenderer(Transform node, Transform model)
        {
            for (var current = node; current != null; current = current.parent)
            {
                var label = current.name;
                if (label.EndsWith("_Raster", System.StringComparison.Ordinal) ||
                    label.Contains("CRT_Active") || label.Contains("GlassPivot") ||
                    label.Contains("BeatTarget") || label.Contains("PhaseDial") ||
                    label.Contains("EyeTracking")) return true;
                if (current == model) break;
            }
            return false;
        }

        private static bool IsChassis(Material material)
        {
            if (material.renderQueue > (int)RenderQueue.GeometryLast ||
                !material.HasProperty(s_base) || !material.HasProperty(s_emissionColor) ||
                material.IsKeywordEnabled("_EMISSION")) return false;
            var name = material.name;
            return !name.Contains("DA_CRT_") && !name.Contains("CRT Raster") && !name.Contains("Cool amber");
        }

        private void OnDestroy()
        {
            foreach (var binding in _bindings) Apply(binding, false);
            if (_graze != null) Destroy(_graze.gameObject);
            if (_bounce != null) Destroy(_bounce.gameObject);
            foreach (var material in _chassis.Values) if (material != null) Destroy(material);
            foreach (var material in _shell.Values) if (material != null) Destroy(material);
            if (_venueBounce != null) Destroy(_venueBounce);
        }

        private readonly struct Binding
        {
            internal readonly Renderer Renderer;
            internal readonly Material[] Original;
            internal readonly Material[] Revised;
            internal readonly uint OriginalMask;
            internal readonly uint RevisedMask;

            internal Binding(Renderer renderer, Material[] original, Material[] revised, uint originalMask, uint revisedMask)
            {
                Renderer = renderer;
                Original = original;
                Revised = revised;
                OriginalMask = originalMask;
                RevisedMask = revisedMask;
            }
        }
    }
}
