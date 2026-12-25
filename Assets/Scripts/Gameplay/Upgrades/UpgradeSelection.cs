using System;
using System.Collections.Generic;

namespace Overtime
{
    internal sealed class UpgradeSelection
    {
        private readonly RunUpgradeCatalog _catalog;
        private readonly RunUpgradeState _state;
        private readonly Random _random;
        private readonly HashSet<int> _claimed = new(4);
        private readonly RunUpgradeDefinition[] _offers = new RunUpgradeDefinition[3];
        private readonly HashSet<UpgradeId> _previous = new(3);
        private int _reward;
        private bool _premiumOnly;
        private static bool IsPremium(RunUpgradeDefinition d) => d.Rarity is UpgradeRarity.Rare or UpgradeRarity.Legendary;
        internal bool HasPremium()
        {
            foreach(var d in _catalog.Definitions)
                if (d!=null && IsPremium(d) && _state.CanAcquire(d)) return true;
            return false;
        }

        internal UpgradeSelection(RunUpgradeCatalog catalog, RunUpgradeState state, int seed)
        {
            _catalog = catalog;
            _state = state;
            _random = new Random(seed);
        }

        internal int Count { get; private set; }
        internal bool Priority { get; private set; }

        internal RunUpgradeDefinition Offer(int index)
        {
            return _offers[index];
        }

        internal bool Open(int reward, bool priority = false, bool premiumOnly = false)
        {
            if (Count != 0 || _claimed.Contains(reward))
            {
                return false;
            }

            _reward = reward;
            Priority = priority;
            _premiumOnly=premiumOnly;
            for (var index = 0; index < _offers.Length; index++)
            {
                var definition = Draw(priority);
                if (definition == null)
                {
                    break;
                }

                _offers[Count++] = definition;
            }

            if (Count == 0)
            {
                _claimed.Add(reward);
                return false;
            }

            // Do not turn the link into a permanent "press 1" choice. The route has a separate RNG.
            for (var index = Count - 1; index > 0; index--)
            {
                var other = _random.Next(index + 1);
                (_offers[index], _offers[other]) = (_offers[other], _offers[index]);
            }

            _previous.Clear();
            for (var index = 0; index < Count; index++)
            {
                _previous.Add(_offers[index].Id);
            }
            return true;
        }

        internal bool Confirm(int index, out RunUpgradeDefinition definition)
        {
            definition = null;
            if (index < 0 || index >= Count || !_state.Acquire(_offers[index]))
            {
                return false;
            }

            definition = _offers[index];
            _claimed.Add(_reward);
            Array.Clear(_offers, 0, Count);
            Count = 0;
            return true;
        }

        internal float CategoryWeight(UpgradeCategory category)
        {
            return _state.HasCategory(category) ? _catalog.SynergyWeight : 1f;
        }

        private RunUpgradeDefinition Draw(bool priority)
        {
            // Prefer a real circuit completion, then a different play style. Only rank legal
            // choices: a depleted catalog can still fall back to two, one or zero cards.
            var catalog = _catalog.Definitions;
            var best = -1;
            var poolSize = 0;
            Span<int> counts = stackalloc int[(int)UpgradeRarity.Legendary + 1];
            Span<int> pool = stackalloc int[(int)UpgradeId.Count];
            for (var index = 0; index < catalog.Length; index++)
            {
                var candidate = catalog[index];
                if (!Available(candidate))
                {
                    continue;
                }

                var score = DraftScore(candidate);
                if (score < best)
                {
                    continue;
                }
                if (score > best)
                {
                    counts.Clear();
                    best = score;
                    poolSize = 0;
                }
                pool[poolSize++] = index;
                counts[(int)candidate.Rarity]++;
            }

            if (poolSize == 0)
            {
                return null;
            }

            var total = 0d;
            for (var index = 0; index < poolSize; index++)
            {
                total += Weight(catalog[pool[index]], counts, priority);
            }
            var value = _random.NextDouble() * total;
            for (var index = 0; index < poolSize; index++)
            {
                var candidate = catalog[pool[index]];
                value -= Weight(candidate, counts, priority);
                if (value < 0d)
                {
                    return candidate;
                }
            }

            return catalog[pool[poolSize - 1]];
        }

        private int DraftScore(RunUpgradeDefinition candidate)
        {
            var circuit = ProtocolCircuits.Socket(candidate.Id).circuit;
            var distinctCircuit = true;
            var distinctCategory = true;
            var needsSignature = Count == _offers.Length - 1;
            for (var index = 0; index < Count; index++)
            {
                var offered = _offers[index];
                distinctCircuit &= circuit == Circuit.None || ProtocolCircuits.Socket(offered.Id).circuit != circuit;
                distinctCategory &= offered.Category != candidate.Category;
                needsSignature &= !Signature(offered.Category);
            }

            var score = 0;
            if (distinctCircuit) score += 8;
            if (needsSignature && Signature(candidate.Category)) score += 4;
            if (distinctCategory) score += 2;
            if (!_previous.Contains(candidate.Id)) score++;
            return score;
        }

        private static bool Signature(UpgradeCategory category)
        {
            return category is UpgradeCategory.Gravity or UpgradeCategory.Reset or UpgradeCategory.Override or UpgradeCategory.Recall or UpgradeCategory.BulletTime;
        }

        private float Weight(RunUpgradeDefinition definition, ReadOnlySpan<int> counts, bool priority)
        {
            var rarity = definition.Rarity;
            var rarityWeight = priority ? rarity switch
            {
                UpgradeRarity.Common => 17f,
                UpgradeRarity.Uncommon => 34f,
                UpgradeRarity.Rare => 31f,
                UpgradeRarity.Epic => 12f,
                _ => 6f
            } : _catalog.RarityWeight(rarity);
            return rarityWeight * CategoryWeight(definition.Category) * (_state.Connects(definition.Id) ? 1.5f : 1f) / counts[(int)rarity];
        }

        private bool Available(RunUpgradeDefinition definition)
        {
            if (!_state.CanAcquire(definition) || _premiumOnly && !IsPremium(definition))
            {
                return false;
            }

            for (var index = 0; index < Count; index++)
            {
                if (_offers[index].Id == definition.Id)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
