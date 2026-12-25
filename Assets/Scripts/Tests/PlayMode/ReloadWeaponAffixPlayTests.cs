#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class ReloadWeaponAffixPlayTests
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private CombatWeapon _weapon;
        private SecurityEnemy _target;
        private GameObject _floor;
        private int _nextFixtureWeaponId = -1470;
        private readonly List<ReloadPulseCue> _cues = new();

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05A.1");
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _player.enabled = false;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _weapon = _player.Combat.Weapon;
            _director.SetRewardSelection(false);
            if (route.Current.State == EncounterState.Waiting)
            {
                var bounds = route.Current.CombatZone.bounds;
                _player.PlaceAt(new Vector3(bounds.center.x, .89f, bounds.min.z + .55f), Quaternion.identity);
                _director.Advance(.05d, default);
            }
            route.Current.DebugReleaseAll();
            _target = route.Current.Enemies.First(enemy => enemy.Kind == SecurityEnemyKind.Guard);
            _target.ConfigureFieldOrder(FieldOrder.Standard);
            _target.SetEncounterReady(true);
            foreach (var actor in route.Current.Enemies)
            {
                if (actor == _target) continue;
                actor.transform.position = new Vector3(30f, 130f, 30f);
            }

            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.name = "Grounded reload pulse witness floor";
            _floor.transform.SetPositionAndRotation(new Vector3(.8f, 129f, 0f), Quaternion.identity);
            _floor.transform.localScale = new Vector3(9f, .20f, 9f);
            _player.PlaceAt(new Vector3(0f, 130f, 0f), Quaternion.identity);
            _target.PlaceDeployment(new Pose(new Vector3(2f, 130f, 0f), Quaternion.identity));
            Physics.SyncTransforms();
            if (_target.EscalationShield > 0f)
                _director.DamageTarget(_target, _target.Body, _target.EscalationShield, out _);
            _director.PlayerProjectiles.ReloadPulsePlayed += _cues.Add;
        }

        [TearDown]
        public void Close()
        {
            if (_floor != null) Object.DestroyImmediate(_floor);
            _cues.Clear();
        }

        [Test]
        public void BothRealAffixesProcOnceOnReloadAndNeverOnTheFullMagOrSameRestoredAction()
        {
            Equip(WeaponModifier.Detonation, WeaponModifier.Kickback);
            var baseline = _target.Health.PreciseCurrent;
            Tick(reload: true);
            Tick(seconds: 4d);
            Assert.That(_cues, Is.Empty);

            Tick(fire: true);
            Assert.That(_weapon.Magazine, Is.LessThan(_weapon.MagazineCapacity));
            Tick(reload: true);
            var inProgress = _weapon.Capture();
            Assert.That(inProgress.ReloadRemaining, Is.Positive);
            Tick(seconds: 4d);
            Assert.That(_weapon.Magazine, Is.EqualTo(_weapon.MagazineCapacity));
            Assert.That(_cues.Select(cue => cue.Kind), Is.EqualTo(new[] { ReloadPulseKind.Detonation, ReloadPulseKind.Kickback }));
            Assert.That(_target.Health.PreciseCurrent, Is.LessThan(baseline));
            Assert.That(_target.HasReloadKickback, Is.True);

            _weapon.Restore(inProgress);
            var after = _target.Health.PreciseCurrent;
            Tick(seconds: 4d);
            Assert.That(_target.Health.PreciseCurrent, Is.EqualTo(after));
            Assert.That(_cues, Has.Count.EqualTo(2));
        }

        [Test]
        public void KickbackNeverDoesDamageAndDetonationNeverQueuesMovement()
        {
            Equip(WeaponModifier.Detonation);
            var baseline = _target.Health.PreciseCurrent;
            Tick(fire: true);
            Tick(reload: true);
            Tick(seconds: 4d);
            Assert.That(_target.Health.PreciseCurrent, Is.LessThan(baseline));
            Assert.That(_target.HasReloadKickback, Is.False);

            Equip(WeaponModifier.Kickback);
            baseline = _target.Health.PreciseCurrent;
            Tick(fire: true);
            Tick(reload: true);
            Tick(seconds: 4d);
            Assert.That(_cues.Select(cue => cue.Kind), Is.EqualTo(new[] { ReloadPulseKind.Detonation, ReloadPulseKind.Kickback }),
                "The second reload must actually come from the separately equipped Kickback weapon.");
            Assert.That(_target.HasReloadKickback, Is.True);
            var before = _target.transform.position;
            for (var index = 0; index < 8; index++) _target.Simulate(1f / 120f);
            Assert.That(_target.transform.position.x, Is.GreaterThan(before.x));
            Assert.That(_target.transform.position.y, Is.EqualTo(before.y).Within(.0001f));
            Assert.That(_target.Health.PreciseCurrent, Is.EqualTo(baseline));
        }

        [Test]
        public void OpaqueCoverBlocksBothAndOrbFeedingIsNotReloadCompletion()
        {
            Equip(WeaponModifier.Detonation, WeaponModifier.Kickback);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(1f, 130f, 0f);
            wall.transform.localScale = new Vector3(.18f, 3f, 3f);
            Physics.SyncTransforms();
            try
            {
                var hp = _target.Health.PreciseCurrent;
                Tick(fire: true);
                Tick(reload: true);
                Assert.That(_weapon.IsReloading, Is.True);
                Assert.That(_weapon.TryCollectOrbAmmo(_weapon.MagazineCapacity, true), Is.True);
                Tick(seconds: 4d);
                Assert.That(_cues, Is.Empty);
                Tick(fire: true);
                Tick(reload: true);
                Tick(seconds: 4d);
                Assert.That(_cues, Has.Count.EqualTo(2));
                Assert.That(_target.Health.PreciseCurrent, Is.EqualTo(hp));
                Assert.That(_target.HasReloadKickback, Is.False);
            }
            finally { Object.DestroyImmediate(wall); }
        }

        [Test]
        public void CatalogAllowsBothIndependentEffectsTogether()
        {
            var roll = new WeaponLootRoll();
            Assert.That(roll.CompatibleTogether(WeaponModifier.Detonation, WeaponModifier.Kickback), Is.True);
            var gun = ArcArmory.AppendTo(_weapon.ActiveDefinition)[0];
            var forced = roll.CreateSpecified(new System.Random(442), -771, gun, WeaponRarity.Rare,
                (1 << (int)WeaponModifier.Detonation) | (1 << (int)WeaponModifier.Kickback));
            Assert.That(forced.Modifier(WeaponModifier.Detonation), Is.Positive);
            Assert.That(forced.Modifier(WeaponModifier.Kickback), Is.Positive);
        }

        private void Equip(params WeaponModifier[] modifiers)
        {
            // The real pickup path rejects an identity already held. Each authored
            // fixture item must be distinct even though both use the same receiver.
            var fixture = new WeaponInstance(_nextFixtureWeaponId--, _weapon.ActiveDefinition, WeaponRarity.Rare,
                modifiers.Select(kind => new WeaponAffix(kind, kind == WeaponModifier.Detonation ? 22f : 1.5f)).ToArray());
            _weapon.DebugEquipInstance(fixture);
            Assert.That(_weapon.Instance(_weapon.ActiveSlot), Is.SameAs(fixture), "Equip the requested item before testing its reload.");
        }

        private void Tick(bool fire = false, bool reload = false, double seconds = .02d)
        {
            _weapon.Simulate(seconds, fire, reload, true, _player.AimRay, _player.AimUp, _director.PlayerProjectiles);
        }
    }
}
#endif
