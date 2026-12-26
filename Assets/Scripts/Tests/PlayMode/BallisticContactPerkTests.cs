#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class BallisticContactPerkTests
    {
        private TemporalDirector _director;
        private SectorRoute _route;
        private GameObject _fixture;
        private static readonly Vector3 s_origin = new(139f, 20f, 171f);

        [UnitySetUp]
        public IEnumerator Begin()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director.ControlledPlayer.enabled = false;
            _director.Advance(0d, default);
            _fixture = new GameObject("Detached ballistic hit regression fixture");
            Assert.That(_director.CanDamageWorld, Is.True);
        }

        [UnityTearDown]
        public IEnumerator DestroyFixture()
        {
            Object.Destroy(_fixture);
            yield return null;
        }

        private SecurityEnemy Enemy(string prefab, Vector3 at, Quaternion facing)
        {
            var template = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/Security/" + prefab + ".prefab");
            Assert.That(template, Is.Not.Null);
            var obj = Object.Instantiate(template, at, facing, _fixture.transform);
            var enemy = obj.GetComponent<SecurityEnemy>();
            enemy.BindEncounter(_director, _route.EnemyProjectiles, 773156, System.Array.Empty<Transform>(), Vector3.zero);
            enemy.Initialize(4);
            Physics.SyncTransforms();
            return enemy;
        }

        private SecurityEnemy PlaceHead(Vector3 point)
        {
            var target = Enemy("Security Unit", point, Quaternion.identity);
            target.Present(new TemporalTimeline(.03f), TemporalMode.Normal, false);
            var head = target.GetComponentInChildren<Animator>(true).GetBoneTransform(HumanBodyBones.Head);
            target.transform.position += point - (head.position + Vector3.up * .07f);
            Physics.SyncTransforms();
            return target;
        }

        [TestCase(0, .40f, 8)]
        [TestCase(1, .38f, 10)]
        [TestCase(2, .35f, 12)]
        public void ThermicTiersDoubleOnlyTheThreeBurnTicks(int tier, float roll, int damagePerTick)
        {
            var target = Enemy("Security Unit", s_origin, Quaternion.identity);
            target.Present(new TemporalTimeline(.03f), TemporalMode.Normal, false);
            var start = target.Health.PreciseCurrent;
            var pool = _director.PlayerProjectiles;
            var effects = _director.WeaponModEffects;
            var affix = new WeaponAffix(WeaponModifier.ThermicRounds, roll, (WeaponModTier)tier);
            var flight = new ProjectileBallistics(WeaponId.Directive, 1, 0, 0f, 0f, 0f, 0f, 0f, 0f,
                payload: WeaponPayload.Thermic, payloadStrength: affix.Magnitude, payloadTier: affix.Tier);
            var body = target.GetComponentInChildren<Animator>(true).GetBoneTransform(HumanBodyBones.Spine).position;
            Assert.That(pool.TryLaunchVolley(new Ray(body - Vector3.forward * 3f, Vector3.forward), Vector3.up,
                Vector3.zero, 100f, 1f, 90f, .025f, 35f, Physics.DefaultRaycastLayers, false, false,
                flight, 1, 0f, 0f, 0f), Is.True);
            var step = (float)TemporalTimeline.TickDuration;
            for (var index = 0; index < 14; index++) pool.Simulate(step);
            void TickLedger(int count) { for (var i = 0; i < count; i++) effects.Simulate(step); }
            var afterHit = target.Health.PreciseCurrent;
            Assert.That(start - afterHit, Is.EqualTo(21f), "The direct body hit is unchanged.");
            Assert.That(effects.ThermicRemaining(target), Is.EqualTo(1.02f).Within(.0001f));
            TickLedger(40);
            Assert.That(target.Health.PreciseCurrent, Is.EqualTo(afterHit), "No early tick.");
            TickLedger(1);
            Assert.That(afterHit - target.Health.PreciseCurrent, Is.EqualTo(damagePerTick));
            TickLedger(82);
            Assert.That(afterHit - target.Health.PreciseCurrent, Is.EqualTo(3 * damagePerTick));
            Assert.That(effects.ThermicRemaining(target), Is.Zero);
        }

        [TestCase("Resources/ARC Armory/ARC-09 Severance", 0, false)]
        [TestCase("Resources/ARC Armory/ARC-09 Severance", 3, true)]
        [TestCase("Settings/Weapons/ARC-01 Compliance", 2, false)]
        [TestCase("Resources/ARC Armory/ARC-04 Micromanagement", 2, false)]
        [TestCase("Settings/Weapons/ARC-03 Deadline", 2, false)]
        [TestCase("Resources/ARC Armory/ARC-06 Restructuring", 2, false)]
        public void SplitterChildrenKeepUnspentWeaponBanksButNotPlayerPerks(string asset, int chamberRank, bool bankBeforeSplit)
        {
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/" + asset + ".asset");
            var splitter = new WeaponAffix(WeaponModifier.Splitter, 4f, WeaponModTier.II);
            var affixes = chamberRank == 0 ? new[] { splitter } : new[] { splitter,
                new WeaponAffix(WeaponModifier.RicochetChamber, .70f, (WeaponModTier)(chamberRank - 1)) };
            var micro = definition.Id == WeaponId.Micromanagement;
            var weapon = new WeaponInstance(-98431, definition, micro ? WeaponRarity.Legendary : WeaponRarity.Rare, affixes);
            var gun = _route.Weapon;
            var pool = _director.PlayerProjectiles;
            var perks = _route.Progression.Build;
            Assert.That(perks.Acquire(perks.CatalogDefinition(UpgradeId.Ricochet)), Is.True);
            gun.DebugEquipInstance(weapon);
            var aimed = definition.Id == WeaponId.Deadline;
            if (aimed)
            {
                Assert.That(perks.Acquire(perks.CatalogDefinition(UpgradeId.AdsPierce)), Is.True);
                for (int i = 0; i < 32; ++i) gun.AdvanceAim(.02f, true, false);
            }
            var shot = new Ray(s_origin, Vector3.forward);
            var wall = new GameObject("Splitter bank plane").AddComponent<BoxCollider>();
            wall.transform.SetParent(_fixture.transform);
            wall.transform.position = shot.GetPoint(bankBeforeSplit ? 2 : 8);
            wall.size = new Vector3(30, 30, .1f);
            Physics.SyncTransforms();
            void Tick()
            {
                if (ArcProfile.Read(definition.Id).Kind == ArcKind.None) pool.Simulate((float)TemporalTimeline.TickDuration);
                else pool.SimulateArc((float)TemporalTimeline.TickDuration);
            }

            var profile = gun.BallisticsFor(gun.ActiveSlot, aimed);
            var ammo = gun.Magazine;
            gun.Simulate(definition.Tuning.Charge + TemporalTimeline.TickDuration, true, false, true, shot, Vector3.up, pool, fireHeld: true);
            int parents = micro ? 3 : 1, total = parents * 3;
            Assert.That(pool.ActiveCount, Is.EqualTo(parents));
            for (int i = 0; i < 120 && pool.ActiveCount < total; i++) Tick();
            Assert.That(pool.ActiveCount, Is.EqualTo(total));
            int remaining = profile.RicochetLimit - (bankBeforeSplit ? 1 : 0);
            Assert.That(pool.TryReadProjectile(0, out _, out var mainBanks, out _, out _), Is.True);
            Assert.That(mainBanks, Is.EqualTo(remaining));
            int branchBanks = remaining - 1 - (profile.Arc == ArcKind.Fuse ? ArcProfile.FuseBounces : 0);
            for (var i = parents; i < total; ++i)
            {
                Assert.That(pool.TryReadProjectile(i, out var passes, out var childBanks, out _, out _), Is.True);
                Assert.That(passes, Is.EqualTo(profile.PenetrationsFor(false, allowPerk: false)), "Native piercing only.");
                Assert.That(childBanks, Is.EqualTo(branchBanks), "Inherit weapon banks, including Tier III's surface bank, not the player's perk.");
            }

            // In the early-bank case, put a second wall across the return path.
            if (bankBeforeSplit) wall.transform.position = shot.GetPoint(-5);
            Physics.SyncTransforms();
            var sign = bankBeforeSplit ? -1 : 1;
            pool.Capture(2);
            void CheckBounce()
            {
                int ticks = 0;
                for (; ticks < 80; ++ticks)
                {
                    if (pool.TryReadFlight(total - 1, out var flight, out _, out _) && flight.direction.z * sign < 0) break;
                    Tick();
                }
                Assert.That(ticks, Is.LessThan(80), "The satellite must physically reflect rather than vanish inside a wall.");
                Assert.That(pool.TryReadProjectile(total - 1, out _, out var banks, out _, out _), Is.True);
                Assert.That(banks, Is.EqualTo(branchBanks - 1));
                Assert.That(pool.Generation, Is.EqualTo(total), "Never fork the children.");
            }
            CheckBounce();
            pool.Restore(2);
            CheckBounce();
            Assert.That(gun.Magazine, Is.EqualTo(ammo - 1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SplitterKeepsOnlyRemainingPhasePasses(bool hitBeforeSplit)
        {
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/ARC-01 Compliance.asset");
            var gun = _route.Weapon;
            gun.DebugEquipInstance(new WeaponInstance(-98432, definition, WeaponRarity.Epic,
                new WeaponAffix(WeaponModifier.Splitter, 4f, WeaponModTier.I),
                new WeaponAffix(WeaponModifier.PhaseRounds, 1f, WeaponModTier.III)));
            var ray = new Ray(s_origin, Vector3.forward);
            if (hitBeforeSplit) PlaceHead(ray.GetPoint(2));
            var pool = _director.PlayerProjectiles;
            gun.Simulate(TemporalTimeline.TickDuration, true, false, true, ray, Vector3.up, pool, fireHeld: true);
            for (int i = 0; pool.ActiveCount == 1 && i < 80; i++) pool.Simulate((float)TemporalTimeline.TickDuration);
            Assert.That(pool.ActiveCount, Is.EqualTo(3));
            for (var i = 0; i < 3; i++)
            {
                Assert.That(pool.TryReadProjectile(i, out var passes, out _, out _, out _), Is.True);
                Assert.That(passes, Is.EqualTo(hitBeforeSplit ? 2 : 3), "Inherit the remaining weapon passes, not a fresh Phase load.");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SplitterChildHitsRenderedHeadAndKeepsCryoTier(bool saw)
        {
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>(saw
                ? "Assets/Resources/ARC Armory/ARC-09 Severance.asset" : "Assets/Settings/Weapons/ARC-01 Compliance.asset");
            var cryo = new WeaponAffix(WeaponModifier.CryoPayload, 1.25f, WeaponModTier.III);
            var weapon = new WeaponInstance(-99621, definition, WeaponRarity.Epic, cryo,
                new WeaponAffix(WeaponModifier.Splitter, 4f, WeaponModTier.II));
            var gun = _route.Weapon;
            gun.DebugEquipInstance(weapon);
            var pool = _director.PlayerProjectiles;
            gun.Simulate(TemporalTimeline.TickDuration, true, false, true, new Ray(s_origin, Vector3.forward),
                Vector3.up, pool, fireHeld: true);
            void Tick()
            {
                if (saw) pool.SimulateArc((float)TemporalTimeline.TickDuration);
                else pool.Simulate((float)TemporalTimeline.TickDuration);
            }
            for (int i = 0; pool.ActiveCount == 1 && i < 80; i++) Tick();
            Assert.That(pool.TryReadFlight(1, out var left, out _, out _), Is.True);
            Assert.That(pool.TryReadProjectile(1, out _, out _, out var branchDamage, out _), Is.True);
            var target = PlaceHead(left.GetPoint(7));
            var before = target.Health.PreciseCurrent;
            int confirms = 0;
            _director.DamageConfirmed += (actor, point, damage, weak, tint) =>
            {
                if (!ReferenceEquals(actor, target)) return;
                confirms++;
                Assert.That(damage.Region, Is.EqualTo(HitRegion.Head));
            };
            var ownerGear = new GameObject("Owner collider on the child's path");
            try
            {
                ownerGear.transform.SetParent(_director.PlayerCapsule.transform);
                ownerGear.transform.position = left.GetPoint(3);
                ownerGear.AddComponent<BoxCollider>();
                Physics.SyncTransforms();
                for (int i = 0; i < 90 && confirms == 0; ++i) Tick();
            }
            finally { Object.DestroyImmediate(ownerGear); }
            Assert.That(confirms, Is.EqualTo(1));
            if (saw)
            {
                Assert.That(pool.TryReadFlight(1, out var reflected, out _, out _), Is.True);
                Assert.That(Vector3.Dot(reflected.direction, left.direction), Is.LessThan(0f), "Disk child rebounds off an actor.");
            }
            Assert.That(before - target.Health.PreciseCurrent, Is.EqualTo(Mathf.RoundToInt(branchDamage * 1.5f)));
            Assert.That(target.ChillRemaining, Is.EqualTo(cryo.Magnitude).Within(.0001f));
        }


        [TestCase(false)]
        [TestCase(true)]
        public void SplitterFirstBranchCanSpendTheOnlyPayloadAfterRewind(bool explosive)
        {
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/ARC-01 Compliance.asset");
            var gun = _route.Weapon;
            gun.DebugEquipInstance(new WeaponInstance(-98433, definition, WeaponRarity.Epic,
                new WeaponAffix(WeaponModifier.Splitter, 4f, WeaponModTier.I),
                explosive ? new WeaponAffix(WeaponModifier.ExplosiveCore, 1.5f) :
                    new WeaponAffix(WeaponModifier.ThermicRounds, .4f)));
            var pool = _director.PlayerProjectiles;
            gun.Simulate(TemporalTimeline.TickDuration, true, false, true, new Ray(s_origin, Vector3.forward), Vector3.up, pool, fireHeld: true);
            void Tick() => pool.Simulate((float)TemporalTimeline.TickDuration);
            for (int i = 0; pool.ActiveCount == 1 && i < 80; i++) Tick();
            Assert.That(pool.TryReadFlight(1, out var left, out _, out _), Is.True);
            Assert.That(pool.TryReadFlight(0, out var middle, out _, out _), Is.True);
            var near = PlaceHead(left.GetPoint(8));
            var far = PlaceHead(middle.GetPoint(16));
            var nearHp = near.Health.PreciseCurrent;
            var farHp = far.Health.PreciseCurrent;
            var events = 0;
            Vector3 point = default;
            _director.WeaponModContact += cue =>
            {
                if (!explosive && cue.Payload == WeaponPayload.Thermic && cue.Stage == WeaponModStage.Applied)
                { events++; point = cue.Point; }
            };
            _director.ProjectileHit += hit =>
            {
                if (explosive && hit.Explosion && hit.FromPlayer && hit.Damage.Amount == 0)
                { events++; point = hit.Point; }
            };
            pool.Capture(2);
            _director.WeaponModEffects.Capture(2);
            for (int replay = 0; replay < 2; replay++)
            {
                for (int i = 0; i < 110 && pool.ActiveCount > 0; i++) Tick();
                Assert.That(near.Health.PreciseCurrent, Is.LessThan(nearHp));
                Assert.That(far.Health.PreciseCurrent, Is.LessThan(farHp));
                Assert.That(events, Is.EqualTo(1), "One charge for the entire split family.");
                Assert.That(Vector3.Distance(point, left.GetPoint(8)), Is.LessThan(.5f), "The first valid contact was the fork, not the parent.");
                if (replay != 0) break;
                pool.Restore(2);
                _director.WeaponModEffects.Restore(2);
                near.Health.RestorePrecise(nearHp);
                far.Health.RestorePrecise(farHp);
                events = 0;
            }
        }

        [TestCase(0, 5)]
        [TestCase(1, 6)]
        [TestCase(2, 7)]
        [TestCase(3, 8)]
        [Category("SeveranceBalance")]
        public void SeveranceSpendsItsFullBankBudgetWithoutRaisingItsPowerCap(int chamberRank, int expectedBanks)
        {
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Resources/ARC Armory/ARC-09 Severance.asset");
            var gun = _route.Weapon;
            var affixes = chamberRank == 0 ? System.Array.Empty<WeaponAffix>() : new[] {
                new WeaponAffix(WeaponModifier.RicochetChamber, .70f, (WeaponModTier)(chamberRank - 1))
            };
            gun.DebugEquipInstance(new WeaponInstance(-98433, definition, WeaponRarity.Legendary, affixes));
            foreach (var side in new[] { -1, 1 })
            {
                var wall = new GameObject("Severance bank wall").AddComponent<BoxCollider>();
                wall.transform.SetParent(_fixture.transform);
                wall.transform.position = s_origin + Vector3.forward * (side * 1.7f);
                wall.size = new Vector3(20f, 20f, .1f);
            }

            Physics.SyncTransforms();
            var pool = _director.PlayerProjectiles;
            var banks = 0;
            _director.ArcCuePlayed += (cue, _) => { if (cue == ArcCue.SeveranceBounce) banks++; };
            gun.Simulate(TemporalTimeline.TickDuration, true, false, true, new Ray(s_origin, Vector3.forward),
                Vector3.up, pool, fireHeld: true);
            Assert.That(pool.TryReadProjectile(0, out _, out _, out var initialDamage, out _), Is.True);
            float peak = initialDamage;
            for (var tick = 0; tick < 240 && pool.ActiveCount > 0; tick++)
            {
                pool.SimulateArc((float)TemporalTimeline.TickDuration);
                if (pool.TryReadProjectile(0, out _, out _, out var damage, out _)) peak = Mathf.Max(peak, damage);
            }

            Assert.That(banks, Is.EqualTo(expectedBanks));
            Assert.That(pool.ActiveCount, Is.Zero, "A seventh or eighth bank is still finite.");
            Assert.That(peak, Is.EqualTo(initialDamage * 2.5f).Within(.0001f), "Extra banks don't raise the original damage cap.");
        }

        [TestCase("Resources/ARC Armory/ARC-09 Severance", 2f, false)]
        [TestCase("Resources/ARC Armory/ARC-09 Severance", 2f, true)]
        [TestCase("Settings/Weapons/ARC-01 Compliance", 1f, true)]
        [TestCase("Resources/ARC Armory/Severance MkII", 1f, false)]
        [Category("SeveranceBalance")]
        public void SeveranceDoublesBothShieldsOnceButNotExposedHealth(string asset, float weaponScale, bool perk)
        {
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/" + asset + ".asset");
            var gun = _route.Weapon;
            gun.DebugEquipInstance(new WeaponInstance(-98434, definition, definition.Id == WeaponId.Compliance ? WeaponRarity.Common : WeaponRarity.Legendary));
            var perks = _route.Progression.Build;
            if (perk) Assert.That(perks.Acquire(perks.CatalogDefinition(UpgradeId.ShieldBreaker)), Is.True);
            var shotDamage = gun.BaseDamage(definition);
            var perkScale = perk ? 1.2f : 1f;
            var expected = shotDamage * weaponScale * perkScale;
            var pool = _director.PlayerProjectiles;
            void Shoot(Vector3 point, Vector3 direction)
            {
                var ray = new Ray(point - direction * 2.4f, direction);
                gun.Simulate(1d, false, false, true, ray, Vector3.up, pool);
                var ammo = gun.Magazine;
                gun.Simulate(TemporalTimeline.TickDuration, true, false, true, ray, Vector3.up, pool, fireHeld: true);
                Assert.That(gun.Magazine, Is.EqualTo(ammo - 1), "Use an actual accepted weapon trigger.");
                for (int i = 0; i < 280 && pool.ActiveCount > 0; i++)
                {
                    if (ArcProfile.IsArc(definition.Id)) pool.SimulateArc((float)TemporalTimeline.TickDuration);
                    else pool.Simulate((float)TemporalTimeline.TickDuration);
                }
                Assert.That(pool.ActiveCount, Is.Zero);
            }

            var guard = Enemy("Security Unit", s_origin, Quaternion.identity);
            guard.Health.SetMaximumBonus(2000);
            var shieldedRoom = _route.Plan.At(1)[0];
            var seed = 0;
            while (SecurityEnemy.RollEscalation(seed, shieldedRoom.Id, ((ICombatDamageable)guard).RewardId, 0xD6E8FEB9u) >= .19f)
                seed++;
            guard.ConfigureEscalation(shieldedRoom, seed);
            guard.ResetState();
            guard.Present(new TemporalTimeline(.03f), TemporalMode.Normal, false);
            var torso = guard.GetComponentInChildren<Animator>(true).GetBoneTransform(HumanBodyBones.Spine).position;
            var shield = guard.EscalationShield;
            var health = guard.Health.PreciseCurrent;
            Assert.That(shield, Is.GreaterThan(expected), "Measure the dose rather than just breaking the shield.");
            Shoot(torso, Vector3.forward);
            Assert.That(shield - guard.EscalationShield, Is.EqualTo(expected).Within(.001f));
            Assert.That(guard.Health.PreciseCurrent, Is.EqualTo(health));
            _director.DamageTarget(guard, guard.Body, shield, out _);
            Shoot(torso, Vector3.forward);
            Assert.That(health - guard.Health.PreciseCurrent, Is.EqualTo(Mathf.RoundToInt(shotDamage * .7f)));
            guard.SetEncounterReady(false);

            var enforcer = Enemy("Compliance Enforcer", s_origin + Vector3.right * 5, Quaternion.identity);
            var front = enforcer.SpawnShield;
            health = enforcer.Health.PreciseCurrent;
            enforcer.AbsorbShieldDamage((359f - expected) / perkScale);
            Shoot(front.bounds.center, -enforcer.transform.forward);
            Assert.That(front.enabled, Is.True, "One point remains; must not apply the shield multiplier twice.");
            Assert.That(enforcer.Health.PreciseCurrent, Is.EqualTo(health));
            enforcer.AbsorbShieldDamage(1.01f / perkScale);
            Assert.That(front.enabled, Is.False, "The shot spent the expected durability on the real front shield.");
        }

        private float Fire(SecurityEnemy enemy, Vector3 target, Vector3 incoming, int baseAmount)
        {
            var hits = _director.PlayerProjectiles;
            Assert.That(hits.ActiveCount, Is.Zero);
            var direction = incoming.normalized;
            var start = target - direction * 2.4f;
            var up = Mathf.Abs(Vector3.Dot(direction, enemy.transform.up)) > .95f ? enemy.transform.right : enemy.transform.up;
            var hp = enemy.Health.PreciseCurrent;
            Assert.That(hits.TryLaunchPlayer(new Ray(start, direction), up, Vector3.zero, 72f, .18f, 4f, .013f,
                baseAmount, Physics.DefaultRaycastLayers), Is.True);
            for (var n = 0; n < 36 && hits.ActiveCount != 0; n++) hits.Simulate((float)TemporalTimeline.TickDuration);
            Assert.That(hits.ActiveCount, Is.Zero);
            var received = hp - enemy.Health.PreciseCurrent;
            enemy.Health.RestorePrecise(hp);
            return received;
        }

        [UnityTest]
        public IEnumerator LiveHumanoidShotsMatchTheVisibleHeadTorsoAndBothPairsOfLimbs()
        {
            var enemy = Enemy("Security Unit", s_origin, Quaternion.identity);
            enemy.Present(new TemporalTimeline(.03f), TemporalMode.Normal, false);
            var rig = enemy.GetComponentInChildren<Animator>(true);
            Vector3 Bone(HumanBodyBones id) => rig.GetBoneTransform(id).position;
            var up = enemy.transform.up;
            var forward = enemy.transform.forward;
            var right = enemy.transform.right;
            var count = 0;
            var region = HitRegion.None;
            _director.DamageConfirmed += (target, point, damage, weak, tint) =>
            {
                if (ReferenceEquals(enemy, target)) { count++; region = damage.Region; }
            };
            var cases = new[] {
                ("torso", Bone(HumanBodyBones.Spine), forward, 14),
                ("head", Bone(HumanBodyBones.Head) + up * .07f, forward, 30),
                ("left arm", (Bone(HumanBodyBones.LeftUpperArm) + Bone(HumanBodyBones.LeftLowerArm)) * .5f, right, 14),
                ("right arm", (Bone(HumanBodyBones.RightUpperArm) + Bone(HumanBodyBones.RightLowerArm)) * .5f, -right, 14),
                ("left leg", (Bone(HumanBodyBones.LeftLowerLeg) + Bone(HumanBodyBones.LeftFoot)) * .5f, forward, 14),
                ("right leg", (Bone(HumanBodyBones.RightLowerLeg) + Bone(HumanBodyBones.RightFoot)) * .5f, forward, 14)
            };
            foreach (var (zone, point, direction, expected) in cases)
            {
                var before = count;
                Assert.That(Fire(enemy, point, direction, 20), Is.EqualTo(expected), zone);
                Assert.That(region, Is.EqualTo(zone == "head" ? HitRegion.Head : HitRegion.Body));
                Assert.That(count - before, Is.EqualTo(1), $"{zone}: a shot must apply once");
                if (zone == "head")
                {
                    Assert.That(System.Array.Exists(Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None),
                        label => label.name == "Impact Readout" && label.text == "30"), Is.True, "Head hit shows only its damage");
                }
            }
            Assert.That(System.Array.Exists(Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None),
                label => label.name == "Impact Readout" && label.text == "70"), Is.True, "Torso and limbs share the numeric body readout");
            yield return null;
        }

        [UnityTest]
        public IEnumerator WeaponTriggerMatchesCardForBodyAndKeepsRobotDamageUnscaled()
        {
            var enemy = Enemy("Security Unit", s_origin, Quaternion.identity);
            enemy.Present(new TemporalTimeline(.03f), TemporalMode.Normal, false);
            var drone = Enemy("Surveillance Drone", s_origin + Vector3.right * 5, Quaternion.identity);
            foreach (var id in new[] { WeaponId.Directive, WeaponId.Compliance })
            {
                Assert.That(_route.DebugLootWeapon(id, WeaponRarity.Common, 0, 917, true), Is.True);
                var gun = _route.Weapon;
                var pool = _director.PlayerProjectiles;
                var item = gun.Instance(gun.ActiveSlot);
                foreach (var target in new[] { enemy, drone })
                {
                    var aim = target == drone ? drone.Body.bounds.center :
                        enemy.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Spine).position;
                    var ray = new Ray(aim - Vector3.forward * 2.4f, Vector3.forward);
                    gun.Simulate(1d, false, false, true, ray, Vector3.up, pool);
                    var hp = target.Health.PreciseCurrent;
                    var ammo = gun.Magazine;
                    gun.Simulate(TemporalTimeline.TickDuration, true, false, true, ray, Vector3.up, pool, fireHeld: true);
                    Assert.That(gun.Magazine, Is.EqualTo(ammo - 1), id + ": real accepted trigger");
                    for (int i = 0; i < 180 && pool.ActiveCount > 0; i++) pool.Simulate((float)TemporalTimeline.TickDuration);
                    var expected = target == enemy ? gun.CompareDirect(item) : Mathf.RoundToInt(gun.BaseDamage(item.Definition));
                    Assert.That(hp - target.Health.PreciseCurrent, Is.EqualTo(expected), id + ": " + target.Kind);
                    target.Health.RestorePrecise(hp);
                }
            }
            yield return null;
        }

        [TestCase("Settings/Weapons/ARC-01 Compliance", 12, 1, 8, false)]
        [TestCase("Resources/ARC Armory/ARC-04 Micromanagement", 6, 3, 12, false)]
        [TestCase("Resources/ARC Armory/ARC-04 Micromanagement", 6, 3, 12, true)]
        public void CarbineBaseDamageMatchesLiveBodyDamageAndCard(string asset, float perPulse, int pulses, float body, bool ads)
        {
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/" + asset + ".asset");
            var gun = _route.Weapon;
            gun.DebugEquipInstance(new WeaponInstance(-98434, definition, WeaponRarity.Common));
            for (var i = 0; i < 32; i++) gun.AdvanceAim(.02f, ads, false);
            Assert.That(gun.Aiming, Is.EqualTo(ads));

            var target = Enemy("Security Unit", s_origin, Quaternion.identity);
            target.Present(new TemporalTimeline(.03f), TemporalMode.Normal, false);
            var torso = target.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Spine).position;
            var pool = _director.PlayerProjectiles;
            var ammo = gun.Magazine;
            var hp = target.Health.PreciseCurrent;
            gun.Simulate(TemporalTimeline.TickDuration, true, false, true, new Ray(torso - Vector3.forward * 1.6f, Vector3.forward),
                Vector3.up, pool, fireHeld: true);

            Assert.That(gun.Magazine, Is.EqualTo(ammo - 1));
            Assert.That(pool.ActiveCount, Is.EqualTo(pulses));
            for (var i = 0; i < pulses; i++)
            {
                Assert.That(pool.TryReadProjectile(i, out _, out _, out var damage, out _), Is.True);
                Assert.That(damage, Is.EqualTo(perPulse));
            }

            var micro = definition.Id == WeaponId.Micromanagement;
            for (var i = 0; i < 180 && pool.ActiveCount > 0; i++)
                if (micro) pool.SimulateArc((float)TemporalTimeline.TickDuration);
                else pool.Simulate((float)TemporalTimeline.TickDuration);
            Assert.That(hp - target.Health.PreciseCurrent, Is.EqualTo(body));
            Assert.That(gun.DisplayDamageFor(gun.ActiveSlot), Is.EqualTo(body));
        }

        [UnityTest]
        public IEnumerator ActualProjectilesUseEveryRankAndTheEnemyWallFrame()
        {
            var body = Enemy("Security Unit", s_origin, Quaternion.Euler(0f, 20f, 90f));
            var perks = _route.Progression.Build;
            var def = perks.CatalogDefinition(UpgradeId.RearOffice);
            var target = body.Body.bounds.center;
            for (var rank = 0; rank <= 3; rank++)
            {
                if (rank != 0) Assert.That(perks.Acquire(def), Is.True);
                var rear = Fire(body, target, body.transform.forward, 20);
                var front = Fire(body, target, -body.transform.forward, 20);
                var side = Fire(body, target, body.transform.right, 20);
                Assert.That(rear, Is.EqualTo(Mathf.RoundToInt(14f * (1f + .25f * rank))), $"rear rank {rank}");
                Assert.That(front, Is.EqualTo(14), $"front rank {rank}");
                Assert.That(side, Is.EqualTo(14), $"side rank {rank}: the near arm takes body damage without a rear bonus");
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ActualSolidCoverPrecedesRearDamageAndKnifeRetainsBase()
        {
            var body = Enemy("Security Unit", s_origin, Quaternion.identity);
            var perks = _route.Progression.Build;
            var def = perks.CatalogDefinition(UpgradeId.RearOffice);
            for (var i = 0; i < 3; i++) Assert.That(perks.Acquire(def), Is.True);
            var target = body.Body.bounds.center;
            var sheet = new GameObject("Actual solid occlusion");
            sheet.transform.SetParent(_fixture.transform);
            sheet.transform.position = target - body.transform.forward * 1.15f;
            var wall = sheet.AddComponent<BoxCollider>();
            wall.size = new Vector3(3f, 3f, .20f);
            Physics.SyncTransforms();
            var incoming = body.transform.forward;
            Assert.That(Physics.Raycast(target - incoming * 2.4f, incoming, out var first, 3f) && first.collider == wall, Is.True);
            Assert.That(Fire(body, target, incoming, 20), Is.Zero, "A real nearer wall wins");
            wall.enabled = false;
            Physics.SyncTransforms();
            Assert.That(Fire(body, target, incoming, 20), Is.EqualTo(24f));
            Assert.That(_director.DamageTarget(body, body.Body, 20f, out _, true, target).Amount, Is.EqualTo(20));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DelayedPhysicalEchoUsesTheVisibleHeadWithoutCollectingTheRearPerk()
        {
            _director.ControlledPlayer.PlaceAt(s_origin, Quaternion.identity);
            _director.SealHistory();
            var aim = _director.ReadArcPose(ArcProfile.LookbackTicks).Aim;
            var target = Enemy("Security Unit", aim.GetPoint(3), Quaternion.LookRotation(aim.direction));
            var head = target.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);
            target.transform.position += aim.GetPoint(3) - (head.position + target.transform.up * .07f);
            var perks = _route.Progression.Build;
            for (int i = 0; i < 3; i++) Assert.That(perks.Acquire(perks.CatalogDefinition(UpgradeId.RearOffice)), Is.True);
            var pool = _director.PlayerProjectiles;
            var profile = new ProjectileBallistics(WeaponId.Overtime, 1, 0, 0, 0, 0, 0, 0, 0);
            var hp = target.Health.PreciseCurrent;
            Assert.That(pool.TryLaunchVolley(new Ray(aim.origin, -aim.direction), Vector3.up, Vector3.zero,
                50f, 2f, 8f, .013f, 20f, Physics.DefaultRaycastLayers, false, false, profile, 1, 0, 0, 0), Is.True);
            for (int i = 0; i < 190 && pool.ActiveCount != 0; i++) pool.SimulateArc((float)TemporalTimeline.TickDuration);
            Assert.That(hp - target.Health.PreciseCurrent, Is.EqualTo(Mathf.RoundToInt(20f * ArcProfile.EchoSecondary * 1.5f)));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ShotZonesFollowDeploymentAndDoNotFillEmptySpaceInTheOldHull()
        {
            var enemy = Enemy("Security Unit", s_origin, Quaternion.identity);
            enemy.Present(new TemporalTimeline(.03f), TemporalMode.Normal, false);
            var head = enemy.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * .07f;
            var hull = (BoxCollider)enemy.Body;
            var corner = hull.transform.TransformPoint(hull.center + Vector3.Scale(hull.size, new Vector3(.46f, -.39f, 0f)));
            Assert.That(hull.bounds.Contains(corner), Is.True);
            Assert.That(Fire(enemy, corner, Vector3.forward, 20), Is.Zero, "A near miss inside the old box is still a miss");
            enemy.SetEncounterReady(false);
            Assert.That(Fire(enemy, head, Vector3.forward, 20), Is.Zero);
            enemy.SetEncounterReady(true);
            Assert.That(Fire(enemy, head, Vector3.forward, 20), Is.EqualTo(30));
            yield return null;
        }

        [UnityTest]
        public IEnumerator FrontalShieldAbsorbsBeforeBackChannelAndExposedRearCoreStacks()
        {
            var perks = _route.Progression.Build;
            var def = perks.CatalogDefinition(UpgradeId.RearOffice);
            for (var i = 0; i < 3; i++) Assert.That(perks.Acquire(def), Is.True);
            var target = Enemy("Compliance Enforcer", s_origin, Quaternion.identity);
            Assert.That(target.SpawnShield, Is.Not.Null);
            var shieldTarget = target.SpawnShield.bounds.center;
            Assert.That(Fire(target, shieldTarget, -target.transform.forward, 20), Is.Zero);
            var rig = target.GetComponentInChildren<Animator>(true);
            var leg = Vector3.Lerp(rig.GetBoneTransform(HumanBodyBones.RightLowerLeg).position,
                rig.GetBoneTransform(HumanBodyBones.RightFoot).position, .5f);
            Assert.That(Fire(target, leg, -target.transform.right, 20), Is.EqualTo(14), "Exposed enforcer leg at the side");
            var core = target.transform.Find("Exposed Rear Power Cell");
            Assert.That(core, Is.Not.Null);
            var rayBack = new Ray(core.position - target.transform.forward * 2.4f, target.transform.forward);
            Assert.That(Physics.Raycast(rayBack, out var first, 3f) && first.collider.transform == core, Is.True,
                "The production weak point must be the first physical contact.");
            Assert.That(Fire(target, core.position, target.transform.forward, 20), Is.EqualTo(70f));
            yield return null;
        }
    }
}
#endif
