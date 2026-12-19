namespace Overtime
{
    internal enum FieldOrder { Standard, Armored, Rapid }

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
