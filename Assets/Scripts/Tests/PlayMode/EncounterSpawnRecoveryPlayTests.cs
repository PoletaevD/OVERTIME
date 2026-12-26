#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class EncounterSpawnRecoveryPlayTests
    {
        private SectorRoute _route;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;

        [UnityTest]
        public IEnumerator CommanderAuraInLiveRoomSurvivesRewindWithoutStackingOrHealing()
        {
            yield return Travel(2, 0, 7);
            var room = _route.Current;
            var commander = room.Enemies.SingleOrDefault(e => e.Order == FieldOrder.Commander);
            Assert.That(commander, Is.Not.Null, $"Commander missing from real room {_route.CurrentNode.Id}, seed 7.");
            var ally = room.Enemies.First(e => e != commander);
            int baseHp = ally.Health.Maximum, baseDamage = ally.ScaledDamage(100);
            Enter(room);
            ally.SetEncounterReady(true);
            Assert.That(commander.EncounterReady, Is.True);
            Assert.That(ally.Health.Maximum, Is.EqualTo(Mathf.RoundToInt(baseHp * 1.5f)));
            Assert.That(ally.ScaledDamage(100), Is.EqualTo(Mathf.RoundToInt(baseDamage * 1.4f)).Within(1));
            var halo = commander.GetComponentsInChildren<LineRenderer>().FirstOrDefault(l => l.name == "Command crown");
            Assert.That(halo && halo.enabled && halo.loop && halo.sharedMaterial, Is.True);

            ally.Health.RestorePrecise(ally.Health.Maximum * .4f);
            var buffedHp = ally.Health.PreciseCurrent;
            const int slot = 2;
            commander.Capture(slot);
            ally.Capture(slot);
            commander.SetEncounterReady(false);
            Assert.That(ally.Health.Maximum, Is.EqualTo(baseHp));
            Assert.That(ally.Health.PreciseCurrent, Is.EqualTo(baseHp * .4f).Within(.001f));
            commander.SetEncounterReady(true);
            Assert.That(ally.Health.PreciseCurrent, Is.EqualTo(buffedHp).Within(.001f));
            for (int i = 0; i < 5 && commander.Health.Alive; i++)
                ((ICombatDamageable)commander).Hit(commander.Body, 100000f, true, out _);
            Assert.That(commander.Health.Alive || halo.gameObject.activeInHierarchy, Is.False);
            Assert.That(ally.ScaledDamage(100), Is.EqualTo(baseDamage));
            Assert.That(ally.Health.Maximum, Is.EqualTo(baseHp));
            ally.Restore(slot); // Rewind the recipient first; actor iteration order must not matter.
            commander.Restore(slot);
            Assert.That(halo.gameObject.activeInHierarchy, Is.True);
            Assert.That(ally.Health.PreciseCurrent, Is.EqualTo(buffedHp).Within(.001f));
            var donor = _route.ActiveRoom.Markers.Select(m => m.Enemy).First(e => FieldOrders.Eligible(e.Kind));
            var other = Object.Instantiate(donor, room.transform);
            try
            {
                other.ConfigureFieldOrder(FieldOrder.Commander);
                other.Health.Restore(other.Health.Maximum);
                ally.BindCommanders(new[] { commander, other });
                Assert.That(ally.Health.PreciseCurrent, Is.EqualTo(buffedHp).Within(.001f));
                commander.SetEncounterReady(false);
                Assert.That(ally.Health.PreciseCurrent, Is.EqualTo(buffedHp).Within(.001f));
                other.SetEncounterReady(false);
                Assert.That(ally.Health.PreciseCurrent, Is.EqualTo(baseHp * .4f).Within(.001f));
            }
            finally { Object.Destroy(other.gameObject); }
        }

        [UnityTest]
        public IEnumerator ShieldGeneratorFeedsLiveRoomWithoutAddingAnEnemy()
        {
            yield return Travel(2, 0, 41); // Debug travel is zero-based; this is campaign depth three.
            var room = _route.Current;
            var generator = _route.ActiveRoom.GetComponentInChildren<ShieldGenerator>();
            Assert.That(generator, Is.Not.Null, $"Expected secondary equipment in {_route.CurrentNode.Room.Id} (depth {_route.CurrentNode.Depth}).");
            Assert.That(_director.WorldActors, Does.Contain(generator));
            var roster = room.Enemies.Select(e => ((ICombatDamageable)e).RewardId).ToArray();
            Assert.That(Physics.Raycast(generator.transform.position + generator.transform.up * .09f, -generator.transform.up,
                out var mount, .16f, room.Enemies[0].GeometryMask, QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(mount.transform.IsChildOf(_route.ActiveRoom.transform), Is.True);

            var surfaces = new HashSet<int>();
            for (int seed = 0; seed < 42 && surfaces.Count < 3; seed++)
            {
                var search = new EncounterSpawnSearch(_route.ActiveRoom, seed);
                if (search.TryGeneratorMount(room.Enemies, out var pose))
                {
                    var normal = Vector3.Dot(pose.up, _route.ActiveRoom.transform.up);
                    surfaces.Add(normal > .9f ? 1 : normal < -.9f ? -1 : 0);
                }
            }
            Assert.That(surfaces.Count, Is.EqualTo(3), "Actual floor, interior wall and ceiling must all support an emitter.");

            Enter(room);
            Tick(60);
            var active = room.Enemies.Where(generator.Links).ToArray();
            Assert.That(active, Is.Not.Empty, "No live room enemy reached by the installed equipment.");
            var enemy = active[0];
            float stock = enemy.EscalationShield;
            Assert.That(enemy.ProjectedShield, Is.GreaterThan(3f));
            var link = generator.GetComponentsInChildren<LineRenderer>().First(line => line.enabled &&
                Vector3.Distance(line.GetPosition(1), enemy.Body.bounds.center) < .15f);
            Assert.That(link.sharedMaterial, Is.Not.Null);
            Assert.That(link.GetPosition(0), Is.EqualTo(generator.transform.TransformPoint(Vector3.up * .55f)));
            Assert.That(generator.GetComponentsInChildren<LineRenderer>().Count(line => line.enabled), Is.EqualTo(active.Length));

            var before = enemy.ProjectedShield;
            var hit = ((ICombatDamageable)enemy).Hit(enemy.Body, 2f, true, out _);
            Assert.That(hit.Absorbed, Is.True);
            Assert.That(enemy.ProjectedShield, Is.LessThan(before));
            Assert.That(enemy.EscalationShield, Is.EqualTo(stock));
            var hitValue = enemy.ProjectedShield;
            Tick(20);
            Assert.That(enemy.ProjectedShield, Is.EqualTo(hitValue).Within(.02f));
            ((ICombatDamageable)enemy).Hit(enemy.Body, 2f, true, out _);
            var refreshed = enemy.ProjectedShield;
            Tick(60);
            Assert.That(enemy.ProjectedShield, Is.EqualTo(refreshed).Within(.02f));
            Tick(135);
            Assert.That(enemy.ProjectedShield, Is.GreaterThan(refreshed));

            var original = enemy.transform.position;
            enemy.transform.position = generator.transform.position + Vector3.right * (ShieldGenerator.Range + 8f);
            enemy.Simulate(.016f);
            generator.Present(_director.WorldTimeline, TemporalMode.Normal, false);
            Assert.That(link.enabled, Is.False);
            enemy.transform.position = original;
            Assert.That(enemy.ProjectedShield, Is.Zero, "A removed shield must not travel back into range.");
            Tick(12);
            Assert.That(enemy.ProjectedShield, Is.GreaterThan(0f));
            var timeline = _director.WorldTimeline;
            var beforeDeath = timeline.Cursor;
            var shieldBeforeDeath = enemy.ProjectedShield;
            Assert.That(generator.Hit(generator.Body, 300f, false, out _).Killed, Is.True);
            Assert.That(generator.Body.enabled || link.enabled, Is.False);
            Assert.That(enemy.ProjectedShield, Is.Zero);
            Tick(24);
            _director.Energy.Recharge();
            var selection = new TemporalSelection();
            selection.Press(TemporalMode.Override);
            var rewind = new TemporalInput(default, default, false, false, false, selection);
            _director.Advance(0d, rewind);
            for (var n = 0; n < 100 && timeline.Cursor > beforeDeath; n++)
                _director.Advance(TemporalTimeline.TickDuration / timeline.Rate, rewind);
            Assert.That(timeline.Cursor, Is.EqualTo(beforeDeath));
            Assert.That(generator.Health.Alive && generator.Body.enabled && link.enabled, Is.True);
            Assert.That(enemy.ProjectedShield, Is.EqualTo(shieldBeforeDeath).Within(.05f));
            Assert.That(room.Enemies.Select(e => ((ICombatDamageable)e).RewardId), Is.EqualTo(roster));
        }

        [UnityTest]
        public IEnumerator ShieldGeneratorNeverAddsShieldsToTheOpeningCheckpoint()
        {
            yield return Travel(0, 0, 41);
            Assert.That(_route.CurrentNode.AllowsEnemyShields, Is.False);
            Assert.That(_route.Current.Enemies.Any(e => e.Order == FieldOrder.Commander), Is.False);
            Assert.That(_route.ActiveRoom.GetComponentInChildren<ShieldGenerator>(true), Is.Null);
            Enter(_route.Current);
            Tick(24);
            Assert.That(_route.Current.Enemies.All(e => e.ProjectedShield <= 0f && e.EscalationShield <= 0f), Is.True);
        }

        [UnityTest]
        public IEnumerator BlockedOpeningUsesAnotherPositionAndRewindRestoresTheUnreleasedActor()
        {
            yield return Travel(10, 0, 41);
            Assert.That(_route.CurrentNode.Deck, Is.EqualTo(2));
            var room = _route.Current;
            var target = room.Enemies[0];
            var original = target.transform.position;
            var reward = ((ICombatDamageable)target).RewardId;
            var blocker = Block(target);
            Enter(room);
            Assert.That(target.EncounterReady, Is.False, "Opening wave must not enable an actor in solid geometry.");
            Assert.That(room.ActiveEnemies, Is.Zero);
            Assert.That(room.PendingReinforcements, Is.EqualTo(room.Enemies.Length));

            var releases = new List<Vector3>();
            _director.FieldSound += (cue, at) => { if (cue == FieldCue.Dispatch) releases.Add(at); };
            var timeline = _director.WorldTimeline;
            var preRelease = timeline.Cursor;
            for (var n = 0; n < 360 && !target.EncounterReady; n++)
            {
                preRelease = timeline.Cursor;
                Tick(1);
            }
            var release = timeline.Cursor;
            Assert.That(release, Is.GreaterThan(preRelease), "Record the world frame that actually released the slot.");
            Assert.That(target.EncounterReady && target.Body.enabled, Is.True, "Valid nearby room positions must be tried.");
            Assert.That(room.PendingReinforcements, Is.LessThan(room.Enemies.Length));
            Assert.That(((ICombatDamageable)target).RewardId, Is.EqualTo(reward));
            Assert.That(Vector3.Distance(original, target.transform.position), Is.GreaterThan(.3f));
            var placed = target.transform.position;
            Assert.That(releases.Count(at => Vector3.Distance(at, placed) < .17f), Is.EqualTo(1));
            Assert.That(ClearOfGeometry(target), Is.True);

            Tick(60);
            _director.Energy.Recharge();
            Assert.That(preRelease, Is.GreaterThan(timeline.Oldest), "The pre-release snapshot must still be retained, clear of the history stop.");
            var selection = new TemporalSelection();
            selection.Press(TemporalMode.Override);
            var heldOverride = new TemporalInput(default, default, false, false, false, selection);
            _director.Advance(0d, heldOverride);
            Assert.That(timeline.Direction, Is.EqualTo(TemporalDirection.Reverse));
            var newest = timeline.Latest;
            var reverseFrame = TemporalTimeline.TickDuration / timeline.Rate;
            var dispatches = releases.Count;
            for (var n = 0; n < 260 && timeline.Cursor > preRelease; n++)
                _director.Advance(reverseFrame, heldOverride);

            Assert.That(timeline.Cursor, Is.EqualTo(preRelease), "Observe the exact last pending frame, not a later replay after automatic history-stop.");
            Assert.That(timeline.Direction, Is.EqualTo(TemporalDirection.Reverse), "The held ability has not exhausted its history and resumed forward simulation.");
            Assert.That(timeline.Latest, Is.EqualTo(newest), "Rewind must not record a replacement forward branch while observing the past.");
            Assert.That(releases.Count, Is.EqualTo(dispatches), "Reversing the deployment must not replay its audio.");
            Assert.That(target.EncounterReady, Is.False, "Rewind must undo the release, not clone a staged actor.");
            Assert.That(target.Body.enabled, Is.False);
            Assert.That(Vector3.Distance(original, target.transform.position), Is.LessThan(.03f));
            Assert.That(room.PendingReinforcements, Is.EqualTo(room.Enemies.Length));
            var soundsBefore = releases.Count;
            for (var n = 0; n < 360 && !target.EncounterReady; n++) Tick(1);
            Assert.That(target.EncounterReady, Is.True);
            Assert.That(((ICombatDamageable)target).RewardId, Is.EqualTo(reward));
            Assert.That(Vector3.Distance(placed, target.transform.position), Is.LessThan(.15f), "Same replay and block choose the same legal socket.");
            Assert.That(releases.Count, Is.GreaterThan(soundsBefore));
            Object.Destroy(blocker);
        }

        [UnityTest]
        public IEnumerator AGeometryBlockedWaveStaysPendingThenDeploymentAndRealClearWorkAfterRemoval()
        {
            yield return Travel(12, 0, 41);
            var room = _route.Current;
            var wave = _route.CurrentNode.Room.Variants[_route.CurrentNode.Variant];
            Assert.That(wave.InitialActive, Is.LessThan(room.Enemies.Length), "Fixture must have a real later wave.");
            Enter(room);
            Assert.That(room.ActiveEnemies, Is.EqualTo(wave.InitialActive));
            var later = room.Enemies[wave.InitialActive];
            var originalRoster = room.Enemies.Select(actor => ((ICombatDamageable)actor).RewardId).ToArray();
            var zone = room.CombatZone.bounds;
            var blocker = new GameObject("Test only: completely obstructed arena");
            var wall = blocker.AddComponent<BoxCollider>();
            blocker.transform.position = zone.center;
            wall.size = zone.size + new Vector3(3f, 4f, 3f);
            var entry = _route.ActiveRoom.Entry;
            _player.PlaceAt(entry.position - entry.forward * 3f, entry.rotation);
            Physics.SyncTransforms();
            EnemyCombatFixture.DefeatReadyEnemies(_director, room);
            Tick(285);
            Assert.That(room.State, Is.EqualTo(EncounterState.Active), "Cannot clear by losing an unspawned enemy.");
            Assert.That(later.EncounterReady || later.Body.enabled, Is.False);
            Assert.That(room.ActiveEnemies, Is.Zero);
            Assert.That(room.PendingReinforcements, Is.EqualTo(originalRoster.Length - wave.InitialActive));
            Assert.That(room.RetryingDeployment, Is.True);

            blocker.SetActive(false);
            Physics.SyncTransforms();
            for (var n = 0; n < 500 && !later.EncounterReady; n++) Tick(1);
            Assert.That(later.EncounterReady && ClearOfGeometry(later), Is.True);
            for (var pass = 0; pass < room.Enemies.Length && room.State == EncounterState.Active; pass++)
            {
                EnemyCombatFixture.DefeatReadyEnemies(_director, room);
                Tick(125);
            }
            Assert.That(room.PendingReinforcements, Is.Zero);
            Assert.That(room.ActiveEnemies, Is.Zero);
            Assert.That(room.State, Is.Not.EqualTo(EncounterState.Active), "Last real enemy must lead to normal room rewards/exits.");
            Assert.That(room.Enemies.Select(actor => ((ICombatDamageable)actor).RewardId), Is.EqualTo(originalRoster));
            Object.Destroy(blocker);
        }

        [UnityTest]
        public IEnumerator FirstActOpeningWithABlockedMarkerKeepsItsCombatRoster()
        {
            yield return Travel(2, 0, 41);
            Assert.That(_route.CurrentNode.Deck, Is.EqualTo(1));
            var room = _route.Current;
            var target = room.Enemies[0];
            var original = target.transform.position;
            var blocker = Block(target);
            var expected = room.Enemies.Length;
            Enter(room);
            Assert.That(target.EncounterReady, Is.False);
            for (var n = 0; n < 430 && !target.EncounterReady; n++) Tick(1);
            Assert.That(target.EncounterReady, Is.True, $"{_route.CurrentNode.Room.Id} / {target.Kind}");
            Assert.That(ClearOfGeometry(target), Is.True);
            Assert.That(Vector3.Distance(original, target.transform.position), Is.GreaterThan(.3f));
            Assert.That(room.Enemies.Length, Is.EqualTo(expected));
            Assert.That(room.ActiveEnemies + room.PendingReinforcements, Is.EqualTo(expected));
            Object.Destroy(blocker);
        }

        [UnityTest]
        public IEnumerator ExpandedAnnexQueuesAllBodiesAndOnlyReleasesClearPositions()
        {
            foreach (var sample in new[] { (10, 0, 41), (12, 1, 23), (15, 0, 7) })
            {
                yield return Travel(sample.Item1, sample.Item2, sample.Item3);
                var room = _route.Current;
                var wave = _route.CurrentNode.Room.Variants[_route.CurrentNode.Variant];
                var roster = room.Enemies;
                int[] ids = roster.Select(actor => ((ICombatDamageable)actor).RewardId).ToArray();
                var credited = _route.EnemiesDefeated;
                Assert.That(roster.Length, Is.EqualTo(wave.Markers.Length));
                Assert.That(roster.Length, Is.GreaterThanOrEqualTo(20));
                Assert.That(ids.Distinct().Count(), Is.EqualTo(roster.Length));
                var mask = new RoomTargetMask();
                foreach (var id in ids)
                {
                    Assert.That(mask.Contains(id), Is.False, "each deployed identity needs its own projectile target bit");
                    mask.Add(id);
                }
                var reached = new HashSet<SecurityEnemy>();
                Enter(room);
                var player = _director.PlayerCapsule;
                var peak = room.ActiveEnemies;
                // Keep one actual pawn in a repeated socket; the pending actor has to use the normal recovery search.
                var anchor = roster[wave.OriginalCount].transform.position;
                _player.PlaceAt(anchor, _route.ActiveRoom.transform.rotation);
                Physics.SyncTransforms();
                for (var n = 0; n < roster.Length * 240 && room.State == EncounterState.Active; n++)
                {
                    var newlyReady = roster.Where(a => a.EncounterReady && a.Health.Alive && reached.Add(a)).ToArray();
                    foreach (var actor in newlyReady)
                    {
                        if (n > 0)
                        {
                            Assert.That(Vector3.Distance(actor.transform.position, player.transform.TransformPoint(player.center)),
                                Is.GreaterThanOrEqualTo(2.2f), "arrival on player");
                            Assert.That(ClearOfGeometry(actor), Is.True, actor.Kind.ToString());
                        }
                        foreach (var other in newlyReady)
                            if (other != actor && actor.Body.enabled && other.Body.enabled)
                                Assert.That(Physics.ComputePenetration(actor.Body, actor.Body.transform.position, actor.Body.transform.rotation,
                                        other.Body, other.Body.transform.position, other.Body.transform.rotation, out _, out var overlap)
                                    && overlap > .06f, Is.False, "two actors deployed into one another");
                    }
                    peak = Mathf.Max(peak, room.ActiveEnemies);
                    EnemyCombatFixture.DefeatReadyEnemies(_director, room);
                    Tick(1);
                    if (n % 120 == 0) yield return null;
                }
                Assert.That(reached.Count, Is.EqualTo(roster.Length), "every slot must really deploy");
                Assert.That(room.PendingReinforcements, Is.Zero);
                Assert.That(room.ActiveEnemies, Is.Zero);
                Assert.That(peak, Is.LessThanOrEqualTo(Mathf.Max(wave.InitialActive, 5)));
                Assert.That(room.State, Is.Not.EqualTo(EncounterState.Active));
                Assert.That(_route.EnemiesDefeated - credited, Is.EqualTo(roster.Length));
                Assert.That(roster.Select(actor => ((ICombatDamageable)actor).RewardId), Is.EqualTo(ids));
                Assert.That(_route.Passage, Is.Not.Null, "normal next-room route constructed");
                TestContext.WriteLine($"{sample}: {_route.CurrentNode.Room.Id}: {reached.Count} unique deployments; peak {peak}");
            }
        }

        [UnityTest]
        public IEnumerator RepeatedSocketRewindsAsTheSameUnpaidOrAlreadyPaidTemporalActor()
        {
            yield return Travel(10, 0, 41);
            var room = _route.Current;
            var wave = _route.CurrentNode.Room.Variants[_route.CurrentNode.Variant];
            var repeated = room.Enemies[wave.OriginalCount];
            var id = ((ICombatDamageable)repeated).RewardId;
            Enter(room);
            var timeline = _director.WorldTimeline;
            var beforeRelease = timeline.Cursor;
            var beforePending = room.PendingReinforcements;
            for (var n = 0; n < 1800 && !repeated.EncounterReady; n++)
            {
                EnemyCombatFixture.DefeatReadyEnemies(_director, room);
                beforeRelease = timeline.Cursor;
                beforePending = room.PendingReinforcements;
                Tick(1);
            }
            Assert.That(repeated.EncounterReady, Is.True);
            Assert.That(timeline.Cursor, Is.GreaterThan(beforeRelease));
            _director.Energy.Spend(_director.Energy.Maximum);
            if (repeated.EscalationShield > 0f)
                _director.DamageTarget(repeated, repeated.Body, repeated.EscalationShield, out _);
            Assert.That(_director.DamageTarget(repeated, repeated.Body, 100000f, out _).Killed, Is.True);
            Assert.That(_director.Energy.Current, Is.GreaterThan(0f), "the new identity pays its first reward");
            Tick(10);
            _director.Energy.Recharge();

            var selection = new TemporalSelection();
            selection.Press(TemporalMode.Override);
            var rewind = new TemporalInput(default, default, false, false, false, selection);
            for (var n = 0; n < 120 && timeline.Cursor > beforeRelease; n++)
                _director.Advance(TemporalTimeline.TickDuration / timeline.Rate, rewind);
            Assert.That(timeline.Cursor, Is.EqualTo(beforeRelease));
            Assert.That(repeated.EncounterReady, Is.False);
            Assert.That(repeated.Health.Alive, Is.True);
            Assert.That(room.PendingReinforcements, Is.EqualTo(beforePending));

            for (var n = 0; n < 360 && !repeated.EncounterReady; n++) Tick(1);
            Assert.That(repeated.EncounterReady, Is.True);
            Assert.That(((ICombatDamageable)repeated).RewardId, Is.EqualTo(id));
            _director.Energy.Spend(_director.Energy.Maximum);
            if (repeated.EscalationShield > 0f)
                _director.DamageTarget(repeated, repeated.Body, repeated.EscalationShield, out _);
            Assert.That(_director.DamageTarget(repeated, repeated.Body, 100000f, out _).Killed, Is.True);
            Assert.That(_director.Energy.Current, Is.Zero, "replaying a paid repeated slot cannot pay again");
        }

        [UnityTest]
        public IEnumerator CampaignAuditorMountsSeatFloorWallAndCeilingBeforeFirstFrame()
        {
            var surfaces = new HashSet<int>();
            var reader = false;
            foreach (var sample in new[] { (10, 0, 41), (12, 1, 23), (15, 0, 7), (3, 0, 41), (6, 0, 7) })
            {
                yield return Travel(sample.Item1, sample.Item2, sample.Item3);
                var room = _route.ActiveRoom;
                foreach (var actor in _route.Current.Enemies.Where(e => e.Kind == SecurityEnemyKind.Auditor))
                {
                    var normal = actor.transform.up;
                    var mount = actor.DeploymentBase;
                    Assert.That(Physics.Raycast(mount.position + normal * .08f, -normal, out var support,
                        .16f, actor.GeometryMask, QueryTriggerInteraction.Ignore), Is.True,
                        $"{room.name}: floating {actor.Duty} at {mount.position}, up {normal}");
                    Assert.That(Vector3.Dot(support.normal, normal), Is.GreaterThan(.95f));
                    Assert.That(Vector3.Distance(support.point, mount.position), Is.LessThan(.025f));
                    Assert.That(TemporalDestructionRoom.IsStationaryWorld(support.collider, room.transform), Is.True);
                    var box = (BoxCollider)actor.Body;
                    var contacts = Physics.OverlapBox(box.transform.TransformPoint(box.center), Vector3.Scale(box.size, box.transform.lossyScale) * .5f - Vector3.one * .026f,
                        box.transform.rotation, actor.GeometryMask, QueryTriggerInteraction.Ignore);
                    Assert.That(contacts, Is.Empty, $"{room.name}: {actor.name}/{actor.Duty} {mount.position} up {normal}, overlaps: {string.Join(", ",contacts.Select(c => c.name))}");
                    var vertical = Vector3.Dot(normal, room.transform.up);
                    var face = vertical > .8f ? 1 : vertical < -.8f ? -1 : 0;
                    surfaces.Add(face);
                    reader |= actor.Duty == AnnexDuty.Reader && face != 1;
                    TestContext.WriteLine($"{room.name}: {actor.Duty}, mount {face}, support {support.collider.name}");
                }
            }
            Assert.That(surfaces, Is.EquivalentTo(new[] { -1, 0, 1 }));
            Assert.That(reader, Is.True, "Archive Readers share the surface placement rules.");
        }

        [UnityTest]
        public IEnumerator CampaignAuditorMountsRejectAFreeFloatingOrUnsupportedSocket()
        {
            yield return Travel(3, 0, 41);
            var room = _route.ActiveRoom;
            var roster = _route.Current.Enemies;
            var turret = roster.First(e => e.Kind == SecurityEnemyKind.Auditor);
            var search = new EncounterSpawnSearch(room, 41);
            var start = turret.transform.position;
            var providers = room.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger &&
                (turret.GeometryMask.value & (1 << c.gameObject.layer)) != 0).ToArray();
            Assert.That(providers, Is.Not.Empty);
            try
            {
                foreach (var provider in providers) provider.enabled = false;
                Physics.SyncTransforms();
                Assert.That(search.TryTurretDeployment(turret, roster, 0, out _), Is.False);
                Assert.That(search.OriginalIsClear(turret, null, out var viable), Is.False);
                Assert.That(viable, Is.False);
                Assert.That(turret.transform.position, Is.EqualTo(start));
            }
            finally
            {
                foreach (var provider in providers) provider.enabled = true;
                Physics.SyncTransforms();
            }
        }

        private IEnumerator Travel(int depth, int branch, int seed)
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var prior = Object.FindAnyObjectByType<SectorRoute>();
            prior.Progression.DebugRestartWithSeed(seed);
            for (var n = 0; n < 180; n++)
            {
                yield return null;
                _route = Object.FindAnyObjectByType<SectorRoute>();
                if (_route != null && _route != prior && _route.Progression.Seed == seed) break;
            }
            Assert.That(_route, Is.Not.Null);
            Assert.That(_route.Progression.Seed, Is.EqualTo(seed));
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled = false;
            _director.ExecutorTestInvulnerable = true;
            Assert.That(_route.DebugTravelCampaign(depth, branch), Is.True);
            var timeout = Time.realtimeSinceStartup + 10f;
            while (_route.Transferring && Time.realtimeSinceStartup < timeout)
            {
                _director.Advance(.05d, default);
                yield return null;
            }
            Assert.That(_route.Transferring, Is.False);
            Assert.That(_route.Current.Enemies, Is.Not.Empty);
        }

        private void Enter(EncounterController room)
        {
            var frame = _route.ActiveRoom.transform;
            _player.PlaceAt(frame.TransformPoint(0f, .89f, 4.15f), frame.rotation);
            Physics.SyncTransforms();
            _director.Advance(0d, default);
            Assert.That(room.State, Is.EqualTo(EncounterState.Active));
        }

        private void Tick(int count, TemporalMode mode = TemporalMode.Normal)
        {
            var selection = new TemporalSelection();
            selection.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, selection);
            for (var n = 0; n < count; n++) _director.Advance(TemporalTimeline.TickDuration, input);
        }

        private static GameObject Block(SecurityEnemy enemy)
        {
            var body = (BoxCollider)enemy.Body;
            var blocker = new GameObject("Test only: masonry in an authored arrival socket");
            blocker.transform.position = body.transform.TransformPoint(body.center);
            var wall = blocker.AddComponent<BoxCollider>();
            wall.size = Vector3.one * .72f;
            Physics.SyncTransforms();
            Assert.That(ClearOfGeometry(enemy), Is.False);
            return blocker;
        }

        private static bool ClearOfGeometry(SecurityEnemy enemy)
        {
            var body = (BoxCollider)enemy.Body;
            var center = body.transform.TransformPoint(body.center);
            var half = Vector3.Scale(body.size, body.transform.lossyScale) * .5f - Vector3.one * .026f;
            return !Physics.CheckBox(center, half, body.transform.rotation, enemy.GeometryMask, QueryTriggerInteraction.Ignore);
        }
    }
}
#endif

