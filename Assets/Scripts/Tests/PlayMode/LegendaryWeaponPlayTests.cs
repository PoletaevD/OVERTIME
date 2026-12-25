#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class LegendaryWeaponPlayTests
    {
        private TemporalProjectileEmitter _pool;
        private CombatWeapon _gun;
        private readonly Ray _empty = new Ray(new Vector3(0f, 160f, 0f), Vector3.forward);

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05A.1");
            yield return null;
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            player.enabled = false;
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            director.SetRewardSelection(false);
            _gun = player.Combat.Weapon;
            _pool = director.PlayerProjectiles;
        }

        [Test]
        public void HeldOrderNeverAutoshootsOrDuplicatesTheSimultaneousTwoReleaseEdges()
        {
            var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/ARC-03 Deadline.asset");
            Assert.That(def, Is.Not.Null);
            _gun.DebugEquipInstance(new WeaponInstance(-7111, def, WeaponRarity.Legendary));
            Assert.That(_gun.ActiveSignature, Is.EqualTo(WeaponSignature.HeldOrder));
            var ammo = _gun.Magazine;
            var shots = 0;
            _gun.ShotFired += () => shots++;
            for (var index = 0; index < 70; index++)
            {
                _gun.AdvanceAim(.10f, true, false);
                Step(true);
            }
            Assert.That(_gun.Magazine, Is.EqualTo(ammo));
            Assert.That(shots, Is.Zero);

            _gun.AdvanceAim(.10f, false, false);
            Step(false);
            for (var index = 0; index < 14; index++) Step(false);
            Assert.That(shots, Is.EqualTo(1));
            Assert.That(_gun.Magazine, Is.EqualTo(ammo - 1));
        }

        [Test]
        public void UnlimitedDirectiveFiresPastItsPhysicalCapacityWithoutAReloadOrOrbReceipt()
        {
            var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/ARC-00 Directive.asset");
            Assert.That(def, Is.Not.Null);
            Assert.That(def.Id, Is.EqualTo(WeaponId.Directive));
            _gun.DebugEquipInstance(new WeaponInstance(-7112, def, WeaponRarity.Legendary));
            Assert.That(_gun.HasUnlimitedMagazine, Is.True);
            var nominal = _gun.MagazineCapacity;
            var shots = 0;
            _gun.ShotFired += () => shots++;
            for (var index = 0; index < nominal + 9; index++)
            {
                _pool.ClearProjectiles();
                _gun.Simulate(.47d, true, false, true, _empty, Vector3.up, _pool, fireHeld: true);
            }
            Assert.That(shots, Is.GreaterThan(nominal));
            Assert.That(_gun.Magazine, Is.EqualTo(nominal));
            _gun.Simulate(1d, false, true, true, _empty, Vector3.up, _pool);
            Assert.That(_gun.IsReloading, Is.False);
            Assert.That(_gun.TryCollectOrbAmmo(2, true), Is.False);
        }

        [Test]
        public void FloorManagerRealAdsVolleyWithSplitterIsThreeThenNineAndNeverSplitsAgain()
        {
            var signature = new ProjectileBallistics(WeaponId.Micromanagement, 1, 0, 0f, 0f, 0f, 0f, 0f, 0f,
                splitDistance: 1.0f, signature: WeaponSignature.FloorManager, signatureInstanceId: -731, signatureAimed: true);
            Assert.That(_pool.TryLaunchVolley(_empty, Vector3.up, Vector3.zero, 100f, .8f, 30f, .024f, 15f,
                Physics.DefaultRaycastLayers, false, false, signature, 3, 4.7f, 0f, 0f), Is.True);
            Assert.That(_pool.ActiveCount, Is.EqualTo(3));
            Assert.That(_pool.TryReadFlight(1, out var first, out _, out _), Is.True);
            Assert.That(first.direction.x, Is.Zero.Within(.0001f));
            Assert.That(Mathf.Abs(first.direction.y), Is.GreaterThan(.05f));
            _pool.SimulateArc(.02f);
            Assert.That(_pool.ActiveCount, Is.EqualTo(9));
            for (var index = 0; index < 5; index++) _pool.SimulateArc(.02f);
            Assert.That(_pool.ActiveCount, Is.EqualTo(9));
        }

        private void Step(bool held) =>
            _gun.Simulate(.10d, false, false, true, _empty, Vector3.up, _pool, fireHeld: held);
    }
}
#endif
