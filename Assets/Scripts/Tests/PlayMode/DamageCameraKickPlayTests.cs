#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DamageCameraKickPlayTests
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private GravityCamera Rig => _player.CameraRig;
        private PlayerCombat Combat => _player.Combat;

        [UnitySetUp]
        public IEnumerator OpenDrill()
        {
            yield return SceneManager.LoadSceneAsync("Combat Playground", LoadSceneMode.Single);
            yield return null;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = _director.ControlledPlayer;
            _player.enabled = false;
            _director.Advance(0d, new TemporalInput(default, default, false, false, false, default(TemporalSelection), debugReset: true));
            Rig.ReducedMotion = false;
        }

        [UnityTest]
        public IEnumerator LiveProjectileMovesTheRenderedAimAndDoesNotReturn()
        {
            var spawn = _player.transform.position;
            MoveMotor(new Vector3(-5f, .89f, 9f));
            var sight = _player.AimRay.direction;
            for (var i = 0; i < 135 && Combat.Health.Current == 100; i++)
                Tick(1);
            Assert.That(Combat.Health.Current, Is.EqualTo(85), "The range emitter must actually hit the player capsule.");

            // Leave the lane between bolts without resetting the camera or its queued recoil.
            MoveMotor(spawn);
            Tick(10);
            var held = _player.AimRay.direction;
            Assert.That(Vector3.Angle(held, sight), Is.GreaterThan(.5f), "Damage must move the actual aim.");
            yield return null;
            yield return null;
            Assert.That(Vector3.Angle(Camera.main.transform.forward, held), Is.LessThan(.15f));

            Tick(60);
            Assert.That(Vector3.Distance(_player.AimRay.direction, held), Is.LessThan(.0001f), "No auto-return at 0.5 s.");
            Tick(60);
            Assert.That(Vector3.Distance(_player.AimRay.direction, held), Is.LessThan(.0001f), "No auto-return at 1 s.");
            Assert.That(Combat.Health.Current, Is.EqualTo(85));
            var pitch = Rig.Pitch;
            Tick(1, look: new Vector2(0f, -5f));
            Assert.That(Rig.Pitch - pitch, Is.GreaterThan(.2f), "Player can correct the kick with ordinary look input.");
        }

        [Test]
        public void ShieldAndRepeatedHitsKickButRejectedHitsAndReducedMotionDoNot()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<RunUpgradeCatalog>("Assets/Settings/Run Upgrades.asset");
            var build = new RunUpgradeState(catalog);
            Assert.That(build.Acquire(catalog.Lookup(UpgradeId.RechargeShield)), Is.True);
            Combat.BindUpgrades(build, null);

            // The camera is transitioning to a wall; world-X is no longer screen-right.
            Rig.BeginSurfaceFrame(Quaternion.AngleAxis(90f, Vector3.forward));
            Tick(32);
            var facing = _player.AimRay;
            var right = Vector3.Cross(_player.AimUp, facing.direction).normalized;
            Assert.That(Vector3.Dot(right, Vector3.up), Is.GreaterThan(.99f));
            var source = facing.origin + right * 5f;
            var health = Combat.Health.Current;
            Assert.That(_director.DamagePlayer(0, source), Is.False);
            Tick(7);
            Assert.That(Rig.PendingRecoil, Is.EqualTo(Vector2.zero));
            Assert.That(Vector3.Distance(_player.AimRay.direction, facing.direction), Is.LessThan(.0001f));

            Assert.That(_director.DamagePlayer(7, source), Is.True);
            Tick(8);
            var firstPitch = Rig.Pitch;
            Assert.That(Combat.ShieldCurrent, Is.EqualTo(3));
            Assert.That(Combat.Health.Current, Is.EqualTo(health));
            Assert.That(firstPitch, Is.LessThan(-.5f));
            Assert.That(Vector3.Dot(_player.AimRay.direction, right), Is.LessThan(-.005f), "Kick away in the current camera plane.");

            Assert.That(_director.DamagePlayer(8, source), Is.True);
            Tick(8);
            Assert.That(Combat.ShieldCurrent, Is.Zero);
            Assert.That(Combat.Health.Current, Is.EqualTo(health - 5));
            Assert.That(Rig.Pitch, Is.LessThan(firstPitch - .5f), "Shield overflow applies one further kick.");

            Rig.ReducedMotion = true;
            var steady = _player.AimRay.direction;
            Assert.That(_director.DamagePlayer(5), Is.True);
            Tick(8);
            Assert.That(Combat.Health.Current, Is.EqualTo(health - 10));
            Assert.That(Vector3.Distance(_player.AimRay.direction, steady), Is.LessThan(.0001f));
            Rig.ReducedMotion = false;
            Assert.That(_director.DamagePlayer(5), Is.True);
            Tick(8);
            Assert.That(Vector3.Angle(_player.AimRay.direction, steady), Is.GreaterThan(.5f), "Damage without a direction still kicks.");
        }

        [Test]
        public void RecallRestoresThePreHitAimAndDiscardsPendingKick()
        {
            Tick(24);
            var aim = _player.AimRay.direction;
            var health = Combat.Health.Current;
            Assert.That(_director.DamagePlayer(20, _player.AimRay.GetPoint(5f)), Is.True);
            Tick(2);
            Assert.That(Vector3.Angle(_player.AimRay.direction, aim), Is.GreaterThan(.1f));
            Assert.That(Rig.PendingRecoil.sqrMagnitude, Is.GreaterThan(0f));
            Tick(8, TemporalMode.Recall);
            Assert.That(_director.Mode, Is.EqualTo(TemporalMode.Recall));
            Assert.That(_director.DamagePlayer(5), Is.False);
            Assert.That(Combat.Health.Current, Is.EqualTo(health));
            Assert.That(Rig.PendingRecoil, Is.EqualTo(Vector2.zero));
            Tick(10);
            Assert.That(Vector3.Distance(_player.AimRay.direction, aim), Is.LessThan(.0001f));
        }

        private void Tick(int count, TemporalMode mode = TemporalMode.Normal, Vector2 look = default)
        {
            var selection = new TemporalSelection();
            selection.Press(mode);
            var input = new TemporalInput(default, look, false, false, false, selection);
            for (var i = 0; i < count; i++) _director.Advance(TemporalTimeline.TickDuration, input);
        }

        private void MoveMotor(Vector3 position)
        {
            _player.Motor.ResetAt(position, Quaternion.identity);
            Physics.SyncTransforms();
        }
    }
}
#endif
