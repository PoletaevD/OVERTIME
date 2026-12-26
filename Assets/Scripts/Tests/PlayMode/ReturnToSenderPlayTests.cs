#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class ReturnToSenderPlayTests
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private GameObject _fixture;
        private SectorRoute _route;
        private int _warnings;
        private int _bursts;

        private static Vector3 Position(float x, float y, float z) => new Vector3(137f + x, 20f + y, 165f + z);

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            Assert.That(_director, Is.Not.Null);
            _director.ExecutorTestInvulnerable = false;
            _player.enabled = false;
            _director.Advance(0d, default);
            _warnings = _bursts = 0;
            _director.FieldSound += SampleWarning;
            _director.ArcCuePlayed += SampleBurst;
            _fixture = new GameObject("Return to Sender / physics acceptance");
            _fixture.transform.position = Position(0f, 0f, 0f);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            _director.FieldSound -= SampleWarning;
            _director.ArcCuePlayed -= SampleBurst;
            Object.Destroy(_fixture);
            yield return null;
        }

        private void SampleWarning(FieldCue cue, Vector3 _) { if (cue == FieldCue.ReturnToSenderWarn) _warnings++; }
        private void SampleBurst(ArcCue cue, Vector3 _) { if (cue == ArcCue.RestructuringBurst) _bursts++; }

        private static GameObject Model() => Resources.Load<GameObject>(SecurityEnemy.ReturnToSenderModel);

        private SecurityEnemy Deploy(bool useSender = true)
        {
            var host = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Security/Surveillance Drone.prefab");
            Assert.That(host, Is.Not.Null);
            if (useSender) Assert.That(Model(), Is.Not.Null);
            var sender = Object.Instantiate(host, Position(0f, 1.65f, .5f), Quaternion.identity, _fixture.transform)
                .GetComponent<SecurityEnemy>();
            var field = _fixture.AddComponent<BoxCollider>();
            field.center = new Vector3(0f, 4f, 0f);
            field.size = new Vector3(16f, 8f, 16f);
            field.isTrigger = true;
            sender.BindEncounter(_director, _route.EnemyProjectiles, 976638, System.Array.Empty<Transform>(), Vector3.one * 7f);
            if (useSender) sender.ConfigureReturnToSender(Model(), field);
            sender.Initialize(4);
            PlacePlayer(0f, 5f);
            Assert.That(_director.CanDamagePlayer, Is.True);
            Assert.That(sender.IsReturnToSender, Is.EqualTo(useSender));
            return sender;
        }

        private void PlacePlayer(float x, float z)
        {
            _player.PlaceAt(Position(x, 1.40f, z), Quaternion.identity);
            Physics.SyncTransforms();
        }

        private static void Tick(SecurityEnemy sender, int steps)
        {
            for (var index = 0; index < steps; index++) sender.Simulate((float)TemporalTimeline.TickDuration);
        }

        private void WindUp(SecurityEnemy sender)
        {
            Tick(sender, 90);
            Assert.That(sender.State, Is.EqualTo(SecurityEnemyState.Aiming));
            Assert.That(_warnings, Is.EqualTo(1));
            Assert.That(_bursts, Is.Zero);
            Assert.That(sender.Attacks, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ModelAndRealCampaignRosterAreDistinctFromActOneAndBosses()
        {
            var visual = Model();
            Assert.That(visual, Is.Not.Null);
            var names = visual.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToArray();
            CollectionAssert.IsSubsetOf(new[] { "RTS_VaneTop_L", "RTS_VaneTop_R", "RTS_VaneLow_L",
                "RTS_VaneLow_R", "RTS_Beacon", "RTS_Halo",
                "RTS_Letter_01", "RTS_Letter_02", "RTS_Letter_03", "RTS_MailSlot_Anchor", "RTS_MailSlot_Flap" }, names);
            Assert.That(ReturnToSenderLook.HasArtContract(visual), Is.True);
            foreach (var target in new[] { "RTS_Beacon", "RTS_Halo" })
            {
                var renderer = visual.GetComponentsInChildren<Renderer>(true).Single(r => r.name == target);
                Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
                Assert.That(renderer.sharedMaterial.IsKeywordEnabled("_EMISSION"), Is.True);
            }
            Assert.That(visual.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(Resources.Load<AudioClip>("Meridian Audio/ReturnToSenderWarn"), Is.Not.Null);
            Assert.That(_route.Current.Enemies.Any(enemy => enemy.IsReturnToSender), Is.False);
            for (var depth = 0; depth < _route.Plan.Count; depth++)
                foreach (var node in _route.Plan.At(depth))
                    if (node.Deck < 2 || node.Room.Category is RoomCategory.Entry or RoomCategory.Executor || node.Room.IsQuiet)
                        Assert.That(SecurityEnemy.CanPlaceReturnToSender(node), Is.False);
            Assert.That(_route.DebugTravelCampaign(10, 0), Is.True);
            var limit = Time.realtimeSinceStartup + 10f;
            while (_route.Transferring && Time.realtimeSinceStartup < limit)
            {
                _director.Advance(.05d, default);
                yield return null;
            }
            Assert.That(_route.Transferring, Is.False);
            var selected = _route.CurrentNode;
            var countBefore = selected.Room.Variants[selected.Variant].Markers.Length;
            var roster = _route.Current.Enemies;
            Assert.That(roster.Length, Is.EqualTo(countBefore));
            Assert.That(roster.Count(enemy => enemy.IsReturnToSender), Is.EqualTo(1));
            var sender = roster.Single(enemy => enemy.IsReturnToSender);
            Assert.That(sender.Health.Maximum, Is.EqualTo(140), "The explosive role, not the shared surveillance prefab, gets the larger hull.");
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Security/Surveillance Drone.prefab")
                .GetComponent<SecurityEnemy>().Health.Maximum, Is.EqualTo(45));
            Assert.That(sender.Kind, Is.EqualTo(SecurityEnemyKind.Drone));
            Assert.That(sender.Duty, Is.EqualTo(AnnexDuty.None));
            Assert.That(sender.Order, Is.EqualTo(FieldOrder.Standard));
            Assert.That(roster.Count(enemy => enemy.Duty is AnnexDuty.Carbon or AnnexDuty.Surety), Is.EqualTo(1));

            var encounter = _route.Current;
            var arena = encounter.CombatZone.bounds;
            _player.PlaceAt(arena.center, Quaternion.identity);
            encounter.Advance(_director, _player, _route);
            encounter.DebugReleaseAll();
            Assert.That(encounter.State, Is.EqualTo(EncounterState.Active));
            Assert.That(sender.EncounterReady, Is.True);
            _player.PlaceAt(arena.center + Vector3.up * (arena.extents.y + 5f), Quaternion.identity);
            Physics.SyncTransforms();
            var path = 0f;
            for (var sample = 0; sample < 20; sample++)
            {
                var previous = sender.transform.position;
                Tick(sender, 12);
                path += Vector3.Distance(previous, sender.transform.position);
                Assert.That(arena.Contains(sender.transform.position), Is.True);
                Assert.That(sender.SeesPlayer, Is.False);
                Assert.That(sender.Attacks, Is.Zero);
            }
            TestContext.WriteLine($"Hidden patrol in {encounter.RoomName}: {path:F2} m over 2 s; HP {sender.Health.Maximum}.");
            Assert.That(path, Is.GreaterThan(2f));

        }

        [UnityTest]
        public IEnumerator HiddenSenderPatrolsWithoutMarkersAndReplaysTheSameFlight()
        {
            var sender = Deploy();
            var blocker = BlockSenderLane().GetComponent<BoxCollider>();
            blocker.size = new Vector3(30f, 16f, .12f);
            PlacePlayer(0f, 7.5f);
            var zone = _fixture.GetComponent<BoxCollider>();
            var start = sender.transform.position;
            sender.Capture(0);
            var path = 0f;
            for (var sample = 0; sample < 16; sample++)
            {
                var previous = sender.transform.position;
                Tick(sender, 12);
                path += Vector3.Distance(previous, sender.transform.position);
                Assert.That(zone.bounds.Contains(sender.transform.position), Is.True);
                Assert.That(sender.SeesPlayer, Is.False);
            }

            var end = sender.transform.position;
            Assert.That(path, Is.GreaterThan(2f), "Not a stationary hover while the player is unseen.");
            Assert.That(_warnings, Is.Zero);
            Assert.That(sender.Attacks, Is.Zero);
            sender.Restore(0);
            Assert.That(Vector3.Distance(sender.transform.position, start), Is.LessThan(.001f));
            Tick(sender, 16 * 12);
            Assert.That(Vector3.Distance(sender.transform.position, end), Is.LessThan(.002f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator StandingStillGetsOneBurstAndNoPlayerWeaponCredit()
        {
            var sender = Deploy();
            WindUp(sender);
            var hp = _player.Combat.Health.Current;
            var kills = _route.EnemiesDefeated;
            var generation = _director.PlayerProjectiles.Generation;
            sender.Capture(0);
            Tick(sender, 240);
            Assert.That(sender.Health.Alive, Is.False);
            Assert.That(sender.Body.enabled, Is.False);
            Assert.That(sender.Attacks, Is.EqualTo(1u));
            Assert.That(_player.Combat.Health.Current, Is.LessThan(hp));
            Assert.That(_bursts, Is.EqualTo(1));
            Assert.That(_route.EnemiesDefeated, Is.EqualTo(kills));
            Assert.That(_director.PlayerProjectiles.Generation, Is.EqualTo(generation));

            sender.Restore(0);
            Assert.That(sender.Health.Alive, Is.True);
            Assert.That(sender.State, Is.EqualTo(SecurityEnemyState.Aiming));
            Assert.That(sender.Body.enabled, Is.True);
            Assert.That(_warnings, Is.EqualTo(1));
            Assert.That(_bursts, Is.EqualTo(1), "Restore itself must not replay the sound");
            yield return null;
        }

        [UnityTest]
        public IEnumerator SideDodgeLeavesCommittedDestination()
        {
            var sender = Deploy();
            WindUp(sender);
            var hp = _player.Combat.Health.Current;
            PlacePlayer(3.50f, 5f);
            Tick(sender, 240);
            Assert.That(sender.Health.Alive, Is.False);
            Assert.That(_bursts, Is.EqualTo(1));
            Assert.That(Mathf.Abs(sender.transform.position.x - Position(0f, 0f, 0f).x), Is.LessThan(.06f));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(hp));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ClosedDoorDuringCommitCatchesDashAndBlocksBlast()
        {
            var sender = Deploy();
            WindUp(sender);
            var hp = _player.Combat.Health.Current;
            TickUntil(sender, SecurityEnemyState.Attacking);
            var door = BlockSenderLane();
            Tick(sender, 240);
            Assert.That(sender.Health.Alive, Is.False);
            Assert.That(_bursts, Is.EqualTo(1));
            Assert.That(sender.transform.position.z, Is.LessThan(door.transform.position.z));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(hp));
            yield return null;
        }

        [UnityTest]
        public IEnumerator LosingSightBeforeCommitCancelsWithoutBurst()
        {
            var sender = Deploy();
            WindUp(sender);
            var hp = _player.Combat.Health.Current;
            BlockSenderLane();
            Tick(sender, 180);
            Assert.That(sender.Health.Alive, Is.True);
            Assert.That(sender.DirectionLocked, Is.False);
            Assert.That(sender.Attacks, Is.Zero);
            Assert.That(_bursts, Is.Zero);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(hp));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SecondFloorCommitMovesTwiceThePreviousDistancePerTick()
        {
            var sender = Deploy();
            WindUp(sender);
            TickUntil(sender, SecurityEnemyState.Attacking);
            var start = sender.transform.position;
            Tick(sender, 4);
            Assert.That(sender.State, Is.EqualTo(SecurityEnemyState.Attacking));
            Assert.That(Vector3.Distance(start, sender.transform.position),
                Is.EqualTo(4f * 25.8f * 2f * (float)TemporalTimeline.TickDuration).Within(.002f));
            yield return null;
        }

        private GameObject BlockSenderLane()
        {
            var door = new GameObject("Closed occluding door");
            door.transform.SetParent(_fixture.transform, false);
            door.transform.position = Position(0f, 2f, 4.35f);
            door.AddComponent<BoxCollider>().size = new Vector3(4f, 4f, .12f);
            Physics.SyncTransforms();
            return door;
        }

        private static Transform FindPart(SecurityEnemy sender, string label) =>
            sender.GetComponentsInChildren<Transform>(true).Single(part => part.name == label);

        // Fixture attacks are manually stepped, and do not belong to the rolling
        // world timeline. Render from the fixture snapshot, not an unrelated world slot.
        private readonly TemporalTimeline _fixturePresentation = new TemporalTimeline(3.1f / TemporalTimeline.TicksPerSecond);
        private void Present(SecurityEnemy sender) =>
            sender.Present(_fixturePresentation, TemporalMode.Normal, true);

        private static void TickUntil(SecurityEnemy sender, SecurityEnemyState next)
        {
            for (var index = 0; index < 280 && sender.State != next; index++) Tick(sender, 1);
            Assert.That(sender.State, Is.EqualTo(next));
        }

        [UnityTest]
        public IEnumerator MotionTracksTellLungeBurstAndRewindWithoutOrphanedLetters()
        {
            var sender = Deploy();
            Present(sender);
            var letter = FindPart(sender, "RTS_Letter_01");
            var body = FindPart(sender, "Return to Sender / enamel capsule");
            var wing = FindPart(sender, "RTS_VaneTop_L");
            var flap = FindPart(sender, "RTS_MailSlot_Flap");
            var anchor = FindPart(sender, "RTS_MailSlot_Anchor");
            Assert.That(sender.transform.InverseTransformPoint(anchor.position).z, Is.GreaterThan(.28f),
                "The actual imported intake must face the target, not the rear of the capsule.");
            var flapClosed = flap.localRotation;
            var flapMeshCenter = flap.GetComponent<MeshFilter>().sharedMesh.bounds.center;
            var flapCenterClosed = flap.parent.InverseTransformPoint(flap.TransformPoint(flapMeshCenter));
            var closed = wing.localRotation;
            var idle = letter.localPosition;
            Assert.That(letter.gameObject.activeInHierarchy && body.gameObject.activeSelf, Is.True);

            TickUntil(sender, SecurityEnemyState.Aiming);
            Tick(sender, 54);
            Present(sender);
            Assert.That(sender.State, Is.EqualTo(SecurityEnemyState.Aiming));
            Assert.That(letter.gameObject.activeInHierarchy, Is.True);
            Assert.That(Vector3.Distance(letter.localPosition, idle), Is.GreaterThan(.03f));
            var winding = letter.localPosition;
            var open = wing.localRotation;
            var flapOpen = flap.localRotation;
            Assert.That(Quaternion.Angle(flapClosed, flapOpen), Is.GreaterThan(75f));
            var flapCenterOpen = flap.parent.InverseTransformPoint(flap.TransformPoint(flapMeshCenter));
            var faceOutward = flap.parent.InverseTransformDirection(body.parent.forward).normalized;
            Assert.That(Vector3.Dot(flapCenterOpen - flapCenterClosed, faceOutward),
                Is.GreaterThan(.025f), "The imported flap mesh swings out of the intake, not into the shell.");
            Assert.That(Quaternion.Angle(closed, open), Is.GreaterThan(58f));
            sender.Capture(0);

            PlacePlayer(3.50f, 5f);
            for (var index = 0; index < 130 && sender.State == SecurityEnemyState.Aiming && sender.PhaseRemaining > .028f; index++)
                Tick(sender, 1);
            Present(sender);
            Assert.That(sender.State, Is.EqualTo(SecurityEnemyState.Aiming), "the intake seals before leaving the warning");
            Assert.That(Quaternion.Angle(flap.localRotation, flapClosed), Is.LessThan(.05f));
            Assert.That(letter.gameObject.activeInHierarchy, Is.False);
            TickUntil(sender, SecurityEnemyState.Attacking);
            Tick(sender, 8);
            Present(sender);
            Assert.That(sender.State, Is.EqualTo(SecurityEnemyState.Attacking));
            Assert.That(letter.gameObject.activeInHierarchy, Is.False);
            Assert.That(body.gameObject.activeSelf, Is.True);
            Assert.That(Quaternion.Angle(wing.localRotation, open), Is.GreaterThan(15f));
            Assert.That(Quaternion.Angle(flap.localRotation, flapClosed), Is.LessThan(.05f));

            TickUntil(sender, SecurityEnemyState.Dead);
            Present(sender);
            Assert.That(body.gameObject.activeSelf, Is.False);
            Assert.That(letter.gameObject.activeInHierarchy, Is.True);
            var release = letter.localPosition;
            Tick(sender, 22);
            Present(sender);
            Assert.That(Vector3.Distance(letter.localPosition, release), Is.GreaterThan(.16f));
            Assert.That(_bursts, Is.EqualTo(1));
            Tick(sender, 80);
            Present(sender);
            Assert.That(letter.gameObject.activeInHierarchy, Is.False);

            sender.Restore(0);
            Present(sender);
            Assert.That(body.gameObject.activeSelf && letter.gameObject.activeInHierarchy, Is.True);
            Assert.That(Vector3.Distance(letter.localPosition, winding), Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(flap.localRotation, flapOpen), Is.LessThan(.05f));
            Assert.That(_warnings, Is.EqualTo(1));
            Assert.That(_bursts, Is.EqualTo(1));
            sender.SetEncounterReady(false);
            Assert.That(letter.gameObject.activeInHierarchy || body.gameObject.activeSelf, Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator MissingOrIncompleteImportKeepsTheEnabledOrdinaryDrone()
        {
            var actor = Deploy(useSender: false);
            var asset = Model();
            Assert.That(ReturnToSenderLook.HasArtContract(asset), Is.True);
            var incomplete = Object.Instantiate(asset, _fixture.transform);
            incomplete.SetActive(false);
            incomplete.GetComponentsInChildren<Transform>(true).Single(mesh => mesh.name == "RTS_MailSlot_Flap").name = "Lost FBX flap binding";
            var field = _fixture.GetComponent<BoxCollider>();

            Assert.That(ReturnToSenderLook.HasArtContract(null), Is.False);
            Assert.That(ReturnToSenderLook.HasArtContract(incomplete), Is.False);
            actor.ConfigureReturnToSender(null, field);
            actor.ConfigureReturnToSender(incomplete, field);

            Assert.That(actor.Kind, Is.EqualTo(SecurityEnemyKind.Drone));
            Assert.That(actor.IsReturnToSender, Is.False);
            Assert.That(actor.Body.enabled && actor.Health.Alive, Is.True);
            Assert.That(actor.transform.Find("Model").gameObject.activeSelf, Is.True);
            Assert.That(actor.transform.Find("Return to Sender / animated display"), Is.Null);
            yield return null;
        }
        [UnityTest]
        public IEnumerator KillDuringWarningCancelsDangerAndHidesCue()
        {
            var sender = Deploy();
            WindUp(sender);
            Present(sender);
            var tell = sender.GetComponentsInChildren<LineRenderer>(true).Single(r => r.name == "Return to Sender / locked red ring");
            Assert.That(tell.enabled, Is.True);
            var hp = _player.Combat.Health.Current;
            var hit = ((ICombatDamageable)sender).Hit(sender.Body, 1000f, false, out _);
            Assert.That(hit.Killed, Is.True);
            Assert.That(tell.enabled, Is.False);
            Tick(sender, 240);
            Assert.That(_bursts, Is.Zero);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(hp));
            yield return null;
        }
    }
}
#endif
