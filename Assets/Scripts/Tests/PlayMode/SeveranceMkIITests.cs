#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class SeveranceMkIITests
    {
        private const double Step = TemporalTimeline.TickDuration;
        private static readonly Ray s_testAim = new(new Vector3(162f, 90f, -104f), Vector3.forward);

        [Test]
        public void ImportedIndependentWeaponEntersLateRequisitionsWithoutReplacingOlderSerials()
        {
            var definitions = ArcArmory.AppendTo();
            var chrono = definitions.Single(d => d.Id == WeaponId.SeveranceMkII);
            var disk = definitions.Single(d => d.Id == WeaponId.Severance);
            Assert.That(chrono.Icon, Is.Not.Null);
            Assert.That(chrono, Is.Not.SameAs(disk));
            Assert.That((int)disk.Id, Is.EqualTo(9));
            Assert.That((int)WeaponId.Directive, Is.EqualTo(3));
            // Single-target stopping power sits between the disk and the charged precision weapon.
            var rail = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/ARC-03 Deadline.asset");
            Assert.That(rail, Is.Not.Null);
            Assert.That(chrono.Tuning.Damage, Is.GreaterThan(disk.Tuning.Damage));
            Assert.That(chrono.Tuning.Damage, Is.LessThan(rail.Tuning.Damage));
            Assert.That(chrono.Tuning.Reload, Is.LessThan(disk.Tuning.Reload));
            Assert.That(chrono.Tuning.Interval, Is.GreaterThan(disk.Tuning.Interval));
            Assert.That(chrono.Tuning.Targets, Is.EqualTo(1));
            Assert.That(chrono.Tuning.Magazine, Is.EqualTo(6));
            Assert.That(chrono.GameplayRecoil.Impulse(0).y, Is.InRange(6f, 7.3f));
            Assert.That(-chrono.VisualRecoil.PositionImpulse.z, Is.GreaterThan(9f));
            Assert.That(-chrono.VisualRecoil.RotationImpulse.x, Is.GreaterThan(660f));
            Assert.That(ArcProfile.Read(chrono.Id).Kind, Is.EqualTo(ArcKind.Chrono));
            Assert.That(ArcProfile.Read(disk.Id).Kind, Is.EqualTo(ArcKind.Disk));

            var roll = new WeaponLootRoll();
            foreach (var affix in new[] { WeaponModifier.ArcRounds, WeaponModifier.EchoRounds, WeaponModifier.StasisRounds,
                         WeaponModifier.BurstModule, WeaponModifier.Splitter, WeaponModifier.RicochetChamber })
                Assert.That(roll.Compatible(chrono, affix), Is.False, affix.ToString());
            var pool = new[] { chrono };
            var early = new RouteNode(1, 0, null, 0, default);
            var late = new RouteNode(8, 8, null, 1, RoomReward.PriorityProtocol);
            Assert.That(Enumerable.Range(1, 30).All(seed => roll.Roll(seed, early, pool).Length == 0), Is.True);
            Assert.That(Enumerable.Range(1, 40).Count(seed => roll.Roll(seed, late, pool).Any(item => item.Definition == chrono)), Is.GreaterThan(10));
        }

        [Test]
        public void CalibratesImportedMuzzleAndSightInTwoRotatedHostsWithoutNegativeScale()
        {
            var prefab = Resources.Load<GameObject>(SeveranceMkIIArt.Resource);
            Assert.That(prefab, Is.Not.Null);
            foreach (var rotation in new[] { Quaternion.identity, Quaternion.Euler(38f, 81f, 23f) })
            {
                var host = new GameObject("Imported basis fixture");
                try
                {
                    host.transform.SetPositionAndRotation(new Vector3(9f, -23f, 52f), rotation);
                    var art = SeveranceMkIIArt.BuildView(host.transform);
                    Assert.That(art, Is.Not.Null);
                    var view = art.View;
                    var grip = SeveranceMkIIArt.Find(view.transform, "Grip_R");
                    var muzzle = view.Flash;
                    var aim = view.AimSocket;
                    var front = view.FrontSight;
                    var optic = view.OpticSocket;
                    var boreTail = SeveranceMkIIArt.Find(view.transform, "Muzzle_AxisRear");
                    var glyph = SeveranceMkIIArt.Find(view.transform, "Glyph_Socket");
                    Assert.That(front?.name, Is.EqualTo("Front_Sight"));
                    Assert.That(optic?.name, Is.EqualTo("Optic_Mount"));
                    Assert.That(boreTail, Is.Not.Null);
                    Assert.That(front, Is.Not.SameAs(optic));
                    Assert.That(Vector3.Dot((muzzle.position - boreTail.position).normalized, muzzle.forward), Is.GreaterThan(.9999f));
                    Assert.That(Vector3.Dot((front.position - aim.position).normalized, aim.forward), Is.GreaterThan(.9999f));
                    var bodyFront = host.transform.InverseTransformPoint(muzzle.position);
                    var bodyGrip = host.transform.InverseTransformPoint(grip.position);
                    var top = host.transform.InverseTransformPoint(aim.position);
                    Assert.That(bodyFront.z - bodyGrip.z, Is.InRange(.41f, .75f));
                    Assert.That(Mathf.Abs(bodyFront.x - bodyGrip.x), Is.LessThan(.012f));
                    Assert.That(top.y, Is.GreaterThan(bodyFront.y));
                    var frontLocal = host.transform.InverseTransformPoint(front.position);
                    Assert.That(frontLocal.z - top.z, Is.InRange(.43f, .53f));
                    Assert.That(frontLocal.x, Is.EqualTo(top.x).Within(.002f));
                    Assert.That(frontLocal.y, Is.EqualTo(top.y).Within(.002f));
                    Assert.That(view.AimRelief, Is.InRange(.26f, .51f));
                    Assert.That(view.OpticRelief, Is.InRange(.49f, .85f));
                    var eye = aim.position - aim.forward * view.AimRelief;
                    var opticalEye = optic.position - optic.forward * view.OpticRelief;
                    foreach (var renderer in view.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var bounds = renderer.localBounds;
                        for (var corner = 0; corner < 8; corner++)
                        {
                            var signs = new Vector3((corner & 1) == 0 ? -1f : 1f,
                                (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                            var vertex = renderer.transform.TransformPoint(bounds.center + Vector3.Scale(signs, bounds.extents));
                            Assert.That(Vector3.Dot(vertex - eye, aim.forward), Is.GreaterThanOrEqualTo(.224f));
                            Assert.That(Vector3.Dot(vertex - opticalEye, optic.forward), Is.GreaterThanOrEqualTo(.224f));
                            Assert.That(Vector3.Dot(optic.position - vertex, optic.up), Is.GreaterThanOrEqualTo(.026f),
                                "The optional optical line must clear the complete receiver, including the raised iron blade.");
                        }
                    }
                    foreach (var marker in new[] { muzzle, aim, optic, glyph })
                    {
                        Assert.That(Vector3.Dot(marker.forward, host.transform.forward), Is.GreaterThan(.999f));
                        Assert.That(Vector3.Dot(marker.up, host.transform.up), Is.GreaterThan(.999f));
                    }
                    foreach (var renderer in view.GetComponentsInChildren<MeshRenderer>(true))
                        Assert.That(renderer.localToWorldMatrix.determinant, Is.Positive);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(host);
                }
            }
        }

        private static readonly bool[] s_revolverCases = { true, false };

        [UnityTest]
        public IEnumerator RealTriggerAndReloadHonorArsenalTiming([ValueSource(nameof(s_revolverCases))] bool revolver)
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B");
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            director.ControlledPlayer.enabled = false;
            director.ExecutorTestInvulnerable = true;
            var id = revolver ? WeaponId.SeveranceMkII : WeaponId.Compliance;
            Assert.That(route.DebugLootWeapon(id, WeaponRarity.Common, 0, 17051, true), Is.True);
            yield return null;
            yield return null;
            var gun = route.Weapon;
            Assert.That(gun.ActiveDefinition.Id, Is.EqualTo(id));

            void Tick(bool fire = false, bool reload = false) =>
                director.Advance(Step, new TemporalInput(default, default, false, false, fire, default,
                    fireHeld: fire, reloadPressed: reload));

            var magazine = gun.Magazine;
            var generation = director.PlayerProjectiles.Generation;
            Tick(fire: true);
            Assert.That(gun.Magazine, Is.EqualTo(magazine - 1));
            Assert.That(director.PlayerProjectiles.Generation, Is.EqualTo(generation + 1));
            yield return null;

            var fireTicks = 0;
            var cycleTicks = 0;
            while (gun.Magazine == magazine - 1 && fireTicks < 120)
            {
                if (gun.IsCycling) cycleTicks++;
                fireTicks++;
                Tick(fire: true);
                yield return null;
            }

            Assert.That(gun.Magazine, Is.EqualTo(magazine - 2));
            Assert.That(director.PlayerProjectiles.Generation, Is.EqualTo(generation + 2));
            for (var tick = 0; gun.IsCycling && tick < 90; tick++) Tick();
            Assert.That(gun.IsCycling, Is.False);
            yield return null;

            Tick(reload: true);
            Assert.That(gun.IsReloading, Is.True);
            var reloadTicks = 0;
            while (gun.IsReloading && reloadTicks < 360)
            {
                reloadTicks++;
                Tick();
            }

            Assert.That(gun.IsReloading, Is.False);
            Assert.That(gun.Magazine, Is.EqualTo(magazine));
            Assert.That((fireTicks, cycleTicks, reloadTicks), Is.EqualTo(revolver ? (50, 35, 146) : (12, 0, 180)),
                "Expected (ticks between shots, mechanical cycle ticks, reload ticks).");
        }

        [UnityTest]
        public IEnumerator HeldNativeScopeSurvivesCycleWithoutBypassingLockReloadOrSwitch()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B");
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = director.ControlledPlayer;
            player.enabled = false;
            var gun = route.Weapon;
            var definition = ArcArmory.AppendTo().Single(d => d.Id == WeaponId.SeveranceMkII);
            // An explicitly fitted scope, not the stock Mk II iron sight,
            // gives this fixture the fullscreen aperture every run.
            var scoped = new WeaponInstance(-164310, definition, WeaponRarity.Uncommon,
                new WeaponAffix(WeaponModifier.ScopeSight, 1f));
            Assert.That(gun.TryCollectWeapon(scoped, out _), Is.True);
            gun.DebugActivate(1);
            Assert.That(gun.Instance(gun.ActiveSlot).Optic, Is.EqualTo(WeaponOptic.Scope));
            Assert.That(gun.AimProfile.Fullscreen, Is.True);
            var scope = player.GetComponentInChildren<DeadlineScope>().GetComponent<UnityEngine.UI.RawImage>();
            var camera = player.GetComponentInChildren<Camera>();

            void Tick(bool aim = true, bool fire = false, bool reload = false, WeaponSlotInput slot = default) =>
                director.Advance(Step, new TemporalInput(default, default, false, false, fire, default,
                    fireHeld: fire, reloadPressed: reload, weaponSelection: slot, aimHeld: aim));

            for (var i = 0; i < 80; ++i) Tick();
            yield return null;
            yield return null;
            Assert.That(gun.AimBlend, Is.EqualTo(1f));
            Assert.That(scope.enabled, Is.True);
            var viewFov = camera.fieldOfView;
            var aimBefore = player.AimRay.direction;
            var generation = director.PlayerProjectiles.Generation;
            Tick(fire: true);
            Assert.That(gun.IsCycling, Is.True);
            Assert.That(gun.Aiming, Is.True, "Shot commit must not discard the held aim before the next tick.");
            Assert.That(gun.Magazine, Is.EqualTo(5));
            Assert.That(director.PlayerProjectiles.Generation, Is.EqualTo(generation + 1));
            yield return null;
            yield return null;
            Assert.That(player.WeaponView.IsActionCyclePosePending(WeaponId.SeveranceMkII), Is.True,
                "The displayed weapon has actually entered its visual cycle.");
            for (var i = 0; i < 28; ++i) Tick(fire: i % 4 == 0);
            yield return null;
            yield return null;
            Assert.That(gun.IsCycling, Is.True);
            Assert.That(gun.Aiming && gun.AimBlend >= .99f && scope.enabled, Is.True,
                "This is a held aim under real cycling, not a released input.");
            Assert.That(camera.fieldOfView, Is.EqualTo(viewFov).Within(.08f));
            Assert.That(player.WeaponView.ScopeAimOffset.magnitude, Is.LessThan(.16f),
                "The mid-cycle handling pose cannot throw the held aperture off screen.");
            Assert.That(Vector3.Angle(aimBefore, player.AimRay.direction), Is.GreaterThan(.5f),
                "Keeping magnification does not remove gameplay camera recoil.");
            Assert.That(gun.Magazine, Is.EqualTo(5), "Cycle fire lock still rejects new fire edges.");
            Assert.That(director.PlayerProjectiles.Generation, Is.EqualTo(generation + 1));

            for (var i = 0; i < 95 && gun.IsCycling; ++i) Tick();
            Assert.That(gun.IsCycling, Is.False);
            Assert.That(player.WeaponView.IsActionCyclePosePending(WeaponId.SeveranceMkII), Is.True,
                "The view hasn't caught up yet even though the simulation cycle ended.");
            Tick();
            Assert.That(gun.Aiming && gun.AimBlend >= .99f, Is.True,
                "The presentation tail cannot drop the already engaged scope.");
            yield return null;
            yield return null;

            for (var i = 0; i < 58; ++i) Tick();
            Tick(fire: true);
            Assert.That(gun.IsCycling, Is.True);
            Assert.That(gun.Magazine, Is.EqualTo(4));
            Assert.That(director.PlayerProjectiles.Generation, Is.EqualTo(generation + 2));
            Tick(aim: false);
            Assert.That(gun.Aiming, Is.False, "Release exits even during a cycle.");
            for (var i = 0; i < 7; ++i) Tick();
            Assert.That(gun.IsCycling && !gun.Aiming, Is.True, "Cannot enter ADS during the same cycle from hip.");
            for (var i = 0; i < 92; ++i) Tick();
            Assert.That(gun.IsCycling, Is.False);
            // Simulation advanced without presentation frames: entering from hip
            // must still wait for the real action-pose tail, unlike a held scope.
            for (var frame = 0; frame < 8 && !gun.Aiming; ++frame)
            {
                yield return null;
                Tick();
            }
            Assert.That(gun.Aiming, Is.True, "A fresh ADS entry is permitted after the rendered bolt cycle ends.");

            Tick(reload: true);
            for (var i = 0; i < 80; ++i) Tick();
            Assert.That(gun.IsReloading, Is.True);
            Assert.That(gun.Aiming, Is.False);
            Assert.That(gun.AimBlend, Is.EqualTo(0f).Within(.001f));
            Assert.That(gun.Magazine, Is.EqualTo(4));

            Tick(slot: WeaponSlotInput.Primary);
            Tick();
            Assert.That(gun.IsSwitching, Is.True);
            Assert.That(gun.Aiming, Is.False);
            Assert.That(director.PlayerProjectiles.Generation, Is.EqualTo(generation + 2));
        }

        [UnityTest]
        public IEnumerator StockIronLineAndEmittedMuzzleAgreeInTheRealFpsCamera()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B");
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = director.ControlledPlayer;
            player.enabled = false;
            var gun = route.Weapon;
            var definition = ArcArmory.AppendTo().Single(d => d.Id == WeaponId.SeveranceMkII);
            Assert.That(gun.TryCollectWeapon(new WeaponInstance(-164312, definition, WeaponRarity.Common, true), out _), Is.True);
            gun.DebugActivate(1);
            yield return null;
            gun.AdvanceAim(1f, true, false);
            yield return null;
            yield return null;

            var presentation = player.GetComponentInChildren<WeaponPresentation>();
            var view = presentation.GetComponentInChildren<WeaponViewmodel>();
            var camera = presentation.GetComponentInParent<Camera>();
            var world = camera.transform.parent.GetComponentInParent<Camera>();
            Assert.That(world, Is.Not.Null);
            Assert.That(presentation.FieldSight, Is.False, "Stock art uses its real physical front/rear instead of the legacy Standard optic cage.");
            Assert.That(view.FrontSight, Is.Not.Null);
            Assert.That(view.FrontSight.parent.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled), Is.True);
            presentation.SightPoints(definition.Aim, out var rear, out var front);
            Assert.That(rear, Is.EqualTo(view.AimSocket.position));
            Assert.That(front, Is.EqualTo(view.FrontSight.position));
            foreach (var point in new[] { rear, front })
            {
                var inView = camera.WorldToViewportPoint(point);
                Assert.That(inView.z, Is.GreaterThan(camera.nearClipPlane + .15f));
                Assert.That(inView.x, Is.EqualTo(.5f).Within(.07f));
                Assert.That(inView.y, Is.EqualTo(.5f).Within(.07f));
            }

            var gameplayAim = player.AimRay;
            var visualRay = gameplayAim;
            var muzzle = presentation.SampleShot(WeaponId.SeveranceMkII, ref visualRay, player.AimUp);
            Assert.That(muzzle.HasValue, Is.True);
            var expectedMuzzle = world.ViewportToWorldPoint(camera.WorldToViewportPoint(view.Flash.position));
            Assert.That(Vector3.Distance(muzzle.Value, expectedMuzzle), Is.LessThan(.028f));
            var expectedSight = (world.ViewportToWorldPoint(camera.WorldToViewportPoint(front)) -
                world.ViewportToWorldPoint(camera.WorldToViewportPoint(rear))).normalized;
            Assert.That(Vector3.Dot(visualRay.direction, expectedSight), Is.GreaterThan(.9998f));

            var pool = director.PlayerProjectiles;
            gun.Simulate(Step, true, false, true, gameplayAim, player.AimUp, pool, presentation: presentation);
            Assert.That(pool.TryReadFlight(0, out var flight, out _, out _), Is.True);
            Assert.That(Vector3.Dot(flight.direction, visualRay.direction), Is.GreaterThan(.9999f));
            Assert.That(Vector3.Distance(flight.origin, visualRay.origin), Is.LessThan(.022f),
                "The real bolt may begin a short skin-depth ahead of the eye ray, not at the projected visual muzzle.");
        }

        [UnityTest]
        public IEnumerator AllSixRealCellsEmptyOneByOneAndRestartServiceWithoutFreeRounds()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B");
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            director.ControlledPlayer.enabled = false;
            var gun = route.Weapon;
            var pool = director.PlayerProjectiles;
            var definition = ArcArmory.AppendTo().Single(d => d.Id == WeaponId.SeveranceMkII);
            var old = gun.Instance(0);
            Assert.That(gun.TryCollectWeapon(new WeaponInstance(-164313, definition, WeaponRarity.Common), out _), Is.True);
            gun.DebugActivate(1);
            Assert.That(gun.MagazineCapacity, Is.EqualTo(6));
            Assert.That(gun.Magazine, Is.EqualTo(6));
            Assert.That(gun.InfiniteReserve, Is.True, "Campaign still explicitly grants infinite reserve.");
            var confirmed = 0;
            gun.ShotFired += () => confirmed++;
            var initialGeneration = pool.Generation;
            void Sim(bool fire = false, bool hold = false, WeaponSlotInput slot = default)
            {
                gun.Simulate(Step, fire, false, true, s_testAim, Vector3.up, pool, selection: slot, fireHeld: hold);
                pool.SimulateArc((float)Step);
            }

            for (var shot = 1; shot <= 6; shot++)
            {
                Sim(fire: true, hold: true);
                Assert.That(confirmed, Is.EqualTo(shot));
                Assert.That(pool.Generation, Is.EqualTo(initialGeneration + shot));
                Assert.That(gun.Magazine, Is.EqualTo(6 - shot));
                if (shot == 6) break;
                // During cadence/action cycle the edge must not become a delayed free round.
                Sim(fire: true, hold: true);
                for (var tick = 0; tick < 101; ++tick) Sim(hold: true);
                Assert.That(confirmed, Is.EqualTo(shot));
                Assert.That(gun.Magazine, Is.EqualTo(6 - shot));
            }

            Sim(fire: true);
            for (var tick = 0; tick < 123; ++tick) Sim();
            Assert.That(gun.Magazine, Is.Zero);
            Assert.That(gun.IsReloading, Is.True);
            Assert.That(confirmed, Is.EqualTo(6));
            Sim(slot: WeaponSlotInput.Primary);
            for (var tick = 0; tick < 39; ++tick) Sim();
            Assert.That(gun.Instance(0), Is.SameAs(old));
            Assert.That(gun.State(1).Magazine, Is.Zero);
            Assert.That(gun.State(1).ReloadRemaining, Is.Zero, "Stowing cancels the real reload without free cells.");
            Sim(slot: WeaponSlotInput.Secondary);
            for (var tick = 0; tick < 39; ++tick) Sim();
            Assert.That(gun.IsReloading, Is.True);
            var refillTicks = Mathf.CeilToInt((float)(gun.State(1).ReloadRemaining / Step));
            for (var tick = 1; tick < refillTicks; ++tick) Sim();
            Assert.That(gun.Magazine, Is.Zero);
            Sim();
            Assert.That(gun.IsReloading, Is.False);
            Assert.That(gun.Magazine, Is.EqualTo(6));
            Sim(fire: true);
            Assert.That(gun.Magazine, Is.EqualTo(5));
            Assert.That(confirmed, Is.EqualTo(7));
            Assert.That(pool.Generation, Is.EqualTo(initialGeneration + 7));
        }

        [UnityTest]
        public IEnumerator LiveCollectAndFireRetainsDirectiveAndBindsRealMuzzleAndOptionalGlyph()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B");
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var player = director.ControlledPlayer;
            player.enabled = false;
            var loot = Object.FindAnyObjectByType<EncounterLoot>();
            var gun = route.Weapon;
            var pool = director.PlayerProjectiles;
            Assert.That(gun.ActiveDefinition.Id, Is.EqualTo(WeaponId.Directive));
            var original = gun.Instance(0);
            var definition = ArcArmory.AppendTo().Single(d => d.Id == WeaponId.SeveranceMkII);
            // The optional Reflex owns the etched emitter tested below.
            // The stock MK II uses the front indicator and rear aperture from Rev C.
            var chrono = new WeaponInstance(-164309, definition, WeaponRarity.Uncommon, true,
                new WeaponAffix(WeaponModifier.ReflexSight, 1f));

            var pickupIndex = loot.transform.childCount;
            loot.DebugSpawnWeapon(chrono, player.AimRay.GetPoint(1.8f), true);
            var world = loot.transform.GetChild(pickupIndex).Find("World Model");
            Assert.That(world, Is.Not.Null);
            Assert.That(world.GetComponentsInChildren<Collider>(), Is.Empty);
            var worldSocket = SeveranceMkIIArt.Find(world, "Glyph_Socket");
            Assert.That(worldSocket.Find("GLYPH Aim Module Socket"), Is.Not.Null);

            Assert.That(gun.TryCollectWeapon(chrono, out var outgoing), Is.True);
            Assert.That(outgoing, Is.Null);
            Assert.That(gun.Instance(0), Is.SameAs(original));
            Assert.That(gun.TryCollectWeapon(chrono, out _), Is.False);
            gun.DebugActivate(1);
            yield return null;

            var view = player.GetComponentInChildren<WeaponPresentation>().GetComponentsInChildren<WeaponViewmodel>().Single();
            Assert.That(view.Flash.name, Is.EqualTo("Muzzle_Point"));
            Assert.That(view.AimSocket.name, Is.EqualTo("ViewModelAim"));
            Assert.That(view.GetComponentsInChildren<MeshRenderer>().All(r => r.gameObject.layer == 30), Is.True);
            Assert.That(view.GetComponentsInChildren<Collider>(), Is.Empty);
            var worldMeshes = world.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToArray();
            Assert.That(view.GetComponentsInChildren<MeshFilter>(true).Count(f => worldMeshes.Contains(f.sharedMesh)), Is.GreaterThanOrEqualTo(2));
            var viewSocket = SeveranceMkIIArt.Find(view.transform, "Glyph_Socket");
            Assert.That(viewSocket.Find("GLYPH Aim Module Socket"), Is.Not.Null);

            var presentation = player.GetComponentInChildren<WeaponPresentation>();
            gun.AdvanceAim(1f, true, false);
            yield return null;
            var camera = presentation.GetComponentInParent<Camera>();
            presentation.SightPoints(definition.Aim, out var rear, out var front);
            var focus = camera.WorldToViewportPoint(rear);
            Assert.That(focus.z, Is.GreaterThan(camera.nearClipPlane + .45f));
            Assert.That(focus.x, Is.EqualTo(.5f).Within(.08f));
            Assert.That(focus.y, Is.EqualTo(.5f).Within(.08f));
            Assert.That(Vector3.Dot((front - rear).normalized, camera.transform.forward), Is.GreaterThan(.96f));
            var optic = presentation.GetComponentsInChildren<Transform>().Single(t => t.name == "MERIDIAN / Reflex");
            var iris = optic.Find(FieldOpticIris.Name);
            Assert.That(iris, Is.Not.Null);
            Assert.That(iris.GetComponent<MeshRenderer>().enabled, Is.True);
            Assert.That(camera.WorldToViewportPoint(iris.position).x, Is.EqualTo(.5f).Within(.08f));
            Assert.That(camera.WorldToViewportPoint(iris.position).y, Is.EqualTo(.5f).Within(.08f));
            gun.AdvanceAim(1f, false, false);
            yield return null;

            void Sim(bool fire = false, bool reload = false, bool hold = false) =>
                gun.Simulate(Step, fire, reload, true, s_testAim, Vector3.up, pool, fireHeld: hold);
            var generation = pool.Generation;
            Sim(fire: true, hold: true);
            Assert.That(gun.Magazine, Is.EqualTo(5));
            Assert.That(pool.Generation, Is.EqualTo(generation + 1));
            Assert.That(pool.TryReadArc(0, out var kind, out _, out _, out _, out _, out _), Is.True);
            Assert.That(kind, Is.EqualTo(ArcKind.Chrono));
            Assert.That(pool.TryReadProjectile(0, out var penetrations, out var banks, out var damage, out _), Is.True);
            Assert.That(damage, Is.EqualTo(definition.Tuning.Damage).Within(.0001f), "Live direct bolt must carry the current per-shot balance without a procedural damage bonus.");
            Assert.That(penetrations, Is.Zero);
            Assert.That(banks, Is.Zero);
            Sim(fire: true, hold: true);
            for (var i = 0; i < 145; ++i) Sim(hold: true);
            Assert.That(gun.Magazine, Is.EqualTo(5), "Hold never repeats a semi-auto shot.");

            Sim(reload: true);
            Assert.That(gun.IsReloading, Is.True);
            var refillTicks = Mathf.CeilToInt(gun.ReloadSeconds / (float)Step);
            for (var i = 1; i < refillTicks; ++i) Sim(fire: i % 12 == 0);
            Assert.That(gun.IsReloading, Is.True);
            Assert.That(gun.Magazine, Is.EqualTo(5));
            Sim();
            Assert.That(gun.IsReloading, Is.False);
            Assert.That(gun.Magazine, Is.EqualTo(6));
            Assert.That(pool.Generation, Is.EqualTo(generation + 1));

            gun.DebugActivate(0);
            Assert.That(gun.Instance(0), Is.SameAs(original));
            Assert.That(gun.ActiveDefinition.Id, Is.EqualTo(WeaponId.Directive));
            yield return null;
            Assert.That(view.gameObject.activeSelf, Is.False);
        }
    }
}

#endif
