namespace Overtime
{
    internal enum FieldOrder { Standard, Armored, Rapid, Suppressive, HotSwap, SelfRepair, Commander }

    internal static class FieldOrders
    {
        // Independent of weapon loot and room RNG; at most one and never a stack.
        internal static int Pick(int seed, int node, int deck, int eligibleCount, out FieldOrder order)
        {
            order = FieldOrder.Standard;
            if (eligibleCount < 2 || deck < 1) return -1;
            uint basis = unchecked((uint)seed ^ (uint)node * 0x9e3779b9u ^ (uint)deck * 0x85ebca6bu);
            uint chance = Mix(basis);
            if (chance % 100u >= (deck == 1 ? 27u : 42u)) return -1;
            order = (Mix(basis ^ 0xb5297a4du) & 1u) == 0 ? FieldOrder.Armored : FieldOrder.Rapid;
            return (int)(Mix(basis ^ 0x68e31da4u) % (uint)eligibleCount);
        }

        // An independent draw per wave seat: reconstructing the same room never rerolls the kit.
        internal static bool AlternateEnforcer(int seed, int node, int variant, int slot)
        {
            uint key = unchecked((uint)seed ^ (uint)node * 0x9E3779B9u ^ (uint)variant * 0x85EBCA6Bu ^ (uint)slot * 0x27D4EB2Du);
            return (Mix(key ^ 0xED149352u) & 1u) != 0;
        }

        internal static int PickCommander(int seed, int node, int deck, int eligible)
        {
            if (deck < 1 || eligible == 0) return -1;
            uint basis = unchecked((uint)seed ^ (uint)node * 0x9e3779b9u ^ (uint)deck * 0x85ebca6bu);
            if (Mix(basis ^ 0xcc70a116u) % 100u >= (deck == 1 ? 8u : 32u)) return -1;
            return (int)(Mix(basis ^ 0xd260ff39u) % (uint)eligible);
        }

        // Fill only empty legacy room rolls. Domain separated so no other
        // seed, roster, field order, or enemy loadout draw is consumed.
        internal static int PickSupplemental(int seed, int node, int deck, int eligibleCount, bool legacyAssigned,
            out FieldOrder order)
        {
            order = FieldOrder.Standard;
            if (legacyAssigned || eligibleCount == 0 || deck < 1) return -1;
            uint basis = unchecked((uint)seed ^ (uint)node * 0x9e3779b9u ^ (uint)deck * 0x85ebca6bu);
            if (Mix(basis ^ 0x50939ac9u) % 100u >= (deck == 1 ? 14u : 33u)) return -1;
            order = (Mix(basis ^ 0xf6a57b43u) % 3u) switch
            {
                0u => FieldOrder.Suppressive,
                1u => FieldOrder.HotSwap,
                _ => FieldOrder.SelfRepair
            };
            return (int)(Mix(basis ^ 0x12d52ed9u) % (uint)eligibleCount);
        }

        internal static bool Supplemental(FieldOrder order) =>
            order is FieldOrder.Suppressive or FieldOrder.HotSwap or FieldOrder.SelfRepair;

        internal static bool SupplementalEligible(SecurityEnemyKind kind, AnnexDuty duty, bool unique, bool shield, bool wall) =>
            kind == SecurityEnemyKind.Guard && duty == AnnexDuty.None && !unique && !shield && !wall;

        internal static int GuardBurst(FieldOrder order, int rolled, int magazine) =>
            System.Math.Min(magazine, rolled + (order == FieldOrder.Suppressive ? 2 : 0));

        internal static float GuardReload(FieldOrder order, float duration) =>
            order == FieldOrder.HotSwap ? duration * .65f : duration;

        internal const float RepairSeconds = 2.2f;
        internal static bool CanChargeRepair(FieldOrder order, bool spent, bool seesPlayer, bool playerAlive,
            int health, int maximum) =>
            order == FieldOrder.SelfRepair && !spent && !seesPlayer && playerAlive &&
            health > 0 && health <= maximum * .75f;

        internal static int RepairAmount(int maximum) => System.Math.Max(1, (int)(maximum * .18f));

        internal static bool Eligible(SecurityEnemyKind kind) =>
            kind is SecurityEnemyKind.Guard or SecurityEnemyKind.Drone;

        internal static float DamageScale(FieldOrder order, bool weakPoint) =>
            order == FieldOrder.Armored && !weakPoint ? .68f : 1f;

        internal static float CooldownScale(FieldOrder order) => order == FieldOrder.Rapid ? .77f : 1f;

        private static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16; x *= 0x7feb352du;
                x ^= x >> 15; x *= 0x846ca68bu;
                return x ^ (x >> 16);
            }
        }
    }
}
