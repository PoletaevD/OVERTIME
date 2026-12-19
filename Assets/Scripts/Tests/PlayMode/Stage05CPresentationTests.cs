using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class Stage05CPresentationTests
    {
        private SectorRoute _route;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;

        [UnitySetUp]
        public IEnumerator OpenRoute()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05B");
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _player.enabled = false;
        }

        [UnityTest]
        public IEnumerator AffixFluxMatchesTheActiveItemAndTheMagazineReadoutAcrossAllFourModels()
        {
            var loot = Object.FindAnyObjectByType<EncounterLoot>();
            var visuals = _player.GetComponentInChildren<WeaponPresentation>();
            var equipped = _route.Weapon;
            // The projection belongs to DIAL, not to the saved preference of the local player.
            MeridianReadouts.Active.SelectDisplay(false);
            foreach (var id in new[] { WeaponId.Directive, WeaponId.Compliance, WeaponId.Termination, WeaponId.Deadline })
            {
                Assert.That(_route.DebugLootWeapon(id, WeaponRarity.Rare, 1 << (int)WeaponModifier.RicochetChamber, 112, true), Is.True);
                yield return null;
                Assert.That(equipped.ActiveDefinition.Id, Is.EqualTo(id));
                Assert.That(equipped.Instance(equipped.ActiveSlot).Modifier(WeaponModifier.RicochetChamber), Is.Positive);
                CheckFlux(visuals.transform, 30, WeaponModifier.RicochetChamber);

                var readout = visuals.GetComponentsInChildren<TextMeshPro>().Single(label => label.name == "Ammunition");
                readout.ForceMeshUpdate();
                Assert.That(readout.GetParsedText(), Is.EqualTo($"{equipped.Magazine:00} / {equipped.MagazineCapacity:00}"));
                Assert.That(readout.gameObject.layer, Is.EqualTo(30));
                CheckProjection(visuals, true);

                var pickupIndex = loot.transform.childCount;
                Assert.That(_route.DebugLootWeapon(id, WeaponRarity.Uncommon, 1 << (int)WeaponModifier.CryoPayload, 118, false), Is.True);
                var pickup = loot.transform.GetChild(pickupIndex);
                var world = pickup.GetComponentsInChildren<Transform>(true).Single(part => part.name == "World Model");
                CheckFlux(world, 0, WeaponModifier.CryoPayload);
                CheckFlux(visuals.transform, 30, WeaponModifier.RicochetChamber);
            }

            // Force a real snapshot of Deadline's renderers before changing the attached FX.
            var scoped = visuals.GetComponentsInChildren<WeaponViewmodel>().Single();
            Assert.That(scoped.name, Does.Contain("Deadline"));
            scoped.SetScopeView(true);
            scoped.SetScopeView(false);

            var mask = (1 << (int)WeaponModifier.CryoPayload) | (1 << (int)WeaponModifier.GyroscopicStabilizer) | (1 << (int)WeaponModifier.OverloadCell);
            Assert.That(_route.DebugLootWeapon(WeaponId.Compliance, WeaponRarity.Epic, mask, 131, true), Is.True);
            yield return null;
            yield return null;
            CheckFlux(visuals.transform, 30, WeaponModifier.CryoPayload, WeaponModifier.GyroscopicStabilizer, WeaponModifier.OverloadCell);

            Assert.DoesNotThrow(() =>
            {
                scoped.SetScopeView(true);
                scoped.SetScopeView(false);
            }, "A scope transition must leave the retuned effect independent of cached optics.");

            equipped.DebugEquipInstance(new WeaponInstance(-1984, equipped.ActiveDefinition, WeaponRarity.Common));
            yield return null;
            yield return null;
            Assert.That(visuals.GetComponentsInChildren<Transform>(true).Any(part => part.name == "Field Modifications"), Is.False);
            Assert.That(visuals.GetComponentInChildren<WeaponAffixVfx>(true).Visible, Is.False);
        }

        [UnityTest]
        public IEnumerator GlyphMovesWithReloadAndTheLaunchedRoundUsesThePublishedMovingAim()
        {
            var gun = _route.Weapon;
            var marked = new WeaponInstance(-19281, gun.ActiveDefinition, WeaponRarity.Rare, true);
            gun.DebugEquipInstance(marked);
            var player = _player;
            var visuals = player.WeaponView;
            var root = new GameObject("QA / GLYPH target", typeof(BoxCollider));
            try
            {
                var range = new Vector3(184f, 85f, -194f);
                player.PlaceAt(range, Quaternion.identity);
                var target = root.GetComponent<BoxCollider>();
                root.transform.position = range + new Vector3(0f, 2f, 13f);
                target.size = new Vector3(74f, 58f, .20f);
                Physics.SyncTransforms();
                yield return null;
                yield return null;
                Assert.That(visuals.TrySampleGlyph(player.AimRay, player.AimUp, out var neutral, out var initialAperture), Is.True);

                var ready = gun.Capture();
                var reload = ready;
                if (gun.ActiveSlot == 0)
                    reload.Primary.ReloadDuration = (float)(reload.Primary.ReloadRemaining = .8d) * 2f;
                else
                    reload.Secondary.ReloadDuration = (float)(reload.Secondary.ReloadRemaining = .8d) * 2f;
                gun.Restore(reload);
                yield return null;
                yield return null;
                Assert.That(visuals.TrySampleGlyph(player.AimRay, player.AimUp, out var angled, out var reloadAperture), Is.True);
                Assert.That(Vector3.Angle(neutral.direction, angled.direction), Is.GreaterThan(2f));
                Assert.That(Vector3.Distance(initialAperture, reloadAperture), Is.GreaterThan(.025f));

                gun.Restore(ready);
                for (var n = 0; n < 8; n++)
                {
                    player.Simulate(new Vector2(.8f, .5f), new Vector2(.42f, -.21f), false, false, .0167f);
                    yield return null;
                }
                yield return null;
                var view = player.AimRay;
                Assert.That(visuals.TrySampleGlyph(view, player.AimUp, out var painted, out var aperture), Is.True);
                Assert.That(Vector3.Angle(view.direction, painted.direction), Is.GreaterThan(.01f));
                var beam = player.transform.Find("GLYPH World Trace/Translucent shaft").GetComponent<LineRenderer>();
                Assert.That(beam.enabled, Is.True);
                Assert.That(Vector3.Distance(beam.GetPosition(0), aperture), Is.LessThan(.012f));
                Assert.That(gun.TraceHeldGlyph(_director.PlayerProjectiles, painted, out var dot), Is.True);
                Assert.That(Vector3.Distance(dot, beam.GetPosition(1)), Is.LessThan(.012f));

                _director.PlayerProjectiles.ClearProjectiles();
                _director.Advance(TemporalTimeline.TickDuration, new TemporalInput(default, default, false, false, true, default));
                Assert.That(_director.PlayerProjectiles.TryReadFlight(0, out var fired, out _, out _), Is.True);
                Assert.That(Vector3.Angle(fired.direction, painted.direction), Is.LessThan(.50f));
                Assert.That(Vector3.Distance(Vector3.Cross(fired.direction, dot - fired.origin), Vector3.zero), Is.LessThan(.18f));

                // A plate in front of the gameplay origin, but behind the visual
                // module at hip, may not be skipped by the animated ray.
                var eye = painted.origin;
                root.transform.SetPositionAndRotation(painted.GetPoint(.26f), Quaternion.LookRotation(painted.direction));
                target.size = new Vector3(1.0f, 1.0f, .038f);
                Physics.SyncTransforms();
                Assert.That(gun.TraceHeldGlyph(_director.PlayerProjectiles, painted, out var near), Is.True);
                Assert.That(Vector3.Distance(eye, near), Is.LessThan(.30f));
                gun.DebugEquipInstance(new WeaponInstance(-19282, gun.ActiveDefinition, WeaponRarity.Common));
                yield return null;
                yield return null;
                Assert.That(visuals.TrySampleGlyph(player.AimRay, player.AimUp, out _, out _), Is.False);
                Assert.That(beam.enabled, Is.False);
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator AVisibleUncollectedGlyphIsListedAsAModifierAndDoesNotRequireHover()
        {
            var loot = Object.FindAnyObjectByType<EncounterLoot>();
            var gun = _route.Weapon;
            var def = gun.ActiveDefinition;
            var label = new GameObject("QA slip", typeof(RectTransform), typeof(Canvas));
            try
            {
                var item = new WeaponInstance(-19291, def, WeaponRarity.Rare, true);
                var origin = new Vector3(186f, 86f, -194f);
                loot.DebugSpawnWeapon(item, origin, true);
                yield return null;
                yield return null;
                var beam = loot.GetComponentsInChildren<LineRenderer>().Single(x => x.name == "Translucent shaft");
                Assert.That(beam.enabled && beam.useWorldSpace, Is.True);
                Assert.That(Vector3.Distance(beam.GetPosition(0), beam.GetPosition(1)), Is.GreaterThan(.15f));
                Assert.That(loot.Hovered, Is.Null);
                var hint = new GameObject("Hint", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                hint.transform.SetParent(label.transform, false);
                var slip = new LootComparisonSlip(hint);
                slip.Present(item, gun, true);
                Assert.That(label.GetComponentsInChildren<TMP_Text>().Any(x => x.text == GlyphModule.ModifierName), Is.True);
                Assert.That(label.GetComponentsInChildren<TMP_Text>().Any(x => x.text == "No modifiers"), Is.False);
                slip.Dispose();
            }
            finally
            {
                Object.Destroy(label);
            }
        }

        [UnityTest]
        public IEnumerator CommittedShotsGiveDifferentActualYawAndRestoringTheShotSerialReplaysTheKick()
        {
            var gun = _route.Weapon;
            var rig = _player.CameraRig;
            var previouslyReduced = rig.ReducedMotion;
            var pool = _director.PlayerProjectiles;
            try
            {
                rig.ReducedMotion = false;
                gun.DebugEquipInstance(new WeaponInstance(-19300, gun.ActiveDefinition, WeaponRarity.Rare));
                _player.PlaceAt(new Vector3(186f, 89f, -194f), Quaternion.AngleAxis(88f, Vector3.forward));
                yield return null;
                Physics.SyncTransforms();
                var first = gun.Capture();
                var originalView = rig.Capture();
                var left = 0;
                var right = 0;
                var firstYaw = 0f;
                void Fire()
                {
                    var aim = rig.AimRay;
                    gun.Simulate(1d / 120d, true, false, true, aim, rig.AimUp, pool, camera: rig);
                    Assert.That(pool.TryReadFlight(0, out var ray, out _, out _), Is.True);
                    Assert.That(Vector3.Angle(ray.direction, aim.direction), Is.LessThan(.02f),
                        "The accepted shot's collision ray is selected before its own kick.");
                }

                for (var i = 0; i < 8; i++)
                {
                    pool.ClearProjectiles();
                    var state = gun.Capture();
                    if (gun.ActiveSlot == 0)
                    {
                        state.Primary.Cooldown = state.Primary.ActionCycleRemaining = 0d;
                        state.Primary.RecoilIdle = 0f;
                        state.Primary.Magazine = 6;
                    }
                    else
                    {
                        state.Secondary.Cooldown = state.Secondary.ActionCycleRemaining = 0d;
                        state.Secondary.RecoilIdle = 0f;
                        state.Secondary.Magazine = 6;
                    }
                    gun.Restore(state);
                    Fire();
                    var projected = rig.PendingRecoil.x;
                    var from = rig.Yaw;
                    rig.AdvanceView(.14f);
                    var moved = Mathf.DeltaAngle(from, rig.Yaw);
                    Assert.That(moved, Is.EqualTo(projected).Within(.002f));
                    if (i == 0) firstYaw = moved;
                    if (moved < -.02f) left++;
                    if (moved > .02f) right++;
                }
                Assert.That(left, Is.EqualTo(4));
                Assert.That(right, Is.EqualTo(4));

                pool.ClearProjectiles();
                rig.Restore(originalView);
                gun.Restore(first);
                Fire();
                rig.AdvanceView(.14f);
                Assert.That(Mathf.DeltaAngle(originalView.Yaw, rig.Yaw), Is.EqualTo(firstYaw).Within(.002f));
            }
            finally
            {
                rig.ReducedMotion = previouslyReduced;
            }
        }

        [UnityTest]
        public IEnumerator EdgeAndDialTransferTheSameCountWithoutASecondReadout()
        {
            var hud = MeridianReadouts.Active;
            var stock = _player.GetComponentInChildren<PlaygroundHud>().GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Inventory");
            var visuals = _player.GetComponentInChildren<WeaponPresentation>();
            var digits = visuals.GetComponentsInChildren<TextMeshPro>(true).Single(label => label.name == "Ammunition");
            var gun = _route.Weapon;
            var state = gun.Capture();
            state.Primary.Magazine = 1;
            state.Primary.ReloadDuration = gun.ReloadSeconds;
            state.Primary.ReloadRemaining = state.Primary.ReloadDuration * .5d;
            gun.Restore(state);
            Assert.That(gun.InfiniteReserve, Is.True);
            Assert.That(gun.IsReloading, Is.True);
            foreach (var edge in new[] { true, false, true })
            {
                hud.SelectDisplay(edge);
                yield return null;
                CheckProjection(visuals, !edge);
                Assert.That(stock.gameObject.activeInHierarchy, Is.EqualTo(edge));
                var counter = edge ? stock : digits;
                counter.ForceMeshUpdate();
                Assert.That(counter.GetParsedText(), Is.EqualTo($"01 / {gun.MagazineCapacity:00}"));
                Assert.That(counter.textInfo.lineCount, Is.EqualTo(1));
                if (!edge)
                {
                    Assert.That(gun.IsReloading, Is.True, "Reload remains active, only its text moved to a meter.");
                    var progression = _route.Progression;
                    var capacity = gun.MagazineCapacity;
                    var perk = System.Array.Find(progression.DebugDefinitions, definition => definition.Id == UpgradeId.MagazineSize);
                    Assert.That(progression.DebugGrant(perk), Is.True);
                    yield return null;
                    Assert.That(gun.MagazineCapacity, Is.GreaterThan(capacity));
                    Assert.That(digits.GetParsedText(), Is.EqualTo($"{gun.Magazine:00} / {gun.MagazineCapacity:00}"));
                }
            }
        }

        private static void CheckProjection(WeaponPresentation visuals, bool visible)
        {
            var digits = visuals.GetComponentsInChildren<TextMeshPro>(true).Single(label => label.name == "Ammunition");
            var film = digits.transform.Find("Readout film").GetComponent<MeshRenderer>();
            Assert.That(digits.enabled, Is.EqualTo(visible));
            Assert.That(film.enabled && !film.forceRenderingOff, Is.EqualTo(visible));
            if (!visible)
            {
                return;
            }

            digits.ForceMeshUpdate();
            Assert.That(film.gameObject.layer, Is.EqualTo(digits.gameObject.layer));
            Assert.That(film.sharedMaterial.shader.name, Is.EqualTo("MERIDIAN/Readout Film"));
            Assert.That(film.sharedMaterial.shader.isSupported, Is.True);
            Assert.That(film.sharedMaterial.renderQueue, Is.LessThan(digits.renderer.sharedMaterial.renderQueue));
            var half = film.transform.localScale * 0.5f;
            var origin = film.transform.localPosition;
            for (var i = 0; i < digits.textInfo.characterCount; i++)
            {
                var letter = digits.textInfo.characterInfo[i];
                if (!letter.isVisible)
                {
                    continue;
                }
                Assert.That(letter.bottomLeft.x, Is.GreaterThan(origin.x - half.x));
                Assert.That(letter.bottomLeft.y, Is.GreaterThan(origin.y - half.y));
                Assert.That(letter.topRight.x, Is.LessThan(origin.x + half.x));
                Assert.That(letter.topRight.y, Is.LessThan(origin.y + half.y));
            }
        }

        private static WeaponAffixVfx CheckFlux(Transform root, int layer, params WeaponModifier[] kinds)
        {
            Assert.That(root.GetComponentsInChildren<Transform>(true).Any(t =>
                t.name == "Field Modifications" || t.name == "Reverse print" || t.name.StartsWith("Element / ")), Is.False);
            var view = root.GetComponentsInChildren<WeaponAffixVfx>(true).Single();
            Assert.That(view.gameObject.layer, Is.EqualTo(layer));
            Assert.That(view.Visible, Is.True);
            Assert.That(view.ProfileCount, Is.EqualTo(kinds.Length));
            Assert.That(view.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(view.transform.childCount, Is.Zero);
            Assert.That(view.StrokeCount, Is.InRange(kinds.Length * 4, 506));
            var muzzle = 0;
            var aura = 0;
            foreach (var kind in kinds)
            {
                if (WeaponAffixVfx.Describe(kind).Channel == AffixFluxChannel.Muzzle)
                {
                    muzzle |= 1 << (int)kind;
                }
                else
                {
                    aura |= 1 << (int)kind;
                }
            }

            Assert.That(view.MuzzleMask, Is.EqualTo(muzzle));
            Assert.That(view.AuraMask, Is.EqualTo(aura));
            var renderer = view.GetComponent<MeshRenderer>();
            Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo("MERIDIAN/Affix Flux"));
            Assert.That(renderer.sharedMaterial.shader.isSupported, Is.True);
            return view;
        }

        [UnityTest]
        public IEnumerator AffixFluxReusesItsRendererOnSameWeaponSwapAndTimelineRestore()
        {
            var visuals = _player.GetComponentInChildren<WeaponPresentation>();
            var gun = _route.Weapon;
            var model = gun.ActiveDefinition;
            var first = new WeaponInstance(-611, model, WeaponRarity.Rare, true,
                new WeaponAffix(WeaponModifier.CryoPayload, .8f), new WeaponAffix(WeaponModifier.GyroscopicStabilizer, .21f));
            var other = new WeaponInstance(-612, model, WeaponRarity.Uncommon, true,
                new WeaponAffix(WeaponModifier.ReflexSight, 1f));
            var starter = gun.Instance(0);
            Assert.That(gun.TryCollectWeapon(first, out var empty), Is.True);
            Assert.That(empty, Is.Null, "The first modifier set must fill the empty secondary slot.");
            gun.DebugActivate(0);
            Assert.That(gun.TryCollectWeapon(other, out var displaced), Is.True);
            Assert.That(displaced, Is.SameAs(starter), "Set up both same-definition instances using real slot placement.");
            gun.DebugActivate(1);
            yield return null;
            var flux = CheckFlux(visuals.transform, 30, WeaponModifier.CryoPayload, WeaponModifier.GyroscopicStabilizer);
            var mesh = flux.GetComponent<MeshFilter>().sharedMesh;
            var start = gun.Capture();
            gun.DebugActivate(0);
            yield return null;
            yield return null;
            Assert.That(CheckFlux(visuals.transform, 30, WeaponModifier.ReflexSight), Is.SameAs(flux));
            Assert.That(visuals.GetComponentsInChildren<Transform>().Any(t => t.name == "GLYPH_Origin"), Is.True);
            Assert.That(visuals.GetComponentsInChildren<Transform>().Any(t => t.name == "MERIDIAN / Reflex"), Is.True);
            gun.Restore(start);
            yield return null;
            yield return null;
            Assert.That(CheckFlux(visuals.transform, 30, WeaponModifier.CryoPayload, WeaponModifier.GyroscopicStabilizer), Is.SameAs(flux));
            Assert.That(flux.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
        }

        [UnityTest]
        public IEnumerator FieldModelsShareTheSameMeshesInHandAndOnTheStand()
        {
            var visuals = _player.GetComponentInChildren<WeaponPresentation>();
            var gun = _route.Weapon;
            var loot = Object.FindAnyObjectByType<EncounterLoot>();
            var definitions = ArcArmory.AppendTo().Where(data => data.Id != WeaponId.SeveranceMkII).ToArray();
            Assert.That(definitions.Length, Is.EqualTo(5));

            foreach (var definition in definitions)
            {
                var id = definition.Id;
                var mask = (1 << (int)WeaponModifier.ReflexSight) | (1 << (int)WeaponModifier.GyroscopicStabilizer);
                var first = loot.transform.childCount;
                Assert.That(_route.DebugLootWeapon(id, WeaponRarity.Rare, mask, 815, false), Is.True);
                var pickup = loot.transform.GetChild(first);
                var world = pickup.GetComponentsInChildren<Transform>().Single(part => part.name == "World Model");
                Assert.That(world.GetComponentsInChildren<Collider>(), Is.Empty);
                Assert.That(world.GetComponentsInChildren<MeshRenderer>().All(r => r.gameObject.layer == 0), Is.True);
                Assert.That(_route.DebugLootWeapon(id, WeaponRarity.Rare, mask, 817, true), Is.True);
                yield return null;
                var instrument = visuals.GetComponentsInChildren<WeaponViewmodel>().Single();
                Assert.That(instrument.name, Does.Contain(id.ToString()));
                Assert.That(instrument.Module, Is.Not.Null);
                Assert.That(instrument.Flash, Is.Not.Null);
                Assert.That(instrument.Slide, Is.Not.Null);
                Assert.That(instrument.GetComponentsInChildren<MeshRenderer>().All(r => r.gameObject.layer == 30), Is.True);
                Assert.That(instrument.GetComponentsInChildren<Collider>(), Is.Empty);
                var body = instrument.transform.Find("Ceramic shell").GetComponent<MeshFilter>().sharedMesh;
                Assert.That(world.Find("Ceramic shell").GetComponent<MeshFilter>().sharedMesh, Is.SameAs(body));
                Assert.That(body.vertexCount, Is.GreaterThan(500));
                Assert.That(body.bounds.size.z, Is.GreaterThan(0.5f));
                var projection = world.GetComponentsInChildren<Transform>().Single(part => part.name == "MERIDIAN / Reflex");
                Assert.That(projection.parent, Is.SameAs(world));
                Assert.That(projection.GetComponentsInChildren<MeshRenderer>().Count(r => r.enabled && !r.forceRenderingOff), Is.EqualTo(2));
                CheckFlux(world, 0, WeaponModifier.ReflexSight, WeaponModifier.GyroscopicStabilizer);

                var rest = instrument.Module.localPosition;
                instrument.PresentReload(true, 0.5f, 1f);
                Assert.That((rest - instrument.Module.localPosition).sqrMagnitude, Is.GreaterThan(0.001f));
                instrument.PresentReload(false, 0f, 0f);
                instrument.CycleSlide();
                instrument.AdvanceSlide(0.04f);
                Assert.That(instrument.SlideOffset.sqrMagnitude, Is.GreaterThan(0.0001f));
                instrument.ResetSlide();
                Assert.That(instrument.SlideOffset.sqrMagnitude, Is.LessThan(0.000001f));
            }

            gun.DebugActivate(0);
            yield return null;
            Assert.That(visuals.GetComponentsInChildren<WeaponViewmodel>().Single().name, Does.Contain("Directive"));
        }

        [UnityTest]
        public IEnumerator FieldOpticsFollowCompatibleLoadoutsAndReleaseTheOldScope()
        {
            var gun = _route.Weapon;
            var visuals = _player.GetComponentInChildren<WeaponPresentation>();
            var camera = visuals.GetComponentInParent<Camera>();
            var roll = new WeaponLootRoll();
            var stock = _player.GetComponentInChildren<PlaygroundHud>().GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Inventory");
            MeridianReadouts.Active.SelectDisplay(false);
            var inspected = 0;
            foreach (WeaponId id in System.Enum.GetValues(typeof(WeaponId)))
            {
                Assert.That(_route.DebugLootWeapon(id, WeaponRarity.Uncommon, 1 << (int)WeaponModifier.GyroscopicStabilizer, 74, true), Is.True);
                yield return null;
                var baseline = gun.ActiveDefinition;
                foreach (var kind in new[] { WeaponModifier.ReflexSight, WeaponModifier.PrismSight, WeaponModifier.ScopeSight,
                    WeaponModifier.VaneSight, WeaponModifier.OrbitSight, WeaponModifier.IndexSight })
                {
                    if (!roll.Compatible(baseline, kind))
                    {
                        continue;
                    }
                    var mask = 1 << (int)kind;
                    Assert.That(_route.DebugLootWeapon(id, WeaponRarity.Rare, mask, 91, true), Is.True);
                    gun.AdvanceAim(1f, true, false);
                    yield return null;
                    var item = gun.Instance(gun.ActiveSlot);
                    Assert.That(item.Optic, Is.EqualTo(WeaponModCatalog.Optic(kind)));
                    Assert.That(visuals.FieldSight, Is.True);
                    Assert.That(gun.AimBlend, Is.EqualTo(1f));
                    visuals.SightPoints(baseline.Aim, out var rear, out var front);
                    Assert.That(camera.WorldToViewportPoint(rear).z, Is.GreaterThan(camera.nearClipPlane));
                    Assert.That(Vector3.Dot((front - rear).normalized, camera.transform.forward), Is.GreaterThan(0.96f));
                    CheckProjection(visuals, !item.AimProfile.Fullscreen);
                    Assert.That(stock.gameObject.activeInHierarchy, Is.EqualTo(item.AimProfile.Fullscreen));
                    Assert.That(_player.GetComponentInChildren<ArcSightMark>(), Is.Null,
                        "The physical sights must not recreate a canvas aim mark.");
                    var optic = visuals.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "MERIDIAN / " + item.Optic);
                    if (item.AimProfile.Fullscreen)
                    {
                        Assert.That(visuals.GetComponentsInChildren<Transform>().Any(t => t.name == "MERIDIAN / Scope"), Is.False);
                        Assert.That(visuals.GetComponentInChildren<WeaponAffixVfx>(true).Visible, Is.False,
                            "The fullscreen optic must keep the central view clear of weapon effects.");
                    }
                    else
                    {
                        Assert.That(optic, Is.Not.Null);
                        var iris = optic.Find(FieldOpticIris.Name);
                        Assert.That(iris, Is.Not.Null, "The pattern is built into the physical optic.");
                        Assert.That(iris.GetComponent<MeshRenderer>().enabled, Is.True);
                        Assert.That(iris.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
                        Assert.That(iris.GetComponent<CanvasRenderer>(), Is.Null);
                        var irisProjection = camera.WorldToViewportPoint(iris.position);
                        Assert.That(irisProjection.z, Is.GreaterThan(camera.nearClipPlane));
                        Assert.That(Mathf.Abs(irisProjection.x - .5f), Is.LessThan(.08f));
                        Assert.That(Mathf.Abs(irisProjection.y - .5f), Is.LessThan(.08f));
                    }
                    inspected++;
                    gun.AdvanceAim(1f, false, false);
                    yield return null;
                    Assert.That(visuals.GetComponentsInChildren<Transform>().Any(t => t.name == "MERIDIAN / " + item.Optic), Is.True);
                    var relaxedIris = visuals.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.name == FieldOpticIris.Name);
                    Assert.That(relaxedIris == null || !relaxedIris.enabled, Is.True, "Hip fire does not display any reticle.");
                }
                gun.DebugEquipInstance(new WeaponInstance(-8200 - (int)id, baseline, WeaponRarity.Common));
                yield return null;
                var legacyMkII = id == WeaponId.SeveranceMkII && SeveranceMkIIArt.Find(visuals.transform, "Front_Sight") == null;
                Assert.That(visuals.FieldSight, Is.EqualTo(ArcFieldArt.Supports(id) || legacyMkII));
                if (id == WeaponId.Deadline)
                {
                    var optic = visuals.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "Optic Geometry");
                    Assert.That(optic.enabled && !optic.forceRenderingOff, Is.True);
                }
            }
            Assert.That(inspected, Is.GreaterThanOrEqualTo(45));
        }

        [UnityTest]
        public IEnumerator EveryElementHasItsOwnMuzzleGeometryAndItsRealTradeoff()
        {
            var gun = _route.Weapon;
            var visuals = _player.GetComponentInChildren<WeaponPresentation>();
            var unique = new System.Collections.Generic.HashSet<int>();
            Mesh retained = null;
            foreach (WeaponModifier modifier in System.Enum.GetValues(typeof(WeaponModifier)))
            {
                if (!WeaponModCatalog.IsNewPayload(modifier))
                {
                    continue;
                }
                var mask = (1 << (int)modifier) | (1 << (int)WeaponModifier.PrismSight);
                Assert.That(_route.DebugLootWeapon(WeaponId.Directive, WeaponRarity.Rare, mask, 817, true), Is.True);
                yield return null;
                var item = gun.Instance(gun.ActiveSlot);
                Assert.That(item.Payload, Is.EqualTo(WeaponModCatalog.Payload(modifier)));
                Assert.That(gun.CompareDirect(item), Is.LessThan(gun.BaseDamage(item.Definition)));
                var effect = CheckFlux(visuals.transform, 30, modifier, WeaponModifier.PrismSight);
                var mesh = effect.GetComponent<MeshFilter>().sharedMesh;
                retained ??= mesh;
                Assert.That(mesh, Is.SameAs(retained));
                var signature = 31;
                foreach (var vertex in mesh.vertices)
                {
                    signature = unchecked(signature * 31 + vertex.GetHashCode());
                }

                Assert.That(unique.Add(signature), Is.True, modifier.ToString());
                Assert.That(WeaponModCatalog.Summary(modifier), Does.Contain("/"));
            }
            Assert.That(unique.Count, Is.EqualTo(5));
        }

        [Test]
        public void EquipmentSlipReusesTheInlayDesignAndDoesNotObscureCenter()
        {
            var root = new GameObject("Comparison QA", typeof(RectTransform));
            try
            {
                var frame = (RectTransform)root.transform;
                var text = new GameObject("Hint", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                text.rectTransform.SetParent(frame, false);
                var card = new LootComparisonSlip(text);
                var gun = _route.Weapon;
                var instance = new WeaponInstance(-1002, gun.ActiveDefinition, WeaponRarity.Epic,
                    new WeaponAffix(WeaponModifier.CryoPayload, 1.25f), new WeaponAffix(WeaponModifier.Splitter, 4f),
                    new WeaponAffix(WeaponModifier.PhaseAccelerator, 0.75f));
                foreach (var size in new[] { new Vector2(1920, 1080), new Vector2(1280, 720), new Vector2(1024, 768) })
                {
                    frame.sizeDelta = size;
                    card.Present(instance, gun, true);
                    var panel = (RectTransform)text.transform.parent;
                    Assert.That(panel.gameObject.activeSelf, Is.True);
                    Assert.That(panel.anchoredPosition.x + panel.rect.width * panel.localScale.x, Is.LessThan(size.x * 0.5f));
                    Assert.That(panel.rect.height * panel.localScale.y, Is.LessThan(size.y * 0.6f));
                    Assert.That(panel.GetComponentsInChildren<ModuleGlyph>().Length, Is.EqualTo(3));
                    Assert.That(panel.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "Cryo Payload"), Is.True);
                    Assert.That(panel.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
                }

                card.Present(new WeaponInstance(-1003, gun.ActiveDefinition, WeaponRarity.Common), gun, true);
                Assert.That(root.GetComponentsInChildren<ModuleGlyph>().All(g => !g.enabled), Is.True);
                card.Present(null, gun, true);
                Assert.That(text.transform.parent.gameObject.activeSelf, Is.False);
                card.Dispose();
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator ConfirmedHitsSumPerTargetAndRestoreDoesNotEmitDamage()
        {
            var room = _route.Current;
            _player.PlaceAt(_route.ActiveRoom.transform.TransformPoint(new Vector3(0f, 0.89f, 4.15f)), Quaternion.identity);
            Physics.SyncTransforms();
            _director.Advance(0d, default);
            var target = room.Enemies.First(enemy => enemy.EncounterReady && enemy.Health.Alive);
            var hud = _player.GetComponentInChildren<CombatHud>();
            Assert.That(hud, Is.Not.Null);
            var before = target.Health.Current;
            var confirmed = 0;
            _director.DamageConfirmed += (actor, point, damage, weak, color) =>
            {
                if (ReferenceEquals(actor, target))
                {
                    confirmed++;
                }
            };
            if (target.EscalationShield > 0f)
            {
                var block = _director.DamageTarget(target, target.Body, target.EscalationShield, out _);
                Assert.That(block.Absorbed, Is.True);
                Assert.That(target.EscalationShield, Is.Zero);
                Assert.That(target.Health.Current, Is.EqualTo(before));
                Assert.That(confirmed, Is.Zero, "A shield contact does not emit a damage number.");
            }

            var first = _director.DamageTarget(target, target.Body, 3f, out _);
            var second = _director.DamageTarget(target, target.Body, 7f, out _);
            Assert.That(first.Amount, Is.Positive);
            Assert.That(second.Amount, Is.Positive);
            Assert.That(confirmed, Is.EqualTo(2));
            var label = hud.GetComponentsInChildren<TextMeshProUGUI>().Single(text => text.name == "Impact Readout");
            Assert.That(label.text, Is.EqualTo((before - target.Health.Current).ToString()));
            target.Capture(0);
            target.Restore(0);
            Assert.That(confirmed, Is.EqualTo(2), "Restoring state emits no new confirmed damage.");
            yield return null;
        }

        [Test]
        public void PresentationAssetsResolveAfterImport()
        {
            foreach (WeaponModifier modifier in System.Enum.GetValues(typeof(WeaponModifier)))
            {
                var die = ModuleInlay.For(modifier);
                Assert.That(die.Relief.vertexCount, Is.GreaterThan(12));
                Assert.That(die.Relief.bounds.size.sqrMagnitude, Is.GreaterThan(0f));
                using (var print = new UnityEngine.UI.VertexHelper())
                {
                    die.Print(print, new Rect(0f, 0f, 48f, 48f), Color.white);
                    Assert.That(print.currentVertCount, Is.GreaterThan(12));
                }

                var optic = WeaponModCatalog.Optic(modifier);
                if (optic != WeaponOptic.Standard || WeaponModCatalog.IsNewPayload(modifier))
                {
                    var name = optic != WeaponOptic.Standard ? optic.ToString() : WeaponModCatalog.Payload(modifier).ToString();
                    var parts = FieldMesh.Read(name);
                    Assert.That(parts, Is.Not.Empty);
                    Assert.That(parts.All(p => p.Shape.vertexCount > 12 && p.Shape.bounds.size.sqrMagnitude > 0f), Is.True);
                    Assert.That(FieldMesh.Finish(false).shader.isSupported, Is.True);
                    Assert.That(FieldMesh.Finish(true).renderQueue, Is.GreaterThan(FieldMesh.Finish(false).renderQueue));
                    continue;
                }
                var model = Resources.Load<GameObject>("ARC Modules/" + modifier);
                Assert.That(model, Is.Not.Null, modifier.ToString());
                Assert.That(model.GetComponentInChildren<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(12));
            }

            foreach (FieldCue cue in System.Enum.GetValues(typeof(FieldCue)))
            {
                var clip = Resources.Load<AudioClip>("Meridian Audio/" + cue);
                Assert.That(clip, Is.Not.Null, cue.ToString());
                Assert.That(clip.samples, Is.GreaterThan(0), cue.ToString());
            }

            foreach (var name in new[] { "Meridian Spark Particles", "Player Muzzle Flash", "Projectile Forms/Flight Tracer", "Projectile Forms/Powder Wake", "Projectile Forms/Flight Halo" })
            {
                var material = Resources.Load<Material>(name);
                Assert.That(material.shader.isSupported, Is.True, name);
                Assert.That(material.shader.name, Does.StartWith("MERIDIAN/"));
            }

            var flight = new ProjectileFlightVisual.Assets();
            Assert.That(flight.Metal.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
            Assert.That(flight.Metal.GetTexture("_BaseMap"), Is.Not.Null);
            Assert.That(flight.Metal.GetTexture("_MetallicGlossMap"), Is.Not.Null);
            Assert.That(flight.Metal.GetTexture("_EmissionMap"), Is.Not.Null);
            Assert.That(flight.Metal.IsKeywordEnabled("_EMISSION"), Is.True);
            Assert.That((flight.Metal.globalIlluminationFlags & MaterialGlobalIlluminationFlags.AnyEmissive) != 0, Is.True,
                "URP's material validator removes the emission variant if no emissive GI flag is set.");
            Assert.That(flight.HaloQuad, Is.Not.Null);
            Assert.That(flight.Halo.IsKeywordEnabled("_PROJECTILE_HALO"), Is.True);
            Assert.That(flight.Forms.All(mesh => mesh.vertexCount > 12), Is.True);

            Assert.That(Resources.Load<Texture2D>("Module Plates"), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator MuzzleSparksFollowTheWeaponAfterTheFlashFades()
        {
            _player.CameraRig.ReducedMotion = false;
            Assert.That(_route.DebugLootWeapon(WeaponId.Compliance, WeaponRarity.Common, 0, 112, true), Is.True);
            var view = _player.GetComponentInChildren<WeaponPresentation>();
            var effect = view.GetComponentsInChildren<Transform>().Single(part => part.name == "Player Muzzle Flash VFX");
            var muzzle = effect.parent.Find("Muzzle Flash");
            var flare = effect.Find("Flash Core").GetComponent<MeshRenderer>();
            var sparks = effect.GetComponentInChildren<ParticleSystem>();
            var particle = new ParticleSystem.Particle[1];

            var shots = view.ConfirmedShots;
            _route.Weapon.Simulate(TemporalTimeline.TickDuration, true, false, true, _player.AimRay, _player.AimUp, _director.PlayerProjectiles);
            Assert.That(view.ConfirmedShots, Is.EqualTo(shots + 1));
            yield return new WaitForEndOfFrame();
            Assert.That(flare.enabled, Is.True);
            Assert.That(Vector3.Distance(muzzle.InverseTransformPoint(flare.transform.position), Vector3.forward * 0.055f), Is.LessThan(0.001f));

            sparks.Pause();
            var sparkAtShot = muzzle.InverseTransformPoint(FirstSparkPosition());
            var muzzleAtShot = muzzle.position;
            yield return new WaitForSecondsRealtime(0.09f);
            _player.PlaceAt(_player.Motor.transform.position + Vector3.right, Quaternion.Euler(0f, 32f, 0f));
            yield return new WaitForEndOfFrame();

            Assert.That(flare.enabled, Is.False);
            Assert.That(Vector3.Distance(muzzle.position, muzzleAtShot), Is.GreaterThan(0.5f));
            Assert.That(Vector3.Distance(muzzle.InverseTransformPoint(FirstSparkPosition()), sparkAtShot), Is.LessThan(0.001f));

            Vector3 FirstSparkPosition()
            {
                Assert.That(sparks.GetParticles(particle), Is.EqualTo(1));
                return sparks.main.simulationSpace == ParticleSystemSimulationSpace.Local
                    ? sparks.transform.TransformPoint(particle[0].position)
                    : particle[0].position;
            }
        }

        [UnityTest]
        public IEnumerator MaximumIsolationSupportsMixedVolleysDuringBulletTime()
        {
            var roomIndex = System.Array.FindIndex(_route.DebugLibrary, room => room.Id == "containment");
            Assert.That(_route.DebugTravel(roomIndex, 2), Is.True);
            for (var frame = 0; frame < 300 && _route.Transferring; frame++)
            {
                yield return null;
            }

            _player.PlaceAt(_route.ActiveRoom.transform.TransformPoint(new Vector3(0f, 0.89f, 4.15f)), Quaternion.identity);
            Physics.SyncTransforms();
            _director.Advance(0d, default);
            _route.Current.DebugReleaseAll();
            var target = _route.Current.Enemies.First(enemy => enemy.EncounterReady && enemy.Health.Alive);
            var origin = _player.AimRay.origin;
            var shot = new Ray(origin, (target.Body.bounds.center - origin).normalized);
            var pool = _director.PlayerProjectiles;
            var selection = new TemporalSelection();
            selection.Press(TemporalMode.BulletTime);
            var input = new TemporalInput(default, default, false, false, false, selection);
            var pellets = new ProjectileBallistics(WeaponId.Termination, 1, 1, 1f, 0.75f, 0f, 0f, 0f, 0f);
            var split = new ProjectileBallistics(WeaponId.Compliance, 1, 1, 1f, 0.75f, 0f, 0f, 0f, 0f, splitDistance: 2f);
            var explosive = new ProjectileBallistics(WeaponId.Directive, 1, 0, 1f, 0f, 0f, 0f, 0f, 0f, explosionRadius: 1.7f);
            var particles = Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Where(system => system.name == "Discharge Particles").ToArray();
            var start = pool.Generation;
            Assert.That(particles.Length, Is.GreaterThanOrEqualTo(2));
            for (var tick = 0; tick < 120; tick++)
            {
                if (tick % 24 == 0)
                {
                    Assert.That(pool.TryLaunchVolley(shot, _player.AimUp, Vector3.zero, 45f, 1f, 45f, 0.04f, 5f, Physics.DefaultRaycastLayers, false, false, pellets, 8, 5f, 0f, 0f), Is.True);
                    Assert.That(pool.TryLaunchVolley(shot, _player.AimUp, Vector3.zero, 45f, 1f, 45f, 0.04f, 5f, Physics.DefaultRaycastLayers, false, false, split, 1, 0f, 0f, 0f), Is.True);
                    Assert.That(pool.TryLaunchVolley(shot, _player.AimUp, Vector3.zero, 45f, 1f, 45f, 0.04f, 5f, Physics.DefaultRaycastLayers, false, false, explosive, 1, 0f, 0f, 0f), Is.True);
                }

                _director.Advance(TemporalTimeline.TickDuration, input);
                Assert.That(pool.ActiveCount, Is.LessThanOrEqualTo(pool.PoolCapacity));
                if (tick % 12 == 0)
                {
                    yield return null;
                }
            }

            Assert.That(_director.Mode, Is.EqualTo(TemporalMode.BulletTime));
            Assert.That(pool.Generation - start, Is.GreaterThanOrEqualTo(50u));
            foreach (var system in particles)
            {
                Assert.That(system.particleCount, Is.LessThanOrEqualTo(system.main.maxParticles));
                Assert.That(system.GetComponent<Renderer>().sharedMaterial.shader.isSupported, Is.True);
            }
        }
    }
}
