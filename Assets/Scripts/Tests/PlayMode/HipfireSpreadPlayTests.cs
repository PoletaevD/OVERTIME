#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class HipfireSpreadPlayTests
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private CombatWeapon Gun => _player.Combat.Weapon;
        private TemporalProjectileEmitter Pool => _director.PlayerProjectiles;
        private static readonly Ray Sight = new(new Vector3(180, 130, -192), Vector3.forward);
        private const double Tick = TemporalTimeline.TickDuration;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05A.1");
            yield return null;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = _director.ControlledPlayer;
            _player.enabled = false;
            _director.SetRewardSelection(false);
            // Campaign guards must not inject a second wound into the recovery sample.
            _director.ExecutorTestInvulnerable = true;
            Advance(40);
            Assert.That(_player.Motor.Grounded, Is.True);
        }

        private void Advance(int ticks, Vector2 move = default, bool jump = false, bool ads = false)
        {
            for (int i = 0; i < ticks; i++)
                _director.Advance(Tick, new TemporalInput(move, default, jump && i == 0, false, false,
                    default(TemporalSelection), aimHeld: ads));
        }

        private void Equip(string name)
        {
            var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/" + name + ".asset");
            Gun.DebugEquipInstance(new WeaponInstance(503 + (int)def.Id, def, WeaponRarity.Common));
        }

        private Vector3 Fire(int index = 0)
        {
            Pool.ClearProjectiles();
            Gun.Simulate(Tick, true, false, true, Sight, Vector3.up, Pool);
            Assert.That(Pool.TryReadFlight(index, out var flight, out _, out _), Is.True);
            return flight.direction;
        }

        [TestCase("ARC-01 Compliance")]
        [TestCase("ARC-02 Termination")]
        public void ActualVolleyRespondsToDamageAndReplaysTheSamePattern(string name)
        {
            Equip(name);
            var native = Gun.ActiveDefinition.Tuning.Pellets > 1 ? Gun.ActiveDefinition.Tuning.Spread : 0f;
            Assert.That(Gun.CurrentSpreadHalfAngle, Is.EqualTo(native).Within(.001f));
            var baseline = Gun.Capture();
            var idle = Fire();
            var hasPellets = Gun.ActiveDefinition.Tuning.Pellets > 1;
            Pool.TryReadFlight(1, out var idleOuter, out _, out _);
            Gun.Restore(baseline);
            Assert.That(_player.Combat.TakeDamage(2), Is.True);
            Assert.That(Gun.CurrentSpreadHalfAngle, Is.EqualTo(native + 2f).Within(.001f));
            var hurt = Gun.Capture();
            var perturbed = Fire();
            Assert.That(Vector3.Angle(perturbed, idle), Is.GreaterThan(.1f),
                "Actual emitted direction must differ from the idle shot, not just the HUD.");
            if (hasPellets)
            {
                Assert.That(Pool.TryReadFlight(1, out var outer, out _, out _), Is.True);
                Assert.That(Vector3.Angle(outer.direction, perturbed),
                    Is.EqualTo(Vector3.Angle(idleOuter.direction, idle)).Within(.01f));
            }
            Gun.Restore(hurt);
            Assert.That(Vector3.Distance(Fire(), perturbed), Is.LessThan(.00001f));
        }

        [Test]
        public void AllTenProductionLoadoutsKeepTheirNativeCountAndFitTheirReportedCone()
        {
            var defs = AssetDatabase.FindAssets("t:WeaponDefinition", new[]{"Assets/Settings/Weapons", "Assets/Resources/ARC Armory"})
                .Select(guid => AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            Assert.That(defs.Length, Is.EqualTo(10));
            foreach (var def in defs)
            {
                Gun.DebugEquipInstance(new WeaponInstance(503 + (int)def.Id, def, WeaponRarity.Common));
                Assert.That(Gun.ActiveDefinition, Is.SameAs(def));
                Assert.That(_player.Combat.TakeDamage(1), Is.True);
                Pool.ClearProjectiles();
                for (int tick = 0; tick < 240 && Pool.ActiveCount == 0; tick++)
                    Gun.Simulate(Tick, tick == 0, false, true, Sight, Vector3.up, Pool, fireHeld: def.Type == WeaponType.Charged);
                Assert.That(Pool.ActiveCount, Is.EqualTo(def.Tuning.Pellets + (def.Id == WeaponId.Overtime ? 1 : 0)), def.name);
                for (int i = 0; i < def.Tuning.Pellets; i++)
                {
                    Assert.That(Pool.TryReadFlight(i, out var flight, out _, out _), Is.True);
                    var deviation = Vector3.Angle(Sight.direction, flight.direction);
                    Assert.That(deviation, Is.InRange(.001f, Gun.CurrentSpreadHalfAngle + .01f), def.name);
                }
            }
        }

        [Test]
        public void MovementJumpDamageRecoveryAndAdsUseTheFiredCone()
        {
            Equip("ARC-01 Compliance");
            var snapshot = Gun.Capture();
            var idle = Fire();
            Gun.Restore(snapshot);
            Advance(18, Vector2.up);
            var run = Fire();
            Assert.That(Vector3.Angle(idle, run), Is.GreaterThan(.1f), "Running shot must deviate.");
            Gun.Restore(snapshot);
            Advance(3, Vector2.up, jump: true);
            Assert.That(_player.Motor.Grounded, Is.False);
            Assert.That(Gun.CurrentSpreadHalfAngle, Is.GreaterThan(2.5f));
            var jump = Fire();
            Assert.That(Vector3.Angle(idle, jump), Is.GreaterThan(Vector3.Angle(idle, run)));
            Gun.Restore(snapshot);
            Assert.That(_player.Combat.TakeDamage(2), Is.True);
            Assert.That(Gun.CurrentSpreadHalfAngle, Is.EqualTo(5f).Within(.001f), "Combined states cap.");
            Assert.That(Vector3.Angle(idle, Fire()), Is.GreaterThan(Vector3.Angle(idle, jump)));
            Advance(240);
            Assert.That(_player.Motor.Grounded, Is.True, "After the jump the witness must actually land.");
            Assert.That(Gun.Capture().DamageBloom, Is.Zero, "A single accepted hit decays on forward player ticks.");
            Assert.That(Gun.CurrentSpreadHalfAngle, Is.LessThan(.02f), $"Settled velocity {_player.Motor.Velocity}.");
            Assert.That(Vector3.Angle(idle, Fire()), Is.LessThan(.02f), "Settled player recovers idle aim.");
            Advance(35, ads:true);
            Assert.That(_player.Combat.TakeDamage(2), Is.True);
            Assert.That(Gun.AimBlend, Is.EqualTo(1f));
            Assert.That(Vector3.Angle(idle, Fire()), Is.LessThan(.02f), "Full ADS is unchanged.");
        }
    }
}
#endif
