using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
namespace Overtime.Tests
{
    public sealed class PerkResourcesV2Tests
    {
        private RunUpgradeCatalog _catalog;
        private RunUpgradeState _build;
        private GameObject _host;
        private PlayerCombat _combat;
        private CombatHealth _hp;
        private CombatWeapon _weapon;
        private ChronoEnergy _energy;
        [SetUp] public void Setup()
        {
            _catalog=AssetDatabase.LoadAssetAtPath<RunUpgradeCatalog>("Assets/Settings/Run Upgrades.asset");
            _build=new RunUpgradeState(_catalog);
            _host=new GameObject("Perk resources regression");
            _hp=_host.AddComponent<CombatHealth>(); _weapon=_host.AddComponent<CombatWeapon>();
            _combat=_host.AddComponent<PlayerCombat>();
            var so=new SerializedObject(_combat);
            so.FindProperty("_health").objectReferenceValue=_hp;
            so.FindProperty("_weapon").objectReferenceValue=_weapon;
            so.ApplyModifiedPropertiesWithoutUndo();
            _combat.BindUpgrades(_build,null); _combat.ResetState();
            _energy=_host.AddComponent<ChronoEnergy>(); _energy.BindUpgrades(_build); _energy.ResetRun();
        }
        [TearDown] public void Cleanup() => Object.DestroyImmediate(_host);
        private void Grant(UpgradeId id)
        {
            Assert.That(_build.Acquire(_catalog.Lookup(id)),Is.True,id.ToString());
            _combat.ApplyPerk(id);
        }

        [Test] public void ShieldAbsorbsBeforeHp_OnlyOverflowReachesHealth_RechargesAfterDelay()
        {
            Grant(UpgradeId.RechargeShield);
            Assert.That(_combat.ShieldCurrent, Is.EqualTo(10));
            int shieldDamage = 0;
            _combat.ShieldDamaged += amount => shieldDamage += amount;
            Assert.That(_combat.TakeDamage(7), Is.True);
            Assert.That(_hp.Current, Is.EqualTo(100));
            Assert.That(_combat.TakeDamage(8), Is.True);
            Assert.That(shieldDamage, Is.EqualTo(10));
            Assert.That(_hp.Current, Is.EqualTo(95));
            Assert.That(_combat.ShieldCurrent, Is.Zero);

            _combat.SimulateShield(9.9f);
            Assert.That(_combat.ShieldRechargePending, Is.True);
            Assert.That(_combat.ShieldCurrent, Is.Zero);
            _combat.SimulateShield(2.11f);
            Assert.That(_combat.ShieldRechargePending, Is.False);
            Assert.That(_combat.ShieldCurrent, Is.EqualTo(3));
            Assert.That(_combat.Capture().ShieldFraction, Is.EqualTo(.015f).Within(.0001f));

            _combat.TakeDamage(2);
            Grant(UpgradeId.RechargeShield);
            Assert.That(_combat.ShieldCurrent, Is.EqualTo(6), "Rank-up grants only the capacity increment.");
            Assert.That(_combat.ShieldMaximum, Is.EqualTo(15));
            Grant(UpgradeId.RechargeShield);
            Assert.That(_combat.ShieldCurrent, Is.EqualTo(16));
            Assert.That(_combat.ShieldMaximum, Is.EqualTo(25));
            _combat.SimulateShield(60f);
            Assert.That(_combat.ShieldCurrent, Is.EqualTo(25));
        }
        [Test] public void OneResurrectionOnly_HalfMaximumHP_TransientShieldDoesNotRegenerateOrReturnOnRewind()
        {
            Grant(UpgradeId.LastResort); Grant(UpgradeId.HealthCapacity); Grant(UpgradeId.HealthCapacity);
            Assert.That(_hp.Maximum,Is.EqualTo(150));_combat.TakeDamage(1000);
            var dead=_combat.Capture();
            Assert.That(_combat.TryLastResort(false),Is.False);
            Assert.That(_combat.TryLastResort(true),Is.True);
            Assert.That(_hp.Current,Is.EqualTo(75));Assert.That(_combat.ShieldCurrent,Is.EqualTo(60));
            Assert.That(_combat.ShieldRegenerates,Is.False);
            _combat.TakeDamage(56); _combat.SimulateShield(30f);
            Assert.That(_combat.ShieldCurrent,Is.EqualTo(4));
            _combat.Restore(dead);Assert.That(_combat.TryLastResort(true),Is.False);
            Assert.That(_build.LastResortAvailable,Is.False);
        }
        [Test] public void ProtectedReturn_HasOneShieldAndExpiresAfterFirstRegularRefill()
        {
            Grant(UpgradeId.RechargeShield);Grant(UpgradeId.LastResort); _combat.TakeDamage(1000);
            Assert.That(_combat.TryLastResort(true),Is.True);Assert.That(_combat.ShieldCurrent,Is.EqualTo(60));
            _combat.TakeDamage(60);
            _combat.SimulateShield(9.75f);
            Assert.That(_combat.ShieldCurrent, Is.EqualTo(1));
            _combat.SimulateShield(7f);
            Assert.That(_combat.ShieldCurrent, Is.EqualTo(10));
            _combat.TakeDamage(5);
            _combat.SimulateShield(9.75f);
            Assert.That(_combat.ShieldCurrent, Is.EqualTo(5), "The first refill spends the cooldown reduction.");
        }
        [Test] public void AllFourCostsFollowExactRanksAndPurchasingCapacityDoesNotAllowInfiniteEnergy()
        {
            var modes=new[]{TemporalMode.Reset,TemporalMode.Override,TemporalMode.Recall,TemporalMode.BulletTime};
            var baseline=modes.Select(m=>_energy.Cost(m)).ToArray();
            Assert.That(baseline,Is.EqualTo(new[]{18f,20f,26f,32f}));
            foreach(var factor in new[]{.8f,.7f,.5f})
            {
                Grant(UpgradeId.EnergyEfficiency);
                for(int i=0;i<modes.Length;i++)Assert.That(_energy.Cost(modes[i]),Is.EqualTo(baseline[i]*factor).Within(.0001f));
            }
            for(int i=1;i<=3;i++)
            {Grant(UpgradeId.EnergyCapacity); Assert.That(_energy.Maximum,Is.EqualTo(100+25*i));}
            _energy.AddEnergy(10000);Assert.That(_energy.Current,Is.EqualTo(175));
        }
        [Test] public void RelativeDropsAndFractionalCoinValueAreNotMistakenForProbabilityPointsOrRewindableAwards()
        {
            Assert.That(EncounterLoot.CoinDropChance(.6f),Is.EqualTo(.4f).Within(.0001f));
            Assert.That(EncounterLoot.ResolveSupply(false,.06,0,.75f,0f,out var orb),Is.True);
            Assert.That(orb,Is.True);
            Assert.That(EncounterLoot.ResolveSupply(false,.061,0,.75f,0f,out _),Is.False);
            Assert.That(EncounterLoot.ResolveSupply(false,.20,.99,0f,.75f,out var kit),Is.True);Assert.That(kit,Is.False);
            Grant(UpgradeId.CoinValue);
            for(int i=0;i<10;i++)
            {
                Assert.That(_build.CreditCoinOnce(i,1),Is.True);
                Assert.That(_build.CreditCoinOnce(i,1),Is.False);
            }
            Assert.That(_build.Coins,Is.EqualTo(13));
        }
        [Test] public void LinksUseRunBoundaries_NotTargetCountsOrReplay()
        {
            Grant(UpgradeId.CoinChance); Grant(UpgradeId.CoinValue);
            Assert.That(_build.CreditCoinOnce(4L<<32,1,out var heal),Is.True); Assert.That(heal,Is.True);
            Assert.That(_build.CreditCoinOnce((4L<<32)+1,1,out heal),Is.True); Assert.That(heal,Is.False);
            Assert.That(_build.CreditCoinOnce(4L<<32,1,out heal),Is.False); Assert.That(heal,Is.False);
            Assert.That(_build.CreditCoinOnce(5L<<32,1,out heal),Is.True); Assert.That(heal,Is.True);
            var baseline=_energy.Cost(TemporalMode.BulletTime);
            Grant(UpgradeId.EnergyCapacity); Grant(UpgradeId.EnergyEfficiency);
            Assert.That(_energy.Cost(TemporalMode.BulletTime),Is.EqualTo(baseline*.8f).Within(.0001f));
            _energy.Spend(_energy.Current-25f);
            Assert.That(_energy.Cost(TemporalMode.BulletTime),Is.EqualTo(baseline*.8f*.9f).Within(.0001f));
            Assert.That(_energy.Cost(TemporalMode.Reset),Is.EqualTo(18f*.8f).Within(.0001f));
            Grant(UpgradeId.GravityDamage);
            Assert.That(_build.BlastRadius(UpgradeId.LandingBlast,2.2f),Is.EqualTo(2.2f));
            Grant(UpgradeId.LandingBlast);
            Assert.That(_build.BlastRadius(UpgradeId.LandingBlast,2.2f),Is.EqualTo(2.64f).Within(.0001f));
            Assert.That(_build.BlastRadius(UpgradeId.RewindBlast,2.2f),Is.EqualTo(2.2f));
        }
    }
}
