#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class WeaponModPlayTests
    {
        private const float Step = (float)TemporalTimeline.TickDuration;
        private TemporalDirector _director;
        private TemporalProjectileEmitter _pool;
        private SecurityEnemy _first;
        private SecurityEnemy _second;
        private WeaponModEffects Effects => _director.WeaponModEffects;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05A.1", LoadSceneMode.Single);
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _pool = _director.PlayerProjectiles;
            player.enabled = false;
            player.CameraRig.ReducedMotion = true;
            if (route.Current.State == EncounterState.Waiting)
            {
                var bounds = route.Current.CombatZone.bounds;
                player.PlaceAt(new Vector3(bounds.center.x, 0.89f, bounds.min.z + 0.55f), Quaternion.identity);
                Physics.SyncTransforms();
                _director.Advance(0d, default);
            }

            route.Current.DebugReleaseAll();
            Assert.That(route.Current.Enemies.Length, Is.GreaterThanOrEqualTo(2));
            _first = route.Current.Enemies[0];
            _second = route.Current.Enemies[1];
            for (var index = 0; index < route.Current.Enemies.Length; index++)
            {
                var enemy = route.Current.Enemies[index];
                enemy.SetEncounterReady(true);
                enemy.transform.position = new Vector3(index == 1 ? 2.8f : index * 36f, 130f, 0f);
                enemy.transform.rotation = Quaternion.identity;
            }

            Physics.SyncTransforms();
            _director.SealHistory();
        }

        [Test]
        public void ThermicAlsoDoublesTheCappedTick()
        {
            _first.ConfigureFieldOrder(FieldOrder.Standard);
            BreakPersonalShield(_first);
            var start = _first.Health.PreciseCurrent;
            var body = _first.Body.bounds.center;
            Effects.Contact(WeaponPayload.Thermic, .70f, _first, _first.Body, body, Vector3.back, Vector3.forward,
                100f, WeaponModTier.III);
            TickLedger(41);
            Assert.That(start - _first.Health.PreciseCurrent, Is.EqualTo(24f));
        }

        [Test]
        public void RepeatedThermicHitsDoNotStackAndRewardSelectionFreezesWorldTimers()
        {
            BreakPersonalShield(_first);
            var start = _first.Health.PreciseCurrent;
            var initial = 0;
            var pulses = 0;
            _director.WeaponModContact += cue =>
            {
                if (cue.Payload != WeaponPayload.Thermic) return;
                if (cue.Stage == WeaponModStage.Applied) initial++;
                if (cue.Stage == WeaponModStage.Tick) pulses++;
            };

            Apply(WeaponPayload.Thermic, 0.40f);
            Apply(WeaponPayload.Thermic, 0.45f);
            Assert.That(Effects.ActiveCount, Is.EqualTo(1));
            Assert.That(initial, Is.EqualTo(1));

            _director.SetRewardSelection(true);
            TickLedger(160);
            Assert.That(pulses, Is.Zero);
            Assert.That(_first.Health.PreciseCurrent, Is.EqualTo(start));
            _director.SetRewardSelection(false);

            TickLedger(140);
            Assert.That(pulses, Is.EqualTo(3));
            Assert.That(Effects.ActiveCount, Is.Zero);
            Assert.That(_first.Health.PreciseCurrent, Is.LessThan(start));
        }

        [Test]
        public void ArcDoesNotCrossOpaqueCoverAndFindsTheSameTargetOnceVisible()
        {
            BreakPersonalShield(_second);
            var source = _first.Body.bounds;
            var target = _second.Body.bounds;
            var center = (source.center + target.center) * 0.5f;
            var wall = new GameObject("Payload LOS — test wall");
            var cover = wall.AddComponent<BoxCollider>();
            cover.size = new Vector3(0.16f, 4f, 4f);
            wall.transform.position = center;
            Physics.SyncTransforms();
            var health = _second.Health.PreciseCurrent;
            var arcs = 0;
            _director.WeaponModContact += cue => { if (cue.Payload == WeaponPayload.Arc) arcs++; };

            try
            {
                Apply(WeaponPayload.Arc, 5f);
                Assert.That(_second.Health.PreciseCurrent, Is.EqualTo(health));
                Assert.That(arcs, Is.Zero);
                cover.enabled = false;
                Physics.SyncTransforms();
                Apply(WeaponPayload.Arc, 5f);
                Assert.That(_second.Health.PreciseCurrent, Is.LessThan(health));
                Assert.That(arcs, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void ArcVolleyUsesHalfOfResolvedPrimaryDamageAndNeverProcsFromTheRelay()
        {
            _first.ConfigureFieldOrder(FieldOrder.Armored);
            _second.ConfigureFieldOrder(FieldOrder.Standard);
            BreakPersonalShield(_first);
            BreakPersonalShield(_second);
            var body = _first.Body.bounds.center;
            var first = _first.Health.PreciseCurrent;
            var second = _second.Health.PreciseCurrent;
            var zaps = 0;
            _director.WeaponModContact += cue =>
            {
                if (cue.Payload == WeaponPayload.Arc && cue.Stage == WeaponModStage.Discharged) zaps++;
            };
            var shot = new ProjectileBallistics(WeaponId.Directive, 1, 0, 0f, 0f, 0f, 0f, 0f, 0f,
                payload: WeaponPayload.Arc, payloadStrength: 5f);
            Assert.That(_pool.TryLaunchVolley(new Ray(body - Vector3.forward * 3f, Vector3.forward),
                Vector3.up, Vector3.zero, 100f, 1f, 90f, .025f, 24f, Physics.DefaultRaycastLayers, false, false,
                shot, 1, 0f, 0f, 0f), Is.True);
            for (var index = 0; index < 14; index++) _pool.Simulate(Step);
            var dealt = first - _first.Health.PreciseCurrent;
            Assert.That(dealt, Is.Positive);
            Assert.That(second - _second.Health.PreciseCurrent, Is.EqualTo(Mathf.RoundToInt(dealt * .50f)));
            Assert.That(zaps, Is.EqualTo(1));
            _pool.Capture(2);
            _pool.Restore(2);
            for (var index = 0; index < 14; index++) _pool.Simulate(Step);
            Assert.That(zaps, Is.EqualTo(1), "Restoring spent projectiles cannot replay the discharge.");
        }

        [Test]
        public void ArcRoundsExtendsTheSameNativeRelayWithoutChangingExistingRetention()
        {
            var definition = Resources.Load<WeaponDefinition>("ARC Armory/ARC-07 Chain of Command");
            Assert.That(definition, Is.Not.Null);
            Assert.That(new WeaponLootRoll().Compatible(definition, WeaponModifier.ArcRounds), Is.True);
            Assert.That(ArcProfile.CommandLinkBudget(false), Is.EqualTo(2));
            Assert.That(ArcProfile.CommandLinkBudget(true), Is.EqualTo(3));
            Assert.That(ArcProfile.CommandRetention(0), Is.EqualTo(.62f));
            Assert.That(ArcProfile.CommandRetention(1), Is.EqualTo(.38f));
            Assert.That(ArcProfile.CommandRetention(2), Is.EqualTo(.62f * .38f).Within(.00001f));
        }

        [Test]
        public void ChillUsesWorldTimeForExpiryAndOneFiniteActionClock()
        {
            var remaining = .6f;
            Assert.That(SecurityEnemy.ChilledActionStep(.2f, ref remaining), Is.EqualTo(.104f).Within(.00001f));
            Assert.That(remaining, Is.EqualTo(.4f).Within(.00001f));
            Assert.That(SecurityEnemy.ChilledActionStep(.5f, ref remaining), Is.EqualTo(.308f).Within(.00001f));
            Assert.That(remaining, Is.Zero);
            Assert.That(SecurityEnemy.ChilledActionStep(.2f, ref remaining), Is.EqualTo(.2f));
        }

        [Test]
        public void ThermicResumesExactlyTheRemainingDoseAfterRewindAndDiesWithTheHost()
        {
            BreakPersonalShield(_first);
            var pulseCount = 0;
            _director.WeaponModContact += cue =>
            {
                if (cue.Payload == WeaponPayload.Thermic && cue.Stage == WeaponModStage.Tick) pulseCount++;
            };
            Apply(WeaponPayload.Thermic, .40f);
            Assert.That(Effects.ThermicRemaining(_first), Is.EqualTo(1.02f).Within(.0001f));
            TickLedger(41);
            Assert.That(pulseCount, Is.EqualTo(1));
            var timeAfterFirst = Effects.ThermicRemaining(_first);
            _first.Capture(2);
            Effects.Capture(2);
            TickLedger(100);
            Assert.That(pulseCount, Is.EqualTo(3));
            Assert.That(Effects.ThermicRemaining(_first), Is.Zero);
            var finalHealth = _first.Health.PreciseCurrent;

            _first.Restore(2);
            Effects.Restore(2);
            Assert.That(Effects.ThermicRemaining(_first), Is.EqualTo(timeAfterFirst).Within(.0001f));
            TickLedger(100);
            Assert.That(pulseCount, Is.EqualTo(5), "Only the restored branch's two unpaid ticks run.");
            Assert.That(_first.Health.PreciseCurrent, Is.EqualTo(finalHealth));

            Apply(WeaponPayload.Thermic, .40f);
            _director.DamageTarget(_first, _first.Body, 10000f, out _);
            Assert.That(_first.Health.Alive, Is.False);
            TickLedger(100);
            Assert.That(pulseCount, Is.EqualTo(5));
            Assert.That(Effects.ThermicRemaining(_first), Is.Zero);
        }

        [Test]
        public void EchoCapturesItsCountdownAndApplyingItTwiceStillFiresOnce()
        {
            var discharges = 0;
            _director.WeaponModContact += cue =>
            {
                if (cue.Payload == WeaponPayload.Echo && cue.Stage == WeaponModStage.Discharged) discharges++;
            };

            Apply(WeaponPayload.Echo, 2.8f);
            Apply(WeaponPayload.Echo, 3.2f);
            TickLedger(30);
            Effects.Capture(2);
            TickLedger(44);
            Assert.That(discharges, Is.Zero);
            TickLedger(1);
            Assert.That(discharges, Is.EqualTo(1));
            Assert.That(Effects.ActiveCount, Is.Zero);
            Effects.Restore(2);
            Assert.That(Effects.ActiveCount, Is.EqualTo(1));
            TickLedger(44);
            Assert.That(discharges, Is.EqualTo(1));
            TickLedger(1);
            Assert.That(discharges, Is.EqualTo(2));
        }

        [Test]
        public void RewindBeforeApplicationRemovesThePendingEchoAndBulletTimeUsesWorldSteps()
        {
            var discharges = 0;
            _director.WeaponModContact += cue =>
            {
                if (cue.Payload == WeaponPayload.Echo && cue.Stage == WeaponModStage.Discharged) discharges++;
            };
            TickDirector(12, TemporalMode.Normal);
            Apply(WeaponPayload.Echo, 2.7f);
            TickDirector(70, TemporalMode.BulletTime);
            Assert.That(_director.Mode, Is.EqualTo(TemporalMode.BulletTime));
            Assert.That(Effects.ActiveCount, Is.EqualTo(1));
            Assert.That(discharges, Is.Zero);
            TickDirector(45, TemporalMode.Override);
            Assert.That(Effects.ActiveCount, Is.Zero);
            TickDirector(120, TemporalMode.Normal);
            Assert.That(discharges, Is.Zero);
        }

        [Test]
        public void PrimaryPayloadReceivesItsDirectDamageTradeoffOnlyWhenTheBulletHits()
        {
            var point = _first.Body.bounds.center;
            var aim = new Ray(point - Vector3.right * 2f, Vector3.right);
            BreakPersonalShield(_first);
            var baseline = _first.Health.PreciseCurrent;
            LaunchAtEnemy(aim, WeaponPayload.None);
            var raw = baseline - _first.Health.PreciseCurrent;
            _first.Health.RestorePrecise(baseline);
            LaunchAtEnemy(aim, WeaponPayload.Stasis);
            var reduced = baseline - _first.Health.PreciseCurrent;
            Assert.That(raw, Is.Positive);
            Assert.That(raw, Is.EqualTo(20f));
            // SecurityEnemy quantizes incoming damage once, after the payload multiplier.
            Assert.That(reduced, Is.EqualTo(Mathf.RoundToInt(20f * 0.92f)));
            Assert.That(_first.ChillRemaining, Is.Positive);
        }

        [Test]
        public void PrimaryPayloadIsNotAppliedWhenAnAblativeShieldAbsorbsItsProjectile()
        {
            var shieldedRoom = Object.FindAnyObjectByType<SectorRoute>().Plan.At(1)[0];
            var reward = ((ICombatDamageable)_first).RewardId;
            var chosenSeed = 0;
            while (chosenSeed < 1024 && SecurityEnemy.RollEscalation(chosenSeed, shieldedRoom.Id, reward, 0xD6E8FEB9u) >= .19f)
            {
                chosenSeed++;
            }

            Assert.That(chosenSeed, Is.LessThan(1024));
            _first.ConfigureEscalation(shieldedRoom, chosenSeed);
            _first.Initialize(_director.WorldTimeline.Capacity);
            Physics.SyncTransforms();
            var before = _first.Health.PreciseCurrent;
            var shield = _first.EscalationShield;
            Assert.That(shield, Is.Positive, "The fixture uses the stock room shield roll.");
            var impacts = 0;
            _director.ProjectileHit += impact =>
            {
                if (impact.FromPlayer && impact.Shielded && impact.Damage.Absorbed)
                {
                    impacts++;
                }
            };
            var point = _first.Body.bounds.center;
            LaunchAtEnemy(new Ray(point - Vector3.right * 2f, Vector3.right), WeaponPayload.Stasis);
            Assert.That(impacts, Is.EqualTo(1));
            Assert.That(_first.EscalationShield, Is.LessThan(shield));
            Assert.That(_first.Health.PreciseCurrent, Is.EqualTo(before));
            Assert.That(_first.ChillRemaining, Is.Zero);
        }

        [Test]
        public void StatusMeshFollowsRealTimersAndRestoredOwnerInsteadOfGuessingFromAHit()
        {
            var player=Object.FindAnyObjectByType<PlaygroundPlayer>();
            player.PlaceAt(new Vector3(0f,130f,-6f),Quaternion.identity);
            Physics.SyncTransforms();
            BreakPersonalShield(_first);
            _first.Capture(1); Effects.Capture(1);
            _first.ApplyChill(1.3f);
            Apply(WeaponPayload.Thermic,.40f);
            _first.Capture(2); Effects.Capture(2);
            Effects.Present();
            var ink=Object.FindAnyObjectByType<AmmoStatusInk>();
            Assert.That(ink,Is.Not.Null);
            var draw=ink.GetComponent<MeshRenderer>();
            Assert.That(draw,Is.Not.Null);
            Assert.That(ink.VisibleOwners,Is.EqualTo(1));
            Assert.That(draw.enabled,Is.True);
            Assert.That(ink.VertexCount,Is.GreaterThan(80));
            Assert.That(_first.ChillInk,Is.EqualTo(WeaponPayload.Cryo));
            _first.Restore(1); Effects.Restore(1);
            Effects.Present();
            Assert.That(draw.enabled,Is.False);
            _first.Restore(2); Effects.Restore(2);
            _first.ApplyChill(1.75f,WeaponPayload.Stasis);
            Assert.That(_first.ChillInk,Is.EqualTo(WeaponPayload.Stasis));
            _first.ApplyChill(.20f,WeaponPayload.Cryo); // shorter dose cannot relabel a long real effect
            Assert.That(_first.ChillInk,Is.EqualTo(WeaponPayload.Stasis));
            Effects.Present();
            Assert.That(draw.enabled,Is.True);
            _director.DamageTarget(_first,_first.Body,10000f,out _);
            Effects.Present();
            Assert.That(draw.enabled,Is.False,"A death cannot leave a floating cage or flame.");
        }

        [TestCase(false)] [TestCase(true)]
        public void MixedStatusStampIsBoundedEvenIfEveryCandidateWouldBeVisible(bool reduced)
        {
            var host=new GameObject("Crowd status stamp QA");
            try
            {
                var ink=AmmoStatusInk.Create(host.transform);
                var view=new Ray(Vector3.zero,Vector3.forward);
                ink.Begin(view);
                for(int i=0;i<80;i++)
                    ink.Mark(new Vector3(i*.11f,0f,10f),Vector3.up,.70f,.45f,i,
                        i%2==0?WeaponPayload.Stasis:WeaponPayload.Cryo,1.3f,.65f,view,reduced);
                ink.Commit();
                Assert.That(ink.VisibleOwners,Is.EqualTo(AmmoStatusInk.MaximumOwners));
                Assert.That(ink.VertexCount,Is.LessThanOrEqualTo(AmmoStatusInk.MaximumOwners*AmmoStatusInk.VerticesPerOwnerLimit));
                Assert.That(host.GetComponentsInChildren<MeshRenderer>().Length,Is.EqualTo(1));
            }
            finally{Object.DestroyImmediate(host);}
        }

        [Test]
        public void RealMicroFanTractsHitOneExplosiveBudgetAndOnlyAuthoredPelletsHaveRankBanks()
        {
            _pool.ClearProjectiles();
            var cover=new GameObject("Transparent gameplay cover / physical pane");
            try
            {
                var physical=cover.AddComponent<BoxCollider>();
                physical.size=new Vector3(12f,4f,.20f);
                cover.transform.position=new Vector3(0f,150f,5f);
                Physics.SyncTransforms();
                var test=new ProjectileBallistics(WeaponId.Micromanagement,4,3,.74f,1f,0f,0f,0f,0f,
                   explosionRadius:1.55f,perkRicochets:3,adsPiercings:3,cornerOffice:true);
                var ray=new Ray(new Vector3(0f,150f,0f),Vector3.forward);
                var hot=0;
                _director.ProjectileHit+=i=>{if(i.FromPlayer && i.Explosion) hot++;};
                Assert.That(_pool.TryLaunchVolley(ray,Vector3.up,Vector3.zero,120f,.6f,19f,.03f,18f,
                    Physics.DefaultRaycastLayers,false,false,test,3,4.7f,0f,0f,8f),Is.True);
                for(int i=0;i<5;i++)
                {
                    Assert.That(_pool.TryReadProjectile(i,out var pierce,out var bank,out _,out _),Is.True);
                    Assert.That(pierce,Is.EqualTo(i<3?3:0));
                    Assert.That(bank,Is.EqualTo(i<3?3:0));
                }
                Assert.That(_pool.TryReadArc(0,out var arc,out var start,out _,out _,out _,out _),Is.True);
                Assert.That(arc,Is.EqualTo(ArcKind.Micro));
                _pool.Simulate(Step); // the independently clocked ordinary bolt pass
                Assert.That(_pool.TryReadArc(0,out _,out var afterLegacy,out _,out _,out _,out _),Is.True);
                Assert.That(afterLegacy.origin,Is.EqualTo(start.origin),"An ARC shot must not advance twice across the two clocks.");

                // This empty airborne lane has no actors. Use the complete live Director
                // path here to prove the world schedule actually advances native ARC flight.
                Assert.That(_director.CanDamageWorld,Is.True);
                _director.Advance(TemporalTimeline.TickDuration,default);
                Assert.That(_director.WorldSteps,Is.GreaterThan(0));
                Assert.That(_pool.TryReadArc(0,out _,out var afterWorld,out _,out _,out _,out _),Is.True);
                Assert.That(Vector3.Dot(afterWorld.origin-start.origin,Vector3.forward),Is.GreaterThan(0f));
                for(int i=1;i<12;i++)_director.Advance(TemporalTimeline.TickDuration,default);
                Assert.That(hot,Is.EqualTo(1),"One authored explosive per actual volley across the opaque physics of clear cover.");
            }
            finally{Object.DestroyImmediate(cover);}
        }

        [Test]
        public void MicroSplitterCannotMultiplyItsNativePoolAfterTheActualDistanceThreshold()
        {
            _pool.ClearProjectiles();
            var ray=new Ray(new Vector3(0f,157f,-6f),Vector3.forward);
            var shot=new ProjectileBallistics(WeaponId.Micromanagement,1,1,.74f,1f,0f,0f,0f,0f,
                splitDistance:1.2f,payload:WeaponPayload.Thermic,payloadStrength:.40f);
            for(int i=0;i<12;i++)Assert.That(_pool.TryLaunchVolley(ray,Vector3.up,Vector3.zero,45f,.85f,27f,.04f,14f,
                Physics.DefaultRaycastLayers,false,false,shot,3,2.1f,0f,0f),Is.True);
            Assert.That(_pool.ActiveCount,Is.EqualTo(36));
            for(int i=0;i<20;i++)_pool.SimulateArc(Step);
            Assert.That(_pool.TryReadProjectile(0,out _,out _,out _,out var distance),Is.True);
            Assert.That(distance,Is.GreaterThan(shot.SplitDistance),"Exercise actual travel beyond the trigger distance.");
            Assert.That(_pool.ActiveCount,Is.LessThanOrEqualTo(36),"No late ARC branch can exceed the atomic launch cap.");
        }

        [Test]
        public void ActualDelayedOvertimeCopyNeitherOwnsAdsBudgetNorAdditionalBanks()
        {
            _pool.ClearProjectiles();
            var shot=new ProjectileBallistics(WeaponId.Overtime,4,3,.7f,1f,0f,0f,0f,0f,perkRicochets:3,
                adsPiercings:3,cornerOffice:true,payload:WeaponPayload.Phase,payloadStrength:1f);
            var ray=new Ray(new Vector3(0f,157f,0f),Vector3.forward);
            Assert.That(_pool.TryLaunchVolley(ray,Vector3.up,Vector3.zero,65f,1f,40f,.03f,20f,
                Physics.DefaultRaycastLayers,false,false,shot,1,0f,0f,0f),Is.True);
            Assert.That(_pool.TryReadProjectile(0,out var primaryPass,out var primaryBank,out _,out _),Is.True);
            Assert.That(_pool.TryReadProjectile(1,out var delayedPass,out var delayedBank,out _,out _),Is.True);
            Assert.That(primaryPass,Is.EqualTo(4));
            Assert.That(primaryBank,Is.EqualTo(3));
            Assert.That(delayedPass,Is.Zero);
            Assert.That(delayedBank,Is.Zero);
        }

        [TestCase(true)] [TestCase(false)]
        public void BoundFuseCanPassOneValidBodyButDetonatesOnNextBodyOrPhysicalCover(bool pane)
        {
            BreakPersonalShield(_first);BreakPersonalShield(_second);
            _first.transform.position = new Vector3(0f,130f,0f);
            _second.transform.position = new Vector3(0f,130f,5f);
            Assert.That(_first.CanPassContactFuse,Is.True);
            var view=new GameObject("Fuse pass / transparent solid cover");
            try
            {
                if(pane)
                {
                    var collider=view.AddComponent<BoxCollider>();
                    collider.size=new Vector3(12f,4f,.24f);
                    view.transform.position=new Vector3(0f,130f,2.50f);
                }
                Physics.SyncTransforms();
                var ray=new Ray(_first.Body.bounds.center-Vector3.forward*3f,Vector3.forward);
                var shot=new ProjectileBallistics(WeaponId.Restructuring,1,1,.75f,1f,0f,0f,0f,0f,payload:WeaponPayload.Phase);
                int passes=0, bursts=0;
                var before=_second.Health.PreciseCurrent;
                _director.ProjectileHit+=i=>{if(i.Piercing&&i.FromPlayer&&i.Look==ProjectileFlightVisual.Form.ReformCharge)passes++;};
                _director.ArcCuePlayed+=Count; // actual native committed fuse event, not re-rendered from a tester.
                void Count(ArcCue cue, Vector3 pos){if(cue==ArcCue.RestructuringBurst)bursts++;}
                Assert.That(_pool.TryLaunchVolley(ray,Vector3.up,Vector3.zero,85f,1.5f,20f,.032f,85f,
                    Physics.DefaultRaycastLayers,false,false,shot,1,0f,0f,0f),Is.True);
                // Keep the two physical bodies at their authored fixture poses;
                // advance their incoming native rounds through the real world pass.
                Assert.That(_director.CanDamageWorld,Is.True);
                for(int i=0;i<36;i++)_pool.SimulateArc(Step);
                Assert.That(passes,Is.EqualTo(1));
                Assert.That(bursts,Is.EqualTo(1));
                Assert.That(pane?_second.Health.PreciseCurrent==before:_second.Health.PreciseCurrent<before,Is.True);
            }
            finally{Object.DestroyImmediate(view);}
        }

        [TestCase(true)] [TestCase(false)]
        public void FuseSatellitesArePhysicalButSplitOneBudgetAndMakeOnlyOneBlast(bool fan)
        {
            var ray=new Ray(new Vector3(0f,152f,0f),Vector3.forward);
            var shot=new ProjectileBallistics(WeaponId.Restructuring,1,0,.75f,1f,0f,0f,0f,0f,
                splitDistance:fan?0f:1.55f);
            var wall=new GameObject("Native fuse stop");
            try
            {
                var physical=wall.AddComponent<BoxCollider>();
                physical.size=new Vector3(12f,6f,.22f);
                wall.transform.position=ray.origin+Vector3.forward*7f;
                Physics.SyncTransforms();
                var bursts=0;
                _director.ArcCuePlayed+=Count;
                void Count(ArcCue cue,Vector3 at){if(cue==ArcCue.RestructuringBurst)bursts++;}
                Assert.That(_pool.TryLaunchVolley(ray,Vector3.up,Vector3.zero,85f,1.5f,20f,.035f,100f,
                    Physics.DefaultRaycastLayers,false,false,shot,1,0f,0f,0f,fan?7f:0f),Is.True);
                if(!fan)for(int i=0;i<4;i++)_pool.SimulateArc(Step);
                Assert.That(_pool.ActiveCount,Is.EqualTo(3));
                float sum=0f;
                for(int i=0;i<3;i++)
                {
                    Assert.That(_pool.TryReadProjectile(i,out var pierces,out var banks,out var damage,out _),Is.True);
                    Assert.That(pierces,Is.Zero);
                    Assert.That(banks,Is.Zero);
                    sum+=damage;
                }
                Assert.That(sum,Is.EqualTo(100f).Within(.0007f));
                for(int i=0;i<28;i++)_pool.SimulateArc(Step);
                Assert.That(bursts,Is.EqualTo(1));
            }
            finally{Object.DestroyImmediate(wall);}
        }

        private void BreakPersonalShield(SecurityEnemy enemy)
        {
            if (enemy.EscalationShield <= 0f)
            {
                return;
            }

            var baseline = enemy.Health.PreciseCurrent;
            var block = _director.DamageTarget(enemy, enemy.Body, enemy.EscalationShield, out _);
            Assert.That(block.Absorbed, Is.True);
            Assert.That(enemy.EscalationShield, Is.Zero);
            Assert.That(enemy.Health.PreciseCurrent, Is.EqualTo(baseline));
        }

        private void LaunchAtEnemy(Ray aim, WeaponPayload payload)
        {
            _pool.ClearProjectiles();
            var flight = new ProjectileBallistics(WeaponId.Directive, 1, 0, 0f, 0f, 0f, 0f, 0f, 0f,
                payload: payload, payloadStrength: 1.05f);
            Assert.That(_pool.TryLaunchVolley(aim, Vector3.up, Vector3.zero, 100f, 1f, 90f, 0.025f, 20f,
                Physics.DefaultRaycastLayers, false, false, flight, 1, 0f, 0f, 0f), Is.True);
            for (var index = 0; index < 8; index++)
            {
                _pool.Simulate(Step);
            }
        }

        [Test]
        public void PhaseAddsOneTargetToTheArmedProjectileNotItsTwin()
        {
            var aim = new Ray(new Vector3(0f, 160f, 0f), Vector3.forward);
            var ballistics = new ProjectileBallistics(WeaponId.Directive, 1, 0, 0.8f, 0f, 0f, 0f, 0f, 0f,
                payload: WeaponPayload.Phase, payloadStrength: 1f);
            Assert.That(_pool.TryLaunchVolley(aim, Vector3.up, Vector3.zero, 100f, 1f, 90f, 0.025f, 18f,
                Physics.DefaultRaycastLayers, false, false, ballistics, 1, 0f, 0.40f, 2.5f), Is.True);
            Assert.That(_pool.TryReadProjectile(0, out var primary, out _, out _, out _), Is.True);
            Assert.That(_pool.TryReadProjectile(1, out var twin, out _, out _, out _), Is.True);
            Assert.That(primary, Is.EqualTo(1));
            Assert.That(twin, Is.Zero);
        }

        private void Apply(WeaponPayload payload, float magnitude)
        {
            var surface = _first.Body.bounds;
            Effects.Contact(payload, magnitude, _first, _first.Body,
                surface.center + Vector3.right * surface.extents.x, Vector3.right, -Vector3.right, 25f);
        }

        private void TickLedger(int count)
        {
            for (var index = 0; index < count; index++) Effects.Simulate(Step);
        }

        private void TickDirector(int count, TemporalMode mode)
        {
            var keys = new TemporalSelection();
            if (mode != TemporalMode.Normal) keys.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, keys);
            for (var index = 0; index < count; index++) _director.Advance(TemporalTimeline.TickDuration, input);
        }
    }
}
#endif
