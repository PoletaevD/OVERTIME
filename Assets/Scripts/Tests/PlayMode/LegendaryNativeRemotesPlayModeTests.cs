#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class LegendaryNativeRemotesPlayModeTests
    {
        private const double Step = TemporalTimeline.TickDuration;
        private static readonly Vector3 Origin = new(186f, 85f, -194f);
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private SectorRoute _route;
        private TemporalProjectileEmitter _pool;
        private CombatWeapon _gun;
        private GameObject _fixture;

        [UnitySetUp]
        public IEnumerator OpenRange()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Security Sector.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
            _director.ExecutorTestInvulnerable = true;
            _director.SetRewardSelection(false);
            _gun = _player.Combat.Weapon;
            // This authored range uses legacy slots until the normal instance loadout is initialized.
            _gun.StartWithWeapon(_gun.AuthoredPrimary);
            _pool = _director.PlayerProjectiles;
            _fixture = new GameObject("QA / legendary native range");
            _fixture.transform.position = Origin;
            _player.PlaceAt(Origin + Vector3.up * .05f, Quaternion.identity);
            Physics.SyncTransforms();
            _director.SealHistory();
        }

        [UnityTearDown]
        public IEnumerator CloseRange()
        {
            if (_fixture != null) Object.Destroy(_fixture);
            yield return null;
        }

        [Test]
        public void RemoteApprovalOnlyTriggersNewestOwnedOriginalAndOlderFuseStillTicks()
        {
            const int owned = 82210, foreign = 82211;
            var aim = new Ray(Origin + Vector3.up * 2f, Vector3.forward);
            var fan = new WeaponAffix(WeaponModifier.FanOutput, 1f);
            var owner = Equip(WeaponId.Restructuring, WeaponSignature.RemoteApproval, owned, fan);
            var detonation = new List<Vector3>();
            _director.ArcCuePlayed += (cue, point) => { if (cue == ArcCue.RestructuringBurst) detonation.Add(point); };

            Fire(aim);
            var first = Originals(owned).Single();
            Equip(WeaponId.Restructuring, WeaponSignature.RemoteApproval, foreign);
            Fire(new Ray(aim.origin + Vector3.left * 4f, aim.direction));
            var notOurs = Originals(foreign).Single();
            // The authored fuse pool is limited to six, including fan children.
            // Age out the shorter-lived first fan before the next accepted shot.
            for (var n = 0; n < 108 && Slots().Any(i => Read<bool>(i, "FuseSide")); n++)
                _pool.SimulateArc((float)Step);
            Assert.That(Originals(owned), Has.Member(first));
            _gun.DebugEquipInstance(owner);
            Fire(new Ray(aim.origin + Vector3.right * 4f, aim.direction));
            var newest = Originals(owned).OrderBy(Generation).Last();
            Assert.That(newest, Is.Not.EqualTo(first));
            var siblings = Slots().Where(i => Read<bool>(i, "FuseSide")).ToArray();
            Assert.That(siblings, Is.Not.Empty, "Fixture must actually spawn the smaller child shots");
            var earlierRemaining = Remaining(first);
            Assert.That(_gun.TryUseLegendaryRemote(_pool, aim), Is.True);
            Assert.That(Slots(), Has.No.Member(newest));
            Assert.That(Slots(), Has.Member(first));
            Assert.That(Slots(), Has.Member(notOurs));
            Assert.That(siblings.All(i => Slots().Contains(i)), Is.True);
            Assert.That(Remaining(first), Is.EqualTo(earlierRemaining));
            Assert.That(detonation.Count, Is.EqualTo(1));
            _pool.SimulateArc((float)Step);
            Assert.That(Remaining(first), Is.LessThan(earlierRemaining));
            for (var n = 0; n < 360 && (Slots().Contains(first) || Slots().Contains(notOurs)); n++)
                _pool.SimulateArc((float)Step);
            Assert.That(Slots(), Has.No.Member(first));
            Assert.That(detonation.Count, Is.EqualTo(3), "Two originals mature normally after the one remote burst");
            Assert.That(_gun.TryUseLegendaryRemote(_pool, aim), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ChainOfCustodyMotorJumpMovesOnlyActuallyLinkedVisibleGuards(bool blocked)
        {
            Box(new Vector3(0f, -.25f, 2f), new Vector3(24f, .5f, 24f));
            _player.PlaceAt(Origin + Vector3.up, Quaternion.identity);
            Physics.SyncTransforms();
            _director.SealHistory();
            for (var i = 0; i < 75; i++) Tick();
            var guards = _route.Current.Enemies.Where(enemy => enemy.Kind == SecurityEnemyKind.Guard).Take(2).ToArray();
            Assert.That(guards.Length, Is.EqualTo(2));
            for (var index = 0; index < guards.Length; index++)
            {
                var guard = guards[index];
                guard.SetEncounterReady(true);
                guard.Health.Restore(guard.Health.Maximum);
                guard.PlaceDeployment(new Pose(Origin + new Vector3(0f, .90f, index == 0 ? 2f : 4.8f), Quaternion.identity));
            }
            Physics.SyncTransforms();
            Equip(WeaponId.ChainOfCommand, WeaponSignature.ChainOfCustody, 82212);
            var hp = guards.Select(guard => guard.Health.PreciseCurrent).ToArray();
            var a = guards[0].Body.bounds.center;
            Fire(new Ray(a - Vector3.forward * 1.6f, Vector3.forward));
            for (var n = 0; n < 24 && guards[1].Health.PreciseCurrent >= hp[1]; n++) _pool.SimulateArc((float)Step);
            Assert.That(guards[0].Health.PreciseCurrent, Is.LessThan(hp[0]), "Primary target was actually hit");
            Assert.That(guards[1].Health.PreciseCurrent, Is.LessThan(hp[1]), "Second guard actually paid chain damage");
            Assert.That(guards.All(guard => guard.Health.Alive && !guard.HasReloadKickback), Is.True);
            var paid = guards.Select(guard => guard.Health.PreciseCurrent).ToArray();

            if (blocked)
            {
                a = guards[0].Body.bounds.center;
                var b = guards[1].Body.bounds.center;
                var wall = Box((a + b) / 2f - Origin, new Vector3(5f, 3f, .16f));
                wall.rotation = Quaternion.LookRotation(b - a, Vector3.up);
                Physics.SyncTransforms();
                Assert.That(Physics.Linecast(a, b, guards[0].GeometryMask, QueryTriggerInteraction.Ignore), Is.True);
            }

            var clear = !Physics.Linecast(guards[0].Body.bounds.center, guards[1].Body.bounds.center,
                out var obstruction, guards[0].GeometryMask, QueryTriggerInteraction.Ignore);
            Assert.That(clear, Is.EqualTo(!blocked), $"Actual linked pair LOS; first obstacle {obstruction.collider?.name}");
            var y = _player.transform.position.y;
            var prior = guards.Select(guard => guard.transform.position).ToArray();
            var pull = Vector3.ProjectOnPlane(prior[1] - prior[0], Vector3.up).normalized;
            bool[] queued = null;
            void ObserveRealJump() => queued = guards.Select(guard => guard.HasReloadKickback).ToArray();
            _player.Motor.Jumped += ObserveRealJump;
            try { Tick(jump: true); }
            finally { _player.Motor.Jumped -= ObserveRealJump; }
            for (var i = 0; i < 3; i++) Tick();
            Assert.That(_player.transform.position.y, Is.GreaterThan(y + .01f), "Verify real motor jump in both controls");
            Assert.That(queued, Is.EqualTo(new[] { !blocked, !blocked }), "Inspect the release at the real motor jump before its physics follow-through.");
            if (!blocked)
            {
                Assert.That(Vector3.Dot(guards[0].transform.position - prior[0], pull), Is.GreaterThan(.025f),
                    "The first grounded target must physically move toward its link.");
                Assert.That(Vector3.Dot(guards[1].transform.position - prior[1], -pull), Is.GreaterThan(.025f),
                    "The second grounded target must physically move toward its link.");
            }
            Assert.That(guards.Select(guard => guard.Health.PreciseCurrent).ToArray(), Is.EqualTo(paid),
                "Jump is movement only");
        }

        [Test]
        public void CutTheCornerUsesOneRealSurfaceBankAndTheNextBankIsStock()
        {
            Box(new Vector3(0f, 0f, 4.25f), new Vector3(32f, 26f, .5f));
            Box(new Vector3(0f, 0f, -4.25f), new Vector3(32f, 26f, .5f));
            Equip(WeaponId.Severance, WeaponSignature.CutTheCorner, 82213);
            var aim = new Ray(Origin + Vector3.up * 2f, new Vector3(.34f, .02f, .94f).normalized);
            Fire(aim);
            var slot = Slots().Single();
            var before = Flight(slot);
            var count = Banks(slot);
            Assert.That(count, Is.GreaterThanOrEqualTo(2));
            var targets = new List<Vector3>();
            _director.ArcCuePlayed += (cue, point) => { if (cue == ArcCue.SeveranceBounce) targets.Add(point); };
            var command = new Ray(aim.origin, Vector3.up);
            Assert.That(_gun.TryUseLegendaryRemote(_pool, command), Is.True);
            Assert.That(Vector3.Angle(Flight(slot), before), Is.LessThan(.02f), "Command does not steer before contact");
            WaitForBank(targets, 1);
            Assert.That(targets[0].z - Origin.z, Is.EqualTo(4f).Within(.08f));
            var first = Flight(slot);
            var stock = Vector3.Reflect(before, Vector3.back);
            Assert.That(Vector3.Angle(first, stock), Is.InRange(2f, 30.1f));
            Assert.That(first.z, Is.EqualTo(stock.z).Within(.005f), "Keep stock normal component");
            Assert.That(Banks(slot), Is.EqualTo(count - 1));
            Assert.That(_gun.TryUseLegendaryRemote(_pool, command), Is.False, "Cannot arm this disk twice");
            WaitForBank(targets, 2);
            Assert.That(targets[1].z - Origin.z, Is.EqualTo(-4f).Within(.08f));
            Assert.That(Vector3.Angle(Flight(slot), Vector3.Reflect(first, Vector3.forward)), Is.LessThan(.08f));
            Assert.That(Banks(slot), Is.EqualTo(count - 2));
        }

        [Test]
        public void CutTheCornerAnEnemyContactDoesNotSpendTheQueuedSurfaceBank()
        {
            Box(new Vector3(0f, 0f, -4.25f), new Vector3(32f, 26f, .5f));
            var guard = _route.Current.Enemies.First(enemy => enemy.Kind == SecurityEnemyKind.Guard);
            PlaceBody(guard, new Vector3(0f, 1f, 3f));
            Equip(WeaponId.Severance, WeaponSignature.CutTheCorner, 82214);
            var body = guard.Body.bounds.center;
            var aim = new Ray(body + new Vector3(-.2f, 0f, -2f), new Vector3(.10f, 0f, 1f).normalized);
            Fire(aim);
            var slot = Slots().Single();
            var hp = guard.Health.PreciseCurrent;
            var contacts = new List<Vector3>();
            _director.ArcCuePlayed += (cue, point) => { if (cue == ArcCue.SeveranceBounce) contacts.Add(point); };
            Assert.That(_gun.TryUseLegendaryRemote(_pool, new Ray(aim.origin, Vector3.up)), Is.True);
            WaitForBank(contacts, 1);
            Assert.That(guard.Health.PreciseCurrent, Is.LessThan(hp), "This contact paid actual actor damage");
            Assert.That(Read<bool>(slot, "LegendaryBankPending"), Is.True);
            Assert.That(Read<bool>(slot, "LegendaryBankSpent"), Is.False);
            WaitForBank(contacts, 2);
            Assert.That(contacts[1].z - Origin.z, Is.EqualTo(-4f).Within(.08f));
            Assert.That(Read<bool>(slot, "LegendaryBankPending"), Is.False);
            Assert.That(Read<bool>(slot, "LegendaryBankSpent"), Is.True);
        }

        private void WaitForBank(List<Vector3> banks, int count)
        {
            for (var n = 0; n < 90 && banks.Count < count; n++) _pool.SimulateArc((float)Step);
            Assert.That(banks.Count, Is.EqualTo(count));
        }

        private WeaponInstance Equip(WeaponId id, WeaponSignature signature, int instanceId, params WeaponAffix[] mods)
        {
            var definition = AssetDatabase.FindAssets("t:WeaponDefinition")
                .Select(guid => AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .First(def => def != null && def.Id == id);
            var instance = new WeaponInstance(instanceId, definition, WeaponRarity.Legendary, mods);
            _gun.DebugEquipInstance(instance);
            Assert.That(_gun.Instance(_gun.ActiveSlot), Is.SameAs(instance));
            Assert.That(_gun.ActiveSignature, Is.EqualTo(signature));
            return instance;
        }

        private void Fire(Ray ray)
        {
            var fired = 0;
            void Shot() => fired++;
            _gun.ShotFired += Shot;
            var ammo = _gun.Magazine;
            // Keep projectile world time fixed while the real trigger and weapon cooldown advance.
            try
            {
                for (var i = 0; i < 180 && fired == 0; i++)
                    _gun.Simulate(Step, true, false, true, ray, Vector3.up, _pool, fireHeld: true);
                Assert.That(fired, Is.EqualTo(1));
                Assert.That(_gun.Magazine, Is.EqualTo(ammo - 1));
            }
            finally { _gun.ShotFired -= Shot; }
        }

        private void Tick(bool jump = false)
        {
            _director.Advance(Step, new TemporalInput(default, default, jump, false, false, new TemporalSelection()));
        }

        private Transform Box(Vector3 local, Vector3 size)
        {
            var box = new GameObject("QA / real solid surface", typeof(BoxCollider));
            box.transform.SetParent(_fixture.transform, false);
            box.transform.localPosition = local;
            box.GetComponent<BoxCollider>().size = size;
            Physics.SyncTransforms();
            return box.transform;
        }

        private void PlaceBody(SecurityEnemy enemy, Vector3 local)
        {
            enemy.SetEncounterReady(true);
            enemy.Health.Restore(enemy.Health.Maximum);
            Physics.SyncTransforms();
            enemy.transform.position += Origin + local - enemy.Body.bounds.center;
            Physics.SyncTransforms();
        }

        private IEnumerable<int> Slots()
        {
            for (var i = 0; i < _pool.PoolCapacity; i++)
                if (_pool.TryReadArc(i, out _, out _, out _, out _, out _, out _)) yield return i;
        }

        private IEnumerable<int> Originals(int owner) =>
            Slots().Where(i => Read<int>(i, "LegendaryWeaponInstanceId") == owner && !Read<bool>(i, "FuseSide"));
        private uint Generation(int slot) => Read<uint>(slot, "Generation");

        private T Read<T>(int slot, string name)
        {
            // Read only: these ownership/budget internals have no existing observation API.
            var ledger = (System.Array)typeof(TemporalProjectileEmitter).GetField("_live", Fields).GetValue(_pool);
            var entry = ledger.GetValue(slot);
            return (T)entry.GetType().GetField(name, Fields).GetValue(entry);
        }

        private float Remaining(int slot)
        {
            Assert.That(_pool.TryReadArc(slot, out _, out _, out _, out _, out var time, out _), Is.True);
            return time;
        }

        private Vector3 Flight(int slot)
        {
            Assert.That(_pool.TryReadArc(slot, out _, out var flight, out _, out _, out _, out _), Is.True);
            return flight.direction;
        }

        private int Banks(int slot)
        {
            Assert.That(_pool.TryReadProjectile(slot, out _, out var count, out _, out _), Is.True);
            return count;
        }
    }
}
#endif
