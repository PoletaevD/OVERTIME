#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class BurstModulePlayTests
    {
        private CombatWeapon _gun;
        private TemporalProjectileEmitter _pool;
        private PlaygroundPlayer _player;
        private TemporalDirector _director;
        private readonly Ray _lane = new(new Vector3(180f, 130f, -192f), Vector3.forward);
        private const double Tick = TemporalTimeline.TickDuration;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05A.1");
            yield return null;
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _player.enabled = false;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _gun = _player.Combat.Weapon;
            _pool = _director.PlayerProjectiles;
            _pool.ClearProjectiles();
        }

        private static WeaponDefinition Definition(string name) =>
            AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/" + name + ".asset") ??
            AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Resources/ARC Armory/" + name + ".asset");

        private void Equip(string name, WeaponModTier tier, bool legendary = false)
        {
            var def = Definition(name);
            Assert.That(def, Is.Not.Null, name);
            Assert.That(new WeaponLootRoll().Compatible(def, WeaponModifier.BurstModule), Is.True);
            var item = new WeaponInstance(-90707, def, legendary ? WeaponRarity.Legendary : WeaponRarity.Rare,
                new WeaponAffix(WeaponModifier.BurstModule, .052f, tier),
                new WeaponAffix(WeaponModifier.RicochetChamber, .70f));
            _gun.DebugEquipInstance(item);
            Assert.That(_gun.Instance(_gun.ActiveSlot), Is.SameAs(item));
        }

        private void Step(bool fire = false, bool hold = false, bool reload = false, WeaponSlotInput select = WeaponSlotInput.None) =>
            _gun.Simulate(Tick, fire, reload, true, _lane, Vector3.up, _pool,
                selection: select, fireHeld: hold, presentation: _player.WeaponView);

        [TestCase("ARC-00 Directive", 1)]
        [TestCase("ARC-01 Compliance", 2)]
        [TestCase("ARC-02 Termination", 3)]
        [TestCase("ARC-03 Deadline", 1)]
        [TestCase("ARC-04 Micromanagement", 2)]
        [TestCase("ARC-06 Restructuring", 1)]
        [TestCase("ARC-07 Chain of Command", 3)]
        [TestCase("ARC-09 Severance", 2)]
        [TestCase("ARC-13 Overtime", 3)]
        [TestCase("Severance MkII", 1)]
        public void TapCommitsNativeVolleysAtCarbineCadenceWithCompoundingDamage(string name, int rank)
        {
            var tier = (WeaponModTier)(rank - 1);
            Equip(name, tier);
            var def = _gun.ActiveDefinition;
            var expected = Mathf.Min(rank + 2, _gun.Magazine);
            var mag = _gun.Magazine;
            var cadence = Definition("ARC-01 Compliance").Tuning.Interval;
            Assert.That(cadence, Is.EqualTo(.1d).Within(.00001));
            int tick = 0, priorTick = 0, shots = 0;
            float[] initial = null;
            _gun.ShotFired += () =>
            {
                if (shots > 0) Assert.That((tick - priorTick) * Tick, Is.EqualTo(cadence).Within(.00001), name);
                priorTick = tick;
                var count = def.Tuning.Pellets + (def.Id == WeaponId.Overtime ? 1 : 0);
                Assert.That(_pool.ActiveCount, Is.EqualTo((shots + 1) * count), "Don't split a native volley into burst installments.");
                initial ??= new float[count];
                for (int i = 0; i < count; i++)
                {
                    Assert.That(_pool.TryReadProjectile(shots * count + i, out _, out int banks, out float damage, out _), Is.True);
                    if (shots == 0)
                    {
                        var native = def.Id != WeaponId.Overtime ? 1f : i == 0 ? ArcProfile.EchoPrimary : ArcProfile.EchoSecondary;
                        Assert.That(damage, Is.EqualTo(_gun.DamageFor(_gun.ActiveSlot) * native).Within(.0001f));
                        initial[i] = damage;
                    }
                    Assert.That(damage, Is.EqualTo(initial[i] * Mathf.Pow(.7f, shots)).Within(.0001f));
                    Assert.That(banks, Is.GreaterThanOrEqualTo(1), "Each round keeps its compatible chamber mod.");
                }
                shots++;
            };
            for (; tick < 160; tick++)
                Step(fire: tick == 0, hold: shots == 0 && def.Type == WeaponType.Charged);
            Assert.That(shots, Is.EqualTo(expected), name);
            Assert.That(_gun.Magazine, Is.EqualTo(mag - shots));
        }

        [Test]
        public void ARealTapReleasesCompoundHeatWithoutDelayingTheAlreadyCommittedTail()
        {
            Equip("ARC-01 Compliance", WeaponModTier.I, legendary: true);
            _director.SetRewardSelection(false);
            int tick = 0, shots = 0;
            var mag = _gun.Magazine;
            _gun.ShotFired += () =>
            {
                Assert.That(tick, Is.EqualTo(shots * 12));
                shots++;
            };
            for (; tick < 45; tick++)
                _director.Advance(Tick, new TemporalInput(default, default, false, false, tick == 0,
                    default(TemporalSelection), fireHeld: tick == 0));
            Assert.That(shots, Is.EqualTo(3));
            Assert.That(_gun.Magazine, Is.EqualTo(mag - 3));
        }

        [Test]
        public void HeldOrderChargesOnceAndReleasesExactlyOneBurst()
        {
            Equip("ARC-03 Deadline", WeaponModTier.I, legendary: true);
            for (int i = 0; i < 100; i++)
            {
                _gun.AdvanceAim((float)Tick, true, false);
                Step(hold: true);
            }
            Assert.That(_pool.ActiveCount, Is.Zero);
            Step(); // Release the signature's charge.
            Assert.That(_pool.ActiveCount, Is.EqualTo(1));
            for (int i = 1; i <= 50; i++)
            {
                Step();
                Assert.That(_pool.ActiveCount, Is.EqualTo(1 + Mathf.Min(2, i / 12)));
            }
        }

        [Test]
        public void RewindingAnAcceptedPrefixReplaysOnlyTheRemainingRounds()
        {
            Equip("ARC-00 Directive", WeaponModTier.I);
            Step(fire: true);
            var snapshot = _gun.Capture();
            _pool.Capture(2);
            var magazine = _gun.Magazine;
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass > 0) { _gun.Restore(snapshot); _pool.Restore(2); }
                for (int i = 0; i < 36; i++) Step();
                Assert.That(_pool.ActiveCount, Is.EqualTo(3));
                Assert.That(_gun.Magazine, Is.EqualTo(magazine - 2));
                Assert.That(_pool.TryReadProjectile(0, out _, out _, out var first, out _), Is.True);
                Assert.That(_pool.TryReadProjectile(2, out _, out _, out var last, out _), Is.True);
                Assert.That(last, Is.EqualTo(first * .49f).Within(.0001f));
            }
        }

        [Test]
        public void BackpressureDoesNotChargeAmmoOrAdvanceDamageIndexForRejectedRounds()
        {
            Equip("ARC-00 Directive", WeaponModTier.I);
            Step(fire: true);
            int afterFirst = _gun.Magazine;
            for (int i = 1; i < _pool.PoolCapacity; i++)
                Assert.That(_pool.TryLaunch(_lane.origin, Vector3.up, 1f, 5f, .02f, 1, false), Is.True);
            for (int i = 0; i < 32; i++) Step();
            Assert.That(_gun.Magazine, Is.EqualTo(afterFirst));
            Assert.That(_gun.State(_gun.ActiveSlot).BurstLeft, Is.EqualTo(2));
            _pool.ClearProjectiles();
            Step();
            Assert.That(_pool.TryReadProjectile(0, out _, out _, out float damage, out _), Is.True);
            Assert.That(damage, Is.EqualTo(.7f * _gun.DamageFor(_gun.ActiveSlot)).Within(.0001f));
            for (int i = 0; i < 11; i++) Step();
            Assert.That(_pool.ActiveCount, Is.EqualTo(1), "No catch-up volley after waiting.");
            Step();
            Assert.That(_pool.ActiveCount, Is.EqualTo(2));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CancelBeforeSecondShotDoesNotSpendTheTail(bool reload)
        {
            Equip("ARC-00 Directive", WeaponModTier.I);
            var slot = _gun.ActiveSlot;
            Step(fire: true);
            var mag = _gun.Magazine;
            Step(reload: reload, select: reload ? WeaponSlotInput.None :
                slot == 1 ? WeaponSlotInput.Primary : WeaponSlotInput.Secondary);
            for (int i = 0; i < 35; i++) Step();
            Assert.That(_gun.State(slot).BurstLeft, Is.Zero);
            Assert.That(_gun.State(slot).Magazine, Is.EqualTo(mag));
            Assert.That(_pool.ActiveCount, Is.EqualTo(1));
        }
    }
}
#endif
