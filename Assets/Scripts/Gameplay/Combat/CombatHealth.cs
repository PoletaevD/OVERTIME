using System;
using UnityEngine;

namespace Overtime
{
    internal sealed class CombatHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _maximum = 100;

        private int _maximumBonus;

        internal SecurityEnemy CommandRecipient { private get; set; }
        internal int BaseMaximum => Mathf.Max(1, _maximum + _maximumBonus);
        internal int Maximum => CommandRecipient != null && CommandRecipient.UnderCommand
            ? Mathf.RoundToInt(BaseMaximum * 1.5f) : BaseMaximum;
        internal void SetMaximumBonus(int bonus) => _maximumBonus = Mathf.Max(0, bonus);
        internal int Current => Mathf.CeilToInt(PreciseCurrent);
        // Store unbuffed HP so losing command preserves the health fraction even when actors rewind in different orders.
        internal float BaseCurrent { get; private set; }
        internal float PreciseCurrent => BaseCurrent * ((float)Maximum / BaseMaximum);
        internal bool Alive => BaseCurrent > 0f;
        internal event Action<DamageResult> Damaged;

        internal DamageResult ApplyDamage(int amount) => ApplyFractionalDamage(amount);

        internal DamageResult ApplyFractionalDamage(float amount)
        {
            if (!Alive || amount <= 0)
            {
                return default;
            }

            float scale = (float)Maximum / BaseMaximum;
            var remaining = BaseCurrent * scale;
            var applied = Mathf.Min(remaining, amount);
            BaseCurrent = (remaining - applied) / scale;
            var result = new DamageResult(applied, !Alive);
            Damaged?.Invoke(result);
            return result;
        }

        internal void Restore(int value)
        {
            RestorePrecise(value);
        }
        internal void RestorePrecise(float value) => RestoreBasePrecise(value * ((float)BaseMaximum / Maximum));
        internal void RestoreBasePrecise(float value) => BaseCurrent = Mathf.Clamp(value, 0f, BaseMaximum);
    }

    internal enum HitRegion { None, Body, Head }

    internal readonly struct DamageResult
    {
        internal readonly float PreciseAmount;
        internal int Amount => Mathf.CeilToInt(PreciseAmount);
        internal readonly bool Killed;
        internal readonly bool Absorbed;
        internal readonly HitRegion Region;

        internal DamageResult(float amount, bool killed, bool absorbed = false, HitRegion region = HitRegion.None)
        {
            PreciseAmount = amount;
            Killed = killed;
            Absorbed = absorbed;
            Region = region;
        }
    }
}
