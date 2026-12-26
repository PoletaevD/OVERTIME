namespace Overtime
{
    internal enum WeaponSignature
    {
        None, Backdraft, HeldOrder, FloorManager, RemoteApproval, ChainOfCustody, CutTheCorner, Warrant,
        UnlimitedAccess, CompoundInterest, Carryover
    }

    internal enum LegendaryAcquisition : byte
    {
        FieldWeaponReward,
        VendingOffer
    }

    // One authored behavior per supported receiver, independent of the affix budget.
    // These are not perks or ordinary affixes. A committed acquisition site controls the tier.
    internal static class LegendaryArmory
    {
        // Release gate: apply the separately sealed one-line activation ONLY
        // after all ten native behaviors and actual acquisition sites pass.
        internal static bool LootEnabled => true;
        internal const int RareRoomChancePercent = 18;

        // Separate chances per actual result surface, not per refresh, per preview, or per weapon.
        internal const int FieldChancePercent = 2;
        internal const int VendorChancePercent = 5;

        internal static bool Eligible(RouteNode node, LegendaryAcquisition source)
        {
            if (node == null || node.Room == null || node.Deck <= 0 ||
                node.Room.Category is RoomCategory.Entry or RoomCategory.Executor)
                return false;

            return source switch
            {
                LegendaryAcquisition.FieldWeaponReward => !node.Room.IsQuiet && node.Reward != RoomReward.PremiumWeapon,
                LegendaryAcquisition.VendingOffer => true, // VendingShop.Reserve separately proves a real valid site.
                _ => false
            };
        }
        internal static WeaponSignature SignatureOf(WeaponId id) => id switch
        {
            WeaponId.Termination => WeaponSignature.Backdraft,
            WeaponId.Deadline => WeaponSignature.HeldOrder,
            WeaponId.Micromanagement => WeaponSignature.FloorManager,
            WeaponId.Restructuring => WeaponSignature.RemoteApproval,
            WeaponId.ChainOfCommand => WeaponSignature.ChainOfCustody,
            WeaponId.Severance => WeaponSignature.CutTheCorner,
            WeaponId.SeveranceMkII => WeaponSignature.Warrant,
            WeaponId.Directive => WeaponSignature.UnlimitedAccess,
            WeaponId.Compliance => WeaponSignature.CompoundInterest,
            WeaponId.Overtime => WeaponSignature.Carryover,
            _ => WeaponSignature.None,
        };

        internal static string Name(WeaponSignature signature) => signature switch
        {
            WeaponSignature.Backdraft => "BACKDRAFT",
            WeaponSignature.HeldOrder => "HELD ORDER",
            WeaponSignature.FloorManager => "FLOOR MANAGER",
            WeaponSignature.RemoteApproval => "REMOTE APPROVAL",
            WeaponSignature.ChainOfCustody => "CHAIN OF CUSTODY",
            WeaponSignature.CutTheCorner => "CUT THE CORNER",
            WeaponSignature.Warrant => "WARRANT",
            WeaponSignature.UnlimitedAccess => "UNLIMITED ACCESS",
            WeaponSignature.CompoundInterest => "COMPOUND INTEREST",
            WeaponSignature.Carryover => "CARRYOVER",
            _ => string.Empty,
        };

        internal static string Detail(WeaponSignature signature) => signature switch
        {
            WeaponSignature.Backdraft => "One airborne hip shot pushes you back per jump.",
            WeaponSignature.HeldOrder => "In ADS, hold a full charge. Release FIRE or ADS to shoot.",
            WeaponSignature.FloorManager => "ADS tilts the fan upright. Splitter adds branches.",
            WeaponSignature.RemoteApproval => "[G / R3] Detonate only your latest active grenade.",
            WeaponSignature.ChainOfCustody => "Jump to draw already linked foes toward each other.",
            WeaponSignature.CutTheCorner => "[G / R3] Aim the flying disk’s next bank once.",
            WeaponSignature.Warrant => "Time-stopping a foe also freezes its nearest in-flight shot.",
            WeaponSignature.UnlimitedAccess => "An unlimited magazine. No reload.",
            WeaponSignature.CompoundInterest => "Hold fire to build damage. Longer bursts take longer to cool.",
            WeaponSignature.Carryover => "Echo fires sooner. An echo kill sends one weaker shot to another visible foe.",
            _ => string.Empty,
        };
    }
}
