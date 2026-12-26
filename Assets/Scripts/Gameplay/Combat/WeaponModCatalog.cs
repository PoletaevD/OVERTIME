using UnityEngine;

namespace Overtime
{
    internal enum WeaponOptic : byte
    {
        Standard,
        Reflex,
        Prism,
        Scope,
        Vane,
        Orbit,
        Index
    }

    internal enum WeaponPayload : byte
    {
        None,
        Cryo,
        Thermic,
        Stasis,
        Arc,
        Phase,
        Echo
    }

    internal enum WeaponModSlot : byte
    {
        None,
        Optic,
        Pattern,
        Payload,
        Chamber,
        Handling,
        Cell,
        ReloadDamage,
        ReloadImpulse,
        Guidance
    }

    internal readonly struct WeaponAimProfile
    {
        internal readonly float FieldOfView;
        internal readonly float Transition;
        internal readonly float Movement;
        internal readonly float Sensitivity;
        internal readonly float Spread;
        internal readonly bool Fullscreen;

        internal WeaponAimProfile(float fieldOfView, float transition, float movement, float sensitivity, float spread, bool fullscreen = false)
        {
            FieldOfView = fieldOfView;
            Transition = transition;
            Movement = movement;
            Sensitivity = sensitivity;
            Spread = spread;
            Fullscreen = fullscreen;
        }
    }

    internal static class WeaponModCatalog
    {
        internal static WeaponOptic Optic(WeaponModifier modifier) => modifier switch
        {
            WeaponModifier.ReflexSight => WeaponOptic.Reflex,
            WeaponModifier.PrismSight => WeaponOptic.Prism,
            WeaponModifier.ScopeSight => WeaponOptic.Scope,
            WeaponModifier.VaneSight => WeaponOptic.Vane,
            WeaponModifier.OrbitSight => WeaponOptic.Orbit,
            WeaponModifier.IndexSight => WeaponOptic.Index,
            _ => WeaponOptic.Standard
        };

        internal static WeaponPayload Payload(WeaponModifier modifier) => modifier switch
        {
            WeaponModifier.CryoPayload => WeaponPayload.Cryo,
            WeaponModifier.ThermicRounds => WeaponPayload.Thermic,
            WeaponModifier.StasisRounds => WeaponPayload.Stasis,
            WeaponModifier.ArcRounds => WeaponPayload.Arc,
            WeaponModifier.PhaseRounds => WeaponPayload.Phase,
            WeaponModifier.EchoRounds => WeaponPayload.Echo,
            _ => WeaponPayload.None
        };

        internal static bool IsNewPayload(WeaponModifier modifier) =>
            modifier is WeaponModifier.ThermicRounds or WeaponModifier.StasisRounds or WeaponModifier.ArcRounds
                or WeaponModifier.PhaseRounds or WeaponModifier.EchoRounds;

        internal static WeaponModSlot Slot(WeaponModifier modifier) => modifier switch
        {
            WeaponModifier.ReflexSight or WeaponModifier.PrismSight or WeaponModifier.ScopeSight
                or WeaponModifier.VaneSight or WeaponModifier.OrbitSight or WeaponModifier.IndexSight => WeaponModSlot.Optic,
            WeaponModifier.BurstModule or WeaponModifier.SlugConversion or WeaponModifier.Splitter or WeaponModifier.FanOutput => WeaponModSlot.Pattern,
            WeaponModifier.CryoPayload or WeaponModifier.ExplosiveCore or WeaponModifier.ThermicRounds or WeaponModifier.StasisRounds
                or WeaponModifier.ArcRounds or WeaponModifier.PhaseRounds or WeaponModifier.EchoRounds => WeaponModSlot.Payload,
            WeaponModifier.RicochetChamber => WeaponModSlot.Chamber,
            WeaponModifier.GyroscopicStabilizer => WeaponModSlot.Handling,
            WeaponModifier.PhaseAccelerator or WeaponModifier.OverloadCell => WeaponModSlot.Cell,
            WeaponModifier.Detonation => WeaponModSlot.ReloadDamage,
            WeaponModifier.Kickback => WeaponModSlot.ReloadImpulse,
            WeaponModifier.MagneticRounds => WeaponModSlot.Guidance,
            _ => WeaponModSlot.None
        };

        internal static WeaponRarity MinRarity(WeaponModifier modifier) => modifier switch
        {
            WeaponModifier.PhaseRounds or WeaponModifier.EchoRounds or WeaponModifier.IndexSight => WeaponRarity.Rare,
            WeaponModifier.OrbitSight => WeaponRarity.Uncommon,
            WeaponModifier.PrismSight or WeaponModifier.ScopeSight or WeaponModifier.ThermicRounds or WeaponModifier.StasisRounds
                or WeaponModifier.ArcRounds => WeaponRarity.Uncommon,
            WeaponModifier.Detonation or WeaponModifier.Kickback or WeaponModifier.MagneticRounds => WeaponRarity.Rare,
            _ => WeaponRarity.Common
        };

        internal static WeaponAimProfile Aim(WeaponDefinition definition, WeaponOptic optic, bool nativeDeadlineScope = false)
        {
            if (definition == null)
            {
                return new WeaponAimProfile(60f, 0.18f, 1f, 1f, 1f);
            }

            var tuning = definition.Aim;
            var baseFov = tuning.FieldOfView(definition.Type);
            var baselineScope = definition.Id == WeaponId.Deadline && nativeDeadlineScope;
            // Plain DEADLINE is a raised physical sight, not a cropped or magnified scope.
            if (definition.Id == WeaponId.Deadline && optic == WeaponOptic.Standard && !nativeDeadlineScope) baseFov = 55f;
            return optic switch
            {
                WeaponOptic.Reflex => new WeaponAimProfile(Mathf.Clamp(baseFov + 5f, 58f, 69f), tuning.Transition * 0.70f,
                    Mathf.Max(0.9f, tuning.Movement), Mathf.Min(1f, tuning.Sensitivity * 1.15f), Mathf.Min(1f, tuning.Spread * 1.31f)),
                WeaponOptic.Prism => new WeaponAimProfile(Mathf.Clamp(baseFov - 6f, 44f, 56f), tuning.Transition * 1.13f,
                    tuning.Movement * 0.91f, tuning.Sensitivity * 0.90f, tuning.Spread * 0.88f),
                WeaponOptic.Scope => new WeaponAimProfile(Mathf.Clamp(baseFov - 15f, 28f, 43f), tuning.Transition * 1.43f,
                    tuning.Movement * 0.78f, tuning.Sensitivity * 0.72f, tuning.Spread * 0.71f, true),
                WeaponOptic.Vane => new WeaponAimProfile(Mathf.Clamp(baseFov + 9f, 64f, 71f), tuning.Transition * .58f,
                    .96f, Mathf.Min(1f, tuning.Sensitivity * 1.24f), Mathf.Min(1f, tuning.Spread * 1.54f)),
                WeaponOptic.Orbit => new WeaponAimProfile(Mathf.Clamp(baseFov - 2f, 50f, 59f), tuning.Transition * .96f,
                    Mathf.Max(.93f, tuning.Movement), tuning.Sensitivity * .98f, tuning.Spread * 1.06f),
                WeaponOptic.Index => new WeaponAimProfile(Mathf.Clamp(baseFov - 13f, 37f, 47f), tuning.Transition * 1.31f,
                    tuning.Movement * .82f, tuning.Sensitivity * .79f, tuning.Spread * .76f),
                _ => new WeaponAimProfile(baseFov, tuning.Transition, tuning.Movement, tuning.Sensitivity, tuning.Spread, baselineScope)
            };
        }

        internal static float DirectMultiplier(WeaponPayload payload) => payload switch
        {
            WeaponPayload.Thermic => 0.86f,
            WeaponPayload.Stasis => 0.92f,
            WeaponPayload.Arc => 0.88f,
            WeaponPayload.Phase => 0.86f,
            WeaponPayload.Echo => 0.88f,
            _ => 1f
        };

        internal static int TargetLimit(WeaponPayload payload, int targets, WeaponModTier tier = WeaponModTier.I) =>
            payload == WeaponPayload.Phase ? targets + WeaponModTiers.Rank(tier) : targets;

        internal static Color Color(WeaponPayload payload) => payload switch
        {
            WeaponPayload.Thermic => new Color(1f, 0.61f, 0.33f),
            WeaponPayload.Cryo or WeaponPayload.Stasis => new Color(0.63f, 0.81f, 1f),
            WeaponPayload.Arc => new Color(0.39f, 0.94f, 0.92f),
            WeaponPayload.Phase => new Color(0.68f, 0.57f, 1f),
            WeaponPayload.Echo => new Color(1f, 0.67f, 0.84f),
            _ => new Color(0.90f, 0.88f, 0.84f)
        };

        internal static string Name(WeaponModifier modifier) => modifier switch
        {
            WeaponModifier.ReflexSight => "Reflex Sight",
            WeaponModifier.PrismSight => "Prism Sight",
            WeaponModifier.ScopeSight => "Relay Scope",
            WeaponModifier.VaneSight => "Vane Sight",
            WeaponModifier.OrbitSight => "Orbit Sight",
            WeaponModifier.IndexSight => "Index Sight",
            WeaponModifier.ThermicRounds => "Thermic Rounds",
            WeaponModifier.StasisRounds => "Stasis Rounds",
            WeaponModifier.ArcRounds => "Arc Rounds",
            WeaponModifier.Detonation => "Detonation",
            WeaponModifier.Kickback => "Kickback",
            WeaponModifier.MagneticRounds => "Magnetic Rounds",
            WeaponModifier.PhaseRounds => "Phase Rounds",
            WeaponModifier.EchoRounds => "Echo Rounds",
            WeaponModifier.BurstModule => "Burst Module",
            WeaponModifier.SlugConversion => "Slug Conversion",
            WeaponModifier.Splitter => "Splitter",
            WeaponModifier.ExplosiveCore => "Explosive Core",
            WeaponModifier.RicochetChamber => "Ricochet Chamber",
            WeaponModifier.CryoPayload => "Cryo Payload",
            WeaponModifier.FanOutput => "Fan Output",
            WeaponModifier.GyroscopicStabilizer => "Gyro Stabilizer",
            WeaponModifier.PhaseAccelerator => "Phase Accelerator",
            WeaponModifier.OverloadCell => "Overload Cell",
            _ => "Unmarked Module"
        };

        internal static string Name(in WeaponAffix affix) => $"{Name(affix.Kind)} {WeaponModTiers.Roman(affix.Tier)}";

        internal static string Describe(in WeaponAffix affix, WeaponInstance instance)
        {
            if (affix.Kind == WeaponModifier.SlugConversion)
                return string.Format("Heavy slug · ×{0:0.##}",CombatWeapon.SlugImpact(affix.Magnitude,instance.Definition.Tuning.Pellets));
            if (affix.Kind == WeaponModifier.RicochetChamber && instance.Definition.Id == WeaponId.Severance)
                return WeaponModTiers.Rank(affix.Tier) switch
                {
                    1 => "+1 powered rebound",
                    2 => "+2 powered rebounds",
                    _ => "+2 powered / +1 surface rebound"
                };
            if (affix.Kind == WeaponModifier.FanOutput && instance.Definition.Id == WeaponId.Restructuring)
                return string.Format("+2 side charges · {0:0%} each",WeaponModTiers.FanSideDamage(affix.Tier,true));
            if (affix.Kind == WeaponModifier.ArcRounds && instance.Definition.Id == WeaponId.ChainOfCommand)
                return string.Format("+1 relay link · {0:0.0} m",ArcProfile.CommandRange + WeaponModTiers.ByRank(affix.Tier,0f,1f,2f));
            if (affix.Kind == WeaponModifier.StasisRounds && instance.Definition.Id == WeaponId.SeveranceMkII && affix.Tier == WeaponModTier.I)
                return string.Format("Integrated stasis · {0:0.0} s",ArcProfile.ChronoContact);
            if (affix.Kind == WeaponModifier.OverloadCell && instance.UnlimitedMagazine)
                return "Dormant: unlimited magazine has no last round";
            return Summary(affix);
        }

        internal static string Summary(in WeaponAffix affix)
        {
            var magnitude = affix.Magnitude;
            var tier = affix.Tier;
            var rank = WeaponModTiers.Rank(tier);
            return affix.Kind switch
            {
                WeaponModifier.BurstModule => $"{WeaponModTiers.BurstShots(tier)} rounds / 0.1 s apart / -30% damage each follow-up",
                WeaponModifier.Splitter => $"Forks at {magnitude:0.0} m" + (rank>1?" / tighter + stronger branches":""),
                WeaponModifier.ExplosiveCore => $"Blast / {magnitude:0.0} m",
                WeaponModifier.RicochetChamber => $"+{rank} rebound" + (rank>1?"s":""),
                WeaponModifier.CryoPayload => $"Move / turn / attack slow · {magnitude:0.0} s",
                WeaponModifier.FanOutput => $"+2 side shots · {WeaponModTiers.FanSideDamage(tier,false):0%} each",
                WeaponModifier.GyroscopicStabilizer => $"-{magnitude:0%} lateral recoil",
                WeaponModifier.PhaseAccelerator => $"Projectile accelerates · +{magnitude:0%}/s",
                WeaponModifier.OverloadCell => $"Final round ×{magnitude:0.##}",
                WeaponModifier.ThermicRounds => $"Burn · up to {magnitude * WeaponModEffects.ThermicDamageMultiplier:0%} / lower hit",
                WeaponModifier.StasisRounds => $"Deep slow · {magnitude:0.0} s / lockout",
                WeaponModifier.ArcRounds => $"Half-damage chain · {magnitude:0.0} m / +1 Chain link",
                WeaponModifier.PhaseRounds => $"+{rank} body pass" + (rank>1?"es":"") + " / no cover bypass",
                WeaponModifier.EchoRounds => $"Delayed splash · {magnitude:0.0} m / lower hit",
                WeaponModifier.Detonation => $"Reload: {magnitude:0} DMG / {WeaponModTiers.DetonationRadius(tier):0.00} m",
                WeaponModifier.Kickback => $"Reload: {magnitude:0.00} m push / {WeaponModTiers.KickbackRadius(tier):0.00} m range",
                WeaponModifier.MagneticRounds => $"-30% DMG / late torso lock · {WeaponModTiers.MagneticReach(tier):0.#} m",
                _ when Slot(affix.Kind)==WeaponModSlot.Optic && rank>1 => Summary(affix.Kind)+" / faster ADS",
                _ => Summary(affix.Kind)
            };
        }

        internal static string Summary(WeaponModifier modifier) => modifier switch
        {
            WeaponModifier.ReflexSight => "Fast aim / wider grouping",
            WeaponModifier.PrismSight => "Tight aim / slower strafe",
            WeaponModifier.ScopeSight => "Zoom / slow to shoulder",
            WeaponModifier.VaneSight => "Quick draw / wide field",
            WeaponModifier.OrbitSight => "Fast strafe / split dial",
            WeaponModifier.IndexSight => "Tight frame / slow strafe",
            WeaponModifier.ThermicRounds => "Burn over time / lower hit",
            WeaponModifier.StasisRounds => "Deep slow / lockout",
            WeaponModifier.ArcRounds => "One jump: half damage / +1 Chain link",
            WeaponModifier.Detonation => "Completed reload damages nearby enemies",
            WeaponModifier.Kickback => "Completed reload pushes nearby enemies",
            WeaponModifier.MagneticRounds => "-30% DMG / late torso lock",
            WeaponModifier.PhaseRounds => "Passes one extra body (contact fuse bursts after the pass)",
            WeaponModifier.EchoRounds => "Delayed splash / lower hit",
            WeaponModifier.BurstModule => "0.1 s between rounds; each deals 70% of the previous round",
            WeaponModifier.SlugConversion => "Heavy slug: concentrates a spread or reinforces a single shot",
            WeaponModifier.Splitter => "Projectile forks in flight",
            WeaponModifier.ExplosiveCore => "Blast on impact",
            WeaponModifier.RicochetChamber => "Bank off one more surface",
            WeaponModifier.CryoPayload => "Slows move, turn and attacks",
            WeaponModifier.FanOutput => "Two extra side projectiles",
            WeaponModifier.GyroscopicStabilizer => "Reduces lateral recoil",
            WeaponModifier.PhaseAccelerator => "Projectile speed builds",
            WeaponModifier.OverloadCell => "Final round hits harder",
            _ => string.Empty
        };
    }
}
