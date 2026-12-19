using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Audio;

namespace Overtime
{
    internal enum ExecutorCue
    {
        Start, Protocol, Signal, Charge, Release, Laser, Volley, Bomb, Roll, Launch, Step, Impact, ArmorHit, ReactorHit, Collapse, ReactorLoop, RollLoop, BeamLoop
    }

    internal sealed class ExecutorAudio : MonoBehaviour
    {
        public AudioClip[] Clips;
        public CinemachineImpulseSource Impulse;
        private AudioSource[] _voices;
        private AudioSource _loop;
        private AudioMixerGroup _weaponBus, _motionBus;
        private const int PriorityVoices = 3;
        private int _next, _nextSignal;
        private bool _reversing;
        private TemporalMode _mode;

        private void Awake()
        {
            var mixer = Resources.Load<AudioMixer>("Meridian SFX");
            _weaponBus = FindGroup(mixer, "Enemy Weapons");
            _motionBus = FindGroup(mixer, "Enemy Movement");
            _voices = new AudioSource[9];
            for (var index = 0; index < _voices.Length; index++)
            {
                var signal = index < PriorityVoices;
                _voices[index] = Source(signal ? "Executor warning" : "Executor spatial voice");
                _voices[index].priority = signal ? 52 : 135;
                if (signal) _voices[index].minDistance = 6.3f;
            }
            _loop = Source("Executor motor bus");
            _loop.loop = true;
            _loop.outputAudioMixerGroup = _motionBus;
        }

        private AudioMixerGroup FindGroup(AudioMixer mixer, string title)
        {
            var groups = mixer != null ? mixer.FindMatchingGroups(title) : null;
            return groups is { Length: > 0 } ? groups[0] : null;
        }

        private AudioSource Source(string title)
        {
            var emitter = new GameObject(title).AddComponent<AudioSource>();
            emitter.transform.SetParent(transform, false);
            emitter.playOnAwake = false;
            emitter.spatialBlend = 1f;
            emitter.rolloffMode = AudioRolloffMode.Logarithmic;
            emitter.minDistance = 3.8f;
            emitter.maxDistance = 44f;
            emitter.dopplerLevel = 0f;
            return emitter;
        }

        internal void Play(ExecutorCue cue, Vector3 position, float intensity, TemporalMode mode)
        {
            var clip = Clips[(int)cue];
            if (clip == null) return;
            // Short combat impacts must not steal a charge or protocol announcement.
            var signal = cue is ExecutorCue.Start or ExecutorCue.Protocol or ExecutorCue.Signal or ExecutorCue.Charge
                or ExecutorCue.Roll or ExecutorCue.Laser or ExecutorCue.Launch;
            var slot = signal ? _nextSignal++ % PriorityVoices : PriorityVoices + _next++ % (_voices.Length - PriorityVoices);
            var source = _voices[slot];
            source.Stop();
            source.outputAudioMixerGroup = cue is ExecutorCue.Step or ExecutorCue.Roll or ExecutorCue.Start ? _motionBus : _weaponBus;
            source.clip = clip;
            source.transform.position = position;
            source.volume = Mathf.Clamp01(intensity * .68f);
            source.pitch = Pitch(mode) * (.93f + slot * .014f);
            source.Play();
        }

        internal void Impact(Vector3 position, float strength, TemporalMode mode, bool reduced)
        {
            Play(ExecutorCue.Impact, position, strength, mode);
            if (reduced || Camera.main == null || Impulse == null) return;
            var distance = Vector3.Distance(Camera.main.transform.position, position);
            var falloff = strength >= 2f
                ? Mathf.Lerp(.70f, .27f, Mathf.Clamp01(distance / 36f))
                : Mathf.Lerp(.65f, .09f, Mathf.Clamp01(distance / 25f));
            var away = Vector3.ProjectOnPlane(Camera.main.transform.position - position, Vector3.up).normalized;
            var impulse = (Vector3.down + away * .27f) * (strength * falloff);
            Impulse.GenerateImpulseAtPositionWithVelocity(position, impulse);
        }

        internal void Present(in ExecutorBossController.Frame frame, TemporalMode mode, bool reverse)
        {
            if (_mode != mode || _reversing != reverse)
            {
                foreach (var source in _voices)
                {
                    if (reverse) source.Stop();
                    else source.pitch = Pitch(mode);
                }

                _mode = mode;
                _reversing = reverse;
            }
            if (!frame.Started || frame.Stage == ExecutorStage.Defeated || reverse)
            {
                if (_loop.isPlaying) _loop.Stop();
                return;
            }
            var rolling = frame.Fold > .93f && frame.Stage == ExecutorStage.Execution;
            var beam = frame.Attack == ExecutorAttack.LaserSweep && frame.Stage == ExecutorStage.Execution;
            var cue = rolling ? ExecutorCue.RollLoop : beam ? ExecutorCue.BeamLoop : ExecutorCue.ReactorLoop;
            var clip = Clips[(int)cue];
            if (_loop.clip != clip)
            {
                _loop.Stop();
                _loop.clip = clip;
            }
            if (clip != null && !_loop.isPlaying) _loop.Play();
            _loop.transform.position = frame.Position + frame.SupportNormal * 2f;
            _loop.pitch = Pitch(mode) * (rolling ? Mathf.Lerp(.67f, 1.27f, frame.Speed / 18f) : frame.Phase == ExecutorPhase.Overdrive ? 1.21f : 1f);
            _loop.volume = beam ? .43f : rolling ? .53f : .25f;
        }

        private float Pitch(TemporalMode mode) => mode == TemporalMode.BulletTime ? .62f : 1f;
    }
}

