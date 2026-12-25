#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class LegendaryAcceptedFirePlayTests
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private CombatWeapon _gun;
        private TemporalProjectileEmitter _pool;
        private GameObject _landing, _ledge;
        private static readonly double Tick = TemporalTimeline.TickDuration;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05A.1");
            yield return null;
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _player.enabled = false;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _director.SetRewardSelection(false);
            _gun = _player.Combat.Weapon;
            _pool = _director.PlayerProjectiles;
            // The authored QA fixture uses explicit instances regardless of the natural loot gate.
            _landing = Platform("Shot QA landing", new Vector3(0, 129f, 0), new Vector3(26, .2f, 26));
        }

        [TearDown]
        public void Close()
        {
            if (_ledge != null) Object.DestroyImmediate(_ledge);
            if (_landing != null) Object.DestroyImmediate(_landing);
        }

        [UnityTest]
        public IEnumerator BackdraftHipShotPushesOnceDuringARealJumpAndNextShotStillFires()
        {
            Equip("ARC-02 Termination", WeaponSignature.Backdraft);
            // Real colliders: jump near the rear edge so the first push takes us off
            // the ledge. The longer fall is needed to cycle the authored pump gun.
            _ledge = Platform("Shot QA ledge", new Vector3(0, 139f, 1.94f), new Vector3(9, .2f, 4));
            Place(new Vector3(0, 140f, .24f));
            Step(jump: true);
            Assert.That(_player.Motor.JumpInFlight && !_player.Motor.Grounded, Is.True);
            Assert.That(_player.Motor.Velocity.y, Is.Positive);
            int count = 0;
            Vector3 firstVelocity = default, secondVelocity = default;
            bool secondInFlight = false;
            _gun.ShotFired += () =>
            {
                if (++count == 1) firstVelocity = _player.Motor.Velocity;
                if (count == 2)
                {
                    secondVelocity = _player.Motor.Velocity;
                    secondInFlight = _player.Motor.JumpInFlight && !_player.Motor.Grounded;
                }
            };
            var magazine = _gun.Magazine;
            Step(fire: true);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(firstVelocity.z, Is.InRange(-3.28f, -3.2f));
            Assert.That(firstVelocity.y, Is.Positive, "Backdraft preserves the vertical component of the real jump.");
            for (int i = 0; i < 145 && count < 2; i++)
            {
                Assert.That(_player.Motor.JumpInFlight && !_player.Motor.Grounded, Is.True, "Still on the same jump.");
                // Run the real LateUpdate pump pose as well as the simulation clock.
                // Holding the last rendered pose while ticking multiple frames is not
                // a legal second shot in the shipped handling path.
                bool ready = !_gun.IsCycling && _gun.State(_gun.ActiveSlot).Cooldown <= Tick &&
                    !_player.WeaponView.IsActionCyclePosePending(WeaponId.Termination);
                Step(fire: ready);
                if (i % 3 == 0 || ready) yield return null;
            }

            Assert.That(count, Is.EqualTo(2), "The second legal shot must really commit.");
            Assert.That(secondInFlight, Is.True);
            Assert.That(secondVelocity.z, Is.EqualTo(firstVelocity.z).Within(.12f), "No second planar impulse.");
            Assert.That(_gun.Magazine, Is.EqualTo(magazine - 2));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GroundedHipAndAirborneAdsCommitButNeverApplyBackdraft(bool ads)
        {
            Equip("ARC-02 Termination", WeaponSignature.Backdraft);
            Place(new Vector3(0, 130f, 0f));
            if (ads)
            {
                for (int i = 0; i < 48; i++) Step(aim: true);
                Assert.That(_gun.Aiming && _gun.AimBlend > .18f, Is.True);
                Step(jump: true, aim: true);
                Assert.That(_player.Motor.JumpInFlight && !_player.Motor.Grounded, Is.True);
            }
            else Assert.That(_player.Motor.Grounded && !_gun.Aiming, Is.True);

            var magazine = _gun.Magazine;
            var count = 0;
            _gun.ShotFired += () => count++;
            Step(fire: true, aim: ads);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(_gun.Magazine, Is.EqualTo(magazine - 1));
            Assert.That(Vector3.ProjectOnPlane(_player.Motor.Velocity, _player.Motor.Up).magnitude, Is.LessThan(.05f));
        }

        [Test]
        public void CompoundRequiresAcceptedRoundsAndBuildsRealDamageThenLongerCooldown()
        {
            Equip("ARC-01 Compliance", WeaponSignature.CompoundInterest);
            Place(new Vector3(0, 130f, 0f));
            var damages = ObserveDamage();

            // Occupy the actual pool away from the shooting lane. The held input
            // reaches CombatWeapon, but a full emitter cannot accept a round.
            var away = new Vector3(0f, 300f, 0f);
            for (int i = 0; i < _pool.PoolCapacity; i++)
            {
                Assert.That(_pool.TryLaunch(away, Vector3.up, 1f, 5f, .02f, 1, false), Is.True);
            }
            Assert.That(_pool.ActiveCount, Is.EqualTo(_pool.PoolCapacity));
            var magazine = _gun.Magazine;
            for (int i = 0; i < 90; i++) Step(hold: true);
            Assert.That(_pool.ActiveCount, Is.EqualTo(_pool.PoolCapacity));
            Assert.That(damages, Is.Empty);
            Assert.That(_gun.Magazine, Is.EqualTo(magazine));
            Assert.That(_gun.State(_gun.ActiveSlot).CompoundHeldSeconds, Is.GreaterThan(.5d));
            Assert.That(_gun.State(_gun.ActiveSlot).CompoundAcceptedSeconds, Is.Zero);

            _pool.ClearProjectiles();
            Until(() => damages.Count >= 1, 16, hold: true);
            Assert.That(damages[0], Is.EqualTo(_gun.EffectiveDamage).Within(.5f), "Held time alone must not power the first round.");
            Step();
            var shortCooldown = _gun.State(_gun.ActiveSlot).Cooldown;
            Assert.That(shortCooldown, Is.Positive);
            Assert.That(_gun.State(_gun.ActiveSlot).CompoundAcceptedSeconds, Is.Zero);

            for (int i = 0; i < 120 && _gun.State(_gun.ActiveSlot).Cooldown > Tick; i++) Step();
            int start = damages.Count;
            Until(() => damages.Count >= start + 23, 410, hold: true);
            Assert.That(damages[start], Is.EqualTo(damages[0]).Within(.001f));
            Assert.That(damages[start + 22], Is.GreaterThan(damages[start] * 1.35f));
            Assert.That(damages[start + 22], Is.LessThanOrEqualTo(damages[start] * 1.46f));
            Assert.That(_gun.State(_gun.ActiveSlot).CompoundAcceptedSeconds, Is.GreaterThan(1.9d));
            Step();
            var released = _gun.State(_gun.ActiveSlot);
            Assert.That(released.Cooldown, Is.GreaterThan(shortCooldown + .13d));
            Assert.That(released.Cooldown, Is.LessThanOrEqualTo(.94d));
            Assert.That(released.CompoundAcceptedSeconds, Is.Zero);
            Assert.That(released.CompoundHeldSeconds, Is.Zero);
            int postRelease = damages.Count;
            for (int i = 0; i < 12; i++) Step(hold: true);
            Assert.That(damages, Has.Count.EqualTo(postRelease), "A fresh held input cannot sidestep the release cooldown.");
        }

        [Test]
        public void CompoundCannotCarryHeatAcrossAnActualWeaponSwitch()
        {
            var legendary = Equip("ARC-01 Compliance", WeaponSignature.CompoundInterest);
            Place(new Vector3(0, 130f, 0f));
            Assert.That(_gun.HasSecondary, Is.True);
            var shotDamage = ObserveDamage();
            int owned = _gun.ActiveSlot, other = 1 - owned;
            var original = _gun.Instance(other);
            Until(() => shotDamage.Count >= 11, 250, hold: true);
            Assert.That(shotDamage[10], Is.GreaterThan(shotDamage[0] * 1.15f));
            Step(hold: true, switchTo: Select(other));
            Assert.That(_gun.State(owned).CompoundAcceptedSeconds, Is.Zero);
            Assert.That(_gun.State(owned).CompoundHeldSeconds, Is.Zero);
            Assert.That(_gun.State(owned).Cooldown, Is.GreaterThan(.2d));
            Until(() => !_gun.IsSwitching && _gun.ActiveSlot == other, 100);
            Assert.That(_gun.Instance(_gun.ActiveSlot), Is.SameAs(original));
            Assert.That(_gun.State(other).CompoundAcceptedSeconds, Is.Zero);

            Step(switchTo: Select(owned));
            Until(() => !_gun.IsSwitching && _gun.ActiveSlot == owned, 100);
            Assert.That(_gun.Instance(_gun.ActiveSlot), Is.SameAs(legendary));
            int afterSwap = shotDamage.Count;
            Until(() => shotDamage.Count == afterSwap + 1, 140, hold: true);
            Assert.That(shotDamage[afterSwap], Is.EqualTo(shotDamage[0]).Within(.001f));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FloorManagerAcceptsARealShotAndRespectsAimPlaneAndSplitter(bool ads)
        {
            var definition = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Resources/ARC Armory/ARC-04 Micromanagement.asset");
            Assert.That(definition, Is.Not.Null);
            var held = new WeaponInstance(-931999, definition, WeaponRarity.Legendary,
                new WeaponAffix(WeaponModifier.Splitter, 4f));
            _gun.DebugEquipInstance(held);
            Assert.That(_gun.Instance(_gun.ActiveSlot), Is.SameAs(held));
            Assert.That(_gun.ActiveSignature, Is.EqualTo(WeaponSignature.FloorManager));
            var ray = new Ray(new Vector3(186f,100f,-194f), Vector3.forward);
            for (var i = 0; i < 32; i++) _gun.AdvanceAim(.02f, ads, false);
            Assert.That(_gun.Aiming, Is.EqualTo(ads));
            var current = _gun.Magazine;
            _pool.ClearProjectiles();
            _gun.Simulate(Tick, true, false, true, ray, Vector3.up, _pool, fireHeld: true);
            Assert.That(_gun.Magazine, Is.EqualTo(current - 1));
            Assert.That(_pool.ActiveCount, Is.EqualTo(3));
            Assert.That(_pool.TryReadFlight(1, out var offAxis, out _, out _), Is.True);
            Assert.That(Mathf.Abs(offAxis.direction.x), ads ? Is.LessThan(.001f) : Is.GreaterThan(.03f));
            Assert.That(Mathf.Abs(offAxis.direction.y), ads ? Is.GreaterThan(.03f) : Is.LessThan(.001f));
            for (var i = 0; i < 60 && _pool.ActiveCount < 9; i++) _pool.SimulateArc((float)Tick);
            Assert.That(_pool.ActiveCount, Is.EqualTo(9));
            for (var i = 0; i < 5; i++) _pool.SimulateArc((float)Tick);
            Assert.That(_pool.ActiveCount, Is.EqualTo(9));
        }

        private List<float> ObserveDamage()
        {
            var result = new List<float>();
            _gun.ShotFired += () =>
            {
                // Capture actual emitted packet damage before its first subsequent physics step.
                float nearest = float.PositiveInfinity, damage = 0f;
                for (int slot = 0; slot < _pool.PoolCapacity; slot++)
                {
                    if (!_pool.TryReadProjectile(slot, out _, out _, out var candidate, out var travelled) ||
                        travelled >= nearest) continue;
                    nearest = travelled;
                    damage = candidate;
                }
                Assert.That(nearest, Is.Zero.Within(.0001f), "A newly acquired shot must own a live packet.");
                result.Add(damage);
            };

            return result;
        }

        private WeaponInstance Equip(string asset, WeaponSignature signature)
        {
            var definition = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/" + asset + ".asset");
            Assert.That(definition, Is.Not.Null);
            var item = new WeaponInstance(-931986, definition, WeaponRarity.Legendary);
            _gun.DebugEquipInstance(item);
            Assert.That(_gun.Instance(_gun.ActiveSlot), Is.SameAs(item));
            Assert.That(_gun.ActiveSignature, Is.EqualTo(signature));
            return item;
        }

        private void Place(Vector3 at)
        {
            _player.PlaceAt(at, Quaternion.identity);
            Physics.SyncTransforms();
            _director.SealHistory();
            for (int i = 0; i < 16; i++) Step();
            Assert.That(_player.Motor.Grounded, Is.True, "Fixture must settle on a real collider.");
        }

        private static GameObject Platform(string name, Vector3 at, Vector3 dimensions)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.position = at;
            block.transform.localScale = dimensions;
            return block;
        }

        private static WeaponSlotInput Select(int slot) => slot == 0 ? WeaponSlotInput.Primary : WeaponSlotInput.Secondary;
        private void Until(System.Func<bool> done, int ticks, bool hold = false)
        {
            while (ticks-- > 0 && !done()) Step(hold: hold);
            Assert.That(done(), Is.True, "Native state did not reach the expected checkpoint.");
        }

        private void Step(bool jump=false, bool fire=false, bool hold=false, bool aim=false, WeaponSlotInput switchTo=WeaponSlotInput.None)
        {
            _director.Advance(Tick, new TemporalInput(default, default, jump, false, fire, default(TemporalSelection),
                fireHeld: hold, weaponSelection: switchTo, aimHeld: aim));
        }
    }
}
#endif
