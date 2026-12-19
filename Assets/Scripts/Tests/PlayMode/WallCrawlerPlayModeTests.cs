using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class WallCrawlerPlayModeTests
    {
        [UnityTest]
        public IEnumerator CeilingSpawnPursuesHiddenPlayerThenStrikesAndRewinds()
        {
            yield return SceneManager.LoadSceneAsync("WallCrawler Playground", LoadSceneMode.Single);
            yield return null;

            var actor = Object.FindAnyObjectByType<SecurityEnemy>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            player.enabled = false;
            director.RequestRestart();
            director.Advance(0d, default);
            Physics.SyncTransforms();

            Assert.That(actor.Kind, Is.EqualTo(SecurityEnemyKind.WallCrawler));
            Assert.That(actor.transform.up.y, Is.LessThan(-0.95f));
            var initial = actor.transform.position;
            var hiddenTravel = 0f;
            var legAnimated = false;
            var limb = actor.GetComponentsInChildren<Transform>().First(part => part.name == "Foot_Contact_L_Front");
            var firstPose = actor.transform.InverseTransformPoint(limb.position);
            var sawWindup = false;
            var normal = Command(TemporalMode.Normal);
            for (var tick = 0; tick < 650 && actor.Attacks == 0; tick++)
            {
                var before = actor.transform.position;
                director.Advance(TemporalTimeline.TickDuration, normal);
                if (!actor.SeesPlayer)
                {
                    hiddenTravel += Vector3.Distance(before, actor.transform.position);
                }
                if (actor.State == SecurityEnemyState.Moving)
                {
                    legAnimated |= Vector3.Distance(actor.transform.InverseTransformPoint(limb.position), firstPose) > 0.10f;
                }
                if (actor.State == SecurityEnemyState.Aiming)
                {
                    sawWindup = true;
                    Assert.That(player.Combat.Health.Current, Is.EqualTo(100));
                }
            }

            Assert.That(Vector3.Distance(actor.transform.position, initial), Is.GreaterThan(5f));
            Assert.That(hiddenTravel, Is.GreaterThan(0.5f));
            Assert.That(legAnimated, Is.True);
            Assert.That(sawWindup, Is.True, $"Crawler ended at {actor.transform.position} with up {actor.transform.up}.");
            Assert.That(actor.Attacks, Is.EqualTo(1));
            Assert.That(player.Combat.Health.Current, Is.EqualTo(82));
            Assert.That(actor.GetComponentsInChildren<LineRenderer>().Count(line => line.enabled), Is.EqualTo(9));

            var rewind = Command(TemporalMode.Reset);
            for (var tick = 0; tick < 24; tick++)
            {
                director.Advance(TemporalTimeline.TickDuration, rewind);
            }

            Assert.That(actor.Attacks, Is.Zero);
            Assert.That(player.Combat.Health.Current, Is.EqualTo(100));
            Assert.That(actor.GetComponentsInChildren<LineRenderer>().Any(line => line.enabled), Is.False);
        }

        [UnityTest]
        public IEnumerator CoverInterruptsMeleeDamageDuringWindup()
        {
            yield return SceneManager.LoadSceneAsync("WallCrawler Playground", LoadSceneMode.Single);
            yield return null;

            var actor = Object.FindAnyObjectByType<SecurityEnemy>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            player.enabled = false;
            director.RequestRestart();
            director.Advance(0d, default);
            var normal = Command(TemporalMode.Normal);
            for (var tick = 0; tick < 650 && actor.State != SecurityEnemyState.Aiming; tick++)
            {
                director.Advance(TemporalTimeline.TickDuration, normal);
            }

            Assert.That(actor.State, Is.EqualTo(SecurityEnemyState.Aiming));
            var cover = new GameObject("Melee obstruction");
            try
            {
                var center = player.Capsule.transform.TransformPoint(player.Capsule.center);
                var contact = player.Capsule.ClosestPoint(actor.AttackOrigin);
                cover.transform.position = Vector3.Lerp(actor.AttackOrigin, contact, 0.5f);
                cover.transform.rotation = Quaternion.LookRotation(center - actor.AttackOrigin);
                cover.AddComponent<BoxCollider>().size = new Vector3(1.3f, 1.3f, 0.055f);
                Physics.SyncTransforms();

                for (var tick = 0; tick < 60 && actor.Attacks == 0; tick++)
                {
                    director.Advance(TemporalTimeline.TickDuration, normal);
                }

                Assert.That(actor.Attacks, Is.EqualTo(1));
                Assert.That(player.Combat.Health.Current, Is.EqualTo(100));
                Assert.That(actor.GetComponentsInChildren<LineRenderer>().Count(line => line.enabled), Is.EqualTo(2));
            }
            finally
            {
                Object.Destroy(cover);
            }
        }

        private static TemporalInput Command(TemporalMode mode)
        {
            var selection = new TemporalSelection();
            selection.Press(mode);
            return new TemporalInput(default, default, false, false, false, selection);
        }
    }
}

