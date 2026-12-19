using System;

namespace Overtime
{
    // A circuit is a bonus for joining opposite contacts, never a second spend or a random proc.
    // Contacts live in the run build. Their timers belong to the player's rewindable snapshot.
    internal enum Circuit
    {
        None = -1,
        Reprint,
        Cloak,
        Aftercut,
        Orbit,
        Parallax,
        Reserve,
        CornerOffice,
        LiveCircuit,
        ClosingArgument,
        ProtectedReturn,
        OffsiteAudit,
        FlexibleHours,
        SupplyChain,
        Cashflow,
        Count
    }

    internal static class ProtocolCircuits
    {
        internal const float GuardDuration = 2f;
        internal const float GuardScale = 0.4f;
        internal const float WaveDuration = 3f;
        internal const float WaveRange = 9f;
        internal const float WaveDamage = 36f;
        internal const float OrbitDuration = 2f;
        internal const float OrbitRetention = 0.8f;
        internal const float FeedCooldown = 6f;
        internal const int FeedRounds = 2;
        internal const int Both = 3;

        // A linked bonus is a third, named run perk. No ordinary interaction is a reward.
        // None of these definitions is part of the 26-card, rankable offer catalog.
        internal static readonly ProtocolLink[] Links =
        {
            new(Circuit.CornerOffice,"CORNER OFFICE","An aimed projectile earns one extra enemy pass after its first real bounce. It never passes through cover.", UpgradeId.Ricochet, UpgradeId.AdsPierce, true),
            new(Circuit.LiveCircuit,"LIVE CIRCUIT","Collect a chrono orb during a reload to finish that reload on the equipped weapon.", UpgradeId.EnergyOrbChance, UpgradeId.OrbMagazine, true),
            new(Circuit.ClosingArgument,"CLOSING ARGUMENT","A knife-primed final round adds 15% of base shot damage. One accepted volley; no additional charge per target.", UpgradeId.KnifePrimer, UpgradeId.LastRound, true),
            new(Circuit.ProtectedReturn,"PROTECTED RETURN","After using your revive, shield recharge starts 1s sooner until its first complete refill.", UpgradeId.RechargeShield, UpgradeId.LastResort, true),
            new(Circuit.OffsiteAudit,"OFFSITE AUDIT","Landing blasts gain 20% radius after detaching from a wall or ceiling. Rewind blasts and damage are unchanged.", UpgradeId.GravityDamage, UpgradeId.LandingBlast, true),
            new(Circuit.FlexibleHours,"FLEXIBLE HOURS","At 25 chrono or less, Bullet Time costs a further 10% less. No effect on other powers.", UpgradeId.EnergyCapacity, UpgradeId.EnergyEfficiency, true),
            new(Circuit.SupplyChain,"SUPPLY CHAIN","At full health a real medkit restores up to 5 missing chrono instead. When both are full it stays on the floor.", UpgradeId.PickupMagnet, UpgradeId.MedkitChance, true),
            new(Circuit.Cashflow,"CASH FLOW","The first coin collected in each room also heals up to 3 missing HP. Rewinding never reissues the payment.", UpgradeId.CoinChance, UpgradeId.CoinValue, true),
        };
        internal static (Circuit circuit, int contact) Socket(UpgradeId id)
        {
            foreach(var link in Links)
            {
                if (id == link.A) return (link.Circuit, 1);
                if (id == link.B) return (link.Circuit, 2);
            }
            return (Circuit.None, 0);
        }
        internal static string Effect(Circuit circuit)
        {
            foreach(var link in Links) if(link.Circuit == circuit) return link.Effect;
            return string.Empty;
        }
    }

    internal sealed class ProtocolLink
    {
        internal readonly Circuit Circuit;
        internal readonly string Id, Title, Effect;
        internal readonly UpgradeId A, B;
        internal readonly bool HasBonus;
        private UnityEngine.Sprite _icon;
        internal UnityEngine.Sprite Icon => _icon != null ? _icon : _icon = UnityEngine.Resources.Load<UnityEngine.Sprite>("PerkIcons/Bonuses/" + Id);
        internal ProtocolLink(Circuit circuit, string title, string effect, UpgradeId a, UpgradeId b, bool bonus)
        { Circuit=circuit; Id=circuit.ToString(); Title=title; Effect=effect; A=a; B=b; HasBonus=bonus; }
    }
}
