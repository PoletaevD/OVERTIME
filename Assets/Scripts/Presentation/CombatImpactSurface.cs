using System;
using UnityEngine;

namespace Overtime
{
    internal enum ImpactSurface : byte
    {
        Unknown,
        Ceramic,
        Alloy,
        Optical,
        Grip
    }

    internal static class CombatImpactSurface
    {
        // Physics material deliberately wins over cosmetic skin. Authored MERIDIAN
        // geometry predates physics-material assignments: below are its narrow aliases.
        internal static ImpactSurface At(Collider collider)
        {
            if (collider == null) return ImpactSurface.Unknown;

            var body = FromName(collider.sharedMaterial != null ? collider.sharedMaterial.name : null);
            if (body != ImpactSurface.Unknown) return body;

            if (collider.TryGetComponent<Renderer>(out var draw))
            {
                var painted = FromName(draw.sharedMaterial != null ? draw.sharedMaterial.name : null);
                if (painted != ImpactSurface.Unknown) return painted;
            }

            var part = collider.transform;
            for (var level = 0; level < 3 && part != null; ++level, part = part.parent)
            {
                var authored = FromName(part.name);
                if (authored != ImpactSurface.Unknown) return authored;
            }

            return ImpactSurface.Unknown;
        }

        internal static ImpactSurface FromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return ImpactSurface.Unknown;
            if (Has(name, "steel fin") || Has(name, "enclosure fin") || Has(name, "structural fin"))
                return ImpactSurface.Alloy;
            if (Has(name, "laminate") || Has(name, "glass") || Has(name, "optical service screen") || Has(name, "optical pane"))
                return ImpactSurface.Optical;
            if (Has(name, "rubber") || Has(name, "gripmat") || Has(name, "nonslip") || Has(name, "non-slip"))
                return ImpactSurface.Grip;
            if (Has(name, "metal") || Has(name, "alloy") || Has(name, "grating") || Has(name, "brass") || Has(name, "bronze") ||
                Has(name, "magnetic balcony") || Has(name, "transfer deck") || Has(name, "screening console") ||
                Has(name, "steel") || Has(name, "bulkhead") || Has(name, "catwalk") || Has(name, "safety fin"))
                return ImpactSurface.Alloy;
            if (Has(name, "ceramic") || Has(name, "concrete") || Has(name, "enamel") || Has(name, "Room Deck") ||
                Has(name, "room wall") || Has(name, "load wall") || Has(name, "ceiling panel") ||
                Has(name, "architectural plaster") || Has(name, "cement") || Has(name, "masonry"))
                return ImpactSurface.Ceramic;
            return ImpactSurface.Unknown;
        }

        private static bool Has(string name, string ink) => name.IndexOf(ink, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
