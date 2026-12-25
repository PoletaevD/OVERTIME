using System;
using System.Collections.Generic;

namespace Overtime
{
    [Flags]
    internal enum ShiftRule
    {
        None = 0,
        NightShift = 1 << 0,
        FireCode = 1 << 1,
        SecurityIsolation = 1 << 2,
        RushHour = 1 << 3,
        EmergencyDrop = 1 << 4,
        ServiceWindow = 1 << 5
    }

    internal readonly struct ShiftRuleSlice
    {
        internal readonly ShiftRule Rule;
        internal readonly int Remaining;
        internal readonly int Length;
        internal readonly int StartIndex;

        internal ShiftRuleSlice(ShiftRule rule, int remaining, int length, int startIndex)
        {
            Rule = rule;
            Remaining = remaining;
            Length = length;
            StartIndex = startIndex;
        }
    }

    // Only the route seed and ordered, committed depth determine a rule. The player
    // timeline, FX clock, and all loot/generator RNG streams are independent.
    internal static class ShiftRuleSchedule
    {
        private static readonly ShiftRule[] Rules =
        {
            ShiftRule.NightShift, ShiftRule.FireCode, ShiftRule.SecurityIsolation,
            ShiftRule.RushHour, ShiftRule.EmergencyDrop, ShiftRule.ServiceWindow
        };

        internal static ShiftRuleSlice ForRoute(SectorRoute route, int roomIndex, ShiftRule enabled)
        {
            var plan = route?.Plan;
            if (plan == null || !route.Seamless || route.Orientation != null ||
                roomIndex < 0 || roomIndex >= plan.Count || enabled == ShiftRule.None)
                return default;

            var eligible = new bool[plan.Count];
            for (var index = 0; index < eligible.Length; index++)
            {
                var options = plan.At(index);
                // Mixed eligible/protected branch depths are a boundary for both branches.
                // The selected door never silently rerolls the following rules.
                eligible[index] = options.Count > 0;
                foreach (var node in options)
                    eligible[index] &= Eligible(node);
            }

            return At(route.Progression.Seed, roomIndex, eligible, enabled);
        }

        private static bool Eligible(RouteNode node) =>
            node?.Room != null && !node.Room.IsQuiet && node.Room.Id != DeadAirArena.RoomId &&
            node.Room.Category is not (RoomCategory.Entry or RoomCategory.Containment or RoomCategory.Executor);

        internal static ShiftRuleSlice At(int seed, int roomIndex, IReadOnlyList<bool> eligibleByIndex, ShiftRule enabled)
        {
            if (eligibleByIndex == null || roomIndex < 0 || roomIndex >= eligibleByIndex.Count || !eligibleByIndex[roomIndex])
                return default;

            var available = new ShiftRule[Rules.Length];
            var count = 0;
            foreach (var rule in Rules)
                if ((enabled & rule) != 0) available[count++] = rule;
            if (count == 0) return default;

            var block = roomIndex;
            while (block > 0 && eligibleByIndex[block - 1]) block--;
            var end = roomIndex + 1;
            while (end < eligibleByIndex.Count && eligibleByIndex[end]) end++;

            var rng = new ScheduleRng(seed, block);
            var cursor = block + (end - block > 2 ? rng.Next(2) : 0);
            var last = ShiftRule.None;
            while (cursor + 1 < end)
            {
                var index = rng.Next(count - (count > 1 && last != ShiftRule.None ? 1 : 0));
                var current = ShiftRule.None;
                foreach (var rule in available)
                {
                    if (rule == ShiftRule.None || (count > 1 && rule == last)) continue;
                    if (index-- != 0) continue;
                    current = rule;
                    break;
                }

                var length = Math.Min(2 + rng.Next(2), end - cursor);
                if (roomIndex < cursor) return default;
                if (roomIndex < cursor + length)
                    return new ShiftRuleSlice(current, cursor + length - roomIndex, length, cursor);

                cursor += length;
                last = current;
                if (count == 1 || rng.Next(3) == 0) cursor++;
            }

            return default;
        }

        private struct ScheduleRng
        {
            private uint _state;

            internal ScheduleRng(int seed, int block)
            {
                unchecked { _state = (uint)seed ^ ((uint)block + 1u) * 0x9E3779B9u ^ 0x8BCA2F31u; }
            }

            internal int Next(int maximum)
            {
                unchecked
                {
                    _state += 0x9E3779B9u;
                    var value = _state;
                    value ^= value >> 16;
                    value *= 0x85EBCA6Bu;
                    value ^= value >> 13;
                    value *= 0xC2B2AE35u;
                    value ^= value >> 16;
                    return (int)(value % (uint)maximum);
                }
            }
        }
    }
}
