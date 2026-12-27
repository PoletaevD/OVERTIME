using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Overtime
{
    // One ledger per simulation clock. Rewinding replays samples, never gameplay callbacks.
    internal sealed class TemporalSoundTransport : MonoBehaviour
    {
        private TemporalDirector _director;
        private Lane _player, _world;
        private bool _paused;
        internal void Bind(TemporalDirector director)
        {
            _director = director;
            _player = new Lane(transform, "Player");
            _world = new Lane(transform, "World");
        }

        internal void Play(AudioSource source, bool player, int firstSample = 0)
        {
            var clock = player ? _director.PlayerTimeline : _director.WorldTimeline;
            if (clock == null) { source.Play(); return; }
            (player ? _player : _world).Play(source, clock, firstSample);
        }

        internal void ModeChanged()
        {
            _player.Sync(_director.PlayerTimeline, 0f);
            _world.Sync(_director.WorldTimeline, 0f);
        }

        internal void Clear()
        {
            _player?.Clear();
            _world?.Clear();
        }

        private void LateUpdate()
        {
            if (_director == null) return;
            var dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, .1f);
            if (Time.timeScale <= 0f || _director.ControlledPlayer?.Suspended == true)
            {
                if (!_paused) { _player.Quiet(); _world.Quiet(); }
                _paused = true;
                return;
            }
            _paused = false;
            _player.Sync(_director.PlayerTimeline, dt);
            _world.Sync(_director.WorldTimeline, dt);
        }

        private void OnDisable() => Clear();

        private sealed class Lane
        {
            private struct Cue
            {
                internal AudioClip Clip;
                internal AudioSource Live;
                internal AudioMixerGroup Bus;
                internal Vector3 Point;
                internal float Pitch, Gain, Blend, Near, Far, Pan;
                internal AudioRolloffMode Rolloff;
                internal int Priority, Epoch, FirstSample;
                internal double Start, End;
            }

            private readonly Cue[] _history = new Cue[256];
            private readonly AudioSource[] _reverse = new AudioSource[12];
            private readonly float[] _reverseGains = new float[12];
            private readonly Transform _parent;
            private readonly string _name;
            private int _next, _count, _epoch = 1;
            private bool _back;
            private double _previous;
            private float _rate = 1f;

            internal Lane(Transform parent, string name) { _parent = parent; _name = "Rewound " + name + " SFX"; }

            internal void Play(AudioSource s, TemporalTimeline clock, int firstSample)
            {
                if (s.clip == null || clock.Direction == TemporalDirection.Reverse) return;
                double now = clock.Position;
                for (int i = 0; i < _count; i++)
                {
                    if (_history[i].Live != s) continue;
                    _history[i].End = Math.Min(now, _history[i].End);
                    _history[i].Live = null;
                }
                float pitch = Mathf.Max(.05f, s.pitch);
                _history[_next] = new Cue
                {
                    Clip=s.clip, Live=s, Bus=s.outputAudioMixerGroup, Point=s.transform.position, Pitch=pitch,
                    Gain=s.volume, Blend=s.spatialBlend, Near=s.minDistance, Far=s.maxDistance, Pan=s.panStereo,
                    Rolloff=s.rolloffMode, Priority=s.priority, FirstSample=firstSample, Start=now,
                    End=now+(s.clip.samples-firstSample)/(double)s.clip.frequency/pitch
                };
                _count = Math.Min(_count + 1, _history.Length);
                _next = (_next + 1) % _history.Length;
                s.pitch = Mathf.Clamp(pitch * _rate, .05f, 3f);
                s.Play();
            }

            internal void Sync(TemporalTimeline clock, float dt)
            {
                if (clock == null) return;
                bool back = clock.Direction == TemporalDirection.Reverse;
                double now = clock.Position;
                if (back != _back)
                {
                    ++_epoch;
                    _previous = now;
                    if (!back)
                    {
                        for (int i=0; i<_count; ++i)
                        {
                            ref var e = ref _history[i];
                            if (e.Start >= now) e = default;
                            else e.End = Math.Min(e.End, now);
                        }
                    }
                    _back = back;
                }
                _rate = Mathf.MoveTowards(_rate, clock.Rate, dt * 12f);
                for (int i=0; i<_count; ++i)
                {
                    ref var e = ref _history[i];
                    if (e.Clip == null) continue;
                    if (e.Live != null)
                    {
                        if (!e.Live.isPlaying || e.Live.clip != e.Clip)
                        {
                            if (back && e.Live.clip == e.Clip) e.Live.volume=e.Gain;
                            e.Live=null;
                        }
                        else if (back)
                        {
                            e.Live.volume = Mathf.MoveTowards(e.Live.volume, 0f, dt*36f);
                            if (e.Live.volume <= 0f) { e.Live.Stop(); e.Live.volume=e.Gain; e.Live=null; }
                        }
                        else e.Live.pitch = Mathf.Clamp(e.Pitch * _rate, .05f, 3f);
                    }
                    if (!back || e.Epoch == _epoch || now > e.End || _previous < e.Start || e.End <= e.Start) continue;
                    e.Epoch = _epoch;
                    // If the whole cue was crossed in one hitch, play its tail rather than losing it.
                    double at = now < e.Start ? e.End : Math.Min(now, e.End);
                    Reverse(e, at, clock.Rate);
                }
                for (int i=0; i<_reverse.Length; ++i)
                {
                    var r = _reverse[i];
                    if (r == null || !r.isPlaying) continue;
                    r.volume = Mathf.MoveTowards(r.volume, back ? _reverseGains[i] : 0f, dt*36f);
                    if (!back && r.volume <= 0f) r.Stop();
                }
                _previous = now;
            }

            private void Reverse(in Cue e, double at, float rate)
            {
                int slot = -1;
                for (int i=0; i<_reverse.Length; ++i)
                    if (_reverse[i] == null || !_reverse[i].isPlaying) { slot=i; break; }
                    else if (slot < 0 || _reverse[i].priority > _reverse[slot].priority) slot=i;
                var r = _reverse[slot];
                if (r == null)
                {
                    r = new GameObject(_name).AddComponent<AudioSource>();
                    r.transform.SetParent(_parent, false);
                    r.playOnAwake = false; r.dopplerLevel = 0f;
                    _reverse[slot] = r;
                }
                else if (r.isPlaying && r.priority < e.Priority) return;
                r.Stop();
                r.transform.position=e.Point; r.outputAudioMixerGroup=e.Bus; r.spatialBlend=e.Blend;
                r.minDistance=e.Near; r.maxDistance=e.Far; r.rolloffMode=e.Rolloff; r.priority=e.Priority; r.panStereo=e.Pan;
                r.clip=e.Clip;
                r.pitch=-Mathf.Clamp(e.Pitch*rate, .05f, 3f);
                r.volume=0f;
                _reverseGains[slot]=e.Gain;
                r.timeSamples=Mathf.Clamp(e.FirstSample+(int)((at-e.Start)*e.Pitch*e.Clip.frequency), 0, e.Clip.samples-1);
                r.Play();
            }

            internal void Quiet()
            {
                for (int i=0; i<_count; ++i)
                {
                    if (_history[i].Live != null) { _history[i].Live.Stop(); _history[i].Live.volume=_history[i].Gain; }
                    _history[i].Live = null;
                }
                foreach (var r in _reverse) if (r != null) r.Stop();
            }

            internal void Clear()
            {
                Quiet();
                Array.Clear(_history, 0, _count);
                _rate=1f; _back=false; _previous=0d; _next=_count=0;
            }
        }
    }
}
