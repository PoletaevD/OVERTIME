using System;
using UnityEngine;

namespace Overtime
{
    // One world-score transport for the whole Records Annex. It starts only in
    // the committed second-act route, never in the menu or a staged branch.
    internal sealed class AnnexBroadcast : MonoBehaviour
    {
        private const double Lead = .105d;
        internal const double MinimumHandoffLead = .32d;
        private AudioSource _carrier, _groove;
        private AudioLowPassFilter _carrierFilter, _grooveFilter;
        private bool _loaded, _available, _running, _handedOff;
        private int _peakRoom = -1;
        private int _heldSample;
        private double _anchor, _scheduledAt;
        private float _carrierGain, _grooveGain, _cutoff = 560f;

        internal bool Conduct(int rank, int rooms, bool paused, float master, float warningGain)
        {
            if (_handedOff) return false;
            if (!_loaded) Prepare();
            if (!_available) return false;
            _peakRoom = Mathf.Max(_peakRoom, rank);
            var arrival = Mathf.Clamp01(_peakRoom / (float)Mathf.Max(1, rooms - 1));
            if (paused)
            {
                if (_running)
                {
                    _heldSample = SampleAt(AudioSettings.dspTime);
                    StopVoices();
                }
                return true;
            }

            var now = AudioSettings.dspTime;
            if (!_running)
            {
                var when = now + Lead;
                _scheduledAt = when;
                _anchor = when - _heldSample / (double)DeadAirBeatGrid.SampleRate;
                Schedule(_carrier, when);
                Schedule(_groove, when);
                _running = true;
            }

            var blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 2.45f);
            var reveal = Reveal(arrival);
            var duct = Mathf.Clamp01(warningGain);
            _carrierGain = Mathf.Lerp(_carrierGain, reveal.Carrier * duct, blend);
            _grooveGain = Mathf.Lerp(_grooveGain, reveal.Groove * duct, blend);
            _cutoff = Mathf.Lerp(_cutoff, reveal.Cutoff, blend);
            _carrierFilter.cutoffFrequency = _grooveFilter.cutoffFrequency = _cutoff;
            var unpause = Mathf.SmoothStep(0f, 1f, (float)((now - _scheduledAt) / .094d));
            _carrier.volume = master * _carrierGain * unpause;
            _groove.volume = master * _grooveGain * unpause;
            return true;
        }

        // Stays an editorial mix of the original Carrier and its authored R3
        // percussion. The player hears the actual motif, not sampled room hum.
        internal static (float Carrier, float Groove, float Cutoff) Reveal(float arrival)
        {
            var t = Mathf.Clamp01(arrival);
            var open = Mathf.SmoothStep(0f, 1f, t);
            var revealDrums = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f, .9f, t));
            return (Mathf.Lerp(.25f, .58f, open), Mathf.Lerp(.027f, .53f, revealDrums),
                560f * Mathf.Pow(12.5f, open));
        }

        internal static int Rank(RoutePlan plan, int committedIndex, RouteNode selected, out int rooms)
        {
            rooms = 0;
            if (plan == null || selected?.Deck != 2 || committedIndex < 0 || committedIndex >= plan.Count) return -1;
            var rank = -1;
            for (var index = 0; index < plan.Count; ++index)
            {
                var layer = plan.At(index);
                var annex = false;
                for (var branch = 0; branch < layer.Count; ++branch)
                {
                    var node = layer[branch];
                    if (node?.Deck != 2) continue;
                    annex = true;
                    if (index == committedIndex && node.Id == selected.Id) rank = rooms;
                }
                if (annex) rooms++;
            }
            return rank;
        }

        internal static double NextHandoffBar(double clockAnchor, double now)
        {
            var bar = DeadAirBeatGrid.SecondsPerBeat(DeadAirPhase.Carrier) * DeadAirBeatGrid.BeatsPerBar;
            return clockAnchor + Math.Max(0d, Math.Ceiling((now + MinimumHandoffLead - clockAnchor) / bar - 1e-10d)) * bar;
        }

        // Presentation observes the existing transport. It never schedules a
        // duplicate voice, seeks, changes volume, or consumes the combat handoff.
        internal bool TryPreviewSeconds(double dsp, out double seconds)
        {
            seconds = 0d;
            if (!_available || _handedOff || _peakRoom < 0) return false;
            seconds = _running ? Math.Max(0d, dsp - _anchor) : _heldSample / (double)DeadAirBeatGrid.SampleRate;
            return true;
        }

        internal bool TryTake(double now, out AnnexBroadcastHandoff take)
        {
            take = default;
            if (!_running || _handedOff || _carrier == null || _groove == null) return false;
            var at = NextHandoffBar(_anchor, now);
            take = new AnnexBroadcastHandoff(_carrier, _groove, _carrierFilter, _grooveFilter,
                SampleAt(at), now, at, _carrierGain, _grooveGain, _cutoff);
            _carrier = _groove = null;
            _carrierFilter = _grooveFilter = null;
            _running = false;
            _handedOff = true;
            return true;
        }

        internal void ResetJourney()
        {
            if (_handedOff)
            {
                _handedOff = false;
                _loaded = false;
                _available = false;
            }
            StopVoices();
            _peakRoom = -1;
            _heldSample = 0;
            _carrierGain = _grooveGain = 0f;
            _cutoff = 560f;
        }

        private int SampleAt(double when) =>
            DeadAirAudio.PlaybackSample(DeadAirPhase.Carrier, 0, _anchor, Math.Max(_anchor, when));

        private void Schedule(AudioSource source, double when)
        {
            source.volume = 0f;
            source.timeSamples = _heldSample;
            source.PlayScheduled(when);
        }

        private void StopVoices()
        {
            if (_running)
            {
                if (_carrier != null) _carrier.Stop();
                if (_groove != null) _groove.Stop();
            }
            _running = false;
        }

        private void Prepare()
        {
            _loaded = true;
            var carrier = Resources.Load<AudioClip>(DeadAirAudio.CarrierClipResource);
            var groove = Resources.Load<AudioClip>(DeadAirAudio.CarrierBedResource);
            var length = DeadAirAudio.ClipSamples(DeadAirPhase.Carrier);
            bool Valid(AudioClip c) => c != null && c.frequency == DeadAirBeatGrid.SampleRate && c.samples == length;
            if (!Valid(carrier) || !Valid(groove)) return;
            _carrier = OpenVoice("Annex / inherited Carrier motif", carrier, out _carrierFilter);
            _groove = OpenVoice("Annex / inherited Carrier groove", groove, out _grooveFilter);
            _available = true;
        }

        private AudioSource OpenVoice(string label, AudioClip clip, out AudioLowPassFilter filter)
        {
            var host = new GameObject(label);
            host.transform.SetParent(transform, false);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.ignoreListenerVolume = true;
            source.priority = 9;
            source.volume = 0f;
            source.clip = clip;
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            filter = host.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = _cutoff;
            filter.lowpassResonanceQ = 1f;
            return source;
        }

        private void OnDisable()
        {
            // After a take both sources belong to the boss room, not this shell.
            StopVoices();
        }
    }

    internal readonly struct AnnexBroadcastHandoff
    {
        internal readonly AudioSource Carrier, Groove;
        internal readonly AudioLowPassFilter CarrierFilter, GrooveFilter;
        internal readonly int Sample;
        internal readonly double Began, Bar;
        internal readonly float CarrierGain, GrooveGain, Cutoff;
        internal bool Valid => Carrier != null && Groove != null;

        internal AnnexBroadcastHandoff(AudioSource carrier, AudioSource groove, AudioLowPassFilter carrierFilter,
            AudioLowPassFilter grooveFilter, int sample, double began, double bar, float carrierGain, float grooveGain, float cutoff)
        {
            Carrier = carrier;
            Groove = groove;
            CarrierFilter = carrierFilter;
            GrooveFilter = grooveFilter;
            Sample = sample;
            Began = began;
            Bar = bar;
            CarrierGain = carrierGain;
            GrooveGain = grooveGain;
            Cutoff = cutoff;
        }

        internal void Filters(float cutoff, bool enabled)
        {
            if (CarrierFilter != null)
            {
                CarrierFilter.cutoffFrequency = cutoff;
                CarrierFilter.enabled = enabled;
            }
            if (GrooveFilter != null)
            {
                GrooveFilter.cutoffFrequency = cutoff;
                GrooveFilter.enabled = enabled;
            }
        }
    }
}

