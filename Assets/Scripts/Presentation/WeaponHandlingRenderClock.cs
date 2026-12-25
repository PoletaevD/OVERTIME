using System;

namespace Overtime
{
    // A render-only sample from two native player-clock records. This type has no
    // dependency on the director, current input, projectiles, scene or weapon mutation.
    internal static class WeaponHandlingRenderClock
    {
        internal readonly struct Pose
        {
            internal readonly int WeaponInstance;
            internal readonly int Slot;
            internal readonly long Tick;
            internal readonly float Aim;
            internal readonly bool Aiming;
            internal readonly bool Reloading;
            internal readonly bool Cycling;
            internal readonly bool Switching;
            internal readonly double ReloadRemaining;
            internal readonly double ReloadDuration;
            internal Pose(int weaponInstance, int slot, long tick, float aim, bool aiming,
                bool reloading, bool cycling, bool switching, double reloadRemaining, double reloadDuration)
            {
                WeaponInstance = weaponInstance;
                Slot = slot;
                Tick = tick;
                Aim = aim;
                Aiming = aiming;
                Reloading = reloading;
                Cycling = cycling;
                Switching = switching;
                ReloadRemaining = reloadRemaining;
                ReloadDuration = reloadDuration;
            }
        }

        internal readonly struct Sample
        {
            internal readonly float Aim;
            internal readonly float Reload;
            internal readonly bool UsesAimHistory;
            internal readonly bool UsesReloadHistory;
            internal Sample(float aim, float reload, bool usesAimHistory, bool usesReloadHistory)
            {
                Aim = aim;
                Reload = reload;
                UsesAimHistory = usesAimHistory;
                UsesReloadHistory = usesReloadHistory;
            }
        }

        internal static Sample Present(in Pose previous, in Pose current, float forwardFraction,
            bool validContinuousForwardClock, bool borrowedBeatGun)
        {
            var nowAim = Unit(current.Aim);
            var nowReload = Progress(current);
            if (!validContinuousForwardClock || borrowedBeatGun || !float.IsFinite(forwardFraction) ||
                current.Tick <= 0 || current.Tick - 1 != previous.Tick ||
                current.WeaponInstance != previous.WeaponInstance || current.Slot != previous.Slot ||
                current.Switching || previous.Switching || current.Cycling || previous.Cycling)
                return new Sample(nowAim, nowReload, false, false);

            // The caller should mark native route/rewind/weapon switches invalid at
            // the first frame; stale poses never blend across actions. Read the actual
            // clock fraction, never wall-clock elapsed time or a second animation clock.
            var alpha = Unit(forwardFraction);
            var beforeAim = Unit(previous.Aim);
            var monotonicAim = (current.Aiming && nowAim >= beforeAim) || (!current.Aiming && nowAim <= beforeAim);
            var useAim = monotonicAim && current.Aiming == previous.Aiming &&
                current.Reloading == previous.Reloading && float.IsFinite(previous.Aim);
            var useReload = SameReload(previous, current);
            return new Sample(useAim ? Lerp(beforeAim, nowAim, alpha) : nowAim,
                useReload ? Lerp(Progress(previous), nowReload, alpha) : nowReload,
                useAim, useReload);
        }

        private static bool SameReload(in Pose a, in Pose b) =>
            a.Reloading && b.Reloading && a.ReloadDuration > 0d &&
            double.IsFinite(a.ReloadDuration) && a.ReloadDuration == b.ReloadDuration &&
            b.ReloadRemaining > 0d && b.ReloadRemaining <= a.ReloadRemaining &&
            a.ReloadRemaining <= a.ReloadDuration && double.IsFinite(a.ReloadRemaining);

        private static float Progress(in Pose p) => p.Reloading && p.ReloadDuration > 0d &&
            double.IsFinite(p.ReloadRemaining) && double.IsFinite(p.ReloadDuration)
            ? Unit(1f - (float)(p.ReloadRemaining / p.ReloadDuration)) : 0f;
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Unit(float x) => float.IsFinite(x) ? Math.Clamp(x, 0f, 1f) : 0f;
    }
}