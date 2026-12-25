using System.Collections.Generic;
namespace Overtime
{
    // One instance per run; deliberately not part of player/world rewind snapshots.
    internal sealed class RunUpgradeState
    {
        private readonly int[] _levels = new int[(int)UpgradeId.Count];
        private readonly float[] _bonuses = new float[(int)UpgradeId.Count];
        private readonly RunUpgradeDefinition[] _owned = new RunUpgradeDefinition[(int)UpgradeId.Count];
        private readonly HashSet<long> _paidCoins = new();
        private readonly HashSet<int> _roomsWithCollectedCoin = new();
        private readonly HashSet<int> _knifeShieldClaims = new();

        // The spendable shield is in the player snapshot, but the kill receipt is not:
        // Override cannot repeatedly farm shield by restoring the same enemy.
        internal bool ClaimKnifeShield(int rewardId) =>
            rewardId > 0 && Level(UpgradeId.KnifeShield) > 0 && _knifeShieldClaims.Add(rewardId);
        private readonly RunUpgradeCatalog _catalog;
        private int _categories, _coinTenths;
        private int _reviveCharges;
        private readonly HashSet<long> _boughtOffers = new();
        private bool _settlingPurchase;
        private readonly List<ProtocolLink> _bonusPerks = new();
        private readonly HashSet<Circuit> _awardedBonuses = new();
        internal IReadOnlyList<ProtocolLink> BonusPerks => _bonusPerks;
        internal event System.Action<ProtocolLink> BonusPerkGranted;
        internal RunUpgradeState(RunUpgradeCatalog catalog = null) { _catalog=catalog; }
        internal static bool Offered(UpgradeId id) => (int)id >= (int)UpgradeId.Ricochet && (int)id < (int)UpgradeId.Count;
        internal int Revision { get; private set; }
        internal event System.Action<int> CoinCollected;
        internal int Coins => _coinTenths / 10;
        internal int ReviveCharges => _reviveCharges;
        internal bool LastResortAvailable => _reviveCharges>0;
        internal bool CanReceivePurchasedRevive => _reviveCharges<2;
        internal bool TrySpendRevive()
        {
            if (_reviveCharges<=0) return false;
            _reviveCharges--; Revision++; return true;
        }
        internal bool TryAddPurchasedRevive()
        {
            if (!CanReceivePurchasedRevive) return false;
            _reviveCharges++; Revision++; return true;
        }
        internal bool CanAfford(int price) => price>0 && price<=Coins;
        // A callback makes exactly one synchronous transfer, or returns false without effects.
        // Debit before delivery; a re-entrant view callback cannot buy the same or a second SKU.
        internal bool TryPurchase(long transactionId,int price,System.Func<bool> deliver)
        {
            if (_settlingPurchase || deliver==null || !CanAfford(price) || !_boughtOffers.Add(transactionId)) return false;
            _settlingPurchase=true;
            _coinTenths-=price*10;
            bool delivered=false;
            try
            {
                delivered=deliver();
                return delivered;
            }
            finally
            {
                _settlingPurchase=false;
                if (!delivered) { _coinTenths+=price*10; _boughtOffers.Remove(transactionId); }
                else Revision++;
            }
        }
        internal float BlastRadius(UpgradeId id,float baseRadius) =>
            id==UpgradeId.LandingBlast && Powered(Circuit.OffsiteAudit) ? baseRadius*1.2f : baseRadius;
        internal bool CreditCoinOnce(long key,int baseAmount) => CreditCoinOnce(key,baseAmount,out _);
        internal bool CreditCoinOnce(long key, int baseAmount,out bool firstCoinHeals)
        {
            firstCoinHeals=false;
            if (baseAmount <= 0 || !_paidCoins.Add(key)) return false;
            firstCoinHeals=_roomsWithCollectedCoin.Add((int)(key >> 32)) && Powered(Circuit.Cashflow);
            int before=Coins;
            _coinTenths += UnityEngine.Mathf.RoundToInt(baseAmount * 10f * (1f + Bonus(UpgradeId.CoinValue)));
            Revision++;
            int granted=Coins-before;
            // Presentation never sees rejected/replayed keys, debits or refunds.
            if(granted>0)
            {
                try { CoinCollected?.Invoke(granted); }
                catch(System.Exception error) { UnityEngine.Debug.LogException(error); }
            }
            return true;
        }
        internal int Level(UpgradeId id) => Offered(id) ? _levels[(int)id] : 0;
        internal float Bonus(UpgradeId id) => Offered(id) ? _bonuses[(int)id] : 0f;
        internal RunUpgradeDefinition Definition(UpgradeId id) => Offered(id) ? _owned[(int)id] : null;
        internal RunUpgradeDefinition CatalogDefinition(UpgradeId id) => Offered(id) ? _catalog?.Lookup(id) ?? Definition(id) : null;
        internal bool HasCategory(UpgradeCategory category) => (_categories & (1 << (int)category)) != 0;
        internal bool LinkActive(ProtocolLink link) => link != null && _awardedBonuses.Contains(link.Circuit);
        internal bool WouldComplete(UpgradeId candidate, ProtocolLink link) => link != null && !LinkActive(link) && Level(candidate)==0 &&
            (candidate==link.A && Level(link.B)>0 || candidate==link.B && Level(link.A)>0);
        internal bool Powered(Circuit circuit) => _awardedBonuses.Contains(circuit);
        internal bool Connects(UpgradeId id)
        {
            foreach(var link in ProtocolCircuits.Links) if(WouldComplete(id, link)) return true;
            return false;
        }
        internal bool CanAcquire(RunUpgradeDefinition definition)
        {
            if (definition==null || !Offered(definition.Id)) return false;
            if(_catalog!=null && _catalog.Lookup(definition.Id)!=definition) return false;
            return _levels[(int)definition.Id]<definition.MaxLevel &&
                (definition.Id!=UpgradeId.LastResort || CanReceivePurchasedRevive);
        }
        internal bool Acquire(RunUpgradeDefinition definition)
        {
            if (!CanAcquire(definition)) return false;
            var slot = (int)definition.Id;
            if (definition.Id==UpgradeId.LastResort) _reviveCharges++;
            _owned[slot] = definition;
            _bonuses[slot] = definition.ValueAt(++_levels[slot]);
            _categories |= 1 << (int)definition.Category;
            Revision++;
            if (_levels[slot]==1)
                foreach(var bonus in ProtocolCircuits.Links)
                {
                    if ((bonus.A!=definition.Id && bonus.B!=definition.Id) || Level(bonus.A)==0 || Level(bonus.B)==0 ||
                        !_awardedBonuses.Add(bonus.Circuit)) continue;
                    _bonusPerks.Add(bonus); // commit first, notify after, exactly once per run
                    if (BonusPerkGranted != null)
                        foreach(System.Action<ProtocolLink> listener in BonusPerkGranted.GetInvocationList())
                            try { listener(bonus); } catch(System.Exception e) { UnityEngine.Debug.LogException(e); }
                }
            return true;
        }
    }
}
