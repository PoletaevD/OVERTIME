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
    public sealed class EnforcerLoadoutTests
    {
        [UnityTest]
        public IEnumerator ChargeUsesHostilePoolArcsRewindsAndSplashesOnlyWithinVisibleRadius()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var pool = Object.FindAnyObjectByType<SectorRoute>().EnemyProjectiles;
            var player = director.ControlledPlayer;
            player.enabled = false;
            director.ExecutorTestInvulnerable = false;
            var charge = Resources.Load<WeaponDefinition>("ARC Armory/ARC-06 Restructuring");
            var origin = new Vector3(150, 100, 150);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = origin + Vector3.forward * 5f;
            wall.transform.localScale = new Vector3(6, 8, .2f);
            var owner = new GameObject("shield test shooter");
            try
            {
                foreach (bool covered in new[] {true, false})
                {
                    player.PlaceAt(origin + new Vector3(1, -.2f, covered ? 5.55f : 4.25f), Quaternion.identity);
                    Physics.SyncTransforms();
                    int hp = player.Combat.Health.Current;
                    pool.ResetState();
                    Assert.That(pool.TryLaunchGuard(new Ray(origin, Vector3.forward), 12f, 2f, .13f, 15, charge, owner.transform));
                    Assert.That(pool.ActiveCount, Is.EqualTo(1));
                    pool.Capture(2);
                    const float dt = 1f/120f;
                    for (int i=0;i<24;i++) pool.Simulate(dt);
                    var root = pool.GetComponentsInChildren<LineRenderer>(false).First(r => r.GetComponent<MeshFilter>() != null).transform;
                    var first = root.position;
                    Assert.That(first.y, Is.LessThan(origin.y-.1f));
                    pool.Restore(2);
                    for (int i=0;i<24;i++) pool.Simulate(dt);
                    Assert.That(Vector3.Distance(first,root.position), Is.LessThan(.0001f));
                    for (int i=0;i<100;i++) pool.Simulate(dt);
                    Assert.That(pool.ActiveCount, Is.Zero);
                    int damage = hp-player.Combat.Health.Current;
                    if (covered) Assert.That(damage, Is.Zero);
                    else Assert.That(damage, Is.InRange(1,15));
                }
            }
            finally
            {
                Object.Destroy(wall);
                Object.Destroy(owner);
            }
        }

        [UnityTest]
        public IEnumerator CampaignSeatsKeepCountAndRollShieldLoadoutsByDeck()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var route = Object.FindAnyObjectByType<SectorRoute>();
            Assert.That(route.Current.Enemies.All(e => e.Kind != SecurityEnemyKind.Enforcer));
            var room = AssetDatabase.LoadAssetAtPath<RoomDefinition>("Assets/Prefabs/Security Route/Rooms/Cargo Inspection.asset");
            var variant = System.Array.FindIndex(room.Variants, v => v.Markers.Any(i => room.Prefab.Markers[i].Enemy.Kind == SecurityEnemyKind.Enforcer));
            Assert.That(variant, Is.GreaterThanOrEqualTo(0));
            int[] shields = new int[3], alternatives = new int[3];
            for (int deck = 1; deck <= 2; deck++)
            for (int seed = 0; seed < 8; seed++)
            {
                var node = new RouteNode(4, 3, room, variant, RoomReward.None, deck);
                var clone = Object.Instantiate(room.Prefab, Vector3.up * 100f, Quaternion.identity);
                var actors = clone.Prepare(node, director, route.EnemyProjectiles, seed).OfType<SecurityEnemy>().ToArray();
                var slots = room.Variants[variant].Markers;
                Assert.That(actors.Length, Is.EqualTo(slots.Length));
                for (int i = 0; i < slots.Length; i++)
                {
                    if (room.Prefab.Markers[slots[i]].Enemy.Kind != SecurityEnemyKind.Enforcer) continue;
                    shields[deck]++;
                    if (actors[i].Kind == SecurityEnemyKind.Guard)
                    {
                        Assert.That(deck, Is.EqualTo(1));
                        alternatives[deck]++;
                        continue;
                    }
                    var rig = actors[i].GetComponent<ComplianceEnforcerRig>();
                    Assert.That(rig, Is.Not.Null);
                    if (rig.Weapon.Id == WeaponId.Restructuring)
                    {
                        Assert.That(deck, Is.EqualTo(2));
                        Assert.That(rig.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.transform.parent.name == "ARC-06 shield launcher"));
                        alternatives[deck]++;
                    }
                    else Assert.That(rig.Weapon.Id, Is.EqualTo(WeaponId.Termination));
                }
                Object.Destroy(clone.gameObject);
                yield return null;
            }
            for (int deck = 1; deck <= 2; deck++)
                Assert.That(alternatives[deck], Is.InRange(1, shields[deck]-1), $"Deck {deck} should have both outcomes; saw {alternatives[deck]} of {shields[deck]}");
        }
    }
}
#endif
