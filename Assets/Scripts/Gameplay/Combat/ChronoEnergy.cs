using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal sealed class ChronoEnergy : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float _maximum = 100f;
        [SerializeField, Min(0.01f)] private float _resetCost = 18f;
        [SerializeField, Min(0.01f)] private float _overrideCost = 20f;
        [SerializeField, Min(0.01f)] private float _recallCost = 26f;
        [SerializeField, Min(0.01f)] private float _bulletTimeCost = 16f;
        [SerializeField, Min(0f)] private float _targetReward = 20f;

        // Multiplying the configured base covers existing serialized scenes without migrating assets.
        private const float PaidBulletTimeCostScale = 2f;

        private readonly HashSet<int> _paidTargets = new(8);
        private double _current;
        private RunUpgradeState _upgrades;

        internal float Current => (float)_current;
        internal float Maximum => _maximum + (_upgrades?.Bonus(UpgradeId.EnergyCapacity) ?? 0f);
        internal bool Empty => _current <= 0d;

        internal void BindUpgrades(RunUpgradeState upgrades)
        {
            _upgrades = upgrades;
        }

        internal void AddEnergy(float amount)
        {
            _current = Math.Min(Maximum, _current + amount);
        }

        internal void ResetRun()
        {
            _paidTargets.Clear();
            Recharge();
        }

        internal void Recharge()
        {
            _current = Maximum;
        }

        internal bool Reward(int id, float? amount = null, float bonus = 0f)
        {
            return CreditOnce(id, (amount ?? _targetReward) + bonus);
        }

        // Hazard transfers share the non-rewound ledger, not the takedown bonus.
        internal bool CreditOnce(int id, float amount)
        {
            if (id > 0 && _paidTargets.Add(id))
            {
                AddEnergy(amount);
                return true;
            }

            return false;
        }

        internal double Affordable(double cost)
        {
            return cost > 0f ? _current / cost : double.PositiveInfinity;
        }

        internal void Spend(double amount)
        {
            _current = Math.Max(0d, _current - amount);
            if (_current < 0.0000001d)
            {
                _current = 0d;
            }
        }

        internal double TimeUntilPriceChange(TemporalMode mode,double costPerSecond)
        {
            if(mode!=TemporalMode.BulletTime || costPerSecond<=0d || _upgrades?.Powered(Circuit.FlexibleHours)!=true || _current<=25.000001d)
                return double.PositiveInfinity;
            return (_current-25d)/costPerSecond;
        }
        internal float Cost(TemporalMode mode)
        {
            var raw = mode switch
            {
                TemporalMode.Reset => _resetCost,
                TemporalMode.Override => _overrideCost,
                TemporalMode.Recall => _recallCost,
                TemporalMode.BulletTime => _bulletTimeCost * PaidBulletTimeCostScale,
                _ => 0f
            };
            var normal=raw * (1f - (_upgrades?.Bonus(UpgradeId.EnergyEfficiency) ?? 0f));
            return mode==TemporalMode.BulletTime && _current<=25.000001d && _upgrades?.Powered(Circuit.FlexibleHours)==true ? normal*.9f : normal;
        }
    }
}
