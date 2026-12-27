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
    public sealed class AnnexAirPlayTests
    {
        private TemporalDirector _director;
        private SecurityEnemy _machine;
        private SectorRoute _route;
        private PlaygroundPlayer _player;
        private Transform _room;

        private void Tick(int count = 1, TemporalMode mode = TemporalMode.Normal)
        {
            var selection = new TemporalSelection();
            selection.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, selection);
            for (var i = 0; i < count; i++) _director.Advance(TemporalTimeline.TickDuration, input);
        }

        private IEnumerator Travel(int depth, int branch, AnnexDuty duty)
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _route.Progression.DebugRestartWithSeed(362);
            for (var frame = 0; frame < 180; frame++)
            {
                yield return null;
                var loaded = Object.FindAnyObjectByType<SectorRoute>();
                if (loaded == null || loaded == _route || loaded.Progression.Seed != 362) continue;
                _route = loaded;
                break;
            }
            Assert.That(_route.Progression.Seed, Is.EqualTo(362));
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled = false;
            _director.ExecutorTestInvulnerable = false;
            Assert.That(_route.Current.Enemies.All(e => e.Duty == AnnexDuty.None), Is.True);
            Assert.That(_route.DebugTravelCampaign(depth, branch), Is.True);
            var limit = Time.realtimeSinceStartup + 10f;
            while (_route.Transferring && Time.realtimeSinceStartup < limit)
            {
                _director.Advance(.05d, default);
                yield return null;
            }
            Assert.That(_route.Transferring, Is.False);
            var enemies = _route.Current.Enemies;
            var node = _route.CurrentNode;
            var variant = node.Room.Variants[node.Variant];
            Assert.That(node.Deck, Is.EqualTo(2));
            Assert.That(enemies.Length, Is.EqualTo(variant.Markers.Length));
            Assert.That(enemies.Count(e => e.Duty is AnnexDuty.Carbon or AnnexDuty.Surety), Is.EqualTo(1));
            _machine = enemies.Single(e => e.Duty == duty);
            Assert.That(_machine.Kind, Is.EqualTo(SecurityEnemyKind.Drone));
            Assert.That(_machine.Order, Is.EqualTo(FieldOrder.Standard));
            var slot = System.Array.IndexOf(enemies, _machine);
            Assert.That(node.Room.Prefab.Markers[variant.Markers[slot]].Enemy.Kind, Is.EqualTo(SecurityEnemyKind.Drone));
            Assert.That(((ICombatDamageable)_machine).RewardId, Is.EqualTo(node.Id * 10000 + node.Variant * 100 + variant.Markers[slot] + 1));
            Assert.That(enemies.Where(e => e.Kind == SecurityEnemyKind.WallCrawler).All(e => e.Duty == AnnexDuty.None), Is.True);
            _room = _route.ActiveRoom.transform;
            _player.PlaceAt(_room.TransformPoint(0f, .89f, 4.15f), _room.rotation);
            Physics.SyncTransforms();
            _director.Advance(0d, default);
            Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Active));
            Assert.That(_route.Current.ActiveEnemies, Is.EqualTo(variant.InitialActive));
            Assert.That(_machine.EncounterReady, Is.EqualTo(slot < variant.InitialActive));
            var voice = _machine.GetComponentsInChildren<AudioSource>(true).Single(source => source.name == "Annex / relay");
            Assert.That(voice.spatialBlend, Is.EqualTo(1f));
            Assert.That(voice.outputAudioMixerGroup.name, Is.EqualTo("Enemy Weapons"));
            var mesh = _machine.GetComponentsInChildren<MeshRenderer>(true).Single(draw => draw.name == duty + "Hull");
            Assert.That(mesh.sharedMaterial.shader.isSupported, Is.True);
            Assert.That(mesh.sharedMaterial.IsKeywordEnabled("_EMISSION"), Is.True);
        }

        [UnityTest, Category("MagneticWallPatrol")]
        public IEnumerator LegacyMagneticGuardTraversesARealWallWithoutChangingKind()
        {
            yield return Travel(10, 0, AnnexDuty.Carbon);
            var prior = _director.UsesSecurityGoap;
            _director.UsesSecurityGoap = false;
            var fixture = new GameObject("Magnetic acceptance lane");
            try
            {
                fixture.transform.position = new Vector3(137f, 20f, 165f);
                void Surface(string label, Vector3 center, Vector3 size)
                {
                    var face = new GameObject(label);
                    face.transform.SetParent(fixture.transform, false);
                    face.transform.localPosition = center;
                    face.AddComponent<BoxCollider>().size = size;
                }

                Surface("Floor", new Vector3(0f, -.3f, 4f), new Vector3(10f, .6f, 14f));
                Surface("Climbable East wall", new Vector3(0f, 3f, 6.3f), new Vector3(10f, 6f, .6f));
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Security/Security Unit.prefab");
                Assert.That(prefab, Is.Not.Null);
                var guard = Object.Instantiate(prefab, fixture.transform.TransformPoint(0f, .90f, 0f),
                    Quaternion.identity, fixture.transform).GetComponent<SecurityEnemy>();
                var baseMaximum = guard.Health.Maximum;
                var routeNode = _route.CurrentNode;
                guard.BindEncounter(_director, Object.FindAnyObjectByType<TemporalProjectileEmitter>(), 493001,
                    System.Array.Empty<Transform>(), Vector3.zero);
                var seed = 0;
                do
                {
                    guard.ConfigureEscalation(routeNode, seed++);
                }
                while (!guard.HasMagneticLocomotion && seed < 1000);

                Assert.That(guard.HasMagneticLocomotion, Is.True);
                guard.Initialize(900);
                Assert.That(guard.Health.Maximum, Is.GreaterThan(baseMaximum));
                Assert.That(guard.ScaledDamage(12), Is.GreaterThan(12));
                _player.PlaceAt(fixture.transform.TransformPoint(.9f, .89f, 4.65f), Quaternion.identity);
                Physics.SyncTransforms();

                const float dt = (float)TemporalTimeline.TickDuration;
                var start = guard.transform.position;
                var roof = new AnnexRail.Probe(guard, .90f);
                var certifiedLength = roof.Scan(new Pose(start, guard.transform.rotation), 13f);
                var banked = roof.Keep()?.Banked ?? false;
                var maxHeight = fixture.transform.InverseTransformPoint(start).y;
                var bestAlignment = -1f;
                var maxTravel = 0f;
                var sawPlayer = false;
                var contact = "none";
                var mounted = false;
                for (var frame = 0; frame < 1100; frame++)
                {
                    guard.Simulate(dt);
                    var position = guard.transform.position;
                    var height = fixture.transform.InverseTransformPoint(position).y;
                    var alignment = Vector3.Dot(guard.transform.up, Vector3.back);
                    maxHeight = Mathf.Max(maxHeight, height);
                    maxTravel = Mathf.Max(maxTravel, Vector3.Distance(start, position));
                    sawPlayer |= guard.SeesPlayer;
                    if (alignment > bestAlignment)
                    {
                        bestAlignment = alignment;
                        if (Physics.Raycast(position, -guard.transform.up, out var surface, 1.1f, guard.GeometryMask, QueryTriggerInteraction.Ignore))
                        {
                            contact = surface.collider.name;
                        }
                    }

                    if (alignment > .94f && height > 2.08f)
                    {
                        mounted = true;
                        break;
                    }
                }

                var measurements = $"height {maxHeight:F3}m, alignment {bestAlignment:F3}, travel {maxTravel:F3}m, " +
                    $"contact {contact}, rail {certifiedLength:F3}m/banked {banked}, saw player {sawPlayer}";
                TestContext.WriteLine(measurements);
                Assert.That(mounted, Is.True, "An ordinary guard must rise and rotate onto actual support: " + measurements);
                Assert.That(guard.Kind, Is.EqualTo(SecurityEnemyKind.Guard));
                Assert.That(Physics.Raycast(guard.transform.position, -guard.transform.up, out var support,
                    1.1f, guard.GeometryMask, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(support.collider.name, Is.EqualTo("Climbable East wall"));

                var downward = new Pose(guard.transform.position, Quaternion.LookRotation(Vector3.down, Vector3.back));
                Assert.That(roof.Scan(downward, 10f), Is.GreaterThan(3f));
                var descent = roof.Keep();
                Assert.That(descent.Banked && Vector3.Dot(descent[descent.Count-1].Pose.up, Vector3.up) > .98f, Is.True,
                    "The mounted chassis must have a continuous bank back onto the real floor.");
                for (float distance = 0f; distance < descent.Length; distance += .12f)
                    Assert.That(roof.Valid(descent.At(distance), true), Is.True);
            }
            finally
            {
                _director.UsesSecurityGoap = prior;
                Object.Destroy(fixture);
            }
        }

        [UnityTest, Category("MagneticWallPatrol")]
        public IEnumerator GoapGuardClimbsToRegainFireButStaysOnOpenFloor()
        {
            yield return Travel(10, 0, AnnexDuty.Carbon);
            Assert.That(_director.UsesSecurityGoap, Is.True);
            var fixture = new GameObject("GOAP magnetic and floor lanes");
            try
            {
                fixture.transform.position = new Vector3(137f, 20f, 165f);
                GameObject Surface(string label, Vector3 center, Vector3 size)
                {
                    var face = new GameObject(label);
                    face.transform.SetParent(fixture.transform, false);
                    face.transform.localPosition = center;
                    face.AddComponent<BoxCollider>().size = size;
                    return face;
                }

                Surface("Floor", new Vector3(0f, -.3f, 3f), new Vector3(10f, .6f, 12f));
                Surface("Back wall", new Vector3(0f, 3.5f, 6.3f), new Vector3(10f, 7f, .6f));
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Security/Security Unit.prefab");
                var start = fixture.transform.TransformPoint(0f, .90f, 0f);
                var guard = Object.Instantiate(prefab, start, Quaternion.identity, fixture.transform).GetComponent<SecurityEnemy>();
                var node = _route.CurrentNode;
                var actOne = new RouteNode(node.Id, node.Depth, node.Room, node.Variant, node.Reward, 1);
                guard.BindEncounter(_director, Object.FindAnyObjectByType<TemporalProjectileEmitter>(), 493001,
                    System.Array.Empty<Transform>(), Vector3.zero);
                var winning = -1;
                var actOneCount = 0;
                var actTwoCount = 0;
                for (var seed = 0; seed < 1000; seed++)
                {
                    guard.ConfigureEscalation(actOne, seed);
                    if (guard.HasMagneticLocomotion)
                    {
                        actOneCount++;
                        winning = seed;
                    }
                    guard.ConfigureEscalation(node, seed);
                    if (guard.HasMagneticLocomotion) actTwoCount++;
                }
                Debug.Log($"E04 actual magnetic grants in 1,000 seeds: {actOneCount}/{actTwoCount}");
                Assert.That(actOneCount, Is.InRange(175, 305));
                Assert.That(actTwoCount, Is.InRange(515, 695));
                guard.ConfigureEscalation(actOne, winning);
                guard.Initialize(900);

                _player.PlaceAt(fixture.transform.TransformPoint(0f, .89f, 4.5f), Quaternion.identity);
                Physics.SyncTransforms();
                const float dt = (float)TemporalTimeline.TickDuration;
                var openMount = 0f;
                for (var frame = 0; frame < 360; frame++)
                {
                    guard.Simulate(dt);
                    openMount = Mathf.Max(openMount, Vector3.Angle(guard.transform.up, Vector3.up));
                }
                Assert.That(guard.SeesPlayer, Is.True);
                Assert.That(guard.Attacks, Is.GreaterThan(0));
                Assert.That(openMount, Is.LessThan(3f), "Do not climb because the capability happened to roll.");
                Assert.That(guard.SurfaceChoices, Is.Zero);

                // A low cover ring hides the target from ground poses. A bank onto the real back
                // wall above it can restore a clean shot; floor movement cannot cross the cover.
                Surface("South cover", new Vector3(0f, .85f, 3.6f), new Vector3(2f, 1.7f, .20f));
                Surface("North cover", new Vector3(0f, .85f, 5.4f), new Vector3(2f, 1.7f, .20f));
                Surface("West cover", new Vector3(-1f, .85f, 4.5f), new Vector3(.20f, 1.7f, 2f));
                Surface("East cover", new Vector3(1f, .85f, 4.5f), new Vector3(.20f, 1.7f, 2f));
                Physics.SyncTransforms();

                var top = 0f;
                var wallFrames = 0;
                var shotsBefore = guard.Attacks;
                var firedFromWall = false;
                var changedLane = false;
                for (var frame = 0; frame < 1320; frame++)
                {
                    guard.Simulate(dt);
                    if (frame == 0 || frame % 30 == 0 && frame <= 360 || frame == 1319)
                        TestContext.WriteLine($"occluded tick {frame}: {guard.WallDiagnostic}");
                    if (guard.SurfaceChoices > 0 && !changedLane)
                    {
                        changedLane = true;
                        _player.PlaceAt(fixture.transform.TransformPoint(.37f, .89f, 4.65f), Quaternion.identity);
                        Physics.SyncTransforms();
                    }
                    if (Vector3.Dot(guard.transform.up, Vector3.back) < .94f) continue;
                    top = Mathf.Max(top, fixture.transform.InverseTransformPoint(guard.transform.position).y);
                    wallFrames++;
                    if (guard.Attacks > shotsBefore && top > 2.1f)
                    {
                        firedFromWall = true;
                        break;
                    }
                }
                TestContext.WriteLine($"wall height {top:F2}, supported frames {wallFrames}, shots {guard.Attacks - shotsBefore}");
                Assert.That(firedFromWall && changedLane, Is.True, "The same Act I guard must regain a shot after the target changes position.");
                Assert.That(guard.SurfaceChoices, Is.GreaterThan(0));
                Assert.That(guard.SurfaceTraversals, Is.GreaterThan(0));
                Assert.That(guard.SurfaceShots, Is.GreaterThan(0));
                Assert.That(Physics.Raycast(guard.transform.position, -guard.transform.up, out var support,
                    1.2f, guard.GeometryMask, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(support.collider.name, Is.EqualTo("Back wall"));
            }
            finally
            {
                Object.Destroy(fixture);
            }
        }

        [UnityTest]
        public IEnumerator HurtGuardChoosesPhysicalCoverWarnsAndFiresAroundItsSide() => CheckDeskCover(false);

        [UnityTest]
        public IEnumerator HurtGuardCanApproachDeskCoverAroundALowBarrier() => CheckDeskCover(true);

        [UnityTest]
        public IEnumerator MovingGuardReplansToTheSameCoverWhenTheAisleCloses() => CheckDeskCover(true, true);

        private IEnumerator CheckDeskCover(bool detour, bool closeDuringApproach = false)
        {
            yield return Travel(10, 0, AnnexDuty.Carbon);
            var fixture = new GameObject("Generated cover acceptance");
            try
            {
                fixture.transform.position = new Vector3(137f, 20f, 165f);
                void Surface(string label, Vector3 center, Vector3 size)
                {
                    var face = new GameObject(label);
                    face.transform.SetParent(fixture.transform, false);
                    face.transform.localPosition = center;
                    face.AddComponent<BoxCollider>().size = size;
                }
                Surface("Floor", new Vector3(0f, -.3f, 3f), new Vector3(10f, .6f, 12f));
                Surface("Desk divider", new Vector3(.75f, .95f, 2.4f), new Vector3(1f, 1.90f, .64f));
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Security/Security Unit.prefab");
                var start = fixture.transform.TransformPoint(-1.25f, .90f, 0f);
                var guard = Object.Instantiate(prefab, start, Quaternion.identity, fixture.transform).GetComponent<SecurityEnemy>();
                guard.BindEncounter(_director, Object.FindAnyObjectByType<TemporalProjectileEmitter>(), 493011,
                    System.Array.Empty<Transform>(), Vector3.zero);
                guard.Initialize(4);
                var torso = guard.GetComponentsInChildren<BoxCollider>(true).Single(box => box.name == "Peek torso (temporal hit proxy)");
                _player.PlaceAt(fixture.transform.TransformPoint(1.5f, .89f, 5.2f), Quaternion.identity);
                Physics.SyncTransforms();
                const float dt = (float)TemporalTimeline.TickDuration;
                for (var frame = 0; frame < 16; frame++) guard.Simulate(dt);
                Assert.That(guard.SeesPlayer, Is.True);
                guard.Capture(0);
                Assert.That(_director.DamageTarget(guard, guard.Body, 4f, out _).Amount, Is.GreaterThan(0));

                void CloseAisle()
                {
                    Surface("Low aisle barrier", new Vector3(-.72f, .34f, .85f), new Vector3(1.42f, .68f, .24f));
                    Physics.SyncTransforms();
                }
                if (detour && !closeDuringApproach) CloseAisle();
                var walked = 0f;
                var origin = guard.transform.position;
                var last = origin;
                Vector3? firstCover = null;
                var tells = 0;
                var shotsAtTell = guard.Attacks;
                var footAtTell = Vector3.zero;
                for (var frame = 0; frame < 720 && guard.CoverShots == 0; frame++)
                {
                    guard.Simulate(dt);
                    var foot = guard.transform.position;
                    walked += Vector3.Distance(last, foot);
                    last = foot;
                    if (!firstCover.HasValue && guard.ReservedCoverFoot.HasValue)
                    {
                        firstCover = guard.ReservedCoverFoot;
                        if (closeDuringApproach) CloseAisle();
                    }
                    if (guard.CurrentCoverPhase != CoverPhase.Telegraph) continue;
                    if (tells == 0)
                    {
                        shotsAtTell = guard.Attacks;
                        footAtTell = guard.transform.position;
                    }
                    tells++;
                    Assert.That(guard.Attacks, Is.EqualTo(shotsAtTell), "No damage during the lean telegraph.");
                }

                TestContext.WriteLine($"choices {guard.CoverChoices}, tell frames {tells}, shots {guard.CoverShots}, offset {guard.CoverOffset}");
                Assert.That(guard.ReservedCoverFoot, Is.Not.Null);
                if (detour)
                {
                    Assert.That(guard.ReservedCoverFoot, Is.EqualTo(firstCover), "Keep the committed cover across the detour.");
                    Assert.That(guard.CoverChoices, Is.EqualTo(1));
                    var direct = Vector3.Distance(origin, last);
                    TestContext.WriteLine($"Cover route {walked:F2} m vs straight {direct:F2} m.");
                    Assert.That(walked, Is.GreaterThan(direct + .15f));
                }
                Assert.That(tells, Is.GreaterThan(10));
                Assert.That(guard.CoverChoices, Is.GreaterThan(0));
                Assert.That(guard.CoverShots, Is.GreaterThan(0));
                Assert.That(Vector3.Distance(footAtTell, guard.transform.position), Is.LessThan(.06f));
                Assert.That(torso.enabled, Is.True);
                Assert.That(guard.CoverOffset.magnitude, Is.GreaterThan(.33f));
                Assert.That(_director.DamageTarget(guard, torso, 3f, out _).Amount, Is.GreaterThan(0),
                    "The visible leaned torso must be a real damageable hitbox.");

                // Rewind a living actor into its earlier neutral pose; no reservation or displaced hitbox remains.
                guard.Restore(0);
                Assert.That(torso.enabled, Is.False);
                Assert.That(guard.CoverOffset, Is.EqualTo(Vector3.zero));
                Assert.That(guard.ReservedCoverFoot, Is.Null);
            }
            finally
            {
                Object.Destroy(fixture);
            }
        }

        [UnityTest]
        public IEnumerator CampaignHumansUsePlannerAcrossBothDecksWhenPlayerChangesLane()
        {
            yield return Travel(10, 0, AnnexDuty.Carbon);
            _director.ExecutorTestInvulnerable = true;
            var decks = new HashSet<int>();
            foreach (var depth in new[] { 0, 1, 10 })
            {
                Assert.That(_route.DebugTravelCampaign(depth, 0), Is.True);
                var until = Time.realtimeSinceStartup + 15f;
                while (_route.Transferring && Time.realtimeSinceStartup < until) yield return null;
                var room = _route.ActiveRoom.transform;
                _player.PlaceAt(room.TransformPoint(0f, .89f, 4.15f), room.rotation);
                Physics.SyncTransforms();
                _director.Advance(0d, default);
                Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Active));
                var members = _route.Current.Enemies.Where(e => e.EncounterReady && e.Duty == AnnexDuty.None &&
                    e.Kind is SecurityEnemyKind.Guard or SecurityEnemyKind.Enforcer).ToArray();
                var start = members.Select(e => e.transform.position).ToArray();
                var intents = new HashSet<SecurityIntent>();
                var sample = start.ToArray();
                var lastDirection = new Vector3[members.Length];
                var legLength = new float[members.Length];
                var distance = new float[members.Length];
                var shortReversals = new int[members.Length];
                var trace = new List<string>();
                for (int tick = 0; tick < 600; tick++)
                {
                    if (tick == 250)
                    {
                        _player.PlaceAt(room.TransformPoint(1.6f, .89f, 5.2f), room.rotation);
                        Physics.SyncTransforms();
                    }
                    Tick();
                    for (int i = 0; i < members.Length; i++)
                    {
                        var e = members[i];
                        intents.Add(e.CurrentSecurityIntent);
                        if (tick % 12 != 11) continue;
                        var pos = e.transform.position;
                        var stride = pos - sample[i];
                        sample[i] = pos;
                        if (stride.sqrMagnitude > .0004f)
                        {
                            distance[i] += stride.magnitude;
                            if (Vector3.Dot(lastDirection[i], stride.normalized) < -.5f)
                            {
                                if (legLength[i] < .8f) shortReversals[i]++;
                                legLength[i] = 0f;
                            }
                            legLength[i] += stride.magnitude;
                            lastDirection[i] = stride.normalized;
                        }
                        if (tick % 60 == 59)
                        {
                            var local = room.InverseTransformPoint(pos);
                            trace.Add($"{tick}:{i} ({local.x:F2},{local.z:F2}) {e.CurrentSecurityIntent}");
                        }
                    }
                }
                TestContext.WriteLine($"{_route.CurrentNode.Room.Id}/{_route.CurrentNode.Variant}: {members.Length} active humans, intents={string.Join(",", intents)}. {string.Join("; ", trace)}");
                for (int i = 0; i < members.Length; i++)
                {
                    TestContext.WriteLine($"Actor {i} {members[i].Kind}: route {distance[i]:F2} m, short reversals {shortReversals[i]}, shots {members[i].Attacks}.");
                    Assert.That(shortReversals[i], Is.LessThan(2), "Do not repeatedly pace between adjacent points.");
                    Assert.That(distance[i] > 1f || members[i].Attacks > 0, Is.True, "An active actor must move or engage.");
                }
                if (members.Length == 0) continue;
                Assert.That(intents, Does.Contain(SecurityIntent.Fire));
                Assert.That(members.Max(e => e.Attacks), Is.Positive);
                decks.Add(_route.CurrentNode.Deck);
            }
            Assert.That(decks, Is.EquivalentTo(new[] { 1, 2 }));
        }

        [UnityTest, Category("MagneticWallPatrol")]
        public IEnumerator CampaignMagneticPatrolDeploysAndTravelsOnRealWallsOnBothDecks()
            => CampaignWallPatrol(362);

        [UnityTest, Category("MagneticWallPatrol")]
        public IEnumerator AnotherCampaignSeedUsesSupportedWallPositions() => CampaignWallPatrol(42);

        private IEnumerator CampaignWallPatrol(int seed)
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var oldRoute = Object.FindAnyObjectByType<SectorRoute>();
            oldRoute.Progression.DebugRestartWithSeed(seed);
            for (int i = 0; i < 180; i++)
            {
                yield return null;
                _route = Object.FindAnyObjectByType<SectorRoute>();
                if (_route != null && _route != oldRoute && _route.Progression.Seed == seed) break;
            }
            Assert.That(_route.Progression.Seed, Is.EqualTo(seed));
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _player.enabled = false;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _director.ExecutorTestInvulnerable = true;
            var wall = new int[2];
            var moving = new int[2];
            var capable = new int[2];
            var eligible = new int[2];
            foreach (var depth in new[] { 1, 2, 3, 10, 11, 12 })
            {
                Assert.That(_route.DebugTravelCampaign(depth, 0), Is.True);
                while (_route.Transferring) yield return null;
                var frame = _route.ActiveRoom.transform;
                _player.PlaceAt(frame.TransformPoint(0f, .89f, 4.15f), frame.rotation);
                Physics.SyncTransforms();
                _director.Advance(0d, default);
                var deck = _route.CurrentNode.Deck - 1;
                var actors = _route.Current.Enemies;
                Assert.That(actors.Length, Is.EqualTo(_route.CurrentNode.Room.Variants[_route.CurrentNode.Variant].Markers.Length));
                eligible[deck] += actors.Count(a => SecurityEnemy.CanGrantMagnetic(deck + 1, a.Kind, a.Duty));
                capable[deck] += actors.Count(a => a.HasMagneticLocomotion);
                foreach (var a in actors.Where(a => a.HasMagneticLocomotion && Mathf.Abs(Vector3.Dot(a.transform.up, frame.up)) < .2f))
                {
                    Assert.That(Physics.Raycast(a.transform.position, -a.transform.up, out var support, 1.4f, a.GeometryMask,
                        QueryTriggerInteraction.Ignore) && support.transform.IsChildOf(frame), Is.True, a.name);
                    Assert.That(Vector3.Dot(support.normal, a.transform.up), Is.GreaterThan(.95f), a.name);
                    foreach (var other in actors)
                        if (other != a) Assert.That(Vector3.Distance(a.transform.position, other.transform.position), Is.GreaterThan(.85f));
                    wall[deck]++;
                }

                var live = actors.Where(a => a.EncounterReady && a.HasMagneticLocomotion &&
                    Mathf.Abs(Vector3.Dot(a.transform.up, frame.up)) < .2f).ToArray();
                var start = live.Select(a => a.transform.position).ToArray();
                var previous = start.ToArray();
                var up = live.Select(a => a.transform.up).ToArray();
                var displacement = new float[live.Length];
                for (int tick = 0; tick < 240 && live.Length > 0; tick++)
                {
                    if (tick == 115)
                    {
                        _player.PlaceAt(frame.TransformPoint(2f, .89f, 5.2f), frame.rotation);
                        Physics.SyncTransforms();
                    }
                    Tick();
                    for (int i = 0; i < live.Length; i++)
                    {
                        var actor = live[i];
                        var pos = actor.transform.position;
                        Assert.That(Vector3.Distance(previous[i], pos), Is.LessThan(.13f), "One 120 Hz tick may not teleport the actor.");
                        previous[i] = pos;
                        if (Vector3.Dot(actor.transform.up, up[i]) < .99f) continue;
                        Assert.That(Physics.Raycast(pos, -actor.transform.up, out var hit, 1.45f, actor.GeometryMask,
                            QueryTriggerInteraction.Ignore) && hit.transform.IsChildOf(frame), Is.True, "Wall walk lost support.");
                        displacement[i] = Mathf.Max(displacement[i], Vector3.ProjectOnPlane(pos - start[i], up[i]).magnitude);
                    }
                }
                moving[deck] += displacement.Count(m => m > .60f);
                Debug.Log($"E04 {_route.CurrentNode.Room.Id}: wall patrols active={live.Length}, tangent distances=[{string.Join(",", displacement)}]");
            }
            Debug.Log($"E04 seed={seed} Eligible={string.Join(",", eligible)} magnetic={string.Join(",", capable)} on wall={string.Join(",", wall)} moved={string.Join(",", moving)}");
            Assert.That(wall, Is.All.GreaterThan(0), "Spawn on real walls in both campaign decks.");
            Assert.That(moving, Is.All.GreaterThan(0), "At least one live wall patrol per deck must move along the surface.");
        }

        [UnityTest]
        public IEnumerator HumanLocomotionUsesFasterCampaignSpeedsWithoutSpeedingDrones()
        {
            yield return Travel(10, 0, AnnexDuty.Carbon);
            var fixture = new GameObject("Isolated movement lane");
            try
            {
                var advance = typeof(SecurityEnemy).GetMethod("TryMove", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);
                foreach (var (asset, expected) in new[] { ("Security Unit", 5.25f), ("Compliance Enforcer", 3f),
                    ("Surveillance Drone", 4.5f) })
                {
                    var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Security/{asset}.prefab");
                    var start = new Vector3(145f, 20f, 150f);
                    var actor = Object.Instantiate(prefab, start, Quaternion.identity, fixture.transform).GetComponent<SecurityEnemy>();
                    actor.BindEncounter(_director, _director.PlayerProjectiles, 493015, System.Array.Empty<Transform>(), Vector3.one * 10);
                    actor.Initialize(4);
                    const float dt = 1f / 60f;
                    for (int tick = 0; tick < 60; tick++)
                        Assert.That(advance.Invoke(actor, new object[] { Vector3.forward, dt }), Is.True);
                    var distance = Vector3.Distance(start, actor.transform.position);
                    TestContext.WriteLine($"{asset}: {distance:F3} metres in one simulation second.");
                    Assert.That(distance, Is.EqualTo(expected).Within(.002f), asset);
                    actor.gameObject.SetActive(false);
                }
            }
            finally { Object.Destroy(fixture); }
        }

        [UnityTest]
        public IEnumerator EnforcerKeepsShieldForwardAndInjuryCuesDoNotReplayOnRestore()
        {
            yield return Travel(10, 0, AnnexDuty.Carbon);
            var fixture = new GameObject("Shield posture and damage sound");
            var sounds = new List<Vector3>();
            void Hear(FieldCue cue, Vector3 origin)
            {
                if (cue == FieldCue.EnforcerHit) sounds.Add(origin);
            }

            try
            {
                fixture.transform.position = new Vector3(137f, 20f, 165f);
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Security/Compliance Enforcer.prefab");
                var enforcer = Object.Instantiate(prefab, fixture.transform.position, Quaternion.identity, fixture.transform)
                    .GetComponent<SecurityEnemy>();
                enforcer.BindEncounter(_director, Object.FindAnyObjectByType<TemporalProjectileEmitter>(), 493011,
                    System.Array.Empty<Transform>(), Vector3.zero);
                enforcer.Initialize(4);
                var rig = enforcer.GetComponentInChildren<ComplianceEnforcerRig>();
                var shield = enforcer.SpawnShield.transform;
                rig.PlaceShield(new SecurityEnemy.AiState { State = SecurityEnemyState.Aiming, Pitch = 0f });
                var relaxed = shield.rotation;
                rig.PlaceShield(new SecurityEnemy.AiState { State = SecurityEnemyState.Aiming, Pitch = 88f });
                Assert.That(Quaternion.Angle(shield.rotation, relaxed), Is.LessThan(.01f),
                    "The weapon can aim up without the carried shield following the aim.");
                Assert.That(Vector3.Dot(shield.forward, enforcer.transform.forward), Is.GreaterThan(.99f));

                enforcer.Capture(0);
                _director.FieldSound += Hear;
                var hurt = _director.DamageTarget(enforcer, enforcer.Body, 4f, out _);
                Assert.That(hurt.Amount, Is.GreaterThan(0));
                _director.DamageTarget(enforcer, enforcer.Body, 4f, out _);
                Assert.That(sounds.Count, Is.EqualTo(1), "Bursts should not stack injury sounds on the same actor.");
                Assert.That(Vector3.Distance(sounds[0], enforcer.transform.position), Is.LessThan(.001f));
                enforcer.Restore(0);
                Assert.That(sounds.Count, Is.EqualTo(1), "Restoring health must not replay a hurt sound.");
                enforcer.SetEncounterReady(false);
                var killed = _director.DamageTarget(enforcer, enforcer.Body, 100000f, out _);
                Assert.That(killed.Amount, Is.Zero, "A waiting reinforcement must not become damageable.");
                Assert.That(sounds.Count, Is.EqualTo(1));
            }
            finally
            {
                _director.FieldSound -= Hear;
                Object.Destroy(fixture);
            }
        }

        [UnityTest]
        public IEnumerator SpoolTransferKeepsItsOwnSocketsAndReaderWardAssignment()
        {
            yield return Travel(10, 1, AnnexDuty.Carbon);
            Assert.That(_route.CurrentNode.Room.Id, Is.EqualTo("annex-spool"));
            Assert.That(_route.Current.Enemies.Count(e => e.Duty == AnnexDuty.Ward), Is.EqualTo(1));
        }

        // The live authored actor has already arrived through the campaign.
        // Place the combat fixture in the open entry lane, independent of patrol RNG.
        private void StageDuel()
        {
            Assert.That(_machine.EncounterReady, Is.True);
            _machine.transform.SetPositionAndRotation(_room.TransformPoint(0f, 1.86f, 6.85f),
                Quaternion.LookRotation(-_room.forward, _room.up));
            _machine.Initialize(_director.WorldTimeline.Capacity);
            _machine.BeginDispatch();
            _director.Energy.Recharge();
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator CrossIndexImprintStaysPutSlowsRewindsAndCancelsOnDamage()
        {
            yield return Travel(10, 0, AnnexDuty.Carbon);
            Assert.That(_route.CurrentNode.Room.Id, Is.EqualTo("annex-index"));
            StageDuel();
            var ink = _machine.GetComponentsInChildren<LineRenderer>(true).Where(l => l.name == "Impression").ToArray();
            Assert.That(ink.Length, Is.EqualTo(4));
            Tick(55);
            Assert.That(_machine.DirectionLocked, Is.False, "Dispatch grace must remain intact.");
            for (var n = 0; n < 220 && !_machine.DirectionLocked; n++) Tick();
            Assert.That(_machine.DirectionLocked, Is.True);
            Assert.That(ink.All(l => l.enabled), Is.True);
            var point = _machine.CarbonCenter;
            var seconds = _machine.PhaseRemaining;
            Tick(30, TemporalMode.BulletTime);
            Assert.That(_machine.PhaseRemaining, Is.InRange(seconds - .15f, seconds - .001f));
            Tick(20);
            var before = _machine.PhaseRemaining;
            Tick(8, TemporalMode.Override);
            Assert.That(_machine.PhaseRemaining, Is.GreaterThan(before));
            Tick(2);
            _player.PlaceAt(_room.TransformPoint(0f, .89f, 6.15f), _room.rotation);
            Physics.SyncTransforms();
            Tick(1);
            Assert.That(Vector3.Distance(_machine.CarbonCenter, point), Is.LessThan(.001f));
            if (_machine.EscalationShield > 0f)
            {
                _director.DamageTarget(_machine, _machine.Body, _machine.EscalationShield + 1f, out _);
            }

            Assert.That(_director.DamageTarget(_machine, _machine.Body, 1, out _).Amount, Is.EqualTo(1));
            Tick(1);
            Assert.That(_machine.DirectionLocked, Is.False);
            Assert.That(_machine.Cooldown, Is.GreaterThan(1.9f));
            Assert.That(ink.All(l => !l.enabled), Is.True);
            Tick(145);
            Assert.That(_machine.Attacks, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ImprintDamagesOnceAtTheLockedSpotAndARealExitAvoidsIt()
        {
            yield return Travel(10, 0, AnnexDuty.Carbon);
            StageDuel();
            Assert.That(_director.ExecutorTestInvulnerable, Is.False);
            // Isolate only time integration here so other enemies cannot
            // contribute damage to this measurement. No test damage call.
            const float dt = (float)TemporalTimeline.TickDuration;
            for (var n = 0; n < 220 && !_machine.DirectionLocked; n++) _machine.Simulate(dt);
            Assert.That(_machine.DirectionLocked, Is.True);
            var point = _machine.CarbonCenter;
            var old = _player.Combat.Health.Current;
            _machine.Capture(0);
            _player.PlaceAt(_room.TransformPoint(0f, .89f, 6.25f), _room.rotation);
            Physics.SyncTransforms();
            for (var n = 0; n < 171; n++) _machine.Simulate(dt);
            Assert.That(_machine.Attacks, Is.EqualTo(1u));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(old));
            _machine.Restore(0);
            _player.PlaceAt(_room.TransformPoint(0f, .89f, 4.15f), _room.rotation);
            Physics.SyncTransforms();
            Assert.That(Vector3.Distance(_machine.CarbonCenter, point), Is.LessThan(.001f));
            for (var n = 0; n < 171; n++) _machine.Simulate(dt);
            Assert.That(_machine.Attacks, Is.EqualTo(1u));
            Assert.That(old - _player.Combat.Health.Current, Is.EqualTo(_machine.ScaledDamage(13)));
        }

        private IEnumerator StartRelay()
        {
            yield return Travel(11, 0, AnnexDuty.Surety);
            Assert.That(_route.CurrentNode.Room.Id, Is.EqualTo("annex-relay"));
            StageDuel();
            var reader = _route.Current.Enemies.Single(e => e.Duty == AnnexDuty.Reader);
            // The auditor root is not its foot. Ground the actual pedestal:
            // a root on y=0 buries the Body center and correctly fails line-of-sight.
            var probe = _room.TransformPoint(1.22f, 1.65f, 5.86f);
            Assert.That(Physics.Raycast(probe, -_room.up, out var floor, 2.2f, reader.GeometryMask, QueryTriggerInteraction.Ignore), Is.True);
            var fixedBase = reader.GetComponent<SecurityEnemyPresentation>().FixedBase;
            reader.transform.rotation = Quaternion.FromToRotation(reader.transform.up, floor.normal) * reader.transform.rotation;
            reader.transform.position += floor.point - fixedBase.position;
            Physics.SyncTransforms();
            var center = reader.Body.bounds.center;
            Assert.That(Vector3.Dot(center - floor.point, _room.up), Is.GreaterThan(.5f), "Target must be above the surface.");
            Assert.That(Physics.Linecast(_machine.AttackOrigin, center, _machine.GeometryMask, QueryTriggerInteraction.Ignore), Is.False, "Shielding cannot tunnel through cover.");
            for (var n = 0; n < 245 && _machine.BondTarget == null; n++) Tick();
            Assert.That(_machine.BondTarget, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator RelayOpenClaspSealsOnlyOnProtectionAndClearsBehindCover()
        {
            yield return StartRelay();
            var ally = _machine.BondTarget;
            var lines = _machine.GetComponentsInChildren<LineRenderer>(true).Where(l => l.name == "Bond").ToArray();
            Assert.That(lines.Length, Is.EqualTo(4));
            Assert.That(lines.All(l => l.enabled && l.useWorldSpace && !l.loop), Is.True);
            Assert.That(_machine.Covers(ally), Is.False);
            var jaws = lines.Where(l => l.positionCount == 32).ToArray();
            var strands = lines.Where(l => l.positionCount == 33).ToArray();
            Assert.That(jaws.Length, Is.EqualTo(2));
            Assert.That(strands.Length, Is.EqualTo(2));
            var bounds = ally.Body.bounds;
            foreach (var jaw in jaws)
            {
                Assert.That(Vector3.Distance(jaw.GetPosition(0), bounds.center), Is.GreaterThan(.6f), "Show the intended recipient on the first frame.");
                Assert.That(Vector3.Distance(jaw.GetPosition(0), jaw.GetPosition(jaw.positionCount - 1)), Is.GreaterThan(.45f));
            }

            Tick(38);
            Assert.That(_machine.Covers(ally), Is.False);
            Assert.That(lines.All(l => l.enabled && !l.loop), Is.True);
            Vector3 Gap(int index) => strands[0].GetPosition(index) - strands[1].GetPosition(index);
            Assert.That(Vector3.Cross(Gap(6), Gap(18)).magnitude, Is.GreaterThan(.002f), "Both strands must not project into one line edge-on.");
            for (var n = 0; n < 48 && !_machine.Covers(ally); n++)
            {
                Tick();
            }

            Assert.That(_machine.Covers(ally), Is.True);
            Assert.That(jaws.All(l => l.loop && l.enabled), Is.True);
            foreach (var strand in strands)
            {
                Assert.That(Vector3.Distance(strand.GetPosition(strand.positionCount - 1), ally.Body.bounds.center), Is.LessThan(.002f));
            }

            Tick(8, TemporalMode.Override);
            Assert.That(_machine.BondTarget, Is.SameAs(ally));
            Assert.That(_machine.Covers(ally), Is.False);
            Assert.That(jaws.All(l => !l.loop && l.enabled), Is.True, "Rewinding through the seal must reopen the clasp.");
            Tick(20);
            Assert.That(_machine.Covers(ally), Is.True);
            Assert.That(jaws.All(l => l.loop && l.enabled), Is.True);
            Assert.That(_machine.GetComponentsInChildren<LineRenderer>(true).Where(l => l.name == "Bond"), Is.EquivalentTo(lines));

            var block = new GameObject("Relay occluder");
            try
            {
                block.transform.position = Vector3.Lerp(_machine.AttackOrigin, ally.Body.bounds.center, .5f);
                block.AddComponent<BoxCollider>().size = Vector3.one * .12f;
                Physics.SyncTransforms();
                Assert.That(Physics.Linecast(_machine.AttackOrigin, ally.Body.bounds.center, _machine.GeometryMask, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(_machine.Covers(ally), Is.False);
                Tick();
                Assert.That(_machine.BondTarget, Is.Null);
                Assert.That(lines.All(l => !l.enabled), Is.True);
            }
            finally
            {
                Object.Destroy(block);
            }
        }

        [UnityTest]
        public IEnumerator AShieldAbsorbsTheBreakingShotAndItsDurabilityAndReadoutRewind()
        {
            yield return Travel(10, 0, AnnexDuty.Carbon);
            StageDuel();
            var seed = 0;
            do
            {
                _machine.ConfigureEscalation(_route.CurrentNode, seed++);
                _machine.ResetState();
            }
            while (_machine.EscalationShield <= 0f && seed < 1000);

            var shield = _machine.EscalationShield;
            var before = _machine.Health.Current;
            Assert.That(shield, Is.GreaterThan(2f));
            Assert.That(_machine.EscalationReadoutRemaining, Is.Zero);
            _machine.Capture(0);
            var absorbed = _director.DamageTarget(_machine, _machine.Body, 2, out _);
            Assert.That(absorbed.Amount, Is.Zero);
            Assert.That(absorbed.Absorbed, Is.True);
            Assert.That(_machine.EscalationShield, Is.EqualTo(shield - 2f));
            Assert.That(_machine.EscalationReadoutRemaining, Is.GreaterThan(3f));
            Assert.That(_machine.Health.Current, Is.EqualTo(before));
            Assert.That(_director.DamageTarget(_machine, _machine.Body, shield + 99f, out _).Amount, Is.Zero);
            Assert.That(_machine.EscalationShield, Is.Zero);
            Assert.That(_machine.Health.Current, Is.EqualTo(before));
            Assert.That(_director.DamageTarget(_machine, _machine.Body, 4, out _).Amount, Is.EqualTo(4));
            _machine.Restore(0);
            Assert.That(_machine.EscalationReadoutRemaining, Is.Zero);
            Assert.That(_machine.EscalationShield, Is.EqualTo(shield));
            Assert.That(_machine.Health.Current, Is.EqualTo(before));

            var breach = _route.Progression.DebugDefinitions.Single(item => item.Id == UpgradeId.ShieldBreaker);
            foreach (var bonus in new[] { .20f, .30f, .50f })
            {
                Assert.That(_route.Progression.Build.Acquire(breach), Is.True);
                var blockedByShield = _director.DamageTarget(_machine, _machine.Body, 2f, out _);
                Assert.That(blockedByShield.Absorbed, Is.True);
                Assert.That(_machine.EscalationShield, Is.EqualTo(shield - 2f * (1f + bonus)).Within(.0001f));
                Assert.That(_machine.Health.Current, Is.EqualTo(before));
                Assert.That(_director.DamageTarget(_machine, _machine.Body, shield + 99f, out _).Amount, Is.Zero);
                Assert.That(_director.DamageTarget(_machine, _machine.Body, 4f, out _).Amount, Is.EqualTo(4),
                    "Shield damage is not a multiplier on exposed health.");
                _machine.Restore(0);
            }
        }

        [UnityTest]
        public IEnumerator RelayBondFullyCoversOneUnitAndBreaksImmediatelyOnHit()
        {
            yield return StartRelay();
            var ally = _machine.BondTarget;
            Assert.That(_machine.Covers(ally), Is.False, "The braid must finish before armor activates.");
            for (var n = 0; n < 85 && !_machine.Covers(ally); n++) Tick();
            Assert.That(_machine.Covers(ally), Is.True);
            Assert.That(_route.Current.Enemies.Count(e => _machine.Covers(e)), Is.EqualTo(1));
            Assert.That(_machine.Covers(_machine), Is.False);
            Tick(27);
            var allyHealth = ally.Health.Current;
            var allyShield = ally.EscalationShield;
            var breach = _route.Progression.DebugDefinitions.Single(item => item.Id == UpgradeId.ShieldBreaker);
            for (var level = 0; level < 3; level++) Assert.That(_route.Progression.Build.Acquire(breach), Is.True);
            var block = _director.DamageTarget(ally, ally.Body, 10, out _);
            Assert.That(block.Amount, Is.Zero);
            Assert.That(block.Absorbed, Is.True);
            var colliders = new List<Collider>();
            ally.CollectColliders(colliders);
            foreach (var collider in colliders.Where(candidate => candidate != ally.Body))
            {
                var linkedHit = _director.DamageTarget(ally, collider, 12, out var weak);
                Assert.That(linkedHit.Amount, Is.Zero);
                Assert.That(weak, Is.False);
            }

            Assert.That(ally.Health.Current, Is.EqualTo(allyHealth));
            Assert.That(ally.EscalationShield, Is.EqualTo(allyShield), "The bond intercepts before personal shielding.");
            if (_machine.EscalationShield > 0f)
            {
                _director.DamageTarget(_machine, _machine.Body, _machine.EscalationShield + 1f, out _);
            }

            Assert.That(_director.DamageTarget(_machine, _machine.Body, 1, out _).Amount, Is.EqualTo(1));
            Assert.That(_machine.Covers(ally), Is.False);
            if (allyShield > 0f)
            {
                _director.DamageTarget(ally, ally.Body, allyShield + 1f, out _);
            }

            Assert.That(_director.DamageTarget(ally, ally.Body, 10, out _).Amount, Is.GreaterThan(0));
            Tick(1);
            Assert.That(_machine.GetComponentsInChildren<LineRenderer>(true).Where(l => l.name == "Bond").All(l => !l.enabled), Is.True);
            Assert.That(_machine.Cooldown, Is.GreaterThan(1.9f));
            Tick(8);
            Tick(9, TemporalMode.Override);
            Assert.That(_machine.Covers(ally), Is.True, "Rewind must restore the target index, not pick another.");
        }
    }
}
#endif
