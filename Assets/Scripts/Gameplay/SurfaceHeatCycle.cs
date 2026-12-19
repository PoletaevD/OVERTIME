using UnityEngine;

namespace Overtime
{
    internal enum SurfaceHeatPhase { Off, Warning, Burst, Hot, Cooling }

    // Value-only, suitable for a rewind snapshot. The owner chooses and locks
    // the real surface and supplies a world clock, never a presentation clock.
    internal struct SurfaceHeatCycle
    {
        internal bool Active { get; private set; }
        internal float StartedAt { get; private set; }
        internal float NextContactAt { get; private set; }

        internal static SurfaceHeatCycle Begin(float clock) => new()
        {
            Active = true,
            StartedAt = clock,
            NextContactAt = clock
        };

        internal float Age(float clock) => Mathf.Max(0f, clock - StartedAt);

        internal SurfaceHeatPhase At(float clock, float warning, float burst, float hot, float cooling)
        {
            if (!Active) return SurfaceHeatPhase.Off;
            var age = Age(clock);
            if (age < warning) return SurfaceHeatPhase.Warning;
            if (age < warning + burst) return SurfaceHeatPhase.Burst;
            if (age < warning + burst + hot) return SurfaceHeatPhase.Hot;
            return age < warning + burst + hot + cooling ? SurfaceHeatPhase.Cooling : SurfaceHeatPhase.Off;
        }

        // Recontact doesn't give extra hits: consume a clocked bit, even if a
        // different source already granted invulnerability during this tick.
        internal bool TakeContact(float clock, float interval)
        {
            if (clock < NextContactAt) return false;
            NextContactAt = clock + Mathf.Max(.12f, interval);
            return true;
        }

        internal void HoldContactUntil(float clock)
            => NextContactAt = Mathf.Max(NextContactAt, clock);
    }
}
