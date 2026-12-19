using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Overtime
{
    // One world-space bus per director. All emitters are subordinate to that
    // scene, not persistent singletons. No velocity from an external clock is
    // allowed to influence gameplay or the director's recorded frames.
    [DefaultExecutionOrder(80)]
    [DisallowMultipleComponent]
    internal sealed class MeridianSpatialAudio : MonoBehaviour
    {
        private const string Root = "Meridian Spatial/";
        private const int Transients = 7;

        private enum Accent { Rupture, Skitter, Gather, Seal }

        private sealed class Bed
        {
            internal Transform Owner;
            internal RoomRuntime Room;
            internal AudioSource Direct, Wet;
            internal float Level, Length, Offset, LastZ;
            internal bool HadSample, Tram, Playing;
            internal double Anchor;
        }

        private sealed class Voice
        {
            internal Transform Owner;
            internal AudioSource Source;
            internal Accent Kind;
            internal float Level;
            internal bool Gated;
        }

        private readonly List<Bed> _beds = new(8);
        private readonly Voice[] _voices = new Voice[Transients];
        private readonly AudioClip[] _clips = new AudioClip[8];
        private TemporalDirector _director;
        private SectorRoute _route;
        private AudioMixerGroup _environment;
        private AudioMixerGroup _temporal;
        private double _warningUntil, _world;
        private float _music = 1f, _quiet = 1f, _idle;
        private bool _ready;

        private static MeridianSpatialAudio Require(TemporalDirector director)
        {
            if (director == null)
                return null;
            if (!director.TryGetComponent<MeridianSpatialAudio>(out var bus))
            {
                bus = director.gameObject.AddComponent<MeridianSpatialAudio>();
                bus.Open(director);
            }
            return bus;
        }

        internal static void BindRoute(TemporalDirector director, SectorRoute route)
        {
            var bus = Require(director);
            if (bus != null)
                bus._route = route;
        }

        internal static void AttachRoom(TemporalDirector director, RoomRuntime room, string identity, int side, float width, float roof, float length, int layout)
        {
            if (room == null || director == null)
                return;
            var bus = Require(director);
            foreach (var bed in bus._beds)
                if (bed.Owner == room.transform)
                    return;

            var shaft = identity is "shaft" or "annex-vault" or "annex-cold" or "lockdown";
            var machine = identity is "turbine" or "power" or "annex-spool" or "annex-relay" or "processing";
            var id = shaft ? "Shaft Pressure" : machine ? "Servo Rhythm" : "Plenum Drift";
            var clip = Resources.Load<AudioClip>(Root+id);
            if (clip == null)
                return;

            var offset = new Vector3(side*width*(shaft?.56f:.67f), Mathf.Max(1f,roof-.70f),
                length*(.31f+Mathf.Abs(layout%4)*.105f));
            var source = bus.Create(room.transform, "MERIDIAN ambience / "+id, offset, bus._environment, .86f, 4.7f, 29f, 224);
            source.clip = clip;
            source.loop = true;
            bus._beds.Add(new Bed { Owner=room.transform, Room=room, Direct=source,
                Level=shaft?.178f:machine?.143f:.110f, Offset=layout*1.173f });
        }

        // Optional authoring hook for a moving prop that actually deserves its
        // own small perspective cue. Not a second constant layer in every room.
        internal static void AttachMechanism(TemporalDirector director, Transform moving, RoomRuntime room, float level = .076f)
        {
            if (moving == null || director == null)
                return;
            var bus = Require(director);
            foreach (var bed in bus._beds)
                if (bed.Owner == moving)
                    return;
            var clip = Resources.Load<AudioClip>(Root+"Servo Rhythm");
            if (clip == null)
                return;
            var source = bus.Create(moving, "MERIDIAN ambience / moving relay", Vector3.zero, bus._environment, 1f, 2.1f, 12.5f, 230);
            source.clip = clip;
            source.loop = true;
            bus._beds.Add(new Bed { Owner=moving, Room=room, Direct=source,
                Level=Mathf.Clamp(level,0f,.129f), Offset=2.19f });
        }

        internal static void AttachTram(TemporalDirector director, Transform tram, float length)
        {
            if (director == null || tram == null || tram.parent == null || length < 10f)
                return;
            var bus = Require(director);
            foreach (var bed in bus._beds)
                if (bed.Owner == tram)
                    return;
            var motor = Resources.Load<AudioClip>(Root+"Tram Motor");
            var reflection = Resources.Load<AudioClip>(Root+"Tram Gallery");
            if (motor == null || reflection == null)
                return;

            var direct = bus.Create(tram, "Meridian tram / rolling stock", Vector3.up*1.55f, bus._environment, 1f, 4.2f, 36f, 211);
            var wall = new Vector3(tram.localPosition.x*.53f,2.4f,length*.52f);
            var wet = bus.Create(tram.parent, "Meridian tram / gallery return", wall, bus._environment, .76f, 6.8f, 39f, 217);
            direct.clip = motor;
            wet.clip = reflection;
            direct.loop = wet.loop = true;
            bus._beds.Add(new Bed { Owner=tram, Room=tram.GetComponentInParent<RoomRuntime>(),
                Direct=direct, Wet=wet, Length=length, Tram=true, Offset=1.84f });
        }

        // Keeping transients out of recorded frames prevents repeated sounds
        // when an old snapshot is shown more than once.
        internal static bool Break(TemporalDirector director, Transform owner, bool optical) =>
            owner != null && Publish(director, owner, owner.position, optical, Accent.Rupture);

        internal static void Debris(TemporalDirector director, Transform owner, Vector3 contact, bool optical) =>
            Publish(director, owner, contact, optical, Accent.Skitter);

        internal static void Scrub(TemporalDirector director, Transform owner, bool optical)
        {
            if (owner != null && director != null && director.WorldTimeline?.Direction == TemporalDirection.Reverse)
                Publish(director, owner, owner.position, optical, Accent.Gather);
        }

        internal static void Restore(TemporalDirector director, Transform owner, bool optical)
        {
            if (owner == null || director == null || director.WorldTimeline?.Direction != TemporalDirection.Reverse)
                return;
            var bus = Require(director);
            foreach (var voice in bus._voices)
                if (voice.Owner == owner)
                    voice.Gated = true;
            bus.Post(owner,owner.position,optical,Accent.Seal);
        }

        internal static void Warn(TemporalDirector director, float holdSeconds)
        {
            if (director == null || director.WorldTimeline?.Direction == TemporalDirection.Reverse)
                return;
            var bus = Require(director);
            bus.Hold(holdSeconds);
        }

        internal static float MusicGain(TemporalDirector director) =>
            director != null && director.TryGetComponent<MeridianSpatialAudio>(out var bus) ? bus._music : 1f;

        private static bool Publish(TemporalDirector director, Transform owner, Vector3 position, bool optical, Accent kind)
        {
            var bus = Require(director);
            return bus != null && owner != null && bus.Post(owner,position,optical,kind);
        }

        private void Open(TemporalDirector director)
        {
            _director = director;
            ShiftSettings.Load();
            var mixer = Resources.Load<AudioMixer>("Meridian SFX");
            _environment = Group(mixer,"Environment");
            _temporal = Group(mixer,"Temporal Effects");
            for (int i=0; i<_voices.Length; i++)
            {
                var voice = Create(transform,"MERIDIAN acoustic / transient",Vector3.zero,_environment,1f,2.6f,19f,147);
                _voices[i] = new Voice { Source=voice };
            }
            string[] names = { "Optical Rupture", "Optical Skitter", "Optical Gather", "Optical Seal",
                               "Enamel Rupture", "Enamel Skitter", "Enamel Gather", "Enamel Seal" };
            for (int i=0; i<_clips.Length; i++)
                _clips[i] = Resources.Load<AudioClip>(Root+names[i]);

            _director.FieldSound += Field;
            _ready = true;
        }

        private static AudioMixerGroup Group(AudioMixer mixer, string name)
        {
            var matches = mixer != null ? mixer.FindMatchingGroups(name) : null;
            return matches is { Length: >0 }? matches[0]:null;
        }

        private AudioSource Create(Transform parent, string name, Vector3 point, AudioMixerGroup group,
            float spatial, float near, float far, int priority)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent,false);
            pivot.localPosition=point;
            var source= pivot.gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.ignoreListenerVolume=true; // individual Effects gain; never square it
            source.outputAudioMixerGroup=group;
            source.spatialBlend=spatial;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.minDistance=near;
            source.maxDistance=far;
            source.dopplerLevel=0f;
            source.priority=priority;
            source.volume=0f;
            return source;
        }

        private bool Post(Transform owner, Vector3 position, bool optical, Accent kind)
        {
            var clip = _clips[(optical?0:4)+(int)kind];
            if (clip == null)
                return false;
            if (!isActiveAndEnabled || Time.timeScale<=0f || ShiftSettings.Effects<=.001f)
                return true; // handled but intentionally inaudible, no fallback

            bool reverse = _director.WorldTimeline?.Direction == TemporalDirection.Reverse;
            bool backwardCue = kind is Accent.Gather or Accent.Seal;
            if (reverse != backwardCue)
                return true;

            Voice best = null;
            Voice free = null;
            foreach (var voice in _voices)
            {
                if (voice.Source.isPlaying && voice.Owner == owner && voice.Kind == kind && !voice.Gated)
                {
                    if (kind is Accent.Skitter or Accent.Gather)
                        return true;
                    voice.Gated = true;
                }
                if (!voice.Source.isPlaying)
                {
                    free ??= voice;
                    continue;
                }
                if (best == null || (voice.Gated && !best.Gated) ||
                    (voice.Gated == best.Gated && voice.Source.volume < best.Source.volume))
                    best = voice;
            }
            best = free ?? best;
            if (best == null)
                return true;
            if (best.Source.isPlaying && !best.Gated && (kind is Accent.Skitter or Accent.Gather) && best.Source.volume>.105f)
                return true;

            if (best.Source.isPlaying)
                best.Source.Stop();
            best.Owner=owner;
            best.Kind=kind;
            best.Gated=false;
            best.Level=kind switch
            {
                Accent.Rupture=>optical?.51f:.47f,
                Accent.Skitter=>optical?.35f:.32f,
                Accent.Gather=>.285f,
                _=>.34f
            };
            var source=best.Source;
            source.transform.position=position;
            source.clip=clip;
            source.outputAudioMixerGroup=backwardCue ? _temporal : _environment;
            source.priority=kind==Accent.Rupture ? 122 : 153;
            source.pitch=reverse ? 1f : _director.Mode==TemporalMode.BulletTime ? .72f : 1f;
            source.volume=best.Level*ShiftSettings.Effects*Mathf.Lerp(.54f,1f,_quiet);
            source.Play();
            return true;
        }


        private void Field(FieldCue cue, Vector3 position)
        {
            if (_director.WorldTimeline?.Direction==TemporalDirection.Reverse)
                return;
            if (cue==FieldCue.TrapWarn)
                Hold(.69f);
            else if (cue is FieldCue.LaserLive or FieldCue.GridLive)
                Hold(.28f);
        }

        private void Hold(float seconds)
        {
            var until=Time.realtimeSinceStartupAsDouble+Mathf.Clamp(seconds,.05f,2.1f);
            if (until>_warningUntil)
                _warningUntil=until;
        }

        private bool ActorsTelegraphing(RoomRuntime room)
        {
            var encounter=room?.Encounter;
            if (encounter==null || encounter.State!=EncounterState.Active)
                return false;
            if (encounter.Boss!=null)
                return encounter.Boss.State.Stage is ExecutorStage.Telegraph or ExecutorStage.Windup;
            return encounter.Registrar!=null && encounter.Registrar.State.Beat==MeridianRegistrar.Beat.Tell;
        }

        private void LateUpdate()
        {
            if (!_ready || _director==null)
                return;
            var timeline=_director.WorldTimeline;
            bool reverse=timeline?.Direction==TemporalDirection.Reverse;
            var world=timeline?.Position ?? 0d;
            var dt=Mathf.Clamp(Time.unscaledDeltaTime,0f,.10f);
            if (System.Math.Abs(world-_world)<.00001d)
                _idle+=dt;
            else
                _idle=0f;
            _world=world;

            bool paused=Time.timeScale<=0f || !_director.isActiveAndEnabled;
            bool warning=!reverse && !paused &&
                (Time.realtimeSinceStartupAsDouble<_warningUntil || ActorsTelegraphing(_route?.ActiveRoom));
            _music=Mathf.MoveTowards(_music,warning?.47f:1f,dt*(warning?15f:2.1f));
            _quiet=Mathf.MoveTowards(_quiet,warning?.25f:1f,dt*(warning?19f:1.9f));

            var settings=Mathf.Clamp01(ShiftSettings.Effects);
            var active=_route?.ActiveRoom;
            var mute=_route!=null && _route.Transferring;
            var ambient=settings*_quiet * (_director.RewardSelection?.57f:1f);
            float speed=reverse?.59f:Mathf.Clamp(timeline?.Rate ?? 1f,.33f,1.30f);
            if (reverse)
                ambient*=.43f;
            for (int i=_beds.Count-1; i>=0; i--)
            {
                var bed=_beds[i];
                if (bed.Owner==null || bed.Direct==null)
                {
                    if (bed.Wet!=null)
                        Destroy(bed.Wet.gameObject);
                    _beds.RemoveAt(i);
                    continue;
                }

                bool audible=!paused && !mute && (_route==null || bed.Room==null || active==bed.Room);
                var gain=audible?ambient:0f;
                if (bed.Tram)
                {
                    var z=bed.Owner.localPosition.z;
                    var travel=z-bed.LastZ;
                    var vz=bed.HadSample && dt>.001f && Mathf.Abs(travel)<4f
                        ? Mathf.Clamp(travel/dt,-6.8f,6.8f) : 0f;
                    bed.LastZ=z;
                    bed.HadSample=true;
                    // Sample the portal from the current tram, then a short
                    // delayed return on the near glass. No transition pop
                    // when the car has looped around outside the gallery.
                    var wing=Portal(z,bed.Length,false);
                    var room=Portal(z-.30f*vz,bed.Length,true);
                    if (_idle>.25f || _director.ReducedMotion)
                        gain=0f;
                    float anisotropy=Mathf.Lerp(.78f,1.03f,Mathf.Abs(vz)/6.8f);
                    TramPair(bed,gain*wing*.202f*anisotropy,gain*room*.208f,speed,world,dt);
                }
                else
                {
                    if (_route!=null && _route.InPassage)
                        gain *= .38f;
                    if (_idle>.25f)
                        gain *= .48f;
                    FadeBed(bed.Direct,gain*bed.Level,speed,world+bed.Offset,dt);
                }
            }

            foreach (var voice in _voices)
            {
                var source=voice.Source;
                if (!source.isPlaying)
                    continue;
                if (voice.Owner==null || !voice.Owner.gameObject.activeInHierarchy || paused || mute ||
                    (reverse && (voice.Kind is Accent.Rupture or Accent.Skitter)) ||
                    (!reverse && voice.Kind==Accent.Gather))
                    voice.Gated=true;
                var gain=voice.Gated?0f:voice.Level*settings*Mathf.Lerp(.47f,1f,_quiet);
                source.volume=Mathf.MoveTowards(source.volume,gain,dt*12.4f);
                if (source.volume<=.0002f && gain<=.0002f)
                {
                    source.Stop();
                    continue;
                }
                var pitch=voice.Kind is Accent.Gather or Accent.Seal ? 1f :
                    _director.Mode==TemporalMode.BulletTime ? .72f : 1f;
                source.pitch=Mathf.MoveTowards(source.pitch,pitch,dt*4.5f);
            }
        }

        internal static float Portal(float z,float length,bool reflections)
        {
            float margin=reflections?7.90f:6.55f;
            float neck=reflections?1.18f:4.7f;
            var left=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-margin,neck,z));
            var right=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(length+margin,length-neck,z));
            return left*right;
        }

        private static void Begin(AudioSource source,double world,double schedule=-1d)
        {
            var clip=source.clip;
            if (clip==null || clip.samples<1 || clip.frequency<1)
                return;
            var duration=clip.samples/(double)clip.frequency;
            var phase=world-System.Math.Floor(world/duration)*duration;
            source.timeSamples=Mathf.Clamp((int)(phase*clip.frequency),0,clip.samples-1);
            if (schedule>=0d)
                source.PlayScheduled(schedule);
            else
                source.Play();
        }

        private static void TramPair(Bed bed,float direct,float wet,float rate,double world,float dt)
        {
            bool wanted=direct>.0014f || wet>.0014f;
            if (wanted && !bed.Playing)
            {
                bed.Anchor=AudioSettings.dspTime+.065d;
                bed.Direct.pitch=bed.Wet.pitch=rate;
                bed.Direct.volume=bed.Wet.volume=0f;
                Begin(bed.Direct,world+bed.Offset,bed.Anchor);
                Begin(bed.Wet,world+bed.Offset,bed.Anchor);
                bed.Playing=true;
            }
            if (bed.Playing && AudioSettings.dspTime>=bed.Anchor)
            {
                BlendGain(bed.Direct,direct,rate,dt);
                BlendGain(bed.Wet,wet,rate,dt);
            }
            // Keep their lead/return correlation even when one side fades out.
            // Neither can restart independently while a play is scheduled.
            if (!wanted && bed.Playing && bed.Direct.volume<=.0014f && bed.Wet.volume<=.0014f
                && AudioSettings.dspTime>bed.Anchor+.026d)
            {
                bed.Direct.Stop();
                bed.Wet.Stop();
                bed.Playing=false;
            }
        }

        private static void BlendGain(AudioSource source,float gain,float rate,float dt)
        {
            source.volume=Mathf.MoveTowards(source.volume,gain,dt*(gain>source.volume?1.63f:1.47f));
            source.pitch=Mathf.MoveTowards(source.pitch,rate,dt*2.99f);
        }

        private static void FadeBed(AudioSource source,float gain,float rate,double world,float dt)
        {
            BlendGain(source,gain,rate,dt);
            if (gain>.0014f && !source.isPlaying)
            {
                source.volume=0f;
                Begin(source,world);
            }
            else if (gain<=.0014f && source.volume<=.0014f && source.isPlaying)
                source.Stop();
        }

        private void OnDisable()
        {
            foreach (var bed in _beds)
            {
                bed.Playing=false;
                if (bed.Direct!=null)
                {
                    bed.Direct.Stop();
                    bed.Direct.volume=0f;
                }
                if (bed.Wet!=null)
                {
                    bed.Wet.Stop();
                    bed.Wet.volume=0f;
                }
            }
            foreach (var voice in _voices)
                if (voice?.Source!=null)
                    voice.Source.Stop();
            _music=_quiet=1f;
        }

        private void OnDestroy()
        {
            if (_director!=null)
                _director.FieldSound-=Field;
            // Direct ambience normally dies with its room. Also clean it up
            // when the director alone is deliberately removed by a test.
            foreach (var bed in _beds)
            {
                if (bed.Direct!=null)
                    Destroy(bed.Direct.gameObject);
                if (bed.Wet!=null)
                    Destroy(bed.Wet.gameObject);
            }
        }
    }
}
