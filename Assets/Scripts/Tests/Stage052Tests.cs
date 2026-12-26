using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class Stage052Tests
    {
        [Test]
        public void LootUsesItsOwnSeedAndOnlyCompatibleModifiers()
        {
            var weapons = LoadWeapons();
            var room = new RouteNode(5, 3, null, 2, RoomReward.AmmunitionCache);
            var roller = new WeaponLootRoll();
            var tiersSeen = new System.Collections.Generic.HashSet<WeaponModTier>();
            for (var seed = 0; seed < 256; seed++)
            {
                var first = roller.Roll(seed, room, weapons);
                var repeated = roller.Roll(seed, room, weapons);
                Assert.That(first[0].Definition, Is.Not.SameAs(first[1].Definition));
                for (var slot = 0; slot < first.Length; slot++)
                {
                    var weapon = first[slot];
                    Assert.That(weapon.Definition, Is.SameAs(repeated[slot].Definition));
                    Assert.That(weapon.InstanceId, Is.EqualTo(repeated[slot].InstanceId));
                    Assert.That(weapon.DraftRarity, Is.EqualTo(repeated[slot].DraftRarity));
                    Assert.That(weapon.Rarity, Is.EqualTo(repeated[slot].Rarity));
                    Assert.That(weapon.Affixes, Is.EqualTo(repeated[slot].Affixes));
                    Assert.That(weapon.Signature, Is.EqualTo(WeaponSignature.None));

                    // Ranked affixes can raise display rarity without adding a slot to the draft.
                    var budget = (int)weapon.DraftRarity;
                    Assert.That(weapon.Affixes.Count, Is.InRange(budget, Math.Max(1, budget)));
                    var expectedRarity = weapon.DraftRarity;
                    foreach (var affix in weapon.Affixes)
                    {
                        Assert.That(roller.Compatible(weapon.Definition, affix.Kind), Is.True);
                        Assert.That(affix.Magnitude, Is.Positive);
                        tiersSeen.Add(affix.Tier);
                        var floor = affix.Tier switch
                        {
                            WeaponModTier.II => WeaponRarity.Rare,
                            WeaponModTier.III => WeaponRarity.Epic,
                            _ => WeaponRarity.Common
                        };
                        if (floor > expectedRarity) expectedRarity = floor;
                    }
                    Assert.That(weapon.Rarity, Is.EqualTo(expectedRarity), $"seed {seed}, slot {slot}");

                    Assert.That(weapon.Modifier(WeaponModifier.Splitter) * weapon.Modifier(WeaponModifier.ExplosiveCore), Is.Zero);
                    Assert.That(weapon.Modifier(WeaponModifier.SlugConversion) * weapon.Modifier(WeaponModifier.FanOutput), Is.Zero);
                }
            }
            Assert.That(tiersSeen, Is.EquivalentTo(new[] { WeaponModTier.I, WeaponModTier.II, WeaponModTier.III }));
        }

        [Test]
        public void StockReconcilesOnlyGrantsNewerThanTheSnapshot()
        {
            var accrued = new AmmoStock();
            var watermark = new AmmoStock();
            var stock = new AmmoStock();
            stock.Add(WeaponId.Directive, 14);
            watermark.Add(WeaponId.Directive, 12);
            accrued.Add(WeaponId.Directive, 24);
            accrued.Add(WeaponId.Termination, 7);
            stock.Reconcile(accrued, watermark);
            Assert.That(stock.Get(WeaponId.Directive), Is.EqualTo(26));
            Assert.That(stock.Get(WeaponId.Termination), Is.EqualTo(7));
            Assert.That(stock.Get(WeaponId.Compliance), Is.Zero);
            stock.Reconcile(accrued, accrued);
            Assert.That(stock.Get(WeaponId.Directive), Is.EqualTo(26));
        }

        [Test]
        public void SavedCatalogTombstonesOldIdsAndImportsAllNewRankedPerks()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<RunUpgradeCatalog>("Assets/Settings/Run Upgrades.asset");
            Assert.That(catalog.Definitions, Has.Length.EqualTo(29));
            Assert.That((int)UpgradeId.LastWord, Is.EqualTo(25), "Do not reinterpret an old serialized ID.");
            Assert.That((int)UpgradeId.Ricochet, Is.EqualTo(40));
            Assert.That((int)UpgradeId.SwapShot, Is.EqualTo(65));
            var build = new RunUpgradeState(catalog);
            var expected = new (UpgradeId Id, UpgradeRarity Rarity, float[] Ranks)[]
            {
                (UpgradeId.Ricochet, UpgradeRarity.Common, new[] {1f, 2f, 3f}),
                (UpgradeId.AdsPierce, UpgradeRarity.Common, new[] {1f, 2f, 3f}),
                (UpgradeId.EnergyCapacity, UpgradeRarity.Common, new[] {25f, 50f, 75f}),
                (UpgradeId.HealthCapacity, UpgradeRarity.Common, new[] {25f, 50f, 75f}),
                (UpgradeId.MedkitChance, UpgradeRarity.Rare, new[] {.25f, .50f, .75f}),
                (UpgradeId.EnergyOrbChance, UpgradeRarity.Rare, new[] {.25f, .50f, .75f}),
                (UpgradeId.PickupMagnet, UpgradeRarity.Common, new[] {.25f, .50f, .75f}),
                (UpgradeId.KnifePrimer, UpgradeRarity.Common, new[] {.10f, .20f, .30f}),
                (UpgradeId.KnifeWave, UpgradeRarity.Rare, new[] {.35f, .50f, .75f}),
                (UpgradeId.KnifeSiphon, UpgradeRarity.Common, new[] {8f, 16f, 24f}),
                (UpgradeId.EnergyEfficiency, UpgradeRarity.Common, new[] {.20f, .30f, .50f}),
                (UpgradeId.SlowBallistics, UpgradeRarity.Common, new[] {.30f, .50f, .65f}),
                (UpgradeId.ShieldBreaker, UpgradeRarity.Common, new[] {.20f, .30f, .50f}),
                (UpgradeId.LastRound, UpgradeRarity.Common, new[] {.30f, .40f, .50f}),
                (UpgradeId.MagazineSize, UpgradeRarity.Common, new[] {1f, 2f}),
                (UpgradeId.GeneralDamage, UpgradeRarity.Rare, new[] {.10f, .20f, .40f}),
                (UpgradeId.CoinChance, UpgradeRarity.Common, new[] {.30f, .40f, .60f}),
                (UpgradeId.RechargeShield, UpgradeRarity.Legendary, new[] {10f, 15f, 25f}),
                (UpgradeId.FastReload, UpgradeRarity.Rare, new[] {.20f, .30f, .50f}),
                (UpgradeId.GravityDamage, UpgradeRarity.Common, new[] {.10f, .15f, .20f}),
                (UpgradeId.OrbMagazine, UpgradeRarity.Common, new[] {1f/3f, .5f, 1f}),
                (UpgradeId.RewindBlast, UpgradeRarity.Common, new[] {1f, 2f, 3f}),
                (UpgradeId.LandingBlast, UpgradeRarity.Common, new[] {1f, 2f, 3f}),
                (UpgradeId.CoinValue, UpgradeRarity.Rare, new[] {.30f, .50f, .70f}),
                (UpgradeId.LastResort, UpgradeRarity.Legendary, new[] {1f}),
                (UpgradeId.SwapShot, UpgradeRarity.Rare, new[] {.20f, .30f, .40f}),
                (UpgradeId.KnifeShield, UpgradeRarity.Rare, new[] {30f, 40f, 50f}),
                (UpgradeId.FastSwitch, UpgradeRarity.Common, new[] {.20f, .35f, .50f})
            };
            for (var i = 0; i < (int)UpgradeId.Ricochet; i++)
            {
                var old = (UpgradeId)i;
                Assert.That(catalog.Lookup(old), Is.Null, old.ToString());
                Assert.That(build.Level(old), Is.Zero, old.ToString());
                Assert.That(build.Bonus(old), Is.Zero, old.ToString());
            }

            var unique = new System.Collections.Generic.HashSet<UpgradeId>();
            foreach (var rankSpec in expected)
            {
                var def = catalog.Lookup(rankSpec.Id);
                Assert.That(def, Is.Not.Null, rankSpec.Id.ToString());
                Assert.That(unique.Add(def.Id), Is.True, rankSpec.Id.ToString());
                Assert.That(def.Rarity, Is.EqualTo(rankSpec.Rarity), def.Title);
                Assert.That(def.Icon, Is.Not.Null, def.Title);
                Assert.That(def.Icon.name, Is.EqualTo(rankSpec.Id.ToString()));
                Assert.That(def.MaxLevel, Is.EqualTo(rankSpec.Ranks.Length), def.Title);
                Assert.That(build.Level(def.Id), Is.Zero);
                foreach (var value in rankSpec.Ranks)
                {
                    Assert.That(build.Acquire(def), Is.True, def.Title);
                    Assert.That(build.Bonus(def.Id), Is.EqualTo(value).Within(.0001f), def.Title);
                }
                Assert.That(build.Acquire(def), Is.False, def.Title);
            }
        }

        [Test]
        public void IndependentRecoveryPerksScaleRelativeChanceWithoutConvertingTheOtherDrop()
        {
            const int samples = 24000;
            var random = new System.Random(55013);
            foreach (var heavy in new[] {false,true})
            foreach (var pair in new (float Orb, float Kit)[] {(0f,0f),(.25f,0f),(0f,.50f),(.75f,.75f)})
            {
                var baseChance = heavy ? .30f : .17f;
                var expectedKits = baseChance * .44f * (1f + pair.Kit);
                var expectedOrbs = baseChance * .56f * (1f + pair.Orb) * .25f;
                var kits = 0;
                var orbs = 0;
                for (var i = 0; i < samples; i++)
                {
                    if (!EncounterLoot.ResolveSupply(heavy, random.NextDouble(), random.NextDouble(), pair.Orb, pair.Kit, out var chrono)) continue;
                    if (chrono) orbs++;
                    else kits++;
                }
                Assert.That((kits + orbs) / (float)samples, Is.EqualTo(expectedKits + expectedOrbs).Within(.012f));
                Assert.That(kits / (float)samples, Is.EqualTo(expectedKits).Within(.01f));
                Assert.That(orbs / (float)samples, Is.EqualTo(expectedOrbs).Within(.01f));
            }

            Assert.That(EncounterLoot.CoinDropChance(0f), Is.EqualTo(.25f).Within(.0001f));
            Assert.That(EncounterLoot.CoinDropChance(.60f), Is.EqualTo(.40f).Within(.0001f));
        }

        [Test]
        public void DoorSocketAlignsEveryArenaWithTheSameAperture()
        {
            var prefabs = AssetDatabase.FindAssets("t:RoomDefinition", new[] { "Assets/Prefabs/Security Route/Rooms" });
            Assert.That(prefabs, Has.Length.EqualTo(17));
            var socket = new Pose(new Vector3(11f, 0f, 53f), Quaternion.Euler(0f, 90f, 0f));
            foreach (var guid in prefabs)
            {
                var room = AssetDatabase.LoadAssetAtPath<RoomDefinition>(AssetDatabase.GUIDToAssetPath(guid)).Prefab;
                var position = room.ConnectEntrance(socket);
                Assert.That(Vector3.Distance(socket.position, position.position), Is.LessThan(0.01f));
                Assert.That(Quaternion.Angle(socket.rotation, position.rotation), Is.LessThan(0.01f));
                Assert.That(room.SocketOpening, Is.EqualTo(new Vector2(4.8f, 3.6f)));
                Assert.That(room.AmmoSockets, Has.Length.GreaterThanOrEqualTo(5));
                Assert.That(room.Exit.localPosition.z, Is.GreaterThan(room.Entry.localPosition.z + 10f));
            }
        }

        [Test]
        public void BothStartingVariantsFitTheBaseDirectivesAmmoBudget()
        {
            var pistol = LoadWeapons()[(int)WeaponId.Directive].Tuning;
            var guids = AssetDatabase.FindAssets("t:RoomDefinition", new[] { "Assets/Prefabs/Security Route/Rooms" });
            var variantsChecked = 0;
            foreach (var guid in guids)
            {
                var room = AssetDatabase.LoadAssetAtPath<RoomDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (room.Category != RoomCategory.Entry)
                {
                    continue;
                }

                foreach (var variant in room.Variants)
                {
                    var rounds = 0;
                    foreach (var marker in variant.Markers)
                    {
                        var enemy = room.Prefab.Markers[marker].Enemy;
                        Assert.That(enemy.Kind, Is.Not.EqualTo(SecurityEnemyKind.Enforcer));
                        rounds += Mathf.CeilToInt((float)enemy.Health.Maximum / pistol.Damage);
                    }

                    Assert.That(rounds * 1.4f, Is.LessThan(pistol.Magazine + pistol.Reserve), variant.Title);
                    variantsChecked++;
                }
            }

            Assert.That(variantsChecked, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void SavedKnifeTrailStartsAtTheBladeTip()
        {
            var knife = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Security Route/Loot/MERIDIAN Knife Presentation.prefab");
            var pivot = knife.transform.Find("Knife Swing Pivot");
            var tip = pivot.Find("Blade Tip");
            var blade = Array.Find(pivot.GetComponentsInChildren<MeshFilter>(true), filter => filter.name == "Blade");
            var bounds = blade.sharedMesh.bounds;
            var endpointA = pivot.InverseTransformPoint(blade.transform.TransformPoint(bounds.min));
            var endpointB = pivot.InverseTransformPoint(blade.transform.TransformPoint(bounds.max));
            Assert.That(tip.localPosition.z, Is.EqualTo(Mathf.Max(endpointA.z, endpointB.z)).Within(0.004f));
            Assert.That(tip.GetComponent<TrailRenderer>().widthMultiplier, Is.Positive);
        }

        private WeaponDefinition[] LoadWeapons()
        {
            var paths = AssetDatabase.FindAssets("t:WeaponDefinition", new[] { "Assets/Settings/Weapons" });
            var definitions = new WeaponDefinition[4];
            foreach (var guid in paths)
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                definitions[(int)weapon.Id] = weapon;
            }

            return definitions;
        }
    }
}
