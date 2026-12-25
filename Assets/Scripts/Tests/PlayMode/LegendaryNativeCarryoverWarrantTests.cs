#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class LegendaryNativeCarryoverWarrantTests
    {
        private const float Tick = (float)TemporalTimeline.TickDuration;
        private static readonly Vector3 s_range = new(186f, 85f, -194f);
        private SectorRoute _route;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private TemporalProjectileEmitter _shots, _bolts;
        private SecurityEnemy[] _enemies;
        private GameObject _cover;

        [UnitySetUp]
        public IEnumerator Prepare()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Security Route Stage 05A.1.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
            _director.ExecutorTestInvulnerable = true;
            _director.SetRewardSelection(false);
            if (_route.Current.State == EncounterState.Waiting)
            {
                var bounds = _route.Current.CombatZone.bounds;
                _player.PlaceAt(new Vector3(bounds.center.x, .89f, bounds.min.z + .55f), Quaternion.identity);
                _director.Advance(.05d, default);
            }
            _route.Current.DebugReleaseAll();
            _enemies = _route.Current.Enemies.OrderBy(e => e.Kind == SecurityEnemyKind.Guard ? 0 : 1).ToArray();
            Assert.That(_enemies.Length, Is.GreaterThanOrEqualTo(3), "Authored encounter must supply real targets");
            foreach (var actor in _enemies)
            {
                actor.ConfigureFieldOrder(FieldOrder.Standard);
                actor.SetEncounterReady(true);
                actor.transform.position = s_range + Vector3.up * 40f;
                // Random field shields would consume a setup round, which is not the
                // scenario under test. Remove that distinct protective layer through
                // its real hit path before assigning the tested precise body health.
                if (actor.EscalationShield > 0f)
                {
                    _director.DamageTarget(actor, actor.Body, actor.EscalationShield + 1f, out _);
                    Assert.That(actor.EscalationShield, Is.Zero);
                    Assert.That(actor.Health.Alive, Is.True);
                }
            }
            _shots = _director.PlayerProjectiles;
            _bolts = _route.EnemyProjectiles;
            _player.PlaceAt(s_range, Quaternion.identity);
            Physics.SyncTransforms();
            _director.SealHistory();
        }

        [UnityTearDown]
        public IEnumerator Clear()
        {
            if (_cover != null) Object.Destroy(_cover);
            yield return null;
        }

        [Test]
        public void WarrantOnlyFreezesTheVisibleShotOfTheStasisedVictimAndRestoresWithoutSpawning()
        {
            Equip(WeaponId.SeveranceMkII, WeaponSignature.Warrant);
            var victim = _enemies[0];
            var other = _enemies[1];
            var aim = _player.AimRay;
            Place(victim, aim.GetPoint(4f));
            var muzzle = victim.AttackOrigin;
            Place(other, muzzle + Vector3.right * 8f);
            var covered = muzzle + Vector3.right * 1.65f;
            var selected = muzzle + Vector3.left * 2.8f;
            var differentOwner = muzzle + Vector3.forward * 3f;
            var blocker = Cover(muzzle + Vector3.right * .83f, new Vector3(.20f, 2f, .65f));
            Assert.That(blocker.bounds.IntersectRay(new Ray(muzzle, covered - muzzle)), Is.True);
            Assert.That(blocker.bounds.IntersectRay(new Ray(muzzle, selected - muzzle)), Is.False);
            SetHealth(victim, 200);
            _bolts.ClearProjectiles();
            LaunchBolt(covered, victim);
            LaunchBolt(selected, victim);
            LaunchBolt(differentOwner, other);
            var generation = _bolts.Generation;
            var oldMagazine = _route.Weapon.Magazine;
            Fire(aim);
            Assert.That(_route.Weapon.Magazine, Is.EqualTo(oldMagazine - 1));
            for (var i = 0; i < 120 && victim.ChillRemaining <= 0f; i++)
                _shots.SimulateArc(Tick);
            Assert.That(victim.Health.PreciseCurrent, Is.LessThan(200));
            Assert.That(victim.Health.Alive, Is.True);
            Assert.That(victim.ChillRemaining, Is.GreaterThan(.1f));
            _bolts.Capture(2);

            _bolts.Simulate(.1f);
            AssertPosition(1, selected);
            AssertPosition(0, covered + Vector3.forward * .5f);
            AssertPosition(2, differentOwner + Vector3.forward * .5f);
            for (var i = 0; i < 90; i++) _bolts.Simulate(Tick);
            var resumed = Bolt(1);
            Assert.That(resumed.z - selected.z, Is.GreaterThan(.05f));
            Assert.That(_bolts.ActiveCount, Is.EqualTo(3));

            _bolts.Restore(2);
            Assert.That(_bolts.Generation, Is.EqualTo(generation));
            Assert.That(_bolts.ActiveCount, Is.EqualTo(3));
            AssertPosition(0, covered);
            AssertPosition(1, selected);
            AssertPosition(2, differentOwner);
            _bolts.Simulate(.1f);
            AssertPosition(1, selected);
            for (var i = 0; i < 90; i++) _bolts.Simulate(Tick);
            AssertPosition(1, resumed);
            Assert.That(_bolts.Generation, Is.EqualTo(generation));
        }

        [TestCase("EchoKill")]
        [TestCase("PrimaryKill")]
        [TestCase("NonlethalEcho")]
        public void CarryoverTriggersExactlyOnceOnlyOnAnEchoKill(string scenario)
        {
            Equip(WeaponId.Overtime, WeaponSignature.Carryover);
            var aim = _player.AimRay;
            var victim = _enemies[0];
            var hidden = _enemies[1];
            var relay = _enemies[2];
            Place(victim, aim.GetPoint(2.4f));
            Place(hidden, aim.GetPoint(2.7f) + Vector3.right * 1.7f);
            Place(relay, aim.GetPoint(2.95f) + Vector3.left * 2.8f);
            Cover(aim.GetPoint(2.48f) + Vector3.right * .79f, new Vector3(.20f, 2.4f, 1.55f));
            Assert.That(Physics.Raycast(aim, out var firstContact, 2.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),Is.True);
            Assert.That(firstContact.collider.GetComponentInParent<SecurityEnemy>(),Is.SameAs(victim),
                "Fixture requires a direct clear primary hit near enough to precede the echo.");
            SetHealth(relay, 1);
            var hiddenBefore = hidden.Health.PreciseCurrent;
            var echoes = 0;
            _director.ArcCuePlayed += (cue, _) => { if (cue == ArcCue.OvertimeEcho) echoes++; };
            var beforeMagazine = _route.Weapon.Magazine;

            Fire(aim);
            Assert.That(_route.Weapon.Magazine, Is.EqualTo(beforeMagazine - 1));
            Assert.That(_shots.Generation, Is.EqualTo(2u));
            Assert.That(_shots.TryReadArc(0, out _, out _, out _, out var primaryDelay, out _, out _), Is.True);
            Assert.That(primaryDelay, Is.Zero);
            Assert.That(_shots.TryReadArc(1, out var kind, out _, out _, out var echoDelay, out _, out _), Is.True);
            Assert.That(kind, Is.EqualTo(ArcKind.Echo));
            Assert.That(echoDelay, Is.EqualTo(.46f).Within(.0001f).And.LessThan(ArcProfile.EchoDelay));
            Assert.That(_shots.TryReadProjectile(0, out _, out _, out var primary, out _), Is.True);
            Assert.That(_shots.TryReadProjectile(1, out _, out _, out var echo, out _), Is.True);
            Assert.That(echo, Is.GreaterThan(primary));
            var positive = scenario == "EchoKill";
            var primaryKill = scenario == "PrimaryKill";
            SetHealth(victim, primaryKill ? 1f : positive ? primary + echo * .5f : primary + echo + 30f);

            var startHealth = victim.Health.PreciseCurrent;
            for (var i = 0; i < 120 && victim.Health.PreciseCurrent == startHealth; i++) Step();
            Assert.That(victim.Health.PreciseCurrent, Is.LessThan(startHealth));
            Assert.That(echoes, Is.Zero, "Immediately fired primary must impact before the delayed cue");
            Assert.That(victim.Health.Alive, Is.EqualTo(!primaryKill));
            Assert.That(_shots.Generation, Is.EqualTo(2u));

            if (positive)
            {
                for (var i = 0; i < 180 && _shots.Generation == 2; i++) Step();
                Assert.That(_shots.Generation, Is.EqualTo(3u));
                Assert.That(victim.Health.Alive, Is.False);
                Assert.That(_shots.TryReadProjectile(0, out _, out _, out var extra, out _), Is.True);
                Assert.That(extra, Is.EqualTo(echo * .42f).Within(.01f).And.LessThan(primary));
                Assert.That(_shots.TryReadFlight(0, out var extraFlight, out _, out _), Is.True);
                Assert.That(Vector3.Angle(extraFlight.direction, relay.Body.bounds.center - extraFlight.origin), Is.LessThan(2f));
                // After selection, expose a living target beside the relay. Without the
                // nonrecursive rule, the relay kill could now launch a fourth projectile.
                Place(hidden, relay.Body.bounds.center + Vector3.left * 2.5f + Vector3.forward * 1.65f);
            }

            for (var i = 0; i < 220; i++) Step();
            Assert.That(echoes, Is.EqualTo(1));
            Assert.That(victim.Health.Alive, Is.EqualTo(!positive && !primaryKill));
            Assert.That(relay.Health.Alive, Is.EqualTo(!positive));
            Assert.That(hidden.Health.PreciseCurrent, Is.EqualTo(hiddenBefore));
            Assert.That(_shots.Generation, Is.EqualTo(positive ? 3u : 2u), "Follow-up cannot chain beyond one projectile");
        }

        private void Step()
        {
            _shots.Simulate(Tick);
            _shots.SimulateArc(Tick);
        }

        private void Fire(Ray aim) =>
            _route.Weapon.Simulate(Tick, true, false, true, aim, _player.AimUp, _shots, fireHeld: true);

        private void Equip(WeaponId id, WeaponSignature signature)
        {
            var definition = AssetDatabase.FindAssets("t:WeaponDefinition")
                .Select(guid => AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .First(d => d != null && d.Id == id);
            var instance = new WeaponInstance(8101 + (int)id, definition, WeaponRarity.Legendary);
            _route.Weapon.DebugEquipInstance(instance);
            Assert.That(_route.Weapon.Instance(_route.Weapon.ActiveSlot), Is.SameAs(instance));
            Assert.That(_route.Weapon.ActiveSignature, Is.EqualTo(signature));
        }

        private void LaunchBolt(Vector3 origin, SecurityEnemy owner) =>
            Assert.That(_bolts.TryLaunch(origin, Vector3.forward, 5f, 3f, .035f, 1, false, owner.transform), Is.True);

        private Vector3 Bolt(int index)
        {
            Assert.That(_bolts.TryReadFlight(index, out var ray, out _, out _), Is.True);
            return ray.origin;
        }

        private void AssertPosition(int index, Vector3 expected) =>
            Assert.That(Vector3.Distance(Bolt(index), expected), Is.LessThan(.002f), $"hostile slot {index}");

        private static void SetHealth(SecurityEnemy enemy, float hp)
        {
            enemy.Health.SetMaximumBonus(250);
            enemy.Health.RestorePrecise(hp);
            Assert.That(enemy.Health.PreciseCurrent, Is.EqualTo(hp));
        }

        private static void Place(SecurityEnemy enemy, Vector3 center)
        {
            Physics.SyncTransforms();
            enemy.transform.position += center - enemy.Body.bounds.center;
            Physics.SyncTransforms();
        }

        private BoxCollider Cover(Vector3 center, Vector3 size)
        {
            _cover = new GameObject("QA / authored layer-0 occlusion");
            _cover.transform.position = center;
            var collider = _cover.AddComponent<BoxCollider>();
            collider.size = size;
            Physics.SyncTransforms();
            return collider;
        }
    }
}
#endif
