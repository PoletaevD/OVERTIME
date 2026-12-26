using UnityEngine;

namespace Overtime
{
    internal sealed class VendingPriceTable : ScriptableObject
    {
        internal const string ResourcePath = "Vending/Meridian Vending Prices";
        [SerializeField] private int[] _weapons = { 80, 100, 140, 190 };
        [SerializeField, Min(1)] private int _legendaryWeaponPrice = 240;
        [SerializeField] private int[] _perks = { 70, 90, 130, 170, 220 };
        [SerializeField, Min(1)] private int _health = 40;
        [SerializeField, Min(1)] private int _chrono = 40;
        [SerializeField, Min(1)] private int _revive = 280;
        [SerializeField, Range(0f, 1f)] private float _roomChance = .14f;
        [SerializeField, Range(0f, 1f)] private float _reviveChance = .12f;
        [SerializeField, Min(1)] private int _reviveFirstDepth = 5;

        internal int WeaponPrice(WeaponRarity rarity) => rarity == WeaponRarity.Legendary
            ? Mathf.Max(Read(_weapons, (int)WeaponRarity.Epic, 80, 30) + 1, _legendaryWeaponPrice)
            : Read(_weapons, (int)rarity, 80, 30);
        internal int PerkPrice(UpgradeRarity rarity) => Read(_perks, (int)rarity, 70, 30);
        // Half a recovery sphere for the first refresh; another quarter sphere per use.
        internal static int RerollPrice(int completed) => 20 + 10 * completed;
        internal int HealthPrice => Mathf.Max(1, _health);
        internal int ChronoPrice => Mathf.Max(1, _chrono);
        internal int RevivePrice => Mathf.Max(Mathf.Max(WeaponPrice(WeaponRarity.Legendary), PerkPrice(UpgradeRarity.Legendary)) + 1, _revive);
        internal float RoomChance => Mathf.Clamp01(_roomChance);
        internal bool CanStockRevive(int depth, double coin) => depth >= _reviveFirstDepth && coin < Mathf.Clamp01(_reviveChance);

        private static int Read(int[] data, int index, int basePrice, int step)
        {
            if (data == null || index < 0 || index >= data.Length) return basePrice + Mathf.Max(0, index) * step;
            var price = basePrice - 1;
            // Each grade must cost more than the one before it; a tune cannot
            // accidentally make a Legendary less expensive than a Common.
            for (var grade = 0; grade <= index; grade++)
                price = Mathf.Max(price + 1, data[grade]);
            return price;
        }
    }
}
