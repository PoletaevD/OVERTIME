using System;

namespace Overtime
{
    internal enum DeadAirPhase { Carrier = 1, Blackout, Reprise }
    internal enum DeadAirFeedback { None, Locked, Early, Late, OffGrid, Repeat, Aim, Perfect, SilentPerfect }

    // DSP transport. The initial epoch is immutable; only suspension contributes to PauseSeconds.
    // Time modes, history restoration and frame hitches never enter this clock.
    internal sealed class DeadAirBeatGrid
    {
        internal const int SampleRate = 48000;
        internal const int BeatsPerBar = 4;
        internal const int LoopBeats = 32;
        // Vibrant Pulse uses its original 100 BPM in every phase. This is measured
        // from the supplied recording; its stage phrases are not tempo/pitch shifted.
        internal const int NativeSamplesPerBeat = 28800;
        internal static int SamplesPerBeat(DeadAirPhase _) => NativeSamplesPerBeat;

        internal static double SecondsPerBeat(DeadAirPhase phase) => SamplesPerBeat(phase) / (double)SampleRate;
        internal const double StandardWindow = .100d;
        internal const double AssistWindow = .160d;
        internal const double ScheduleLead = .100d;
        internal const int BridgeSamples = 38400;
        internal const double BridgeSeconds = BridgeSamples / (double)SampleRate;

        private double? _frozenDsp;
        private double _pauseSeconds;
        private long _lastToken = long.MinValue;
        private long _retiredPhase = long.MinValue;
        private long _retiredThrough = long.MinValue;
        private double _showNewGuidesAt;

        internal DeadAirBeatGrid(double startDsp) => Epoch = startDsp;
        internal double Epoch { get; }
        internal bool Frozen => _frozenDsp.HasValue;

        internal double Seconds(double dsp) => (_frozenDsp ?? dsp) - Epoch - _pauseSeconds;
        internal double Dsp(double seconds) => Epoch + _pauseSeconds + seconds;
        internal void Freeze(double dsp)
        {
            if (!_frozenDsp.HasValue) _frozenDsp = dsp;
        }

        // Hold the playhead for the audio lookahead when unpausing.
        internal void Resume(double dsp)
        {
            if (_frozenDsp is not { } frozen) return;
            _pauseSeconds += Math.Max(0d, dsp - frozen) + ScheduleLead;
            _frozenDsp = null;
        }

        internal static long At(double seconds, DeadAirPhase phase) =>
            (long)System.Math.Floor((seconds + 1e-10d) / SecondsPerBeat(phase));

        internal static double Time(long beat, DeadAirPhase phase) => (double)(beat * SamplesPerBeat(phase)) / SampleRate;

        internal static long NextBar(double elapsed, long earliestLocalBeat, DeadAirPhase phase)
        {
            var next = Math.Max(At(elapsed + ScheduleLead, phase) + 1, earliestLocalBeat);
            return ((next + BeatsPerBar - 1) / BeatsPerBar) * BeatsPerBar;
        }

        internal static int LoopSample(double seconds, DeadAirPhase phase)
        {
            var loop = LoopBeats * SamplesPerBeat(phase);
            var position = (long)Math.Round(seconds * SampleRate) % loop;
            return (int)((position + loop) % loop);
        }


        internal static bool IsSilent(DeadAirPhase phase, long beat)
            => phase == DeadAirPhase.Blackout && beat >= 0 && beat % LoopBeats is 15 or 31;

        internal static bool IsCue(DeadAirPhase phase, long beat)
            => beat >= 0 && (phase == DeadAirPhase.Blackout ? beat % 2 == 0 || IsSilent(phase, beat) : beat % 2 == 0);

        internal DeadAirFeedback Ask(double seconds, DeadAirPhase phase, long phaseStart, long stopAt, float latency,
            bool assist, bool canShoot, bool aimingAtCore, out long token)
        {
            token = long.MinValue;
            if (Frozen || !canShoot || seconds < -1e-9d) return DeadAirFeedback.Locked;
            var compensated = Compensate(Math.Max(0d, seconds), latency);
            var nearest = (long)Math.Floor(compensated / SecondsPerBeat(phase) + .5d) + phaseStart;
            if (nearest < phaseStart || nearest >= stopAt) return DeadAirFeedback.Locked;
            var beat = nearest - phaseStart;
            if (!IsCue(phase, beat)) return DeadAirFeedback.OffGrid;
            if (IsRetired(phaseStart, nearest)) return DeadAirFeedback.Locked;
            var offset = compensated - Time(nearest - phaseStart, phase);
            var window = HitWindow(assist);
            if (offset < -window - 1e-8d) return DeadAirFeedback.Early;
            if (offset > window + 1e-8d) return DeadAirFeedback.Late;
            if (nearest <= _lastToken) return DeadAirFeedback.Repeat;
            token = nearest;
            if (!aimingAtCore) return DeadAirFeedback.Aim;
            return IsSilent(phase, beat) ? DeadAirFeedback.SilentPerfect : DeadAirFeedback.Perfect;
        }

        private static double Compensate(double seconds, float latency) => seconds - Math.Clamp(latency, -.25f, .25f);
        private static double HitWindow(bool assist) => assist ? AssistWindow : StandardWindow;

        internal DeadAirCueFrame Describe(double phaseSeconds, DeadAirPhase phase, long phaseStart, long stopAt, float latency,
            bool assist, bool visible, bool armed, DeadAirFeedback feedback, double feedbackAge)
        {
            if (Frozen || !visible || phaseSeconds < -1e-9d) return default;
            var compensated = Compensate(Math.Max(0d, phaseSeconds), latency);
            var alpha = DeadAirCueFrame.Response(feedbackAge);
            var guides = _retiredPhase == phaseStart && phaseSeconds < _showNewGuidesAt
                ? default : Forecast(compensated, phase, phaseStart, stopAt, assist, armed);

            // The on-weapon dials keep the original close .4s behaviour. The
            // queue holds more of the exact same calibrated beat schedule.
            if (guides.Count > 0 && guides[0].OffsetFromCue >= -DeadAirCueFrame.LeadSeconds)
            {
                var nearest = guides[0];
                var convergence = (float)Math.Clamp(1d + nearest.OffsetFromCue / DeadAirCueFrame.LeadSeconds, 0d, 1d);
                return new DeadAirCueFrame(true, true, nearest.Silent, nearest.Open, armed, nearest.Token, nearest.OffsetFromCue,
                    convergence, phase, feedback, alpha, guides: guides);
            }

            return new DeadAirCueFrame(true, false, false, false, armed, long.MinValue, 0d, 0f, phase, feedback, alpha, guides: guides);
        }

        internal bool IsRetired(long phaseStart, long token) => _retiredPhase == phaseStart && token >= phaseStart && token <= _retiredThrough;

        // Only the encounter's actual rejected fire path calls this. Repainting,
        // waiting past a beat, pausing and replaying player history are not inputs.
        internal bool RetireTravelling(double phaseSeconds, DeadAirPhase phase, long phaseStart, long stopAt, float latency, bool assist)
        {
            if (Frozen || phaseSeconds < 0d || (_retiredPhase == phaseStart && phaseSeconds < _showNewGuidesAt)) return false;
            var incoming = Forecast(Compensate(phaseSeconds, latency), phase, phaseStart, stopAt, assist, armed: true);
            if (incoming.Count == 0) return false;

            _retiredPhase = phaseStart;
            _retiredThrough = incoming[incoming.Count - 1].Token;
            // Keep the lane empty through a few frames even in a dense phrase
            // where the next (not yet drawn) cue can immediately take a free slot.
            // That cue is still at least two beats away, nowhere near its hit window.
            _showNewGuidesAt = phaseSeconds + .10d;
            return true;
        }

        private DeadAirGuideQueue Forecast(double compensated, DeadAirPhase phase, long phaseStart, long stopAt, bool assist, bool armed)
        {
            var first = Math.Max(0L, At(compensated, phase));
            var previous = _retiredPhase == phaseStart ? Math.Max(_lastToken, _retiredThrough) : _lastToken;
            if (previous >= phaseStart) first = Math.Max(first, previous - phaseStart + 1);
            var window = HitWindow(assist);
            var guides = default(DeadAirGuideQueue);
            for (var i = 0; i < 8; i++)
            {
                var beat = first + i;
                var token = phaseStart + beat;
                if (token >= stopAt) break;
                if (!IsCue(phase, beat)) continue;
                var distance = Time(beat, phase) - compensated;
                if (distance < -window - 1e-8d) continue;
                if (distance > DeadAirGuideQueue.LeadSeconds + 1e-8d) break;
                var open = armed && Math.Abs(distance) <= window + 1e-8d;
                guides = guides.Append(new DeadAirGuideMark(token, -distance, IsSilent(phase, beat), open, window));
                if (guides.Count == DeadAirGuideQueue.Limit) break;
            }

            return guides;
        }

        internal void Commit(long token)
        {
            _lastToken = Math.Max(token, _lastToken);
        }
    }

    internal static class DeadAirRules
    {
        internal static int Hits(DeadAirPhase phase) => phase switch
        {
            DeadAirPhase.Carrier => 12,
            DeadAirPhase.Blackout => 15,
            _ => 18
        };

        // Force one full arrangement before changing stages. Even an expert playing every
        // downbeat sees both phase II drum gaps before reaching the reprise.
        internal static long MinBeats(DeadAirPhase phase) => phase == DeadAirPhase.Blackout ? 32 : 16;

        internal static bool TryAttack(DeadAirPhase phase, long beat, out long strike)
        {
            strike = -1;
                        var duration = DeadAirBeatGrid.SecondsPerBeat(phase);
            var attackEvery = (int)Math.Ceiling((phase == DeadAirPhase.Carrier ? 8d : 6d) / duration);
            var grace = (int)Math.Ceiling(4d / duration);
            var warning = (int)Math.Ceiling(2d / duration);
            // Gives the player a full two-bar intro. Warn for four beats, hit once.
            if (beat < grace) return false;
            var start = grace + ((beat - grace) / attackEvery) * attackEvery;
            if (beat >= start + warning + 1) return false;
            strike = start + warning;
            return true;
        }

        internal static int StemsForReprise(int hits) => hits < 1 ? 0 : hits < 4 ? 1 : hits < 9 ? 2 : 3;
    }
}

