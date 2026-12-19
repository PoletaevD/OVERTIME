using UnityEngine;
using UnityEngine.SceneManagement;

namespace Overtime
{
    // A single musical transport survives the short gap between unloading the lobby
    // and acquiring the next scene's score. It is never a listener or a gameplay clock.
    internal sealed class ShiftConductor : MonoBehaviour
    {
        internal static readonly string[] Parts =
        {
            "Shift", "Overrun", "Lockdown", "Refracted", "Pursuit", "ExecutorOath", "ExecutorFracture"
        };
        private static ShiftConductor s_current;
        private readonly AudioSource[] _stems = new AudioSource[ShiftArrangement.Layers];
        private readonly AudioClip[] _cues = new AudioClip[(int)ShiftCue.Reconciled+1];
        private readonly ShiftArrangement _mix = new();
        private AudioSource _accent;
        private ShiftScore _owner;
        private double _anchor;
        private double _released;
        private bool _ready;
        private float _cueGain;

        internal double Elapsed => System.Math.Max(0d,AudioSettings.dspTime-_anchor);
        internal ShiftArrangement Mix => _mix;
        internal AudioSource Track(int index) => _stems[index];
        internal int CuesPlayed { get; private set; }
        internal ShiftCue LastCue { get; private set; }
        internal bool HasCue(ShiftCue cue) => _cues[(int)cue]!=null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetConductor() => s_current = null;

        internal static ShiftConductor Acquire(ShiftScore owner)
        {
            if (s_current == null)
            {
                s_current = new GameObject("MERIDIAN / Music transport").AddComponent<ShiftConductor>();
                DontDestroyOnLoad(s_current.gameObject);
                s_current.Open();
            }
            s_current._owner = owner;
            s_current._released = 0;
            s_current._mix.NewRoom();
            return s_current;
        }

        internal void Release(ShiftScore owner)
        {
            if (_owner != owner) return;
            _owner = null;
            _released = Time.realtimeSinceStartupAsDouble;
        }

        private void LateUpdate()
        {
            if (!_ready || _owner != null || _released <= 0d) return;
            var scene = SceneManager.GetActiveScene();
            if ((scene.name == MeridianShell.TitleScene || scene.name == MeridianShell.RunScene)
                && Time.realtimeSinceStartupAsDouble - _released < .7d) return;
            if (s_current == this) s_current = null;
            Destroy(gameObject);
        }

        private void Open()
        {
            for (int i=0;i<_stems.Length;++i)
            {
                var source = Bus();
                source.clip = Resources.Load<AudioClip>("Meridian Score/"+Parts[i]);
                source.loop = true;
                source.priority = 12+i;
                _stems[i] = source;
                var clip = source.clip;
                if (clip == null) continue;
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            }
            _accent = Bus();
            _accent.priority = 10;
            for (int i=1;i<_cues.Length;++i)
                _cues[i]=Resources.Load<AudioClip>("Meridian Score/"+(ShiftCue)i);
            _anchor = AudioSettings.dspTime+.175d;
            foreach (var source in _stems)
                if (source.clip != null) source.PlayScheduled(_anchor);
            _ready = true;
        }

        private AudioSource Bus()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            source.ignoreListenerPause = true;
            source.ignoreListenerVolume = true;
            source.volume = 0f;
            source.pitch = 1f;
            return source;
        }

        internal void Conduct(ShiftScore owner,ShiftMood mood, TemporalMode mode, bool ducked, float master, float warningGain=1f)
        {
            if (owner!=_owner || !_ready) return;
            float dt = Time.unscaledDeltaTime;
            var cue = _mix.Step(Elapsed,dt,mood,mode,ducked,master);
            for (var i=0;i<_stems.Length;++i) _stems[i].volume = _mix.Level(i)*warningGain;
            _cueGain = Mathf.MoveTowards(_cueGain,ducked ? 0f : master,dt*9f);
            _accent.volume = _cueGain*warningGain;
            if (cue==ShiftCue.None || master <= 0f) return;
            var clip = _cues[(int)cue];
            if (clip == null) return;
            LastCue = cue;
            CuesPlayed++;
            _accent.PlayOneShot(clip,cue switch
            {
                ShiftCue.Reconciled => .48f,
                ShiftCue.PursuitPhase or ShiftCue.OverdrivePhase => .34f,
                _ => .20f
            });
        }
    }
}
