#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class ExecutorEncounterTests
    {
        private const string ScenePath = "Assets/Scenes/Boss_Executor_Test.unity";
        private const double Step = TemporalTimeline.TickDuration;
        private ExecutorBossController _boss;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private SectorRoute _route;
        private ExecutorTuning _tuning;
        private bool _initialPanelShedding;

        [UnitySetUp]
        public IEnumerator OpenChamber()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
            _director.ExecutorTestInvulnerable = true;
            _boss = _route.Current.Boss;
            _tuning = _boss.Tuning;
            _initialPanelShedding = _tuning.EnableArenaPanelShedding;
            Place(_boss.Arena.Center.position - Vector3.forward * 10f + Vector3.up * .89f, Quaternion.identity);
            _director.Advance(0d, default);
            Advance(.12f);
        }

        [TearDown]
        public void RestorePanelTuning()
        {
            if (_tuning != null) _tuning.EnableArenaPanelShedding = _initialPanelShedding;
        }

        [Test]
        public void PurgeDecalUsesBakedCladdingAndStopsAtItsPhysicalSectorAndGate()
        {
            var arena = _boss.Arena;
            var geometry = new ExecutorPurgeReceivers(arena);
            Assert.That(geometry.SourceTriangleCount, Is.GreaterThan(100));
            var wall = geometry.Create(ExecutorSurface.Wall, 6);
            var inlet = geometry.Create(ExecutorSurface.Wall, 0);
            var roof = geometry.Create(ExecutorSurface.Ceiling, -1);
            var floor = geometry.Create(ExecutorSurface.Floor, -1);
            try
            {
                var halfAngle = Mathf.Tan(Mathf.PI / ExecutorArena.Sides);
                var vertices = wall.vertices;
                Assert.That(wall.triangles.Length, Is.GreaterThan(6));
                Assert.That(vertices.Any(p => arena.Radius - p.x > .34f), Is.True,
                    "Raised face and rails must render, not just collision-wall paint.");
                Assert.That(vertices.Any(p => arena.Radius - p.x < .03f), Is.True,
                    "The wall backing must remain readable between cladding pieces.");
                Assert.That(vertices.All(p => Mathf.Abs(p.z) < p.x * halfAngle), Is.True,
                    "A safe adjacent sector must not receive the decal.");
                Assert.That(inlet.vertices.Any(p => p.y > 4f && Mathf.Abs(p.x) < .1f), Is.True);
                Assert.That(inlet.vertices.All(p => p.y >= 3.58f || Mathf.Abs(p.x) >= 2.39f), Is.True,
                    "A warning must not bridge the real doorway.");
                Assert.That(roof.triangles.Length, Is.GreaterThan(6));
                Assert.That(floor.triangles.Length, Is.GreaterThan(6));
                Assert.That(roof.vertices.All(p => p.y >= arena.Height - .265f), Is.True);
                Assert.That(floor.vertices.All(p => p.y < .265f), Is.True);
                Assert.That(roof.vertices.Any(p => arena.Height - p.y > .14f), Is.True,
                    "The ceiling crown and braces must receive heat above the roof backing.");
            }
            finally
            {
                Object.DestroyImmediate(wall);
                Object.DestroyImmediate(inlet);
                Object.DestroyImmediate(roof);
                Object.DestroyImmediate(floor);
            }
        }

        [Test]
        public void PurgeFloorDecalCoversBareDeckAndConductiveAnnulusStraddlingTheRaisedCovers()
        {
            var arena = _boss.Arena;
            var deck = arena.transform.Find("Architecture/Continuous gravity envelope/Deck").GetComponent<MeshFilter>();
            var tile = arena.transform.Find("Architecture/Porcelain, graphite and containment rails/Conductive Deck Tile").GetComponent<MeshFilter>();
            Assert.That(deck.sharedMesh.name, Does.EndWith(" / calibration finish"));
            Assert.That(tile.sharedMesh.name, Does.EndWith(" / calibration finish"));
            Assert.That(deck.sharedMesh.isReadable && tile.sharedMesh.isReadable, Is.True);
            var decal = new ExecutorPurgeReceivers(arena).Create(ExecutorSurface.Floor, -1);
            try
            {
                // Physical x/z samples away from the calibration sector seams.
                // Test the actual triangulated paint underneath the camera,
                // separately from raised removable covers and their renderers.
                Assert.That(MeshHasFloorPatch(decal, new Vector2(17.85f, .42f), .006f), Is.True,
                    "The bare deck is hot, not just the raised service covers.");
                Assert.That(MeshHasFloorPatch(decal, new Vector2(11f, .65f), .019f), Is.True,
                    "The conductive tile annulus must not erase heat on the deck underneath.");
            }
            finally { Object.DestroyImmediate(decal); }
        }

        private static bool MeshHasFloorPatch(Mesh mesh, Vector2 point, float y)
        {
            var vertices = mesh.vertices;
            var faces = mesh.triangles;
            for (var i = 0; i < faces.Length; i += 3)
            {
                var a = vertices[faces[i]];
                var b = vertices[faces[i + 1]];
                var c = vertices[faces[i + 2]];
                if (Mathf.Abs(a.y - y) > .001f || Mathf.Abs(b.y - y) > .001f || Mathf.Abs(c.y - y) > .001f) continue;
                var a2 = new Vector2(a.x, a.z);
                var b2 = new Vector2(b.x, b.z);
                var c2 = new Vector2(c.x, c.z);
                var h = Side(a2, b2, point);
                var j = Side(b2, c2, point);
                var k = Side(c2, a2, point);
                if ((h >= -.00001f && j >= -.00001f && k >= -.00001f) ||
                    (h <= .00001f && j <= .00001f && k <= .00001f)) return true;
            }
            return false;

            static float Side(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
        }

        [Test]
        public void PurgeReceiverRevisionFollowsShedShellAndCanRestoreBeforeRewindPresentation()
        {
            var arena = _boss.Arena;
            var panels = arena.WallPanels;
            var intact = new ExecutorPurgeReceivers(arena).SourceTriangleCount;
            _tuning.EnableArenaPanelShedding = true;
            var fullyShed = new ExecutorWallPanels.State { Released = panels.Capacity, Warned = panels.Capacity };
            panels.Present(fullyShed, true, true, false);
            Assert.That(panels.HeatReceiverRevision, Is.EqualTo(panels.Capacity));
            Assert.That(new ExecutorPurgeReceivers(arena).SourceTriangleCount, Is.LessThan(intact));
            panels.Present(default, true, true, false);
            Assert.That(panels.HeatReceiverRevision, Is.Zero);
            Assert.That(new ExecutorPurgeReceivers(arena).SourceTriangleCount, Is.EqualTo(intact));
        }

        [Test]
        public void IntroStartsAndAllSixDamageZonesUsePhysicalArmorAndFractionalHealth()
        {
            Assert.That(_route.RoomCount, Is.EqualTo(1));
            Assert.That(_boss.Tuning.MaximumHealth, Is.EqualTo(4888));
            Assert.That(_boss.Health.Maximum, Is.EqualTo(4888), "Test the actual prefab health, not just its tuning asset.");
            Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Active));
            Assert.That(_route.Current.Enemies, Is.Empty);
            Assert.That(_route.Current.PendingReinforcements, Is.Zero);
            _boss.DebugExpose(ExecutorNodes.None, true);
            var expected = _boss.Health.PreciseCurrent;
            for (var index = 0; index < _boss.Rig.Nodes.Length; index++)
            {
                var node = _boss.Rig.Nodes[index];
                var armored = _director.DamageTarget(_boss, node, .5f, out var weak);
                Assert.That(armored.PreciseAmount, Is.EqualTo(.01f).Within(.00001f));
                Assert.That(weak, Is.False);
                expected -= armored.PreciseAmount;
                _boss.DebugExpose((ExecutorNodes)(1 << index), true);
                var exposed = _director.DamageTarget(_boss, node, .5f, out weak);
                Assert.That(exposed.PreciseAmount / armored.PreciseAmount, Is.EqualTo(75f).Within(.001f));
                Assert.That(weak, Is.True);
                expected -= exposed.PreciseAmount;
                _boss.DebugExpose(ExecutorNodes.None, true);
            }
            Assert.That(_boss.Health.PreciseCurrent, Is.EqualTo(expected).Within(.002f));
        }

        [Test]
        public void TheCoreShutterBlocksProjectilesAndPenetrationOnlyPaysOnce()
        {
            _boss.DebugPaused = true;
            _boss.DebugExpose(ExecutorNodes.None, true);
            var node = _boss.Rig.Nodes[0];
            var outward = _boss.Rig.Laser.forward;
            var center = node.bounds.center;
            var origin = center + outward * 4f;
            Physics.SyncTransforms();
            var first = _boss.Health.PreciseCurrent;
            Fire(origin, center, 1, 0);
            Assert.That(first - _boss.Health.PreciseCurrent, Is.EqualTo(2f).Within(.03f));
            var bodyOnly = _boss.Health.PreciseCurrent;
            _boss.DebugExpose(ExecutorNodes.Core, true);
            Physics.SyncTransforms();
            center = node.bounds.center;
            Fire(center + outward * 4f, center, 3, 0);
            Assert.That(bodyOnly - _boss.Health.PreciseCurrent, Is.EqualTo(150f).Within(.03f));
            Assert.That(_boss.State.ExposedDamage, Is.EqualTo(150f).Within(.03f));
        }

        [Test]
        public void PelletsRemainIndependentAndExplosionOutsideArmorCannotCountAsAnExposedHit()
        {
            _boss.DebugPaused = true;
            var node = _boss.Rig.Nodes[0];
            var point = node.bounds.center;
            var outward = _boss.Rig.Laser.forward;
            var before = _boss.Health.PreciseCurrent;
            Fire(point + outward * 3f, point, 1, 5);
            Assert.That(before - _boss.Health.PreciseCurrent, Is.EqualTo(10f).Within(.06f));
            var armor = _boss.State.ArmorDamage;
            _director.PlayerProjectiles.Explode(point + outward * 2.4f, 7f, 100f, _player.transform, false);
            Assert.That(_boss.State.ArmorDamage, Is.GreaterThan(armor));
            Assert.That(_boss.State.ExposedDamage, Is.Zero);
        }

        [Test]
        public void PhaseTransitionsCancelHazardsAndVictoryOpensExitAfterTheCollapse()
        {
            _boss.DebugForce(ExecutorAttack.RadialBarrage);
            Advance(1.65f);
            Assert.That(_boss.ActiveProjectiles, Is.GreaterThan(0));
            _boss.DebugHealth(_boss.Health.Maximum * .69f);
            Advance(.04f);
            Assert.That(_boss.State.Phase, Is.EqualTo(ExecutorPhase.Pursuit));
            Assert.That(_boss.Health.PreciseCurrent, Is.EqualTo(_boss.Health.Maximum * (.69f - .35f / 3f)).Within(.02f));
            Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Transition));
            Assert.That(_boss.ActiveProjectiles, Is.Zero);
            Advance(_boss.Tuning.TransitionTime + .05f);
            Assert.That(_boss.State.Fold, Is.GreaterThan(.94f));
            _boss.DebugHealth(_boss.Health.Maximum * .34f);
            Advance(.05f);
            Assert.That(_boss.State.Phase, Is.EqualTo(ExecutorPhase.Overdrive));
            Assert.That(_boss.Health.PreciseCurrent, Is.EqualTo(_boss.Health.Maximum * .34f * 4f / 9f).Within(.02f));
            Advance(_boss.Tuning.TransitionTime + .05f);
            Assert.That(_boss.State.Fold, Is.LessThan(.05f));
            _boss.DebugHealth(0);
            Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Active));
            Assert.That(_boss.ActiveProjectiles, Is.Zero);
            Advance(_boss.Tuning.CollapseTime + .1f);
            Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Cleared));
            Assert.That(_route.RewardClaimed(_route.CurrentNode.Id), Is.True);
            Assert.That(_boss.gameObject.activeInHierarchy, Is.True);
            Place(_route.Current.ExitZone.bounds.center, Quaternion.identity);
            _director.Advance(0, default);
            Assert.That(_route.Finished, Is.True);
        }

        [Test]
        public void EveryAttackExecutesAndProvidesARecoveryOrContinuesItsSequence()
        {
            _boss.DebugPhase(ExecutorPhase.Overdrive);
            Advance(_boss.Tuning.TransitionTime + .04f);
            foreach (var profile in _boss.Tuning.Attacks)
            {
                var start = _boss.State.Position;
                var direction = Vector3.ProjectOnPlane(start - _boss.Arena.Center.position, Vector3.up).normalized;
                if (direction.sqrMagnitude < .01f) direction = Vector3.forward;
                Place(_boss.Arena.Center.position - direction * 11f + Vector3.up * .89f, Quaternion.LookRotation(direction));
                var clock = _boss.State.Clock;
                _boss.DebugForce(profile.Attack);
                Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Telegraph), profile.Attack.ToString());
                var stages = new System.Collections.Generic.HashSet<ExecutorStage>();
                var farthest = 0f;
                var launchNormal = _boss.State.SupportNormal;
                var highest = 0f;
                var largestRotation = 0f;
                for (var frame = 0; frame < TemporalTimeline.TicksPerSecond * 12; frame++)
                {
                    _director.Advance(Step, default);
                    var state = _boss.State;
                    if (state.Attack != profile.Attack) break;
                    stages.Add(state.Stage);
                    farthest = Mathf.Max(farthest, Vector3.Distance(start, state.Position));
                    highest = Mathf.Max(highest, Vector3.Dot(state.Position - start, launchNormal));
                    largestRotation = Mathf.Max(largestRotation, Quaternion.Angle(Quaternion.identity, state.Roll));
                }
                CollectionAssert.IsSubsetOf(new[] { ExecutorStage.Windup, ExecutorStage.Execution, ExecutorStage.Recovery }, stages, profile.Attack.ToString());
                Assert.That(_boss.State.Clock, Is.GreaterThan(clock));
                if (_boss.Attacks.IsRoll(profile.Attack))
                    Assert.That(largestRotation, Is.GreaterThan(15f), profile.Attack.ToString());
                if (_boss.Attacks.IsLeap(profile.Attack))
                    Assert.That(highest, Is.GreaterThan(2f), profile.Attack.ToString());
                if (profile.Attack == ExecutorAttack.MechanicalPursuit)
                    Assert.That(farthest, Is.GreaterThan(0f));
                Place(_boss.Arena.Center.position - Vector3.forward * 10f + Vector3.up * .89f, Quaternion.identity);
            }
        }

        [Test]
        public void FloorWallAndCeilingAreMagneticAndCanBeTargeted()
        {
            var arena = _boss.Arena;
            var floor = arena.Center.position + Vector3.right * 7f;
            var back = arena.Center.position + Vector3.forward * 13f;
            Assert.That(Physics.Raycast(floor + Vector3.up, Vector3.down, out var deck, 2f, 1), Is.True);
            Assert.That(deck.normal.y, Is.GreaterThan(.9f));
            Assert.That(Physics.Raycast(back + Vector3.up * 3f, Vector3.forward, out var wall, 10f, 1), Is.True);
            Assert.That(wall.normal.z, Is.LessThan(-.9f));
            Assert.That(Physics.Raycast(floor + Vector3.up * 13f, Vector3.up, out var roof, 5f, 1), Is.True);
            Assert.That(roof.normal.y, Is.LessThan(-.9f));
            Place(deck.point + deck.normal * .89f, Quaternion.identity);
            _boss.DebugForce(ExecutorAttack.GravityShockwave);
            Assert.That(Vector3.Dot(_boss.State.Motion.Normal, Vector3.up), Is.GreaterThan(.9f));
            Place(wall.point + wall.normal * .89f, Quaternion.FromToRotation(Vector3.up, wall.normal));
            _boss.DebugForce(ExecutorAttack.EnergyBombardment);
            Assert.That(Vector3.Dot(_boss.State.Motion.Normal, wall.normal), Is.GreaterThan(.95f));
            Place(roof.point + roof.normal * .89f, Quaternion.AngleAxis(180f, Vector3.forward));
            _boss.DebugForce(ExecutorAttack.EnergyBombardment);
            Assert.That(Vector3.Dot(_boss.State.Motion.Normal, Vector3.down), Is.GreaterThan(.95f));
            Assert.That(_boss.State.Motion.A.y, Is.EqualTo(roof.point.y).Within(.03f));
        }

        [Test]
        public void AllFourTimeModesRespectOneSharedAttackClock()
        {
            _boss.DebugForce(ExecutorAttack.LaserSweep);
            Advance(1.8f);
            Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Execution));
            var baseline = _boss.State;
            Advance(.24f, TemporalMode.BulletTime);
            var slow = _boss.State.Clock - baseline.Clock;
            Assert.That(slow, Is.GreaterThan(.02f).And.LessThan(.13f));
            Advance(.45f);
            var forward = _boss.State.Clock;
            Advance(.18f, TemporalMode.Recall);
            Assert.That(_boss.State.Clock, Is.GreaterThan(forward));
            Advance(.07f);
            forward = _boss.State.Clock;
            Advance(.19f, TemporalMode.Override);
            Assert.That(_boss.State.Clock, Is.LessThan(forward - .15f));
            Advance(.05f);
            forward = _boss.State.Clock;
            Advance(.21f, TemporalMode.Reset);
            Assert.That(_boss.State.Clock, Is.LessThan(forward - .14f));
            Assert.That(_boss.State.Attack, Is.EqualTo(ExecutorAttack.LaserSweep));
            Physics.SyncTransforms();
        }

        [Test]
        public void WorldRewindRestoresFractionalHealthAndCanUndoADeath()
        {
            _boss.DebugForce(ExecutorAttack.LaserSweep);
            Advance(.85f);
            var health = _boss.Health.PreciseCurrent;
            var clock = _boss.State.Clock;
            _boss.DebugHealth(0);
            Advance(.25f);
            Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Collapse));
            Advance(.22f, TemporalMode.Override);
            Assert.That(_boss.Health.PreciseCurrent, Is.EqualTo(health).Within(.003f));
            Assert.That(_boss.State.Clock, Is.LessThan(clock));
            Assert.That(_boss.State.Stage, Is.Not.EqualTo(ExecutorStage.Collapse));
        }


        [Test]
        public void GravityControllerFollowsWallFacetsAndReachesTheCeiling()
        {
            var arena = _boss.Arena;
            var east = arena.Center.position + Vector3.right * 18.9f;
            Place(east + Vector3.up * .89f, Quaternion.LookRotation(Vector3.right));
            var held = new TemporalInput(default, default, false, true, false, default);
            for (var index = 0; index < 85; index++) _director.Advance(Step, held);
            Assert.That(_player.Motor.Magnetic, Is.True);
            Assert.That(Vector3.Dot(_player.Motor.Up, Vector3.left), Is.GreaterThan(.96f));

            var originalUp = _player.Motor.Up;
            var startingZ = _player.transform.position.z;
            for (var index = 0; index < 110; index++)
            {
                _player.Motor.Step(Vector2.up, Vector3.forward, false, (float)Step);
                Physics.SyncTransforms();
            }
            Assert.That(_player.transform.position.z - startingZ, Is.GreaterThan(4f));
            Assert.That(Vector3.Angle(originalUp, _player.Motor.Up), Is.GreaterThan(12f));
            Assert.That(_player.Motor.Magnetic, Is.True);

            for (var index = 0; index < 300 && Vector3.Dot(_player.Motor.Up, Vector3.down) < .96f; index++)
            {
                _player.Motor.Step(Vector2.up, Vector3.up, false, (float)Step);
                Physics.SyncTransforms();
            }
            Assert.That(Vector3.Dot(_player.Motor.Up, Vector3.down), Is.GreaterThan(.96f));
            Place(arena.Center.position + Vector3.right * 7f + Vector3.up * 9f, Quaternion.identity);
            Advance(.23f);
            Assert.That(_player.Motor.Grounded, Is.False);
            Assert.That(_player.transform.position.y, Is.LessThan(8.9f));
        }

        [Test]
        public void EachCombinationProducesItsOrderedAttacks()
        {
            var expected = new[]
            {
                new[] { ExecutorAttack.RollingCharge, ExecutorAttack.LaserSweep },
                new[] { ExecutorAttack.CrushingLeap, ExecutorAttack.GravityShockwave, ExecutorAttack.RadialBarrage },
                new[] { ExecutorAttack.EnergyBombardment, ExecutorAttack.MechanicalPursuit, ExecutorAttack.RollingCharge },
                new[] { ExecutorAttack.ChainLeap, ExecutorAttack.OverdriveBarrage },
                new[] { ExecutorAttack.LaserSweep, ExecutorAttack.RadialBarrage, ExecutorAttack.MechanicalPursuit }
            };
            for (var index = 0; index < expected.Length; index++)
            {
                _boss.ResetState();
                _boss.DebugPhase(ExecutorPhase.Overdrive);
                Advance(_boss.Tuning.TransitionTime + .03f);
                _boss.DebugCombo((ExecutorCombo)(index + 1));
                var actual = new System.Collections.Generic.List<ExecutorAttack>();
                for (var tick = 0; tick < 3200 && actual.Count < expected[index].Length; tick++)
                {
                    var attack = _boss.State.Attack;
                    if (attack != ExecutorAttack.None && (actual.Count == 0 || attack != actual[actual.Count - 1])) actual.Add(attack);
                    _director.Advance(Step, default);
                }
                CollectionAssert.AreEqual(expected[index], actual);
            }
        }

        [Test]
        public void RollingAndLeapingRestorePoseAndFixedTargetsWithWorldRewind()
        {
            foreach (var attack in new[] { ExecutorAttack.RollingCharge, ExecutorAttack.CrushingLeap })
            {
                _boss.ResetState();
                _boss.DebugPhase(ExecutorPhase.Overdrive);
                Advance(_boss.Tuning.TransitionTime + .04f);
                _boss.DebugForce(attack);
                var profile = _boss.Tuning.Settings(attack);
                Advance(profile.Telegraph + profile.Windup / _boss.Tuning.Phases[2].WindupSpeed + .19f);
                var before = _boss.State;
                Assert.That(before.Stage, Is.EqualTo(ExecutorStage.Execution));
                Advance(.19f);
                var after = _boss.State;
                Assert.That(Vector3.Distance(before.Position, after.Position), Is.GreaterThan(.3f));
                Advance(.13f, TemporalMode.Override);
                var restored = _boss.State;
                Assert.That(restored.Clock, Is.LessThan(before.Clock + .025f));
                Assert.That(Vector3.Distance(restored.Position, after.Position), Is.GreaterThan(.26f));
                Assert.That(restored.Motion.Target, Is.EqualTo(before.Motion.Target));
                if (attack == ExecutorAttack.RollingCharge) Assert.That(Quaternion.Angle(restored.Roll, after.Roll), Is.GreaterThan(9f));
                else Assert.That(restored.Leap, Is.LessThan(after.Leap));
            }
        }

        [Test]
        public void ResetAndCancellationReuseTheSameModelAndClearOwnerProjectiles()
        {
            var rig = _boss.Rig.ModelRoot;
            for (var repetition = 0; repetition < 3; repetition++)
            {
                _boss.DebugForce(ExecutorAttack.RadialBarrage);
                Advance(1.7f);
                Assert.That(_boss.ActiveProjectiles, Is.GreaterThan(0));
                _boss.DebugForce(ExecutorAttack.None);
                Assert.That(_boss.ActiveProjectiles, Is.Zero);
                _boss.ResetState();
                _boss.Begin();
                _director.SealHistory();
                Advance(.04f);
                Assert.That(_boss.State.Phase, Is.EqualTo(ExecutorPhase.Lockdown));
                Assert.That(_boss.Health.Current, Is.EqualTo(_boss.Health.Maximum));
                Assert.That(_boss.Rig.ModelRoot, Is.SameAs(rig));
            }
        }

        [Test]
        public void StandardWeaponsCanHitTheOpenCoreThroughTheirOwnBallistics()
        {
            _boss.DebugPaused = true;
            _boss.DebugExpose(ExecutorNodes.Core, true);
            Physics.SyncTransforms();
            var node = _boss.Rig.Nodes[0].bounds.center;
            var outward = _boss.Rig.Laser.forward;
            var origin = node + outward * 3.2f;
            var ray = new Ray(origin, -outward);
            var definitions = new[] { _route.Weapon.AuthoredPrimary }.Concat(_route.SecondaryOptions).ToArray();
            CollectionAssert.AreEquivalent(new[] { WeaponId.Directive, WeaponId.Compliance, WeaponId.Termination, WeaponId.Deadline }, definitions.Select(definition => definition.Id).Distinct().ToArray());
            foreach (var definition in definitions)
            {
                _route.Weapon.DebugEquip(definition);
                _route.Weapon.DebugRefill();
                var exposed = _boss.State.ExposedDamage;
                for (var tick = 0; tick < 240 && _director.PlayerProjectiles.ActiveCount == 0; tick++)
                    _route.Weapon.Simulate(Step, true, false, true, ray, Vector3.up, _director.PlayerProjectiles, fireHeld: true);
                Assert.That(_director.PlayerProjectiles.ActiveCount, Is.GreaterThan(0), definition.name);
                Advance(.36f);
                Assert.That(_boss.State.ExposedDamage, Is.GreaterThan(exposed), definition.name);
            }
        }

        [Test]
        public void EveryOpenNodeHasAnUnobstructedFiringAngle()
        {
            _boss.DebugPaused = true;
            const int layer = 1 << 8;
            for (var index = 0; index < _boss.Rig.Nodes.Length; index++)
            {
                var socket = _boss.Rig.Nodes[index];
                var node = (ExecutorNodes)(1 << index);
                _boss.DebugExpose(ExecutorNodes.None, true);
                Physics.SyncTransforms();
                var innerDirection = (socket.bounds.center - _boss.Rig.Center).normalized;
                var closedCenter = socket.bounds.center;
                Assert.That(Physics.Raycast(closedCenter + innerDirection * 5f, -innerDirection, out var armorHit, 6f, layer), Is.True, node.ToString());
                Assert.That(armorHit.collider, Is.Not.SameAs(socket), $"Closed {node}");
                _boss.DebugExpose(node, true);
                Physics.SyncTransforms();
                var center = socket.bounds.center;
                var opening = (center - _boss.Rig.Center).normalized;
                var tangent = Vector3.Cross(opening, Vector3.up).normalized;
                if (tangent.sqrMagnitude < .01f) tangent = Vector3.right;
                var up = Vector3.Cross(opening, tangent);
                var visible = false;
                for (var y = -2; y <= 2 && !visible; y++)
                for (var x = -2; x <= 2 && !visible; x++)
                {
                    var direction = (opening + .31f * (tangent * x + up * y)).normalized;
                    visible = Physics.Raycast(center + direction * 5f, -direction, out var hit, 6f, layer) && hit.collider == socket;
                }
                Assert.That(visible, Is.True, $"Open {node}");
            }
        }


        [Test]
        public void TimeModesAdvanceOrRestoreTheExpectedSideOfEachCombatMilestone()
        {
            var modes = new[] { TemporalMode.BulletTime, TemporalMode.Recall, TemporalMode.Override, TemporalMode.Reset };
            var stages = new[]
            {
                (ExecutorAttack.LaserSweep, .28f, ExecutorStage.Telegraph),
                (ExecutorAttack.LaserSweep, _boss.Tuning.Settings(ExecutorAttack.LaserSweep).Telegraph + .16f, ExecutorStage.Windup),
                (ExecutorAttack.LaserSweep, Preparation(ExecutorAttack.LaserSweep) + .35f, ExecutorStage.Execution),
                (ExecutorAttack.RollingCharge, Preparation(ExecutorAttack.RollingCharge) + .35f, ExecutorStage.Execution),
                (ExecutorAttack.CrushingLeap, Preparation(ExecutorAttack.CrushingLeap) + .32f, ExecutorStage.Execution),
                (ExecutorAttack.CrushingLeap, Preparation(ExecutorAttack.CrushingLeap) + _boss.Tuning.Settings(ExecutorAttack.CrushingLeap).Execution + .1f, ExecutorStage.Recovery),
                (ExecutorAttack.None, .53f, ExecutorStage.Transition),
                (ExecutorAttack.None, .62f, ExecutorStage.Collapse)
            };
            foreach (var (attack, offset, expectedStage) in stages)
            {
                foreach (var mode in modes)
                {
                    _boss.ResetState();
                    _boss.Begin();
                    _director.SealHistory();
                    _director.Energy.Recharge();
                    Place(_boss.Arena.Center.position - Vector3.forward * 10f + Vector3.up * .89f, Quaternion.identity);
                    Advance(2.22f);
                    if (expectedStage == ExecutorStage.Transition) _boss.DebugPhase(ExecutorPhase.Pursuit);
                    else if (expectedStage == ExecutorStage.Collapse) _boss.DebugHealth(0);
                    else _boss.DebugForce(attack);
                    Advance(offset);
                    var before = _boss.State;
                    Assert.That(before.Stage, Is.EqualTo(expectedStage), $"{attack}/{mode}/{offset:0.00}");
                    var playerCursor = _director.PlayerTimeline.Cursor;
                    Advance(.14f, mode);
                    var delta = _boss.State.Clock - before.Clock;
                    var message = $"{attack}/{expectedStage}/{mode}";
                    if (mode == TemporalMode.BulletTime)
                    {
                        Assert.That(delta, Is.InRange(.015f, .07f), message);
                        Assert.That(_director.PlayerTimeline.Cursor, Is.GreaterThan(playerCursor), message);
                    }
                    else if (mode == TemporalMode.Recall)
                    {
                        Assert.That(delta, Is.InRange(.09f, .18f), message);
                        Assert.That(_director.PlayerTimeline.Cursor, Is.LessThan(playerCursor), message);
                    }
                    else
                    {
                        Assert.That(delta, Is.LessThan(-.10f), message);
                        if (mode == TemporalMode.Reset) Assert.That(_director.PlayerTimeline.Cursor, Is.LessThan(playerCursor), message);
                        else Assert.That(_director.PlayerTimeline.Cursor, Is.GreaterThan(playerCursor), message);
                    }
                }
            }
        }

        [Test]
        public void PursuitChargeKeepsPlayerMagneticUntilItHitsTheWall()
        {
            _boss.DebugPhase(ExecutorPhase.Pursuit);
            Advance(_boss.Tuning.TransitionTime + .025f);
            Place(_boss.Arena.Center.position - Vector3.forward * 11f + Vector3.up * 15.1f, Quaternion.AngleAxis(180f, Vector3.forward));
            _boss.DebugForce(ExecutorAttack.RollingCharge);
            Advance(Preparation(ExecutorAttack.RollingCharge) + .04f);
            Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Execution));
            Assert.That(_boss.State.Speed, Is.GreaterThanOrEqualTo(_boss.Tuning.RollSpeed * .46f));
            Assert.That(_boss.State.Motion.MagneticShock, Is.False);
            Assert.That(_player.Motor.Up.y, Is.LessThan(-.9f));
            Assert.That(_player.Motor.AttachmentLockedUntilLanding, Is.False);
            var expected = _boss.State.Motion;
            var hold = new TemporalInput(default, default, false, true, false, default);
            for (var index = 0; index < 460 && _boss.State.Stage == ExecutorStage.Execution; index++)
            {
                _director.Advance(Step, hold);
                var state = _boss.State;
                Assert.That(Vector3.Cross(state.Motion.RollCenter - expected.RollCenter, expected.Direction).magnitude, Is.LessThan(.05f));
                if (state.Stage == ExecutorStage.Execution)
                {
                    Assert.That(_player.Motor.EncounterAttachmentLocked, Is.False);
                    Assert.That(_player.Motor.Up.y, Is.LessThan(-.9f));
                }
            }
            Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Recovery));
            Assert.That(_boss.State.Motion.WallImpact, Is.True);
            Assert.That(_boss.State.Motion.MagneticShock, Is.True);
            Assert.That(_player.Motor.Up, Is.EqualTo(Vector3.up));
            Assert.That(_player.Motor.AttachmentLockedUntilLanding, Is.True);
            Assert.That(Vector3.Distance(_boss.State.Motion.RollCenter, expected.End), Is.LessThan(.025f));
            Advance(1.3f);
            Assert.That(_player.Motor.EncounterAttachmentLocked, Is.False);
            Assert.That(_player.Motor.AttachmentLockedUntilLanding, Is.False);
        }

        [TestCase(180f, false)]
        [TestCase(187.5f, false)]
        [TestCase(180f, true)]
        public void PursuitWallImpactClearsOnlyThePinnedPlayer(float angle, bool dodge)
        {
            var arena = _boss.Arena;
            var ground = arena.Center.up;
            var wall = Quaternion.AngleAxis(angle, ground) * arena.Center.forward;
            var along = Vector3.Cross(ground, wall);
            const ExecutorAttack attack = ExecutorAttack.RollingCharge;
            _director.ExecutorTestInvulnerable = false;
            _boss.DebugPhase(ExecutorPhase.Pursuit);
            Advance(_boss.Tuning.TransitionTime + .025f);
            Place(arena.Center.position + wall * (arena.Radius - 3.35f) + ground * .89f,
                Quaternion.LookRotation(-wall, ground));
            var health = _player.Combat.Health.Current;
            _boss.DebugForce(attack);
            Advance(Preparation(attack) + .04f);
            Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Execution));
            var planned = _boss.State.Motion.End;
            if (dodge)
                Place(_player.transform.position + along * 4.2f, Quaternion.LookRotation(-wall, ground));
            var start = _player.transform.position;

            for (var index = 0; index < 460 && _boss.State.Stage == ExecutorStage.Execution; index++)
                _director.Advance(Step, default);

            var stalled = _boss.State;
            Assert.That(stalled.Stage, Is.EqualTo(ExecutorStage.Recovery));
            Assert.That(stalled.Motion.WallImpact, Is.True);
            Assert.That(stalled.Motion.ChargeHit, Is.EqualTo(!dodge));
            Assert.That(Vector3.Distance(stalled.Motion.RollCenter, planned), Is.LessThan(.025f));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(health - (dodge ? 0 : _tuning.Settings(attack).Damage)));
            Advance(.36f);

            var final = _player.transform.position;
            var supportOffset = Vector3.ProjectOnPlane(final - stalled.Motion.RollCenter, ground);
            if (dodge)
                Assert.That(Vector3.ProjectOnPlane(final - start, ground).magnitude, Is.LessThan(.20f));
            else
            {
                Assert.That(supportOffset.magnitude, Is.GreaterThan(_tuning.Radius + .65f));
                Assert.That(Mathf.Abs(Vector3.Dot(final - start, along)), Is.GreaterThan(1.6f));
                Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Recovery));
            }
            Assert.That(Vector3.Dot(_player.Motor.Up, ground), Is.GreaterThan(.99f));
            Assert.That(Vector3.Dot(_player.CameraRig.Heading, -wall), Is.GreaterThan(.99f));
        }

        [Test]
        public void OverdriveChargeRollsUpAWallOntoTheCeilingAndBrakesOverDistance()
        {
            _boss.DebugPhase(ExecutorPhase.Overdrive);
            Advance(_boss.Tuning.TransitionTime + .025f);
            Place(_boss.Arena.Center.position + Vector3.right * 12f + Vector3.up * 15.1f, Quaternion.AngleAxis(180f, Vector3.forward));
            _boss.DebugForce(ExecutorAttack.RollingCharge);
            Advance(Preparation(ExecutorAttack.RollingCharge) + .04f);
            Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Execution));
            var reachedWall = false;
            var reachedCeiling = false;
            var peak = 0f;
            var brakingSteps = 0;
            var distance = _boss.State.Motion.RollRemaining;
            for (var index = 0; index < 720 && _boss.State.Stage == ExecutorStage.Execution; index++)
            {
                _director.Advance(Step, default);
                var state = _boss.State;
                reachedWall |= Mathf.Abs(state.SupportNormal.y) < .1f;
                reachedCeiling |= state.SupportNormal.y < -.9f;
                peak = Mathf.Max(peak, state.Speed);
                if (state.Motion.RollRemaining < _boss.Tuning.OverdriveBrakingDistance && state.Speed < peak - .1f) brakingSteps++;
                Assert.That(state.Motion.RollRemaining, Is.LessThanOrEqualTo(distance + .001f));
                distance = state.Motion.RollRemaining;
                Assert.That(state.Motion.MagneticShock, Is.False);
            }
            Assert.That(reachedWall && reachedCeiling, Is.True);
            Assert.That(brakingSteps * Step, Is.GreaterThan(.45d));
            Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Recovery));
            Assert.That(_player.Motor.Up.y, Is.LessThan(-.9f));
        }

        [Test]
        public void OverdriveLandsOnAWallWalksItAndRollsAcrossItsFacets()
        {
            var center = _boss.Arena.Center.position;
            _boss.DebugPhase(ExecutorPhase.Overdrive);
            Advance(_boss.Tuning.TransitionTime + .025f);
            Place(center + Vector3.right * 19.1f + Vector3.up * 7.3f, Quaternion.LookRotation(Vector3.forward, Vector3.left));
            _boss.DebugForce(ExecutorAttack.CrushingLeap);
            Advance(2.06f);
            Assert.That(_boss.State.SupportNormal.x, Is.LessThan(-.93f));
            var wallStart = _boss.State.Position;
            Place(center + Vector3.right * 19.1f + Vector3.up * 13.4f, Quaternion.LookRotation(Vector3.up, Vector3.left));
            _boss.DebugForce(ExecutorAttack.MechanicalPursuit);
            Advance(1.20f);
            Assert.That(_boss.State.Position.y - wallStart.y, Is.GreaterThan(.8f));

            var track = Quaternion.AngleAxis(19f, Vector3.up) * Vector3.right;
            var normal = -track;
            Place(center + track * 19.05f + Vector3.up * _boss.State.Position.y, Quaternion.LookRotation(Vector3.up, normal));
            _boss.DebugForce(ExecutorAttack.RollingCharge);
            Advance(Preparation(ExecutorAttack.RollingCharge) + .04f);
            Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Execution));
            var previous = _boss.State.SupportNormal;
            var facets = 0;
            for (var index = 0; index < 440 && _boss.State.Stage == ExecutorStage.Execution; index++)
            {
                _director.Advance(Step, default);
                var next = _boss.State.SupportNormal;
                var angle = Vector3.Angle(previous, next);
                if (Mathf.Abs(next.y) < .2f && Mathf.Abs(previous.y) < .2f && angle > 10f && angle < 22f) facets++;
                previous = next;
            }
            Assert.That(facets, Is.GreaterThanOrEqualTo(2));
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        public void ADirectLeapShovesThePlayerClear(int surface, bool invulnerable)
        {
            var arena = _boss.Arena;
            var center = arena.Center.position;
            _boss.DebugPhase(ExecutorPhase.Overdrive);
            Advance(_boss.Tuning.TransitionTime + .025f);
            var normal = surface switch { 1 => Vector3.left, 2 => Vector3.down, _ => Vector3.up };
            var point = surface switch
            {
                1 => center + Vector3.right * (arena.Radius - .89f) + Vector3.up * (arena.Height - 3.2f),
                2 => center + Vector3.right * 7f + Vector3.up * (arena.Height - .89f),
                _ => center - Vector3.forward * 10f + Vector3.up * .89f
            };
            Place(point, Quaternion.LookRotation(Vector3.forward, normal));
            _director.ExecutorTestInvulnerable = invulnerable;
            _boss.DebugForce(ExecutorAttack.CrushingLeap);
            var landing = _boss.State.Motion.Target;
            var before = _player.Combat.Health.Current;
            var settings = _boss.Tuning.Settings(ExecutorAttack.CrushingLeap);
            Advance(Preparation(ExecutorAttack.CrushingLeap) + settings.Execution + .26f);

            Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Recovery));
            Assert.That(Vector3.ProjectOnPlane(_boss.Target - landing, normal).magnitude, Is.GreaterThan(3.4f));
            Assert.That(Vector3.Dot(_player.Motor.Up, normal), Is.GreaterThan(.96f));
            Assert.That(_player.Combat.Health.Current, invulnerable ? Is.EqualTo(before) : Is.InRange(1, before - settings.Damage));
            var capsule = _director.PlayerCapsule;
            var contacts = new System.Collections.Generic.List<Collider>();
            _boss.CollectColliders(contacts);
            foreach (var other in contacts)
            {
                if (!other.enabled) continue;
                Assert.That(Physics.ComputePenetration(capsule, capsule.transform.position, capsule.transform.rotation,
                    other, other.transform.position, other.transform.rotation, out _, out _), Is.False, other.name);
            }
        }

        [Test]
        public void OverlappingShockwavesKeepIndependentRadii()
        {
            _boss.DebugPhase(ExecutorPhase.Overdrive);
            Advance(_boss.Tuning.TransitionTime + .025f);
            _boss.DebugForce(ExecutorAttack.OverdriveBarrage);
            Advance(Preparation(ExecutorAttack.OverdriveBarrage) + _boss.Tuning.Settings(ExecutorAttack.OverdriveBarrage).Execution + .20f);
            var waves = _boss.State.Waves;
            var first = _boss.Wavefield.At(ref waves, 0);
            var second = _boss.Wavefield.At(ref waves, 1);
            Assert.That(first.Active && second.Active, Is.True);
            Assert.That(first.Radius, Is.GreaterThan(second.Radius + 5f));
            Advance(.32f);
            waves = _boss.State.Waves;
            Assert.That(_boss.Wavefield.At(ref waves, 0).Radius, Is.GreaterThan(first.Radius));
            Assert.That(_boss.Wavefield.At(ref waves, 1).Radius, Is.GreaterThan(second.Radius));
        }

        [Test]
        public void ShockwaveStartsUnderTheBossWhenThePlayerIsOnTheCeiling()
        {
            var arena = _boss.Arena;
            Place(arena.Center.position + arena.Center.up * (arena.Height - .89f), Quaternion.AngleAxis(180f, arena.Center.forward));
            _boss.DebugForce(ExecutorAttack.GravityShockwave);
            Advance(Preparation(ExecutorAttack.GravityShockwave) + .04f);
            var waves = _boss.State.Waves;
            var wave = _boss.Wavefield.At(ref waves, 0);
            Assert.That(wave.Active, Is.True);
            Assert.That(wave.Normal, Is.EqualTo(arena.Center.up));
            Assert.That(Vector3.Distance(wave.Center, arena.Floor(_boss.State.Position)), Is.LessThan(.05f));
            Assert.That(wave.Hit, Is.False);
        }

        [TestCase(3)]
        [TestCase(12)]
        public void WallShockwaveHitsAcrossFacetsAndWrapsThroughTheWallSeam(int facets)
        {
            var arena = _boss.Arena;
            var sourceNormal = arena.Center.TransformDirection(-Vector3.forward);
            var targetFacet = ExecutorArena.Sides - facets;
            var targetNormal = Quaternion.AngleAxis(arena.Angle(targetFacet) * Mathf.Rad2Deg, arena.Center.up) * sourceNormal;
            var source = arena.Center.TransformPoint(arena.WallVertex(0, 0f, 6f, 0f));
            var target = arena.Center.TransformPoint(arena.WallVertex(targetFacet, 0f, 6f, .89f));
            Assert.That(Vector3.Distance(arena.WallVertex(0, -1f, 6f, ExecutorSurfaceField.WallEffectInset),
                arena.WallVertex(ExecutorArena.Sides - 1, 1f, 6f, ExecutorSurfaceField.WallEffectInset)), Is.LessThan(.001f));
            Place(target, Quaternion.LookRotation(arena.Center.up, targetNormal));
            _director.ExecutorTestInvulnerable = false;
            var waves = new ExecutorWavefield.State();
            _boss.Wavefield.Emit(ref waves, arena, source, sourceNormal, 20f, 14);
            var wave = _boss.Wavefield.At(ref waves, 0);
            var expectedDistance = _boss.Wavefield.FieldFor(arena, 0, wave).Distance(target, targetNormal, out _);
            if (facets == 3) Assert.That(expectedDistance, Is.EqualTo(facets * arena.WallWidth).Within(.02f));
            else Assert.That(expectedDistance, Is.InRange(50f, 53f));
            _boss.Wavefield.Advance(ref waves, _boss, (expectedDistance - 2f) / 20f);
            Assert.That(_boss.Wavefield.At(ref waves, 0).Hit, Is.False);
            _boss.Wavefield.Advance(ref waves, _boss, 2f / 20f);
            Assert.That(_boss.Wavefield.At(ref waves, 0).Hit, Is.True);
        }

        [Test]
        public void AShockwaveReachesTheCeilingAfterTravelingFromTheFloorAcrossTheWall()
        {
            var arena = _boss.Arena;
            var origin = arena.Center.position;
            var up = arena.Center.up;
            var target = origin + up * (arena.Height - .89f);
            Place(target, Quaternion.LookRotation(arena.Center.forward, -up));
            _director.ExecutorTestInvulnerable = false;
            var waves = new ExecutorWavefield.State();
            _boss.Wavefield.Emit(ref waves, arena, origin, up, 20f, 14);
            _boss.Wavefield.Advance(ref waves, _boss, (arena.Radius * 2f + arena.Height - 2f) / 20f);
            Assert.That(_boss.Wavefield.At(ref waves, 0).Hit, Is.False);
            _boss.Wavefield.Advance(ref waves, _boss, 2f / 20f);
            Assert.That(_boss.Wavefield.At(ref waves, 0).Hit, Is.True);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void ArenaKeepsItsEntireShellAndCollisionThroughEveryPhaseAndRewind(int phaseIndex)
        {
            var arena = _boss.Arena;
            var originalWall = arena.WallCladding.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(_tuning.EnableArenaPanelShedding, Is.False);
            _boss.DebugPhase((ExecutorPhase)phaseIndex);
            Advance(12.5f);
            Assert.That(_boss.State.Phase, Is.EqualTo((ExecutorPhase)phaseIndex));
            AssertIntactShell(arena, originalWall);
            var bossClock = _boss.State.Clock;
            Advance(.32f, TemporalMode.Override);
            Assert.That(_boss.State.Clock, Is.LessThan(bossClock - .24f));
            AssertIntactShell(arena, originalWall);
            Advance(.4f);
            AssertIntactShell(arena, originalWall);

            // The authored gravity envelope is still the collision source, independent of decorative cladding.
            var origin = arena.Center.position + arena.Center.up * (arena.Height * .5f);
            var bearing = arena.Angle(3);
            var wall = arena.Center.TransformDirection(new Vector3(Mathf.Sin(bearing), 0f, Mathf.Cos(bearing)));
            AssertCloses("Deck", -arena.Center.up, arena.Height * .5f);
            AssertCloses("Ceiling", arena.Center.up, arena.Height * .5f);
            AssertCloses("Polygon Wall", wall, arena.Radius);

            void AssertCloses(string surface, Vector3 direction, float distance)
            {
                var physical = arena.GetComponentsInChildren<MeshCollider>().Single(collider => collider.name == surface);
                Assert.That(physical.enabled && !physical.isTrigger, Is.True, surface);
                // Avoid casting through the exact shared center vertex of the floor/ceiling fan.
                var sample = surface == "Polygon Wall" ? origin : origin + arena.Center.right * .57f + arena.Center.forward * .31f;
                Assert.That(physical.Raycast(new Ray(sample, direction), out var hit, distance + 1f), Is.True, surface);
                Assert.That(hit.distance, Is.EqualTo(distance).Within(.05f), surface);
            }
        }

        [Test]
        public void DisabledArenaShellRejectsOldWarningsAndRayBanksEvenWhileRewinding()
        {
            var arena = _boss.Arena;
            var panels = arena.WallPanels;
            var originalWall = arena.WallCladding.GetComponent<MeshFilter>().sharedMesh;
            _tuning.EnableArenaPanelShedding = true;
            _boss.DebugPhase(ExecutorPhase.Overdrive);
            Advance(16f);
            var stale = _boss.State.WallPanels;
            Assert.That(stale.Released, Is.GreaterThan(0));
            Assert.That(stale.Warned, Is.GreaterThan(stale.Released));
            var targets = PanelContactPoints(arena).ToArray();
            Assert.That(targets.Any(target => panels.TryWarning(stale, target, out _)), Is.True);
            var activeWall = targets.Take(ExecutorArena.Sides * 3).First(target => panels.TryHazard(stale, target, out _));
            var inward = (arena.Center.position - arena.Floor(activeWall)).normalized;
            Place(activeWall, Quaternion.LookRotation(arena.Center.up, inward));
            Assert.That(panels.TryHazard(stale, _boss.Target, out _), Is.True);

            _tuning.EnableArenaPanelShedding = false;
            var bossClock = _boss.State.Clock;
            Advance(.32f, TemporalMode.Override);
            Assert.That(_boss.State.Clock, Is.LessThan(bossClock - .24f));
            AssertIntactShell(arena, originalWall);
            foreach (var target in targets)
            {
                Assert.That(panels.TryWarning(stale, target, out _), Is.False);
                Assert.That(panels.TryHazard(stale, target, out _), Is.False);
            }
            Place(activeWall, Quaternion.LookRotation(arena.Center.up, inward));
            var before = _player.Combat.Health.Current;
            _director.ExecutorTestInvulnerable = false;
            panels.DamagePlayer(ref stale, _boss, (float)Step);
            Assert.That(stale.Released, Is.Zero);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(before));
        }

        private void AssertIntactShell(ExecutorArena arena, Mesh originalWall)
        {
            var frame = _boss.State.WallPanels;
            Assert.That(frame.Clock, Is.Zero);
            Assert.That(frame.Warned, Is.Zero);
            Assert.That(frame.Released, Is.Zero);
            Assert.That(arena.WallCladding.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(originalWall));
            var overlays = arena.Center.GetComponentsInChildren<MeshRenderer>();
            foreach (var surface in new[] { "Deck service panel", "Ceiling service panel" })
            {
                var covers = overlays.Where(renderer => renderer.name == surface).ToArray();
                Assert.That(covers.Length, Is.EqualTo(ExecutorWallPanels.HorizontalSegments), surface);
                Assert.That(covers.All(renderer => renderer.enabled), Is.True, surface);
            }
            Assert.That(overlays.Any(renderer => renderer.enabled &&
                (renderer.name is "Exposed containment ray banks" or "Falling containment panel")), Is.False);
        }

        private static System.Collections.Generic.IEnumerable<Vector3> PanelContactPoints(ExecutorArena arena)
        {
            for (var facet = 0; facet < ExecutorArena.Sides; facet++)
                for (var row = 0; row < 3; row++)
                    yield return arena.Center.TransformPoint(arena.WallVertex(facet, 0f, 2.56f + row * 4.93f, .89f));
            for (var cap = 0; cap < 2; cap++)
                for (var index = 0; index < ExecutorWallPanels.HorizontalSegments; index++)
                {
                    var direction = Quaternion.AngleAxis(index * 360f / ExecutorWallPanels.HorizontalSegments, arena.Center.up) * arena.Center.forward;
                    var height = cap == 0 ? .89f : arena.Height - .89f;
                    yield return arena.Center.position + direction * ExecutorWallPanels.HorizontalRadius + arena.Center.up * height;
                }
        }

        [Test]
        public void ArenaPanelsOpenGraduallyAndProtectFullHeightRoutes()
        {
            _tuning.EnableArenaPanelShedding = true;
            var arena = _boss.Arena;
            var panels = arena.WallPanels;
            Assert.That(panels.Capacity, Is.EqualTo(45));
            var state = new ExecutorWallPanels.State();
            for (var tick = 0; tick < 6000; tick++) panels.Advance(ref state, _boss, ExecutorPhase.Lockdown, (float)Step);
            Assert.That(state.Released, Is.Zero);
            for (var tick = 0; tick < 800 && state.Warned == 0; tick++)
                panels.Advance(ref state, _boss, ExecutorPhase.Pursuit, (float)Step);
            Assert.That(state.Warned, Is.EqualTo(1));
            var firstWarning = state.Clock;
            for (var tick = 0; tick < 600 && state.Released == 0; tick++)
                panels.Advance(ref state, _boss, ExecutorPhase.Pursuit, (float)Step);
            Assert.That(state.Released, Is.EqualTo(1));
            Assert.That(state.Clock - firstWarning, Is.EqualTo(4f).Within(.02f));
            for (var tick = 0; tick < 7800; tick++) panels.Advance(ref state, _boss, ExecutorPhase.Pursuit, (float)Step);
            Assert.That(state.Released, Is.EqualTo(12));
            for (var tick = 0; tick < 8400; tick++) panels.Advance(ref state, _boss, ExecutorPhase.Overdrive, (float)Step);
            Assert.That(state.Released, Is.EqualTo(45));
            var safeColumns = 0;
            var activePanels = 0;
            var contact = Vector3.zero;
            var contactNormal = Vector3.up;
            for (var facet = 0; facet < ExecutorArena.Sides; facet++)
            {
                var exposed = 0;
                for (var row = 0; row < 3; row++)
                {
                    var target = arena.Center.TransformPoint(arena.WallVertex(facet, 0f, 2.56f + row * 4.93f, .89f));
                    if (!panels.TryHazard(state, target, out _)) continue;
                    exposed++;
                    contact = target;
                    contactNormal = (arena.Center.position - arena.Floor(target)).normalized;
                }
                if (exposed == 0) safeColumns++;
                activePanels += exposed;
            }
            Assert.That(activePanels, Is.EqualTo(33));
            Assert.That(safeColumns, Is.EqualTo(13)); // Eleven intact columns plus the two airlocks.
            for (var cap = 0; cap < 2; cap++)
            {
                var hazards = 0;
                var height = cap == 0 ? .89f : arena.Height - .89f;
                for (var index = 0; index < ExecutorWallPanels.HorizontalSegments; index++)
                {
                    var direction = Quaternion.AngleAxis(index * 360f / ExecutorWallPanels.HorizontalSegments, arena.Center.up) * arena.Center.forward;
                    var target = arena.Center.position + direction * ExecutorWallPanels.HorizontalRadius + arena.Center.up * height;
                    if (panels.TryHazard(state, target, out _)) hazards++;
                }
                Assert.That(hazards, Is.EqualTo(6), cap == 0 ? "floor" : "ceiling");
                Assert.That(panels.TryHazard(state, arena.Center.position + arena.Center.up * height, out _), Is.False);
            }
            Place(contact, Quaternion.LookRotation(arena.Center.up, contactNormal));
            _director.ExecutorTestInvulnerable = false;
            var before = _player.Combat.Health.Current;
            panels.Advance(ref state, _boss, ExecutorPhase.Overdrive, (float)Step);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(before - 12));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void SurfaceHeatPersistsOnOnlyTheLockedSupportWhileBossKeepsAttacking(int surface)
        {
            var arena = _boss.Arena;
            var center = arena.Center.position;
            void Stand(int s,int facet = 6)
            {
                var point = s switch
                {
                    1 => center + arena.Center.up * (arena.Height - .89f) + arena.Center.right * 7f,
                    2 => arena.Center.TransformPoint(arena.WallVertex(facet,0f,5.75f,.89f)),
                    _ => center - arena.Center.forward * 10f + arena.Center.up * .89f
                };
                var normal = s switch
                {
                    1 => -arena.Center.up,
                    2 => (arena.Center.position - arena.Floor(point)).normalized,
                    _ => arena.Center.up
                };
                Place(point, Quaternion.LookRotation(GravityFrame.Tangent(arena.Center.forward,normal),normal));
                Advance(.055f);
                Assert.That(_player.Motor.Grounded, Is.True, $"Could not stand on {s}/{facet}");
            }

            Stand(surface);
            _boss.DebugPurge();
            var lockFrame = _boss.State;
            Assert.That(lockFrame.PurgeSurface, Is.EqualTo((ExecutorSurface)surface));
            if (surface == 2) Assert.That(lockFrame.PurgeFacet, Is.EqualTo(6));
            Assert.That(_boss.InLockedPurgeZone(lockFrame), Is.True);
            Assert.That(_boss.PurgePhase(lockFrame), Is.EqualTo(SurfaceHeatPhase.Warning));
            // Confirm real attack execution with safety test flag ON so incidental
            // ordinary boss damage doesn't mask receipts from the heated surface.
            var attacking = false;
            for (var j = 0; j < 80 && _boss.PurgePhase(_boss.State) == SurfaceHeatPhase.Warning; j++)
            {
                Advance(.065f);
                attacking |= _boss.State.Stage == ExecutorStage.Execution;
            }

            Assert.That(attacking, Is.True, "Warning cannot pause the boss's real attack FSM.");
            Assert.That(_boss.State.PurgeDamageTicks, Is.Zero);
            // Leave for a safe surface (or a different, immediately adjacent wall).
            Stand(surface == 2 ? 2 : surface == 0 ? 1 : 0, 7);
            Assert.That(_boss.InLockedPurgeZone(_boss.State), Is.False);
            _director.ExecutorTestInvulnerable = false;
            // An invulnerable burst contact still consumes the surface contact cooldown.
            Advance(Mathf.Max(_boss.Tuning.PurgeBlast + .22f, _boss.Tuning.PurgeContactInterval + .08f));
            Assert.That(_boss.PurgePhase(_boss.State), Is.EqualTo(SurfaceHeatPhase.Hot));
            Assert.That(_boss.State.PurgeDamageTicks, Is.Zero, "A nearby safe support is never broadly charged.");
            if (surface == 2) Assert.That(_boss.State.PurgeFacet, Is.EqualTo(6));
            else Assert.That(_boss.State.PurgeSurface, Is.EqualTo((ExecutorSurface)surface));
            Stand(surface);
            var contact = _boss.State.PurgeDamageTicks;
            Assert.That(contact, Is.EqualTo(1));
            Advance(.23f);
            Assert.That(_boss.State.PurgeDamageTicks, Is.EqualTo(contact), "No damage each frame or upon repeated contact.");
            Stand(surface == 2 ? 2 : surface == 0 ? 1 : 0, 7);
            Advance(_boss.Tuning.PurgeContactInterval + .08f);
            Assert.That(_boss.State.PurgeDamageTicks, Is.EqualTo(contact), "Exit stops the hot contact ticks.");
            _director.ExecutorTestInvulnerable = true;
            Advance(_boss.Tuning.PurgeHot + _boss.Tuning.PurgeSettle);
            Assert.That(_boss.PurgePhase(_boss.State), Is.EqualTo(SurfaceHeatPhase.Off));
            Stand(surface); // physics and attachment were retained the entire time
            _director.ExecutorTestInvulnerable = false;
            Assert.That(_boss.State.PurgeDamageTicks, Is.EqualTo(contact));
        }

        [Test]
        public void FloorPurgeStopsAlreadyWindingAndForcedRamButKeepsNonRamCasts()
        {
            _boss.DebugPhase(ExecutorPhase.Pursuit);
            Advance(_boss.Tuning.TransitionTime + .32f);
            Advance(.04f);
            Assert.That(_player.Motor.Grounded, Is.True);
            _boss.DebugPurge();
            Assert.That(_boss.State.PurgeSurface, Is.EqualTo(ExecutorSurface.Floor));
            Advance(_boss.Tuning.PurgeWarning - .18f);
            _boss.DebugForce(ExecutorAttack.MultiCharge);
            Assert.That(_boss.State.Attack, Is.EqualTo(ExecutorAttack.MultiCharge));
            Advance(.28f);
            Assert.That(_boss.PurgePhase(_boss.State), Is.EqualTo(SurfaceHeatPhase.Burst));
            Assert.That(ExecutorAttackScheduler.IsRoll(_boss.State.Attack), Is.False);
            _boss.DebugForce(ExecutorAttack.RollingSlam);
            Assert.That(_boss.State.Attack, Is.Not.EqualTo(ExecutorAttack.None));
            var attackSeen = false;
            for (var tick = 0; tick < 330 && _boss.PurgePhase(_boss.State) is SurfaceHeatPhase.Burst or SurfaceHeatPhase.Hot; tick++)
            {
                _director.Advance(Step, default);
                Assert.That(ExecutorAttackScheduler.IsRoll(_boss.State.Attack), Is.False);
                attackSeen |= _boss.State.Stage == ExecutorStage.Execution;
            }
            Assert.That(attackSeen, Is.True);
            Advance(_boss.Tuning.PurgeSettle + .1f);
            if (_boss.PurgePhase(_boss.State) is SurfaceHeatPhase.Burst or SurfaceHeatPhase.Hot)
                Advance(_boss.Tuning.PurgeHot);
            Assert.That(_boss.PurgePhase(_boss.State), Is.Not.EqualTo(SurfaceHeatPhase.Hot));
            _boss.DebugForce(ExecutorAttack.RollingCharge);
            Assert.That(_boss.State.Attack, Is.EqualTo(ExecutorAttack.RollingCharge));
        }

        [Test]
        public void AutomaticPurgeKeepsAttacksAndRewindsItsOwnLockedCountdown()
        {
            for (var tick = 0; tick < 4800 && !_boss.State.Purge.Active; tick++)
                _director.Advance(Step, default);
            Assert.That(_boss.State.Purge.Active, Is.True);
            Assert.That(_boss.PurgePhase(_boss.State), Is.EqualTo(SurfaceHeatPhase.Warning));
            Advance(1.05f);
            var before = _boss.State;
            Advance(.32f, TemporalMode.Override);
            Assert.That(_boss.State.Purge.Active, Is.True);
            Assert.That(_boss.State.PurgeFacet, Is.EqualTo(before.PurgeFacet));
            Assert.That(_boss.State.PurgeSurface, Is.EqualTo(before.PurgeSurface));
            Assert.That(_boss.State.Purge.Age(_boss.State.Clock), Is.LessThan(before.Purge.Age(before.Clock) - .2f));
        }

        [Test]
        public void WallPurgeKeepsAlreadyExposedLaserBanksDamaging()
        {
            _tuning.EnableArenaPanelShedding = true;
            var arena = _boss.Arena;
            _boss.DebugPhase(ExecutorPhase.Overdrive);
            Advance(19f);
            var panels = _boss.State.WallPanels;
            var found = false;
            for (var facet = 0; facet < ExecutorArena.Sides && !found; facet++)
            {
                for (var row = 0; row < 3 && !found; row++)
                {
                    var target = arena.Center.TransformPoint(arena.WallVertex(facet, 0f, 2.56f + row * 4.93f, .89f));
                    if (!arena.WallPanels.TryHazard(panels, target, out _)) continue;
                    var inward = (arena.Center.position - arena.Floor(target)).normalized;
                    Place(target, Quaternion.LookRotation(arena.Center.up, inward));
                    found = true;
                }
            }
            Assert.That(found, Is.True);
            _boss.DebugPurge();
            _director.ExecutorTestInvulnerable = false;
            var before = _player.Combat.Health.Current;
            Advance(.26f);
            Assert.That(_boss.State.PurgeSurface, Is.EqualTo(ExecutorSurface.Wall));
            Assert.That(_boss.State.PurgeFired, Is.False);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(before - 12));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BarrageHasAProjectileAimedAtThePlayersActualSurface(bool ceiling)
        {
            var arena = _boss.Arena;
            var position = arena.Center.position + (ceiling
                ? arena.Center.up * (arena.Height - .89f) + arena.Center.right * 7f
                : arena.Center.forward * (arena.Radius - .89f) + arena.Center.up * 7f);
            var normal = ceiling ? -arena.Center.up : -arena.Center.forward;
            Place(position, Quaternion.LookRotation(arena.Center.right, normal));
            _boss.DebugForce(ExecutorAttack.RadialBarrage);
            Advance(Preparation(ExecutorAttack.RadialBarrage) + .04f);
            var pool = _route.EnemyProjectiles;
            var nearest = float.PositiveInfinity;
            for (var index = 0; index < pool.PoolCapacity; index++)
            {
                if (!pool.TryReadFlight(index, out var ray, out _, out _)) continue;
                var offset = _boss.Target - ray.origin;
                if (Vector3.Dot(offset, ray.direction) <= 0f) continue;
                nearest = Mathf.Min(nearest, Vector3.Cross(offset, ray.direction).magnitude);
            }
            Assert.That(_boss.ActiveProjectiles, Is.InRange(9, 11));
            Assert.That(nearest, Is.LessThan(.5f));
        }

        [Test]
        public void ArmorPlatesHave90HealthAndHitsBehindThemDealNormalDamage()
        {
            _boss.DebugForce(ExecutorAttack.LaserSweep);
            Advance(.35f);
            var one = _boss.BreakableArmor.Panels[0];
            var two = _boss.BreakableArmor.Panels[1];
            Assert.That(_boss.Tuning.ArmorPlateHealth, Is.EqualTo(90f));
            Assert.That(one.BackingHitbox.enabled || one.Backing.enabled, Is.False);
            var before = _boss.Health.PreciseCurrent;
            _director.DamageTarget(_boss, one.Hitbox, 70f, out var weak);
            Assert.That(weak, Is.False);
            Assert.That(one.Hitbox.enabled, Is.True);
            Advance(.20f);
            _director.DamageTarget(_boss, one.Hitbox, 50f, out weak);
            Advance(.14f);
            Assert.That(weak, Is.False);
            Assert.That(one.Hitbox.enabled || one.Surface.enabled, Is.False);
            Assert.That(two.Hitbox.enabled && two.Surface.enabled, Is.True);
            Assert.That(before - _boss.Health.PreciseCurrent, Is.EqualTo(120f * _boss.Tuning.ArmorMultiplier).Within(.01f));
            Assert.That(one.BackingHitbox.enabled && one.Backing.enabled, Is.True);
            Assert.That(one.Backing.sharedMaterial.IsKeywordEnabled("_EMISSION"), Is.True);
            Assert.That(one.Backing.sharedMaterial.GetColor("_EmissionColor").maxColorComponent, Is.GreaterThan(1.4f));

            var backing = one.BackingHitbox.bounds.center;
            var inward = one.Anchor.forward;
            var origin = backing + inward * 3f;
            Physics.SyncTransforms();
            var backingHealth = _boss.Health.PreciseCurrent;
            Fire(origin, backing, 0, 0);
            Assert.That(backingHealth - _boss.Health.PreciseCurrent, Is.EqualTo(100f).Within(.03f));
            Assert.That(_boss.State.ArmoredHit || _boss.State.WeakHit, Is.False);

            Advance(.22f, TemporalMode.Override);
            Assert.That(one.Hitbox.enabled && one.Surface.enabled, Is.True);
            Assert.That(one.BackingHitbox.enabled || one.Backing.enabled, Is.False);
            Assert.That(before - _boss.Health.PreciseCurrent, Is.EqualTo(70f * _boss.Tuning.ArmorMultiplier).Within(.01f));
        }

        [Test]
        public void StandaloneLoadoutGetsTwoDifferentFullySuppliedWeaponsAndDoesNotRefillChrono()
        {
            var weapon = _route.Weapon;
            Assert.That(weapon.Instance(0), Is.Not.Null);
            Assert.That(weapon.Instance(1), Is.Not.Null);
            Assert.That(weapon.Instance(1).Definition.Id, Is.Not.EqualTo(weapon.Instance(0).Definition.Id));
            for (var slot = 0; slot < 2; slot++)
            {
                weapon.DebugActivate(slot);
                Assert.That(weapon.Magazine, Is.EqualTo(weapon.ActiveDefinition.Tuning.Magazine));
                Assert.That(weapon.Reserve, Is.EqualTo(4 * weapon.ActiveDefinition.Tuning.Reserve));
            }
            _director.Energy.Spend(30f);
            var initial = _director.Energy.Current;
            Advance(2f);
            Assert.That(_director.Energy.Current, Is.EqualTo(initial).Within(.0001f));
            var beforeSlow = _director.Energy.Current;
            Advance(.30f, TemporalMode.BulletTime);
            Assert.That(_director.Energy.Current, Is.EqualTo(beforeSlow - .30f * _director.Energy.Cost(TemporalMode.BulletTime)).Within(.002f));
        }

        [TestCase(0f)]
        [TestCase(90f)]
        [TestCase(180f)]
        public void BothLowerReactorsCanBeShotFromNormalStandingHeightDuringTheShockwave(float approachAngle)
        {
            var arena = _boss.Arena.Center;
            var bearing = Quaternion.AngleAxis(approachAngle, arena.up);
            var direction = bearing * arena.forward;
            Place(arena.position - direction * 9f + arena.up * .89f, Quaternion.LookRotation(direction, arena.up));
            _boss.DebugForce(ExecutorAttack.GravityShockwave);
            Advance(Preparation(ExecutorAttack.GravityShockwave) + .14f);
            Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Execution));
            Assert.That(_boss.State.OpenNodes & ExecutorNodes.Lower, Is.EqualTo(ExecutorNodes.Lower));
            for (var index = 4; index <= 5; index++)
            {
                var socket = _boss.Rig.Nodes[index];
                var expected = _boss.Health.PreciseCurrent;
                var entryOffset = index == 4 ? -.75f : .75f;
                var origin = arena.position + bearing * (arena.right * entryOffset - arena.forward * 9f) + arena.up * 1.65f;
                var center = socket.bounds.center;
                var nearRim = center + bearing * arena.right * Mathf.Sign(entryOffset) * .28f + arena.up * .10f;
                Fire(origin, nearRim, 0, 0);
                Assert.That(expected - _boss.Health.PreciseCurrent, Is.EqualTo(150f).Within(.03f), ((ExecutorNodes)(1 << index)).ToString());
            }
        }



        [TestCase(0f, 4.5f)]
        [TestCase(65f, 7.8f)]
        [TestCase(165f, 8.9f)]
        public void UpperReactorAcceptsOffCenterShotsFromTheFloor(float angle, float distance)
        {
            var arena = _boss.Arena.Center;
            var bearing = Quaternion.AngleAxis(angle, arena.up);
            var toward = bearing * arena.forward;
            var playerBase = arena.position - toward * distance;
            Place(playerBase + arena.up * .89f, Quaternion.LookRotation(toward, arena.up));
            _boss.DebugForce(ExecutorAttack.EnergyBombardment);
            Advance(Preparation(ExecutorAttack.EnergyBombardment) + .09f);
            Assert.That(_player.Motor.Up, Is.EqualTo(arena.up));
            Assert.That(_boss.State.OpenNodes & ExecutorNodes.Upper, Is.EqualTo(ExecutorNodes.Upper));
            var center = _boss.Rig.Nodes[3].bounds.center;
            var origin = playerBase + arena.up * 1.65f;
            var aim = center + bearing * arena.right * .24f - arena.up * .18f;
            var before = _boss.Health.PreciseCurrent;
            Fire(origin, aim, 0, 0);
            Assert.That(before - _boss.Health.PreciseCurrent, Is.EqualTo(150f).Within(.03f));
        }

        [UnityTest]
        public IEnumerator WallAndLeapImpactsSendStrongCinemachineSignalsOnlyAtContact()
        {
            var signals = CinemachineImpulseManager.Instance;
            var impacts = new[]
            {
                (ExecutorPhase.Pursuit, ExecutorAttack.RollingCharge),
                (ExecutorPhase.Overdrive, ExecutorAttack.CrushingLeap)
            };
            foreach (var (phase, attack) in impacts)
            {
                _player.CameraRig.ReducedMotion = true;
                _boss.ResetState();
                _boss.DebugPhase(phase);
                Advance(_boss.Tuning.TransitionTime + .025f);
                Place(_boss.Arena.Center.position - Vector3.forward * 10f + Vector3.up * .89f, Quaternion.identity);
                signals.Clear();
                _player.CameraRig.ReducedMotion = false;
                _boss.DebugForce(attack);

                var timing = _boss.Tuning.Settings(attack);
                Advance(timing.Telegraph + timing.Windup / _boss.Tuning.Phases[(int)phase].WindupSpeed + .04f);
                Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Execution), attack.ToString());
                Assert.That(signals.GetImpulseAt(Camera.main.transform.position, false, 16, out _, out _), Is.False, attack.ToString());

                for (var index = 0; index < 460 && _boss.State.Stage == ExecutorStage.Execution; index++)
                    _director.Advance(Step, default);
                Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Recovery), attack.ToString());

                var peak = 0f;
                for (var frame = 0; frame < 5; frame++)
                {
                    yield return null;
                    signals.GetImpulseAt(Camera.main.transform.position, false, 16, out var translation, out _);
                    peak = Mathf.Max(peak, translation.magnitude);
                }
                Assert.That(peak, Is.GreaterThan(.28f), attack.ToString());
            }
            signals.Clear();
        }
        private float Preparation(ExecutorAttack attack)
        {
            var profile = _boss.Tuning.Settings(attack);
            return profile.Telegraph + profile.Windup / _boss.Tuning.Phases[(int)_boss.State.Phase].WindupSpeed;
        }

        private void Fire(Vector3 origin, Vector3 target, int penetrations, int pellets)
        {
            var ray = new Ray(origin, (target - origin).normalized);
            var ballistics = new ProjectileBallistics(WeaponId.Directive, penetrations, 0, .8f, 0f, 0f, 0f, 0f, 0f);
            Assert.That(_director.PlayerProjectiles.TryLaunchVolley(ray, Vector3.up, Vector3.zero, 52f, 1f, 18f, .019f, 100f,
                Physics.DefaultRaycastLayers, false, false, ballistics, Mathf.Max(1, pellets), 0f, 0f, 0f), Is.True);
            Advance(.19f);
        }

        private void Place(Vector3 position, Quaternion rotation)
        {
            _player.PlaceAt(position, rotation);
            Physics.SyncTransforms();
        }

        private void Advance(float seconds, TemporalMode mode = TemporalMode.Normal)
        {
            var selection = new TemporalSelection();
            selection.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, selection);
            for (var index = 0; index < Mathf.RoundToInt(seconds / (float)Step); index++) _director.Advance(Step, input);
        }
    }

    public sealed class ExecutorEntryTests
    {
        [UnityTest]
        public IEnumerator StartsAtTheArrivalLineWithSeededBombardment() => CheckEntry(3.9f, 10, ExecutorAttack.EnergyBombardment);

        [UnityTest]
        public IEnumerator StartsOnTheEntryFrameEvenPastTheArrivalZone() => CheckEntry(8f, 1, ExecutorAttack.LaserSweep);

        [UnityTest]
        public IEnumerator CanOpenWithRadialBarrage() => CheckEntry(3.9f, 16, ExecutorAttack.RadialBarrage);

        [UnityTest]
        public IEnumerator CanOpenWithGravityShockwave() => CheckEntry(3.9f, 6, ExecutorAttack.GravityShockwave);

        private static IEnumerator CheckEntry(float depth, int seed, ExecutorAttack expected)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Boss_Executor_Test.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var prior = Object.FindAnyObjectByType<SectorRoute>();
            prior.Progression.DebugRestartWithSeed(seed);
            SectorRoute route = null;
            for (var frame = 0; frame < 180; frame++)
            {
                yield return null;
                route = Object.FindAnyObjectByType<SectorRoute>();
                if (route != null && route != prior && route.Progression.Seed == seed) break;
            }
            Assert.That(route, Is.Not.Null);
            Assert.That(route, Is.Not.SameAs(prior));
            Assert.That(route.Progression.Seed, Is.EqualTo(seed));
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            player.enabled = false;
            var encounter = route.Current;
            var boss = encounter.Boss;
            var seal = encounter.transform.Find("Architecture/Arrival Door").gameObject;

            Place(3.6f);
            director.Advance(0d, default);
            Assert.That(encounter.State, Is.EqualTo(EncounterState.Waiting));
            Assert.That(boss.State.Started, Is.False);
            Assert.That(seal.activeSelf, Is.False);

            Place(depth);
            director.Advance(0d, default);
            Assert.That(encounter.State, Is.EqualTo(EncounterState.Active));
            Assert.That(seal.activeSelf, Is.True);
            Assert.That(boss.State.Stage, Is.EqualTo(ExecutorStage.Telegraph), $"Entry started with {boss.State.Duration:F2}s of {boss.State.Stage}.");
            Assert.That(boss.State.Attack, Is.EqualTo(expected), $"Incorrect opening attack for run seed {seed}.");
            Assert.That(boss.State.Age, Is.Zero);
            var settings = boss.Tuning.Settings(expected);
            Assert.That(settings.MinimumPhase, Is.EqualTo((int)ExecutorPhase.Lockdown));
            Assert.That(boss.State.Duration, Is.EqualTo(settings.Telegraph));
            Assert.That(boss.ActiveProjectiles, Is.Zero);
            Assert.That(boss.State.Purge.Active, Is.False);
            var warningName = expected switch
            {
                ExecutorAttack.LaserSweep => "Beam / plasma mantle",
                ExecutorAttack.EnergyBombardment => "Bomb strike indicator",
                ExecutorAttack.RadialBarrage => "Barrage emitter flare",
                _ => "Containment shock front"
            };
            var warnings = boss.Vfx.GetComponentsInChildren<MeshRenderer>()
                .Where(renderer => renderer.name == warningName && renderer.enabled).ToArray();
            Assert.That(warnings.Length, Is.EqualTo(expected == ExecutorAttack.EnergyBombardment ? settings.Count :
                expected == ExecutorAttack.RadialBarrage ? 2 : 1));
            if (expected == ExecutorAttack.LaserSweep)
            {
                var ray = boss.State.Motion.BeamEnd - boss.State.Motion.BeamStart;
                Assert.That(ray.magnitude, Is.GreaterThan(.1f));
                Assert.That(warnings[0].transform.localScale.z, Is.EqualTo(ray.magnitude).Within(.001f),
                    "The entry tell renders its actual segment, including a short sweep clipped by the floor.");
                Assert.That(boss.State.Motion.BeamLive, Is.False);
            }
            var opening = boss.State;

            for (var tick = 0; tick < 16; tick++) director.Advance(TemporalTimeline.TickDuration, default);
            var age = boss.State.Age;
            Assert.That(age, Is.GreaterThan(.1f));
            boss.Begin();
            director.Advance(0d, default);
            Assert.That(boss.State.Age, Is.EqualTo(age), "Repeated entry must not restart the warning.");

            var rewind = new TemporalSelection();
            rewind.Press(TemporalMode.Override);
            var input = new TemporalInput(default, default, false, false, false, rewind);
            for (var tick = 0; tick < 4; tick++) director.Advance(TemporalTimeline.TickDuration, input);
            Assert.That(boss.State.Age, Is.LessThan(age));
            Assert.That(boss.State.Stage, Is.EqualTo(ExecutorStage.Telegraph));
            Assert.That(seal.activeSelf, Is.True);
            Assert.That(warnings.All(warning => warning.enabled), Is.True);
            Assert.That(boss.State.Attack, Is.EqualTo(opening.Attack));
            Assert.That(boss.State.Motion.Pattern, Is.EqualTo(opening.Motion.Pattern));
            Assert.That(boss.State.Schedule.Random, Is.EqualTo(opening.Schedule.Random));

            Place(depth);
            boss.ResetState();
            boss.Begin();
            Assert.That(boss.State.Attack, Is.EqualTo(opening.Attack));
            Assert.That(boss.State.Motion.Pattern, Is.EqualTo(opening.Motion.Pattern));

            void Place(float z)
            {
                player.PlaceAt(encounter.transform.TransformPoint(new Vector3(0f, .89f, z)), encounter.transform.rotation);
                Physics.SyncTransforms();
            }
        }
    }
}
#endif

