using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Overtime
{
    // DEAD AIR's conductor is the encounter's DSP epoch, never the world/rewind clock.
    // These players only schedule authored PCM and don't keep an independent beat counter.
    [DisallowMultipleComponent]
    internal sealed class DeadAirAudio : MonoBehaviour
    {
        private const string ResourceRoot = "DeadAir/Audio/";
        internal const string CarrierClipResource = ResourceRoot + "P1_Carrier";
        internal const string CarrierBedResource = ResourceRoot + "Rave/RaveCarrier";
        internal const int SampleRate = DeadAirBeatGrid.SampleRate;
        internal static int ClipSamples(DeadAirPhase phase) => DeadAirBeatGrid.SamplesPerBeat(phase) * DeadAirBeatGrid.LoopBeats;
        private const double Lead = .025;
        private const int BridgeSamples = DeadAirBeatGrid.BridgeSamples;
        private const float RaveBedGain = .88f;
        private static readonly float[] s_baseGains = { .86f, .82f, .82f };
        private static readonly string[] s_raveTracks = { "RaveCarrier", "RaveBlackout", "RaveReprise", "RaveBridge12", "RaveBridge23" };
        private static readonly string[] s_bridges = { "Bridge12", "Bridge23" };
        private static readonly string[] s_music = { "P1_Carrier", "P2_Blackout", "P3_A_Heartbeat", "P3_B_Machinery", "P3_C_Reprise" };
        private static readonly string[] s_cues = { "Guide", "Early", "Late", "Perfect", "SilentPerfect", "Warn", "Sweep", "Rebuilt", "DryShot", "PulseFire", "PulseImpact" };
        private static readonly float[] s_cueGains = { .47f, .60f, .70f, .81f, .61f, .78f, .77f, .85f, .72f, .86f, .65f };
        private readonly AudioClip[] _music = new AudioClip[s_music.Length];
        private readonly AudioClip[] _bridges = new AudioClip[s_bridges.Length];
        private readonly AudioClip[] _cues = new AudioClip[s_cues.Length];
        private readonly double[] _cueRecent = new double[s_cues.Length];
        private readonly Bank[] _banks = { new(), new() };
        private readonly AudioSource[] _guide = new AudioSource[4];
        private readonly double[] _guideEnd = new double[4];
        private readonly double[] _guideStart = new double[4];
        private bool _ready, _quiet;
        private AudioSource _reaction, _bridge, _raveBridge;
        private ReloadFoley _railService;
        private double _bridgeCutAt = double.NegativeInfinity;
        private readonly AudioClip[] _rave = new AudioClip[5];
        private Bank _current;

        // A bank can finish the outgoing stem on a bar while its partner hits the exact same
        // downbeat. Six sources are reused for the entire encounter, independent from SFX.
        private sealed class Bank
        {
            internal readonly AudioSource[] Voices = new AudioSource[3];
            internal int Phase, Scheduled, StartSample;
            internal AudioSource Bed;
            internal double Start;
            internal AnnexBroadcastHandoff Arrival;

            internal void EndAt(double time)
            {
                if (Bed != null && Bed.clip != null) Bed.SetScheduledEndTime(time);
                for (var index = 0; index < Scheduled; index++)
                    if (Voices[index].clip != null) Voices[index].SetScheduledEndTime(time);
            }

            internal void Stop()
            {
                FinishArrival();
                Bed?.Stop();
                for (var index = 0; index < Voices.Length; index++) Voices[index]?.Stop();
                Scheduled = 0;
            }

            internal void FinishArrival()
            {
                if (Arrival.Valid) Arrival.Filters(22000f, false);
                Arrival = default;
            }
        }

        // Load outside combat so an asset import or initial PCM load never consumes beat lead time.
        internal void Prepare()
        {
            if (_ready) return;
            ShiftSettings.Load();
            for (var i = 0; i < _music.Length; i++)
            {
                var clip = Resources.Load<AudioClip>(ResourceRoot + s_music[i]);
                var samples = ClipSamples((DeadAirPhase)Math.Min(i + 1, 3));
                if (clip == null || clip.frequency != SampleRate || clip.samples != samples)
                {
                    Debug.LogWarning($"DEAD AIR: music asset {s_music[i]} is missing or not {samples} samples at 48 kHz.", this);
                    continue;
                }
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                _music[i] = clip;
            }
            for (var i = 0; i < _bridges.Length; i++)
            {
                var clip = Resources.Load<AudioClip>(ResourceRoot + s_bridges[i]);
                if (clip == null || clip.frequency != SampleRate || clip.samples != BridgeSamples || clip.channels != 2)
                {
                    Debug.LogWarning($"DEAD AIR: music bridge {s_bridges[i]} is missing or not {BridgeSamples} stereo samples at 48 kHz.", this);
                    continue;
                }
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                _bridges[i] = clip;
            }
            for (var i = 0; i < _cues.Length; i++)
            {
                _cues[i] = Resources.Load<AudioClip>(ResourceRoot + s_cues[i]);
                _cueRecent[i] = double.NegativeInfinity;
            }
            for (var i = 0; i < _rave.Length; ++i)
            {
                var clip = Resources.Load<AudioClip>(ResourceRoot + "Rave/" + s_raveTracks[i]);
                var samples = i < 3 ? ClipSamples((DeadAirPhase)(i + 1)) : BridgeSamples;
                if (clip == null || clip.frequency != SampleRate || clip.samples != samples || clip.channels != 2) continue;
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                _rave[i] = clip;
            }
            foreach (var bank in _banks)
            {
                for (var i = 0; i < bank.Voices.Length; i++) bank.Voices[i] = Source("Music " + (i + 1), true);
                bank.Bed = Source("Rave / programmed rhythmic bed", true);
            }
            for (var i = 0; i < _guide.Length; i++) _guide[i] = Source("Beat " + (i + 1), false);
            _reaction = Source("Feedback", false);
            var sfx = Resources.Load<AudioMixer>("Meridian SFX");
            _railService = new ReloadFoley(gameObject, sfx.FindMatchingGroups("Player Weapons")[0], true);
            _bridge = Source("Phase tail", true);
            _bridge.loop = false;
            _raveBridge = Source("Rave / transition inhale", true);
            _raveBridge.loop = false;
            _ready = true;
        }

        internal void Play(int phase, int unlockedStems, double dspStart, int loopSample)
        {
            if (phase is < 1 or > 3 || !double.IsFinite(dspStart)) return;
            Prepare();
            _bridge.Stop();
            _raveBridge.Stop();
            _bridgeCutAt = double.NegativeInfinity;
            Switch(phase, unlockedStems, dspStart, loopSample, dspStart);
        }

        internal void AdoptCarrier(in AnnexBroadcastHandoff take)
        {
            if (!take.Valid) return;
            Prepare();
            var bank = _banks[0];
            bank.Stop();
            // The very same two scheduled, sample-locked sources keep playing.
            // Parenting only transfers lifetime; no Play/Stop/timeSamples calls
            // are made on either inherited voice at the entrance.
            Destroy(bank.Voices[0].gameObject);
            Destroy(bank.Bed.gameObject);
            bank.Voices[0] = take.Carrier;
            bank.Bed = take.Groove;
            bank.Voices[0].transform.SetParent(transform, false);
            bank.Bed.transform.SetParent(transform, false);
            bank.Phase = (int)DeadAirPhase.Carrier;
            bank.Start = take.Bar;
            bank.StartSample = take.Sample;
            bank.Scheduled = 1;
            bank.Arrival = take;
            _quiet = false;
            _current = bank;
        }

        // Old phase ends at its original downbeat; the new clock starts on its own downbeat after
        // an authored decay. A pause can requeue the same tail from its exact fractional position.
        internal void Bridge(int nextPhase, double bridgeStartDsp, double nextPhaseStartDsp, double notBeforeDsp = double.NegativeInfinity)
        {
            if (nextPhase is < 2 or > 3 || !double.IsFinite(bridgeStartDsp) ||
                !double.IsFinite(nextPhaseStartDsp) || bridgeStartDsp >= nextPhaseStartDsp) return;
            Prepare();
            var safe = AudioSettings.dspTime + Lead;
            var when = Math.Max(Math.Max(bridgeStartDsp, safe), notBeforeDsp);
            Switch(nextPhase, 0, nextPhaseStartDsp, 0, bridgeStartDsp);
            _bridge.Stop();
            _raveBridge.Stop();
            var clip = _bridges[nextPhase - 2];
            if (clip == null || when >= nextPhaseStartDsp) return;
            var startSample = BridgeSample(bridgeStartDsp, when);
            if (startSample >= clip.samples) return;
            _bridge.clip = clip;
            _bridge.timeSamples = startSample;
            _bridgeCutAt = nextPhaseStartDsp;
            var extra = _rave[nextPhase + 1];
            _bridge.volume = ShiftSettings.Music * (extra != null ? .72f : 1f);
            if (extra != null)
            {
                _raveBridge.clip = extra;
                _raveBridge.timeSamples = startSample;
                _raveBridge.volume = ShiftSettings.Music * RaveBedGain;
                _raveBridge.PlayScheduled(when);
                _raveBridge.SetScheduledEndTime(nextPhaseStartDsp);
            }
            _bridge.PlayScheduled(when);
            _bridge.SetScheduledEndTime(nextPhaseStartDsp);
        }

        internal static int BridgeSample(double bridgeStartDsp, double when)
        {
            var elapsed = Math.Clamp(when - bridgeStartDsp, 0d, BridgeSamples / (double)SampleRate);
            return (int)Math.Round(elapsed * SampleRate);
        }

        private void Switch(int phase, int unlockedStems, double dspStart, int loopSample, double outgoingEnd)
        {
            _quiet = false;
            var target = _current == _banks[0] ? _banks[1] : _banks[0];
            var safe = AudioSettings.dspTime + Lead;
            var when = Math.Max(dspStart, safe);
            if (_current != null) _current.EndAt(Math.Max(outgoingEnd, safe));
            target.Stop();
            target.Phase = phase;
            target.Start = dspStart;
            target.StartSample = loopSample;
            _current = target;
            var bed = _rave[phase - 1];
            target.Bed.clip = bed;
            if (bed != null)
            {
                target.Bed.volume = ShiftSettings.Music * RaveBedGain;
                target.Bed.timeSamples = PlaybackSample((DeadAirPhase)phase, loopSample, dspStart, when);
                target.Bed.PlayScheduled(when);
            }
            Schedule(target, phase == 3 ? Mathf.Clamp(unlockedStems, 0, target.Voices.Length) : 1, when);
        }

        internal void SetStems(int unlockedStems, double dspTarget)
        {
            if (_quiet || _current is not { Phase: 3 } bank || !double.IsFinite(dspTarget)) return;
            var when = Math.Max(Math.Max(dspTarget, bank.Start), AudioSettings.dspTime + Lead);
            Schedule(bank, Mathf.Clamp(unlockedStems, 0, bank.Voices.Length), when);
        }

        private void Schedule(Bank bank, int count, double when)
        {
            // Powers cannot remove a musical unlock. This branch is only for a developer reduction.
            for (var i = count; i < bank.Scheduled; i++) bank.Voices[i].Stop();
            for (var i = bank.Scheduled; i < count; i++)
            {
                var clip = _music[bank.Phase == 3 ? i + 2 : bank.Phase - 1];
                var voice = bank.Voices[i];
                voice.clip = clip;
                if (clip == null) continue;
                voice.volume = ShiftSettings.Music * BaseGain(bank);
                voice.timeSamples = PlaybackSample((DeadAirPhase)bank.Phase, bank.StartSample, bank.Start, when);
                voice.PlayScheduled(when);
            }
            bank.Scheduled = count;
        }

        internal static int PlaybackSample(DeadAirPhase phase, int initialSample, double epoch, double target)
        {
            var length = ClipSamples(phase);
            var elapsed = (target - epoch) % (length / (double)SampleRate);
            var expected = (initialSample + (long)Math.Round(elapsed * SampleRate)) % length;
            return (int)(expected < 0 ? expected + length : expected);
        }

        internal void PresentCassette(in DeadAirCassetteFrame cassette, bool live)
        {
            if (_quiet || !_ready) return;
            _railService.Present(WeaponId.Compliance, true, 0,
                live && cassette.Active && cassette.Reloading, cassette.ReloadProgress, cassette.Pulses);
        }

        internal void PlayCue(string cue)
        {
            if (_quiet) return;
            Prepare();
            var index = Array.IndexOf(s_cues, cue);
            if (index < 0 || _cues[index] == null) return;
            var now = AudioSettings.dspTime;
            if (now - _cueRecent[index] < .071) return;
            _reaction.PlayOneShot(_cues[index], s_cueGains[index]);
            _cueRecent[index] = now;
        }

        internal void PlayCueAt(string cue, double dspTarget)
        {
            if (_quiet || !double.IsFinite(dspTarget)) return;
            Prepare();
            var index = Array.IndexOf(s_cues, cue);
            if (index < 0 || _cues[index] is not AudioClip clip) return;
            var now = AudioSettings.dspTime;
            for (var voice = 0; voice < _guide.Length; voice++)
            {
                if (_guideEnd[voice] > now) continue;
                var when = Math.Max(now + Lead, dspTarget);
                var source = _guide[voice];
                source.clip = clip;
                source.timeSamples = 0;
                source.volume = s_cueGains[index];
                source.PlayScheduled(when);
                _guideStart[voice] = when;
                _guideEnd[voice] = when + clip.length;
                return;
            }
        }

        // Only not-yet-heard optional timing guides; leave the score, bridges and foley alone.
        internal void CancelPendingGuide(double dsp)
        {
            for (var voice = 0; voice < _guide.Length; voice++)
            {
                if (_guideStart[voice] <= dsp || _guideEnd[voice] <= dsp) continue;
                _guide[voice].Stop();
                _guideStart[voice] = _guideEnd[voice] = dsp;
            }
        }

        internal void Quiet(bool paused)
        {
            _quiet = paused;
            if (paused) Stop();
            // The caller resumes by scheduling Play at the saved fractional DSP sample.
        }

        internal void Stop()
        {
            if (!_ready) return;
            foreach (var bank in _banks) bank.Stop();
            for (var voice = 0; voice < _guide.Length; voice++)
            {
                _guide[voice]?.Stop();
                _guideEnd[voice] = 0;
            }
            for (var cue = 0; cue < _cueRecent.Length; cue++) _cueRecent[cue] = double.NegativeInfinity;
            _reaction?.Stop();
            _railService?.Interrupt(true);
            _bridge?.Stop();
            _raveBridge?.Stop();
            _bridgeCutAt = double.NegativeInfinity;
            _current = null;
        }

        private AudioSource Source(string voice, bool music)
        {
            var bus = new GameObject("DEAD AIR / " + voice);
            bus.transform.SetParent(transform, false);
            var source = bus.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = music;
            source.ignoreListenerVolume = music;
            source.priority = music ? 9 : 11;
            source.spatialBlend = 0f;
            source.pitch = 1f;
            return source;
        }

        private static float BaseGain(Bank bank)
            => bank.Phase is >= 1 and <= 3 && bank.Bed != null && bank.Bed.clip != null ? s_baseGains[bank.Phase - 1] : 1f;

        private static float MusicalRoom(Bank bank,double now)
        {
            if (bank.Phase != (int)DeadAirPhase.Carrier || bank.Bed.clip == null || now < bank.Start) return 1f;
            var seconds = bank.StartSample/(double)SampleRate + now - bank.Start;
            var beat = (float)(seconds/DeadAirBeatGrid.SecondsPerBeat(DeadAirPhase.Carrier));
            // Same score as the geometry, and independent of temporal histories.
            // Duck only the backing, not the rhythm cue or world warning SFX.
            return 1f-.62f*DeadAirRave.CarrierBreath(beat);
        }

        private void Update()
        {
            if (!_ready) return;
            var volume = ShiftSettings.Music;
            var clock = AudioSettings.dspTime;
            var untilDrop = (float)(_bridgeCutAt-clock);
            var tail = _bridgeCutAt > clock ? Mathf.Lerp(.25f,1f,
                Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.028f,.14f,untilDrop))) : 1f;
            _bridge.volume = volume * (_raveBridge.clip != null ? .72f : 1f) * tail;
            _raveBridge.volume = volume * RaveBedGain;
            foreach (var bank in _banks)
            {
                if (bank.Arrival.Valid)
                {
                    if (clock < bank.Start)
                    {
                        var take = bank.Arrival;
                        var blend = Mathf.SmoothStep(0f, 1f,
                            (float)((clock - take.Began) / Math.Max(.001d, take.Bar - take.Began)));
                        var barBreath = MusicalRoom(bank, bank.Start);
                        bank.Bed.volume = volume * Mathf.Lerp(take.GrooveGain, RaveBedGain * barBreath, blend);
                        bank.Voices[0].volume = volume * Mathf.Lerp(take.CarrierGain, BaseGain(bank) * barBreath, blend);
                        take.Filters(Mathf.Lerp(take.Cutoff, 22000f, blend), true);
                        continue;
                    }
                    bank.FinishArrival();
                }

                var breath = MusicalRoom(bank,clock);
                bank.Bed.volume = volume * RaveBedGain * breath;
                var baseVolume = volume * BaseGain(bank) * breath;
                foreach (var source in bank.Voices) source.volume = baseVolume;
            }
        }

        private void OnDisable() => Stop();
    }
}
