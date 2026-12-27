using System;
using UnityEngine;

namespace Overtime
{
    internal sealed class PlayerCombat : MonoBehaviour
    {
        [SerializeField] private CombatHealth _health;
        [SerializeField] private CombatWeapon _weapon;

        [SerializeField] private KnifeTuning _knifeTuning = new();

        private KnifeAttack _knife;
        private PlayerUpgradeEffects _effects;

        private RunUpgradeState _build;
        private int _shield, _knifeShield;
        private float _rechargeDelay, _rechargeFraction;
        private bool _reviveShield, _acceleratedAfterRevive;
        private const float RechargeShieldDelaySeconds = 10f;
        private const float RechargeShieldPointsPerSecond = 1.5f;
        private int RegularShieldCap => Mathf.RoundToInt(_build?.Bonus(UpgradeId.RechargeShield) ?? 0f);
        private int KnifeShieldCap => Mathf.RoundToInt(_build?.Bonus(UpgradeId.KnifeShield) ?? 0f);
        internal int ShieldCurrent => _shield + _knifeShield;
        internal int ShieldMaximum => Mathf.Max(RegularShieldCap, _reviveShield && _shield>0 ? 60 : 0) + KnifeShieldCap;
        internal bool ShieldRegenerates => RegularShieldCap > 0;
        internal bool ShieldRechargePending => ShieldRegenerates && _shield < RegularShieldCap && _rechargeDelay > 0f;
        internal int LastShieldDamage { get; private set; }
        internal event Action<int> ShieldDamaged;
        internal CombatHealth Health => _health;
        internal CombatWeapon Weapon => _weapon;
        internal KnifeAttack Knife => _knife ??= new KnifeAttack(_knifeTuning);
        internal bool Alive => _health.Alive;
        internal bool GameOver { get; private set; }

        internal void BindUpgrades(RunUpgradeState build, PlayerUpgradeEffects effects)
        {
            _build = build;
            _health.SetMaximumBonus(Mathf.RoundToInt(build.Bonus(UpgradeId.HealthCapacity)));
            _shield=RegularShieldCap;
            _knifeShield=0;
            _reviveShield=_acceleratedAfterRevive=false;
            _effects = effects;
            _weapon.BindUpgrades(build, effects);
        }

        internal void ApplyPerk(UpgradeId id)
        {
            if (_build == null) return;
            if (id == UpgradeId.HealthCapacity)
            {
                var oldMax = _health.Maximum;
                _health.SetMaximumBonus(Mathf.RoundToInt(_build.Bonus(id)));
                if (_health.Alive) _health.RestorePrecise(_health.PreciseCurrent + _health.Maximum - oldMax);
            }
            else if (id == UpgradeId.RechargeShield)
            {
                var def = _build.Definition(id);
                var added = RegularShieldCap - Mathf.RoundToInt(def.ValueAt(_build.Level(id)-1));
                _shield = Mathf.Max(_shield, Mathf.Min(RegularShieldCap, _shield + added));
            }
        }

        internal bool GrantKnifeKillShield(int rewardId)
        {
            if (!Alive || GameOver || _build?.ClaimKnifeShield(rewardId) != true) return false;
            var old = _knifeShield;
            var gain = Mathf.RoundToInt(_build.Definition(UpgradeId.KnifeShield).Magnitude);
            _knifeShield = Mathf.Min(KnifeShieldCap, _knifeShield + gain);
            return old != _knifeShield;
        }

        internal bool TakeDamage(int amount)
        {
            LastShieldDamage = 0;
            if (GameOver || !Alive || amount <= 0) return false;
            var incoming = Mathf.Max(0, Mathf.RoundToInt(amount * (_effects?.IncomingDamageMultiplier ?? 1f)));
            if (incoming == 0) return false;
            _rechargeDelay = RechargeShieldDelaySeconds - (_acceleratedAfterRevive ? 1f : 0f);
            _rechargeFraction = 0f;
            LastShieldDamage = Mathf.Min(incoming, ShieldCurrent);
            if (LastShieldDamage > 0)
            {
                var knifeSpent = Mathf.Min(LastShieldDamage, _knifeShield);
                _knifeShield -= knifeSpent;
                _shield -= LastShieldDamage - knifeSpent;
                if (_shield <= RegularShieldCap) _reviveShield = false;
                ShieldDamaged?.Invoke(LastShieldDamage);
            }
            var result = _health.ApplyDamage(incoming - LastShieldDamage);
            bool damaged = LastShieldDamage != 0 || result.Amount != 0;
            if (damaged) _weapon?.OnPlayerHit();
            return damaged;
        }

        internal void SimulateShield(float step)
        {
            var cap=RegularShieldCap;
            if (GameOver || !Alive || step<=0 || cap<=0 || _shield>=cap) return;
            var waited=Mathf.Min(_rechargeDelay, step);
            _rechargeDelay-=waited;
            _rechargeFraction+=(step-waited) * RechargeShieldPointsPerSecond;
            var points=Mathf.FloorToInt(_rechargeFraction);
            if(points==0) return;
            _rechargeFraction-=points;
            _shield=Mathf.Min(cap, _shield+points);
            if (_shield==cap) { _acceleratedAfterRevive=false; _rechargeFraction=0f; }
        }

        internal bool TryLastResort(bool energyPreventsRewind)
        {
            if (!energyPreventsRewind || GameOver || Alive || _build==null || !_build.TrySpendRevive()) return false;
            _health.Restore(Mathf.Max(1, Mathf.CeilToInt(.5f*_health.Maximum)));
            _shield = Mathf.Max(_shield,60);
            _reviveShield = _shield>RegularShieldCap;
            _acceleratedAfterRevive = _build.Powered(Circuit.ProtectedReturn);
            _rechargeDelay = RechargeShieldDelaySeconds - (_acceleratedAfterRevive ? 1f : 0f);
            _rechargeFraction=0f;
            return true;
        }

        internal void EndRecovery()
        {
            GameOver = true;
        }

        internal void ResetState()
        {
            GameOver = false;
            _shield=RegularShieldCap;
            _knifeShield=0;
            _rechargeDelay=_rechargeFraction=0f;
            _reviveShield=_acceleratedAfterRevive=false;
            _health.Restore(_health.Maximum);
            _weapon.ResetState();
            Knife.Restore(default);
        }

        internal Snapshot Capture()
        {
            return new Snapshot(_health.Current, _weapon.Capture(), _effects?.State ?? default, Knife.State, _shield, _rechargeDelay, _rechargeFraction, _reviveShield, _knifeShield);
        }

        internal void Restore(in Snapshot snapshot)
        {
            _health.Restore(snapshot.HitPoints);
            _shield=snapshot.Shield; _knifeShield=snapshot.KnifeShield;
            _rechargeDelay=snapshot.ShieldDelay; _rechargeFraction=snapshot.ShieldFraction;
            _reviveShield=snapshot.TemporaryShield;
            _weapon.Restore(snapshot.Weapon);
            _effects?.Restore(snapshot.Effects);
            Knife.Restore(snapshot.Knife);

        }

        internal readonly struct Snapshot
        {
            internal readonly int HitPoints, Shield, KnifeShield;
            internal readonly float ShieldDelay, ShieldFraction;
            internal readonly bool TemporaryShield;
            internal readonly CombatWeapon.Snapshot Weapon;

            internal readonly PlayerUpgradeEffects.Snapshot Effects;

            internal readonly KnifeAttack.Snapshot Knife;

            internal Snapshot(int hitPoints, CombatWeapon.Snapshot weapon, PlayerUpgradeEffects.Snapshot effects, KnifeAttack.Snapshot knife = default, int shield = 0, float shieldDelay = 0f, float shieldFraction = 0f, bool temporaryShield = false, int knifeShield = 0)
            {
                HitPoints = hitPoints; Shield=shield; KnifeShield=knifeShield;
                ShieldDelay=shieldDelay; ShieldFraction=shieldFraction; TemporaryShield=temporaryShield;
                Weapon = weapon;
                Effects = effects;
                Knife = knife;
            }
        }
    }
}
