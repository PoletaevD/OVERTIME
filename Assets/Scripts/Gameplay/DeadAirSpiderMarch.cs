using UnityEngine;

namespace Overtime
{
    internal static class DeadAirSpiderMarch
    {
        internal const int Cap = 2, Intro = 4, Lead = 2, Period = 14;
        internal const float Delay = .6f, Span = 5.4f, Clearance = WallCrawlerNavigation.Clearance;

        internal static long At(double seconds) => DeadAirBeatGrid.At(seconds, DeadAirPhase.Reprise);
        internal static double Time(long beat) => DeadAirBeatGrid.Time(beat, DeadAirPhase.Reprise);

        internal static bool Phrase(double seconds, out long token, out double warn, out double spawn)
        {
            var beat = At(seconds);
            token = (beat - Intro) / Period;
            warn = Time(Intro + token * Period);
            spawn = warn + Time(Lead);
            return beat >= Intro;
        }

        internal static Vector3 Port(int lane, long phrase, int bank)
        {
            var side = lane == 0 ? -1f : 1f;
            var z = bank == 0 ? .50f : .155f;
            var x = bank == 0 ? .48f : .66f;
            var direction = new Vector3(x * side, -.74f, z).normalized;
            var turn = ((phrase % 3) - 1) * 13f;
            return Quaternion.AngleAxis(turn, Vector3.up) * direction;
        }

        internal static Vector3 Walk(Vector3 at, float radius, float age, int lane)
        {
            var forward = GravityFrame.Tangent(Vector3.forward, at);
            var side = Vector3.Cross(at, forward);
            var beat = Mathf.Clamp(age / Delay, 0f, Span / Delay);
            // Four steps out, one dance-and-turn bar, four back into the port.
            var metres = 2.92f * Mathf.Min(Mathf.SmoothStep(0f, 1f, beat / 4f), Mathf.SmoothStep(0f, 1f, (9f - beat) / 4f));
            var step = Mathf.Sin(age / Delay * Mathf.PI) * .17f;
            var palm = lane == 0 ? -1f : 1f;
            var along = forward * metres + side * step * palm;
            var turn = Quaternion.AngleAxis(along.magnitude / radius * Mathf.Rad2Deg,
                Vector3.Cross(at, along.sqrMagnitude > .00001f ? along : forward));
            return turn * at;
        }

        internal static bool SafePort(Vector3 worldRadial, Vector3 playerRadial, Vector3 ingressDown, float radius)
        {
            return Vector3.Dot(worldRadial, playerRadial) < Mathf.Cos(4.5f / radius) &&
                   Vector3.Dot(worldRadial, ingressDown) < Mathf.Cos(7f / radius);
        }
    }

    internal struct DeadAirSpiderFormation
    {
        internal int Generation;
        internal long Token;
        internal Vector3 First, Second;
        internal float Age, FadeFirst, FadeSecond;
        internal int HpFirst, HpSecond;
    }
}
