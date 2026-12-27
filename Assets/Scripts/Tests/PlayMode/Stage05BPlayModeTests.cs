using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class Stage05BPlayModeTests
    {
        private const string SceneName = "Security Route Stage 05B";
        private const double Tick = TemporalTimeline.TickDuration;
        private SectorRoute _route;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;

        [UnitySetUp]
        public IEnumerator OpenRoute()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
        }

        [UnityTest]
        public IEnumerator CheckpointDeploysWallCrawlerInItsFirstWave()
        {
            var room = _route.Current;
            var crawler = room.Enemies.Single(enemy => enemy.Kind == SecurityEnemyKind.WallCrawler);
            Assert.That(crawler.EncounterReady, Is.False);
            Place(_route.ActiveRoom.transform.TransformPoint(new Vector3(0f, 0.89f, 4.15f)));
            _director.Advance(0d, default);
            Assert.That(room.State, Is.EqualTo(EncounterState.Active));
            Assert.That(crawler.EncounterReady, Is.True);

            var spawn = crawler.transform.position;
            Advance(0.35f);
            Assert.That(Vector3.Distance(spawn, crawler.transform.position), Is.GreaterThan(0.5f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator OpeningCredentialPatrolIsSmallerAndUnshielded() => CheckOpeningEncounter(1, 0, 3);

        [UnityTest]
        public IEnumerator OpeningSecondaryScreeningIsSmallerAndUnshielded() => CheckOpeningEncounter(6, 1, 4);

        [UnityTest]
        [Category("HostileFlightBalance")]
        public IEnumerator CheckpointDroneBoltTravelsAtNewSpeedAndRewindsBeforeImpact()
        {
            yield return RestartOpening(1);
            _player.CameraRig.ReducedMotion = false;
            _director.ExecutorTestInvulnerable = false;
            var room = _route.Current;
            yield return WalkTo(_route.ActiveRoom.transform.TransformPoint(0f, .89f, 4.15f));
            Assert.That(room.State, Is.EqualTo(EncounterState.Active));
            var drone = room.Enemies.Single(enemy => enemy.Kind == SecurityEnemyKind.Drone);
            foreach (var enemy in room.Enemies.Where(enemy => enemy != drone))
                enemy.SetEncounterReady(false);

            var pool = _route.EnemyProjectiles;
            for (var n = 0; n < 360 && drone.Attacks == 0; n++) Frames(1);
            Assert.That(drone.SeesPlayer, Is.True);
            Assert.That(drone.Attacks, Is.EqualTo(1));
            Assert.That(pool.ActiveCount, Is.EqualTo(1));
            var bolt = pool.transform.Cast<Transform>().Single(child => child.gameObject.activeSelf);
            var launch = bolt.position;
            var healthBeforeShot = _player.Combat.Health.Current;
            Frames(6);
            var afterSixTicks = bolt.position;
            var actualSpeed = Vector3.Distance(launch, afterSixTicks) / (6f * (float)Tick);
            TestContext.WriteLine($"Checkpoint Drone bolt speed: {actualSpeed:F3} m/s");
            Assert.That(actualSpeed, Is.EqualTo(13.5f).Within(.02f));
            Assert.That(bolt.GetComponent<LineRenderer>().enabled, Is.True);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(healthBeforeShot));

            var selection = new TemporalSelection();
            selection.Press(TemporalMode.Override);
            _director.Energy.Recharge();
            var rewind = new TemporalInput(default, default, false, false, false, selection);
            for (var n = 0; n < 10 && _director.WorldTimeline.Cursor > 0 &&
                Vector3.Distance(launch, bolt.position) > .001f; n++)
                Frames(1, rewind);
            Assert.That(bolt.gameObject.activeSelf, Is.True);
            Assert.That(Vector3.Distance(launch, bolt.position), Is.LessThan(.001f));
            Frames(6);
            Assert.That(Vector3.Distance(afterSixTicks, bolt.position), Is.LessThan(.001f));

            for (var n = 0; n < 160 && _player.Combat.Health.Current == healthBeforeShot; n++) Frames(1);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(healthBeforeShot - 16), "Checkpoint damage still includes campaign scaling.");
        }

        private IEnumerator CheckOpeningEncounter(int seed, int branch, int expectedCount)
        {
            yield return RestartOpening(seed);
            var outgoing = _route.ActiveRoom;
            var room = _route.Current;
            Assert.That(_route.CurrentNode.Room.Id, Is.EqualTo("checkpoint"));
            Assert.That(_route.CurrentNode.Variant, Is.EqualTo(branch));
            Assert.That(room.State, Is.EqualTo(EncounterState.Waiting));
            yield return WalkTo(outgoing.transform.TransformPoint(0f, .89f, 4.15f));
            _director.Advance(0d, default);
            Assert.That(room.State, Is.EqualTo(EncounterState.Active));

            var originalIds = room.Enemies.Select(enemy => ((ICombatDamageable)enemy).RewardId).ToArray();
            var openingCount = room.Enemies.Length;
            var shields = room.Enemies.Count(enemy => enemy.EscalationShield > 0f);
            var enforcers = room.Enemies.Count(enemy => enemy.Kind == SecurityEnemyKind.Enforcer);
            var active = room.ActiveEnemies;
            TestContext.WriteLine($"Checkpoint seed {seed}, variant {branch}: {openingCount} total, {active} active, {shields} personal shields.");

            var wounded = room.Enemies.First(enemy => enemy.EncounterReady && enemy.EscalationShield == 0f);
            Frames(24);
            var before = wounded.Health.PreciseCurrent;
            _director.DamageTarget(wounded, wounded.Body, 4f, out _);
            Assert.That(wounded.Health.PreciseCurrent, Is.LessThan(before));
            Frames(10);
            var selection = new TemporalSelection();
            selection.Press(TemporalMode.Override);
            _director.Energy.Recharge();
            var rewind = new TemporalInput(default, default, false, false, false, selection);
            for (var n = 0; n < 60 && wounded.Health.PreciseCurrent < before; n++)
                _director.Advance(Tick, rewind);
            Assert.That(wounded.Health.PreciseCurrent, Is.EqualTo(before).Within(.001f));
            _director.Advance(0d, default);
            Assert.That(room.Enemies.Select(enemy => ((ICombatDamageable)enemy).RewardId), Is.EqualTo(originalIds));

            // Clear normal waves using combat damage; don't force release or bypass the gate.
            for (var wave = 0; wave < 6 && room.State == EncounterState.Active; wave++)
            {
                EnemyCombatFixture.DefeatReadyEnemies(_director, room);
                Frames(120);
            }
            Assert.That(room.State, Is.EqualTo(EncounterState.Cleared));
            Assert.That(room.PendingReinforcements, Is.Zero);
            Assert.That(_route.EnemiesDefeated, Is.EqualTo(openingCount));

            var passage = _route.Passage;
            Assert.That(passage, Is.Not.Null);
            var door = passage.CrossingPoint(branch);
            var turn = passage.TurnPoint(branch);
            var destination = passage.DestinationSocket(branch);
            var exit = outgoing.Exit;
            Place(exit.position - exit.forward * 1.1f);
            var throat = new Vector3(exit.position.x, exit.position.y, door.z);
            yield return WalkTo(throat, stopAtDraft: true);
            Assert.That(_director.RewardSelection, Is.True);
            Assert.That(_route.ConfirmUpgrade(0), Is.True);
            yield return WalkTo(throat);
            yield return WalkTo(door);
            yield return WalkTo(turn);
            Assert.That(passage.Selected, Is.EqualTo(branch));
            var staged = _route.GetComponentsInChildren<RoomRuntime>().Single(candidate => candidate != outgoing);
            Assert.That(staged.transform.Find("Architecture/Arrival Door").gameObject.activeSelf, Is.False);
            yield return WalkTo(destination.position + destination.rotation * new Vector3(0f, .89f, -3f));
            // The chosen office doors open in LateUpdate, not on simulated world ticks.
            yield return null;
            yield return WalkTo(destination.position + destination.rotation * new Vector3(0f, .89f, 4.45f));
            Assert.That(_route.RoomIndex, Is.EqualTo(1));
            Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Active));

            var next = _route.CurrentNode;
            var nextRoster = _route.Current.Enemies;
            var nextShieldCount = nextRoster.Count(enemy => enemy.EscalationShield > 0f);
            TestContext.WriteLine($"Next room {next.Room.Id} variant {next.Variant}: {nextRoster.Length} total, {nextShieldCount} personal shields.");
            Assert.That(nextRoster.Select(enemy => ((ICombatDamageable)enemy).RewardId), Is.EqualTo(
                next.Room.Variants[next.Variant].Markers.Select(marker => next.Id * 10000 + next.Variant * 100 + marker + 1)));
            Assert.That(nextShieldCount, Is.GreaterThan(0), "This seed proves the opening shield rule did not spill over.");

            yield return RestartOpening(seed);
            Assert.That(_route.Current.Enemies.Select(enemy => ((ICombatDamageable)enemy).RewardId), Is.EqualTo(originalIds));
            Assert.That(openingCount, Is.EqualTo(expectedCount));
            Assert.That(active, Is.EqualTo(expectedCount));
            Assert.That(shields, Is.Zero);
            Assert.That(enforcers, Is.Zero);
            Assert.That(_route.Current.Enemies.All(enemy => enemy.EscalationShield == 0f));
        }

        private IEnumerator RestartOpening(int seed)
        {
            var previous = _route;
            previous.Progression.DebugRestartWithSeed(seed);
            var deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                _route = Object.FindAnyObjectByType<SectorRoute>();
                if (_route != null && _route != previous && _route.Progression.Seed == seed) break;
            }
            Assert.That(_route, Is.Not.Null);
            Assert.That(_route, Is.Not.SameAs(previous));
            Assert.That(_route.Progression.Seed, Is.EqualTo(seed));
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = _director.ControlledPlayer;
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
            _director.ExecutorTestInvulnerable = true;
        }

        [Test]
        public void PreparingAStagedEnforcerHidesTheRigUntilDeployment()
        {
            var (definition, variant) = _route.DebugLibrary
                .SelectMany(candidate => candidate.Variants.Select((encounter, index) => (Room: candidate, Encounter: encounter, Index: index)))
                .Where(entry => entry.Encounter.Markers.Any(index => entry.Room.Prefab.Markers[index].Enemy.Kind == SecurityEnemyKind.Enforcer))
                .Select(entry => (entry.Room, entry.Index))
                .First();
            var room = Object.Instantiate(definition.Prefab, Vector3.right * 100f, Quaternion.identity);
            try
            {
                var node = new RouteNode(101, 1, definition, variant, RoomReward.None);
                room.Prepare(node, _director, _route.EnemyProjectiles, seed: 1);
                var enemy = room.Encounter.Enemies.First(actor => actor.Kind == SecurityEnemyKind.Enforcer);
                enemy.Initialize(_director.WorldTimeline.Capacity);
                var model = enemy.transform.Find("Model").gameObject;
                var shield = enemy.transform.Find("Front Shield").gameObject;
                var shotgun = enemy.transform.Find("ARC-02 Termination").gameObject;

                Assert.That(enemy.EncounterReady, Is.False);
                Assert.That(enemy.Body.enabled, Is.False);
                Assert.That(model.activeSelf || shield.activeSelf || shotgun.activeSelf, Is.False);

                enemy.SetEncounterReady(true);

                Assert.That(enemy.EncounterReady && enemy.Body.enabled, Is.True);
                Assert.That(model.activeSelf && shield.activeSelf && shotgun.activeSelf, Is.True);
                Assert.That(shield.GetComponent<Collider>().enabled, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(room.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator LeftBranchCrossesBothDecksAndFinishesOnlyAfterRegistrar()
        {
            yield return CrossCampaign(0);
        }

        [UnityTest]
        public IEnumerator RightBranchCrossesBothDecksWithBuildAndSupplies()
        {
            yield return CrossCampaign(1);
        }

        private IEnumerator CrossCampaign(int branchChoice)
        {
            Assert.That(_route.RoomCount, Is.EqualTo(18));
            int originalSeed = _route.Progression.Seed;
            Assert.That(_route.DebugLootWeapon(WeaponId.Compliance, WeaponRarity.Rare, 1 << (int)WeaponModifier.RicochetChamber, 611, true), Is.True);
            var weapon = _route.Weapon;
            var instance = weapon.Instance(weapon.ActiveSlot);
            for (var index = 0; index < _route.RoomCount - 1; index++)
            {
                var outgoing = _route.ActiveRoom;
                var room = _route.Current;
                var start = outgoing.transform.TransformPoint(new Vector3(0f, 0.89f, room.Boss != null ? 8.2f : 4.15f));
                Place(start);
                _director.Advance(0d, default);
                bool quiet = _route.CurrentNode.Room.IsQuiet;
                if (!quiet) Assert.That(room.State, Is.EqualTo(EncounterState.Active), room.RoomName);
                if (room.Boss is { } executor)
                {
                    Assert.That(index, Is.EqualTo(8));
                    Assert.That(room.Enemies, Is.Empty);
                    Assert.That(room.PendingReinforcements, Is.Zero);
                    var before = _route.EnemiesDefeated;
                    executor.DebugHealth(0);
                    Advance(executor.Tuning.CollapseTime + .15f);
                    Assert.That(_route.EnemiesDefeated, Is.EqualTo(before + 1));
                    Assert.That(_route.EnemyProjectiles.ActiveCount, Is.Zero);
                }
                else
                {
                    room.DebugReleaseAll();
                    EnemyCombatFixture.DefeatReadyEnemies(_director, room);
                    _director.Advance(0d, default);
                    if (_route.CurrentNode.Room.IsQuiet)
                    {
                        Assert.That(room.Enemies, Is.Empty);
                        Assert.That(_director.RewardSelection, Is.False);
                    }
                    else
                    {
                        Assert.That(room.State, Is.EqualTo(EncounterState.Cleared));
                        Assert.That(_director.RewardSelection, Is.False);
                        Assert.That(_route.Progression.Selection.Count, Is.Zero);
                        // Reward display names are not required to use an ARC- prefix (e.g. SEVERANCE / MK II).
                        var lootTable = ArcArmory.AppendTo(weapon.AuthoredPrimary, _route.SecondaryOptions[0],
                            _route.SecondaryOptions[1], _route.SecondaryOptions[2]);
                        var rewards = new WeaponLootRoll().Roll(originalSeed, _route.CurrentNode, lootTable);
                        Assert.That(rewards, Has.Length.EqualTo(2), room.RoomName);
                        var expected = rewards.Select(reward => reward.Definition.DisplayName).ToArray();
                        var actual = outgoing.transform.Cast<Transform>()
                            .Where(child => child.gameObject.activeSelf && expected.Contains(child.name))
                            .Select(child => child.name).ToArray();
                        Assert.That(actual, Is.EquivalentTo(expected), room.RoomName);
                    }
                }
                Assert.That(_route.Finished, Is.False);

                var passage = _route.Passage;
                var branch = Mathf.Min(branchChoice, _route.RouteOptions.Count - 1);
                Assert.That(passage, Is.Not.Null, room.RoomName);
                AssertWayfinding(passage);
                Assert.That(_route.Progression.Seed, Is.EqualTo(originalSeed));
                var door = passage.CrossingPoint(branch);
                var turn = passage.TurnPoint(branch);
                var destination = passage.DestinationSocket(branch);
                var exit = outgoing.Exit;
                Place(exit.position - exit.forward * 1.1f);
                var throat = new Vector3(exit.position.x, exit.position.y, door.z);
                yield return WalkTo(throat, stopAtDraft: true);
                if (room.Boss == null && !quiet)
                {
                    Assert.That(_director.RewardSelection, Is.True);
                    Assert.That(_route.Progression.Selection.Count, Is.EqualTo(3));
                    Assert.That(_route.ConfirmUpgrade(0), Is.True);
                }
                else Assert.That(_director.RewardSelection, Is.False);
                var health = _player.Combat.Health.Current;
                var energy = _director.Energy.Current;
                var revision = _route.Progression.Build.Revision;
                var magazine = weapon.Magazine;
                var stock = weapon.Capture().Stock;
                yield return WalkTo(throat);
                yield return WalkTo(door);
                yield return WalkTo(turn);
                Assert.That(passage.Selected, Is.EqualTo(branch));
                yield return WalkTo(destination.position + destination.rotation * new Vector3(0f, 0.89f, 4.45f));
                Assert.That(_route.RoomIndex, Is.EqualTo(index + 1));
                Assert.That(_route.Transferring, Is.False);
                if (_route.InPassage) Assert.That(_route.CurrentNode.Room.IsQuiet, Is.True, _route.Current.RoomName);
                if (!_route.CurrentNode.Room.IsQuiet || _route.Current.Registrar != null)
                {
                    Assert.That(_player.Combat.Health.Current, Is.EqualTo(health));
                    Assert.That(_director.Energy.Current, Is.EqualTo(energy));
                }
                else
                {
                    // The real passage can trigger a quiet room's supplies on the same tick.
                    Assert.That(_player.Combat.Health.Current, Is.GreaterThanOrEqualTo(health));
                    Assert.That(_director.Energy.Current, Is.GreaterThanOrEqualTo(energy));
                }
                Assert.That(_route.Progression.Build.Revision, Is.EqualTo(revision));
                Assert.That(weapon.Instance(weapon.ActiveSlot), Is.SameAs(instance));
                Assert.That(weapon.Magazine, Is.EqualTo(magazine));
                Assert.That(weapon.Capture().Stock, Is.EqualTo(stock));
                yield return null;
                Assert.That(outgoing == null, Is.True);
            }

            Assert.That(_route.CurrentNode.Room.Id, Is.EqualTo(DeadAirArena.RoomId));
            Assert.That(_route.Current.DeadAir, Is.Not.Null);
            Assert.That(_route.Current.Registrar, Is.Null);
            Assert.That(_route.Current.Boss, Is.Null);
            Assert.That(_route.ActiveRoom.transform.Find("Architecture/Arrival Door").gameObject.activeSelf, Is.True);
            Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Waiting));
            DeadAirWalkIn.FromRoomEntry(_director, _route, _player);
            Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Active));
            Assert.That(_route.Current.LivingEnemies, Is.EqualTo(1));
            Assert.That(_route.Current.Enemies, Is.Empty);
            Assert.That(_route.Current.PendingReinforcements, Is.Zero);
            Assert.That(_route.Weapon.HasBeatGun, Is.True);
            Assert.That(_route.Weapon.HasSecondary, Is.False);
            Assert.That(_route.Finished, Is.False);
        }

        private void AssertWayfinding(RoutePassage passage)
        {
            var boards = passage.GetComponentsInChildren<Canvas>().Where(canvas => canvas.name == "Reward Sign").ToArray();
            Assert.That(boards.Length, Is.EqualTo(_route.RouteOptions.Count));
            for (var i = 0; i < boards.Length; ++i)
            {
                var rect = (RectTransform)boards[i].transform;
                var plaque = boards[i].GetComponent<UnityEngine.UI.Image>();
                Assert.That(boards[i].renderMode, Is.EqualTo(RenderMode.WorldSpace));
                Assert.That(plaque, Is.Not.Null, "A floating title cannot keep the light off the words.");
                Assert.That(plaque.color.a, Is.EqualTo(1f));
                Assert.That(plaque.color.grayscale, Is.LessThan(.14f));
                Assert.That(plaque.raycastTarget, Is.False);
                Assert.That(rect.GetComponentInChildren<Collider>(), Is.Null);
                Assert.That(Vector3.Dot(rect.localRotation * Vector3.forward, rect.localPosition), Is.GreaterThan(2f));
                Assert.That(rect.localPosition.y - rect.rect.height * rect.localScale.y * .5f, Is.GreaterThan(2.35f));
                foreach (var text in rect.GetComponentsInChildren<TMPro.TMP_Text>())
                {
                    Assert.That(text.raycastTarget, Is.False);
                    text.ForceMeshUpdate();
                    Assert.That(text.isTextOverflowing || text.isTextTruncated, Is.False, text.text);
                    var box = text.rectTransform;
                    Assert.That(Mathf.Abs(box.anchoredPosition.x) + box.rect.width * .5f, Is.LessThan(rect.rect.width * .5f), text.name);
                    Assert.That(Mathf.Abs(box.anchoredPosition.y) + box.rect.height * .5f, Is.LessThan(rect.rect.height * .5f), text.name);
                }

                var node = _route.RouteOptions[i];
                var deck = rect.Find("Department");
                if (node.Room.Id == DeadAirArena.RoomId || node.Room.Category == RoomCategory.Executor)
                    Assert.That(deck, Is.Null, "The reserved two-line alert is not a reward receipt.");
                else
                    Assert.That(deck.GetComponent<TMPro.TMP_Text>().text, Does.StartWith(node.Deck == 2 ? "02" : "01"));
            }
        }

        private void Place(Vector3 point)
        {
            _player.PlaceAt(point, Quaternion.identity);
            Physics.SyncTransforms();
        }

        private IEnumerator WalkTo(Vector3 point, bool stopAtDraft = false)
        {
            var offset = Vector3.ProjectOnPlane(point - _player.transform.position, Vector3.up);
            for (var frame = 0; frame < 480 && offset.magnitude > 0.16f; frame++)
            {
                if ((frame & 7) == 0) yield return null; // Let the actual terminal door hinges update.
                var before = _player.transform.position;
                var direction = Vector3.ClampMagnitude(offset * 3f, 1f);
                _director.Advance(Tick, new TemporalInput(new Vector2(direction.x, direction.z), default, false, false, false, default));
                Assert.That(Vector3.Distance(before, _player.transform.position), Is.LessThan(0.18f));
                if (stopAtDraft && _director.RewardSelection) yield break;
                offset = Vector3.ProjectOnPlane(point - _player.transform.position, Vector3.up);
            }

            Assert.That(offset.magnitude, Is.LessThanOrEqualTo(0.16f), $"Could not reach {point} from {_player.transform.position}.");
        }

        private void Advance(float seconds, in TemporalInput input = default)
        {
            Frames(Mathf.RoundToInt(seconds / (float)Tick), input);
        }

        private void Frames(int count, in TemporalInput input = default)
        {
            for (var index = 0; index < count; index++)
            {
                _director.Advance(Tick, input);
            }
        }

    }
}
