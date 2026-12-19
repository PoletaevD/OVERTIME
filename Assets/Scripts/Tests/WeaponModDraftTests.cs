using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class WeaponModDraftTests
    {
        private WeaponDefinition[] _models;

        [SetUp]
        public void CreateCatalog()
        {
            _models = new[]
            {
                Model(WeaponId.Directive, WeaponType.SemiAutomatic), Model(WeaponId.Compliance, WeaponType.Carbine),
                Model(WeaponId.Termination, WeaponType.Scatter), Model(WeaponId.Deadline, WeaponType.Charged),
                Model(WeaponId.Micromanagement, WeaponType.Carbine), Model(WeaponId.ChainOfCommand, WeaponType.SemiAutomatic),
                Model(WeaponId.Restructuring, WeaponType.SemiAutomatic), Model(WeaponId.Severance, WeaponType.SemiAutomatic),
                Model(WeaponId.Overtime, WeaponType.Charged)
            };
        }

        [TearDown]
        public void RemoveCatalog()
        {
            foreach (var model in _models) Object.DestroyImmediate(model);
        }

        [Test]
        public void DraftOffersDifferentModelsAndExecutiveModelNeverLeaksIntoEarlyOrLowRarityRooms()
        {
            var roller = new WeaponLootRoll();
            var modelsSeen = new HashSet<WeaponId>();
            var affixesSeen = new HashSet<WeaponModifier>();
            var executiveDrafts = 0;
            for (var depth = 1; depth <= 5; depth++)
            {
                var room = new RouteNode(6, depth, null, 2, RoomReward.None);
                for (var seed = 0; seed < 512; seed++)
                {
                    var pair = roller.Roll(seed, room, _models);
                    var replay = roller.Roll(seed, room, _models);
                    Assert.That(pair.Length, Is.EqualTo(2));
                    Assert.That(pair[0].Definition.Id, Is.Not.EqualTo(pair[1].Definition.Id));
                    for (var index = 0; index < 2; index++)
                    {
                        var gun = pair[index];
                        modelsSeen.Add(gun.Definition.Id);
                        Assert.That(gun.Definition, Is.SameAs(replay[index].Definition));
                        Assert.That(gun.Rarity, Is.EqualTo(replay[index].Rarity));
                        Assert.That(gun.Affixes, Is.EqualTo(replay[index].Affixes));
                        if (gun.Definition.Id == WeaponId.Overtime)
                        {
                            executiveDrafts++;
                            Assert.That(depth, Is.GreaterThanOrEqualTo(4));
                            Assert.That((int)gun.Rarity, Is.GreaterThanOrEqualTo((int)WeaponRarity.Rare));
                        }

                        Assert.That(gun.Affixes.Count, Is.InRange((int)gun.Rarity, Math.Max(1, (int)gun.Rarity)));
                        var slots = new HashSet<WeaponModSlot>();
                        for (var mod = 0; mod < gun.Affixes.Count; mod++)
                        {
                            var current = gun.Affixes[mod].Kind;
                            affixesSeen.Add(current);
                            Assert.That(slots.Add(WeaponModCatalog.Slot(current)), Is.True);
                            Assert.That(roller.Compatible(gun.Definition, current), Is.True);
                            for (var prior = 0; prior < mod; prior++)
                            {
                                Assert.That(roller.CompatibleTogether(current, gun.Affixes[prior].Kind), Is.True);
                            }
                        }
                    }
                }
            }

            Assert.That(modelsSeen.Count, Is.EqualTo(_models.Length));
            Assert.That(affixesSeen.Count, Is.EqualTo(Enum.GetValues(typeof(WeaponModifier)).Length));
            Assert.That(executiveDrafts, Is.InRange(130, 310));
        }

        [Test]
        public void EveryEpicHasThreeUsablePartsWithoutAddingAnEffectToAnIncompatibleReceiver()
        {
            var roller = new WeaponLootRoll();
            var random = new System.Random(814);
            for (var seed = 0; seed < 80; seed++)
            {
                foreach (var definition in _models)
                {
                    var kit = roller.Create(random, seed, definition, WeaponRarity.Epic);
                    Assert.That(kit.Affixes.Count, Is.EqualTo(3), definition.Id.ToString());
                    if (definition.Id == WeaponId.Deadline)
                    {
                        Assert.That(kit.Optic, Is.EqualTo(WeaponOptic.Standard),
                            "An ordinary DEADLINE never stacks another optic on its stock or dedicated sniper kit.");
                    }
                    else
                    {
                        Assert.That(kit.Optic, Is.Not.EqualTo(WeaponOptic.Standard));
                    }
                    if (definition.Id == WeaponId.Restructuring)
                    {
                        Assert.That(kit.Payload, Is.EqualTo(WeaponPayload.None));
                        Assert.That(kit.Modifier(WeaponModifier.ExplosiveCore), Is.Zero);
                    }
                }
            }
        }

        [Test]
        public void OpticalFamiliesTradeFieldOfViewMovementAndTimeToAim()
        {
            var rifle = _models[1];
            var reflex = WeaponModCatalog.Aim(rifle, WeaponOptic.Reflex);
            var prism = WeaponModCatalog.Aim(rifle, WeaponOptic.Prism);
            var scope = WeaponModCatalog.Aim(rifle, WeaponOptic.Scope);
            Assert.That(reflex.FieldOfView, Is.GreaterThan(prism.FieldOfView));
            Assert.That(prism.FieldOfView, Is.GreaterThan(scope.FieldOfView));
            Assert.That(reflex.Transition, Is.LessThan(prism.Transition));
            Assert.That(prism.Transition, Is.LessThan(scope.Transition));
            Assert.That(reflex.Spread, Is.GreaterThan(prism.Spread));
            Assert.That(reflex.Movement, Is.GreaterThan(prism.Movement));
            Assert.That(prism.Movement, Is.GreaterThan(scope.Movement));
            Assert.That(prism.Fullscreen || reflex.Fullscreen, Is.False);
            Assert.That(scope.Fullscreen, Is.True);
            Assert.That(WeaponModCatalog.Aim(_models[3], WeaponOptic.Standard).Fullscreen, Is.False);
            Assert.That(WeaponModCatalog.Aim(_models[3], WeaponOptic.Standard, true).Fullscreen, Is.True);
            Assert.That(WeaponModCatalog.Aim(_models[3], WeaponOptic.Prism).Fullscreen, Is.False);
        }

        [Test]
        public void DeadlineScopeIsHalfOfOrdinaryDropsAndDoesNotShareTheGlyphOrOpticRoll()
        {
            var roller = new WeaponLootRoll();
            int total = 0, scoped = 0, glyph = 0, scopedGlyph = 0;
            for (var depth = 1; depth <= 5; depth++)
            {
                for (var seed = 0; seed < 2048; seed++)
                {
                    var room = new RouteNode(6 + depth, depth, null, 2 + seed % 4, RoomReward.None);
                    var pair = roller.Roll(seed, room, _models);
                    var replay = seed % 29 == 0 ? roller.Roll(seed, room, _models) : null;
                    for (int i = 0; i < pair.Length; i++)
                    {
                        var item = pair[i];
                        if (item.Definition.Id != WeaponId.Deadline)
                        {
                            Assert.That(item.HasNativeDeadlineScope, Is.False);
                            continue;
                        }

                        total++;
                        if (item.HasNativeDeadlineScope) scoped++;
                        if (item.HasGlyph) glyph++;
                        if (item.HasNativeDeadlineScope && item.HasGlyph) scopedGlyph++;
                        Assert.That(item.Optic, Is.EqualTo(WeaponOptic.Standard));
                        Assert.That(item.AimProfile.Fullscreen, Is.EqualTo(item.HasNativeDeadlineScope));
                        foreach (var affix in item.Affixes)
                            Assert.That(WeaponModCatalog.Slot(affix.Kind), Is.Not.EqualTo(WeaponModSlot.Optic));
                        if (replay != null)
                        {
                            Assert.That(item.HasNativeDeadlineScope, Is.EqualTo(replay[i].HasNativeDeadlineScope));
                            Assert.That(item.HasGlyph, Is.EqualTo(replay[i].HasGlyph));
                            Assert.That(item.Affixes, Is.EqualTo(replay[i].Affixes));
                        }
                    }
                }
            }

            Assert.That(total, Is.GreaterThan(1900));
            Assert.That((float)scoped / total, Is.InRange(.47f, .53f));
            Assert.That((float)glyph / total, Is.InRange(.20f, .28f));
            Assert.That(Mathf.Abs((float)scopedGlyph / scoped - (float)(glyph - scopedGlyph) / (total - scoped)), Is.LessThan(.06f));
            TestContext.WriteLine($"DEADLINE {total}, scopes {scoped}, open sights {total - scoped}, GLYPH {glyph}, scoped GLYPH {scopedGlyph}");

            var customScope = roller.CreateSpecified(new System.Random(19), -27, _models[3], WeaponRarity.Epic, 1 << (int)WeaponModifier.ScopeSight);
            var customReflex = roller.CreateSpecified(new System.Random(19), -28, _models[3], WeaponRarity.Epic, 1 << (int)WeaponModifier.ReflexSight);
            var customStock = roller.CreateSpecified(new System.Random(19), -29, _models[3], WeaponRarity.Epic, 0);
            Assert.That(customScope.HasNativeDeadlineScope && customScope.AimProfile.Fullscreen, Is.True);
            Assert.That(customScope.Optic, Is.EqualTo(WeaponOptic.Scope));
            Assert.That(customReflex.HasNativeDeadlineScope || customReflex.AimProfile.Fullscreen, Is.False);
            Assert.That(customReflex.Optic, Is.EqualTo(WeaponOptic.Reflex));
            Assert.That(customStock.HasNativeDeadlineScope || customStock.AimProfile.Fullscreen, Is.False);
        }

        [Test]
        public void NewModelAmmoBalancesAndWatermarksDoNotAliasLegacyReserves()
        {
            var stock = new AmmoStock();
            var latest = new AmmoStock();
            var recorded = new AmmoStock();
            for (var index = 0; index < _models.Length; index++)
            {
                var id = _models[index].Id;
                stock.Add(id, 10 + index);
                latest.Add(id, 2 + index * 2);
                recorded.Add(id, 2 + index);
            }

            stock.Reconcile(latest, recorded);
            for (var index = 0; index < _models.Length; index++)
            {
                Assert.That(stock.Get(_models[index].Id), Is.EqualTo(10 + index * 2));
            }
        }

        [Test]
        public void SnapshottedTimerHasExactlyThreePulsesAndCanResumeFromAnEarlierTick()
        {
            var state = new WeaponModTimer(WeaponModEffects.ThermicInterval, WeaponModEffects.ThermicTicks);
            const float step = (float)TemporalTimeline.TickDuration;
            for (var tick = 0; tick < 40; tick++) Assert.That(state.Advance(step), Is.False);
            var before = state;
            Assert.That(state.Advance(step), Is.True);
            var pulses = 1;
            for (var tick = 0; tick < 200; tick++) if (state.Advance(step)) pulses++;
            Assert.That(pulses, Is.EqualTo(3));
            Assert.That(state.Active, Is.False);
            state = before;
            Assert.That(state.Advance(0f), Is.False);
            Assert.That(state.Advance(step), Is.True);
            Assert.That(state.Active, Is.True);
        }

        private static WeaponDefinition Model(WeaponId id, WeaponType type)
        {
            const BindingFlags privateFields = BindingFlags.Instance | BindingFlags.NonPublic;
            var model = ScriptableObject.CreateInstance<WeaponDefinition>();
            typeof(WeaponDefinition).GetField("_id", privateFields).SetValue(model, id);
            typeof(WeaponDefinition).GetField("_type", privateFields).SetValue(model, type);
            return model;
        }
    }
}
