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
        public IEnumerator LiveHumanoidShotsMatchTheVisibleHeadTorsoAndBothPairsOfLimbs()
        {
            var enemy = Enemy("Security Unit", s_origin, Quaternion.identity);
            enemy.Present(new TemporalTimeline(.03f), TemporalMode.Normal, false);
            var rig = enemy.GetComponentInChildren<Animator>(true);
            Vector3 Bone(HumanBodyBones id) => rig.GetBoneTransform(id).position;
            var up = enemy.transform.up;
            var forward = enemy.transform.forward;
            var right = enemy.transform.right;
            var count = 0;
            var region = HitRegion.None;
            _director.DamageConfirmed += (target, point, damage, weak, tint) =>
            {
                if (ReferenceEquals(enemy, target)) { count++; region = damage.Region; }
            };
            var cases = new[] {
                ("torso", Bone(HumanBodyBones.Spine), forward, 14),
                ("head", Bone(HumanBodyBones.Head) + up * .07f, forward, 30),
                ("left arm", (Bone(HumanBodyBones.LeftUpperArm) + Bone(HumanBodyBones.LeftLowerArm)) * .5f, right, 6),
                ("right arm", (Bone(HumanBodyBones.RightUpperArm) + Bone(HumanBodyBones.RightLowerArm)) * .5f, -right, 6),
                ("left leg", (Bone(HumanBodyBones.LeftLowerLeg) + Bone(HumanBodyBones.LeftFoot)) * .5f, forward, 6),
                ("right leg", (Bone(HumanBodyBones.RightLowerLeg) + Bone(HumanBodyBones.RightFoot)) * .5f, forward, 6)
            };
            foreach (var (zone, point, direction, expected) in cases)
            {
                var before = count;
                Assert.That(Fire(enemy, point, direction, 20), Is.EqualTo(expected), zone);
                Assert.That(region, Is.EqualTo(zone == "head" ? HitRegion.Head : zone == "torso" ? HitRegion.Body :
                    zone.Contains("arm") ? HitRegion.Arm : HitRegion.Leg));
                Assert.That(count - before, Is.EqualTo(1), $"{zone}: a shot must apply once");
            }
            Assert.That(System.Array.Exists(Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None),
                label => label.name == "Impact Readout" && label.text == "HEAD 30"), Is.True, "Visible HUD confirms headshot");
            yield return null;
        }

        [UnityTest]
        public IEnumerator WeaponTriggerMatchesCardForBodyAndKeepsRobotDamageUnscaled()
        {
            var enemy = Enemy("Security Unit", s_origin, Quaternion.identity);
            enemy.Present(new TemporalTimeline(.03f), TemporalMode.Normal, false);
            var drone = Enemy("Surveillance Drone", s_origin + Vector3.right * 5, Quaternion.identity);
            foreach (var id in new[] { WeaponId.Directive, WeaponId.Compliance })
            {
                Assert.That(_route.DebugLootWeapon(id, WeaponRarity.Common, 0, 917, true), Is.True);
                var gun = _route.Weapon;
                var pool = _director.PlayerProjectiles;
                var item = gun.Instance(gun.ActiveSlot);
                foreach (var target in new[] { enemy, drone })
                {
                    var aim = target == drone ? drone.Body.bounds.center :
                        enemy.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Spine).position;
                    var ray = new Ray(aim - Vector3.forward * 2.4f, Vector3.forward);
                    gun.Simulate(1d, false, false, true, ray, Vector3.up, pool);
                    var hp = target.Health.PreciseCurrent;
                    var ammo = gun.Magazine;
                    gun.Simulate(TemporalTimeline.TickDuration, true, false, true, ray, Vector3.up, pool, fireHeld: true);
                    Assert.That(gun.Magazine, Is.EqualTo(ammo - 1), id + ": real accepted trigger");
                    for (int i = 0; i < 180 && pool.ActiveCount > 0; i++) pool.Simulate((float)TemporalTimeline.TickDuration);
                    var expected = target == enemy ? gun.CompareDirect(item) : Mathf.RoundToInt(gun.BaseDamage(item.Definition));
                    Assert.That(hp - target.Health.PreciseCurrent, Is.EqualTo(expected), id + ": " + target.Kind);
                    target.Health.RestorePrecise(hp);
                }
            }
            yield return null;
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
                Assert.That(rear, Is.EqualTo(Mathf.RoundToInt(14f * (1f + .25f * rank))), $"rear rank {rank}");
                Assert.That(front, Is.EqualTo(14), $"front rank {rank}");
                Assert.That(side, Is.EqualTo(6), $"side rank {rank}: the near arm occludes the torso and gets no rear bonus");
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
            Assert.That(Fire(body, target, incoming, 20), Is.EqualTo(24f));
            Assert.That(_director.DamageTarget(body, body.Body, 20f, out _, true, target).Amount, Is.EqualTo(20));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DelayedPhysicalEchoUsesTheVisibleHeadWithoutCollectingTheRearPerk()
        {
            _director.ControlledPlayer.PlaceAt(s_origin, Quaternion.identity);
            _director.SealHistory();
            var aim = _director.ReadArcPose(ArcProfile.LookbackTicks).Aim;
            var target = Enemy("Security Unit", aim.GetPoint(3), Quaternion.LookRotation(aim.direction));
            var head = target.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);
            target.transform.position += aim.GetPoint(3) - (head.position + target.transform.up * .07f);
            var perks = _route.Progression.Build;
            for (int i = 0; i < 3; i++) Assert.That(perks.Acquire(perks.CatalogDefinition(UpgradeId.RearOffice)), Is.True);
            var pool = _director.PlayerProjectiles;
            var profile = new ProjectileBallistics(WeaponId.Overtime, 1, 0, 0, 0, 0, 0, 0, 0);
            var hp = target.Health.PreciseCurrent;
            Assert.That(pool.TryLaunchVolley(new Ray(aim.origin, -aim.direction), Vector3.up, Vector3.zero,
                50f, 2f, 8f, .013f, 20f, Physics.DefaultRaycastLayers, false, false, profile, 1, 0, 0, 0), Is.True);
            for (int i = 0; i < 190 && pool.ActiveCount != 0; i++) pool.SimulateArc((float)TemporalTimeline.TickDuration);
            Assert.That(hp - target.Health.PreciseCurrent, Is.EqualTo(Mathf.RoundToInt(20f * ArcProfile.EchoSecondary * 1.5f)));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ShotZonesFollowDeploymentAndDoNotFillEmptySpaceInTheOldHull()
        {
            var enemy = Enemy("Security Unit", s_origin, Quaternion.identity);
            enemy.Present(new TemporalTimeline(.03f), TemporalMode.Normal, false);
            var head = enemy.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * .07f;
            var hull = (BoxCollider)enemy.Body;
            var corner = hull.transform.TransformPoint(hull.center + Vector3.Scale(hull.size, new Vector3(.46f, -.39f, 0f)));
            Assert.That(hull.bounds.Contains(corner), Is.True);
            Assert.That(Fire(enemy, corner, Vector3.forward, 20), Is.Zero, "A near miss inside the old box is still a miss");
            enemy.SetEncounterReady(false);
            Assert.That(Fire(enemy, head, Vector3.forward, 20), Is.Zero);
            enemy.SetEncounterReady(true);
            Assert.That(Fire(enemy, head, Vector3.forward, 20), Is.EqualTo(30));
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
            var rig = target.GetComponentInChildren<Animator>(true);
            var leg = Vector3.Lerp(rig.GetBoneTransform(HumanBodyBones.RightLowerLeg).position,
                rig.GetBoneTransform(HumanBodyBones.RightFoot).position, .5f);
            Assert.That(Fire(target, leg, -target.transform.right, 20), Is.EqualTo(6), "Exposed enforcer leg at the side");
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
