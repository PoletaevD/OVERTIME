using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class Stage052PlayModeTests
    {
        private const string SceneName = "Security Route Stage 05A.1";
        private const double Step = TemporalTimeline.TickDuration;
        private SectorRoute _route;
        private PlaygroundPlayer _player;
        private TemporalDirector _director;

        [UnitySetUp]
        public IEnumerator OpenPlayableRoute()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
        }

        [UnityTest]
        public IEnumerator WalksLeftDoorsAndCompletesAllFiveEncounters()
        {
            yield return TraverseSector(0);
        }

        [UnityTest]
        public IEnumerator WalksRightDoorsAndCompletesAllFiveEncounters()
        {
            yield return TraverseSector(1);
        }

        [Test]
        public void DirectiveStartsAloneAndClearDoesNotGrantReserveAmmo()
        {
            var gun = _route.Weapon;
            Assert.That(_route.Seamless, Is.True);
            Assert.That(_route.SelectingSecondary || _director.RewardSelection, Is.False);
            Assert.That(gun.ActiveDefinition.Id, Is.EqualTo(WeaponId.Directive));
            Assert.That(gun.HasSecondary, Is.False);
            Assert.That(gun.Instance(0).Affixes, Is.Empty);
            Assert.That(gun.Reserve, Is.EqualTo(gun.ActiveDefinition.Tuning.Reserve));
            Assert.That(_route.Progression.Build.Revision, Is.Zero);
            var reserve = gun.Reserve;
            ClearFight();
            Assert.That(gun.Reserve, Is.EqualTo(reserve));
            Assert.That(gun.InfiniteReserve, Is.True);
            Assert.That(_director.RewardSelection, Is.False);
            Assert.That(_route.Progression.Selection.Count, Is.Zero);
            Assert.That(_route.InPassage, Is.True);
        }

        [Test]
        public void RecoveryIsOccludedAndUniqueThroughPlayerAndWorldRewind()
        {
            var gun = _route.Weapon;
            var before = gun.Capture();
            _director.Energy.Spend(70);
            var paid = 0;
            _director.RecoveryCollected += (hp, charge) => { paid++; Assert.That(charge, Is.EqualTo(15f).Within(.001f)); };
            Assert.That(_route.DebugLootRecovery(true), Is.True);
            var crate = ChildNamed("Chrono Orb");
            StepFrames(24);
            var position = crate.position;
            var cover = new GameObject("Recovery Contact Occlusion");
            try
            {
                cover.transform.position = position - Vector3.forward * 0.29f;
                cover.AddComponent<BoxCollider>().size = new Vector3(1.1f, 1.6f, 0.08f);
                _player.PlaceAt(new Vector3(position.x, 0.89f, position.z - 0.75f), Quaternion.identity);
                Physics.SyncTransforms();
                _director.Advance(Step, default);
                Assert.That(crate.gameObject.activeSelf, Is.True);
                Assert.That(paid, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(cover);
            }

            _player.PlaceAt(new Vector3(position.x, 0.89f, position.z), Quaternion.identity);
            Physics.SyncTransforms();
            _director.Advance(Step, default);
            Assert.That(crate.gameObject.activeSelf, Is.False);
            Assert.That(paid, Is.EqualTo(1));
            StepFrames(24);
            foreach (var mode in new[] { TemporalMode.Recall, TemporalMode.Reset, TemporalMode.Override })
            {
                _director.Energy.Recharge();
                StepFrames(10, new TemporalInput(default, default, false, false, false, Selection(mode)));
                StepFrames(10);
                Assert.That(paid, Is.EqualTo(1), mode.ToString());
                Assert.That(crate.gameObject.activeSelf, Is.False, mode.ToString());
            }

            gun.Restore(before);
            gun.Restore(before);
            Assert.That(paid, Is.EqualTo(1));
        }

        [Test]
        public void PhysicalSwapPreservesMagazineAndInstanceIdentity()
        {
            var gun = _route.Weapon;
            var original = gun.Instance(0);
            StepFrames(1, new TemporalInput(default, default, false, false, true, default));
            var rounds = gun.Magazine;
            ClearFight();
            Assert.That(_director.RewardSelection, Is.False);
            Assert.That(_route.DebugLootWeapon(WeaponId.Termination, WeaponRarity.Rare, 1 << (int)WeaponModifier.SlugConversion, 44, false), Is.True);
            var shotgun = ChildNamed("ARC-02  /  Termination", true);
            LookAt(shotgun.position);
            Interact();
            Assert.That(gun.HasSecondary, Is.True);
            Assert.That(gun.Instance(1).Modifier(WeaponModifier.SlugConversion), Is.Positive);
            Assert.That(gun.Instance(0), Is.SameAs(original));

            var reserve = gun.Ammo(WeaponId.Directive);
            Assert.That(_route.DebugLootWeapon(WeaponId.Deadline, WeaponRarity.Common, 0, 38, false), Is.True);
            var rail = ChildNamed("ARC-03  /  Deadline", true);
            LookAt(rail.position);
            Interact();
            Assert.That(gun.Instance(0).Definition.Id, Is.EqualTo(WeaponId.Deadline));

            var dropped = ChildNamed("ARC-00  /  Directive", true);
            LookAt(dropped.position);
            Interact();
            Assert.That(gun.Instance(0), Is.SameAs(original));
            Assert.That(gun.Magazine, Is.EqualTo(rounds));
            Assert.That(gun.Ammo(WeaponId.Directive), Is.EqualTo(reserve));
            Assert.That(_director.PlayerTimeline.Count, Is.EqualTo(1));
        }

        [Test]
        public void KeyboardPicksUpSwapsAndSwingsKnife()
        {
            var gun = _route.Weapon;
            ClearFight();
            Assert.That(_director.RewardSelection, Is.False);
            Assert.That(_route.DebugLootWeapon(WeaponId.Termination, WeaponRarity.Common, 0, 44, false), Is.True);
            LookAt(ChildNamed("ARC-02  /  Termination", true).position);

            using var keyboard = new SyntheticKeyboard();
            var input = _player.Input;
            input.SendMessage("OnApplicationFocus", true);
            input.SetRewardSelection(false);
            try
            {
                Press(Key.E);
                Assert.That(input.InteractPressed, Is.True);
                Assert.That(input.RechargePressed, Is.True);
                StepFrames(1, new TemporalInput(default, default, false, false, false, default, interactPressed: input.InteractPressed));
                Assert.That(gun.HasSecondary, Is.True);
                Assert.That(gun.ActiveDefinition.Id, Is.EqualTo(WeaponId.Directive));

                Press(Key.Q);
                Assert.That(input.WeaponSelection, Is.EqualTo(WeaponSlotInput.Toggle));
                StepFrames(1, new TemporalInput(default, default, false, false, false, default, weaponSelection: input.WeaponSelection));
                StepFrames(60);
                Assert.That(gun.ActiveDefinition.Id, Is.EqualTo(WeaponId.Termination));

                Press(Key.F);
                Assert.That(input.MeleePressed, Is.True);
                Assert.That(input.RechargePressed, Is.False);
                StepFrames(1, new TemporalInput(default, default, false, false, false, default, meleePressed: input.MeleePressed));
                Assert.That(_player.Combat.Knife.Active, Is.True);
            }
            finally
            {
                input.SendMessage("OnApplicationFocus", false);
            }

            void Press(Key key)
            {
                input.ClearCombatCommands();
                InputSystem.QueueStateEvent(keyboard.Device, new KeyboardState(key));
                InputSystem.Update();
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RoomWeaponRewardRetiresOtherChoiceWithoutCrates(bool replace)
        {
            if (replace)
            {
                Assert.That(_route.DebugLootWeapon(WeaponId.Termination, WeaponRarity.Rare, 1 << (int)WeaponModifier.SlugConversion, 44, true), Is.True);
                StepFrames(1, new TemporalInput(default, default, false, false, true, default));
            }

            var gun = _route.Weapon;
            var original = gun.Instance(gun.ActiveSlot);
            var magazine = gun.Magazine;
            ClearFight();
            Assert.That(_director.RewardSelection, Is.False);
            var room = _route.ActiveRoom;
            var node = _route.CurrentNode;
            var rewards = new WeaponLootRoll().Roll(_route.Progression.Seed, node, ArcArmory.AppendTo(gun.AuthoredPrimary, _route.SecondaryOptions[0], _route.SecondaryOptions[1], _route.SecondaryOptions[2]));
            var chosen = ChildNamed(rewards[0].Definition.DisplayName, true);
            var rejected = ChildNamed(rewards[1].Definition.DisplayName, true);
            var crates = room.transform.Cast<Transform>().Where(child => child.name.StartsWith("Ammunition /", System.StringComparison.Ordinal) && child.gameObject.activeSelf).ToArray();
            Assert.That(crates, Is.Empty);

            _player.PlaceAt(new Vector3(chosen.position.x + 0.78f, 0.89f, chosen.position.z - 0.6f), room.Exit.rotation);
            Physics.SyncTransforms();
            LookAt(chosen.position);
            Interact();
            var slot = replace ? gun.ActiveSlot : 1;
            var acquired = gun.Instance(slot);
            Assert.That(acquired.InstanceId, Is.EqualTo(rewards[0].InstanceId));
            Assert.That(rejected.gameObject.activeSelf, Is.False);
            Assert.That(_route.LootHint, Is.Empty);
            Assert.That(_director.PlayerTimeline.Count, Is.EqualTo(1));

            StepFrames(20);
            StepFrames(16, new TemporalInput(default, default, false, false, false, Selection(TemporalMode.Reset)));
            _player.PlaceAt(new Vector3(rejected.position.x - 0.78f, 0.89f, rejected.position.z - 0.6f), room.Exit.rotation);
            Physics.SyncTransforms();
            LookAt(rejected.position);
            Interact();
            room.GetComponent<EncounterLoot>().DropWeapons(node.Id, rewards, true);
            Assert.That(gun.Instance(slot), Is.SameAs(acquired));
            Assert.That(rejected.gameObject.activeSelf, Is.False);

            if (replace)
            {
                var oldModel = ChildNamed(original.Definition.DisplayName, true);
                _player.PlaceAt(new Vector3(oldModel.position.x + 0.78f, 0.89f, oldModel.position.z - 0.6f), room.Exit.rotation);
                Physics.SyncTransforms();
                LookAt(oldModel.position);
                Interact();
                Assert.That(gun.Instance(slot), Is.SameAs(original));
                Assert.That(gun.Magazine, Is.EqualTo(magazine));
                Assert.That(gun.Instance(slot).Modifier(WeaponModifier.SlugConversion), Is.Positive);
            }
        }

        [Test]
        public void AdsQueuesCameraRecoilAndReturnsToHipFire()
        {
            var gun = _route.Weapon;
            var held = new TemporalInput(default, default, false, false, false, default, aimHeld: true);
            StepFrames(38, held);
            Assert.That(gun.Aiming, Is.True);
            Assert.That(gun.AimBlend, Is.EqualTo(1f));
            var aim = _player.AimRay;
            StepFrames(1, new TemporalInput(default, default, false, false, true, default, aimHeld: true));
            Assert.That(_player.CameraRig.PendingRecoil.y, Is.Positive);
            StepFrames(38);
            Assert.That(gun.Aiming, Is.False);
            Assert.That(gun.AimBlend, Is.Zero);
            Assert.That(Vector3.Angle(_player.AimRay.direction, aim.direction), Is.GreaterThan(0.5f));
        }

        [Test]
        public void KnifeWindupAndRestoreDoNotPublishAnotherSwing()
        {
            var knife = _player.Combat.Knife;
            var starts = 0;
            knife.Started += () => starts++;
            var before = _route.Weapon.Magazine;
            StepFrames(1, new TemporalInput(default, default, false, false, true, default, meleePressed: true));
            var windup = knife.State;
            Assert.That(windup.Active, Is.True);
            Assert.That(windup.Resolved, Is.False);
            Assert.That(_route.Weapon.Magazine, Is.EqualTo(before));
            StepFrames(16);
            Assert.That(knife.State.Resolved, Is.True);
            knife.Restore(windup);
            Assert.That(knife.State.Resolved, Is.False);
            Assert.That(starts, Is.EqualTo(1));

            StepFrames(85);
            _director.Energy.Recharge();
            StepFrames(1, new TemporalInput(default, default, false, false, false, Selection(TemporalMode.Override), meleePressed: true));
            Assert.That(knife.Active, Is.False);
            Assert.That(starts, Is.EqualTo(1));
        }

        [Test]
        public void AcceleratorAndSplitterKeepBoundedWorldState()
        {
            var pool = _director.PlayerProjectiles;
            var shot = new Ray(new Vector3(100f, 100f, 100f), Vector3.forward);
            var effects = new ProjectileBallistics(WeaponId.Compliance, 1, 0, 1f, 0f, 0f, 0f, 0f, 0f, splitDistance: 3f, acceleration: 1f);
            Assert.That(pool.TryLaunchVolley(shot, Vector3.up, Vector3.zero, 24f, 2f, 40f, 0.04f, 25f, Physics.DefaultRaycastLayers, false, false, effects, 1, 0f, 0f, 0f), Is.True);
            StepFrames(32);
            Assert.That(pool.ActiveCount, Is.EqualTo(3));
            Assert.That(pool.TryReadFlight(0, out _, out var speed, out var split), Is.True);
            Assert.That(speed, Is.GreaterThan(24f));
            Assert.That(split, Is.True);
            StepFrames(45);
            Assert.That(pool.Generation, Is.EqualTo(3));

            _director.Energy.Recharge();
            StepFrames(40, new TemporalInput(default, default, false, false, false, Selection(TemporalMode.Override)));
            Assert.That(pool.Generation, Is.LessThan(3));
        }

        [Test]
        public void UnlimitedReservePreservesReloadDelayAtZeroStock()
        {
            var gun = _route.Weapon;
            gun.DebugSetAmmo(WeaponId.Directive, 0);
            for (int i = 0; i < 3; i++)
            {
                var empty = gun.Capture();
                empty.Primary.Magazine = 0;
                gun.Restore(empty);
                StepFrames(1);
                Assert.That(gun.IsReloading, Is.True);
                Assert.That(gun.Magazine, Is.Zero);
                StepFrames(Mathf.CeilToInt(gun.ReloadSeconds / (float)Step) + 2);
                Assert.That(gun.Magazine, Is.EqualTo(gun.MagazineCapacity));
                Assert.That(gun.Reserve, Is.Zero);
            }
        }

        [Test]
        public void AdsPierceWorksWithGlobalEnergyEfficiencyAndKeepsNormalAdsRecoil()
        {
            Grant(UpgradeId.AdsPierce);
            Grant(UpgradeId.AdsPierce);
            Grant(UpgradeId.EnergyEfficiency);
            var gun = _route.Weapon;
            var aim = new TemporalInput(default, default, false, false, false, default, aimHeld: true);
            StepFrames(124, aim);
            Assert.That(gun.AimBlend, Is.EqualTo(1f).Within(.001f));
            var slow = Selection(TemporalMode.BulletTime);
            StepFrames(1, new TemporalInput(default, default, false, false, true, slow, aimHeld: true));
            Assert.That(_director.Mode, Is.EqualTo(TemporalMode.BulletTime));
            Assert.That(_director.Energy.Cost(TemporalMode.BulletTime), Is.EqualTo(25.6f).Within(.001f));
            Assert.That(_director.EnergyCost, Is.EqualTo(_director.Energy.Cost(TemporalMode.BulletTime)));
            Assert.That(_director.PlayerProjectiles.TryReadProjectile(0, out var penetration, out _, out _, out _), Is.True);
            Assert.That(penetration, Is.EqualTo(2));
            var expected = gun.ActiveDefinition.GameplayRecoil.Impulse(0).y * gun.ActiveDefinition.Aim.Recoil;
            Assert.That(_player.CameraRig.PendingRecoil.y, Is.EqualTo(expected).Within(0.001f));
        }

        [Test]
        public void KnifeKillRewardsPayOnceAndArmTheNewPrimer()
        {
            Grant(UpgradeId.KnifeSiphon);
            Grant(UpgradeId.KnifePrimer);
            Grant(UpgradeId.KnifeWave);
            var room = _route.Current;
            _player.PlaceAt(room.CombatZone.bounds.center + Vector3.up * (0.89f - room.CombatZone.bounds.center.y), Quaternion.identity);
            Physics.SyncTransforms();
            _director.Advance(0d, default);
            room.DebugReleaseAll();
            _player.PlaceAt(_route.ActiveRoom.Entry.position, Quaternion.identity);
            SecurityEnemy enemy = null;
            foreach (var candidate in room.Enemies)
            {
                if (candidate.Kind == SecurityEnemyKind.Guard)
                {
                    enemy = candidate;
                    break;
                }
            }

            Assert.That(enemy, Is.Not.Null);
            var mark = _player.transform.position + Vector3.forward * 1.62f;
            enemy.transform.position = mark;
            // This fixture is about melee rewards, not the random front-line defenses.
            // Keep the original raw-HP threshold even if this guard rolled body plating.
            enemy.Health.Restore(Mathf.RoundToInt(41f * FieldOrders.DamageScale(enemy.Order, weakPoint: false)));
            BreakRolledShield();
            Physics.SyncTransforms();
            _director.Energy.Spend(_director.Energy.Current - 20f);
            _player.Combat.Health.Restore(50);
            var gun = _route.Weapon;
            var empty = gun.Capture();
            empty.Primary.Magazine = 0;
            gun.Restore(empty);
            gun.DebugSetAmmo(WeaponId.Directive, 0);
            StepFrames(1, new TemporalInput(default, default, false, false, false, default, meleePressed: true));
            StepFrames(12);
            Assert.That(enemy.Health.Alive, Is.False);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(58));
            // No retired Blood Battery or first-kill bonus: only the authored once-per-kill credit.
            var expectedEnergy = 20f + (_route.Generated ? _route.KillEnergy(enemy.Kind) : 20f);
            Assert.That(_director.Energy.Current, Is.EqualTo(expectedEnergy).Within(0.001f));
            Assert.That(_route.ActiveRoom.transform.Cast<Transform>().Any(t => t.name.StartsWith("Emergency Supply")), Is.False);
            Assert.That(_route.Progression.PlayerEffects.State.KnifePrimerProc, Is.Positive);
            Assert.That(_route.Progression.PlayerEffects.ModifyShotDamage(40f), Is.EqualTo(44f).Within(.001f));
            Assert.That(_director.PlayerProjectiles.Generation, Is.EqualTo(1));

            enemy.ResetState();
            BreakRolledShield(); // Reset respawns the guard with its original roll.
            Assert.That(_director.DamageTarget(enemy, enemy.Body, 1000f, out _, true).Killed, Is.True);
            Assert.That(_player.Combat.Health.Current, Is.EqualTo(58));
            Assert.That(_director.Energy.Current, Is.EqualTo(expectedEnergy).Within(0.001f));

            void BreakRolledShield()
            {
                var shield = enemy.EscalationShield;
                if (shield <= 0f)
                {
                    return;
                }

                var hp = enemy.Health.PreciseCurrent;
                var hit = _director.DamageTarget(enemy, enemy.Body, shield, out _);
                Assert.That(hit.Absorbed && !hit.Killed, Is.True);
                Assert.That(enemy.EscalationShield, Is.Zero);
                Assert.That(enemy.Health.PreciseCurrent, Is.EqualTo(hp));
            }
        }

        [UnityTest]
        public IEnumerator CalibratedAdsPreservesPhysicalSightsAndRestoresHipReticle()
        {
            var gun = _route.Weapon;
            var hud = _player.GetComponentInChildren<PlaygroundHud>();
            var hip = hud.transform.Find("Weapon aim");
            Assert.That(hip, Is.Not.Null, "The playable hip HUD must contain the live weapon reticle.");
            var header = hud.transform.Find("Sector Encounter");
            var scope = hud.GetComponentInChildren<DeadlineScope>();
            var scopeImage = scope.GetComponent<UnityEngine.UI.RawImage>();
            var presentation = _player.GetComponentInChildren<WeaponPresentation>();
            var view = presentation.GetComponentInParent<Camera>();
            var types = new[] { WeaponId.Directive, WeaponId.Compliance, WeaponId.Termination, WeaponId.Deadline };
            foreach (var id in types)
            {
                // Zero requested modifiers in DebugLootWeapon means roll random loot, not iron sights.
                Assert.That(_route.DebugLootWeapon(id, WeaponRarity.Common, 0, 52, true), Is.True);
                gun.DebugEquipInstance(new WeaponInstance(4100 + (int)id, gun.ActiveDefinition, WeaponRarity.Common));
                _player.PlaceAt(_route.ActiveRoom.Entry.position + Vector3.up, Quaternion.AngleAxis(90f, Vector3.forward));
                gun.AdvanceAim(1f, true, false);
                yield return null;
                yield return null;

                Assert.That(hip.GetComponent<UnityEngine.UI.Graphic>().enabled, Is.False);
                // This fixture deliberately asks for a common gun with no optical modification.
                Assert.That(scopeImage.enabled, Is.False);
                Assert.That(header.gameObject.activeSelf, Is.True);
                Assert.That(gun.ActiveDefinition.Aim.HasSight, Is.True);
                presentation.SightPoints(gun.ActiveDefinition.Aim, out var rear, out var front);
                AssertCenteredOn(view, rear);
                AssertCenteredOn(view, front);
                var actualCamera = _player.GetComponentInChildren<Camera>();
                var expectedFov = id == WeaponId.Deadline ? 55f : gun.ActiveDefinition.Aim.FieldOfView(gun.ActiveType);
                Assert.That(actualCamera.fieldOfView, Is.EqualTo(expectedFov).Within(0.08f));
            }

            gun.DebugEquipInstance(new WeaponInstance(4199, gun.ActiveDefinition, WeaponRarity.Common, false, true));
            gun.AdvanceAim(1f, true, false);
            yield return null;
            yield return null;
            Assert.That(scopeImage.enabled, Is.True, "Native DEADLINE scope must still render.");
            Assert.That(hip.GetComponent<UnityEngine.UI.Graphic>().enabled, Is.False);

            gun.AdvanceAim(1f, false, true);
            yield return null;
            yield return null;
            Assert.That(scopeImage.enabled, Is.False);
            Assert.That(hip.GetComponent<UnityEngine.UI.Graphic>().enabled, Is.True, "Hip fire restores the live reticle.");
            Assert.That(header.gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator DirectiveShotCyclesTheCarriageAndFlashesAtTheEmitter()
        {
            const float fullTravel = 0.035f * 1.38f;
            var gun = _route.Weapon;
            var presentation = _player.GetComponentInChildren<WeaponPresentation>();
            var model = presentation.GetComponentInChildren<WeaponViewmodel>();
            var view = presentation.GetComponentInParent<Camera>();
            var flash = presentation.GetComponentsInChildren<Transform>().Single(part => part.name == "Player Muzzle Flash VFX");
            var flare = flash.Find("Flash Core").GetComponent<Renderer>();
            var sights = model.Slide.GetComponentsInChildren<Transform>();
            var frontSight = sights.Single(part => part.name == "ADS Front");
            var rearSight = sights.Single(part => part.name == "ADS Rear");
            var slideRest = model.Slide.localPosition;
            var cellRest = model.Module.localPosition;
            var shots = presentation.ConfirmedShots;
            var ammo = gun.Magazine;

            StepFrames(Mathf.CeilToInt(0.25f / (float)Step), new TemporalInput(default, default, false, false, false, default, aimHeld: true));
            yield return null;
            Assert.That(gun.AimBlend, Is.EqualTo(1f));

            StepFrames(1, new TemporalInput(default, default, false, false, true, default, aimHeld: true));
            yield return null;

            Assert.That(presentation.ConfirmedShots, Is.EqualTo(shots + 1));
            Assert.That(gun.Magazine, Is.EqualTo(ammo - 1));
            Assert.That(_director.PlayerProjectiles.ActiveCount, Is.Positive);
            Assert.That(flare.enabled, Is.True);
            Assert.That(Vector3.Distance(flash.position, model.Flash.position), Is.LessThan(0.001f));

            var travel = Vector3.Dot(model.SlideOffset, -model.transform.forward);
            var deadline = Time.unscaledTime + 0.16f;
            while (travel < fullTravel - 0.0001f && Time.unscaledTime < deadline)
            {
                yield return null;
                travel = Vector3.Dot(model.SlideOffset, -model.transform.forward);
            }
            Assert.That(travel, Is.EqualTo(fullTravel).Within(0.0001f));
            presentation.SightPoints(gun.ActiveDefinition.Aim, out var rear, out var front);
            Assert.That(Vector3.Distance(front, frontSight.position), Is.LessThan(0.0001f));
            Assert.That(Vector3.Distance(rear, rearSight.position), Is.LessThan(0.0001f));
            Assert.That(Vector3.Angle((front - rear).normalized, view.transform.forward), Is.GreaterThan(0.03f));

            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(Vector3.Distance(model.Slide.localPosition, slideRest), Is.LessThan(0.0001f));

            _player.CameraRig.ReducedMotion = false;
            StepFrames(Mathf.CeilToInt(0.25f / (float)Step));
            StepFrames(1, new TemporalInput(default, default, false, false, false, default, reloadPressed: true));
            var reloadTime = gun.ReloadSeconds;
            StepFrames(Mathf.CeilToInt(reloadTime * 0.5f / (float)Step));
            var cell = model.Module.GetComponentsInChildren<MeshRenderer>();
            var pistol = model.GetComponentsInChildren<MeshRenderer>()
                .Where(renderer => !renderer.transform.IsChildOf(model.Module)).ToArray();
            try
            {
                foreach (var aspect in new[] { 16f / 9f, 4f / 3f })
                {
                    view.aspect = aspect;
                    yield return null;
                    Assert.That(gun.IsReloading, Is.True);
                    AssertPistolInFrame(view, pistol);
                    Assert.That(cell.Max(renderer => ProjectBounds(view, renderer).max.y), Is.LessThan(0f));
                }

                StepFrames(Mathf.CeilToInt(reloadTime * 0.34f / (float)Step));
                yield return null;
                AssertPistolInFrame(view, pistol);
                Assert.That(cell.Max(renderer => ProjectBounds(view, renderer).max.y), Is.GreaterThan(0f));
            }
            finally
            {
                view.ResetAspect();
            }

            StepFrames(Mathf.CeilToInt(reloadTime / (float)Step) + 2);
            yield return null;
            Assert.That(gun.Magazine, Is.EqualTo(gun.MagazineCapacity));
            Assert.That(Vector3.Distance(model.Module.localPosition, cellRest), Is.LessThan(0.0001f));
        }

        private static void AssertPistolInFrame(Camera view, MeshRenderer[] pistol)
        {
            foreach (var renderer in pistol)
            {
                var frame = ProjectBounds(view, renderer);
                Assert.That(frame.min.x, Is.GreaterThan(0f), renderer.name);
                Assert.That(frame.min.y, Is.GreaterThan(0f), renderer.name);
                Assert.That(frame.max.x, Is.LessThan(1f), renderer.name);
                Assert.That(frame.max.y, Is.LessThan(1f), renderer.name);
            }
        }

        private static Bounds ProjectBounds(Camera camera, Renderer renderer)
        {
            var local = renderer.localBounds;
            var result = new Bounds(camera.WorldToViewportPoint(renderer.transform.TransformPoint(local.min)), Vector3.zero);
            for (var corner = 1; corner < 8; corner++)
            {
                var point = new Vector3((corner & 1) == 0 ? local.min.x : local.max.x,
                    (corner & 2) == 0 ? local.min.y : local.max.y, (corner & 4) == 0 ? local.min.z : local.max.z);
                result.Encapsulate(camera.WorldToViewportPoint(renderer.transform.TransformPoint(point)));
            }

            return result;
        }

        private void AssertCenteredOn(Camera camera, Vector3 position)
        {
            var viewport = camera.WorldToViewportPoint(position);
            Assert.That(viewport.z, Is.GreaterThan(camera.nearClipPlane));
            Assert.That(Vector2.Distance(new Vector2(viewport.x, viewport.y), Vector2.one * 0.5f), Is.LessThan(0.012f));
        }

        [UnityTest]
        public IEnumerator RenderedCameraAndAimRayShareTheirCenterUnderGravity()
        {
            var camera = _player.GetComponentInChildren<Camera>();
            foreach (var roll in new[] { 0f, 90f, 180f })
            {
                _player.PlaceAt(_route.ActiveRoom.Entry.position + Vector3.up * 2f, Quaternion.AngleAxis(roll, Vector3.forward));
                StepFrames(25, new TemporalInput(default, default, false, false, false, default, aimHeld: true));
                yield return null;
                yield return null;
                var aim = _player.AimRay;
                var center = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                Assert.That(Vector3.Angle(aim.direction, center.direction), Is.LessThan(0.02f));
                Assert.That(Vector3.Cross(center.origin - aim.origin, aim.direction).magnitude, Is.LessThan(0.015f));
            }
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        [TestCase(144)]
        public void ATriggerProducesExactlyThreeRoundsAtEveryRenderRate(int fps)
        {
            var mask = (1 << (int)WeaponModifier.BurstModule) | (1 << (int)WeaponModifier.GyroscopicStabilizer);
            Assert.That(_route.DebugLootWeapon(WeaponId.Directive, WeaponRarity.Rare, mask, 81, true), Is.True);
            var gun = _route.Weapon;
            var initial = gun.Magazine;
            var shots = 0;
            gun.ShotFired += () => shots++;
            _director.Advance(1d / fps, new TemporalInput(default, default, false, false, true, default, aimHeld: true));
            for (var frame = 1; frame < fps / 2; frame++)
            {
                _director.Advance(1d / fps, new TemporalInput(default, default, false, false, false, default, aimHeld: true));
            }

            Assert.That(shots, Is.EqualTo(3));
            Assert.That(gun.Magazine, Is.EqualTo(initial - 3));
            Assert.That(gun.Capture().Active.BurstLeft, Is.Zero);
            Assert.That(gun.AimBlend, Is.EqualTo(1f));
            Assert.That(_player.CameraRig.Pitch, Is.LessThan(-1f));
        }

        [Test]
        public void OrdinaryRecallAndServiceExitDoNotArmRetiredTimeSever()
        {
            var def = System.Array.Find(_route.Progression.DebugDefinitions, item => item.Id == UpgradeId.TimeSever);
            Assert.That(def, Is.Null);
            Assert.That(_route.Progression.DebugGrant(def), Is.False);
            var effects = _route.Progression.PlayerEffects;
            StepFrames(80);
            var recall = new TemporalInput(default, default, false, false, false, Selection(TemporalMode.Recall));
            StepFrames(25, recall);
            StepFrames(1);
            Assert.That(effects.State.TimeSever, Is.Zero);
            Assert.That(effects.Charged, Is.False);

            StepFrames(80);
            _director.Energy.Recharge();
            StepFrames(25, recall);
            _director.SealHistory();
            Assert.That(effects.State.TimeSever, Is.Zero);
            Assert.That(_route.Progression.Echo.Remaining, Is.Zero);
        }

        [Test]
        public void KnifeRespectsWallsAndOnlyBypassesAShieldFromBehind()
        {
            SecurityEnemy prefab = null;
            foreach (var room in _route.DebugLibrary)
            {
                foreach (var marker in room.Prefab.Markers)
                {
                    if (marker.Enemy.Kind == SecurityEnemyKind.Enforcer)
                    {
                        prefab = marker.Enemy;
                        break;
                    }
                }
            }

            Assert.That(prefab, Is.Not.Null);
            var targetPosition = _player.transform.position + Vector3.forward * 1.63f;
            var cover = new GameObject("Knife Occlusion");
            var enemy = Object.Instantiate(prefab, targetPosition, Quaternion.identity);
            try
            {
                enemy.BindEncounter(_director, _route.EnemyProjectiles, 9902, System.Array.Empty<Transform>(), Vector3.one);
                enemy.Initialize(8);
                cover.transform.position = _player.AimRay.GetPoint(0.9f);
                var wall = cover.AddComponent<BoxCollider>();
                wall.size = new Vector3(2.2f, 2.3f, 0.05f);
                Physics.SyncTransforms();
                var hitPoints = enemy.Health.Current;

                SwingAndRecover();
                Assert.That(enemy.Health.Current, Is.EqualTo(hitPoints));

                wall.enabled = false;
                enemy.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                Physics.SyncTransforms();
                var blocks = 0;
                _director.ProjectileHit += hit => blocks += hit.Melee && hit.Shielded ? 1 : 0;
                SwingAndRecover();
                Assert.That(enemy.Health.Current, Is.EqualTo(hitPoints));
                Assert.That(blocks, Is.GreaterThan(0));

                var rearHits = 0;
                var rearDamage = 0f;
                var hitWeakPoint = false;
                _director.DamageConfirmed += (target, _, damage, weak, _) =>
                {
                    if (!ReferenceEquals(target, enemy)) return;
                    rearHits++;
                    rearDamage += damage.PreciseAmount;
                    hitWeakPoint |= weak;
                };
                enemy.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();
                SwingAndRecover();
                Assert.That(rearHits, Is.EqualTo(1));
                Assert.That(hitWeakPoint, Is.True, "The rear power cell is exposed when the shield faces away.");
                Assert.That(rearDamage, Is.EqualTo(90f)); // 45 knife damage Г— 2 rear weak-point multiplier.
                Assert.That(enemy.Health.Current, Is.EqualTo(hitPoints - 90));
            }
            finally
            {
                Object.DestroyImmediate(enemy.gameObject);
                Object.DestroyImmediate(cover);
            }
        }

        private void SwingAndRecover()
        {
            StepFrames(1, new TemporalInput(default, default, false, false, false, default, meleePressed: true));
            StepFrames(69);
        }

        [Test]
        public void OriginOverlapBlocksWithoutDeflectingTheBolt()
        {
            var cover = new GameObject("Initial Overlap");
            try
            {
                var aim = _player.AimRay;
                cover.transform.position = aim.origin + aim.direction * 0.025f;
                cover.AddComponent<BoxCollider>().size = Vector3.one * 0.07f;
                var pool = _director.PlayerProjectiles;
                var impacts = 0;
                _director.ProjectileHit += hit => impacts += hit.FromPlayer ? 1 : 0;
                Assert.That(pool.TryLaunchPlayer(aim, _player.AimUp, Vector3.zero, 40f, 1f, 40f, 0.045f, 10, Physics.DefaultRaycastLayers), Is.True);
                Assert.That(pool.TryReadFlight(0, out var shot, out _, out _), Is.True);
                Assert.That(Vector3.Distance(aim.origin, shot.origin), Is.LessThan(0.001f));
                Assert.That(Vector3.Angle(aim.direction, shot.direction), Is.LessThan(0.01f));
                StepFrames(1);
                Assert.That(impacts, Is.EqualTo(1));
                Assert.That(pool.ActiveCount, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(cover);
            }
        }

        [Test]
        public void ActiveArenaKeepsHotLoopAllocationsBounded()
        {
            var bounds = _route.Current.CombatZone.bounds;
            _player.PlaceAt(new Vector3(bounds.center.x, 0.89f, bounds.min.z + 0.65f), Quaternion.identity);
            Physics.SyncTransforms();
            _director.Advance(0d, default);
            _player.PlaceAt(_route.ActiveRoom.Entry.position, Quaternion.identity);
            StepFrames(30);
            var start = _director.WorldTimeline.Cursor;
            var timer = new System.Diagnostics.Stopwatch();
            var before = System.GC.GetAllocatedBytesForCurrentThread();
            timer.Start();
            StepFrames(480);
            timer.Stop();
            var allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(_director.WorldTimeline.Cursor - start, Is.EqualTo(480));
            Assert.That(allocated, Is.LessThan(100000));
            Debug.Log($"OVERTIME stage 05A.2 profile: 480 fixed world ticks, {timer.Elapsed.TotalMilliseconds:0.0} ms, {allocated} managed bytes, {_director.WorldActorCount} world actors, player bolts {_director.PlayerProjectiles.PoolCapacity}, enemy bolts {_route.EnemyProjectiles.PoolCapacity}.");
        }

        private void Grant(UpgradeId id)
        {
            var definition = System.Array.Find(_route.Progression.DebugDefinitions, definition => definition.Id == id);
            Assert.That(_route.Progression.DebugGrant(definition), Is.True, definition.Title);
        }

        private IEnumerator TraverseSector(int preferred)
        {
            var playerPool = _director.PlayerProjectiles;
            var instance = _route.Weapon.Instance(0);
            for (var roomIndex = 0; roomIndex < _route.RoomCount - 1; roomIndex++)
            {
                var outgoing = _route.ActiveRoom;
                var oldBounds = outgoing.Encounter.CombatZone.bounds;
                ClearFight();
                Assert.That(_director.RewardSelection, Is.False);
                var passage = _route.Passage;
                var branch = Mathf.Min(preferred, _route.RouteOptions.Count - 1);
                var chosen = _route.RouteOptions[branch];
                var exit = outgoing.Exit;
                _player.PlaceAt(exit.position - exit.forward * 1.15f, exit.rotation);
                Physics.SyncTransforms();

                var turn = passage.TurnPoint(branch);
                var door = passage.CrossingPoint(branch);
                var end = passage.DestinationSocket(branch);
                Assert.That(Object.FindObjectsByType<RoomRuntime>(FindObjectsSortMode.None), Has.Length.EqualTo(1));
                var throat = new Vector3(exit.position.x, exit.position.y, door.z);
                yield return WalkTo(throat, stopAtDraft: true);
                Assert.That(passage.Selected, Is.EqualTo(-1));
                Assert.That(_director.RewardSelection, Is.True);
                Assert.That(_route.ConfirmUpgrade(0), Is.True);
                yield return WalkTo(throat);
                var residentBefore = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                yield return WalkTo(door);
                yield return WalkTo(turn);
                var residentDuring = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                Assert.That(passage.Selected, Is.EqualTo(branch));
                Assert.That(Object.FindObjectsByType<RoomRuntime>(FindObjectsSortMode.None), Has.Length.EqualTo(2));
                Assert.That(passage.Select(1 - branch, true), Is.False);
                Assert.That(_director.WorldActors.Count, Is.EqualTo(1));
                var health = _player.Combat.Health.Current;
                var energy = _director.Energy.Current;
                var revision = _route.Progression.Build.Revision;

                yield return WalkTo(end.position + end.rotation * (Vector3.forward * 4.4f + Vector3.up * 0.89f));
                Assert.That(_route.CurrentNode, Is.SameAs(chosen));
                Assert.That(_route.RoomIndex, Is.EqualTo(roomIndex + 1));
                Assert.That(_route.ActiveRoom.Encounter.CombatZone.bounds.Intersects(oldBounds), Is.False);
                Assert.That(_route.Current.State, Is.EqualTo(EncounterState.Active));
                Assert.That(_player.Combat.Health.Current, Is.EqualTo(health));
                Assert.That(_director.Energy.Current, Is.EqualTo(energy));
                Assert.That(_route.Progression.Build.Revision, Is.EqualTo(revision));
                Assert.That(_route.Weapon.Instance(0), Is.SameAs(instance));
                Assert.That(_director.PlayerProjectiles, Is.SameAs(playerPool));
                Assert.That(_route.InPassage || _route.Transferring, Is.False);

                StepFrames(200, new TemporalInput(default, default, false, false, false, Selection(TemporalMode.Reset)));
                Assert.That(_player.transform.position.z, Is.GreaterThan(end.position.z));
                yield return null;
                Assert.That(outgoing == null, Is.True);
                if (roomIndex == 0)
                {
                    var residentAfter = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                    TestContext.Out.WriteLine($"Stage 05A.2 branch {branch}: Unity allocated memory before staging {residentBefore}, with two rooms {residentDuring}, after release {residentAfter} bytes.");
                }
            }

            ClearFight();
            Assert.That(_route.Finished, Is.True);
            Assert.That(_route.Passage, Is.Null);
        }

        private IEnumerator WalkTo(Vector3 point, bool stopAtDraft = false)
        {
            var planar = Vector3.ProjectOnPlane(point - _player.transform.position, Vector3.up);
            for (var tick = 0; tick < 360 && planar.magnitude > 0.16f; tick++)
            {
                if ((tick & 7) == 0) yield return null; // Let the actual terminal door hinges update.
                var before = _player.transform.position;
                var heading = _player.CameraRig.Heading.normalized;
                var right = Vector3.Cross(Vector3.up, heading);
                var direction = Vector3.ClampMagnitude(planar * 3f, 1f);
                var move = new Vector2(Vector3.Dot(right, direction), Vector3.Dot(heading, direction));
                _director.Advance(Step, new TemporalInput(move, default, false, false, false, default));
                if (stopAtDraft && _director.RewardSelection) yield break;
                Assert.That(Vector3.Distance(before, _player.transform.position), Is.LessThan(0.18f), "Movement must stay continuous.");
                planar = Vector3.ProjectOnPlane(point - _player.transform.position, Vector3.up);
            }

            Assert.That(planar.magnitude, Is.LessThanOrEqualTo(0.16f), $"Could not reach {point} from {_player.transform.position}.");
        }

        private void ClearFight()
        {
            _director.Advance(0d, default);
            var room = _route.Current;
            if (room.State == EncounterState.Waiting)
            {
                var bounds = room.CombatZone.bounds;
                _player.PlaceAt(new Vector3(bounds.center.x, 0.89f, bounds.min.z + 0.55f), Quaternion.identity);
                Physics.SyncTransforms();
                _director.Advance(0d, default);
            }

            Assert.That(room.State, Is.EqualTo(EncounterState.Active));
            room.DebugReleaseAll();
            _player.PlaceAt(_route.ActiveRoom.Entry.position, _route.ActiveRoom.Entry.rotation);
            Physics.SyncTransforms();
            EnemyCombatFixture.DefeatReadyEnemies(_director, room);
            _director.Advance(0d, default);
        }

        private Transform ChildNamed(string name, bool exact = false)
        {
            var room = _route.ActiveRoom.transform;
            for (var index = room.childCount - 1; index >= 0; index--)
            {
                var child = room.GetChild(index);
                if (child.gameObject.activeSelf && (exact ? child.name == name : child.name.StartsWith(name, System.StringComparison.Ordinal)))
                {
                    return child;
                }
            }

            Assert.Fail($"Could not find {name} in {room.name}.");
            return null;
        }

        private void LookAt(Vector3 point)
        {
            var rig = _player.CameraRig;
            var direction = (point - _player.AimRay.origin).normalized;
            var yaw = Vector3.SignedAngle(rig.Heading, Vector3.ProjectOnPlane(direction, Vector3.up), Vector3.up);
            var pitch = Mathf.Asin(direction.y) * Mathf.Rad2Deg + rig.Pitch;
            rig.Look(new Vector2(yaw, pitch) / 0.105f);
        }

        private void Interact()
        {
            _director.Advance(Step, new TemporalInput(default, default, false, false, false, default, interactPressed: true));
        }

        private void StepFrames(int count, in TemporalInput input = default)
        {
            for (var frame = 0; frame < count; frame++)
            {
                _director.Advance(Step, input);
            }
        }

        private TemporalSelection Selection(TemporalMode mode)
        {
            var selection = new TemporalSelection();
            selection.Press(mode);
            return selection;
        }
    }
}
