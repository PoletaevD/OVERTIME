using UnityEngine;
using UnityEngine.Audio;

namespace Overtime
{
    internal sealed class CombatAudio : MonoBehaviour
    {
        // Serialized IDs are deliberately sparse. Never use Enum.GetValues().Length as a slot count.
        private const int Voices = (int)WeaponId.SeveranceMkII + 1;
        private readonly AudioClip[,] _shots = new AudioClip[Voices, 3];
        private readonly AudioClip[] _loads = new AudioClip[Voices];
        private readonly AudioClip[] _arcs = new AudioClip[(int)ArcCue.OvertimeEcho + 1];
        private readonly AudioClip[] _payload = new AudioClip[(int)WeaponPayload.Echo + 1];
        private readonly AudioClip[] _lenses = new AudioClip[System.Enum.GetValues(typeof(WeaponOptic)).Length];
        private readonly double[] _nextArc = new double[(int)ArcCue.OvertimeEcho + 1];
        private readonly double[] _nextContact = new double[(int)WeaponPayload.Echo + 1];
        private AudioClip _discharge;
        private readonly AudioClip[,] _timeCues = new AudioClip[5, 2];
        private readonly int[] _takes = new int[Voices];
        private readonly AudioSource[] _discharges = new AudioSource[6];
        private int _shotIndex;
        private AudioClip _overtimeCharge;
        private AudioClip _chronoImpact;
        private double _lastDischarge = double.NegativeInfinity;
        private bool _suspended;
        private MeridianFootfalls _footfalls;
        private int _guardShotIndex;
        private double _lastGuardAttack = double.NegativeInfinity;
        private readonly AudioClip[] _latches = new AudioClip[Voices];
        private readonly AudioClip[] _dry = new AudioClip[Voices];
        private AudioClip _sightIn;
        private AudioClip _sightOut;
        private bool _throughSight;
        private TemporalMode _mode;
        private AudioClip _weak;
        private AudioClip _kill;
        private AudioClip _wall;
        private AudioClip _landing;
        private AudioClip _jump;
        private AudioClip _magnet;

        [SerializeField] private TemporalDirector _director;
        [SerializeField] private PlaygroundPlayer _player;

        private AudioClip _shot;
        private AudioClip _impact;
        private AudioClip _shield;
        private AudioClip _charge;
        private AudioClip _feed;
        private AudioClip _swap;
        private AudioClip _ricochet;
        private AudioClip _pierce;
        private AudioClip _pickup;
        private AudioClip _creditPickup;
        private AudioClip _knife;
        private AudioClip _knifeHit;
        private AudioClip _explosion;
        private AudioSource _handling;
        private ReloadFoley _reloadFoley;
        private AudioSource _interface;
        private IncomingMix _incoming;
        private AudioSource _atmosphere, _fadingAtmosphere;
        private readonly AudioSource[] _actions = new AudioSource[4];
        private int _actionVoice;
        private AudioSource _timeSwitch;
        private AudioSource _feet;
        private AudioSource[] _fieldVoices;
        private AudioMixerGroup _hostileWeapons;
        private AudioMixerGroup _hostileMotion;
        private AudioMixerGroup _environment;
        private AudioMixerGroup _temporal;
        private AudioClip[] _fieldClips;
        private readonly AudioClip[] _loops = new AudioClip[5];
        private float _lastFieldStep;
        private int _threatVoice;
        private int _dispatchVoice;
        private double _lastDispatch = double.NegativeInfinity;
        private int _foleyVoice;
        private Vector3 _lastImpactPoint;
        private float _lastImpactTime = -1f;
        private bool _lastImpactShielded;
        private AudioSource _weapon;
        private AudioSource[] _voices;
        private GameObject _voicePool;
        private int _nextVoice;

        private void Awake()
        {
            _weapon = gameObject.AddComponent<AudioSource>();
            _handling = gameObject.AddComponent<AudioSource>();
            var mixer = Resources.Load<AudioMixer>("Meridian SFX");
            _hostileWeapons = mixer.FindMatchingGroups("Enemy Weapons")[0];
            _hostileMotion = mixer.FindMatchingGroups("Enemy Movement")[0];
            _environment = mixer.FindMatchingGroups("Environment")[0];
            _temporal = mixer.FindMatchingGroups("Temporal Effects")[0];
            _weapon.outputAudioMixerGroup = _handling.outputAudioMixerGroup = mixer.FindMatchingGroups("Player Weapons")[0];
            _reloadFoley = new ReloadFoley(gameObject, _weapon.outputAudioMixerGroup, false, _director.SoundTransport);
            _interface = gameObject.AddComponent<AudioSource>();
            _interface.outputAudioMixerGroup = mixer.FindMatchingGroups("UI")[0];
            _feet = gameObject.AddComponent<AudioSource>();
            _feet.outputAudioMixerGroup = _environment;
            _footfalls = new MeridianFootfalls(gameObject, _environment, _director.SoundTransport);
            for (var i = 0; i < _discharges.Length; i++)
            {
                var voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.priority = 93;
                voice.outputAudioMixerGroup = _weapon.outputAudioMixerGroup;
                _discharges[i] = voice;
            }
            _atmosphere = gameObject.AddComponent<AudioSource>();
            _atmosphere.outputAudioMixerGroup = _temporal;
            _timeSwitch = gameObject.AddComponent<AudioSource>();
            _timeSwitch.outputAudioMixerGroup = _temporal;
            _atmosphere.loop = true;
            _atmosphere.volume = 0f;
            _fadingAtmosphere = gameObject.AddComponent<AudioSource>();
            _fadingAtmosphere.outputAudioMixerGroup = _temporal;
            _fadingAtmosphere.loop = true;
            _fadingAtmosphere.volume = 0f;
            for (var i = 0; i < _actions.Length; ++i)
            {
                _actions[i] = gameObject.AddComponent<AudioSource>();
                _actions[i].playOnAwake = false;
                _actions[i].outputAudioMixerGroup = _weapon.outputAudioMixerGroup;
            }
            _voices = new AudioSource[6];
            _fieldVoices = new AudioSource[13];
            var impactGroup = mixer.FindMatchingGroups("Impacts")[0];
            _voicePool = new GameObject("Combat Audio Pool");
            _voicePool.transform.SetParent(_director.transform, false);
            for (var index = 0; index < _voices.Length + _fieldVoices.Length; index++)
            {
                var emitter = new GameObject("Combat Audio Voice");
                emitter.transform.SetParent(_voicePool.transform, false);
                var source = emitter.AddComponent<AudioSource>();
                source.spatialBlend = 1f;
                source.minDistance = 2f;
                source.maxDistance = 24f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.dopplerLevel = 0f;
                if (index < _voices.Length)
                {
                    source.outputAudioMixerGroup = impactGroup;
                    source.priority = 170;
                    _voices[index] = source;
                }
                else
                {
                    var slot = index - _voices.Length;
                    source.outputAudioMixerGroup = slot is >= 5 and <= 7 ? _hostileMotion : _hostileWeapons;
                    _fieldVoices[slot] = source;
                }
            }

            _fieldClips = new AudioClip[System.Enum.GetValues(typeof(FieldCue)).Length];
            for (var index = 0; index < _fieldClips.Length; index++)
            {
                _fieldClips[index] = Clip(((FieldCue)index).ToString());
            }

            foreach (WeaponId id in System.Enum.GetValues(typeof(WeaponId)))
            {
                if ((int)id >= (int)WeaponId.Micromanagement) _loads[(int)id] = Clip(id+"Load");
                _latches[(int)id] = Clip(id + "Latch");
                _dry[(int)id] = Clip(id + "Dry");
                for (var variant = 0; variant < 3; variant++)
                {
                    _shots[(int)id, variant] = Clip($"{id} {variant + 1}");
                }
            }

            for (var index = 1; index <= 4; index++)
            {
                var mode = (TemporalMode)index;
                _loops[index] = Clip(mode + "Loop");
                _timeCues[index, 0] = Clip(mode + "Enter");
                _timeCues[index, 1] = Clip(mode + "Exit");
            }

            _chronoImpact = Clip("SeveranceMkIIImpact");
            foreach (ArcCue cue in System.Enum.GetValues(typeof(ArcCue))) _arcs[(int)cue] = Clip(cue.ToString());
            foreach (WeaponPayload kind in System.Enum.GetValues(typeof(WeaponPayload)))
                if (kind != WeaponPayload.None) _payload[(int)kind] = Clip("Payload" + kind);
            foreach (WeaponOptic optic in System.Enum.GetValues(typeof(WeaponOptic)))
            {
                if (optic == WeaponOptic.Standard) continue;
                // Match new housings to the established open, iris and magnifying cues.
                var cue = optic switch
                {
                    WeaponOptic.Vane => WeaponOptic.Reflex,
                    WeaponOptic.Orbit => WeaponOptic.Prism,
                    WeaponOptic.Index => WeaponOptic.Scope,
                    _ => optic
                };
                _lenses[(int)optic] = Clip("Optic" + cue);
            }
            _discharge = Clip("PayloadRelease");
            _sightIn = Clip("SightIn");
            _sightOut = Clip("SightOut");
            _weak = Clip("Weak");
            _kill = Clip("Kill");
            _wall = Clip("Wall");
            _jump = Clip("Jump");
            _landing = Clip("Landing");
            _magnet = Clip("Magnet");
            _shot = Clip("Compliance 1");
            _impact = Clip("Metal");
            _shield = Clip("Shield");
            _charge = Clip("Charge");
            _overtimeCharge = Clip("OvertimeCharge");
            _feed = Clip("Feed");
            _swap = Clip("Exchange");
            _ricochet = Clip("Ricochet");
            _pierce = Clip("Pierce");
            _pickup = Clip("Pickup");
            _creditPickup = Clip("CreditPickup");
            _knife = Clip("Knife");
            _knifeHit = Clip("KnifeHit");
            _explosion = Clip("Blast");
        }

        private void OnEnable()
        {
            _player.Combat.Weapon.ShotFired += OnShot;
            _player.Combat.Weapon.ActionCycleClosed += OnActionCycleClosed;
            _player.Combat.Weapon.EmptyTriggered += OnEmpty;
            _player.Combat.Weapon.CollectedWeapon += OnSwitch;
            _player.Combat.Weapon.AutoFed += OnFeed;
            _player.Combat.Weapon.SwitchStarted += OnSwitch;
            _director.PickupConfirmed += OnPickup;
            _player.Combat.Knife.Started += OnKnife;
            _director.FieldSound += PlayField;
            _director.ArcCuePlayed += PlayArc;
            _director.WeaponModContact += PlayPayload;
            _director.GuardWeaponSound += PlayGuardWeapon;
            _player.Combat.Health.Damaged += OnWound;
            _director.ModeChanged += OnMode;
            _player.Motor.Jumped += OnJump;
            _player.Motor.Landed += OnLand;
            _player.Motor.GravityChanged += OnMagnet;
            _director.ProjectileHit += OnImpact;
            _director.AuditorCharging += OnCharge;
        }

        private void OnDisable()
        {
            _player.Combat.Weapon.ShotFired -= OnShot;
            _player.Combat.Weapon.ActionCycleClosed -= OnActionCycleClosed;
            _player.Combat.Weapon.EmptyTriggered -= OnEmpty;
            _player.Combat.Weapon.CollectedWeapon -= OnSwitch;
            _player.Combat.Weapon.AutoFed -= OnFeed;
            _player.Combat.Weapon.SwitchStarted -= OnSwitch;
            _director.PickupConfirmed -= OnPickup;
            _player.Combat.Knife.Started -= OnKnife;
            _handling.Stop();
            QuietPlayer();
            _director.FieldSound -= PlayField;
            _director.ArcCuePlayed -= PlayArc;
            _director.WeaponModContact -= PlayPayload;
            _director.GuardWeaponSound -= PlayGuardWeapon;
            _player.Combat.Health.Damaged -= OnWound;
            _incoming = default;
            _atmosphere.Stop();
            _fadingAtmosphere.Stop();
            _director.ModeChanged -= OnMode;
            _player.Motor.Jumped -= OnJump;
            _player.Motor.Landed -= OnLand;
            _player.Motor.GravityChanged -= OnMagnet;
            _director.ProjectileHit -= OnImpact;
            _director.AuditorCharging -= OnCharge;
        }

        private void OnDestroy()
        {
            Destroy(_voicePool);
        }

        // A volley can span several simulation ticks but reach one DSP block.
        // Keep the first transient in each lane. Duplicates never extend its window.
        internal struct IncomingMix
        {
            private double? _wound;
            private double? _critical;
            private double? _pellet;
            private Vector3 _point;
            private Vector3 _direction;

            private static bool Recent(double? last, double now) => last.HasValue && now >= last.Value && now - last.Value < .045d;

            internal bool Damage(bool critical, double now)
            {
                ref var last = ref (critical ? ref _critical : ref _wound);
                if (Recent(last, now))
                {
                    return false;
                }

                last = now;
                return true;
            }

            internal bool Pellet(in ProjectileImpact impact, double now)
            {
                if (Recent(_pellet, now) && (impact.Point - _point).sqrMagnitude < .8f && Vector3.Dot(impact.Incoming, _direction) > .9f)
                {
                    return false;
                }

                _pellet = now;
                _point = impact.Point;
                _direction = impact.Incoming;
                return true;
            }
        }

        private void OnWound(DamageResult damage)
        {
            var health = _player.Combat.Health;
            var critical = health.Alive && health.Current * 4 <= health.Maximum;
            if (_incoming.Damage(critical, AudioSettings.dspTime))
            {
                PlayInterface(critical ? FieldCue.Critical : FieldCue.Wound);
            }
        }

        internal void PlayInterface(FieldCue cue)
        {
            _interface.PlayOneShot(_fieldClips[(int)cue], 0.36f);
        }

        private int _signal;

        // Reserve two spatial slots solely for warnings; the five attack voices
        // can never steal a charge or grid telegraph during a crossfire.
        private AudioSource Signal() => _fieldVoices[8 + (_signal++ & 1)];

        private void PlayField(FieldCue cue, Vector3 position)
        {
            if (cue is FieldCue.Reinforcement or FieldCue.Dispatch)
            {
                // Three independent bay emitters, the largest authored batch. No theft of
                // trap or attack warnings when a formation arrives from behind the player.
                if (_director.TryGetComponent<MeridianSpatialAudio>(out _))
                    MeridianSpatialAudio.Warn(_director, cue == FieldCue.Reinforcement ? .56f : .23f);
                var bay = _fieldVoices[10 + _dispatchVoice++ % 3];
                var now = AudioSettings.dspTime;
                var gain = now - _lastDispatch < .08d ? .54f : 1f;
                _lastDispatch = now;
                bay.Stop();
                bay.transform.position = position;
                bay.outputAudioMixerGroup = _hostileMotion;
                bay.priority = 48;
                bay.maxDistance = 32f;
                bay.pitch = 1f;
                bay.clip = _fieldClips[(int)cue];
                bay.volume = gain * (cue == FieldCue.Dispatch ? .46f : .38f);
                _director.SoundTransport.Play(bay, false);
                return;
            }

            if (cue >= FieldCue.GuardHit && cue <= FieldCue.EnforcerHit)
            {
                PlayAt(_fieldClips[(int)cue], position, 0.24f);
                return;
            }

            var movement = cue >= FieldCue.GuardMove && cue <= FieldCue.EnforcerMove;
            if (movement && Time.unscaledTime < _lastFieldStep + 0.075f)
            {
                return;
            }

            var telegraph = cue is FieldCue.TrapWarn or FieldCue.LaserLive or FieldCue.GridLive or FieldCue.ReturnToSenderWarn;
            var voice = telegraph ? Signal() : movement ? _fieldVoices[5 + _foleyVoice++ % 3] : _fieldVoices[_threatVoice++ % 5];
            if (movement)
            {
                _lastFieldStep = Time.unscaledTime;
            }

            voice.Stop();
            voice.transform.position = position;
            voice.outputAudioMixerGroup = movement ? _hostileMotion : cue <= FieldCue.EnforcerDown ? _hostileWeapons : _environment;
            voice.priority = telegraph ? 39 : movement ? 180 : 68;
            voice.pitch = 1f;
            voice.clip = _fieldClips[(int)cue];
            var gunfire = cue >= FieldCue.GuardFire && cue <= FieldCue.EnforcerFire;
            voice.volume = movement ? .15f : gunfire ? .375f : cue <= FieldCue.EnforcerDown ? .29f : .41f;
            _director.SoundTransport.Play(voice, false);
        }

        private void PlayGuardWeapon(WeaponDefinition weapon, Vector3 position, bool reload)
        {
            var clip = reload ? weapon.Reload ?? _loads[(int)weapon.Id] : _shots[(int)weapon.Id, _guardShotIndex++ % 3] ?? weapon.Shot;
            if (clip != null)
            {
                // Keep the leading spatial cue, but do not sum several full attack
                // transients on the same beat. Telegraph/charge voices are independent.
                double now = AudioSettings.dspTime;
                var gain = reload ? .21f : now - _lastGuardAttack < .09d ? .155f : .355f;
                if (!reload) _lastGuardAttack = now;
                PlayWarning(clip, position, gain, false);
            }
        }

        private void OnPickup(TemporalDirector.PickupCue cue)
        {
            var credit = cue == TemporalDirector.PickupCue.Credit;
            var clip = credit ? _creditPickup ?? _pickup : _pickup;
            if (clip != null) PlayAction(clip, credit ? 0.34f : 0.31f);
        }

        private void OnKnife()
        {
            _reloadFoley.Interrupt(false);
            _handling.Stop();
            PlayAction(_knife, 0.43f);
        }

        private void OnShot()
        {
            var gun = _player.Combat.Weapon;
            if (gun.HasBeatGun) return;
            var gain = gun.ActiveType == WeaponType.Scatter ? 0.59f : gun.ActiveType == WeaponType.Charged ? 0.52f : 0.31f;
            var id = _player.Combat.Weapon.ActiveDefinition?.Id ?? WeaponId.Compliance;
            gain = id switch
            {
                WeaponId.Micromanagement => .20f,
                WeaponId.ChainOfCommand => .36f,
                WeaponId.Restructuring => .47f,
                WeaponId.Severance => .43f,
                WeaponId.Overtime => .46f,
                WeaponId.SeveranceMkII => .55f,
                _ => gain
            };
            if (Blocked) return;
            var take = _takes[(int)id]++ & 7;
            var source = _discharges[_shotIndex];
            _shotIndex = (_shotIndex + 1) % _discharges.Length;
            var lane = take switch { 0 or 3 or 5 => 0, 1 or 4 or 7 => 1, _ => 2 };
            var now = AudioSettings.dspTime;
            var pad = now - _lastDischarge < .036d ? .60f : 1f;
            _lastDischarge = now;
            source.Stop();
            source.clip = _shots[(int)id, lane] ?? gun.ActiveDefinition?.Shot ?? _shot;
            source.pitch = .981f + (take * 3 % 8) * .0054f;
            source.volume = gain * .86f * pad;
            _director.SoundTransport.Play(source, true);
        }

        private void OnEmpty()
        {
            var id = _player.Combat.Weapon.ActiveDefinition?.Id ?? WeaponId.Compliance;
            PlayAction(_dry[(int)id] ?? _dry[0], 0.32f);
        }

        private void OnActionCycleClosed()
        {
            var id = _player.Combat.Weapon.ActiveDefinition?.Id ?? WeaponId.Compliance;
            PlayAction(_latches[(int)id] ?? _swap, 0.36f);
        }

        private void OnSwitch()
        {
            _reloadFoley.Interrupt(false);
            _handling.Stop();
            var id = _player.Combat.Weapon.ActiveDefinition?.Id ?? WeaponId.Compliance;
            PlayAction(_latches[(int)id] ?? _swap, 0.29f);
        }

        private bool Blocked => _director.GameplayAudioSuspended || _player.Suspended || Time.timeScale <= 0f || _director.IsPlayerProtected ||
            !_director.HasLivingPlayer;

        private void QuietPlayer()
        {
            _reloadFoley.Interrupt(true);
            _footfalls.Quiet();
            _feet.Stop();
            _handling.Stop();
            foreach (var voice in _discharges) voice.Stop();
        }

        private void LateUpdate()
        {
            var fade = Time.unscaledDeltaTime * .95f;
            _atmosphere.volume = Mathf.MoveTowards(_atmosphere.volume, _mode == TemporalMode.Normal ? 0f : .075f, fade);
            _fadingAtmosphere.volume = Mathf.MoveTowards(_fadingAtmosphere.volume, 0f, fade);
            if (_fadingAtmosphere.isPlaying && _fadingAtmosphere.volume <= 0f) _fadingAtmosphere.Stop();
            if (Blocked)
            {
                if (!_suspended) QuietPlayer();
                _suspended = true;
                return;
            }
            _suspended = false;
            var gun = _player.Combat.Weapon;
            var definition = gun.ActiveDefinition;
            if (_throughSight != gun.Aiming)
            {
                _throughSight = gun.Aiming;
                if (!_director.IsPlayerProtected && !_director.RewardSelection && _director.HasLivingPlayer)
                {
                    var opt = gun.Instance(gun.ActiveSlot)?.Optic ?? WeaponOptic.Standard;
                    PlayAction(_throughSight ? _lenses[(int)opt] ?? _sightIn : _sightOut, 0.13f);
                }
            }

            _footfalls.Tick(_player.Motor, Time.unscaledDeltaTime, _fieldClips[(int)FieldCue.Footstep]);

            var id = definition?.Id ?? WeaponId.Compliance;
            var instance = gun.Instance(gun.ActiveSlot);
            _reloadFoley.Present(id, false, instance?.InstanceId ?? gun.ActiveSlot,
                gun.IsReloading && !gun.IsSwitching && !gun.HasBeatGun, gun.ReloadProgress, gun.Magazine);
            var progress = gun.ChargeProgress;
            var clip = !gun.IsReloading && gun.IsCharging
                ? definition?.Charge ?? (id == WeaponId.Overtime ? _overtimeCharge : null) ?? _charge : null;
            if (clip == null || _director.IsPlayerProtected || _director.RewardSelection || !_director.HasLivingPlayer || progress >= 0.998f)
            {
                if (_handling.isPlaying)
                {
                    _handling.Stop();
                }

                return;
            }

            var duration = gun.ChargeSeconds(gun.ActiveSlot, _director.Mode);
            _handling.pitch = clip.length / Mathf.Max(0.05f, duration);
            if (_handling.clip != clip || !_handling.isPlaying || Mathf.Abs(_handling.time - progress * clip.length) > 0.09f)
            {
                _handling.clip = clip;
                _handling.time = progress * clip.length;
                _handling.volume = 0.38f;
                _director.SoundTransport.Play(_handling, true, _handling.timeSamples);
            }
        }

        private void PlayAction(AudioClip clip, float gain)
        {
            if (clip == null || _director.IsPlayerProtected) return;
            var voice = _actions[_actionVoice++ % _actions.Length];
            voice.Stop();
            voice.clip = clip;
            voice.pitch = 1f;
            voice.volume = gain;
            _director.SoundTransport.Play(voice, true);
        }

        private void OnFeed()
        {
            PlayAction(_feed, 0.24f);
        }

        private void OnImpact(ProjectileImpact impact)
        {
            if (impact.Chilled && impact.FromPlayer && !impact.Shielded && !impact.Damage.Killed)
                PlayPayload(new WeaponModContact(WeaponPayload.Cryo, WeaponModStage.Applied, impact.Point, impact.Normal));
            if (impact.ExecutorContact) return;
            if (impact.Explosion)
            {
                PlayAt(_explosion, impact.Point, 0.39f);
                return;
            }

            var now = Time.unscaledTime;
            if (impact.FromPlayer && !impact.Damage.Killed && !impact.WeakPoint && !impact.Ricochet && !impact.Piercing && now - _lastImpactTime < 0.055f && impact.Shielded == _lastImpactShielded && (impact.Point - _lastImpactPoint).sqrMagnitude < 0.8f)
            {
                return;
            }

            if (impact.FromPlayer)
            {
                _lastImpactTime = now;
                _lastImpactPoint = impact.Point;
                _lastImpactShielded = impact.Shielded;
            }

            var clip = impact.SurfaceOnly ? _wall : impact.Shielded ? _shield : impact.Ricochet ? _ricochet : impact.Piercing ? _pierce : impact.Melee ? _knifeHit : impact.Damage.Killed ? _kill : impact.WeakPoint ? _weak : impact.Damage.Amount > 0 ? _impact : _wall;
            if (!impact.FromPlayer && impact.Look == ProjectileFlightVisual.Form.Pellet && clip == _wall && !_incoming.Pellet(impact, AudioSettings.dspTime))
            {
                return;
            }

            var chrono = impact.FromPlayer && !impact.Shielded && !impact.WeakPoint && !impact.Damage.Killed &&
                impact.Look == ProjectileFlightVisual.Form.ChronoBolt && _chronoImpact != null;
            PlayAt(chrono ? _chronoImpact : clip, impact.Point,
                impact.Shielded ? .37f : impact.WeakPoint || impact.Damage.Killed ? .24f : chrono ? .30f : impact.FromPlayer ? .175f : .223f);
        }

        private void OnCharge(Vector3 position)
        {
            PlayWarning(_charge, position, 0.42f);
        }

        private void PlayWarning(AudioClip clip, Vector3 position, float volume, bool priority = true)
        {
            var voice = priority ? Signal() : _fieldVoices[_threatVoice++ % 5];
            voice.Stop();
            voice.transform.position = position;
            voice.outputAudioMixerGroup = _hostileWeapons;
            voice.priority = priority ? 40 : 68;
            voice.pitch = 1f;
            voice.clip = clip;
            voice.volume = volume;
            _director.SoundTransport.Play(voice, false);
        }

        private void PlayAt(AudioClip clip, Vector3 position, float volume)
        {
            var voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.Stop();
            voice.transform.position = position;
            voice.clip = clip;
            voice.volume = volume;
            voice.pitch = 1f;
            _director.SoundTransport.Play(voice, false);
        }

        private void PlayArc(ArcCue cue, Vector3 position)
        {
            if (!_director.CanDamageWorld || _player.Suspended) return;
            var index = (int)cue;
            var now = AudioSettings.dspTime;
            if (now < _nextArc[index]) return;
            _nextArc[index] = now + (cue == ArcCue.CommandLink ? .13 : .067);
            var volume = cue switch
            {
                ArcCue.RestructuringBurst => .46f,
                ArcCue.OvertimeEcho => .37f,
                ArcCue.SeveranceBounce => .19f,
                _ => .21f
            };
            if (_arcs[index] != null) PlayAt(_arcs[index], position, volume);
        }

        private void PlayPayload(WeaponModContact impact)
        {
            if (!_director.CanDamageWorld || _player.Suspended || impact.Stage == WeaponModStage.Tick && impact.Payload != WeaponPayload.Thermic) return;
            var index = (int)impact.Payload;
            var now = AudioSettings.dspTime;
            if (now < _nextContact[index]) return;
            _nextContact[index] = now + (impact.Payload == WeaponPayload.Arc ? .14 : .105);
            var final = impact.Stage == WeaponModStage.Discharged && impact.Payload == WeaponPayload.Echo;
            var clip = final ? _discharge : _payload[index];
            if (clip != null) PlayAt(clip, impact.Point, final ? .31f : impact.Stage == WeaponModStage.Tick ? .096f : .155f);
        }

        private void OnMode(TemporalMode mode)
        {
            if (mode is TemporalMode.Reset or TemporalMode.Recall or TemporalMode.Override)
            {
                _incoming = default;
            }

            var clip = mode == TemporalMode.Normal ? _timeCues[(int)_mode, 1] : _timeCues[(int)mode, 0];
            _mode = mode;
            (_atmosphere, _fadingAtmosphere) = (_fadingAtmosphere, _atmosphere);
            _atmosphere.Stop();
            _atmosphere.volume = 0f;
            if (mode != TemporalMode.Normal)
            {
                _atmosphere.clip = _loops[(int)mode];
                _atmosphere.Play();
            }
            else if (_director.Energy?.Empty == true)
            {
                PlayInterface(FieldCue.Depleted);
            }
            if (clip != null)
            {
                _timeSwitch.PlayOneShot(clip, 0.42f);
            }
        }

        private void OnLand(float strength)
        {
            if (!Blocked) _footfalls.Contact(_player.Motor, MeridianFootfalls.Motion.Land, Mathf.Lerp(.17f, .43f, strength), _landing);
        }

        private void OnJump()
        {
            if (!Blocked) _footfalls.Contact(_player.Motor, MeridianFootfalls.Motion.Jump, .24f, _jump);
        }

        private void OnMagnet(Quaternion rotation)
        {
            if (Blocked) return;
            _feet.Stop();
            _feet.clip = _magnet;
            _feet.pitch = 1f;
            _feet.volume = .27f;
            _director.SoundTransport.Play(_feet, true);
        }

        private AudioClip Clip(string name)
        {
            return Resources.Load<AudioClip>("Meridian Audio/" + name);
        }
    }
}
