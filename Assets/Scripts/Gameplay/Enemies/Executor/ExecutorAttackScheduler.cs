using UnityEngine;

namespace Overtime
{
    internal sealed class ExecutorAttackScheduler
    {
        internal struct State
        {
            internal uint Random;
            internal ExecutorAttack Previous, Penultimate;
            internal ExecutorCombo Combo;
            internal int ComboStep;
            internal Cooldowns Cooldowns;
        }

        internal struct Cooldowns
        {
            private float _laser, _barrage, _shock, _bomb, _roll, _multi, _walk, _leap, _chain, _slam, _overdrive;

            internal float At(ExecutorAttack id) => id switch
            {
                ExecutorAttack.LaserSweep => _laser, ExecutorAttack.RadialBarrage => _barrage,
                ExecutorAttack.GravityShockwave => _shock, ExecutorAttack.EnergyBombardment => _bomb,
                ExecutorAttack.RollingCharge => _roll, ExecutorAttack.MultiCharge => _multi,
                ExecutorAttack.MechanicalPursuit => _walk, ExecutorAttack.CrushingLeap => _leap,
                ExecutorAttack.ChainLeap => _chain, ExecutorAttack.RollingSlam => _slam,
                ExecutorAttack.OverdriveBarrage => _overdrive, _ => 0
            };

            internal void Set(ExecutorAttack id, float until)
            {
                switch (id)
                {
                    case ExecutorAttack.LaserSweep: _laser = until; break;
                    case ExecutorAttack.RadialBarrage: _barrage = until; break;
                    case ExecutorAttack.GravityShockwave: _shock = until; break;
                    case ExecutorAttack.EnergyBombardment: _bomb = until; break;
                    case ExecutorAttack.RollingCharge: _roll = until; break;
                    case ExecutorAttack.MultiCharge: _multi = until; break;
                    case ExecutorAttack.MechanicalPursuit: _walk = until; break;
                    case ExecutorAttack.CrushingLeap: _leap = until; break;
                    case ExecutorAttack.ChainLeap: _chain = until; break;
                    case ExecutorAttack.RollingSlam: _slam = until; break;
                    case ExecutorAttack.OverdriveBarrage: _overdrive = until; break;
                }
            }
        }

        internal ExecutorAttack Select(ref State state, ExecutorTuning tuning, ExecutorPhase phase, float clock,
            float distance, bool elevated, bool atWall, float targetSpeed, int liveProjectiles, bool blockRolls = false)
        {
            if (state.Combo != ExecutorCombo.None)
            {
                var next = ComboAttack(state.Combo, state.ComboStep++);
                if (next != ExecutorAttack.None && (!blockRolls || !IsRoll(next)))
                {
                    return next;
                }

                state.Combo = ExecutorCombo.None;
            }

            // Convert an inward reposition into pursuit only if it really
            // opened a lane, and always enter the normal charge telegraph.
            if (!blockRolls && phase == ExecutorPhase.Pursuit && state.Previous == ExecutorAttack.MechanicalPursuit &&
                !atWall && distance >= 5f && !SamePattern(state.Penultimate, ExecutorAttack.RollingCharge))
            {
                var intercept = distance >= 11f && !elevated ? ExecutorAttack.MultiCharge : ExecutorAttack.RollingCharge;
                if (state.Cooldowns.At(intercept) <= clock) return intercept;
            }

            if (phase == ExecutorPhase.Overdrive && Next(ref state) < .58f && liveProjectiles < 55)
            {
                state.Combo = elevated ? ExecutorCombo.LaserReposition : atWall ? ExecutorCombo.LeapOverheat
                    : targetSpeed > 5f ? ExecutorCombo.BombardmentPursuit : distance > 9f ? ExecutorCombo.ChargeLaser : ExecutorCombo.LeapBarrage;
                var opener = ComboAttack(state.Combo, 0);
                if ((!blockRolls || !IsRoll(opener)) && !SamePattern(opener, state.Previous) && state.Cooldowns.At(opener) <= clock)
                {
                    state.ComboStep = 1;
                    return opener;
                }

                state.Combo = ExecutorCombo.None;
            }

            var selected = ExecutorAttack.None;
            var total = 0f;
            foreach (var profile in tuning.Attacks)
            {
                if (profile.MinimumPhase > (int)phase || (blockRolls && IsRoll(profile.Attack)) ||
                    SamePattern(profile.Attack, state.Previous) || state.Cooldowns.At(profile.Attack) > clock)
                {
                    continue;
                }

                var multiplier = PressureWeight(profile.Attack, phase, distance, elevated, atWall, targetSpeed, liveProjectiles);
                // Explicit multi-part attacks remain intact; discourage an A/B/A loop between casts.
                var weight = profile.Weight * multiplier * (SamePattern(profile.Attack, state.Penultimate) ? .32f : 1f);
                total += weight;
                if (weight > 0f && Next(ref state) * total < weight)
                {
                    selected = profile.Attack;
                }
            }

            return selected != ExecutorAttack.None ? selected : state.Previous == ExecutorAttack.LaserSweep ? ExecutorAttack.EnergyBombardment : ExecutorAttack.LaserSweep;
        }

        // Change the next decision, not the player's warning or recovery windows.
        // Lockdown catches camping and fast lateral escapes, Pursuit closes bad
        // lanes before rolling, and Overdrive keeps pressure on a changed surface.
        internal static float PressureWeight(ExecutorAttack attack, ExecutorPhase phase, float distance, bool elevated,
            bool atWall, float speed, int liveProjectiles) => attack switch
        {
            ExecutorAttack.LaserSweep => elevated ? 2.7f : speed < 2.4f && distance > 7f ? 2.1f : .90f,
            ExecutorAttack.EnergyBombardment => elevated ? 3.3f : speed > 5.2f ? 2.6f : distance > 12f ? 1.6f : .95f,
            ExecutorAttack.RollingCharge or ExecutorAttack.MultiCharge or ExecutorAttack.RollingSlam
                => atWall || (!elevated && distance < 3.8f) ? 0f
                    : phase == ExecutorPhase.Pursuit && distance > 8f
                        ? attack == ExecutorAttack.MultiCharge ? 3.1f : 2.7f
                        : elevated && phase == ExecutorPhase.Pursuit ? 1.65f : 1.85f,
            ExecutorAttack.MechanicalPursuit => atWall && phase == ExecutorPhase.Pursuit && !elevated ? 3f
                : distance > 9f ? 1.4f : .24f,
            ExecutorAttack.GravityShockwave => !elevated && distance < 9f ? 2.75f : !elevated && distance < 15f ? 1.45f : .25f,
            ExecutorAttack.RadialBarrage or ExecutorAttack.OverdriveBarrage => liveProjectiles > 60 ? 0f
                : attack == ExecutorAttack.OverdriveBarrage && atWall ? 2.7f : elevated ? 2f : 1.45f,
            ExecutorAttack.CrushingLeap or ExecutorAttack.ChainLeap => elevated ? 2.8f : atWall || distance < 7f ? 2.25f : 1.45f,
            _ => 1f
        };

        internal static bool SamePattern(ExecutorAttack a, ExecutorAttack b) => Family(a) == Family(b);
        internal static bool IsRoll(ExecutorAttack attack) => Family(attack) == ExecutorAttack.RollingCharge;

        private static ExecutorAttack Family(ExecutorAttack attack) => attack switch
        {
            ExecutorAttack.MultiCharge or ExecutorAttack.RollingSlam => ExecutorAttack.RollingCharge,
            ExecutorAttack.ChainLeap => ExecutorAttack.CrushingLeap,
            ExecutorAttack.OverdriveBarrage => ExecutorAttack.RadialBarrage,
            _ => attack
        };

        internal float Next(ref State state)
        {
            var value = state.Random;
            value ^= value << 13;
            value ^= value >> 17;
            value ^= value << 5;
            state.Random = value == 0 ? 1u : value;
            return (state.Random & 0x00ffffff) / 16777216f;
        }

        internal ExecutorAttack ComboAttack(ExecutorCombo combo, int part)
        {
            return (combo, part) switch
            {
                (ExecutorCombo.ChargeLaser, 0) => ExecutorAttack.RollingCharge,
                (ExecutorCombo.ChargeLaser, 1) => ExecutorAttack.LaserSweep,
                (ExecutorCombo.LeapBarrage, 0) => ExecutorAttack.CrushingLeap,
                (ExecutorCombo.LeapBarrage, 1) => ExecutorAttack.GravityShockwave,
                (ExecutorCombo.LeapBarrage, 2) => ExecutorAttack.RadialBarrage,
                (ExecutorCombo.BombardmentPursuit, 0) => ExecutorAttack.EnergyBombardment,
                (ExecutorCombo.BombardmentPursuit, 1) => ExecutorAttack.MechanicalPursuit,
                (ExecutorCombo.BombardmentPursuit, 2) => ExecutorAttack.RollingCharge,
                (ExecutorCombo.LeapOverheat, 0) => ExecutorAttack.ChainLeap,
                (ExecutorCombo.LeapOverheat, 1) => ExecutorAttack.OverdriveBarrage,
                (ExecutorCombo.LaserReposition, 0) => ExecutorAttack.LaserSweep,
                (ExecutorCombo.LaserReposition, 1) => ExecutorAttack.RadialBarrage,
                (ExecutorCombo.LaserReposition, 2) => ExecutorAttack.MechanicalPursuit,
                _ => ExecutorAttack.None
            };
        }
    }
}

