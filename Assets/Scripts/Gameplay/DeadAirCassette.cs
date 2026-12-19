using System;

namespace Overtime
{
    internal readonly struct DeadAirCassetteFrame
    {
        internal readonly bool Active;
        internal readonly bool Reloading;
        internal readonly int Pulses;
        internal readonly float ReloadProgress;
        internal readonly float ShotProgress;

        internal DeadAirCassetteFrame(bool active, bool reloading, int pulses, float reloadProgress, float shotProgress)
        {
            Active = active;
            Reloading = reloading;
            Pulses = pulses;
            ReloadProgress = reloadProgress;
            ShotProgress = shotProgress;
        }
    }

    // Like score and the beat ledger, the loaned cassette belongs to the audio transport,
    // not to snapshots of the normal ARC magazines. Every authorized pulse consumes one.
    internal sealed class DeadAirCassette
    {
        internal const int Capacity = 6;
        // Shared normalized duration drives the ammo gate, pose, viewport exchange and foley.
        internal const double ReloadSeconds = 2.000d;
        private const double ShotSeconds = .120d;
        private double _clock = double.NegativeInfinity;
        private double _reloadStart = double.PositiveInfinity;
        private double _lastShot = double.NegativeInfinity;

        internal int Pulses { get; private set; } = Capacity;
        internal bool Reloading => double.IsFinite(_reloadStart);
        internal bool Ready => !Reloading && Pulses > 0;

        internal void Refill(double seconds)
        {
            if (!double.IsFinite(seconds)) return;
            _clock = Math.Max(_clock, seconds);
            _reloadStart = double.PositiveInfinity;
            _lastShot = double.NegativeInfinity;
            Pulses = Capacity;
        }

        internal void Advance(double seconds)
        {
            if (!double.IsFinite(seconds) || seconds < _clock) return;
            _clock = seconds;
            if (Reloading && seconds >= _reloadStart + ReloadSeconds - 1e-9d)
            {
                Pulses = Capacity;
                _reloadStart = double.PositiveInfinity;
            }
        }

        internal bool TryReload(double seconds)
        {
            if (!AcceptTime(seconds)) return false;
            Advance(seconds);
            if (Reloading || Pulses >= Capacity) return false;
            _reloadStart = seconds;
            return true;
        }

        // Called only after timing and aim have been adjudicated. The grid still owns
        // per-beat use; magazine failure can never commit a rhythm token.
        internal bool TryPulse(double seconds, out bool autoReload)
        {
            autoReload = false;
            if (!AcceptTime(seconds)) return false;
            Advance(seconds);
            if (!Ready) return false;
            Pulses--;
            _lastShot = seconds;
            if (Pulses == 0)
            {
                _reloadStart = seconds;
                autoReload = true;
            }
            return true;
        }

        internal DeadAirCassetteFrame View(double seconds)
        {
            Advance(seconds);
            var service = Reloading ? Clamp((seconds - _reloadStart) / ReloadSeconds) : 0f;
            var age = seconds - _lastShot;
            var shot = age >= 0d && age < ShotSeconds ? Clamp(age / ShotSeconds) : 1f;
            return new DeadAirCassetteFrame(true, Reloading, Pulses, service, shot);
        }

        private bool AcceptTime(double seconds) => double.IsFinite(seconds) && seconds >= _clock;
        private static float Clamp(double x) => (float)Math.Clamp(x, 0d, 1d);
    }
}
