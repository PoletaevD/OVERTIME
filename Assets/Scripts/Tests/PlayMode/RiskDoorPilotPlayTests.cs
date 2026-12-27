#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class RiskDoorPilotPlayTests
    {
        private const string Flag = "OVERTIME_RISK_DOORS";
        private const double Tick = 1d / 120d;
        private string _original;
        private SectorRoute _route;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;

        [SetUp]
        public void Enable() { _original = Environment.GetEnvironmentVariable(Flag); Environment.SetEnvironmentVariable(Flag, "1"); }
        [TearDown]
        public void Restore() => Environment.SetEnvironmentVariable(Flag, _original);

        [UnityTest]
        public IEnumerator ChoosingMedicalSpawnsPhysicalKitThatHealsOnlyOnContact()
        {
            yield return EnterRiskDoor(RiskDoorReward.Medical);
            var health = _player.Combat.Health;
            health.Restore(21);
            Assert.That(_route.DebugClearRoom(), Is.True);
            Assert.That(health.Current, Is.EqualTo(21), "No automatic healing on clear.");
            var kit = _route.ActiveRoom.transform.Cast<Transform>().Single(x => x.name == "Risk Route Medkit");
            Assert.That(kit.gameObject.activeSelf, Is.True);
            Assert.That(RiskGuns(), Is.Empty);
            Place(kit.position + Vector3.up * .37f);
            _director.Advance(0d, default);
            Assert.That(health.Current, Is.EqualTo(71));
            Assert.That(kit.gameObject.activeSelf, Is.False);
            health.Restore(21);
            _director.Advance(0d, default);
            Assert.That(health.Current, Is.EqualTo(21), "The paid pickup cannot pay again.");
            Assert.That(_route.ActiveRoom.transform.Cast<Transform>().Count(x => x.name == "Risk Route Medkit"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ChoosingHardSpawnsOneRealRareGunAndNoBranchMedkit()
        {
            yield return EnterRiskDoor(RiskDoorReward.RareWeapon);
            Assert.That(RiskGuns(), Is.Empty);
            Assert.That(_route.DebugClearRoom(), Is.True);
            var gun = RiskGuns().Single();
            Assert.That(gun.Rarity, Is.EqualTo(WeaponRarity.Rare));
            Assert.That(gun.Affixes.Count, Is.Positive);
            Assert.That(_route.ActiveRoom.transform.Find("Risk Route Medkit"), Is.Null);
            Assert.That(_route.ActiveRoom.transform.Cast<Transform>().Any(x => x.name == gun.Definition.DisplayName), Is.True);
            _director.Advance(0d, default);
            Assert.That(RiskGuns().Single(), Is.SameAs(gun));
        }

        [UnityTest]
        public IEnumerator OptOutDoesNotStampDoorsOrChangeRoute()
        {
            Environment.SetEnvironmentVariable(Flag, null);
            yield return OpenShift();
            var route = _route.Plan;
            var marked = Enumerable.Range(0, route.Count).SelectMany(route.At)
                .Where(n => n.RiskReward != RiskDoorReward.None);
            Assert.That(marked, Is.Empty);
            var pilot = route.WithRiskDoorPilot();
            var fork = Fork(pilot);
            for (int i = 0; i < route.Count; i++)
            {
                if (i == fork) continue;
                Assert.That(pilot.At(i), Is.SameAs(route.At(i)), "Other rooms and bosses must stay untouched.");
            }
        }

        private IEnumerator OpenShift()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.TitleScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            Assert.That(shell.Selection, Is.Zero);
            shell.Accept();
            var end = Time.realtimeSinceStartup + 25f;
            while (shell != null && Time.realtimeSinceStartup < end) yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(MeridianShell.RunScene));
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
        }

        private IEnumerator EnterRiskDoor(RiskDoorReward reward)
        {
            yield return OpenShift();
            var fork = Fork(_route.Plan);
            var branches = _route.Plan.At(fork).ToArray();
            Assert.That(branches.Length, Is.EqualTo(2));
            var easy = branches.Single(n => n.RiskReward == RiskDoorReward.Medical);
            var hard = branches.Single(n => n.RiskReward == RiskDoorReward.RareWeapon);
            Assert.That(hard.Room.Variants[hard.Variant].Markers.Length, Is.GreaterThan(easy.Room.Variants[easy.Variant].Markers.Length));
            Assert.That(hard.Room.Threat(hard.Variant) - easy.Room.Threat(easy.Variant), Is.GreaterThanOrEqualTo(1.5f));
            Assert.That(hard.Id, Is.Not.EqualTo(easy.Id));
            var chosen = Array.FindIndex(branches, node => node.RiskReward == reward);
            if (fork != 1)
            {
                Assert.That(_route.DebugTravelCampaign(fork - 1, 0), Is.True);
                var deadline = Time.realtimeSinceStartup + 10f;
                while (_route.Transferring && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(_route.Transferring, Is.False);
            }

            var room = _route.ActiveRoom;
            var bounds = room.Encounter.CombatZone.bounds;
            Place(new Vector3(bounds.center.x, room.transform.position.y + .89f, bounds.min.z + .55f));
            _director.Advance(.05d, default);
            Assert.That(_route.DebugClearRoom(), Is.True);
            var passage = _route.Passage;
            Assert.That(passage, Is.Not.Null);
            var labels = passage.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text).ToArray();
            Assert.That(labels, Does.Contain("+50 HP MEDKIT"));
            Assert.That(labels, Does.Contain("RARE WEAPON"));
            Assert.That(labels, Does.Contain("RISK ROUTE    /    LIGHTER FIGHT"));
            Assert.That(labels, Does.Contain("RISK ROUTE    /    HEAVIER FIGHT"));
            var exit = room.Exit;
            var door = passage.CrossingPoint(chosen);
            var throat = new Vector3(exit.position.x, exit.position.y, door.z);
            Place(exit.position - exit.forward * 1.1f);
            yield return Walk(throat, true);
            Assert.That(_director.RewardSelection, Is.True);
            Assert.That(_route.ConfirmUpgrade(0), Is.True);
            yield return Walk(throat);
            yield return Walk(door);
            yield return Walk(passage.TurnPoint(chosen));
            Assert.That(passage.Selected, Is.EqualTo(chosen));
            Assert.That(passage.Select(1 - chosen, true), Is.False);
            var end = passage.DestinationSocket(chosen);
            yield return Walk(end.position + end.rotation * new Vector3(0f, .89f, 4.45f));
            Assert.That(_route.RoomIndex, Is.EqualTo(fork));
            Assert.That(_route.CurrentNode, Is.SameAs(branches[chosen]));
            Assert.That(_route.Current.Enemies.Length, Is.EqualTo(branches[chosen].Room.Variants[branches[chosen].Variant].Markers.Length));
            Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Active));
        }

        private static int Fork(RoutePlan plan) => Enumerable.Range(0, plan.Count)
            .Single(i => plan.At(i).Any(node => node.RiskReward != RiskDoorReward.None));

        private WeaponInstance[] RiskGuns()
        {
            var loot = _route.ActiveRoom.GetComponent<EncounterLoot>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var all = (IList)typeof(EncounterLoot).GetField("_guns", flags).GetValue(loot);
            return all.Cast<object>().Select(drop => (WeaponInstance)drop.GetType()
                .GetField("Instance", flags | BindingFlags.Public).GetValue(drop)).ToArray();
        }

        private void Place(Vector3 point)
        {
            _player.PlaceAt(point, Quaternion.identity);
            Physics.SyncTransforms();
        }

        private IEnumerator Walk(Vector3 point, bool stopAtDraft = false)
        {
            var offset = Vector3.ProjectOnPlane(point - _player.transform.position, Vector3.up);
            for (int frame = 0; frame < 480 && offset.magnitude > .16f; frame++)
            {
                if ((frame & 7) == 0) yield return null; // Let the actual terminal door hinges update.
                var dir = Vector3.ClampMagnitude(offset * 3f, 1f);
                _director.Advance(Tick, new TemporalInput(new Vector2(dir.x, dir.z), default, false, false, false, default));
                if (stopAtDraft && _director.RewardSelection) yield break;
                offset = Vector3.ProjectOnPlane(point - _player.transform.position, Vector3.up);
            }
            Assert.That(offset.magnitude, Is.LessThanOrEqualTo(.16f), $"Could not reach {point}");
        }
    }
}
#endif
