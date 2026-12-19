using UnityEngine;

namespace Overtime
{
    internal static class DeadAirCrowdRules
    {
        internal const int Count = 16, MaxLive = 4;
        internal const float Warning = .62f, Strike = .095f, Refractory = 1.36f;
        internal const float AttackRange = 1.63f, ContactRange = 1.15f;
        internal const float HitRadius = .51f, HitHeight = .91f;
        private static readonly int[] s_blackout = { 0, 7, 12 };
        private static readonly int[] s_reprise = { 3, 8, 13, 5 };
        private static readonly int[] s_blackoutLater = { 2, 10, 14 };
        private static readonly int[] s_repriseLater = { 4, 11, 15, 6 };
        internal const double CycleBeats = 28d, RetireBeats = 17d;
        private static readonly double[] s_blackoutBeat = { 2.5d, 5.6d, 8.7d };
        private static readonly double[] s_repriseBeat = { 3.85d, 9.2d, 14.8d, 22.7d };

        internal static Vector3 Port(int index)
        {
            var level = index < 6 ? 0 : index < 12 ? 1 : 2;
            var height = level == 0 ? -.51f : level == 1 ? .065f : .64f;
            var slots = level == 2 ? 4 : 6;
            var offset = level == 0 ? .21f : level == 1 ? .75f : .52f;
            var alpha = ((index - (level == 0 ? 0 : level == 1 ? 6 : 12)) / (float)slots) * 2f * Mathf.PI + offset;
            var swing = Mathf.Sqrt(1f - height * height);
            return new Vector3(Mathf.Cos(alpha) * swing, height, Mathf.Sin(alpha) * swing);
        }

        internal static int Reserved(DeadAirPhase phase, int slot, int cycle = 0) => phase switch
        {
            DeadAirPhase.Blackout when slot < s_blackout.Length => (cycle % 2 == 0 ? s_blackout : s_blackoutLater)[slot],
            DeadAirPhase.Reprise when slot < s_reprise.Length => (cycle % 2 == 0 ? s_reprise : s_repriseLater)[slot],
            _ => -1
        };

        internal static double WakeTime(DeadAirPhase phase, int slot, int cycle = 0)
        {
            if (Reserved(phase, slot) < 0) return double.PositiveInfinity;
            var beat = phase == DeadAirPhase.Blackout ? s_blackoutBeat[slot] : s_repriseBeat[slot];
            return (beat + CycleBeats * cycle) * DeadAirBeatGrid.SecondsPerBeat(phase);
        }

        internal static float Speed(DeadAirPhase phase) => phase == DeadAirPhase.Reprise ? 2.45f : 1.82f;

        internal static Vector3 StepAlongShell(Vector3 radial, Vector3 goal, float metres, float radius)
        {
            var forward = Vector3.ProjectOnPlane(goal, radial);
            var angle = Mathf.Atan2(forward.magnitude, Vector3.Dot(goal, radial));
            if (angle < 1e-5f || metres <= 0f) return radial;
            if (forward.sqrMagnitude < 1e-6f)
                forward = GravityFrame.Tangent(Vector3.forward, radial);
            return DeadAirThreatRules.OnRing(radial, forward.normalized, Mathf.Min(angle, metres / radius), 0f).normalized;
        }

        internal static float Distance(Vector3 from, Vector3 to, float radius) =>
            Mathf.Atan2(Vector3.Cross(from, to).magnitude, Vector3.Dot(from, to)) * radius;

        internal static bool RayHits(Ray aim, Vector3 capsule, out float contact)
        {
            var offset = capsule - aim.origin;
            var ahead = Vector3.Dot(offset, aim.direction);
            var side = (offset - ahead * aim.direction).sqrMagnitude;
            if (ahead <= .3f || side > HitRadius * HitRadius)
            {
                contact = float.PositiveInfinity;
                return false;
            }
            contact = Mathf.Max(.301f, ahead - Mathf.Sqrt(HitRadius * HitRadius - side));
            return true;
        }
    }

    internal enum DeadAirDancerMood : byte { Idle, Wake, Stride, Warn, Strike, Retreat, Dead }
    internal struct DeadAirCrowdSlot
    {
        internal Vector3 Radial, Aim;
        internal float Timer, Step, WakeAge;
        internal int Serial, Index, Cycle;
        internal DeadAirDancerMood Mood;
    }

    internal struct DeadAirCrowdFrame
    {
        internal int Generation, Foreground;
        internal DeadAirCrowdSlot A, B, C, D;
        internal readonly DeadAirCrowdSlot Get(int i) => i == 0 ? A : i == 1 ? B : i == 2 ? C : D;
        internal void Set(int i, DeadAirCrowdSlot x)
        {
            switch (i)
            {
                case 0: A = x; break;
                case 1: B = x; break;
                case 2: C = x; break;
                case 3: D = x; break;
            }
        }
    }
}
