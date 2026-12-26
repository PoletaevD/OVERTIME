#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class MagneticLaunchPlayTests
    {
        private TemporalProjectileEmitter _pool;
        private SecurityEnemy _target;
        private Ray _nearMiss;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05A.1");
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            player.enabled = false;
            director.SetRewardSelection(false);
            if (route.Current.State == EncounterState.Waiting)
            {
                var bounds = route.Current.CombatZone.bounds;
                player.PlaceAt(new Vector3(bounds.center.x, .89f, bounds.min.z + .55f), Quaternion.identity);
                director.Advance(.05d, default);
            }
            route.Current.DebugReleaseAll();
            _pool = director.PlayerProjectiles;
            _target = route.Current.Enemies.First(enemy => enemy.Kind == SecurityEnemyKind.Guard);
            _target.ConfigureFieldOrder(FieldOrder.Standard);
            _target.SetEncounterReady(true);
            foreach (var actor in route.Current.Enemies)
            {
                if (actor == _target) continue;
                actor.transform.position = new Vector3(30f, 130f, 24f);
            }

            _target.PlaceDeployment(new Pose(new Vector3(2f, 130f, 14f), Quaternion.identity));
            Physics.SyncTransforms();
            var body = _target.Body.bounds;
            _nearMiss = new Ray(body.center - new Vector3(body.extents.x + .16f, 0f, 11f), Vector3.forward);
        }

        [Test]
        public void CloseMissGetsOnlyOneBoundedNudgeAndOtherPelletsDoNotTrackOrSwitch()
        {
            Launch(_nearMiss, 3);
            Assert.That(_pool.TryReadFlight(0, out var aimed, out _, out _), Is.True);
            Assert.That(_pool.ReadMagneticBend(0), Is.InRange(.09f, 5.01f));
            Assert.That(aimed.direction.x, Is.Positive);
            Assert.That(_pool.ReadMagneticBend(1), Is.Zero);
            Assert.That(_pool.ReadMagneticBend(2), Is.Zero);
            _pool.Capture(2);

            _target.transform.position += new Vector3(3f, 0f, 0f);
            Physics.SyncTransforms();
            _pool.Simulate(1f / 120f);
            Assert.That(_pool.TryReadFlight(0, out var after, out _, out _), Is.True);
            Assert.That(Vector3.Angle(aimed.direction, after.direction), Is.LessThan(.001f));
            _pool.Restore(2);
            Assert.That(_pool.TryReadFlight(0, out var restored, out _, out _), Is.True);
            Assert.That(Vector3.Angle(aimed.direction, restored.direction), Is.LessThan(.001f));
            Assert.That(_pool.ReadMagneticBend(0), Is.Positive);
        }

        [Test]
        public void ExactIntentionalShotWideMissAndCoverAreNotRedirected()
        {
            var direct = new Ray(_nearMiss.origin, (_target.Body.bounds.center - _nearMiss.origin).normalized);
            Launch(direct);
            Assert.That(_pool.ReadMagneticBend(0), Is.Zero);
            Assert.That(_pool.TryReadFlight(0, out var actual, out _, out _), Is.True);
            Assert.That(Vector3.Angle(direct.direction, actual.direction), Is.LessThan(.001f));
            _pool.ClearProjectiles();

            var wide = new Ray(_nearMiss.origin - Vector3.right * 2f, _nearMiss.direction);
            Launch(wide);
            Assert.That(_pool.ReadMagneticBend(0), Is.Zero);
            _pool.ClearProjectiles();

            var wall = new GameObject("Magnetic cover witness");
            wall.transform.position = (_nearMiss.origin + _target.Body.bounds.center) * .5f;
            wall.AddComponent<BoxCollider>().size = new Vector3(4f, 4f, .22f);
            Physics.SyncTransforms();
            try
            {
                Launch(_nearMiss);
                Assert.That(_pool.ReadMagneticBend(0), Is.Zero);
            }
            finally { Object.DestroyImmediate(wall); }
        }

        [Test]
        public void ShortFlightDoesNotBendTowardUnreachableBodies()
        {
            Launch(_nearMiss, range: 6f);
            Assert.That(_pool.ReadMagneticBend(0), Is.Zero);
        }

        [Test]
        public void CloseShoulderUsesThePhysicalRimAndTheActualHitWithoutGuaranteeingWideMisses()
        {
            var body = _target.Body.bounds;
            var near = 3.25f;
            var shoulder = body.extents.x + .112f;
            var ray = new Ray(body.center - new Vector3(shoulder, 0f, near), Vector3.forward);
            Assert.That(Vector3.Angle(ray.direction, body.center-ray.origin), Is.GreaterThan(4.5f),
                "A centre cone excluded this close silhouette before the fix.");
            var initial = _target.Health.PreciseCurrent;
            Launch(ray, guidance:0f);
            for (int i=0;i<20;i++) _pool.Simulate(1f/120f);
            Assert.That(_target.Health.PreciseCurrent, Is.EqualTo(initial), "Unassisted exact control must miss.");
            _pool.ClearProjectiles();

            Launch(ray);
            Assert.That(_pool.ReadMagneticBend(0), Is.InRange(.30f, 5.01f));
            Assert.That(_pool.TryReadFlight(0, out var corrected, out _, out _), Is.True);
            Assert.That(corrected.direction.x, Is.Positive);
            for (int i=0;i<20;i++) _pool.Simulate(1f/120f);
            Assert.That(_target.Health.PreciseCurrent, Is.LessThan(initial),
                "Read actual enemy HP from the normal swept collision, not a ballistic guess.");

            _pool.ClearProjectiles();
            var outside = new Ray(ray.origin - Vector3.right * 1.0f, ray.direction);
            Launch(outside);
            Assert.That(_pool.ReadMagneticBend(0), Is.Zero, "A genuine wide miss must not be rescued.");
        }

        [Test]
        public void WiderCaptureNudgesASmallBoltOutsideTheOldRimWithoutExtendingReach()
        {
            var body = _target.Body.bounds;
            const float distance = 3.25f;
            // This small test bolt starts outside the old rim. Acquisition is not a guaranteed hit.
            var extra = Mathf.Tan(4.72f * Mathf.Deg2Rad) * distance;
            var ray = new Ray(body.center - new Vector3(body.extents.x + extra, 0f, distance), Vector3.forward);
            var edge = _target.Body.ClosestPoint(ray.GetPoint(distance));
            Assert.That(Vector3.Angle(ray.direction, edge - ray.origin), Is.InRange(4.65f, 4.90f));
            var hp = _target.Health.PreciseCurrent;
            Launch(ray, guidance:0f);
            for (var i = 0; i < 20; i++) _pool.Simulate(1f / 120f);
            Assert.That(_target.Health.PreciseCurrent, Is.EqualTo(hp), "A physical unmarked control misses.");
            _pool.ClearProjectiles();

            Launch(ray);
            Assert.That(_pool.ReadMagneticBend(0), Is.InRange(4.73f, 5.01f));
            Assert.That(_pool.TryReadFlight(0, out var corrected, out _, out _), Is.True);
            Assert.That(Vector3.Angle(ray.direction, corrected.direction), Is.InRange(4.73f, 5.01f));
            Assert.That(corrected.direction.x, Is.Positive, "The actual bolt turns toward the exposed rim.");
            Assert.That(Vector3.Angle(corrected.direction, body.center-ray.origin), Is.GreaterThan(.5f),
                "It does not snap onto the target centre; whether a borderline small bolt lands belongs to the sweep.");
            _pool.Simulate(1f / 120f);
            Assert.That(_pool.TryReadFlight(0, out var after, out _, out _), Is.True);
            Assert.That(Vector3.Angle(corrected.direction, after.direction), Is.LessThan(.01f),
                "No second target adjustment after launch.");
            _pool.ClearProjectiles();

            var far = new Ray(body.center - new Vector3(body.extents.x + .26f, 0f, 12.35f), Vector3.forward);
            Launch(far, range: 30f);
            Assert.That(_pool.ReadMagneticBend(0), Is.Zero, "A long flight does not extend the 12m capture.");
        }

        [Test]
        public void SplitterMagneticBranchesAcquireFromTheirOwnLaunchDirections()
        {
            var profile = new ProjectileBallistics(WeaponId.Directive, 1, 0, 0, 0, 0, 0, 0, 0,
                splitDistance: 2f, magneticGuidance: 1f, magneticTier: WeaponModTier.II);
            var ray = new Ray(_target.Body.bounds.center - Vector3.forward * 10, Vector3.forward);
            Assert.That(_pool.TryLaunchVolley(ray, Vector3.up, Vector3.zero, 30f, 1f, 20f, .02f, 20f,
                Physics.DefaultRaycastLayers, false, false, profile, 1, 0, 0, 0), Is.True);
            Assert.That(_pool.ReadMagneticBend(0), Is.Zero, "Direct shot keeps the original aim.");
            for (int i = 0; i < 30 && _pool.ActiveCount < 3; ++i) _pool.Simulate(1f / 120f);
            for (int i = 1; i < 3; ++i)
            {
                Assert.That(_pool.ReadMagneticBend(i), Is.Positive, "Each off-axis fork can use its own guidance.");
                Assert.That(_pool.TryReadProjectile(i, out _, out _, out var damage, out _), Is.True);
                Assert.That(damage, Is.EqualTo(20f * TemporalProjectileEmitter.SmartAmmoDamage * .55f).Within(.0001f),
                    "The launch discount is not charged a second time.");
            }
        }


        private void Launch(Ray ray, int pellets = 1, float range = 30f, float guidance = 1f)
        {
            var profile = new ProjectileBallistics(WeaponId.Directive, 1, 0, 0f, 0f, 0f, 0f, 0f, 0f,
                magneticGuidance: guidance);
            Assert.That(_pool.TryLaunchVolley(ray, Vector3.up, Vector3.zero, 30f, 1f, range, .02f, 14f,
                Physics.DefaultRaycastLayers, false, false, profile, pellets, 0f, 0f, 0f), Is.True);
        }
    }
}
#endif
