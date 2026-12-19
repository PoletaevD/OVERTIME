using System;
using UnityEngine;

namespace Overtime
{
    internal readonly struct DeadAirAttackCue
    {
        internal readonly long Token;
        internal readonly DeadAirThreat Kind;
        internal readonly double Warning, Launch;
        internal DeadAirAttackCue(long token, DeadAirThreat kind, double warning, double launch)
        {
            Token = token; Kind = kind; Warning = warning; Launch = launch;
        }
    }

    // Positions in native beats. Sections can use offbeats without time-stretching
    // Vibrant Pulse or shifting the player's independent qualifying shot grid.
    internal static class DeadAirHazardPhrases
    {
        private readonly struct Step
        {
            internal readonly DeadAirThreat Kind;
            internal readonly double Warn, Launch;
            internal Step(DeadAirThreat kind, double warn, double launch) { Kind = kind; Warn = warn; Launch = launch; }
        }

        private static readonly Step[] s_carrier =
        {
            new(DeadAirThreat.Note, 9d, 11d), new(DeadAirThreat.Echo, 16.5d, 19d)
        };
        private static readonly Step[] s_blackout =
        {
            new(DeadAirThreat.Bass, 9d, 11.25d), new(DeadAirThreat.Sector, 18.5d, 21d)
        };
        private static readonly Step[] s_reprise =
        {
            new(DeadAirThreat.Reverse, 9d, 11.5d), new(DeadAirThreat.Note, 14.25d, 16.5d)
        };

        internal static bool TryRead(DeadAirPhase phase, double time, out DeadAirAttackCue cue)
        {
            cue = default;
            if (time < 0d || !double.IsFinite(time)) return false;
            var steps = phase == DeadAirPhase.Carrier ? s_carrier : phase == DeadAirPhase.Blackout ? s_blackout : s_reprise;
            var period = phase == DeadAirPhase.Reprise ? 14d : 16d;
            var sec = DeadAirBeatGrid.SecondsPerBeat(phase);
            var beat = time / sec;
            var loop = (long)Math.Floor((beat - steps[0].Warn + 1e-10d) / period);
            if (loop < 0) return false;
            for (var i = steps.Length - 1; i >= 0; --i)
            {
                var step = steps[i];
                var start = (loop * period + step.Warn) * sec;
                if (time + 1e-9d < start) continue;
                cue = new DeadAirAttackCue(loop * steps.Length + i, step.Kind, start, (loop * period + step.Launch) * sec);
                return true;
            }
            return false;
        }

        internal static bool ProtectEncoreEntries(DeadAirPhase phase, double time)
        {
            if (phase != DeadAirPhase.Reprise) return false;
            var beat = time / DeadAirBeatGrid.SecondsPerBeat(phase) % DeadAirSpiderMarch.Period;
            return beat >= 4d && beat <= 8.6d;
        }
    }

    internal static class DeadAirCounterplay
    {
        internal const float EchoObserve = .22f, EchoStrike = .99f, EchoRecovery = .42f, EchoRadius = 1.65f;
        internal const float SectorStart = .09f, SectorEnd = .53f, SectorTurn = 12f;
        internal const float ReverseOut = .60f, ReverseHold = .30f, ReverseIn = .66f, ReverseMax = 12.5f, ReverseTurn = 14f;
        internal const float WaveBloom = .32f;
        internal static float ReverseFinish => ReverseOut + ReverseHold + ReverseIn;

        internal static Vector3 SnapEcho(Vector3 radial, Vector3 velocity, float bodyRadius)
        {
            var tangent = Vector3.ProjectOnPlane(velocity, radial);
            var distance = Mathf.Min(6.7f, tangent.magnitude * .69f);
            if (distance < .45f) return radial;
            return DeadAirThreatRules.OnRing(radial, tangent.normalized, distance / bodyRadius, 0f);
        }

        internal static bool EchoTouches(in DeadAirThreatFrame frame, float oldAge, Vector3 radial)
        {
            return frame.Echo.sqrMagnitude > .5f && oldAge < EchoStrike && frame.Age >= EchoStrike &&
                Vector3.Dot(frame.Echo, radial) >= Mathf.Cos(EchoRadius / DeadAirThreatRules.RadiusOf(frame));
        }

        internal static Vector3 GapAt(in DeadAirThreatFrame frame, float age)
        {
            var sign = frame.Token % 2 == 0 ? 1f : -1f;
            if (frame.Kind == DeadAirThreat.Sector)
            {
                var t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SectorStart, SectorEnd, age));
                return Quaternion.AngleAxis(sign * Mathf.Lerp(-SectorTurn, SectorTurn, t), frame.Pole) * frame.Gap;
            }
            if (frame.Kind == DeadAirThreat.Reverse)
            {
                var t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ReverseOut, ReverseOut + ReverseHold, age));
                return Quaternion.AngleAxis(sign * ReverseTurn * t, frame.Pole) * frame.Gap;
            }
            return frame.Gap;
        }

        internal static bool InGap(Vector3 pole, Vector3 gap, Vector3 radial, float halfAngle = DeadAirThreatRules.GapHalfAngle)
        {
            var flat = Vector3.ProjectOnPlane(radial, pole).normalized;
            return Mathf.Abs(Vector3.Dot(flat, gap)) >= Mathf.Cos(halfAngle * Mathf.Deg2Rad);
        }

        internal static bool SectorTouches(in DeadAirThreatFrame frame, Vector3 radial)
        {
            if (frame.Age < SectorStart || frame.Age > SectorEnd) return false;
            var at = Mathf.Acos(Mathf.Clamp(Vector3.Dot(frame.Pole, radial), -1f, 1f)) * DeadAirThreatRules.RadiusOf(frame);
            return at >= 1.65f && at <= 9.15f && !InGap(frame.Pole, GapAt(frame, frame.Age), radial);
        }

        internal static float ReverseDistance(float age)
        {
            if (age <= ReverseOut)
                return Mathf.Lerp(DeadAirThreatRules.WaveStart, ReverseMax, age / ReverseOut);
            if (age < ReverseOut + ReverseHold) return ReverseMax;
            return Mathf.Lerp(ReverseMax, DeadAirThreatRules.WaveStart, (age - ReverseOut - ReverseHold) / ReverseIn);
        }

        internal static bool ReverseTouches(in DeadAirThreatFrame frame, float before, Vector3 radial, out int direction)
        {
            direction = frame.Age >= ReverseOut + ReverseHold ? 1 : 0;
            if (frame.Age > ReverseFinish || frame.Age > ReverseOut && direction == 0) return false;
            var from = ReverseDistance(before);
            var to = ReverseDistance(frame.Age);
            var foot = Mathf.Acos(Mathf.Clamp(Vector3.Dot(frame.Pole, radial), -1f, 1f)) * DeadAirThreatRules.RadiusOf(frame);
            return foot >= Mathf.Min(from, to) - .42f && foot <= Mathf.Max(from, to) + .42f &&
                !InGap(frame.Pole, GapAt(frame, frame.Age), radial);
        }

        // Stable in radial gravity and when the far side is above/below the player.
        internal static Vector3 ShellIntersection(Vector3 from, Vector3 toward, Vector3 center, float radius)
        {
            var direction = (toward - from).normalized;
            if (direction.sqrMagnitude < .8f) return toward;
            var delta = from - center;
            var b = Vector3.Dot(delta, direction);
            var clearance = radius * radius - delta.sqrMagnitude;
            var distance = -b + Mathf.Sqrt(Mathf.Max(0f, b * b + clearance));
            return from + direction * distance;
        }
    }
}
