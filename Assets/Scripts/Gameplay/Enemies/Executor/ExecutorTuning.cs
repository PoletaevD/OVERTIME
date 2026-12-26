using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Overtime
{
    internal enum ExecutorPhase { Lockdown, Pursuit, Overdrive }
    internal enum ExecutorStage { Idle, Transition, Telegraph, Windup, Execution, Recovery, Collapse, Defeated, ServiceTransform, SurfacePurge }
    internal enum ExecutorSurface { Floor, Ceiling, Wall }
    internal enum ExecutorAttack { None, LaserSweep, RadialBarrage, GravityShockwave, EnergyBombardment, RollingCharge, MultiCharge, MechanicalPursuit, CrushingLeap, ChainLeap, RollingSlam, OverdriveBarrage }
    internal enum ExecutorCombo { None, ChargeLaser, LeapBarrage, BombardmentPursuit, LeapOverheat, LaserReposition }

    [Flags]
    internal enum ExecutorNodes
    {
        None = 0, Core = 1, Left = 2, Right = 4, Upper = 8, LowerLeft = 16, LowerRight = 32,
        Sides = Left | Right, Lower = LowerLeft | LowerRight, All = 63
    }

    [CreateAssetMenu(menuName = "OVERTIME/Executor Encounter Tuning")]
    internal sealed class ExecutorTuning : ScriptableObject
    {
        [Range(0.01f, 0.99f)] public float PursuitThreshold = 0.70f;
        [Range(0.01f, 0.99f)] public float OverdriveThreshold = 0.35f;
        [Range(.1f, 1f)] public float OverdriveHealthFactor = 2f / 3f;
        [Tooltip("Retain this fraction of the existing Pursuit phase damage budget.")]
        [Range(.1f, 1f)] public float PursuitBalanceFactor = 2f / 3f;
        [Tooltip("Retain this fraction of the already-discounted Overdrive phase budget.")]
        [Range(.1f, 1f)] public float OverdriveBalanceFactor = 2f / 3f;
        [Min(0.001f)] public float ArmorMultiplier = 0.02f;
        [Min(0.001f)] public float ExposedMultiplier = 1.5f;
        [FormerlySerializedAs("ActivationTime")] public float InitialPurgeGrace = 2.15f;
        public float TransitionTime = 2.1f;
        public float CollapseTime = 3.15f;
        public float Radius = 2.32f;
        public float RollAcceleration = 58f;
        [Range(0f, 1f)] public float RollLaunchFraction = .46f;
        [Tooltip("Minimum visible warning before rolling begins, excluding the fold windup (world seconds).")]
        [Min(0f)] public float ChargeTell = .41f;
        [Tooltip("Extra core time for dodging the final charge, in world seconds.")]
        [Min(0f)] public float CleanDodgeBonus = .16f;
        [Min(1)] public int RadialSpokes = 8;
        [Min(1)] public int OverdriveRadialSpokes = 10;
        [Min(1)] public int RadialFanSpokes = 3;
        [Min(1)] public int OverdriveFanSpokes = 5;
        [Min(1f)] public float BarrageFanSpacing = 6.8f;
        public float RollSpeed = 17f;
        public float OverdriveRollDistance = 49f;
        public float OverdriveBrakingDistance = 11f;
        public float OverdriveTurnRate = 34f;
        public float OverdriveRollSpeed = 20f;
        public float LeapHeight = 5.2f;
        public float WalkSpeed = 9.525f;
        public float KillEnergy = 35f;
        public int MaximumHealth = 4888;
        [Min(1f)] public float ArmorPlateHealth = 90f;
        [Min(0.001f)] public float BareMultiplier = 1f;
        [Min(0f)] public float WallImpactShake = 2.4f;
        [Min(0f)] public float LeapLandingShake = 2.6f;
        [Min(1f)] public float PurgeIntervalMin = 22f;
        [Min(1f)] public float PurgeIntervalMax = 29f;
        [Min(1f)] public float PurgeWarning = 4.2f;
        [Min(.05f)] public float PurgeBlast = .42f;
        [Min(0f)] public float PurgeSettle = .48f;
        [Min(.5f)] public float PurgeHot = 4.5f;
        [Min(.12f)] public float PurgeContactInterval = .80f;
        [Min(1)] public int PurgeContactDamage = 7;
        [Min(1f)] public float PurgeReach = 3f;
        [Min(1)] public int PurgeDamage = 38;
        [Tooltip("Allow the EX-01 arena cladding to shed and expose damaging ray banks. Surface Purge is independent.")]
        public bool EnableArenaPanelShedding;

        public PhaseSettings[] Phases =
        {
            new(0f, 0.045f, 1.4f, 1f, 2.7f),
            new(0f, 0.035f, 1.58f, 1.1f, 2.25f),
            new(0f, 0.025f, 1.76f, 1.25f, 1.85f)
        };

        public AttackSettings[] Attacks =
        {
            new(ExecutorAttack.LaserSweep, 0, 4, 0.44f, 0.67f, 1.093f, 0.12f, 4.8f, 24, 0.37f, 0, 0, ExecutorNodes.Core),
            new(ExecutorAttack.RadialBarrage, 0, 5, 0.36f, 0.43f, 1.36f, 0.11f, 3.65f, 14, 0.21f, 4, 19, ExecutorNodes.Sides),
            new(ExecutorAttack.GravityShockwave, 0, 3, 0.4f, 0.49f, 0.947f, 0.12f, 4.5f, 24, 0.65f, 1, 25, ExecutorNodes.Lower),
            new(ExecutorAttack.EnergyBombardment, 0, 4, 0.34f, 0.54f, 1.267f, 0.12f, 4.3f, 24, 2.5f, 5, 0, ExecutorNodes.Upper),
            new(ExecutorAttack.RollingCharge, 1, 7, 0.23f, 0.14f, 1.6f, 0.65f, 3.8f, 31, 1.8f, 1, 0, ExecutorNodes.Core),
            new(ExecutorAttack.MultiCharge, 1, 5, 0.23f, 0.13f, 1.6f, 0.65f, 5.7f, 28, 1.8f, 2, 0, ExecutorNodes.Core),
            new(ExecutorAttack.MechanicalPursuit, 1, 4, 0.09f, 0.09f, 0.873f, 0.11f, 2.6f, 0, 0f, 0, 0, ExecutorNodes.None),
            new(ExecutorAttack.CrushingLeap, 2, 6, 0.48f, 0.29f, 0.553f, 0.67f, 4f, 32, 3.3f, 1, 19, ExecutorNodes.Lower),
            new(ExecutorAttack.ChainLeap, 2, 5, 0.48f, 0.28f, 0.52f, 0.76f, 6.5f, 27, 3.1f, 3, 18, ExecutorNodes.Lower | ExecutorNodes.Core),
            new(ExecutorAttack.RollingSlam, 2, 7, 0.24f, 0.14f, 1.45f, 0.72f, 6.5f, 33, 2.1f, 1, 0, ExecutorNodes.Core),
            new(ExecutorAttack.OverdriveBarrage, 2, 6, 0.37f, 0.43f, 1.387f, 0.47f, 4.8f, 17, 0.22f, 4, 22, ExecutorNodes.Sides | ExecutorNodes.Upper)
        };

        internal float NominalPhaseHealth(ExecutorPhase phase, float maximum) => maximum * (phase switch
        {
            ExecutorPhase.Lockdown => 1f - PursuitThreshold,
            ExecutorPhase.Pursuit => (PursuitThreshold - OverdriveThreshold) * PursuitBalanceFactor,
            _ => OverdriveThreshold * OverdriveHealthFactor * OverdriveBalanceFactor
        });

        internal float TransitionHealth(ExecutorPhase phase, float current, float maximum) => phase switch
        {
            // Reserve the same threshold for the next phase; subtract only from Pursuit's budget.
            ExecutorPhase.Pursuit => Mathf.Max(0f, current - (maximum * (PursuitThreshold - OverdriveThreshold) -
                NominalPhaseHealth(ExecutorPhase.Pursuit, maximum))),
            ExecutorPhase.Overdrive => Mathf.Max(0f, current * OverdriveHealthFactor * OverdriveBalanceFactor),
            _ => current
        };

        // Reward thresholds follow actual progress through the active phases, not the
        // bookkeeping jump in raw health when a new phase starts.
        internal float FightDamageFraction(ExecutorPhase phase, float current, float maximum)
        {
            var first = NominalPhaseHealth(ExecutorPhase.Lockdown, maximum);
            var second = NominalPhaseHealth(ExecutorPhase.Pursuit, maximum);
            var third = NominalPhaseHealth(ExecutorPhase.Overdrive, maximum);
            var spent = phase switch
            {
                ExecutorPhase.Lockdown => Mathf.Clamp(maximum - current, 0f, first),
                ExecutorPhase.Pursuit => first + Mathf.Clamp(second - (current - maximum * OverdriveThreshold), 0f, second),
                _ => first + second + Mathf.Clamp(third - current, 0f, third)
            };
            return first + second + third > 0f ? spent / (first + second + third) : 0f;
        }

        internal ExecutorPhase PhaseFor(float fraction) => fraction <= OverdriveThreshold ? ExecutorPhase.Overdrive : fraction <= PursuitThreshold ? ExecutorPhase.Pursuit : ExecutorPhase.Lockdown;
        internal float Multiplier(bool exposed, bool bare) => exposed ? ExposedMultiplier : bare ? BareMultiplier : ArmorMultiplier;
        internal AttackSettings Settings(ExecutorAttack attack)
        {
            // Profile assets predate the lane warning. Apply a floor to the value copy, never mutate an asset during play.
            var profile = Attacks[(int)attack - 1];
            if (attack is ExecutorAttack.RollingCharge or ExecutorAttack.MultiCharge or ExecutorAttack.RollingSlam)
                profile.Telegraph = Mathf.Max(profile.Telegraph, ChargeTell);
            return profile;
        }

        [Serializable]
        internal struct PhaseSettings
        {
            public float PauseMin, PauseMax, WindupSpeed, ProjectileSpeed, Vulnerability;

            internal PhaseSettings(float pauseMin, float pauseMax, float windup, float projectile, float vulnerability)
            {
                PauseMin = pauseMin;
                PauseMax = pauseMax;
                WindupSpeed = windup;
                ProjectileSpeed = projectile;
                Vulnerability = vulnerability;
            }
        }

        [Serializable]
        internal struct AttackSettings
        {
            public ExecutorAttack Attack;
            public int MinimumPhase;
            public float Weight, Telegraph, Windup, Execution, Recovery, Cooldown;
            public int Damage;
            public float Radius;
            public int Count;
            public float Speed;
            public ExecutorNodes Nodes;

            internal AttackSettings(ExecutorAttack attack, int phase, float weight, float telegraph, float windup, float execution, float recovery,
                float cooldown, int damage, float radius, int count, float speed, ExecutorNodes nodes)
            {
                Attack = attack;
                MinimumPhase = phase;
                Weight = weight;
                Telegraph = telegraph;
                Windup = windup;
                Execution = execution;
                Recovery = recovery;
                Cooldown = cooldown;
                Damage = damage;
                Radius = radius;
                Count = count;
                Speed = speed;
                Nodes = nodes;
            }
        }
    }
}

