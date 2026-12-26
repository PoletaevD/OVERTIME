using UnityEngine;

namespace Overtime
{
    // Zero is deliberately Tier I: pre-existing/manual affixes and default projectile
    // structs behave exactly as before. GLYPH and intrinsic sights are not rolled powers.
    internal enum WeaponModTier : byte { I, II, III }

    internal static class WeaponModTiers
    {
        internal static int Rank(WeaponModTier tier) => tier switch { WeaponModTier.III => 3, WeaponModTier.II => 2, _ => 1 };
        internal static string Roman(WeaponModTier tier) => tier switch { WeaponModTier.III => "III", WeaponModTier.II => "II", _ => "I" };
        internal static float ByRank(WeaponModTier tier, float i, float ii, float iii)
            => tier switch { WeaponModTier.III => iii, WeaponModTier.II => ii, _ => i };

        // This stream is independent of model, affix family, GLYPH, optic, and signatures.
        internal static WeaponModTier Roll(int seed, int instanceId, WeaponModifier kind, int depth, bool rareOnly)
        {
            uint mixed;
            unchecked
            {
                mixed = (uint)seed ^ (uint)instanceId * 0x9E3779B9u ^ ((uint)kind+1u) * 0x85EBCA6Bu ^ 0xA664EE17u;
                mixed ^= mixed >> 16;
                mixed *= 0x7feb352du;
                mixed ^= mixed >> 15;
                mixed *= 0x846ca68bu;
                mixed ^= mixed >> 16;
            }
            var roll = mixed % 100u;
            var (tierOne, tierTwo) = depth <= 1 ? (86u, 98u) : depth <= 3 ? (75u, 95u) : (65u, 92u);
            return roll < tierOne ? WeaponModTier.I : rareOnly || roll < tierTwo ? WeaponModTier.II : WeaponModTier.III;
        }

        // Classification is a floor, not another lottery or an extra rolled affix.
        // Authored rarities and actual identities are never downgraded or changed here.
        internal static WeaponRarity RarityFloor(WeaponModTier tier) => tier switch
        {
            WeaponModTier.III => WeaponRarity.Epic,
            WeaponModTier.II => WeaponRarity.Rare,
            _ => WeaponRarity.Common
        };

        internal static float Magnitude(WeaponModifier kind, float baseline, WeaponModTier tier)
        {
            if (tier == WeaponModTier.I || baseline <= 0f) return baseline;
            return kind switch
            {
                WeaponModifier.SlugConversion => baseline + ByRank(tier, 0f, .60f, 1.20f),
                WeaponModifier.ExplosiveCore => baseline * ByRank(tier, 1f, 1.20f, 1.38f),
                WeaponModifier.RicochetChamber => Mathf.Min(.96f, baseline + ByRank(tier, 0f, .07f, .13f)),
                WeaponModifier.CryoPayload => baseline + ByRank(tier, 0f, .40f, .80f),
                WeaponModifier.GyroscopicStabilizer => Mathf.Min(.79f, baseline + ByRank(tier, 0f, .14f, .27f)),
                WeaponModifier.PhaseAccelerator => baseline + ByRank(tier, 0f, .24f, .48f),
                WeaponModifier.OverloadCell => Mathf.Min(2f, baseline + ByRank(tier, 0f, .20f, .40f)),
                WeaponModifier.ThermicRounds => baseline + ByRank(tier, 0f, .12f, .25f),
                WeaponModifier.StasisRounds => baseline + ByRank(tier, 0f, .26f, .50f),
                WeaponModifier.ArcRounds => baseline + ByRank(tier, 0f, 1.25f, 2.50f),
                WeaponModifier.Detonation => baseline + ByRank(tier, 0f, 6f, 12f),
                WeaponModifier.Kickback => baseline + ByRank(tier, 0f, .35f, .65f),
                WeaponModifier.EchoRounds => baseline + ByRank(tier, 0f, .65f, 1.30f),
                _ => baseline
            };
        }

        internal static float MagneticReach(WeaponModTier tier) => ByRank(tier, 15f, 16.5f, 18f);
        internal const float MagneticSidePull = 2f;
        internal static float MagneticConeCos(WeaponModTier tier)
        {
            // Double sideways reach at the same depth; tier distances and damage stay unchanged.
            var slope = MagneticSidePull * Mathf.Tan(ByRank(tier,20f,22.5f,25f)*Mathf.Deg2Rad);
            return 1f/Mathf.Sqrt(1f+slope*slope);
        }
        // All tiers follow the standard 600 RPM carbine; rank adds rounds, not speed.
        internal const double BurstInterval = .1d;
        internal const float BurstRetention = .7f;
        internal static int BurstShots(WeaponModTier tier) => Rank(tier)+2;
        internal static float SplitAngle(WeaponModTier tier) => ByRank(tier,10f,8.5f,7f);
        internal static float SplitStrength(WeaponModTier tier) => ByRank(tier,1f,1.10f,1.20f);
        internal static float FanSideDamage(WeaponModTier tier, bool fuse) => fuse
            ? ByRank(tier,.19f,.23f,.27f) : ByRank(tier,.55f,.62f,.69f);
        internal static float DetonationRadius(WeaponModTier tier) => ByRank(tier,3.40f,3.75f,4.15f);
        internal static float KickbackRadius(WeaponModTier tier) => ByRank(tier,3.65f,4.05f,4.45f);
        internal static float DetonationCap(WeaponModTier tier) => ByRank(tier,25f,31f,37f);
        internal static float KickbackCap(WeaponModTier tier) => ByRank(tier,1.65f,2f,2.30f);

        // Separate knobs preserve the characteristic magnification and reticle per lens.
        internal static WeaponAimProfile RefineOptic(in WeaponAimProfile stock, WeaponOptic optic, WeaponModTier tier)
        {
            if (tier == WeaponModTier.I || optic == WeaponOptic.Standard) return stock;
            var tight = optic is WeaponOptic.Prism or WeaponOptic.Scope or WeaponOptic.Index;
            var orbit = optic == WeaponOptic.Orbit;
            return new WeaponAimProfile(stock.FieldOfView,stock.Transition * ByRank(tier,1f,.92f,.84f),
                orbit ? Mathf.Min(1f,stock.Movement + ByRank(tier,0f,.035f,.07f)) : stock.Movement,stock.Sensitivity,
                tight ? stock.Spread * ByRank(tier,1f,.92f,.86f) : stock.Spread,stock.Fullscreen);
        }
    }
}
