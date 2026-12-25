using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed class WeaponReadout
    {
        internal const string MagazineFormat = "{0:00} <size=60%>/ {1:00}</size>";
        internal const string UnlimitedDisplay = "\u221e";

        private static readonly int s_meter = Shader.PropertyToID("_Meter");
        private static Material s_projector;

        private readonly TextMeshPro _digits;
        private readonly MeshRenderer _film;
        private readonly MaterialPropertyBlock _ink = new();
        private Vector4 _meter = new(-1f, 0f, 0f, 2.7f);
        private readonly Transform _anchor;
        private int _magazine = -1;
        private int _capacity = -1;
        private bool _unlimited;
        private float _pulse;

        internal WeaponReadout(Transform parent, int layer)
        {
            _anchor = new GameObject("AmmoDisplayAnchor").transform;
            _anchor.SetParent(parent, false);
            var face = new GameObject("Ammunition", typeof(RectTransform));
            face.layer = layer;
            face.transform.SetParent(_anchor, false);
            _digits = face.AddComponent<TextMeshPro>();
            _digits.fontSize = 3.5f;
            _digits.alignment = TextAlignmentOptions.MidlineRight;
            _digits.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _digits.rectTransform.pivot = new Vector2(1f, 0.5f);
            _digits.rectTransform.sizeDelta = new Vector2(2.3f, 1f);
            _digits.renderer.shadowCastingMode = ShadowCastingMode.Off;
            _digits.renderer.receiveShadows = false;

            // A single transparent pass immediately behind the letters, in the view camera only.
            // Never alter the TMP font atlas or the material shared by the rest of the HUD.
            if (s_projector == null)
            {
                var shader = Resources.Load<Shader>("MERIDIAN Readout Film");
                if (shader != null && shader.isSupported)
                {
                    s_projector = new Material(shader) { name = "MERIDIAN / readout projection" };
                }
            }
            if (s_projector == null)
            {
                return;
            }

            var glass = new GameObject("Readout film", typeof(MeshFilter), typeof(MeshRenderer)) { layer = layer };
            glass.transform.SetParent(face.transform, false);
            glass.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            _film = glass.GetComponent<MeshRenderer>();
            _film.sharedMaterial = s_projector;
            _film.shadowCastingMode = ShadowCastingMode.Off;
            _film.receiveShadows = false;
            _film.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _film.lightProbeUsage = LightProbeUsage.Off;
            _film.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _digits.OnPreRenderText += FrameLetters;
        }

        // Use TMP's already laid-out glyphs so the film fits the current magazine and capacity.
        // No forced text rebuild, second camera or per-frame string measurement is needed.
        private void FrameLetters(TMP_TextInfo text)
        {
            if (_film == null || text == null)
            {
                return;
            }

            var lo = Vector2.positiveInfinity;
            var hi = Vector2.negativeInfinity;
            for (var i = 0; i < text.characterCount; i++)
            {
                ref var glyph = ref text.characterInfo[i];
                if (glyph.isVisible)
                {
                    lo = Vector2.Min(lo, glyph.bottomLeft);
                    hi = Vector2.Max(hi, glyph.topRight);
                }
            }
            if (hi.x <= lo.x || hi.y <= lo.y)
            {
                return;
            }

            var centre = (lo + hi) * 0.5f;
            var extent = hi - lo + new Vector2(0.107f, 0.091f);
            _film.transform.localPosition = new Vector3(centre.x, centre.y - 0.016f, 0.002f);
            _film.transform.localScale = new Vector3(extent.x, extent.y, 1f);
            SetMeter(new Vector4(_meter.x, _meter.y, _meter.z, extent.x / extent.y));
        }

        private void SetMeter(Vector4 value)
        {
            if (_film == null || _meter == value)
            {
                return;
            }
            _meter = value;
            _ink.SetVector(s_meter, _meter);
            _film.SetPropertyBlock(_ink);
        }

        internal void Present(CombatWeapon gun, Camera camera, bool reduced)
        {
            var type = gun.ActiveDefinition?.Id ?? WeaponId.Compliance;
            var scoped = gun.HasBeatGun || DeadlineScope.CoversReadout(gun)
                || (MeridianReadouts.Active != null && MeridianReadouts.Active.Edge);
            _digits.enabled = !scoped;
            if (_film != null)
            {
                _film.enabled = !scoped;
            }
            if (scoped)
            {
                return;
            }
            var offset = type switch
            {
                WeaponId.Directive => new Vector3(-0.066f, -0.012f, 0.085f),
                WeaponId.Deadline => new Vector3(-0.14f, -0.032f, 0.18f),
                WeaponId.Restructuring => new Vector3(-0.148f, -0.043f, 0.2f),
                WeaponId.ChainOfCommand or WeaponId.Severance or WeaponId.Overtime => new Vector3(-0.137f, -0.036f, 0.16f),
                WeaponId.Termination => new Vector3(-0.145f, -0.04f, 0.19f),
                _ => new Vector3(-0.11f, -0.035f, 0.145f)
            };

            var aim = gun.AimBlend;
            _anchor.localPosition = offset + new Vector3(-0.025f - aim * 0.026f, 0.018f + aim * 0.061f, aim * 0.044f);
            var viewport = camera.WorldToViewportPoint(_anchor.position);
            viewport.x = Mathf.Clamp(viewport.x, 0.196f, 0.86f);
            viewport.y = Mathf.Clamp(viewport.y, 0.25f, 0.76f);
            viewport.z = Mathf.Max(camera.nearClipPlane + 0.02f, viewport.z);
            _anchor.position = camera.ViewportToWorldPoint(viewport);
            _anchor.rotation = camera.transform.rotation;
            var progress = gun.IsReloading ? Mathf.FloorToInt(100f * gun.ReloadProgress) : gun.IsCharging ? Mathf.FloorToInt(100f * gun.ChargeProgress) : -1;
            var capacity = Mathf.Max(1, gun.MagazineCapacity);
            var unlimited = gun.Instance(gun.ActiveSlot)?.UnlimitedMagazine == true;
            if (_unlimited!=unlimited || _magazine != gun.Magazine || _capacity != capacity)
            {
                _unlimited=unlimited;
                _magazine = gun.Magazine;
                _capacity = capacity;
                _pulse = reduced ? 0f : 1f;
                if (unlimited) _digits.SetText(UnlimitedDisplay);
                else _digits.SetText(MagazineFormat, _magazine, _capacity);
            }

            _pulse *= Mathf.Exp(-Time.unscaledDeltaTime * 16f);
            if (_pulse < 0.01f || reduced)
            {
                _pulse = 0f;
            }
            var low = !unlimited && _magazine <= Mathf.Max(1, capacity / 5);
            var fill = unlimited ? 1f : progress >= 0 ? progress * 0.01f : Mathf.Clamp01((float)_magazine / capacity);
            SetMeter(new Vector4(fill, low ? 1f : 0f, progress >= 0 ? 1f : 0f, _meter.w));

            // Keep the projection compact when the presentation camera narrows during ADS.
            var span = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            var size = Mathf.Min(0.179f * (1f + _pulse * 0.085f), span * 0.315f);
            _digits.rectTransform.localScale = Vector3.one * (size * Mathf.Min(viewport.z, 0.75f));
            var color = low ? new Color(1f, 0.5f, 0.16f) : new Color(0.55f, 0.99f, 1f);
            _digits.color = Color.Lerp(color, Color.white, _pulse);
        }

        internal void SetVisible(bool visible)
        {
            _anchor.gameObject.SetActive(visible);
        }
    }
}
