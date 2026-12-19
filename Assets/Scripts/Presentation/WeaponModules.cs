using UnityEngine;

namespace Overtime
{
    internal sealed class WeaponModules
    {
        internal FieldOptics Optics { get; }
        internal Transform GlyphAperture { get; private set; }

        private readonly Transform _mount;
        private WeaponInstance _instance;
        private GameObject _glyph;
        private WeaponAffixVfx _flux;

        internal WeaponModules(Transform mount, Material _)
        {
            _mount = mount;
            Optics = new FieldOptics(mount);
        }

        internal void Equip(WeaponInstance instance, bool firstPerson = false, Transform nativeModel = null, bool beat = false,
            bool receiverFallback = false)
        {
            if (_instance == instance)
            {
                return;
            }

            _instance = instance;
            if (_glyph != null)
            {
                _glyph.SetActive(false);
                Object.Destroy(_glyph);
                _glyph = null;
                GlyphAperture = null;
            }

            var id = instance?.Definition?.Id ?? WeaponId.Compliance;
            var layout = Layout(id);
            var scale = firstPerson ? 1f : layout.Scale;
            var offset = firstPerson ? Vector3.zero : layout.Offset;
            // These are functional: the optics own the sight plane and GLYPH owns
            // the actual projected laser. Neither belongs to the cosmetic modifier effect.
            if (!receiverFallback)
            {
                Optics.Install(instance, nativeModel ?? _mount, scale, offset, firstPerson);
                if (instance?.HasGlyph == true)
                {
                    var authored = id == WeaponId.SeveranceMkII ? SeveranceMkIIArt.Find(nativeModel ?? _mount, "Glyph_Socket") : null;
                    _glyph = GlyphModule.Install(_mount, id, firstPerson, beat, layout.Scale, layout.Offset, out var aperture, authored);
                    GlyphAperture = aperture;
                }
            }
            else if (!firstPerson && instance?.HasGlyph == true)
            {
                _glyph = GlyphModule.Install(_mount, id, true, false, 1f, Vector3.zero, out var aperture);
                GlyphAperture = aperture;
            }

            if (!firstPerson && GlyphAperture != null)
                _glyph.AddComponent<GlyphPickupTrace>().Bind(GlyphAperture, _glyph.transform, _mount);

            if (instance?.Affixes.Count > 0 && _flux == null)
            {
                _flux = WeaponAffixVfx.Mount(_mount);
            }

            if (_flux != null)
            {
                var bore = firstPerson || id != WeaponId.SeveranceMkII ? null : SeveranceMkIIArt.Find(nativeModel ?? _mount, "Muzzle_Point");
                var visualBore = receiverFallback ? new Vector3(0f, .09f, .305f) : layout.Bore * scale + offset;
                var receiver = receiverFallback ? new Vector3(0f, .04f, .10f) : layout.Receiver * scale + offset;
                _flux.Bind(instance, firstPerson, bore, visualBore, receiver);
                if (!firstPerson)
                {
                    _flux.PresentPickup(0d, true);
                }
            }
        }

        internal void PresentOptics(bool visible)
        {
            Optics.SetVisible(visible);
            if (_glyph != null && _glyph.activeSelf != visible)
            {
                _glyph.SetActive(visible);
            }
        }

        internal void PresentEffects(Transform bore, Camera camera, double seconds, float ads, float energy, bool reduced, bool visible, uint shots)
        {
            _flux?.PresentHeld(bore, camera, seconds, ads, energy, reduced, visible, shots);
        }

        // Calibrated against the authored pickup frames. In-hand the published
        // live muzzle transform is authoritative, regardless of kick or action cycle.
        private static (Vector3 Bore, Vector3 Receiver, float Scale, Vector3 Offset) Layout(WeaponId id) => id switch
        {
            WeaponId.Micromanagement => (new(0f, .014f, .53f), new(0f, .012f, .216f), 1f, Vector3.zero),
            WeaponId.Restructuring => (new(0f, 0f, .72f), new(0f, .022f, .274f), 1f, Vector3.zero),
            WeaponId.ChainOfCommand => (new(0f, 0f, .74f), new(0f, .009f, .261f), 1f, Vector3.zero),
            WeaponId.Severance => (new(0f, 0f, .67f), new(0f, .018f, .345f), 1f, Vector3.zero),
            WeaponId.SeveranceMkII => (new(0f, .045f, .57f), new(0f, .01f, .244f), 1f, Vector3.zero),
            WeaponId.Overtime => (new(0f, 0f, .77f), new(0f, .012f, .49f), 1f, Vector3.zero),
            WeaponId.Directive => (new(0f, .022f, .338f), new(0f, .022f, .145f), .774f, new Vector3(0f, .145f, -.1007f)),
            WeaponId.Termination => (new(0f, -.018f, .5503f), new(0f, .024f, .215f), 1f / .68f, new Vector3(0f, .267f, -.077f) / .68f),
            WeaponId.Deadline => (new(0f, .01f, .655f), new(0f, .026f, .26f), 1f / .70f, new Vector3(0f, .1671f, -.123f) / .70f),
            _ => (new(0f, .015f, .626f), new(0f, .027f, .244f), 1f / .85f, new Vector3(0f, .20f, -.13f) / .85f)
        };
    }
}
