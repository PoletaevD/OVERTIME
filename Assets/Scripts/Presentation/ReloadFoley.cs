using UnityEngine;
using UnityEngine.Audio;

namespace Overtime
{
    // One small PCM per mechanical beat. The display's live reload progress is the clock;
    // no delayed invoke, pitch-stretched montage, seek, or coroutine can drift or replay it.
    internal sealed class ReloadFoley
    {
        private const string Root = "Meridian Audio/Reload Foley/";
        private static readonly string[] s_names = { "Unlock", "Eject", "Return", "Seat" };
        private static readonly float[] s_gain = { .47f, .58f, .50f, .62f };
        private readonly AudioSource _voice;
        private readonly TemporalSoundTransport _transport;
        private readonly AudioClip[,] _clips = new AudioClip[(int)WeaponId.SeveranceMkII + 1, 4];
        private readonly AudioClip[] _phaseRail = new AudioClip[4];
        private int _identity, _magazine, _lastCue = -1;
        private float _previous;
        private bool _active, _resync;

        internal ReloadFoley(GameObject host, AudioMixerGroup bus, bool beat, TemporalSoundTransport transport = null)
        {
            _transport = transport;
            _voice = host.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 0f;
            _voice.priority = 93;
            _voice.outputAudioMixerGroup = bus;
            for (var i = 0; i < s_names.Length; ++i)
            {
                if (beat) _phaseRail[i] = Resources.Load<AudioClip>(Root + "PhaseRail " + s_names[i]);
                else foreach (WeaponId id in System.Enum.GetValues(typeof(WeaponId)))
                    _clips[(int)id, i] = Resources.Load<AudioClip>(Root + id + " " + s_names[i]);
            }
        }

        internal void Interrupt(bool resync)
        {
            _voice.Stop();
            _active = false;
            _resync = resync;
            _lastCue = -1;
        }

        internal void Present(WeaponId id, bool beat, int identity, bool active, float progress, int magazine)
        {
            // A genuine refill permits the seat click to decay past the final pose.
            // A cancel never preserves an eject/return or an uncommitted seat.
            if (!active)
            {
                if (_active && (_lastCue != 3 || _identity != identity || magazine <= _magazine)) Interrupt(false);
                _active = false;
                _resync = false;
                return;
            }

            var stable = _active && _identity == identity;
            var first = _resync || stable && progress < _previous ? progress : stable ? _previous : -1f;
            if (!stable || progress < _previous)
            {
                _voice.Stop();
                _magazine = magazine;
                _lastCue = -1;
            }
            _resync = false;
            _active = true;
            _identity = identity;
            _previous = progress;

            var step = Crossing(id, beat, first, progress);
            if (step < 0) return;
            var clip = beat ? _phaseRail[step] : _clips[(int)id, step];
            if (clip == null) return;
            _voice.Stop();
            _lastCue = step;
            _voice.clip = clip;
            _voice.volume = s_gain[step];
            _voice.pitch = 1f;
            if (_transport != null) _transport.Play(_voice, true);
            else _voice.Play();
        }

        internal static int Crossing(WeaponId id, bool beat, float previous, float now)
        {
            var a = ReloadViewportMotion.Timing(id, beat);
            var (open, seat) = beat ? (.060f, .854f) : id switch
            {
                WeaponId.Directive => (.080f, .815f),
                WeaponId.Termination => (.075f, .867f),
                WeaponId.Deadline => (.103f, .785f),
                WeaponId.SeveranceMkII => (.113f, .883f),
                _ => (.090f, .851f)
            };
            // Use the display's exit/return curve directly. A large catch-up frame
            // gets only the newest beat; stale sounds do not fire on resume.
            if (Crossed(previous, now, seat)) return 3;
            if (Crossed(previous, now, a.Return + (a.Seat - a.Return) * .19f)) return 2;
            if (Crossed(previous, now, a.Leave + (a.Out - a.Leave) * .23f)) return 1;
            if (Crossed(previous, now, open)) return 0;
            return -1;
        }

        private static bool Crossed(float previous, float now, float marker) =>
            previous < marker && now >= marker && now - marker <= .155f;
    }
}
