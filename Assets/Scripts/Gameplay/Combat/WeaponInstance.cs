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
        Epic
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
        IndexSight = 20
    }

    internal readonly struct WeaponAffix
    {
        internal WeaponModifier Kind { get; }
        internal float Magnitude { get; }

        internal WeaponAffix(WeaponModifier kind, float magnitude)
        {
            Kind = kind;
            Magnitude = magnitude;
        }
    }

    internal sealed class WeaponInstance
    {
        private readonly WeaponAffix[] _affixes;

        internal int InstanceId { get; }
        internal WeaponDefinition Definition { get; }
        internal WeaponRarity Rarity { get; }
        internal bool HasGlyph { get; }
        internal bool HasNativeDeadlineScope { get; }
        internal IReadOnlyList<WeaponAffix> Affixes => _affixes;
        internal WeaponState Stored { get; set; }
        internal WeaponOptic Optic { get; }
        internal WeaponPayload Payload { get; }
        internal float PayloadStrength { get; }
        internal WeaponAimProfile AimProfile => WeaponModCatalog.Aim(Definition, Optic, HasNativeDeadlineScope);

        internal WeaponInstance(int instanceId, WeaponDefinition definition, WeaponRarity rarity, params WeaponAffix[] affixes)
            : this(instanceId, definition, rarity, false, affixes) { }

        internal WeaponInstance(int instanceId, WeaponDefinition definition, WeaponRarity rarity, bool hasGlyph, params WeaponAffix[] affixes)
            : this(instanceId, definition, rarity, hasGlyph, false, affixes) { }

        internal WeaponInstance(int instanceId, WeaponDefinition definition, WeaponRarity rarity,
            bool hasGlyph, bool hasNativeDeadlineScope, params WeaponAffix[] affixes)
        {
            InstanceId = instanceId;
            Definition = definition;
            Rarity = rarity;
            HasGlyph = hasGlyph;
            _affixes = (WeaponAffix[])affixes.Clone();
            foreach (var affix in _affixes)
            {
                if (Optic == WeaponOptic.Standard)
                {
                    Optic = WeaponModCatalog.Optic(affix.Kind);
                }

                if (Payload == WeaponPayload.None)
                {
                    Payload = WeaponModCatalog.Payload(affix.Kind);
                    PayloadStrength = Payload != WeaponPayload.None ? affix.Magnitude : 0f;
                }
            }
            HasNativeDeadlineScope = definition.Id == WeaponId.Deadline &&
                (Optic == WeaponOptic.Scope || (hasNativeDeadlineScope && Optic == WeaponOptic.Standard));
            Stored = new WeaponState
            {
                Magazine = definition.Tuning.Magazine
            };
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
            lead = ResolveDeadlineLoadout(lead, scopeSeed);
            return reserve == null ? new[] { lead } : new[] { lead, ResolveDeadlineLoadout(reserve, scopeSeed) };
        }

        internal WeaponInstance Create(System.Random random, int id, WeaponDefinition definition, WeaponRarity rarity)
        {
            var draft = Draft(random, id, definition, rarity, null, RollGlyph((int)definition.Id * 4261, id));
            return ResolveDeadlineLoadout(draft, (int)definition.Id * 29761);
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
            if (draft.Definition.Id != WeaponId.Deadline) return draft;
            var hasScope = RollDeadlineScope(seed, draft.InstanceId);
            var affixes = new List<WeaponAffix>(draft.Affixes.Count);
            foreach (var affix in draft.Affixes)
            {
                if (WeaponModCatalog.Slot(affix.Kind) != WeaponModSlot.Optic)
                    affixes.Add(affix);
            }

            // Preserve the rarity's modifier budget without a second optic:
            // a compatible non-optic replacement uses a separate random stream.
            if (affixes.Count < draft.Affixes.Count)
            {
                Span<WeaponModifier> replacements = stackalloc WeaponModifier[s_modifiers.Length];
                var remaining = 0;
                foreach (var modifier in s_modifiers)
                {
                    if (WeaponModCatalog.Slot(modifier) == WeaponModSlot.Optic ||
                        (int)WeaponModCatalog.MinRarity(modifier) > (int)draft.Rarity || !Compatible(draft.Definition, modifier))
                        continue;
                    var compatible = true;
                    foreach (var affix in affixes) compatible &= CompatibleTogether(affix.Kind, modifier);
                    if (compatible) replacements[remaining++] = modifier;
                }
                if (remaining > 0)
                {
                    var random = new System.Random((int)(Mix(DeadlineHash(seed, draft.InstanceId) ^ 0x5245504Cu) & 0x7FFFFFFFu));
                    var modifier = DrawAffix(random, replacements[..remaining], WeaponModSlot.None, null);
                    affixes.Add(new WeaponAffix(modifier, Magnitude(modifier, (float)random.NextDouble())));
                }
            }

            return new WeaponInstance(draft.InstanceId, draft.Definition, draft.Rarity, draft.HasGlyph, hasScope, affixes.ToArray());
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

            var count = rarity == WeaponRarity.Common ? random.Next(2) : (int)rarity;
            var affixes = new WeaponAffix[Mathf.Min(count, remaining)];
            for (var index = 0; index < affixes.Length && remaining > 0; index++)
            {
                // Every Epic includes a sight and a chamber load; other drafts can roll miscellaneous kits.
                var preferred = (index, rarity) switch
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
            if (!Compatible(definition.Type, modifier))
            {
                return false;
            }

            var id = definition.Id;
            if (modifier == WeaponModifier.PhaseRounds && definition.Tuning.Targets > 1)
            {
                return false;
            }

            // Native firing kits retain their silhouettes and finite projectile budgets.
            return id switch
            {
                WeaponId.Restructuring when WeaponModCatalog.Slot(modifier) == WeaponModSlot.Payload => false,
                WeaponId.SeveranceMkII when modifier is WeaponModifier.ArcRounds or WeaponModifier.StasisRounds => false,
                WeaponId.ChainOfCommand when modifier == WeaponModifier.ArcRounds => false,
                WeaponId.Severance or WeaponId.SeveranceMkII or WeaponId.Restructuring or WeaponId.ChainOfCommand or WeaponId.Overtime
                    when modifier is WeaponModifier.PhaseRounds or WeaponModifier.EchoRounds => false,
                WeaponId.Micromanagement or WeaponId.Restructuring or WeaponId.ChainOfCommand
                    or WeaponId.Severance or WeaponId.SeveranceMkII or WeaponId.Overtime
                    when modifier is WeaponModifier.BurstModule or WeaponModifier.SlugConversion or WeaponModifier.Splitter
                        or WeaponModifier.ExplosiveCore or WeaponModifier.FanOutput => false,
                WeaponId.Micromanagement or WeaponId.Restructuring or WeaponId.ChainOfCommand or WeaponId.Overtime or WeaponId.SeveranceMkII
                    when modifier == WeaponModifier.RicochetChamber => false,
                _ => true
            };
        }

        internal bool Compatible(WeaponType type, WeaponModifier modifier)
        {
            return modifier switch
            {
                WeaponModifier.BurstModule => type is WeaponType.SemiAutomatic or WeaponType.Carbine,
                WeaponModifier.SlugConversion => type == WeaponType.Scatter,
                WeaponModifier.Splitter or WeaponModifier.ExplosiveCore or WeaponModifier.ScopeSight => type != WeaponType.Scatter,
                WeaponModifier.FanOutput => type != WeaponType.Charged,
                WeaponModifier.PhaseRounds => type is not (WeaponType.Charged or WeaponType.Scatter),
                _ => true
            };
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
                if (definition == null || definition.Id == excluded)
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
