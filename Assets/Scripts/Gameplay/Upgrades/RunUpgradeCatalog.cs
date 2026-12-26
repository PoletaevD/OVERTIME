using System;
using UnityEngine;

namespace Overtime
{
    internal enum UpgradeId
    {
        OverclockedReceiver = 0,
        ExtendedMagazine = 1,
        RapidService = 2,
        KineticCharge = 3,
        MagneticAcceleration = 4,
        AutoFeed = 5,
        Freefall = 6,
        SecondDraft = 7,
        QualityAssurance = 8,
        ExploitWindow = 9,
        ResidualMemory = 10,
        EfficientRecall = 11,
        SafeReturn = 12,
        BadTake = 13,
        AcceleratedProcessing = 14,
        Hypervelocity = 15,
        ExtendedBattery = 16,
        PerformanceBonus = 17,
        PenetrationProtocol = 18,
        RicochetMatrix = 19,
        TwinOutput = 20,
        TerminalBallistics = 21,
        CloseQuarters = 22,
        VerticalAdvantage = 23,
        TacticalExchange = 24,
        LastWord = 25,
        SurgicalStrike = 26,
        BloodBattery = 27,
        ExtendedEdge = 28,
        TimeSever = 29,
        FocusProtocol = 30,
        PrecisionLock = 31,
        SteadyProcessing = 32,
        Scavenger = 33,
        Hourglass = 34,
        FeedbackLoop = 35,
        BladeAndBullet = 36,
        MagneticExecution = 37,
        MagneticField = 38,
        Clockwork = 39,
        Ricochet = 40,
        AdsPierce = 41,
        EnergyCapacity = 42,
        HealthCapacity = 43,
        MedkitChance = 44,
        EnergyOrbChance = 45,
        PickupMagnet = 46,
        KnifePrimer = 47,
        KnifeWave = 48,
        KnifeSiphon = 49,
        EnergyEfficiency = 50,
        SlowBallistics = 51,
        ShieldBreaker = 52,
        LastRound = 53,
        MagazineSize = 54,
        GeneralDamage = 55,
        CoinChance = 56,
        RechargeShield = 57,
        FastReload = 58,
        GravityDamage = 59,
        OrbMagazine = 60,
        RewindBlast = 61,
        LandingBlast = 62,
        CoinValue = 63,
        LastResort = 64,
        SwapShot = 65,
        KnifeShield = 66,
        RearOffice = 67,
        FastSwitch = 68,
        Count = 69
    }

    internal enum UpgradeCategory
    {
        Weapon,
        Gravity,
        Reset,
        Override,
        Recall,
        BulletTime,
        Energy,
        Melee,
        Aim,
        Scavenging
    }

    internal enum UpgradeRarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary
    }

    [Serializable]
    internal sealed class RunUpgradeDefinition
    {
        [SerializeField] private UpgradeId _id;
        [SerializeField] private string _title;
        [SerializeField, TextArea] private string _description;
        [SerializeField] private string _numbers;
        [SerializeField] private UpgradeCategory _category;
        [SerializeField] private UpgradeRarity _rarity;
        [SerializeField, Min(1)] private int _maxLevel = 1;
        [SerializeField, Min(0f)] private float _magnitude;
        [SerializeField, Min(0f)] private float _seconds;
        [SerializeField, Min(0f)] private float _radius;
        [SerializeField, Min(0f)] private float _limit;
        [SerializeField] private Sprite _icon;
        [SerializeField] private float[] _rankValues;
        [SerializeField] private int _unit;
        internal float ValueAt(int rank)
        {
            if (rank <= 0 || _rankValues == null || _rankValues.Length == 0) return 0f;
            return _rankValues[Mathf.Min(rank, _rankValues.Length) - 1];
        }
        internal string ValueTextAt(int rank)
        {
            if (rank <= 0) return "—";
            var n = ValueAt(rank);
            var pct = Mathf.RoundToInt(n * 100f);
            rank = Mathf.Min(rank, MaxLevel);
            return _unit switch
            {
                1 => n == 1 ? "1 bounce" : $"{n:0} bounces",
                2 => n == 1 ? "1 extra enemy" : $"{n:0} extra enemies",
                3 => $"+{n:0} chrono",
                4 => $"+{n:0} HP",
                5 => $"{pct}% of knife damage",
                6 => $"−{pct}% cost",
                7 => rank == 1 ? "+1 weapon magazine increment" : "+2 weapon magazine increments",
                8 => $"{n:0} shield HP",
                9 => rank == 1 ? "1/3 magazine" : rank == 2 ? "1/2 magazine" : "full magazine",
                10 when _id == UpgradeId.LandingBlast => rank == 1 ? $"Directive shot / {2.2f + Radius:0.#} m"
                    : rank == 2 ? $"Termination shell / {2.6f + Radius:0.#} m" : $"Severance Mk II shot / {3.2f + Radius:0.#} m",
                10 => rank == 1 ? "Directive shot / 2.2 m" : rank == 2 ? "Termination shell / 2.6 m" : "Severance Mk II shot / 3.2 m",
                11 => "1 revive • 50% HP • 60 shield",
                12 => $"+5 shield per knife kill / {n:0} max",
                _ => $"+{pct}%"
            };
        }

        internal UpgradeId Id => _id;
        internal string Title => _title;
        internal string Description => _description;
        internal string Numbers => string.Format(_numbers, Magnitude, Seconds, Radius);
        internal UpgradeCategory Category => _category;
        internal UpgradeRarity Rarity => _rarity;
        internal int MaxLevel => Mathf.Max(1, _maxLevel);
        internal float Magnitude => Mathf.Max(0f, _magnitude);
        internal float Seconds => Mathf.Max(0f, _seconds);
        internal float Radius => Mathf.Max(0f, _radius);
        internal float Limit => Mathf.Max(0f, _limit);
        internal Sprite Icon => _icon != null ? _icon : _icon = Resources.Load<Sprite>("PerkIcons/" + _id);
    }

    internal sealed class RunUpgradeCatalog : ScriptableObject
    {
        [SerializeField] private RunUpgradeDefinition[] _definitions;
        [SerializeField] private Vector3 _rarityWeights = new(55f, 35f, 10f);
        [SerializeField] private Vector2 _premiumWeights = new(6f, 2f);
        [SerializeField, Min(1f)] private float _synergyWeight = 1.35f;
        [SerializeField, Min(1f)] private float _maxSynergyWeight = 1.5f;

        internal RunUpgradeDefinition[] Definitions => _definitions;
        internal RunUpgradeDefinition Lookup(UpgradeId id)
        {
            if (_definitions != null)
                foreach (var def in _definitions) if (def != null && def.Id == id) return def;
            return null;
        }
        internal float SynergyWeight => Mathf.Clamp(_synergyWeight, 1f, Mathf.Max(1f, _maxSynergyWeight));

        internal float RarityWeight(UpgradeRarity rarity)
        {
            return Mathf.Max(0f, rarity switch
            {
                UpgradeRarity.Epic => _premiumWeights.x,
                UpgradeRarity.Legendary => _premiumWeights.y,
                _ => _rarityWeights[(int)rarity]
            });
        }
    }
}
