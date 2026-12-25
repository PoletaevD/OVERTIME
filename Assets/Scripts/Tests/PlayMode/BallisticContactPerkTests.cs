#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class BallisticContactPerkTests
    {
        private TemporalDirector _director;
        private SectorRoute _route;
        private GameObject _fixture;
        private static readonly Vector3 s_origin = new(139f, 20f, 171f);

        [UnitySetUp]
        public IEnumerator Begin()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director.ControlledPlayer.enabled = false;
            _director.Advance(0d, default);
            _fixture = new GameObject("Detached ballistic hit regression fixture");
            Assert.That(_director.CanDamageWorld, Is.True);
        }

        [UnityTearDown]
        public IEnumerator DestroyFixture()
        {
            Object.Destroy(_fixture);
            yield return null;
        }

        private SecurityEnemy Enemy(string prefab, Vector3 at, Quaternion facing)
        {
            var template = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/Security/" + prefab + ".prefab");
            Assert.That(template, Is.Not.Null);
            var obj = Object.Instantiate(template, at, facing, _fixture.transform);
            var enemy = obj.GetComponent<SecurityEnemy>();
            enemy.BindEncounter(_director, _route.EnemyProjectiles, 773156, System.Array.Empty<Transform>(), Vector3.zero);
            enemy.Initialize(4);
            Physics.SyncTransforms();
            return enemy;
        }

        private float Fire(SecurityEnemy enemy, Vector3 target, Vector3 incoming, int baseAmount)
        {
            var hits = _director.PlayerProjectiles;
            Assert.That(hits.ActiveCount, Is.Zero);
            var direction = incoming.normalized;
            var start = target - direction * 2.4f;
            var up = Mathf.Abs(Vector3.Dot(direction, enemy.transform.up)) > .95f ? enemy.transform.right : enemy.transform.up;
            var hp = enemy.Health.PreciseCurrent;
            Assert.That(hits.TryLaunchPlayer(new Ray(start, direction), up, Vector3.zero, 72f, .18f, 4f, .013f,
                baseAmount, Physics.DefaultRaycastLayers), Is.True);
            for (var n = 0; n < 36 && hits.ActiveCount != 0; n++) hits.Simulate((float)TemporalTimeline.TickDuration);
            Assert.That(hits.ActiveCount, Is.Zero);
            var received = hp - enemy.Health.PreciseCurrent;
            enemy.Health.RestorePrecise(hp);
            return received;
        }

        [UnityTest]
        public IEnumerator ActualProjectilesUseEveryRankAndTheEnemyWallFrame()
        {
            var body = Enemy("Security Unit", s_origin, Quaternion.Euler(0f, 20f, 90f));
            var perks = _route.Progression.Build;
            var def = perks.CatalogDefinition(UpgradeId.RearOffice);
            var target = body.Body.bounds.center;
            for (var rank = 0; rank <= 3; rank++)
            {
                if (rank != 0) Assert.That(perks.Acquire(def), Is.True);
                var rear = Fire(body, target, body.transform.forward, 20);
                var front = Fire(body, target, -body.transform.forward, 20);
                var side = Fire(body, target, body.transform.right, 20);
                Assert.That(rear, Is.EqualTo(20 + 5 * rank), $"rear rank {rank}");
                Assert.That(front, Is.EqualTo(20), $"front rank {rank}");
                Assert.That(side, Is.EqualTo(20), $"side rank {rank}");
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ActualSolidCoverPrecedesRearDamageAndKnifeRetainsBase()
        {
            var body = Enemy("Security Unit", s_origin, Quaternion.identity);
            var perks = _route.Progression.Build;
            var def = perks.CatalogDefinition(UpgradeId.RearOffice);
            for (var i = 0; i < 3; i++) Assert.That(perks.Acquire(def), Is.True);
            var target = body.Body.bounds.center;
            var sheet = new GameObject("Actual solid occlusion");
            sheet.transform.SetParent(_fixture.transform);
            sheet.transform.position = target - body.transform.forward * 1.15f;
            var wall = sheet.AddComponent<BoxCollider>();
            wall.size = new Vector3(3f, 3f, .20f);
            Physics.SyncTransforms();
            var incoming = body.transform.forward;
            Assert.That(Physics.Raycast(target - incoming * 2.4f, incoming, out var first, 3f) && first.collider == wall, Is.True);
            Assert.That(Fire(body, target, incoming, 20), Is.Zero, "A real nearer wall wins");
            wall.enabled = false;
            Physics.SyncTransforms();
            Assert.That(Fire(body, target, incoming, 20), Is.EqualTo(35f));
            Assert.That(_director.DamageTarget(body, body.Body, 20f, out _, true, target).Amount, Is.EqualTo(20));
            yield return null;
        }

        [UnityTest]
        public IEnumerator FrontalShieldAbsorbsBeforeBackChannelAndExposedRearCoreStacks()
        {
            var perks = _route.Progression.Build;
            var def = perks.CatalogDefinition(UpgradeId.RearOffice);
            for (var i = 0; i < 3; i++) Assert.That(perks.Acquire(def), Is.True);
            var target = Enemy("Compliance Enforcer", s_origin, Quaternion.identity);
            Assert.That(target.SpawnShield, Is.Not.Null);
            var shieldTarget = target.SpawnShield.bounds.center;
            Assert.That(Fire(target, shieldTarget, -target.transform.forward, 20), Is.Zero);
            var core = target.transform.Find("Exposed Rear Power Cell");
            Assert.That(core, Is.Not.Null);
            var rayBack = new Ray(core.position - target.transform.forward * 2.4f, target.transform.forward);
            Assert.That(Physics.Raycast(rayBack, out var first, 3f) && first.collider.transform == core, Is.True,
                "The production weak point must be the first physical contact.");
            Assert.That(Fire(target, core.position, target.transform.forward, 20), Is.EqualTo(70f));
            yield return null;
        }
    }
}
#endif
