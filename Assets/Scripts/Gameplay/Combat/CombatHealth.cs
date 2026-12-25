using System;
using UnityEngine;

namespace Overtime
{
    internal sealed class CombatHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _maximum = 100;

        private int _maximumBonus;

        internal int Maximum => Mathf.Max(1, _maximum + _maximumBonus);
        internal void SetMaximumBonus(int bonus) => _maximumBonus = Mathf.Max(0, bonus);
        internal int Current => Mathf.CeilToInt(PreciseCurrent);
        internal float PreciseCurrent { get; private set; }
        internal bool Alive => PreciseCurrent > 0f;
        internal event Action<DamageResult> Damaged;

        internal DamageResult ApplyDamage(int amount) => ApplyFractionalDamage(amount);

        internal DamageResult ApplyFractionalDamage(float amount)
        {
            if (!Alive || amount <= 0)
            {
                return default;
            }

            var applied = Mathf.Min(PreciseCurrent, amount);
            PreciseCurrent -= applied;
            var result = new DamageResult(applied, !Alive);
            Damaged?.Invoke(result);
            return result;
        }

        internal void Restore(int value)
        {
            RestorePrecise(value);
        }
        internal void RestorePrecise(float value) => PreciseCurrent = Mathf.Clamp(value, 0f, Maximum);
    }

    internal enum HitRegion { None, Body, Head, Arm, Leg }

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
