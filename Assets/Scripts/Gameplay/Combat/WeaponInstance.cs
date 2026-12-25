using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal enum WeaponRarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary
    }

    internal enum WeaponModifier
    {
        BurstModule = 0,
        SlugConversion = 1,
        Splitter = 2,
        ExplosiveCore = 3,
        RicochetChamber = 4,
        CryoPayload = 5,
        FanOutput = 6,
        GyroscopicStabilizer = 7,
        PhaseAccelerator = 8,
        OverloadCell = 9,
        ReflexSight = 10,
        PrismSight = 11,
        ScopeSight = 12,
        ThermicRounds = 13,
        StasisRounds = 14,
        ArcRounds = 15,
        PhaseRounds = 16,
        EchoRounds = 17,
        VaneSight = 18,
        OrbitSight = 19,
        IndexSight = 20,
        Detonation = 21,
        Kickback = 22,
        MagneticRounds = 23
    }

    internal readonly struct WeaponAffix
    {
        internal WeaponModifier Kind { get; }
        internal float Magnitude { get; }
        internal WeaponModTier Tier { get; }

        internal WeaponAffix(WeaponModifier kind, float magnitude, WeaponModTier tier = WeaponModTier.I)
        {
            Kind = kind;
            Magnitude = WeaponModTiers.Magnitude(kind, magnitude, tier);
            Tier = tier;
        }
    }

    internal sealed class WeaponInstance
    {
        private readonly WeaponAffix[] _affixes;

        internal int InstanceId { get; }
        internal WeaponDefinition Definition { get; }
        internal WeaponRarity Rarity { get; }
        internal WeaponRarity DraftRarity { get; }
        internal WeaponSignature Signature { get; }
        internal bool UnlimitedMagazine => Signature==WeaponSignature.UnlimitedAccess;
        internal bool HasGlyph { get; }
        internal bool HasNativeDeadlineScope { get; }
        internal IReadOnlyList<WeaponAffix> Affixes => _affixes;
        internal WeaponState Stored { get; set; }
        internal WeaponOptic Optic { get; }
        internal WeaponPayload Payload { get; }
        internal float PayloadStrength { get; }
        internal WeaponModTier PayloadTier { get; }
        internal WeaponModTier OpticTier { get; }
        internal WeaponAimProfile AimProfile => WeaponModTiers.RefineOptic(WeaponModCatalog.Aim(Definition, Optic, HasNativeDeadlineScope), Optic, OpticTier);

        internal WeaponInstance(int instanceId, WeaponDefinition definition, WeaponRarity rarity, params WeaponAffix[] affixes)
            : this(instanceId, definition, rarity, false, affixes) { }

        internal WeaponInstance(int instanceId, WeaponDefinition definition, WeaponRarity rarity, bool hasGlyph, params WeaponAffix[] affixes)
            : this(instanceId, definition, rarity, hasGlyph, false, affixes) { }

        internal WeaponInstance(int instanceId, WeaponDefinition definition, WeaponRarity rarity,
            bool hasGlyph, bool hasNativeDeadlineScope, params WeaponAffix[] affixes)
        {
            InstanceId = instanceId;
            Definition = definition;
            DraftRarity = Rarity = rarity;
            Signature = rarity == WeaponRarity.Legendary ? LegendaryArmory.SignatureOf(definition.Id) : WeaponSignature.None;
            if (rarity == WeaponRarity.Legendary && Signature == WeaponSignature.None)
                throw new ArgumentException("This receiver does not have an approved legendary signature.",nameof(definition));
            HasGlyph = hasGlyph;
            _affixes = (WeaponAffix[])affixes.Clone();
            foreach (var affix in _affixes)
            {
                if (Optic == WeaponOptic.Standard)
                {
                    Optic = WeaponModCatalog.Optic(affix.Kind);
                    if (Optic != WeaponOptic.Standard) OpticTier = affix.Tier;
                }

                if (Payload == WeaponPayload.None)
                {
                    Payload = WeaponModCatalog.Payload(affix.Kind);
                    PayloadStrength = Payload != WeaponPayload.None ? affix.Magnitude : 0f;
                    if (Payload != WeaponPayload.None) PayloadTier = affix.Tier;
                }
            }
            foreach (var affix in _affixes)
            {
                var floor = WeaponModTiers.RarityFloor(affix.Tier);
                if (floor > Rarity) Rarity = floor;
            }
            HasNativeDeadlineScope = definition.Id == WeaponId.Deadline &&
                (Optic == WeaponOptic.Scope || (hasNativeDeadlineScope && Optic == WeaponOptic.Standard));
            Stored = new WeaponState
            {
                Magazine = definition.Tuning.Magazine
            };
        }

        internal WeaponModTier TierOf(WeaponModifier kind)
        {
            foreach (var affix in _affixes)
                if (affix.Kind == kind) return affix.Tier;
            return WeaponModTier.I;
        }

        internal float Modifier(WeaponModifier kind)
        {
            foreach (var affix in _affixes)
            {
                if (affix.Kind == kind)
                {
                    return affix.Magnitude;
                }
            }

            return 0f;
        }
    }

    internal sealed class WeaponLootRoll
    {
        private static readonly WeaponModifier[] s_modifiers = (WeaponModifier[])Enum.GetValues(typeof(WeaponModifier));

        internal bool CanRollPremium(RouteNode room, WeaponDefinition[] definitions)
            => DrawModel(new System.Random(0), definitions, room.Depth, WeaponRarity.Rare, null)!=null;

        internal WeaponInstance RollPremium(int seed, RouteNode room, WeaponDefinition[] definitions, bool approach)
        {
            var random=new System.Random(unchecked(seed*613 ^ room.Id*8191 ^room.Variant*3997 ^ 0x52415245));
            var rarity=WeaponRarity.Rare;
            var gun=DrawModel(random,definitions,room.Depth,rarity,null);
            // The new room rewards are Rare or Legendary, without relabeling Epic.
            // A story corridor may hold a rare weapon but isn't a Legendary shop.
            var signatureRng = new System.Random(unchecked(seed*2281 ^ room.Id*23581 ^ room.Variant*8599 ^ 0x4C45474E));
            if(LegendaryArmory.LootEnabled && !approach && room.Reward==RoomReward.PremiumWeapon &&
                signatureRng.Next(100) < LegendaryArmory.RareRoomChancePercent)
            {
                var legendary = DrawModel(signatureRng,definitions,room.Depth,WeaponRarity.Legendary,null);
                if (legendary!=null) (gun,rarity)=(legendary,WeaponRarity.Legendary);
            }
            if(gun==null) return null;
            var id=unchecked(room.Id*10+(approach ? 8 : 7));
            var instance=Draft(random,id,gun,rarity,null,RollGlyph(seed,id));
            return RankLoot(ResolveDeadlineLoadout(instance,seed),seed,room.Depth,rarity==WeaponRarity.Rare);
        }

        // The baseline draft is pure and can still be used by debug/preview callers.
        // Only a committed reward or a rebuilt-from-the-same-seed shop uses this entry point.
        internal WeaponInstance[] RollAcquisition(int seed, RouteNode room, WeaponDefinition[] definitions, LegendaryAcquisition source)
        {
            var ordinary = Roll(seed, room, definitions);
            if (!LegendaryArmory.LootEnabled || ordinary.Length == 0 || !LegendaryArmory.Eligible(room, source)) return ordinary;

            var channel = source == LegendaryAcquisition.FieldWeaponReward ? 0x4649454C : 0x56454E44;
            var chance = source == LegendaryAcquisition.FieldWeaponReward ? LegendaryArmory.FieldChancePercent : LegendaryArmory.VendorChancePercent;
            var signatureRng = new System.Random(unchecked(seed*2281 ^ room.Id*23581 ^ room.Variant*8599 ^ channel));
            if (signatureRng.Next(100) >= chance) return ordinary;

            // Promote one existing eligible chassis, not an extra item or a replacement for
            // another model. The first draw already enforced actual depth and allowed IDs.
            Span<int> eligible = stackalloc int[2];
            int count = 0;
            for (int i = 0; i < ordinary.Length; i++)
            {
                if (LegendaryArmory.SignatureOf(ordinary[i].Definition.Id) != WeaponSignature.None)
                    eligible[count++] = i;
            }
            if (count == 0) return ordinary;

            int index = eligible[signatureRng.Next(count)];
            var original = ordinary[index];
            var other = ordinary.Length > 1 ? ordinary[index ^ 1] : null;
            var signed = Draft(signatureRng, original.InstanceId, original.Definition, WeaponRarity.Legendary, other, original.HasGlyph);
            var scopeSeed = unchecked(seed * 17401 ^ room.Id * 23311 ^ room.Variant * 5219);
            ordinary[index] = RankLoot(ResolveDeadlineLoadout(signed, scopeSeed),
                unchecked(seed * 1861 ^ channel ^ room.Variant * 2791), room.Depth);
            return ordinary;
        }

        internal WeaponInstance[] Roll(int seed, RouteNode room, WeaponDefinition[] definitions)
        {
            var random = new System.Random(unchecked(seed * 397 ^ room.Id * 7919 ^ room.Variant * 8191 ^ 0x5745504E));
            var firstRarity = RollRarity(random, room.Depth, room.Reward == RoomReward.PriorityProtocol);
            var secondRarity = RollRarity(random, room.Depth, room.Reward == RoomReward.PriorityProtocol);
            var first = DrawModel(random, definitions, room.Depth, firstRarity, null);
            if (first == null && firstRarity != secondRarity)
            {
                // A custom pool containing only executive arms may permit the second roll only.
                (firstRarity, secondRarity) = (secondRarity, firstRarity);
                first = DrawModel(random, definitions, room.Depth, firstRarity, null);
            }

            if (first == null)
            {
                return Array.Empty<WeaponInstance>();
            }

            var second = DrawModel(random, definitions, room.Depth, secondRarity, first.Id);
            var leadId = unchecked(room.Id * 10 + 1);
            var reserveId = unchecked(leadId + 1);
            var glyphSeed = unchecked(seed * 1861 ^ room.Variant * 2791 ^ 0x474C5950);
            var lead = Draft(random, leadId, first, firstRarity, null, RollGlyph(glyphSeed, leadId));
            // Finish both ordinary drafts first. The alternate must see the
            // original lead modifiers and the old RNG state, even when the lead
            // happens to be a DEADLINE receiver.
            var reserve = second == null ? null : Draft(random, reserveId, second, secondRarity, lead, RollGlyph(glyphSeed, reserveId));
            var scopeSeed = unchecked(seed * 17401 ^ room.Id * 23311 ^ room.Variant * 5219);
            var rankSeed = unchecked(seed * 1861 ^ room.Variant * 2791 ^ 0x52414E4B);
            lead = RankLoot(ResolveDeadlineLoadout(lead, scopeSeed), rankSeed, room.Depth);
            return reserve == null ? new[] { lead } :
                new[] { lead, RankLoot(ResolveDeadlineLoadout(reserve, scopeSeed), rankSeed, room.Depth) };
        }

        internal WeaponInstance RiskDoorWeapon(int seed, RouteNode room, WeaponDefinition[] definitions)
        {
            // Different stream from the normal stands; choosing one branch cannot
            // reroll another room. Reuse receiver eligibility and genuine Rare draft.
            var random = new System.Random(unchecked(seed * 1861 ^ room.Id * 5471 ^ room.Variant * 313 ^ 0x5249534B));
            var model = DrawModel(random, definitions, room.Depth, WeaponRarity.Rare, null);
            return model == null ? null : RankLoot(Create(random, unchecked(room.Id * 10 + 3), model, WeaponRarity.Rare),
                unchecked(seed ^ room.Variant * 2791 ^ 0x5249534B), room.Depth, rareOnly:true);
        }

        internal WeaponInstance Create(System.Random random, int id, WeaponDefinition definition, WeaponRarity rarity)
        {
            var draft = Draft(random, id, definition, rarity, null, RollGlyph((int)definition.Id * 4261, id));
            return ResolveDeadlineLoadout(draft, (int)definition.Id * 29761);
        }

        private static WeaponInstance RankLoot(WeaponInstance draft, int seed, int depth, bool rareOnly = false)
        {
            if (draft.Affixes.Count == 0) return draft;
            var affixes = new WeaponAffix[draft.Affixes.Count];
            var changed = false;
            for (var i = 0; i < affixes.Length; ++i)
            {
                var affix = draft.Affixes[i];
                var tier = WeaponModTiers.Roll(seed, draft.InstanceId, affix.Kind, depth, rareOnly);
                affixes[i] = tier == WeaponModTier.I ? affix : new WeaponAffix(affix.Kind, affix.Magnitude, tier);
                changed |= tier != WeaponModTier.I;
            }
            return changed ? new WeaponInstance(draft.InstanceId,draft.Definition,draft.DraftRarity,
                draft.HasGlyph,draft.HasNativeDeadlineScope,affixes) : draft;
        }

        internal const int GlyphChancePercent = 24;
        internal const int DeadlineScopeChancePercent = 50;

        // Cosmetic draw has an independent deterministic stream: keeping a weapon
        // does not change rarity, affixes, or the next reward of a seeded run.
        internal static bool RollGlyph(int seed, int instanceId)
        {
            return Mix(unchecked((uint)(seed ^ instanceId * 1274126177))) % 100u < GlyphChancePercent;
        }

        internal static bool RollDeadlineScope(int seed, int instanceId) =>
            DeadlineHash(seed, instanceId) % 100u < DeadlineScopeChancePercent;

        private static uint DeadlineHash(int seed, int instanceId) =>
            Mix(unchecked((uint)seed ^ (uint)instanceId * 0x9E3779B9u ^ 0x53434F50u));

        private static uint Mix(uint hash)
        {
            unchecked
            {
                hash ^= hash >> 16;
                hash *= 0x7feb352du;
                hash ^= hash >> 15;
                hash *= 0x846ca68bu;
                return hash ^ (hash >> 16);
            }
        }

        private WeaponInstance ResolveDeadlineLoadout(WeaponInstance draft, int seed)
        {
            if (draft.Definition.Id != WeaponId.Deadline || draft.Optic != WeaponOptic.Standard) return draft;
            // Deliberate optic choice is authoritative. The native 50/50
            // tube belongs only to a gun without a rolled or specified optic.
            var affixes = new List<WeaponAffix>(draft.Affixes);
            return new WeaponInstance(draft.InstanceId,draft.Definition,draft.DraftRarity,
                draft.HasGlyph,RollDeadlineScope(seed,draft.InstanceId),affixes.ToArray());
        }

        private WeaponInstance Draft(System.Random random, int id, WeaponDefinition definition, WeaponRarity rarity,
            WeaponInstance alternative, bool glyph)
        {
            Span<WeaponModifier> candidates = stackalloc WeaponModifier[s_modifiers.Length];
            var remaining = 0;
            foreach (var modifier in s_modifiers)
            {
                if (Compatible(definition, modifier) && (int)WeaponModCatalog.MinRarity(modifier) <= (int)rarity)
                {
                    candidates[remaining++] = modifier;
                }
            }

            // Legendary adds its signature, not a fourth ordinary affix roll.
            var ordinaryTier = rarity==WeaponRarity.Legendary ? WeaponRarity.Epic : rarity;
            var count = ordinaryTier == WeaponRarity.Common ? random.Next(2) : (int)ordinaryTier;
            var affixes = new WeaponAffix[Mathf.Min(count, remaining)];
            for (var index = 0; index < affixes.Length && remaining > 0; index++)
            {
                // Every Epic includes a sight and a chamber load; other drafts can roll miscellaneous kits.
                var preferred = (index, ordinaryTier) switch
                {
                    (0, WeaponRarity.Epic) => WeaponModSlot.Optic,
                    (1, WeaponRarity.Epic) => WeaponModSlot.Payload,
                    _ => WeaponModSlot.None
                };
                var selected = DrawAffix(random, candidates[..remaining], preferred, alternative);
                affixes[index] = new WeaponAffix(selected, Magnitude(selected, (float)random.NextDouble()));
                var next = 0;
                for (var candidate = 0; candidate < remaining; candidate++)
                {
                    if (CompatibleTogether(selected, candidates[candidate]))
                    {
                        candidates[next++] = candidates[candidate];
                    }
                }

                remaining = next;
            }

            return new WeaponInstance(id, definition, rarity, glyph, affixes);
        }

        internal WeaponInstance CreateSpecified(System.Random random, int id, WeaponDefinition definition, WeaponRarity rarity, int modifiers)
        {
            var selected = new List<WeaponAffix>(3);
            foreach (var modifier in s_modifiers)
            {
                if ((modifiers & (1 << (int)modifier)) == 0 || !Compatible(definition, modifier))
                {
                    continue;
                }

                var compatible = true;
                foreach (var affix in selected)
                {
                    compatible &= CompatibleTogether(modifier, affix.Kind);
                }

                if (compatible)
                {
                    selected.Add(new WeaponAffix(modifier, Magnitude(modifier, (float)random.NextDouble())));
                }
            }

            return new WeaponInstance(id, definition, rarity, selected.ToArray());
        }

        internal bool CompatibleTogether(WeaponModifier first, WeaponModifier second)
        {
            if (first == second || WeaponModCatalog.Slot(first) == WeaponModCatalog.Slot(second))
            {
                return false;
            }

            return !Conflict(first, second) && !Conflict(second, first);
        }

        private static bool Conflict(WeaponModifier pattern, WeaponModifier payload)
        {
            return pattern switch
            {
                WeaponModifier.Splitter => payload == WeaponModifier.ExplosiveCore || WeaponModCatalog.IsNewPayload(payload),
                WeaponModifier.FanOutput or WeaponModifier.SlugConversion => WeaponModCatalog.IsNewPayload(payload),
                _ => false
            };
        }

        internal bool Compatible(WeaponDefinition definition, WeaponModifier modifier)
        {
            // This authored catalog contains only the ten ordinary receivers;
            // the encounter-managed PhaseRail loan is not drafted here.
            return definition != null && WeaponModCatalog.Slot(modifier) != WeaponModSlot.None;
        }

        internal bool Compatible(WeaponType type, WeaponModifier modifier)
        {
            return WeaponModCatalog.Slot(modifier) != WeaponModSlot.None;
        }

        private static WeaponDefinition DrawModel(System.Random random, WeaponDefinition[] source, int depth, WeaponRarity rarity, WeaponId? excluded)
        {
            if (source == null)
            {
                return null;
            }

            // Unique by serialized model ID, so a duplicate in authored loot cannot consume the other stand.
            Span<int> indices = stackalloc int[source.Length];
            Span<int> weights = stackalloc int[source.Length];
            var total = 0;
            var count = 0;
            for (var index = 0; index < source.Length; index++)
            {
                var definition = source[index];
                if (definition == null || definition.Id == excluded ||
                      rarity==WeaponRarity.Legendary && LegendaryArmory.SignatureOf(definition.Id)==WeaponSignature.None)
                {
                    continue;
                }

                var weight = definition.Id switch
                {
                    WeaponId.Overtime => depth >= 4 && rarity >= WeaponRarity.Rare ? 145 : 0,
                    WeaponId.SeveranceMkII => depth >= 3 && rarity >= WeaponRarity.Uncommon ? 85 : 0,
                    _ => 100
                };
                if (weight == 0)
                {
                    continue;
                }

                var duplicate = false;
                for (var existing = 0; existing < count; existing++)
                {
                    duplicate |= source[indices[existing]].Id == definition.Id;
                }

                if (!duplicate)
                {
                    indices[count] = index;
                    weights[count++] = weight;
                    total += weight;
                }
            }

            if (total == 0)
            {
                return null;
            }

            var roll = random.Next(total);
            for (var index = 0; index < count; index++)
            {
                if ((roll -= weights[index]) < 0)
                {
                    return source[indices[index]];
                }
            }

            return null;
        }

        private static WeaponModifier DrawAffix(System.Random random, ReadOnlySpan<WeaponModifier> candidates, WeaponModSlot preferred, WeaponInstance alternative)
        {
            Span<int> weights = stackalloc int[candidates.Length];
            var total = 0;
            var matched = false;
            foreach (var candidate in candidates)
            {
                matched |= WeaponModCatalog.Slot(candidate) == preferred;
            }

            for (var index = 0; index < candidates.Length; index++)
            {
                var modifier = candidates[index];
                if (matched && WeaponModCatalog.Slot(modifier) != preferred)
                {
                    weights[index] = 0;
                    continue;
                }

                var weight = WeaponModCatalog.Slot(modifier) is WeaponModSlot.Optic or WeaponModSlot.Payload ? 14 : 9;
                if (alternative?.Modifier(modifier) > 0f)
                {
                    weight = Mathf.Max(1, weight / 4);
                }

                weights[index] = weight;
                total += weight;
            }

            var roll = random.Next(total);
            for (var index = 0; index < weights.Length; index++)
            {
                if ((roll -= weights[index]) < 0)
                {
                    return candidates[index];
                }
            }

            return candidates[0];
        }

        private static float Magnitude(WeaponModifier modifier, float roll)
        {
            return modifier switch
            {
                WeaponModifier.BurstModule => Mathf.Lerp(0.052f, 0.075f, roll),
                WeaponModifier.SlugConversion => Mathf.Lerp(4.3f, 5.2f, roll),
                WeaponModifier.Splitter => Mathf.Lerp(4f, 7f, roll),
                WeaponModifier.ExplosiveCore => Mathf.Lerp(1.4f, 2.1f, roll),
                WeaponModifier.RicochetChamber => Mathf.Lerp(0.65f, 0.86f, roll),
                WeaponModifier.CryoPayload => Mathf.Lerp(0.9f, 1.6f, roll),
                WeaponModifier.FanOutput => Mathf.Lerp(5f, 9f, roll),
                WeaponModifier.GyroscopicStabilizer => Mathf.Lerp(0.31f, 0.52f, roll),
                WeaponModifier.PhaseAccelerator => Mathf.Lerp(0.55f, 0.95f, roll),
                WeaponModifier.OverloadCell => Mathf.Lerp(1.35f, 1.6f, roll),
                WeaponModifier.ThermicRounds => Mathf.Lerp(0.35f, 0.45f, roll),
                WeaponModifier.StasisRounds => Mathf.Lerp(1.7f, 2.1f, roll),
                WeaponModifier.ArcRounds => Mathf.Lerp(4.5f, 6.0f, roll),
                WeaponModifier.Detonation => Mathf.Lerp(20f, 25f, roll),
                WeaponModifier.Kickback => Mathf.Lerp(1.35f, 1.65f, roll),
                WeaponModifier.MagneticRounds => 1f,
                WeaponModifier.EchoRounds => Mathf.Lerp(2.4f, 3.2f, roll),
                _ => 1f
            };
        }

        private static WeaponRarity RollRarity(System.Random random, int depth, bool priority)
        {
            var (common, uncommon, rare) = depth switch
            {
                <= 1 => (44, 90, 100),
                2 => (30, 75, 97),
                3 => (22, 59, 92),
                4 => (13, 49, 88),
                _ => (4, 32, 78)
            };
            var roll = random.Next(100) + (priority ? 7 : 0);
            return roll < common ? WeaponRarity.Common : roll < uncommon ? WeaponRarity.Uncommon :
                roll < rare ? WeaponRarity.Rare : WeaponRarity.Epic;
        }
    }

    internal struct AmmoStock
    {
        private int _carbine;
        private int _shells;
        private int _rail;
        private int _pistol;
        private int _micro;
        private int _structure;
        private int _chain;
        private int _severance;
        private int _overtime;
        private int _chrono;

        internal int Get(WeaponId type)
        {
            return type switch
            {
                WeaponId.Compliance => _carbine,
                WeaponId.Termination => _shells,
                WeaponId.Deadline => _rail,
                WeaponId.Directive => _pistol,
                WeaponId.Micromanagement => _micro,
                WeaponId.Restructuring => _structure,
                WeaponId.ChainOfCommand => _chain,
                WeaponId.Severance => _severance,
                WeaponId.Overtime => _overtime,
                WeaponId.SeveranceMkII => _chrono,
                _ => 0
            };
        }

        internal void Add(WeaponId type, int amount)
        {
            switch (type)
            {
                case WeaponId.Compliance:
                    _carbine += amount;
                    break;
                case WeaponId.Termination:
                    _shells += amount;
                    break;
                case WeaponId.Deadline:
                    _rail += amount;
                    break;
                case WeaponId.Directive:
                    _pistol += amount;
                    break;
                case WeaponId.Micromanagement:
                    _micro += amount;
                    break;
                case WeaponId.Restructuring:
                    _structure += amount;
                    break;
                case WeaponId.ChainOfCommand:
                    _chain += amount;
                    break;
                case WeaponId.Severance:
                    _severance += amount;
                    break;
                case WeaponId.Overtime:
                    _overtime += amount;
                    break;
                case WeaponId.SeveranceMkII:
                    _chrono += amount;
                    break;
            }
        }

        internal void Reconcile(in AmmoStock latest, in AmmoStock watermark)
        {
            _carbine += latest._carbine - watermark._carbine;
            _shells += latest._shells - watermark._shells;
            _rail += latest._rail - watermark._rail;
            _pistol += latest._pistol - watermark._pistol;
            _micro += latest._micro - watermark._micro;
            _structure += latest._structure - watermark._structure;
            _chain += latest._chain - watermark._chain;
            _severance += latest._severance - watermark._severance;
            _overtime += latest._overtime - watermark._overtime;
            _chrono += latest._chrono - watermark._chrono;
        }
    }
}
