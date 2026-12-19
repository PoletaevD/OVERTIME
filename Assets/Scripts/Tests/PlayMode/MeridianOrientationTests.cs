using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class MeridianOrientationTests
    {
        [UnityTest]
        public IEnumerator PracticeCanBeResetAndItsDoorStartsAFreshCampaignWithoutTraining()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.TitleScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Title));
            shell.Choose(3);
            shell.Accept();
            yield return Arrive(shell, MeridianShell.RunScene);
            var practice = Object.FindAnyObjectByType<SectorRoute>();
            var owner = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            owner.enabled = false;
            AssertQuiet(practice);
            var fresh = practice.Weapon.Magazine;
            var freshReserve = practice.Weapon.Reserve;
            var health = owner.Combat.Health.Current;
            Assert.That(fresh, Is.Positive);
            Assert.That(practice.Orientation.CanDepart, Is.False);

            ExhaustSome(practice, director);
            director.Advance(.05d, Interact());
            Assert.That(practice.Orientation, Is.Not.Null);
            shell = Object.FindAnyObjectByType<MeridianShell>();
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Closed), "Interact away from the door must not skip the room.");
            shell.Cancel();
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Paused));
            shell.Choose(3);
            shell.Accept();
            Assert.That(shell.Page, Is.EqualTo(MeridianShell.Sheet.Leave));
            shell.Choose(1);
            shell.Accept();
            yield return Arrive(shell, MeridianShell.RunScene);

            practice = Object.FindAnyObjectByType<SectorRoute>();
            owner = Object.FindAnyObjectByType<PlaygroundPlayer>();
            director = Object.FindAnyObjectByType<TemporalDirector>();
            owner.enabled = false;
            AssertQuiet(practice);
            Assert.That(practice.Weapon.Magazine, Is.EqualTo(fresh));
            Assert.That(practice.Weapon.Reserve, Is.EqualTo(freshReserve));
            Assert.That(director.Energy.Current, Is.EqualTo(director.Energy.Maximum).Within(.0001f));
            ExhaustSome(practice, director);

            var room = practice.ActiveRoom;
            var exit = room.Exit.position;
            var local = room.transform.InverseTransformPoint(exit);
            local.y = room.EntryHeight;
            owner.PlaceAt(room.transform.TransformPoint(local - Vector3.forward * .9f), room.transform.rotation);
            Physics.SyncTransforms();
            Assert.That(practice.Orientation.CanDepart, Is.True);
            shell = Object.FindAnyObjectByType<MeridianShell>();
            director.Advance(.05d, Interact());
            yield return Arrive(shell, MeridianShell.RunScene);

            var campaign = Object.FindAnyObjectByType<SectorRoute>();
            owner = Object.FindAnyObjectByType<PlaygroundPlayer>();
            director = Object.FindAnyObjectByType<TemporalDirector>();
            Assert.That(campaign.Orientation, Is.Null);
            Assert.That(campaign.RoomCount, Is.EqualTo(18));
            Assert.That(campaign.RoomIndex, Is.Zero);
            Assert.That(campaign.CurrentNode.Room.Id, Is.EqualTo("checkpoint"));
            Assert.That(campaign.Weapon.Magazine, Is.EqualTo(fresh));
            Assert.That(campaign.Weapon.Reserve, Is.EqualTo(freshReserve));
            Assert.That(director.Energy.Current, Is.EqualTo(director.Energy.Maximum).Within(.0001f));
            Assert.That(owner.Combat.Health.Current, Is.EqualTo(health));
            Assert.That(campaign.EnemiesDefeated, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ProofStampRearmsAndTracksRecordedContactInBothDirections()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.TitleScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            shell.Choose(3);
            shell.Accept();
            yield return Arrive(shell, MeridianShell.RunScene);

            var seal = Object.FindAnyObjectByType<PracticeSeal>();
            var body = seal.GetComponentsInChildren<Collider>().Single() as BoxCollider;
            Assert.That(body, Is.Not.Null);
            Assert.That(body.size, Is.EqualTo(new Vector3(1.04f, 1.04f, .22f)));
            var surfaces = seal.GetComponentsInChildren<MeshRenderer>();
            Assert.That(surfaces.Select(surface => surface.sharedMaterial).Distinct().Count(), Is.EqualTo(1));
            var stamp = surfaces.Single(surface => surface.name == "Proof / verified");
            Assert.That(stamp.enabled, Is.False);
            seal.Capture(0);
            seal.Hit(body, 0, false, out _);
            Assert.That(seal.Witnessed, Is.False);
            seal.Hit(body, 12, true, out var weak);
            Assert.That(weak && stamp.enabled, Is.True, "A hit must read on the same frame, including reduced motion.");
            seal.Capture(1);
            seal.Simulate(.89f);
            Assert.That(stamp.enabled, Is.False);
            seal.Restore(1);
            Assert.That(stamp.enabled, Is.True);
            seal.Restore(0);
            Assert.That(stamp.enabled, Is.False);
            Assert.That(seal.Witnessed, Is.True, "World history rewinds the stamp, not the operator's lesson.");
        }

        [Test]
        public void MeterCompletionRequiresBothIndependentClocks()
        {
            Assert.That(MeridianOrientation.DemonstratesTimeDeskMode(TemporalMode.Reset, -.2d, -.199d, true, true), Is.False);
            Assert.That(MeridianOrientation.DemonstratesTimeDeskMode(TemporalMode.Override, .07d, -.2d, false, true), Is.True);
            Assert.That(MeridianOrientation.DemonstratesTimeDeskMode(TemporalMode.Recall, -.2d, .07d, true, true), Is.False);
            Assert.That(MeridianOrientation.DemonstratesTimeDeskMode(TemporalMode.BulletTime, .32d, .08d, false, false), Is.True);
            Assert.That(MeridianOrientation.DemonstratesTimeDeskMode(TemporalMode.BulletTime, .32d, .21d, false, false), Is.False);
        }

        [UnityTest]
        public IEnumerator LiveClocksRecognizeAllFourModesWithoutGatingTheDoor()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.TitleScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            shell.Choose(3);
            shell.Accept();
            yield return Arrive(shell, MeridianShell.RunScene);
            var practice = Object.FindAnyObjectByType<SectorRoute>();
            var owner = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            owner.enabled = false;
            var room = practice.ActiveRoom.transform;
            var kiosk = room.Cast<Transform>().Single(child => child.name == "MERIDIAN / CHRONOMETRY DESK");
            Assert.That(kiosk.GetComponentsInChildren<Collider>(), Is.Empty, "The hall owns both shape-matched colliders.");
            Physics.SyncTransforms();
            var clocks = room.GetComponentsInChildren<BoxCollider>();
            var plinth = clocks.Single(col => col.name == "Concourse / clock plinth");
            var head = clocks.Single(col => col.name == "Concourse / clock head");
            foreach (var piece in new[] { plinth, head })
            {
                Assert.That(piece.transform.localPosition.x - piece.size.x * .5f, Is.GreaterThan(.94f), "No projection into the centre aisle.");
                Assert.That(piece.transform.localPosition.z, Is.EqualTo(18f));
                Assert.That(piece.size.z, Is.EqualTo(.42f));
            }

            Assert.That(plinth.size.x, Is.EqualTo(2.7f));
            Assert.That(head.size.x, Is.LessThan(plinth.size.x));
            Assert.That(head.transform.localPosition.y - head.size.y * .5f, Is.EqualTo(plinth.size.y).Within(.0001f));
            var faceAssembly = kiosk.Cast<Transform>().Single(child => child.name == "Chronometry / raised head");
            Assert.That(faceAssembly.localPosition.y, Is.GreaterThan(.70f));
            var bounds = faceAssembly.GetComponentsInChildren<MeshRenderer>().Single(part => part.name == "Chronometry / twin instrument case").bounds;
            Assert.That(bounds.max.y, Is.EqualTo(head.bounds.max.y).Within(.002f));
            Assert.That(bounds.min.y, Is.EqualTo(head.bounds.min.y).Within(.002f));
            var face = kiosk.GetComponentsInChildren<TextMeshPro>();
            var legends = new[] { "RESET", "OVERRIDE", "RECALL", "BULLET TIME" };
            CollectionAssert.IsSubsetOf(legends.Concat(new[] { "OPERATOR", "WORLD" }), face.Select(mark => mark.text));
            foreach (var mark in face)
            {
                Assert.That(mark.transform.localPosition.z, Is.InRange(-.21f, -.134f));
                Assert.That(mark.transform.localPosition.y, Is.InRange(0f, 1.4f));
            }

            var parts = kiosk.GetComponentsInChildren<MeshRenderer>().Where(item => !item.TryGetComponent<TextMeshPro>(out _)).ToArray();
            Assert.That(parts.Length, Is.LessThanOrEqualTo(8), "One pedestal, one case batch, two hands and four meters.");
            var lamps = legends.Select(legend => parts.Single(item => item.name == legend + " certification")).ToArray();
            Assert.That(lamps.Any(item => item.enabled), Is.False);
            owner.PlaceAt(room.TransformPoint(new Vector3(0, .89f, 16.8f)), room.rotation);
            Assert.That(practice.Orientation.TimeDeskHint(), Is.Null, "The central aisle stays a bypass.");
            owner.PlaceAt(room.TransformPoint(new Vector3(2.4f,.89f,16.8f)), room.rotation);
            Physics.SyncTransforms();
            var desk = practice.Orientation;
            Assert.That(desk.TimeDeskComplete, Is.False);
            foreach (var mode in new[] { TemporalMode.Reset, TemporalMode.Override, TemporalMode.Recall, TemporalMode.BulletTime })
            {
                director.Energy.Recharge();
                for (int tick=0;tick<150;tick++) director.Advance(.02d,default);
                var hold = new TemporalSelection();
                hold.Press(mode);
                var input = new TemporalInput(Vector2.zero, Vector2.zero, false, false, false, hold);
                for (int tick=0;tick<47;tick++)
                {
                    director.Advance(.02d,input);
                    Assert.That(desk.TimeDeskHint(), Is.Not.Null);
                }
                var lamp = lamps[(int)mode - 1];
                Assert.That(lamp.enabled, Is.True);
                Assert.That(lamp.transform.localScale.x, Is.EqualTo(1f).Within(.0001f));
                Assert.That(lamps.Count(item => item.enabled), Is.EqualTo((int)mode));
                hold.Release(mode);
                director.Advance(.02d,new TemporalInput(Vector2.zero,Vector2.zero,false,false,false,hold));
                desk.TimeDeskHint();
                yield return null;
            }
            Assert.That(desk.TimeDeskComplete, Is.True);
            Assert.That(lamps.All(item => item.enabled), Is.True);
        }

        private static void AssertQuiet(SectorRoute practice)
        {
            Assert.That(practice.Orientation, Is.Not.Null);
            Assert.That(practice.RoomCount, Is.EqualTo(1));
            Assert.That(practice.RoomIndex, Is.Zero);
            Assert.That(practice.CurrentNode.Room.Id, Is.EqualTo("orientation"));
            Assert.That(practice.Current.Enemies, Is.Empty);
            Assert.That(practice.ActiveRoom.Punch, Is.Null);
            Assert.That(practice.Elapsed, Is.Zero);
        }

        private static void ExhaustSome(SectorRoute route, TemporalDirector director)
        {
            int before = route.Weapon.Magazine;
            var shoot = new TemporalInput(Vector2.zero, Vector2.zero, false, false, true, default, fireHeld: true);
            director.Advance(.05d, shoot);
            Assert.That(route.Weapon.Magazine, Is.EqualTo(before - 1), "Practice must permit real input.");
            director.Energy.Spend(17d);
            Assert.That(director.Energy.Current, Is.LessThan(director.Energy.Maximum));
        }

        private static TemporalInput Interact() =>
            new(Vector2.zero, Vector2.zero, false, false, false, default, interactPressed: true);

        private static IEnumerator Arrive(MeridianShell from, string expected)
        {
            var deadline = Time.realtimeSinceStartup + 25f;
            while (from != null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(from == null, Is.True, "Menu transition did not load a new scene instance.");
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(expected));
        }
    }
}
