using System;
using UnityEngine;

namespace Overtime
{
    internal enum DeadAirStageMove { None, Scrape, Amps, Shelter }

    internal readonly struct DeadAirStageWord
    {
        internal readonly DeadAirStageMove Kind;
        internal readonly long Token;
        internal readonly double Warning, Commit;
        internal DeadAirStageWord(DeadAirStageMove kind, long token, double warning, double commit)
        { Kind = kind; Token = token; Warning = warning; Commit = commit; }
    }

    // Additive score, expressed in the exact existing native beats. Existing attack
    // families keep their introductions. Only overlapping repeat slots yield.
    internal static class DeadAirStageWords
    {
        private readonly struct Step
        {
            internal readonly DeadAirStageMove Kind;
            internal readonly double Warn, Commit, Period;
            internal Step(DeadAirStageMove kind, double warn, double commit, double period)
            { Kind = kind; Warn = warn; Commit = commit; Period = period; }
        }

        private static readonly Step[] s_carrier = { new(DeadAirStageMove.Scrape, 13d, 15d, 16d) };
        private static readonly Step[] s_blackout =
        {
            new(DeadAirStageMove.Scrape, 4.25d, 6.25d, 0d),
            new(DeadAirStageMove.Amps, 13.5d, 17.5d, 16d),
            new(DeadAirStageMove.Scrape, 22.25d, 24d, 16d)
        };
        private static readonly Step[] s_reprise =
        {
            new(DeadAirStageMove.Shelter, .5d, 3.25d, 42d),
            new(DeadAirStageMove.Scrape, 23d, 25.25d, 42d),
            new(DeadAirStageMove.Amps, 26.4d, 30.75d, 42d)
        };

        internal static bool TryRead(DeadAirPhase phase, double time, out DeadAirStageWord word)
        {
            word = default;
            if (time < 0d || !double.IsFinite(time)) return false;
            var entries = phase == DeadAirPhase.Carrier ? s_carrier : phase == DeadAirPhase.Blackout ? s_blackout : s_reprise;
            var seconds = DeadAirBeatGrid.SecondsPerBeat(phase);
            var beat = time / seconds;
            var latest = double.NegativeInfinity;
            foreach (var e in entries)
            {
                if (beat + 1e-8d < e.Warn) continue;
                var loop = e.Period > 0d ? Math.Max(0d, Math.Floor((beat - e.Warn + 1e-8d) / e.Period)) : 0d;
                var start = e.Warn + loop * e.Period;
                var commit = e.Commit + loop * e.Period;
                if (start <= latest || time > commit * seconds + .16d) continue;
                latest = start;
                word = new DeadAirStageWord(e.Kind, (long)Math.Round(start * 100d), start * seconds, commit * seconds);
            }
            return word.Kind != DeadAirStageMove.None;
        }

        internal static bool Reserves(DeadAirPhase phase, double warning)
        {
            // Reserve repeats that would have already begun by the next opening
            // pressure booth / lunge; actual active world history is checked separately.
            return TryRead(phase, warning + .18d, out var slot) && warning >= slot.Warning - .18001d;
        }
    }

    internal struct DeadAirStageFrame
    {
        internal int Generation;
        internal long Token;
        internal DeadAirStageMove Kind;
        internal Vector3 Radial, Along, Side;
        internal float Radius, Age;
        internal byte Silenced;
        internal DeadAirAmpWave WaveA, WaveB; // world-history payload for the orbit rig
    }

    internal static class DeadAirStageShape
    {
        internal const float ScrapeBegin = .184f, ScrapeEnd = .515f, ScrapeRest = .715f;
        internal const float ScrapeHalf = 1.15f, ScrapeForward = 3.05f, DiveRadius = DeadAirFlight.MaxRootRadius - .90f;
        internal const float AmpRadius = .64f, AmpSwing = 2.85f, AmpFoot = 1.25f, AmpDanger = 1.66f;
        internal const float AmpImpact = .195f, AmpRest = .38f, ShelterImpact = .086f, ShelterRest = .36f;
        internal const float ShelterDistance = 3.74f, ShelterSafe = 2.08f;
        internal static float Duration(DeadAirStageMove kind) => kind switch
        { DeadAirStageMove.Scrape => ScrapeRest, DeadAirStageMove.Amps => AmpRest, _ => ShelterRest };
        internal static float DamageEnd(DeadAirStageMove kind) => kind switch
        { DeadAirStageMove.Scrape => ScrapeEnd, DeadAirStageMove.Amps => AmpImpact, _ => ShelterImpact };

        internal static Vector3 Along(Vector3 radial, Vector3 tangent, float metres, float radius)
            => DeadAirThreatRules.OnRing(radial, tangent, metres / radius, 0f);

        internal static Vector3 ScrapeDirection(in DeadAirStageFrame frame, float age)
        {
            var half = Mathf.InverseLerp(ScrapeBegin, ScrapeEnd, age);
            return Along(frame.Radial, frame.Along, Mathf.Lerp(-ScrapeForward, ScrapeForward, half), frame.Radius);
        }

        internal static Vector3 FlightDisplacement(in DeadAirStageFrame frame, float age, Vector3 baseFromCenter)
        {
            if (frame.Kind != DeadAirStageMove.Scrape) return baseFromCenter;
            var settling = age < ScrapeBegin
                ? Mathf.SmoothStep(0f, 1f, age / ScrapeBegin)
                : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ScrapeEnd, ScrapeRest, age));
            var tip = ScrapeDirection(frame, age) * DiveRadius;
            // Do not cut through the sphere centre to reach a distant warning.
            // Art lunges toward the projected scrape, whose surface footprint owns contact.
            var heading = Vector3.RotateTowards(baseFromCenter.normalized, tip.normalized, .31f * settling, 0f);
            return heading * Mathf.Lerp(baseFromCenter.magnitude, DiveRadius, settling);
        }

        internal static bool ScrapeTouches(in DeadAirStageFrame frame, float prev, Vector3 radial)
        {
            if (frame.Age < ScrapeBegin || prev > ScrapeEnd) return false;
            var a = ScrapeDirection(frame, prev) * frame.Radius;
            var b = ScrapeDirection(frame, frame.Age) * frame.Radius;
            var axis = b - a;
            var p = radial * frame.Radius - a;
            var side = p - axis * Mathf.Clamp01(Vector3.Dot(p, axis) / Mathf.Max(1e-6f, axis.sqrMagnitude));
            return side.sqrMagnitude <= ScrapeHalf * ScrapeHalf;
        }

        internal static Vector3 Shelter(in DeadAirStageFrame frame, int lane)
            => Along(frame.Radial, frame.Side, ShelterDistance * (lane == 0 ? -1f : 1f), frame.Radius);
        internal static Vector3 AmpFootprint(in DeadAirStageFrame frame, int lane)
            => Along(frame.Radial, frame.Side, AmpFoot * (lane == 0 ? -1f : 1f), frame.Radius);
        internal static Vector3 AmpPosition(in DeadAirStageFrame frame, int lane)
            => frame.Radial * (frame.Radius - 5.2f) + frame.Along * 1.35f + frame.Side * (lane == 0 ? -AmpSwing : AmpSwing);

        internal static bool Within(Vector3 marker, Vector3 radial, float metres, float radius)
            => Vector3.Dot(marker, radial) >= Mathf.Cos(metres / radius);

        internal static bool Protected(in DeadAirStageFrame frame, Vector3 radial) =>
            Within(Shelter(frame, 0), radial, ShelterSafe, frame.Radius) ||
            Within(Shelter(frame, 1), radial, ShelterSafe, frame.Radius);

        internal static bool TryAmpDistance(Ray aim, Vector3 center, out float distance)
        {
            var delta = center - aim.origin;
            var along = Vector3.Dot(delta, aim.direction);
            var side = (delta - aim.direction * along).sqrMagnitude;
            if (along <= .30f || side > AmpRadius * AmpRadius)
            {
                distance = float.PositiveInfinity;
                return false;
            }
            distance = Mathf.Max(.301f, along - Mathf.Sqrt(Mathf.Max(0f, AmpRadius * AmpRadius - side)));
            return true;
        }
    }
}
