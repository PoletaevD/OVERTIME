using UnityEngine;
using UnityEngine.Audio;

namespace Overtime
{
    // One bank for the active player. Distance comes from supported travel, not
    // unscaled time: standing against a wall or holding the pause menu is silent.
    internal sealed class MeridianFootfalls
    {
        internal enum Sole { Ceramic, Metal, Glass, Magnet }
        internal enum Motion { Walk, Sprint, Land, Jump }

        internal sealed class Stride
        {
            private float _travel;
            private float _gap;
            private bool _moving;
            private bool _fast;
            internal bool Fast => _fast;

            internal void Reset(float gap = 0f)
            {
                _gap = gap;
                _travel = 0f;
                _moving = false;
                _fast = false;
            }

            internal bool Advance(float distance, float speedRatio, float seconds)
            {
                _gap = Mathf.Max(0f, _gap - seconds);
                if (seconds <= 0f || distance > 1.15f || speedRatio < .085f)
                {
                    Reset(_gap);
                    return false;
                }

                _fast = speedRatio > (_fast ? .68f : .79f);
                var step = Mathf.Lerp(1.33f, 2.26f, Mathf.SmoothStep(0f, 1f, speedRatio));
                if (!_moving && distance > .005f)
                {
                    _moving = true;
                    _travel = step * .50f;
                }

                _travel += distance;
                if (_travel < step || _gap > 0f || distance < .001f) return false;
                _travel %= step;
                _gap = .135f;
                return true;
            }
        }

        private readonly AudioClip[,,] _clips = new AudioClip[4, 4, 4];
        private readonly AudioSource[] _voices = new AudioSource[3];
        private readonly TemporalSoundTransport _transport;
        private readonly Stride _stride = new();
        private Vector3 _prior;
        private Collider _surface;
        private ImpactSurface _skin;
        private Sole _sole;
        private bool _tracking;
        private int _variant;
        private int _voice;
        private double _lastContact = double.NegativeInfinity;

        internal MeridianFootfalls(GameObject root, AudioMixerGroup bus, TemporalSoundTransport transport)
        {
            _transport = transport;
            for (var i = 0; i < _voices.Length; i++)
            {
                var voice = root.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.priority = 154;
                voice.outputAudioMixerGroup = bus;
                _voices[i] = voice;
            }

            foreach (Sole sole in System.Enum.GetValues(typeof(Sole)))
            foreach (Motion motion in System.Enum.GetValues(typeof(Motion)))
            for (var i = 0; i < 4; i++)
                _clips[(int)sole, (int)motion, i] = Resources.Load<AudioClip>($"Meridian Audio/Pulse/Feet/{sole}{motion}{i + 1}");
        }

        internal static Sole Resolve(ImpactSurface skin, bool magnetic, Vector3 up)
        {
            if (magnetic || up.y < .45f || skin == ImpactSurface.Grip) return Sole.Magnet;
            return skin == ImpactSurface.Alloy ? Sole.Metal : skin == ImpactSurface.Optical ? Sole.Glass : Sole.Ceramic;
        }

        private Sole Read(GravityMotor motor)
        {
            if (motor.Surface == null) return _sole;
            if (_surface != motor.Surface)
            {
                _surface = motor.Surface;
                _skin = CombatImpactSurface.At(_surface);
            }
            return _sole = Resolve(_skin, motor.Magnetic, motor.Up);
        }

        internal void Quiet()
        {
            _tracking = false;
            _stride.Reset();
            foreach (var source in _voices)
                if (source.isPlaying) source.Stop();
        }

        internal void Tick(GravityMotor motor, float seconds, AudioClip fallback)
        {
            var current = motor.transform.position;
            if (!motor.Grounded || motor.Transitioning)
            {
                _tracking = false;
                _stride.Reset(.075f);
                return;
            }

            var distance = _tracking ? Vector3.ProjectOnPlane(current - _prior, motor.Up).magnitude : 0f;
            _prior = current;
            _tracking = true;
            var sole = Read(motor);
            if (!_stride.Advance(distance, motor.SpeedRatio, seconds)) return;
            var step = _stride.Fast ? Motion.Sprint : Motion.Walk;
            Play(sole, step, Mathf.Lerp(.215f, .345f, motor.SpeedRatio), fallback);
        }

        internal void Contact(GravityMotor motor, Motion motion, float gain, AudioClip fallback)
        {
            _tracking = false;
            _stride.Reset(.118f);
            var now = AudioSettings.dspTime;
            if (now - _lastContact < .075d) return;
            _lastContact = now;
            // Jump clears the motor's collider immediately before its event.
            // Retain the last real contact rather than raycasting under the player.
            Play(Read(motor), motion, gain, fallback);
        }

        private void Play(Sole sole, Motion action, float gain, AudioClip fallback)
        {
            var index = _variant++ & 7;
            var take = index switch { 0 or 6 => 0, 1 or 4 => 1, 3 or 7 => 3, _ => 2 };
            var source = _voices[_voice];
            _voice = (_voice + 1) % _voices.Length;
            source.Stop();
            source.clip = _clips[(int)sole, (int)action, take] ?? fallback;
            source.volume = gain;
            source.panStereo = action is Motion.Walk or Motion.Sprint ? ((index & 1) == 0 ? -.068f : .068f) : 0f;
            source.pitch = .977f + (index * 5 % 8) * .0065f;
            if (source.clip != null) _transport.Play(source, true);
        }
    }
}
