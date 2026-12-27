using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class SecurityPlaygroundTests
    {
        private const double Step = TemporalTimeline.TickDuration;
        private static readonly Vector3 s_guardLane = new(-4.5f, 0.89f, -2.8f);
        private static readonly Vector3 s_auditorLane = new(3.15f, 6.11f, 7.5f);
        private static readonly Quaternion s_ceiling = Quaternion.AngleAxis(180f, Vector3.forward);

        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private SecurityEnemy _guard;
        private SecurityEnemy _secondGuard;
        private SecurityEnemy _drone;
        private SecurityEnemy _auditor;
        private SecurityEnemy[] _roster;
        private TemporalProjectileEmitter _pool;

        [UnitySetUp]
        public IEnumerator LoadSecurity()
        {
            yield return SceneManager.LoadSceneAsync("Security Playground", LoadSceneMode.Single);
            yield return null;

            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _guard = FindEnemy("Security Unit 01");
            _secondGuard = FindEnemy("Security Unit 02");
            _drone = FindEnemy("Surveillance Drone");
            _auditor = FindEnemy("Laser Auditor");
            _roster = new[] { _guard, _secondGuard, _drone, _auditor };
            _pool = GameObject.Find("Enemy Projectile Pool").GetComponent<TemporalProjectileEmitter>();
            _player.enabled = false;
            SetGuardSeed(_guard, 1u);
            SetGuardSeed(_secondGuard, 1u);
            Restart();
        }

        [Test]
        public void SceneWiresFourWorldActorsWithUniqueRewardsAndOneHealthEach()
        {
            var ids = new HashSet<int>();
            foreach (var enemy in _roster)
            {
                Assert.That(enemy.GetComponents<TemporalActor>(), Has.Length.EqualTo(1));
                Assert.That(enemy.GetComponents<CombatHealth>(), Has.Length.EqualTo(1));
                Assert.That(enemy.Body.enabled, Is.True);
                Assert.That(ids.Add(((ICombatDamageable)enemy).RewardId), Is.True);
            }

            Assert.That(_guard.Health.Current, Is.EqualTo(70));
            Assert.That(_secondGuard.Health.Current, Is.EqualTo(70));
            Assert.That(_drone.Health.Current, Is.EqualTo(45));
            Assert.That(_auditor.Health.Current, Is.EqualTo(90));
        }

        [Test]
        public void SecurityUnitHoldsAClearPositionAndFiresWithItsRifleGripsAligned()
        {
            Isolate(_guard);
            MovePlayer(s_guardLane);
            Tick(1);
            Assert.That(_guard.SeesPlayer, Is.True);
            Assert.That(_guard.State, Is.EqualTo(SecurityEnemyState.Alert));
            Assert.That(_pool.Generation, Is.Zero);

            Tick(22);
            Assert.That(_pool.Generation, Is.Zero);
            Assert.That(Physics.Raycast(_guard.transform.position, Vector3.down, out var ground, 2f, 1), Is.True);
            var skin = _guard.GetComponentInChildren<SkinnedMeshRenderer>();
            var posedMesh = new Mesh();
            try
            {
                skin.BakeMesh(posedMesh);
                var lowestPoint = posedMesh.vertices.Min(vertex => skin.transform.TransformPoint(vertex).y);
                Assert.That(lowestPoint, Is.EqualTo(ground.point.y).Within(0.04f));
            }
            finally
            {
                Object.DestroyImmediate(posedMesh);
            }

            var beforeShot = _guard.transform.position;
            TickUntil(() => _guard.Attacks == 1, 120);
            Assert.That(_guard.transform.position, Is.EqualTo(beforeShot));
            var guardParts = _guard.GetComponentsInChildren<Transform>();
            var animator = _guard.GetComponentInChildren<Animator>();
            var muzzle = guardParts.Single(part => part.name == "Muzzle_Point");
            var flash = guardParts.Single(part => part.name == "Guard Muzzle Flash VFX");
            var projectile = _pool.GetComponentsInChildren<MeshFilter>().Single(filter => filter.transform.parent == _pool.transform);
            Assert.That(projectile.sharedMesh, Is.SameAs(Resources.Load<GameObject>("Projectile Forms/Compliance").GetComponentInChildren<MeshFilter>().sharedMesh));
            Assert.That(Vector3.Distance(muzzle.position, flash.position), Is.LessThan(0.001f));
            Assert.That(Vector3.Angle(muzzle.forward, _player.transform.position - muzzle.position), Is.LessThan(4f));
            Assert.That(Vector3.Cross(muzzle.forward, projectile.transform.position - muzzle.position).magnitude, Is.LessThan(0.01f));
            foreach (var (bone, target) in new[] { (HumanBodyBones.RightHand, "Trigger Hand IK"), (HumanBodyBones.LeftHand, "Support Hand IK") })
            {
                var grip = guardParts.Single(part => part.name == target);
                var hand = animator.GetBoneTransform(bone);
                Assert.That(Vector3.Distance(hand.position, grip.position), Is.LessThan(0.015f), target);
                Assert.That(Quaternion.Angle(hand.rotation, grip.rotation), Is.LessThan(0.1f), target);
            }

            TickUntil(() => _guard.State == SecurityEnemyState.Recovering, 120);
            Assert.That(_guard.Attacks, Is.InRange(1u, 6u));
            Assert.That(_pool.Generation, Is.EqualTo(_guard.Attacks));
            Assert.That(_guard.Magazine, Is.EqualTo(30 - (int)_guard.Attacks));
            Tick(25);
            Assert.That(_player.Combat.Health.Current, Is.LessThan(100));
        }

        [TestCase(1u, 6u)]
        [TestCase(4u, 1u)]
        public void RifleBurstVariesWithTheSeedAndWaitsForCooldown(uint seed, uint expected)
        {
            SetGuardSeed(_guard, seed);
            Restart();
            Isolate(_guard);
            MovePlayer(s_guardLane);

            TickUntil(() => _guard.Attacks > 0, 120);
            TickUntil(() => _guard.State == SecurityEnemyState.Recovering, 120);
            Assert.That(_guard.GuardWeapon.Id, Is.EqualTo(WeaponId.Compliance));
            Assert.That(_guard.Attacks, Is.EqualTo(expected));
            Tick(12);
            Assert.That(_guard.Attacks, Is.EqualTo(expected));
        }

        [TestCase(2u, (int)WeaponId.Termination)]
        [TestCase(3u, (int)WeaponId.Directive)]
        public void OtherGuardWeaponsSpendOneRoundPerShotAndReloadFromAnUnlimitedReserve(uint seed, int weaponId)
        {
            SetGuardSeed(_guard, seed);
            Restart();
            Isolate(_guard);
            MovePlayer(s_guardLane);
            var weapon = _guard.GuardWeapon;
            var capacity = weapon.Tuning.Magazine;
            Assert.That(weapon.Id, Is.EqualTo((WeaponId)weaponId));
            Assert.That(_guard.Magazine, Is.EqualTo(capacity));

            TickUntil(() => _guard.Attacks == 1, 160);
            Assert.That(_guard.Magazine, Is.EqualTo(capacity - 1));
            Assert.That(_pool.Generation, Is.EqualTo(weapon.Tuning.Pellets));
            TickUntil(() =>
            {
                _player.Combat.Health.Restore(_player.Combat.Health.Maximum);
                return _guard.ReloadRemaining > 0f;
            }, 3500);
            Assert.That(_guard.State, Is.EqualTo(SecurityEnemyState.Reloading));
            Assert.That(_guard.Attacks, Is.EqualTo(capacity));
            Assert.That(_guard.Magazine, Is.Zero);

            _director.Energy.Recharge();
            Tick(1, TemporalMode.Override);
            Assert.That(_guard.GuardWeapon, Is.SameAs(weapon));
            Assert.That(_guard.Attacks, Is.EqualTo(capacity - 1));
            Assert.That(_guard.Magazine, Is.EqualTo(1));
            Assert.That(_guard.ReloadRemaining, Is.Zero);

            TickUntil(() => _guard.ReloadRemaining > 0f, 60);
            Tick(Mathf.FloorToInt(weapon.Tuning.Reload / (float)Step * 0.5f));
            Assert.That(_guard.Attacks, Is.EqualTo(capacity));
            Assert.That(_guard.Magazine, Is.Zero);
            TickUntil(() => _guard.ReloadRemaining == 0f, 300);
            Assert.That(_guard.Magazine, Is.GreaterThanOrEqualTo(capacity - 1));
            TickUntil(() => _guard.Attacks > capacity, 180);
        }

        [Test]
        public void GuardBlendsToIdleOverSeveralWorldTicksAfterItStops()
        {
            Isolate(_guard);
            TickUntil(() => _guard.LocomotionBlend > 0.6f, 140);
            typeof(SecurityEnemy).GetField("_patrol", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_guard, Array.Empty<Transform>());

            var running = _guard.LocomotionBlend;
            Tick(1);
            Assert.That(_guard.LocomotionBlend, Is.InRange(0.1f, running - 0.01f));
            Tick(30);
            Assert.That(_guard.LocomotionBlend, Is.Zero);
        }

        [UnityTest]
        public IEnumerator GuardRagdollFallsAndBlendsBackToItsWeaponStanceThroughRewind()
        {
            Isolate(_guard);
            Tick(16);
            var animator = _guard.GetComponentInChildren<Animator>();
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var wrist = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var standingHeight = hips.position.y;
            var magazine = _guard.Magazine;
            var weapon = _guard.GuardWeapon;

            Kill(_guard);
            Tick(140);
            Assert.That(_guard.State, Is.EqualTo(SecurityEnemyState.Dead));
            Assert.That(hips.position.y, Is.LessThan(standingHeight - 0.4f));
            Assert.That(hips.position.y, Is.GreaterThan(0.05f));
            Assert.That(_guard.Body.enabled, Is.False);

            _director.Energy.Recharge();
            var lastRagdollWrist = wrist.position;
            for (var index = 0; index < 110 && !_guard.Health.Alive; index++)
            {
                lastRagdollWrist = wrist.position;
                Tick(1, TemporalMode.Override);
            }
            Assert.That(_guard.Health.Alive, Is.True);
            Assert.That(_guard.GuardWeapon, Is.SameAs(weapon));
            Assert.That(_guard.Magazine, Is.EqualTo(magazine));
            Assert.That(Vector3.Distance(wrist.position, lastRagdollWrist), Is.LessThan(0.12f));

            yield return new WaitForSecondsRealtime(0.25f);
            _director.Advance(0d, default);
            var grip = _guard.GetComponentsInChildren<Transform>().Single(part => part.name == "Trigger Hand IK");
            Assert.That(Vector3.Distance(wrist.position, grip.position), Is.LessThan(0.02f));
            Assert.That(hips.position.y, Is.GreaterThan(0.7f));
        }

        [Test]
        public void SecurityUnitCannotFireThroughCoverBeforeDetectingPlayer()
        {
            Isolate(_guard);
            MovePlayer(s_guardLane);
            var wall = Block(new Vector3(-4.6f, 1.5f, -0.8f), new Vector3(4.4f, 3f, 0.6f));
            Tick(250);
            Assert.That(_guard.SeesPlayer, Is.False);
            Assert.That(_pool.Generation, Is.Zero);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(100));

            Object.DestroyImmediate(wall);
            TickUntil(() => _guard.Attacks > 0, 155);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SecurityUnitMovesAroundCoverAfterDetectingPlayerOrTakingDamage(bool damageThroughCover)
        {
            Isolate(_guard);
            MovePlayer(s_guardLane);
            if (!damageThroughCover)
            {
                TickUntil(() => _guard.SeesPlayer, 60);
            }
            var start = _guard.transform.position;
            var attacks = _guard.Attacks;
            var middle = (start + s_guardLane) * 0.5f;
            Block(new Vector3(middle.x, 1.5f, middle.z), new Vector3(2.4f, 3f, 0.6f));
            Physics.SyncTransforms();
            if (damageThroughCover)
            {
                Tick(1);
                Assert.That(_guard.SeesPlayer, Is.False);
                Assert.That(_director.DamageTarget(_guard, _guard.Body, 5, out _).Amount, Is.Positive);
            }

            Tick(8);
            Assert.That(_guard.SeesPlayer, Is.False);
            Assert.That(_guard.State, Is.EqualTo(SecurityEnemyState.Moving));
            Assert.That(_guard.Attacks, Is.EqualTo(attacks));

            TickUntil(() => _guard.Attacks > attacks, 260);
            Assert.That(_guard.SeesPlayer, Is.True);
            Assert.That(Mathf.Abs(_guard.transform.position.x - start.x), Is.GreaterThan(1f));
        }

        [Test]
        public void GroundPatrolRemainsInsideItsAuthoredArea()
        {
            var start = _guard.transform.position;
            Isolate(_guard);
            MovePlayer(new Vector3(0f, 0.89f, -8.4f));
            for (var checkpoint = 0; checkpoint < 22; checkpoint++)
            {
                Tick(24);
                var position = _guard.transform.position;
                Assert.That(position.x, Is.InRange(-5.26f, -3.04f));
                Assert.That(position.y, Is.EqualTo(start.y));
                Assert.That(position.z, Is.InRange(0.49f, 5.81f));
            }

            Assert.That(Vector3.Distance(_guard.transform.position, start), Is.GreaterThan(0.1f));
        }

        [Test]
        [Category("HostileFlightBalance")]
        public void GuardBoltKeepsItsOwnFlightSpeed()
        {
            Isolate(_guard);
            MovePlayer(s_guardLane);
            TickUntil(() => _guard.Attacks > 0, 120);
            var bolt = _pool.transform.GetChild(0);
            Assert.That(bolt.gameObject.activeSelf, Is.True);
            var launch = bolt.position;
            Tick(6);
            Assert.That(bolt.gameObject.activeSelf, Is.True);
            var speed = Vector3.Distance(launch, bolt.position) / (6f * (float)Step);
            TestContext.WriteLine($"Security Unit bolt speed: {speed:F3} m/s");
            Assert.That(speed, Is.EqualTo(16f).Within(.02f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DroneAcquiresAWallOrCeilingTargetAndFires(bool ceiling)
        {
            Isolate(_drone);
            var wall = Quaternion.FromToRotation(Vector3.up, Vector3.right);
            MovePlayer(ceiling ? new Vector3(-0.5f, 6.10f, 7.5f) : new Vector3(-6.11f, 3.91f, 4.0f), ceiling ? s_ceiling : wall);
            TickUntil(() => _drone.Attacks > 0, 150);
            Assert.That(_drone.SeesPlayer, Is.True);
            Assert.That(Vector3.Angle(_drone.Aim, _player.transform.position - _drone.AttackOrigin), Is.LessThan(6f));
            Assert.That(ceiling ? _drone.Aim.y : -_drone.Aim.x, Is.GreaterThan(0.2f));
            Assert.That(_pool.Generation, Is.EqualTo(1));

            var flash = _drone.transform.Find("Drone Muzzle Flash VFX");
            Assert.That(flash, Is.Not.Null);
            var core = flash.Find("Flash Core").GetComponent<MeshRenderer>();
            Assert.That(core.enabled, Is.True);
            Assert.That(core.sharedMaterial, Is.EqualTo(Resources.Load<Material>("Player Muzzle Flash")));
            Assert.That(Vector3.Angle(flash.forward, _drone.Aim), Is.LessThan(0.1f));

            Restart();
            Assert.That(core.enabled, Is.False);
        }

        [TestCase("Guard")]
        [TestCase("Drone wall")]
        [TestCase("Drone ceiling")]
        [Category("HostileFlightBalance")]
        public void OrdinaryFireVariesAroundTheAimAndReplaysExactly(string lane)
        {
            var enemy = lane == "Guard" ? _guard : _drone;
            var target = lane == "Guard" ? s_guardLane : lane == "Drone wall"
                ? new Vector3(-6.11f, 3.91f, 4f) : new Vector3(-0.5f, 6.10f, 7.5f);
            var up = lane == "Guard" ? Quaternion.identity : lane == "Drone wall"
                ? Quaternion.FromToRotation(Vector3.up, Vector3.right) : s_ceiling;
            var maximum = lane == "Guard" ? 1.5f : 2f;
            var expectedSpeed = lane == "Guard" ? 16f : 13.5f;

            void Begin(uint seed)
            {
                SetGuardSeed(enemy, seed);
                Restart();
                Isolate(enemy);
                MovePlayer(target, up);
            }

            Ray ReadShot()
            {
                Assert.That(_pool.TryReadFlight(0, out var flight, out var speed, out _), Is.True);
                Assert.That(speed, Is.EqualTo(expectedSpeed));
                return flight;
            }

            Begin(1u);
            TickUntil(() => enemy.Attacks == 1, 150);
            var first = ReadShot();
            var firstAim = enemy.Aim;
            _director.Energy.Recharge();
            Tick(1, TemporalMode.Override);
            Assert.That(enemy.Attacks, Is.Zero);
            Assert.That(_pool.Generation, Is.Zero);
            TickUntil(() => enemy.Attacks == 1, 30);
            Assert.That(ReadShot().direction, Is.EqualTo(first.direction));
            Assert.That(ReadShot().origin, Is.EqualTo(first.origin));
            Assert.That(enemy.Aim, Is.EqualTo(firstAim));

            const int samples = 24;
            var average = Vector3.zero;
            var steepest = 0f;
            for (var index = 1u; index <= samples; index++)
            {
                if (index > 1)
                {
                    _pool.ClearOwner(enemy.transform);
                    TickUntil(() => enemy.Attacks == index, 200);
                }

                var shot = ReadShot();
                var local = Quaternion.Inverse(Quaternion.LookRotation(enemy.Aim)) * shot.direction;
                var angle = Vector3.Angle(shot.direction, enemy.Aim);
                average += local;
                steepest = Mathf.Max(steepest, angle);
                Assert.That(angle, Is.LessThanOrEqualTo(maximum + .01f));
            }

            var mean = Vector3.Angle(average, Vector3.forward);
            var close = 5f * Mathf.Tan(steepest * Mathf.Deg2Rad);
            var far = 15f * Mathf.Tan(steepest * Mathf.Deg2Rad);
            TestContext.WriteLine($"{lane}: {samples} bolts; max {steepest:F2}°, mean offset {mean:F2}°, {close:F2}/{far:F2} m at 5/15 m");
            Assert.That(steepest, Is.GreaterThan(maximum * .65f), "Live shots must vary instead of following the exact aim.");
            Assert.That(mean, Is.LessThan(maximum * .35f), "No directional bias in the sample.");
            Assert.That(close, Is.LessThan(.18f));
            Assert.That(far, Is.LessThan(.54f));

            Begin(1u);
            TickUntil(() => enemy.Attacks == 1, 150);
            Assert.That(ReadShot().direction, Is.EqualTo(first.direction));
            Begin(4u);
            TickUntil(() => enemy.Attacks == 1, 150);
            Assert.That(Vector3.Angle(ReadShot().direction, first.direction), Is.GreaterThan(.05f));
        }

        [Test]
        public void DroneHoldsItsCombatRangeAndEasesIntoANewHeading()
        {
            Isolate(_drone);
            var start = _drone.transform.position;
            var heading = _drone.transform.rotation;
            MovePlayer(new Vector3(-6.11f, 3.91f, 4f), Quaternion.FromToRotation(Vector3.up, Vector3.right));
            var target = _player.Capsule.transform.TransformPoint(_player.Capsule.center);
            var sideways = Vector3.Cross(Vector3.up, target - start).normalized;

            Tick(1);
            Assert.That(Quaternion.Angle(heading, _drone.transform.rotation), Is.LessThan(1.5f));
            TickUntil(() => Quaternion.Angle(heading, _drone.transform.rotation) > 20f, 60);

            Tick(150);
            Assert.That(_drone.SeesPlayer, Is.True);
            Assert.That(Mathf.Abs(Vector3.Dot(_drone.transform.position - start, sideways)), Is.LessThan(0.2f));
        }

        [Test]
        public void GuardCanAimVerticallyAtTheCeiling()
        {
            Isolate(_guard);
            MovePlayer(new Vector3(-4.25f, 6.11f, 0.5f), s_ceiling);
            TickUntil(() => _guard.Attacks > 0, 155);
            Assert.That(_guard.SeesPlayer, Is.True);
            Assert.That(_guard.Aim.y, Is.GreaterThan(0.65f));
        }

        [Test]
        public void DroneSweepAvoidsStaticGeometry()
        {
            Isolate(_drone);
            var start = _drone.transform.position;
            Block(start + new Vector3(-0.65f, 0.20f, -1.75f), new Vector3(0.7f, 1f, 0.6f));
            Physics.SyncTransforms();
            var farthest = 0f;
            for (var tick = 0; tick < 280; tick++)
            {
                Tick(1);
                var position = _drone.transform.position;
                farthest = Mathf.Max(farthest, Vector3.Distance(position, start));
                Assert.That(Physics.CheckSphere(position, 0.78f, 1, QueryTriggerInteraction.Ignore), Is.False);
            }

            Assert.That(farthest, Is.GreaterThan(1.5f));
        }

        [Test]
        public void AuditorWarningMovesBetweenSimulationTicks()
        {
            Isolate(_auditor);
            MovePlayer(s_auditorLane + Vector3.left * .8f, s_ceiling);
            var head = _auditor.transform.Find("Model/Aim Pivot");
            Tick(2);
            var start = head.forward;
            var tick = _director.WorldTimeline.Cursor;
            Tick(1, elapsed: Step * .5d);
            Assert.That(_director.WorldTimeline.Cursor, Is.EqualTo(tick));
            Assert.That(Vector3.Angle(start, head.forward), Is.GreaterThan(.1f),
                "The moving head should not freeze until the next fixed tick.");
            var beam = _auditor.GetComponentInChildren<LineRenderer>(true);
            Assert.That(Vector3.Angle(head.forward, beam.GetPosition(1) - beam.GetPosition(0)), Is.LessThan(.05f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AuditorWarningTracksTheHeadOnOrDiagonalApproach(bool diagonal)
        {
            Isolate(_auditor);
            var room = new Vector3(140f, 20f, 140f);
            var floor = Block(room - Vector3.up * .5f, new Vector3(20f, 1f, 20f));
            try
            {
                _auditor.PlaceDeployment(new Pose(room + Vector3.up * .915f, Quaternion.identity));
                MovePlayer(room + new Vector3(0f, .9f, 4f), Quaternion.Euler(0f, 180f, 0f));
                var move = new TemporalInput(diagonal ? new Vector2(.5f, 1f) : Vector2.up, default, false, false, false, default);
                var head = _auditor.transform.Find("Model/Aim Pivot");
                var start = _player.transform.position;
                var worst = 0f;
                for (var i = 0; i < 50 && !_auditor.DirectionLocked; i++)
                {
                    _director.Advance(Step, move);
                    var toPlayer = _player.Capsule.bounds.center - _auditor.AttackOrigin;
                    if (toPlayer.z > .8f && _auditor.State == SecurityEnemyState.Aiming)
                        worst = Mathf.Max(worst, Vector3.Angle(head.forward, toPlayer));
                }
                Assert.That(start.z - _player.transform.position.z, Is.GreaterThan(1f), "Real forward input must move the player closer.");
                if (diagonal)
                {
                    Assert.That(start.x - _player.transform.position.x, Is.GreaterThan(.3f));
                    Assert.That(head.forward.x, Is.LessThan(-.2f), "The visible head must follow the strafe.");
                    Assert.That(worst, Is.LessThan(75f), "The warning must not turn behind the player.");
                }
                else Assert.That(worst, Is.LessThan(22f), "The head looked away from a player running straight towards it.");
            }
            finally { Object.DestroyImmediate(floor); }
        }

        [TestCase(90f)]
        [TestCase(180f)]
        public void MountedAuditorHeadAndWarningFollowItsBaseFrame(float roll)
        {
            Isolate(_auditor);
            var room = new Vector3(140f, 20f, 140f);
            var baseRotation = Quaternion.AngleAxis(roll, Vector3.forward);
            var up = baseRotation * Vector3.up;
            var floor = Block(room - Vector3.up * .5f, new Vector3(20f, 1f, 20f));
            try
            {
                _auditor.PlaceDeployment(new Pose(room + Vector3.up * 3f, baseRotation));
                MovePlayer(room + new Vector3(-2f, .9f, 5f));
                TickUntil(() => _auditor.DirectionLocked, 160);
                var head = _auditor.transform.Find("Model/Aim Pivot");
                Assert.That(Vector3.Angle(head.forward, _auditor.Aim), Is.LessThan(.15f));
                Assert.That(Vector3.Dot(head.up, up), Is.GreaterThan(.3f), "Head roll must follow the mount, not world up.");
                var beam = _auditor.GetComponentInChildren<LineRenderer>(true);
                Assert.That(Vector3.Angle(beam.GetPosition(1) - beam.GetPosition(0), head.forward), Is.LessThan(.15f));
                var fixedRotation = _auditor.transform.rotation;
                var fixedAim = _auditor.Aim;
                var muzzle = beam.GetPosition(0);
                TickUntil(() => _auditor.Attacks > 0, 100);
                Assert.That(_pool.TryReadFlight(0, out var shot, out _, out _), Is.True);
                Assert.That(Vector3.Cross(shot.origin - muzzle, fixedAim).magnitude, Is.LessThan(.02f));
                Assert.That(Vector3.Angle(shot.direction, fixedAim), Is.LessThan(.05f));
                Assert.That(_auditor.Aim, Is.EqualTo(fixedAim));
                Assert.That(_auditor.transform.rotation, Is.EqualTo(fixedRotation));
            }
            finally { Object.DestroyImmediate(floor); }
        }

        [Test]
        public void AuditorTurnsItsHeadWhileItsBaseStaysOnTheDeck()
        {
            Isolate(_auditor);
            var fixedBase = _auditor.transform.Find("Fixed Base");
            var plinth = fixedBase.Find("Plinth").GetComponent<MeshRenderer>();
            var aim = _auditor.transform.Find("Model/Aim Pivot");
            var initialHeading = Vector3.ProjectOnPlane(aim.forward, Vector3.up);
            var basePosition = fixedBase.position;
            var baseRotation = fixedBase.rotation;
            Assert.That(Physics.Raycast(basePosition + Vector3.up * 0.1f, Vector3.down, out var deck, 0.2f, 1), Is.True);
            Assert.That(plinth.bounds.min.y, Is.EqualTo(deck.point.y).Within(0.002f));

            MovePlayer(s_auditorLane + Vector3.left * 0.8f, s_ceiling);
            TickUntil(() => Vector3.Angle(initialHeading, Vector3.ProjectOnPlane(aim.forward, Vector3.up)) > 10f, 90);

            Assert.That(fixedBase.position, Is.EqualTo(basePosition));
            Assert.That(Quaternion.Angle(fixedBase.rotation, baseRotation), Is.LessThan(0.01f));

            Kill(_auditor);
            Tick(12);

            Assert.That(fixedBase.position, Is.EqualTo(basePosition));
            Assert.That(Quaternion.Angle(fixedBase.rotation, baseRotation), Is.LessThan(0.01f));
        }

        [Test]
        [Category("HostileFlightBalance")]
        public void AuditorTelegraphLocksAndAllowsAVisibleDodge()
        {
            StartAuditorAttack();
            var laser = _auditor.GetComponentInChildren<LineRenderer>(true);
            Assert.That(_auditor.State, Is.EqualTo(SecurityEnemyState.Aiming));
            Assert.That(laser.enabled, Is.True);
            Assert.That(_auditor.Attacks, Is.Zero);

            var scanWidth = laser.startWidth;
            TickUntil(() => _auditor.DirectionLocked, 110);
            var lockedAim = _auditor.Aim;
            Assert.That(laser.startWidth, Is.GreaterThan(scanWidth));
            var initial = _player.transform.position;
            var dodge = new TemporalInput(Vector2.right, default, false, false, false, default(TemporalSelection));
            for (var tick = 0; tick < 26; tick++) _director.Advance(Step, dodge);
            Assert.That(Vector3.Distance(_player.transform.position, initial), Is.GreaterThan(.75f), "Dodge uses ordinary movement.");
            TickUntil(() => _auditor.Attacks == 1, 75);
            Assert.That(_auditor.Aim, Is.EqualTo(lockedAim));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(100));
            Assert.That(laser.enabled, Is.False, "The warning must not turn into a damaging beam.");
            Assert.That(_pool.Generation, Is.EqualTo(1));
            Assert.That(_pool.TryReadFlight(0, out var flight, out var speed, out _), Is.True);
            Assert.That(speed, Is.EqualTo(SecurityEnemy.OverstampSpeed));
            Assert.That(Vector3.Angle(flight.direction, lockedAim), Is.LessThan(.01f));
            Tick(24);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(100));
        }

        [Test]
        public void LockedAuditorWarnsAndProjectileStopsAtInterposedCover()
        {
            StartAuditorAttack();
            TickUntil(() => _auditor.DirectionLocked, 110);
            var origin = _auditor.AttackOrigin;
            Block(origin + _auditor.Aim * 1.5f, Vector3.one * 0.55f);
            Tick(1);
            var laser = _auditor.GetComponentInChildren<LineRenderer>(true);
            Assert.That(Vector3.Distance(origin, laser.GetPosition(1)), Is.LessThan(1.5f));
            TickUntil(() => _auditor.Attacks == 1, 75);
            Assert.That(_pool.Generation, Is.EqualTo(1));
            Tick(24);
            Assert.That(_pool.ActiveCount, Is.Zero);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(100));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AuditorAndReaderUseFarOpenLaneOnlyAfterDeployment(bool reader)
        {
            Isolate(_auditor);
            if (reader) _auditor.ConfigureAnnex(0);
            _auditor.PlaceDeployment(new Pose(new Vector3(137f, 20f, 165f), Quaternion.identity));
            MovePlayer(new Vector3(137f, 20f, 200f));
            var origin = _auditor.AttackOrigin;
            var target = _player.Capsule.transform.TransformPoint(_player.Capsule.center);
            Assert.That(Vector3.Distance(origin, target), Is.GreaterThan(34f));
            Assert.That(Physics.Linecast(origin, target, _auditor.GeometryMask, QueryTriggerInteraction.Ignore), Is.False);
            var steps = (float)Step;
            var health = _player.Combat.Health.Current;
            var waiting = new GameObject("Separate dormant encounter");
            var wall = Block((origin + target) * .5f, new Vector3(5f, 6f, .18f));
            try
            {
                _auditor.SetEncounterReady(false);
                for (var i = 0; i < 160; i++) _auditor.Simulate(steps);
                Assert.That(_auditor.Attacks, Is.Zero);

                // Even a ready actor cannot begin acquiring in a room that has
                // yet to arm. Do not start it via changed private test timers.
                _auditor.SetEncounterReady(true);
                _auditor.SetNeighbors(Array.Empty<SecurityEnemy>(), waiting.AddComponent<EncounterController>());
                wall.SetActive(false);
                Physics.SyncTransforms();
                for (var i = 0; i < 160; i++) _auditor.Simulate(steps);
                Assert.That(_auditor.Attacks, Is.Zero);
                Assert.That(_auditor.SeesPlayer, Is.False);

                // Standalone production prefab entry point for the physics half.
                _auditor.SetNeighbors(Array.Empty<SecurityEnemy>());
                wall.SetActive(true);
                Physics.SyncTransforms();
                for (var i = 0; i < 160; i++) _auditor.Simulate(steps);
                Assert.That(_auditor.State, Is.EqualTo(SecurityEnemyState.Idle));
                Assert.That(_pool.Generation, Is.Zero);
                Assert.That(_player.Combat.Health.Current, Is.EqualTo(health));

                wall.SetActive(false);
                Physics.SyncTransforms();
                for (var i = 0; i < 170 && _auditor.Attacks == 0; i++) _auditor.Simulate(steps);
                Assert.That(_auditor.Attacks, Is.EqualTo(1));
                Assert.That(_pool.TryReadFlight(0, out var flight, out var speed, out _), Is.True);
                Assert.That(Vector3.Angle(flight.direction, target - origin), Is.LessThan(1.0f));
                Assert.That(speed, Is.EqualTo(SecurityEnemy.OverstampSpeed));
                Assert.That(_player.Combat.Health.Current, Is.EqualTo(health), "no hitscan conversion");
                for (var i = 0; i < 130 && _player.Combat.Health.Current == health; i++) _pool.Simulate(steps);
                Assert.That(_player.Combat.Health.Current, Is.LessThan(health), "projectile reaches beyond old expiry");
            }
            finally
            {
                _auditor.SetNeighbors(Array.Empty<SecurityEnemy>());
                Object.DestroyImmediate(wall);
                Object.DestroyImmediate(waiting);
            }
        }

        [Test]
        public void AuditorDamageOccursOnceAndIsNeverReplayedByRestore()
        {
            StartAuditorAttack();
            TickUntil(() => _auditor.Attacks == 1, 150);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(100), "Launch cannot apply instant damage.");
            Assert.That(_pool.ActiveCount, Is.EqualTo(1));
            TickUntil(() => _player.Combat.Health.Current < 100, 26);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(70));
            Tick(9);
            Tick(3, TemporalMode.Override);
            Assert.That(_auditor.State, Is.EqualTo(SecurityEnemyState.Attacking));
            Assert.That(_auditor.Attacks, Is.EqualTo(1));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(70));
            Tick(24);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(70));
            Assert.That(_auditor.State, Is.EqualTo(SecurityEnemyState.Recovering));
            Assert.That(_auditor.Cooldown, Is.InRange(.95f, 1.41f),
                "Auditor recovery is shorter but stays a real post-shot pause.");
        }

        [Test]
        public void AuditorLeadUsesBothWarningAndProjectileTravel()
        {
            var delta = new Vector3(0f, 0f, 16f);
            var velocity = Vector3.right * 5f;
            var lead = SecurityEnemy.OverstampLead(delta, velocity, .35f, 1.32f);
            var travel = (lead.magnitude - 1.32f) / SecurityEnemy.OverstampSpeed;
            Assert.That(lead.x, Is.EqualTo(5f * (.35f + travel)).Within(.01f));
            Assert.That(lead.z, Is.EqualTo(delta.z));
            Assert.That(SecurityEnemy.OverstampLead(delta, Vector3.zero, .35f, 1.32f), Is.EqualTo(delta));
        }

        [Test]
        public void OverrideRestoresExactAuditorChargeAndItsLockedAim()
        {
            StartAuditorAttack();
            TickUntil(() => _auditor.DirectionLocked, 110);
            Tick(6);
            var aim = _auditor.Aim;
            var time = _auditor.PhaseRemaining;
            Tick(18);
            MovePlayer(new Vector3(0.5f, 6.11f, 7.5f), s_ceiling);
            Tick(9, TemporalMode.Override);
            Assert.That(_auditor.State, Is.EqualTo(SecurityEnemyState.Aiming));
            Assert.That(_auditor.DirectionLocked, Is.True);
            Assert.That(_auditor.PhaseRemaining, Is.EqualTo(time));
            Assert.That(_auditor.Aim, Is.EqualTo(aim));
            Assert.That(_auditor.Attacks, Is.Zero);
            TickUntil(() => _auditor.Attacks == 1, 75);
            Assert.That(_auditor.Aim, Is.EqualTo(aim));
        }

        [Test]
        public void ResetRestoresEnemyHealthPositionAndAlertTimerWithPlayerHealth()
        {
            Isolate(_guard);
            MovePlayer(s_guardLane);
            Tick(12);
            var position = _guard.transform.position;
            var remaining = _guard.PhaseRemaining;
            var alertTick = _director.WorldTimeline.Cursor;
            TickUntil(() => _guard.Attacks == 3, 130);
            _director.DamageTarget(_guard, _guard.Body, 19, out _);
            Tick(34);
            Assert.That(_guard.Health.Current, Is.EqualTo(51));
            Assert.That(_player.Combat.Health.Current, Is.LessThan(100));

            var middle = (position + s_guardLane) * 0.5f;
            Block(new Vector3(middle.x, 1.5f, middle.z), new Vector3(2.4f, 3f, 0.6f));
            Physics.SyncTransforms();
            TickUntil(() => _guard.transform.position != position, 60);

            Tick(1, TemporalMode.Reset, 0d);
            var ticks = (int)(_director.WorldTimeline.Cursor - alertTick);
            Tick(ticks, TemporalMode.Reset, Step / _director.WorldTimeline.Rate);
            Assert.That(_director.WorldTimeline.Cursor, Is.EqualTo(alertTick));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(100));
            Assert.That(_guard.Health.Current, Is.EqualTo(70));
            Assert.That(_guard.transform.position, Is.EqualTo(position));
            Assert.That(_guard.State, Is.EqualTo(SecurityEnemyState.Alert));
            Assert.That(_guard.PhaseRemaining, Is.EqualTo(remaining));
            Assert.That(_pool.ActiveCount, Is.Zero);
        }

        [Test]
        public void OverrideUsesSavedPerceptionAndPositionUntilForwardSimulationResumes()
        {
            Isolate(_guard);
            var position = _guard.transform.position;
            var positions = new Dictionary<long, Vector3> { [_director.WorldTimeline.Cursor] = position };
            for (var tick = 0; tick < 90; tick++)
            {
                Tick(1);
                positions[_director.WorldTimeline.Cursor] = _guard.transform.position;
            }
            Assert.That(_guard.transform.position, Is.Not.EqualTo(position));
            var latest = _director.WorldTimeline.Cursor;
            MovePlayer(s_guardLane);
            Tick(35, TemporalMode.Override);
            Assert.That(_director.WorldTimeline.Cursor, Is.LessThan(latest));
            Assert.That(_guard.transform.position, Is.EqualTo(positions[_director.WorldTimeline.Cursor]),
                "Rewind must restore the actual recorded pose regardless of patrol speed.");
            Assert.That(_guard.SeesPlayer, Is.False);
            Assert.That(_pool.Generation, Is.Zero);
            MovePlayer(s_guardLane);
            Tick(1);
            Assert.That(_guard.SeesPlayer, Is.True);
            TickUntil(() => _guard.Attacks > 0, 110);
        }

        [Test]
        public void RecallKeepsKillsAndWorldAttacksButUsesCurrentPlayerPosition()
        {
            Isolate(_guard);
            Tick(24);
            MovePlayer(s_guardLane);
            Tick(86);
            Assert.That(_guard.SeesPlayer, Is.True);
            Assert.That(_guard.Attacks, Is.GreaterThan(0));
            var attacks = _guard.Attacks;
            var world = _director.WorldTimeline.Cursor;
            Tick(52, TemporalMode.Recall);
            Assert.That(_director.WorldTimeline.Cursor, Is.EqualTo(world + 52));
            Assert.That(_guard.SeesPlayer, Is.False);
            Assert.That(_guard.Health.Alive, Is.True);
            Assert.That(_guard.Attacks, Is.GreaterThanOrEqualTo(attacks));
            Tick(1);
            Kill(_guard);
            Tick(8);
            Tick(6, TemporalMode.Recall);
            Assert.That(_guard.State, Is.EqualTo(SecurityEnemyState.Dead));
            Assert.That(_guard.Body.enabled, Is.False);
        }

        [Test]
        public void BulletTimeScalesMovementAndTheEntireBurstSchedule()
        {
            Isolate(_guard);
            Tick(48);
            var patrolPosition = _guard.transform.position;
            Restart();
            Isolate(_guard);
            Tick(192, TemporalMode.BulletTime);
            Assert.That(_guard.transform.position, Is.EqualTo(patrolPosition));

            Restart();
            Isolate(_guard);
            MovePlayer(s_guardLane);
            Tick(50);
            var attacks = _guard.Attacks;
            var phase = _guard.PhaseRemaining;
            Assert.That(attacks, Is.GreaterThan(0));
            Restart();
            Isolate(_guard);
            MovePlayer(s_guardLane);
            Tick(200, TemporalMode.BulletTime);
            Assert.That(_guard.Attacks, Is.EqualTo(attacks));
            Assert.That(_guard.PhaseRemaining, Is.EqualTo(phase));
        }

        [Test]
        public void BulletTimeLetsThePlayerRunFromFloorToWallToCeiling()
        {
            MovePlayer(new Vector3(5.8f, 0.89f, -5f), Quaternion.Euler(0f, 90f, 0f));
            var motor = _player.GetComponent<GravityMotor>();
            var selection = new TemporalSelection();
            selection.Press(TemporalMode.BulletTime);
            var jump = new TemporalInput(Vector2.up, default, true, true, false, selection);
            var runUp = new TemporalInput(Vector2.up, default, false, true, false, selection);
            _director.Advance(Step, jump);
            for (var tick = 0; tick < 14; tick++)
            {
                _director.Advance(Step, runUp);
            }

            Assert.That(motor.Up, Is.EqualTo(Vector3.left));
            for (var tick = 0; tick < 155 && motor.Up != Vector3.down; tick++)
            {
                _director.Advance(Step, runUp);
            }

            Assert.That(motor.Up, Is.EqualTo(Vector3.down));
            Assert.That(_director.Mode, Is.EqualTo(TemporalMode.BulletTime));
            Assert.That(_director.WorldTimeline.Cursor, Is.EqualTo(_director.PlayerTimeline.Cursor / 4));
        }

        [TestCase((int)TemporalMode.Reset)]
        [TestCase((int)TemporalMode.Override)]
        public void WorldRewindRestoresProjectileGenerationAndDoesNotApplyTheImpact(int rawMode)
        {
            Isolate(null);
            MovePlayer(new Vector3(-4.5f, 0.89f, -5.5f));
            Tick(20);
            LaunchAtPlayer(25, 10f, 2f);
            Tick(8);
            var position = _pool.transform.GetChild(0).position;
            TickUntil(() => _player.Combat.Health.Current < 100, 40);
            Assert.That(_pool.ActiveCount, Is.Zero);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(75));

            var mode = (TemporalMode)rawMode;
            var delta = _director.WorldTimeline.Cursor - 28;
            var left = delta * TemporalTimeline.TickDuration / (mode == TemporalMode.Reset ? 4d / 3d : 2d);
            var keys = new TemporalSelection();
            keys.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, keys);
            while (left > 0.00000001d)
            {
                var chunk = System.Math.Min(left, TemporalTimeline.TickDuration);
                _director.Advance(chunk, input);
                left -= chunk;
            }

            Assert.That(_director.WorldTimeline.Cursor, Is.EqualTo(28));
            Assert.That(_pool.Generation, Is.EqualTo(1));
            Assert.That(_pool.ActiveCount, Is.EqualTo(1));
            Assert.That(Vector3.Distance(_pool.transform.GetChild(0).position, position), Is.LessThan(0.09f));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(rawMode == (int)TemporalMode.Reset ? 100 : 75));
        }

        [Test]
        public void RecallLetsAProjectileCrossTheProtectedPlayerWithoutHitting()
        {
            Isolate(null);
            MovePlayer(new Vector3(-4.5f, 0.89f, -5.5f));
            Tick(70);
            LaunchAtPlayer(25, 12f, 2f);
            var slot = _pool.transform.GetChild(0);
            var before = slot.position;
            Tick(28, TemporalMode.Recall);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(100));
            Assert.That(slot.position.z - before.z, Is.EqualTo(2.8f).Within(0.01f));
            Assert.That(_pool.ActiveCount, Is.EqualTo(1));
            Tick(10);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(100));
        }

        [TestCase("Security Unit 01")]
        [TestCase("Surveillance Drone")]
        [TestCase("Laser Auditor")]
        public void Arc01HitsAllEnemyTypes(string enemyName)
        {
            var enemy = FindEnemy(enemyName);
            var target = enemy.Body.bounds.center;
            var origin = target + Vector3.forward * -1.3f;
            FireAt(origin, target);
            Assert.That(enemy.Health.Current, Is.EqualTo(enemy.Health.Maximum - (enemy.Kind == SecurityEnemyKind.Guard ? 8 : 12)));
        }

        [Test]
        public void Arc01CanHitTheAuditorRearPowerCell()
        {
            var core = _auditor.transform.Find("Exposed Rear Power Cell").position;
            FireAt(core + Vector3.forward * 1.1f, core);
            Assert.That(_auditor.Health.Current, Is.EqualTo(72));
        }

        [Test]
        public void ADeadEnemyStopsAttackingAndItsRewardRemainsPaidAfterResurrection()
        {
            Isolate(_guard);
            MovePlayer(s_guardLane);
            TickUntil(() => _guard.Attacks == 1, 120);
            Tick(6);
            _director.Energy.Spend(50d);
            Kill(_guard);
            Assert.That(_director.Energy.Current, Is.EqualTo(70f));
            var attacks = _guard.Attacks;
            var generation = _pool.Generation;

            Tick(20);
            Assert.That(_guard.State, Is.EqualTo(SecurityEnemyState.Dead));
            Assert.That(_guard.Body.enabled, Is.False);
            Assert.That(_guard.Attacks, Is.EqualTo(attacks));
            Assert.That(_pool.Generation, Is.EqualTo(generation));
            Tick(11, TemporalMode.Override);
            Assert.That(_guard.Health.Alive, Is.True);
            Tick(1);
            var balance = _director.Energy.Current;
            Kill(_guard);
            Assert.That(_director.Energy.Current, Is.EqualTo(balance));
        }

        [TestCase((int)TemporalMode.Reset)]
        [TestCase((int)TemporalMode.Recall)]
        public void LethalEnemyProjectileCanBeSurvivedThroughPlayerRewind(int rawMode)
        {
            Isolate(null);
            MovePlayer(new Vector3(-4.5f, 0.89f, -5.5f));
            Tick(32);
            LaunchAtPlayer(100, 20f, 2f);
            TickUntil(() => !_player.Combat.Alive, 30);
            Assert.That(_director.RecoveryAvailable, Is.True);
            Tick(8, (TemporalMode)rawMode);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(100));
            Assert.That(_player.Combat.GameOver, Is.False);
        }

        [Test]
        public void SequentialRewindsKeepAiTimersAndAllowFreshAttacks()
        {
            Isolate(_guard);
            MovePlayer(s_guardLane);
            Tick(25);
            var phase = _guard.PhaseRemaining;
            for (var attempt = 0; attempt < 4; attempt++)
            {
                Tick(12);
                Tick(6, TemporalMode.Override);
                Assert.That(_guard.PhaseRemaining, Is.EqualTo(phase));
                Assert.That(_guard.Attacks, Is.Zero);
                Assert.That(_pool.Generation, Is.Zero);
            }

            TickUntil(() => _guard.Attacks == 3, 132);
            Assert.That(_pool.Generation, Is.EqualTo(3));
        }

        [Test]
        public void RestartResetsEveryEnemyAndClearsAllProjectiles()
        {
            var positions = new Vector3[_roster.Length];
            for (var index = 0; index < _roster.Length; index++)
            {
                positions[index] = _roster[index].transform.position;
                _director.DamageTarget(_roster[index], _roster[index].Body, index == 0 ? 300 : 17, out _);
            }

            Tick(44);
            LaunchAtPlayer(8, 8f, 3f);
            Assert.That(_pool.ActiveCount, Is.GreaterThan(0));
            Restart();
            for (var index = 0; index < _roster.Length; index++)
            {
                var enemy = _roster[index];
                Assert.That(enemy.Health.Current, Is.EqualTo(enemy.Health.Maximum));
                Assert.That(enemy.State, Is.EqualTo(SecurityEnemyState.Idle));
                Assert.That(enemy.Body.enabled, Is.True);
                Assert.That(enemy.transform.position, Is.EqualTo(positions[index]));
            }

            Assert.That(_pool.ActiveCount, Is.Zero);
            Assert.That(_pool.Generation, Is.Zero);
            Assert.That(_director.WorldTimeline.Cursor, Is.Zero);
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void RenderFrameRateDoesNotChangeEnemyOrProjectileSimulation(int fps)
        {
            Isolate(_guard);
            MovePlayer(s_guardLane);
            Tick(112);
            var aim = _guard.Aim;
            var position = _guard.transform.position;
            var attacks = _guard.Attacks;
            var health = _player.Combat.Health.Current;
            var projectileCount = _pool.ActiveCount;

            Restart();
            Isolate(_guard);
            MovePlayer(s_guardLane);
            for (var frame = 0; frame < fps; frame++)
            {
                _director.Advance(1d / fps * 112d * Step, default);
            }

            Assert.That(_director.WorldTimeline.Cursor, Is.EqualTo(112));
            Assert.That(_guard.Aim, Is.EqualTo(aim));
            Assert.That(_guard.transform.position, Is.EqualTo(position));
            Assert.That(_guard.Attacks, Is.EqualTo(attacks));
            Assert.That(_pool.ActiveCount, Is.EqualTo(projectileCount));
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(health));
        }

        [Test]
        public void WarmedCombatSimulationIsAllocationFreeAndKeepsFixedStorageAndObjectCount()
        {
            Isolate(_guard);
            MovePlayer(s_guardLane);
            Tick(94);
            var generation = _pool.Generation;
            var count = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            var before = GC.GetAllocatedBytesForCurrentThread();
            Tick(205);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(_pool.Generation, Is.GreaterThan(generation));
            Assert.That(allocated, Is.Zero);
            Assert.That(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, Is.EqualTo(count));

            MovePlayer(new Vector3(0f, 0.89f, -8.2f));
            Tick(600);
            Assert.That(_director.WorldTimeline.Count, Is.EqualTo(_director.WorldTimeline.Capacity));
        }

        private void StartAuditorAttack()
        {
            Isolate(_auditor);
            MovePlayer(s_auditorLane, s_ceiling);
            Tick(1);
        }

        private void FireAt(Vector3 origin, Vector3 target)
        {
            var ray = new Ray(origin, (target - origin).normalized);
            _player.Combat.Weapon.Simulate(Step, true, false, true, ray, Vector3.up, _director.PlayerProjectiles);
            Assert.That(_director.PlayerProjectiles.ActiveCount, Is.EqualTo(1));
            Tick(Mathf.CeilToInt(Vector3.Distance(origin, target) / (45f * (float)Step)) + 1);
        }

        private void LaunchAtPlayer(int damage, float speed, float distance)
        {
            var target = _player.Capsule.bounds.center;
            Assert.That(_pool.TryLaunch(target - Vector3.forward * distance, Vector3.forward, speed, 2f, 0.13f, damage, false), Is.True);
        }

        private void Isolate(SecurityEnemy keep)
        {
            foreach (var enemy in _roster)
            {
                if (enemy != keep)
                {
                    Kill(enemy);
                }
            }
        }

        private void Kill(SecurityEnemy enemy)
        {
            Assert.That(_director.DamageTarget(enemy, enemy.Body, 300, out _).Killed, Is.True);
        }

        private void TickUntil(Func<bool> condition, int limit)
        {
            for (var tick = 0; tick < limit && !condition(); tick++)
            {
                Tick(1);
            }

            Assert.That(condition(), Is.True, $"Condition unmet after {limit} ticks.");
        }

        private void Tick(int count, TemporalMode mode = TemporalMode.Normal, double elapsed = Step)
        {
            var selection = new TemporalSelection();
            selection.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, selection);
            for (var tick = 0; tick < count; tick++)
            {
                _director.Advance(elapsed, input);
            }
        }

        private void Restart()
        {
            _director.RequestRestart();
            _director.Advance(0d, default);
        }

        private static void SetGuardSeed(SecurityEnemy guard, uint seed)
        {
            typeof(SecurityEnemy).GetField("_guardSeed", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(guard, seed);
        }

        private void MovePlayer(Vector3 position, Quaternion? rotation = null)
        {
            var orientation = rotation ?? Quaternion.identity;
            _player.GetComponent<GravityMotor>().ResetAt(position, orientation);
            _player.GetComponent<GravityCamera>().ResetView(orientation);
            Physics.SyncTransforms();
        }

        private static SecurityEnemy FindEnemy(string name)
        {
            return GameObject.Find(name).GetComponent<SecurityEnemy>();
        }

        private static GameObject Block(Vector3 position, Vector3 scale)
        {
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.name = "Test Obstruction";
            obstacle.transform.position = position;
            obstacle.transform.localScale = scale;
            return obstacle;
        }
    }
}
