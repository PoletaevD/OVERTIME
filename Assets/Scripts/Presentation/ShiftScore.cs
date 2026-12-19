using UnityEngine;

namespace Overtime
{
    internal static class ShiftSettings
    {
        private const string Prefix = "Overtime.Shift.";
        private static bool _loaded;
        internal static float Music { get; set; }
        internal static float Effects { get; set; }
        internal static float LookSpeed { get; set; }
        internal static bool ReduceMotion { get; set; }
        internal static bool EdgeHud { get; set; }
        private static bool _runInBackground;
        internal static bool RunInBackground
        {
            get => _runInBackground;
            set
            {
                _runInBackground = value;
                Application.runInBackground = value;
            }
        }

        internal static bool AllowsSimulation(bool hasFocus) => hasFocus || RunInBackground;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => _loaded = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        internal static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            Music = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Music",.78f));
            Effects = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Effects",.88f));
            LookSpeed = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "LookSpeed",1f),.25f,2.5f);
            EdgeHud = PlayerPrefs.GetInt(Prefix + "EdgeHud",1)!=0;
            ReduceMotion = PlayerPrefs.GetInt(Prefix + "ReducedMotion",0)!=0;
            RunInBackground = PlayerPrefs.GetInt(Prefix + "RunInBackground", 0) != 0;
        }

        internal static void Save()
        {
            PlayerPrefs.SetFloat(Prefix + "Music",Music);
            PlayerPrefs.SetFloat(Prefix + "Effects",Effects);
            PlayerPrefs.SetFloat(Prefix + "LookSpeed",LookSpeed);
            PlayerPrefs.SetInt(Prefix + "ReducedMotion",ReduceMotion ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "EdgeHud",EdgeHud?1:0);
            PlayerPrefs.SetInt(Prefix + "RunInBackground", RunInBackground ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    // Downbeats share a DSP anchor. Fade stems rather than changing playback speed or restarting a loop.
    internal sealed class ShiftScore : MonoBehaviour
    {
        private const string Root = "Meridian Score/";
        internal ShiftConductor Conductor { get; private set; }
        private float _contactAge;
        private double _alertUntil;
        private readonly AudioSource[] _spatial = new AudioSource[3];
        private int _next;
        private AudioSource _ui;
        private AudioClip _select, _commit, _arrival, _warn, _arc, _reward;
        private SectorRoute _route;
        private TemporalDirector _director;
        private RoomRuntime _lastRoom;
        private AnnexBroadcast _annex;

        private float _originalVolume;
        private bool _initialized;
        internal bool Ducked { get; set; }

        internal void Bind(SectorRoute route, TemporalDirector director)
        {
            _route = route;
            _director = director;
            MeridianSpatialAudio.BindRoute(_director,route);
            _originalVolume = AudioListener.volume;
            _initialized = true;
            _ui = gameObject.AddComponent<AudioSource>();
            _ui.playOnAwake = false;
            _ui.ignoreListenerPause = true;
            _select = Load("Select");
            _commit = Load("Commit");
            _arrival = Load("Arrival");
            _warn = Load("Tripwire");
            _arc = Load("Arc");

            _reward = Load("Certified");
            Conductor = ShiftConductor.Acquire(this);
            if (route == null) return;
            _director.DirectionalDamage += Alert;
            _director.FieldSound += Field;
            for (var i = 0; i < _spatial.Length; i++)
            {
                var voice = new GameObject("Shift / lane signal");
                voice.transform.SetParent(transform,false);
                var source = voice.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = .68f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 4;
                source.maxDistance = 28;
                source.dopplerLevel = 0f;
                _spatial[i] = source;
            }
        }

        private AudioClip Load(string id) => Resources.Load<AudioClip>(Root+id);

        private void Alert(Vector3 source, int amount)
        {
            if (amount>0) _alertUntil = Conductor.Elapsed+1.45;
        }

        private void Update()
        {
            if (!_initialized || Conductor == null) return;
            AudioListener.volume = ShiftSettings.Effects;
            if (_route != null && _route.ActiveRoom != _lastRoom)
            {
                _lastRoom = _route.ActiveRoom;
                _alertUntil = 0;
                _contactAge = 0;
                Conductor.Mix.NewRoom();
                Play(_arrival,.29f);
            }
            var mood = ReadStage();
            var master = ShiftSettings.Music;
            var warning = MeridianSpatialAudio.MusicGain(_director);
            if (_director != null && _director.RewardSelection) master *= .66f;
            var bossOwnsScore = _route?.ActiveRoom?.Encounter.DeadAir?.OwnsScore == true;
            if (bossOwnsScore) master = 0f;
            else if (ConductAnnex(master, warning) && !Ducked) master = 0f;
            Conductor.Conduct(this,mood,_director != null ? _director.Mode : TemporalMode.Normal,Ducked,master,warning);
        }

        private bool ConductAnnex(float master, float warning)
        {
            if (_route == null || _director == null || !_route.Generated || _route.Orientation != null ||
                _route.Finished || !_director.HasLivingPlayer || _route.ActiveRoom == null)
            {
                if (_annex != null) _annex.ResetJourney();
                return false;
            }
            var rank = AnnexBroadcast.Rank(_route.Plan, _route.RoomIndex, _route.CurrentNode, out var rooms);
            if (rank < 0)
            {
                if (_annex != null) _annex.ResetJourney();
                return false;
            }

            if (_annex == null) _annex = gameObject.AddComponent<AnnexBroadcast>();
            return _annex.Conduct(rank, rooms, Ducked || Time.timeScale <= 0f, master, warning);
        }

        internal bool TryAnnexPreviewSeconds(double clock, out double seconds)
        {
            seconds = 0d;
            return _annex != null && _annex.TryPreviewSeconds(clock, out seconds);
        }

        internal bool TakeAnnexBroadcast(double clock, out AnnexBroadcastHandoff take)
        {
            take = default;
            return _annex != null && _annex.TryTake(clock, out take);
        }

        private ShiftMood ReadStage()
        {
            if (_route == null || _route.Orientation != null) return ShiftMood.Lobby;
            if (_route.Finished) return ShiftMood.Victory;
            if (_route.Transferring || _route.InPassage || _route.ActiveRoom == null) return ShiftMood.Transit;
            var room = _route.Current;
            if (room.Boss != null && room.Boss.State.Stage is ExecutorStage.Collapse or ExecutorStage.Defeated)
                return ShiftMood.Victory;
            if (room.Registrar != null && room.Registrar.State.Beat is MeridianRegistrar.Beat.Collapse or MeridianRegistrar.Beat.Done)
                return ShiftMood.Victory;
            if (room.State == EncounterState.Waiting) return ShiftMood.Transit;
            if (room.State != EncounterState.Active || _director.RewardSelection || !_director.HasLivingPlayer)
            {
                _contactAge = 0;
                return ShiftMood.Release;
            }
            if (room.Registrar is { } registrar)
            {
                float strength = registrar.Health.PreciseCurrent / registrar.Health.Maximum;
                return strength <= .35f ? ShiftMood.Overdrive : strength <= .62f ? ShiftMood.Pursuit : ShiftMood.Lockdown;
            }
            if (room.Boss != null)
                return room.Boss.State.Phase switch
                {
                    ExecutorPhase.Overdrive => ShiftMood.Overdrive,
                    ExecutorPhase.Pursuit => ShiftMood.Pursuit,
                    _ => ShiftMood.Lockdown
                };
            if (!Ducked) _contactAge += Time.unscaledDeltaTime;
            if (_contactAge < 1.85f) return ShiftMood.Contact;
            var health = _director.ControlledPlayer.Combat.Health;
            bool pressure = room.ActiveEnemies >= 7 || health.Current * 3 <= health.Maximum
                || _alertUntil > Conductor.Elapsed || _route.EnemyProjectiles.ActiveCount >= 5;
            return pressure ? ShiftMood.Pressure : ShiftMood.Contact;
        }

        private void Field(FieldCue cue, Vector3 position)
        {
            if (cue == FieldCue.RoomClear) Play(_reward,.28f);
        }

        internal void Trigger(Vector3 position, bool firing)
        {
            var clip = firing ? _arc : _warn;
            if (clip == null) return;
            MeridianSpatialAudio.Warn(_director,firing?.22f:.74f);
            var source = _spatial[_next];
            _next = (_next+1)%_spatial.Length;
            source.transform.position = position;
            source.PlayOneShot(clip,firing?.43f:.51f);
        }

        internal void Select() => Play(_select,.36f);
        internal void Commit() => Play(_commit,.45f);

        private void Play(AudioClip clip,float volume)
        {
            if (clip != null) _ui.PlayOneShot(clip,volume);
        }

        private void OnDestroy()
        {
            if (!_initialized) return;
            if (_director != null)
            {
                _director.FieldSound -= Field;
                _director.DirectionalDamage -= Alert;
            }
            if (Conductor != null) Conductor.Release(this);
            AudioListener.volume = _originalVolume;
        }
    }
}
