#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class AnnexPlantPlayTests
    {
        private TemporalDirector _director;
        private SecurityEnemy _unit;
        private SectorRoute _route;
        private PlaygroundPlayer _player;
        private Transform _room;

        private void Tick(int count = 1, TemporalMode mode = TemporalMode.Normal)
        {
            var keys = new TemporalSelection();
            keys.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, keys);
            for (var n = 0; n < count; ++n) _director.Advance(TemporalTimeline.TickDuration, input);
        }

        private IEnumerator Travel(int depth, int branch, AnnexDuty role)
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _route.Progression.DebugRestartWithSeed(41);
            for (var frame = 0; frame < 180; ++frame)
            {
                yield return null;
                var loaded = Object.FindAnyObjectByType<SectorRoute>();
                if (loaded == null || loaded == _route || loaded.Progression.Seed != 41) continue;
                _route = loaded;
                break;
            }
            Assert.That(_route.Progression.Seed, Is.EqualTo(41));
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled = false;
            _director.ExecutorTestInvulnerable = true;
            Assert.That(_route.Current.Enemies.All(e => e.Duty == AnnexDuty.None), Is.True);
            Assert.That(_route.DebugTravelCampaign(depth, branch), Is.True);
            var timeout = Time.realtimeSinceStartup + 10f;
            while (_route.Transferring && Time.realtimeSinceStartup < timeout)
            {
                _director.Advance(.05d, default);
                yield return null;
            }
            Assert.That(_route.Transferring, Is.False);
            var units = _route.Current.Enemies;
            var node = _route.CurrentNode;
            var wave = node.Room.Variants[node.Variant];
            Assert.That(node.Deck, Is.EqualTo(2));
            Assert.That(units.Length, Is.EqualTo(wave.Markers.Length));
            Assert.That(units.Count(e => e.Duty is AnnexDuty.Carbon or AnnexDuty.Surety), Is.EqualTo(1));
            Assert.That(units.Count(e => e.Duty is AnnexDuty.Press or AnnexDuty.Reclaim), Is.EqualTo(1), node.Room.Id);
            _unit = units.Single(e => e.Duty == role);
            Assert.That(_unit.Order, Is.EqualTo(FieldOrder.Standard));
            var slot = System.Array.IndexOf(units, _unit);
            Assert.That(node.Room.Prefab.Markers[wave.Markers[slot]].Enemy.Kind, Is.EqualTo(SecurityEnemyKind.Guard));
            Assert.That(((ICombatDamageable)_unit).RewardId, Is.EqualTo(node.Id * 10000 + node.Variant * 100 + wave.Markers[slot] + 1));
            _room = _route.ActiveRoom.transform;
            _player.PlaceAt(_room.TransformPoint(0f,.89f,4.15f), _room.rotation);
            Physics.SyncTransforms();
            _director.Advance(0d, default);
            Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Active));
            Assert.That(_route.Current.ActiveEnemies, Is.EqualTo(wave.InitialActive));
            Assert.That(_unit.EncounterReady, Is.EqualTo(slot < wave.InitialActive));
            Assert.That(_route.Current.PendingReinforcements, Is.EqualTo(units.Length - wave.InitialActive));
            var p = _unit.transform;
            Assert.That(Physics.Raycast(p.position, -p.up, out var support, .99f, _unit.GeometryMask, QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(support.distance, Is.EqualTo(SecurityEnemy.AxleSeat).Within(.021f));
            var voice = _unit.GetComponentsInChildren<AudioSource>(true).Single(a => a.name == role + " / drive");
            Assert.That(voice.spatialBlend, Is.EqualTo(1f));
            Assert.That(voice.outputAudioMixerGroup.name, Is.EqualTo("Enemy Weapons"));
            var hull = _unit.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == role + "Hull");
            Assert.That(hull.sharedMaterial.IsKeywordEnabled("_EMISSION"), Is.True);
            Assert.That(hull.gameObject.activeInHierarchy, Is.EqualTo(_unit.EncounterReady));
            Assert.That(_unit.transform.Find("Model").gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator SpoolGroundSlotCoexistsWithLedgerWard()
        {
            yield return Travel(10, 1, AnnexDuty.Press);
            Assert.That(_route.Current.Enemies.Count(e => e.Duty == AnnexDuty.Ward), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator VaultTechnicianLeavesDeploymentAndWaveAccountingIntact()
        {
            yield return Travel(12, 1, AnnexDuty.Reclaim);
            Assert.That(_route.Current.Enemies.Count(e => e.Duty == AnnexDuty.Ward), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CrossIndexHasAnActualContinuousBankedRouteOnBothChassis()
        {
            yield return Travel(10, 0, AnnexDuty.Press);
            VerifyBankedPath();
            yield return Travel(12, 0, AnnexDuty.Reclaim);
            VerifyBankedPath();
        }

        private Pose VerifyBankedPath()
        {
            // Search the authored room, not mock boxes. No coordinate from the
            // expected route feeds production path selection.
            var probe = new AnnexRail.Probe(_unit);
            for (var z = 5; z < 28; z += 2)
            for (var x = -12; x <= 12; x += 3)
            for (var dir = 0; dir < 4; ++dir)
            {
                var pose = new Pose(_room.TransformPoint(x, .92f, z), _room.rotation * Quaternion.Euler(0f,90f*dir,0f));
                if (probe.Scan(pose, 27.5f) < 7f) continue;
                var track = probe.Keep();
                if (track[track.Count - 1].Pose.up.y > -.99f || track.At(3.2f).up.y < .99f) continue;
                var last = pose;
                var wall = false;
                for (var u = 0f; u < track.Length; u += .091f)
                {
                    var knot = track.At(u);
                    wall |= Mathf.Abs(knot.up.y) < .02f;
                    Assert.That(probe.Valid(knot, true), Is.True, "No unsupported interpolation.");
                    Assert.That(Vector3.Distance(last.position, knot.position), Is.LessThan(.1f));
                    Assert.That(Quaternion.Angle(last.rotation, knot.rotation), Is.LessThan(10f));
                    last = knot;
                }
                Assert.That(wall, Is.True);
                return pose;
            }
            Assert.Fail("No true floor-wall-ceiling route found in " + _route.CurrentNode.Room.Id);
            return default;
        }

        [UnityTest]
        public IEnumerator PressCarriesItsLockedRollFromFloorToWallAndCeiling()
        {
            yield return Travel(10, 0, AnnexDuty.Press);
            var start = VerifyBankedPath();
            var step = (float)TemporalTimeline.TickDuration;
            _unit.transform.SetPositionAndRotation(start.position, start.rotation);
            _unit.Initialize(_director.WorldTimeline.Capacity);
            _unit.SetEncounterReady(true);
            _player.PlaceAt(start.position + start.forward * 3.2f, start.rotation);
            Physics.SyncTransforms();
            for (var n = 0; n < 350 && !_unit.DirectionLocked; n++) _unit.Simulate(step);
            Assert.That(_unit.DirectionLocked, Is.True, "The Press must select the lane, not just the independent rail probe.");
            var lane = _unit.PlantPath;
            Assert.That(lane.Banked, Is.True);
            _player.PlaceAt(start.position - start.forward * 1.5f, start.rotation);
            Physics.SyncTransforms();
            bool wall = false, ceiling = false;
            for (var n = 0; n < 240 && _unit.DirectionLocked; n++)
            {
                _unit.Simulate(step);
                wall |= Mathf.Abs(_unit.transform.up.y) < .02f;
                ceiling |= _unit.transform.up.y < -.98f;
            }
            Assert.That(wall && ceiling, Is.True, "The deployed chassis must follow the actual continuous bank through both surfaces.");
        }

        [UnityTest]
        public IEnumerator PressAdheresToTheShownVectorOnSidestepThenRewinds()
        {
            yield return Travel(10, 0, AnnexDuty.Press);
            // The first partition begins at z=7.65. Keep the entire chassis in
            // the aisle and explicitly verify support and clearance before the run.
            _unit.transform.SetPositionAndRotation(_room.TransformPoint(0f,.92f,6.70f), Quaternion.LookRotation(-_room.forward));
            _unit.Initialize(_director.WorldTimeline.Capacity);
            _unit.BeginDispatch();
            _director.Energy.Recharge();
            Physics.SyncTransforms();
            var seat = new Pose(_unit.transform.position, _unit.transform.rotation);
            var probe = new AnnexRail.Probe(_unit);
            Assert.That(probe.Valid(seat, false), Is.True, "Unoccupied, supported seating");
            Assert.That(probe.Scan(seat, 27.5f), Is.GreaterThan(2.5f), "Clear approach lane");
            Tick(44);
            Assert.That(_unit.DirectionLocked, Is.False);
            for (var n=0; n<520 && !_unit.DirectionLocked; ++n) Tick();
            Assert.That(_unit.DirectionLocked, Is.True,
                $"state={_unit.State} pos={_room.InverseTransformPoint(_unit.transform.position)} sight={_unit.SeesPlayer} " +
                $"ready={_unit.EncounterReady} cooldown={_unit.Cooldown} canDamage={_director.CanDamagePlayer}");
            var lane = _unit.PlantPath;
            Assert.That(lane, Is.Not.Null);
            Assert.That(_unit.GetComponentsInChildren<LineRenderer>().Count(r=>r.name=="Press / run-out" && r.enabled), Is.EqualTo(4));
            _player.PlaceAt(_room.TransformPoint(1.59f,.89f,4.15f), _room.rotation);
            Physics.SyncTransforms();
            var left = _unit.PhaseRemaining;
            Tick(20, TemporalMode.BulletTime);
            Assert.That(_unit.PhaseRemaining, Is.InRange(left - .11f, left - .0001f));
            for (var n=0; n<155 && _unit.State != SecurityEnemyState.Attacking; ++n) Tick();
            Assert.That(_unit.State, Is.EqualTo(SecurityEnemyState.Attacking));
            var launch = _unit.transform.position;
            Tick(2);
            Assert.That(Vector3.Distance(launch, _unit.transform.position),
                Is.EqualTo(34.4f * 2f * (float)TemporalTimeline.TickDuration).Within(.012f));
            Tick(7);
            Assert.That(_unit.PlantPath, Is.SameAs(lane));
            Assert.That(_room.InverseTransformPoint(_unit.transform.position).x, Is.EqualTo(0f).Within(.055f));
            var before = _unit.transform.position;
            Tick(6, TemporalMode.Override);
            Assert.That(Vector3.Distance(before,_unit.transform.position), Is.GreaterThan(.1f));
            Assert.That(_unit.PlantPath, Is.SameAs(lane));
        }

        [UnityTest]
        public IEnumerator PressClosesBacksOffAndReengagesWithoutIdleInCrossIndex()
        {
            yield return Travel(10, 0, AnnexDuty.Press);
            var axis = -_room.forward;
            _unit.transform.SetPositionAndRotation(_room.TransformPoint(0f,.92f,6.70f), Quaternion.LookRotation(axis));
            _unit.Initialize(_director.WorldTimeline.Capacity);
            _unit.BeginDispatch();
            Physics.SyncTransforms();
            for (var n = 0; n < 300 && !_unit.DirectionLocked; n++) Tick();
            Assert.That(_unit.DirectionLocked, Is.True, "Production Press must show its lane.");
            Assert.That(_unit.PhaseRemaining, Is.InRange(.08f, .20f), "Brief readable cue, not the old parked windup.");
            for (var n = 0; n < 30 && _unit.State != SecurityEnemyState.Attacking; n++) Tick();
            Assert.That(_unit.State, Is.EqualTo(SecurityEnemyState.Attacking));
            var attacks = _unit.Attacks;
            _director.ExecutorTestInvulnerable = false;
            var impacts = 0;
            _director.DirectionalDamage += (source, _) =>
            {
                if ((source - _unit.transform.position).sqrMagnitude < .0001f) impacts++;
            };
            var furthest = Vector3.Dot(_unit.transform.position, axis);
            var maxBack = 0f;
            var idleTicks = 0;
            var before = _unit.transform.position;
            for (var n = 0; n < 60 && _unit.Attacks == attacks; n++)
            {
                Tick();
                var projected = Vector3.Dot(_unit.transform.position, axis);
                furthest = Mathf.Max(furthest, projected);
                maxBack = Mathf.Max(maxBack, furthest - projected);
                if (_unit.State == SecurityEnemyState.Recovering &&
                    Vector3.Distance(_unit.transform.position, before) < .001f) idleTicks++;
                before = _unit.transform.position;
            }
            Assert.That(impacts, Is.EqualTo(1), "One hit, not a damage tick on every frame of contact.");
            Assert.That(maxBack, Is.InRange(.50f, 1.8f), "The chassis reverses visibly, without turning its nose around.");
            Assert.That(idleTicks, Is.LessThanOrEqualTo(1), "Recovery must be movement, not a parked timer.");
            Assert.That(_unit.Attacks, Is.EqualTo(attacks + 1), "Re-engages without waiting in place.");
        }

        [UnityTest, Category("ReclaimService")]
        public IEnumerator ReclaimLinksThreeLivingCasualtiesAndKeepsItsResurrection()
        {
            yield return Travel(12, 0, AnnexDuty.Reclaim);
            _route.Current.DebugReleaseAll();
            Tick(90);
            var casualties = _route.Current.Enemies.Where(e => e != _unit && e.Health.Alive).Take(4).ToArray();
            Assert.That(casualties.Length, Is.EqualTo(4));
            _unit.transform.SetPositionAndRotation(_room.TransformPoint(1.32f,.92f,5.25f), _room.rotation);
            _player.PlaceAt(_room.TransformPoint(0f,.89f,18f), _room.rotation);
            for (var i = 0; i < casualties.Length; ++i)
            {
                var ally = casualties[i];
                ally.transform.position = _room.TransformPoint(-1.6f + i * 1.2f, 1.25f, 7.3f);
                ally.Health.RestorePrecise(ally.Health.Maximum - 12f);
            }
            Physics.SyncTransforms();
            var before = casualties.Select(a => a.Health.PreciseCurrent).ToArray();
            var start = _unit.transform.position;
            // Real encounter actors and their live visual rig; advance only the technician
            // so that no target can accidentally walk out of this fixed line-of-sight fixture.
            void ServiceTicks(int frames)
            {
                for (int i = 0; i < frames; ++i) _unit.Simulate((float)TemporalTimeline.TickDuration);
                _unit.Present(_director.WorldTimeline, TemporalMode.Normal, true);
            }
            ServiceTicks(18);
            var treated = casualties.Where((a,i) => a.Health.PreciseCurrent > before[i]).ToArray();
            Assert.That(treated.Length, Is.EqualTo(3), "Three living allies treated in the same interval; never a fourth.");
            var lines = _unit.GetComponentsInChildren<LineRenderer>().Where(l => l.enabled && l.name == "Reclaim / service seal").ToArray();
            Assert.That(lines.Length, Is.EqualTo(3));
            foreach (var ally in treated)
                Assert.That(lines.Any(l => Vector3.Distance(l.GetPosition(l.positionCount - 1), ally.ServicePoint) < .15f), Is.True);
            Assert.That(Vector3.Distance(start, _unit.transform.position), Is.LessThan(.05f), "Hold the service position.");
            Assert.That(_unit.ServicePaid, Is.False, "Healing never spends the single resurrection.");
            int slot = _director.WorldTimeline.Capacity - 1;
            _unit.Capture(slot);
            foreach (var actor in casualties) actor.Capture(slot);
            var restoredHealth = casualties.Select(a => a.Health.PreciseCurrent).ToArray();
            var lost = treated[0];
            lost.transform.position = _room.TransformPoint(35f, 2f, 45f);
            var farHealth = lost.Health.PreciseCurrent;
            Physics.SyncTransforms();
            ServiceTicks(12);
            Assert.That(lost.Health.PreciseCurrent, Is.EqualTo(farHealth));
            foreach (var actor in casualties) actor.Restore(slot);
            _unit.Restore(slot);
            _unit.Present(_director.WorldTimeline, TemporalMode.Override, true);
            Physics.SyncTransforms();
            CollectionAssert.AreEqual(restoredHealth, casualties.Select(a => a.Health.PreciseCurrent).ToArray());
            Assert.That(lines.All(l => l.enabled && treated.Any(a => Vector3.Distance(l.GetPosition(1), a.ServicePoint) < .15f)), Is.True);

            var barrier = new GameObject("Opaque service bulkhead");
            try
            {
                barrier.layer = Enumerable.Range(0, 32).First(i => (_unit.GeometryMask & (1 << i)) != 0);
                barrier.transform.SetPositionAndRotation(_room.TransformPoint(0f,1.3f,6.35f), _room.rotation);
                barrier.AddComponent<BoxCollider>().size = new Vector3(12f,4f,.12f);
                Physics.SyncTransforms();
                ServiceTicks(1);
                Assert.That(lines.Any(l => l.enabled), Is.False, "No line or healing through solid cover.");
                CollectionAssert.AreEqual(restoredHealth, casualties.Select(a => a.Health.PreciseCurrent).ToArray());
            }
            finally { Object.DestroyImmediate(barrier); }
            Physics.SyncTransforms();
            ServiceTicks(15);
            BreakPersonalShield(_unit);
            _director.DamageTarget(_unit, _unit.Body, 11, out _);
            Tick();
            Assert.That(_unit.GetComponentsInChildren<LineRenderer>().Any(l => l.enabled && l.name == "Reclaim / service seal"), Is.False);
        }

        [UnityTest, Category("ReclaimService")]
        public IEnumerator AuditMountedReaderCanBeRepairedAcrossAnExtendedWeldGap()
        {
            yield return Travel(12, 0, AnnexDuty.Reclaim);
            var reader = _route.Current.Enemies.Single(e => e.Duty == AnnexDuty.Reader);
            var id = ((ICombatDamageable)reader).RewardId;
            var mount = reader.transform.position;
            BreakPersonalShield(reader);
            Assert.That(_director.DamageTarget(reader, reader.Body, 999, out _).Killed, Is.True);
            Assert.That(reader.Body.enabled, Is.False);
            for (var n = 0; n < 180 && !reader.WreckSettled; ++n) Tick();
            Assert.That(reader.WreckSettled, Is.True, "The original Reader model remains fixed to its mount.");

            // Keep the real campaign mount. Place the technician on the same supported
            // plane just beyond ordinary weld reach, rather than assuming a floor aisle.
            var up = reader.transform.up;
            var seat = reader.DeploymentBase.position;
            // On this seed the Reader is wall-mounted. The rightward tangent stays on
            // that wall, over four metres away; both the support and beam must be clear.
            var station = seat + Vector3.ProjectOnPlane(_room.right, up).normalized * 4.25f + up * 1.5f;
            Assert.That(Physics.Raycast(station, -up, out var support, 2.5f, _unit.GeometryMask,
                QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(Vector3.Dot(support.normal, up), Is.GreaterThan(.98f));
            var position = support.point + up * SecurityEnemy.AxleSeat;
            _unit.transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(reader.ServicePoint - position, up), up));
            _player.PlaceAt(_unit.transform.position - _unit.transform.forward * 10f, _room.rotation);
            _unit.Initialize(_director.WorldTimeline.Capacity);
            _unit.BeginDispatch();
            Physics.SyncTransforms();
            for (var n = 0; n < 180 && _unit.State != SecurityEnemyState.Aiming; ++n) Tick();
            Assert.That(Vector3.Distance(_unit.AttackOrigin, reader.ServicePoint), Is.InRange(3.81f, 4.45f));
            Assert.That(Physics.Linecast(_unit.AttackOrigin, reader.ServicePoint, _unit.GeometryMask,
                QueryTriggerInteraction.Ignore), Is.False);
            Assert.That(_unit.State, Is.EqualTo(SecurityEnemyState.Aiming));
            Assert.That(_unit.ServiceTarget, Is.SameAs(reader));
            for (var n = 0; n < 410 && !_unit.ServicePaid; ++n) Tick();

            Assert.That(_unit.ServicePaid, Is.True);
            Assert.That(reader.Health.Current, Is.EqualTo(Mathf.CeilToInt(reader.Health.Maximum * .5f)));
            Assert.That(reader.Body.enabled, Is.True);
            Assert.That(reader.transform.position, Is.EqualTo(mount));
            Assert.That(((ICombatDamageable)reader).RewardId, Is.EqualTo(id));
        }

        [UnityTest, Category("ReclaimService")]
        public IEnumerator VaultTechnicianGoesAroundOccludingBulkheadToRestoreTheSameDrone()
        {
            yield return Travel(12, 1, AnnexDuty.Reclaim);
            var drone = _route.Current.Enemies.First(e => e.Kind == SecurityEnemyKind.Drone &&
                e.Duty == AnnexDuty.None && e.Order == FieldOrder.Standard);
            var technicianPoint = _room.TransformPoint(-8.622f, .92f, 22.883f);
            // The doubled roster has several drones; the old drop is inside the
            // GardenIsland prop. This floor patch is clear but still behind the bulkhead.
            var floor = _room.TransformPoint(-2.430f, 0f, 24.157f);
            var hull = (BoxCollider)drone.Body;
            var restored = floor + _room.up * AnnexWreckMotion.ServiceLift + _room.rotation * hull.center;
            Assert.That(Physics.CheckBox(restored, hull.size * .5f + new Vector3(.48f,0f,.48f), _room.rotation,
                _unit.GeometryMask, QueryTriggerInteraction.Ignore), Is.False);
            drone.transform.SetPositionAndRotation(floor + _room.up * 3.2f, _room.rotation);
            drone.Initialize(_director.WorldTimeline.Capacity);
            Physics.SyncTransforms();
            var id = ((ICombatDamageable)drone).RewardId;
            BreakPersonalShield(drone);
            Assert.That(_director.DamageTarget(drone, drone.Body, 999, out _).Killed, Is.True);
            for (var n = 0; n < 320 && !drone.WreckSettled; ++n) Tick();
            Assert.That(drone.WreckSettled, Is.True);
            // The doubled roster changes the technician's initial slot. Anchor this
            // fixture across the same bulkhead, rather than relying on spawn order.
            var toward = Vector3.ProjectOnPlane(drone.ServicePoint - technicianPoint, _room.up);
            _unit.transform.SetPositionAndRotation(technicianPoint, Quaternion.LookRotation(toward, _room.up));
            _unit.Initialize(_director.WorldTimeline.Capacity);
            _unit.BeginDispatch();
            Physics.SyncTransforms();
            Assert.That(Physics.Linecast(_unit.AttackOrigin, drone.ServicePoint, _unit.GeometryMask,
                QueryTriggerInteraction.Ignore), Is.True, "The direct route starts behind the bulkhead.");
            for (var n = 0; n < 1700 && !_unit.ServicePaid; ++n) Tick();
            Assert.That(_unit.ServicePaid, Is.True, $"A blocked direct line must not trap the technician on the wall. Technician {_room.InverseTransformPoint(_unit.transform.position)}, state {_unit.State}, target {_unit.ServiceTarget}, wreck {_room.InverseTransformPoint(drone.ServicePoint)}, ready {drone.WreckSettled}.");
            Assert.That(drone.Health.Current, Is.EqualTo(Mathf.CeilToInt(drone.Health.Maximum * .5f)));
            Assert.That(drone.Body.enabled, Is.True);
            Assert.That(((ICombatDamageable)drone).RewardId, Is.EqualTo(id));
        }

        [UnityTest, Category("ReclaimService")]
        public IEnumerator AuditRepairCanBeInterruptedThenRaisesTheSameDroneOnlyOnce()
        {
            yield return Travel(12, 0, AnnexDuty.Reclaim);
            _route.Current.DebugReleaseAll();
            var drone = _route.Current.Enemies.First(e => e.Kind == SecurityEnemyKind.Drone &&
                e.Duty == AnnexDuty.None && e.Order == FieldOrder.Standard);
            _unit.transform.SetPositionAndRotation(_room.TransformPoint(1.32f,.92f,5.25f), _room.rotation);
            drone.transform.SetPositionAndRotation(_room.TransformPoint(-.6f,1.87f,7.32f), _room.rotation);
            foreach (var actor in new[] { _unit, drone }) actor.Initialize(_director.WorldTimeline.Capacity);
            _unit.BeginDispatch();
            _director.Energy.Recharge();
            Physics.SyncTransforms();
            var id = ((ICombatDamageable)drone).RewardId;
            var slots = _route.Current.Enemies.Length;
            BreakPersonalShield(drone);
            Assert.That(_director.DamageTarget(drone, drone.Body, 999, out _).Killed, Is.True);
            Tick(12);
            Assert.That(_unit.ServiceTarget, Is.Null, "Don't target a chassis in the air.");
            for (var n=0; n<300 && _unit.State!=SecurityEnemyState.Aiming; ++n) Tick();
            Assert.That(drone.WreckSettled, Is.True);
            Assert.That(_unit.ServiceTarget, Is.SameAs(drone));
            Assert.That(_unit.State, Is.EqualTo(SecurityEnemyState.Aiming));
            Assert.That(_unit.GetComponentsInChildren<LineRenderer>().Count(r=>r.name=="Reclaim / service seal" && r.enabled), Is.EqualTo(4));
            Tick(40);
            BreakPersonalShield(_unit);
            Assert.That(_director.DamageTarget(_unit, _unit.Body, 11, out _).Amount, Is.EqualTo(11));
            Assert.That(_unit.ServiceTarget, Is.Null);
            Assert.That(_unit.ServicePaid, Is.False);
            Tick(10);
            Tick(14, TemporalMode.Override);
            Assert.That(_unit.ServiceTarget, Is.SameAs(drone));
            Assert.That(_unit.State, Is.EqualTo(SecurityEnemyState.Aiming));
            Tick(185);
            Assert.That(drone.Health.Alive, Is.False);
            for (var n=0; n<220 && !_unit.ServicePaid; ++n) Tick();
            Assert.That(_unit.ServicePaid, Is.True);
            Assert.That(drone.Health.Current, Is.EqualTo(Mathf.CeilToInt(drone.Health.Maximum*.5f)));
            Assert.That(drone.Body.enabled, Is.True);
            Assert.That(((ICombatDamageable)drone).RewardId, Is.EqualTo(id));
            BreakPersonalShield(drone);
            Assert.That(_director.DamageTarget(drone, drone.Body, 999, out _).Killed, Is.True);
            Assert.That(_director.Energy.Reward(id), Is.False);
            Tick(446);
            Assert.That(drone.Health.Alive, Is.False);
            Assert.That(_unit.Attacks, Is.EqualTo(1));
            Assert.That(_route.Current.Enemies.Length, Is.EqualTo(slots));
        }
        private void BreakPersonalShield(SecurityEnemy enemy)
        {
            if (enemy.EscalationShield > 0f)
            {
                var absorbed = _director.DamageTarget(enemy, enemy.Body, enemy.EscalationShield, out _);
                Assert.That(absorbed.Absorbed, Is.True);
                Assert.That(enemy.EscalationShield, Is.Zero);
            }
        }
    }
}
#endif
