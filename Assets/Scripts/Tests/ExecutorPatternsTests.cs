using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class ExecutorPatternsTests
    {
        [Test]
        public void RevisedHealthKeepsPhaseOneAndCutsEachLaterBudgetByAThird()
        {
            var tuning = ScriptableObject.CreateInstance<ExecutorTuning>();
            try
            {
                const float maximum = 4888f;
                Assert.That(tuning.NominalPhaseHealth(ExecutorPhase.Lockdown, maximum), Is.EqualTo(1466.4f).Within(.002f));
                Assert.That(tuning.NominalPhaseHealth(ExecutorPhase.Pursuit, maximum), Is.EqualTo(1140.5333f).Within(.002f));
                Assert.That(tuning.NominalPhaseHealth(ExecutorPhase.Overdrive, maximum), Is.EqualTo(760.3556f).Within(.002f));
                var pursuit = maximum * tuning.PursuitThreshold;
                var overdrive = maximum * tuning.OverdriveThreshold;
                Assert.That(tuning.FightDamageFraction(ExecutorPhase.Lockdown, pursuit, maximum),
                    Is.EqualTo(tuning.FightDamageFraction(ExecutorPhase.Pursuit, tuning.TransitionHealth(ExecutorPhase.Pursuit,pursuit,maximum), maximum)).Within(.00001f));
                Assert.That(tuning.FightDamageFraction(ExecutorPhase.Pursuit, overdrive, maximum),
                    Is.EqualTo(tuning.FightDamageFraction(ExecutorPhase.Overdrive, tuning.TransitionHealth(ExecutorPhase.Overdrive,overdrive,maximum), maximum)).Within(.00001f));
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void FloorRamFilterRejectsCombosAndPursuitInterceptionAndResumes()
        {
            var tuning = ScriptableObject.CreateInstance<ExecutorTuning>();
            try
            {
                var scheduler = new ExecutorAttackScheduler();
                for (uint seed = 1; seed <= 128; seed++)
                {
                    var overdrive = new ExecutorAttackScheduler.State
                        { Random = seed, Combo = ExecutorCombo.ChargeLaser, ComboStep = 0 };
                    Assert.That(ExecutorAttackScheduler.IsRoll(
                        scheduler.Select(ref overdrive, tuning, ExecutorPhase.Overdrive, 5f, 13f, false, false, 1f, 0, true)), Is.False);
                    var pursuit = new ExecutorAttackScheduler.State { Random = seed, Previous = ExecutorAttack.MechanicalPursuit };
                    var cooled = pursuit;
                    Assert.That(ExecutorAttackScheduler.IsRoll(
                        scheduler.Select(ref pursuit, tuning, ExecutorPhase.Pursuit, 5f, 13f, false, false, 1f, 0, true)), Is.False);
                    Assert.That(scheduler.Select(ref cooled, tuning, ExecutorPhase.Pursuit, 5f, 13f, false, false, 1f, 0),
                        Is.EqualTo(ExecutorAttack.MultiCharge));
                }
            }
            finally { Object.DestroyImmediate(tuning); }
        }

        [Test]
        public void PlateRollIsStableAndProducesBothChoices()
        {
            var chrono = 0;
            for (var seed = 0; seed < 256; seed++)
                for (var plate = 0; plate < 6; plate++)
                {
                    var wasChrono = EncounterLoot.ExecutorPlateChrono(seed, plate);
                    Assert.That(EncounterLoot.ExecutorPlateChrono(seed, plate), Is.EqualTo(wasChrono));
                    if (wasChrono) chrono++;
                }
            Assert.That(chrono, Is.InRange(600, 940));
        }

        [Test]
        public void ABeamCannotDoubleHitAcrossAnOldTimeBucketOrAtTheTurn()
        {
            var motion = new ExecutorAttackController.Motion();
            Assert.That(motion.BeamAvailable(0, .288f), Is.True);
            motion.RegisterBeamContact(0, .288f);
            var snapshot = motion;
            Assert.That(motion.BeamAvailable(0, .297f), Is.False);
            Assert.That(motion.BeamAvailable(0, .81f), Is.False);
            Assert.That(motion.BeamAvailable(1, .32f), Is.False);
            Assert.That(motion.BeamAvailable(1, .81f), Is.True);
            motion.RegisterBeamContact(1, .81f);
            Assert.That(motion.BeamAvailable(1, 1.63f), Is.False);
            Assert.That(snapshot.BeamAvailable(1, .81f), Is.True);
        }

        [Test]
        public void AllLaserPatternsSweepEvenDirectlyOverheadOrOnAWall()
        {
            foreach (var support in new[] { Vector3.up, Vector3.left, Vector3.down })
            {
                var heading = Quaternion.FromToRotation(Vector3.up, support);
                foreach (var direction in new[] { support, -support, heading * Vector3.forward, (support + Vector3.forward * .007f).normalized })
                {
                    for (var pattern = 0; pattern < 3; pattern++)
                    {
                        var axis = ExecutorAttackController.SweepAxis(direction, support, heading, pattern);
                        Assert.That(axis.magnitude, Is.EqualTo(1f).Within(.0001f));
                        var start = Quaternion.AngleAxis(-46f, axis) * direction;
                        var end = Quaternion.AngleAxis(46f, axis) * direction;
                        Assert.That(Vector3.Angle(start, end), Is.EqualTo(92f).Within(.01f));
                    }
                }
            }
        }

        [Test]
        public void ChargeTellHonoursLongerAuthoredValuesWithoutMutatingTheTuning()
        {
            var tuning = ScriptableObject.CreateInstance<ExecutorTuning>();
            try
            {
                foreach (var id in new[] { ExecutorAttack.RollingCharge, ExecutorAttack.MultiCharge, ExecutorAttack.RollingSlam })
                {
                    var index = (int)id - 1;
                    tuning.Attacks[index].Telegraph = .12f;
                    Assert.That(tuning.Settings(id).Telegraph, Is.EqualTo(tuning.ChargeTell));
                    Assert.That(tuning.Attacks[index].Telegraph, Is.EqualTo(.12f));
                    tuning.Attacks[index].Telegraph = .87f;
                    Assert.That(tuning.Settings(id).Telegraph, Is.EqualTo(.87f));
                }
            }
            finally
            {
                Object.DestroyImmediate(tuning);
            }
        }

        [Test]
        public void PressureRespondsToRunningLanesAndSurfacesRatherThanRemovingWarnings()
        {
            float Weight(ExecutorAttack attack, ExecutorPhase phase, float distance, bool elevated, bool rim, float speed)
                => ExecutorAttackScheduler.PressureWeight(attack, phase, distance, elevated, rim, speed, 0);
            Assert.That(Weight(ExecutorAttack.EnergyBombardment, ExecutorPhase.Lockdown, 14f, false, false, 8f),
                Is.GreaterThan(Weight(ExecutorAttack.EnergyBombardment, ExecutorPhase.Lockdown, 14f, false, false, 0f)));
            Assert.That(Weight(ExecutorAttack.GravityShockwave, ExecutorPhase.Lockdown, 6f, false, false, 0f),
                Is.GreaterThan(Weight(ExecutorAttack.GravityShockwave, ExecutorPhase.Lockdown, 16f, false, false, 0f)));
            Assert.That(Weight(ExecutorAttack.RollingCharge, ExecutorPhase.Pursuit, 14f, false, true, 0f), Is.Zero);
            Assert.That(Weight(ExecutorAttack.MechanicalPursuit, ExecutorPhase.Pursuit, 14f, false, true, 0f),
                Is.GreaterThan(Weight(ExecutorAttack.MechanicalPursuit, ExecutorPhase.Pursuit, 14f, false, false, 0f)));
            Assert.That(Weight(ExecutorAttack.ChainLeap, ExecutorPhase.Overdrive, 14f, true, false, 0f),
                Is.GreaterThan(Weight(ExecutorAttack.ChainLeap, ExecutorPhase.Overdrive, 14f, false, false, 0f)));
            Assert.That(Weight(ExecutorAttack.OverdriveBarrage, ExecutorPhase.Overdrive, 14f, false, true, 0f),
                Is.GreaterThan(Weight(ExecutorAttack.OverdriveBarrage, ExecutorPhase.Overdrive, 14f, false, false, 0f)));

            var tuning = ScriptableObject.CreateInstance<ExecutorTuning>();
            try
            {
                var scheduler = new ExecutorAttackScheduler();
                var state = new ExecutorAttackScheduler.State { Random = 42u, Previous = ExecutorAttack.MechanicalPursuit };
                var rimmed = state;
                Assert.That(scheduler.Select(ref state, tuning, ExecutorPhase.Pursuit, 3f, 13f, false, false, 2f, 0),
                    Is.EqualTo(ExecutorAttack.MultiCharge));
                Assert.That(tuning.Settings(ExecutorAttack.MultiCharge).Telegraph, Is.GreaterThanOrEqualTo(.41f));
                Assert.That(scheduler.Select(ref rimmed, tuning, ExecutorPhase.Pursuit, 3f, 13f, false, true, 2f, 0),
                    Is.Not.EqualTo(ExecutorAttack.MultiCharge));
            }
            finally
            {
                Object.DestroyImmediate(tuning);
            }
        }

        [Test]
        public void SeededCastsAvoidConsecutiveChargeLeapAndBarrageVariants()
        {
            var tuning = ScriptableObject.CreateInstance<ExecutorTuning>();
            try
            {
                var scheduler = new ExecutorAttackScheduler();
                var rimCombo = false;
                for (uint seed = 1; seed <= 64; seed++)
                {
                    var state = new ExecutorAttackScheduler.State { Random = seed };
                    for (var i = 0; i < 48; i++)
                    {
                        var clock = i * 2.6f;
                        var copy = state;
                        var chosen = scheduler.Select(ref state, tuning, ExecutorPhase.Overdrive, clock, 12f, i % 4 == 2, i % 4 == 0, i % 5 == 0 ? 8f : 2f, 0);
                        var replay = scheduler.Select(ref copy, tuning, ExecutorPhase.Overdrive, clock, 12f, i % 4 == 2, i % 4 == 0, i % 5 == 0 ? 8f : 2f, 0);
                        Assert.That(replay, Is.EqualTo(chosen));
                        Assert.That(ExecutorAttackScheduler.SamePattern(chosen, state.Previous), Is.False, $"Seed {seed}, cast {i}");
                        rimCombo |= state.Combo == ExecutorCombo.LeapOverheat;
                        state.Cooldowns.Set(chosen, clock + tuning.Settings(chosen).Cooldown);
                        state.Penultimate = state.Previous;
                        state.Previous = chosen;
                    }
                }
                Assert.That(rimCombo, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(tuning);
            }
        }
    }
}
