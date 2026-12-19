using UnityEngine;
using UnityEngine.InputSystem;

namespace Overtime
{
    // Intentionally not a TemporalActor: progress, spent beat tokens, audio and events are
    // external to both rewind histories. Player locomotion/health can still be rewound.
    internal sealed partial class DeadAirEncounter : MonoBehaviour
    {
        private TemporalDirector _director;
        private SectorRoute _route;
        private PlaygroundPlayer _player;
        private DeadAirArena _arena;
        private DeadAirHud _hud;
        private DeadAirAudio _audio;
        private DeadAirSurfaceLock _gravity;
        private DeadAirBeatGrid _grid;
        private readonly DeadAirCassette _cassette = new();
        private DeadAirPhase _phase;
        private int _hits, _phaseDamage;
        private int _stems;
        private int _scheduledStems;
        private long _phaseStart;
        private double _phaseStartSeconds;
        private int _phaseMusicOffset;
        private long _nextPhase = long.MaxValue;
        private long _raiseAt = long.MaxValue;
        private long _lastGuide = long.MinValue;
        private long _wonAt = long.MaxValue;
        private double _phaseQueuedAt = -1d;
        private double _bridgeStart = -1d;
        private double _bridgeEnd = -1d;
        private double _unlockEnd = -1d;
        private double _resumeAt = -1d;
        private double _feedbackAt = double.NegativeInfinity;
        private double _lastHitAt = double.NegativeInfinity;
        private double _focusVibrationUntil;
        private Gamepad _vibrating;
        private DeadAirFeedback _feedback;
        private bool _restored;
        private bool _cleaned;
        private ShiftScore _approachScore;
        private double _approachSeconds, _carrierVisualBase;

        internal DeadAirAttacks Attacks { get; private set; }
        internal DeadAirStageMoves StageMoves { get; private set; }
        // Diagnostic compatibility for earlier replay readers; no spider rig is created.
        internal DeadAirBeatSpiders Spiders => null;
        internal DeadAirCrowd Crowd { get; private set; }
        // This actor is only authoritative inside this fight and its current surface lease.
        internal bool AttackDamageAllowed => Active && !InBridge && _wonAt == long.MaxValue && !_grid.Frozen &&
            _player != null && !_player.Suspended && _gravity != null && _gravity.Active &&
            Time.timeScale > 0f && AllowsAttackSimulation;
        private bool AllowsAttackSimulation
        {
            get
            {
#if UNITY_EDITOR
                if (_qaClock) return true;
#endif
                return ShiftSettings.AllowsSimulation(_player.Input.Focused);
            }
        }

        internal bool VictoryReady { get; private set; }
        internal bool Active => _grid != null && !_cleaned;
        internal bool OwnsScore => Active;
        internal bool OwnsArenaLook => Active && !_restored && _gravity is { Active: true };
        internal bool FinishingArenaLook => _wonAt!=long.MaxValue;
        internal DeadAirPhase Phase => _phase;
        internal int Hits => _hits;
        internal int PhaseBudget => DeadAirRules.Hits(_phase) * DeadAirStageMoves.UnshieldedHit;
        internal int PhaseDamage => _phaseDamage;
        internal float PhaseHealth01 => Active ? Mathf.Clamp01(1f - (float)_phaseDamage / PhaseBudget) : 0f;
        internal int Pulses => _cassette.Pulses;
        internal bool Reloading => _cassette.Reloading;
        internal int StemCount => _stems;
        internal bool InBridge => _bridgeEnd >= 0d;
#if UNITY_EDITOR
        private bool _qaClock;
        internal DeadAirFeedback QaFeedback => _feedback;
        internal bool QaPulseInFlight
        {
            get
            {
                foreach (var pulse in _beatPulses)
                    if (pulse.Live) return true;
                return false;
            }
        }

        internal bool SampleQaClock(double seconds, bool shoot = false, bool reload = false, bool miss = false)
        {
            if (!_qaClock)
            {
                _qaClock = true;
                _audio.Stop();
            }
            if (!Active) return false;
            var dsp = AudioSettings.dspTime;
            UpdateFightClock(seconds, dsp, qa: true);
            if (!Active) return false;
            if (reload && ReloadAt(seconds))
            {
                PaintTiming(seconds, dsp, true);
                return false;
            }
            if (!shoot || InBridge || _wonAt != long.MaxValue) return false;
            var direction = (_arena.TargetPoint - _player.AimRay.origin).normalized;
            if (miss) direction = -direction;
            var fired = FireAt(seconds, dsp, new Ray(_player.AimRay.origin, direction), true);
            PaintTiming(seconds, dsp, true);
            return fired;
        }

        internal bool SampleQaAim(double seconds, Ray aim)
        {
            if (!_qaClock || !Active) return false;
            var dsp = AudioSettings.dspTime;
            UpdateFightClock(seconds, dsp, qa: true);
            if (!Active || InBridge || _wonAt != long.MaxValue) return false;
            var fired = FireAt(seconds, dsp, aim, _director.CanAffectWorld);
            PaintTiming(seconds, dsp, true);
            return fired;
        }
#endif
        internal Vector3 Center => _arena.Center;
        internal Vector3 Target => _arena.TargetPoint;
        internal double PhaseSeconds(double dspTime) => _grid == null ? double.NegativeInfinity : _grid.Seconds(dspTime) - _phaseStartSeconds;
        internal Vector3 Entry => _arena.Entry.position;

        internal static DeadAirEncounter Attach(RoomRuntime room, TemporalDirector director)
        {
            var fight = room.gameObject.AddComponent<DeadAirEncounter>();
            fight._director = director;
            fight._approachScore = room.GetComponentInParent<ShiftScore>();
            fight._arena = DeadAirArena.Attach(room, director.ControlledPlayer);
            fight.Attacks = DeadAirAttacks.Attach(fight, fight._arena, director);
            fight.StageMoves = DeadAirStageMoves.Attach(fight, fight._arena, director);
            fight._arena.BindStageMoves(fight.StageMoves);
            fight.Crowd = DeadAirCrowd.Attach(fight, fight._arena, director);
            fight._audio = room.gameObject.AddComponent<DeadAirAudio>();
            fight._audio.Prepare();
            return fight;
        }

        internal bool CanBegin(Vector3 player) => _arena.CanBegin(player);
        internal bool CanBegin(PlaygroundPlayer player) => _arena.CanLatch(player, out _);
        internal Bounds FlightBounds => _arena.FlightBounds;
        internal float EntryCorrection { get; private set; }
        internal Vector3 EntryVelocityBefore { get; private set; }
        internal Vector3 EntryVelocityAfter { get; private set; }
        internal Vector3 EntryAimBefore { get; private set; }
        internal Vector3 EntryAimAfter { get; private set; }

        internal void Begin(SectorRoute route, PlaygroundPlayer player)
        {
            if (_grid != null) return;
            _route = route;
            _player = player;
            ShiftSettings.Load();
            DeadAirSettings.Load();
            player.Combat.Knife.Restore(default);
            player.Combat.Weapon.BeginBeatGun();
            _hud = DeadAirHud.Create(player);
            var before = player.transform.position;
            EntryVelocityBefore = player.Motor.Velocity;
            EntryAimBefore = player.AimRay.direction;
            // Do not call PlaceAt or reset the camera. The traversed landing plate
            // already matches the live shell at the player's actual radial point.
            _gravity = DeadAirSurfaceLock.Enter(player, _arena.Center, _arena.Radius, seamless: true);
            EntryCorrection = Vector3.Distance(before, player.transform.position);
            EntryVelocityAfter = player.Motor.Velocity;
            EntryAimAfter = player.AimRay.direction;
            _arena.Hatch(false);
            Physics.SyncTransforms();
            _phase = DeadAirPhase.Carrier;
            var now = AudioSettings.dspTime;
            var take = default(AnnexBroadcastHandoff);
            var inherited = route.TryGetComponent<ShiftScore>(out var score) && score.TakeAnnexBroadcast(now, out take);
            var epoch = inherited ? take.Bar : now + .32d;
            _phaseMusicOffset = inherited ? take.Sample : 0;
            _carrierVisualBase = inherited ? take.Sample / (double)DeadAirBeatGrid.SampleRate : _approachSeconds + epoch - now;
            _grid = new DeadAirBeatGrid(epoch);
            if (inherited) _audio.AdoptCarrier(take);
            else _audio.Play(1, 0, epoch, 0);
        }

        private void OnApplicationFocus(bool focused)
        {
#if UNITY_EDITOR
            if (_qaClock) return;
#endif
            if (focused || !Active) return;
            StopVibration();
            if (!ShiftSettings.AllowsSimulation(false)) FreezeScore(AudioSettings.dspTime);
        }

        private void FreezeScore(double dsp)
        {
            if (_grid.Frozen) return;
            StopVibration();
            _grid.Freeze(dsp);
            _audio.Stop();
            _phaseQueuedAt = -1d;
            _lastGuide = long.MinValue;
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (_qaClock) return;
#endif
            if (!Active) return;
            var dsp = AudioSettings.dspTime;
            if (!_player || _player.Combat.GameOver)
            {
                Finish(false, resetHistory: false);
                return;
            }
            if (_vibrating != null && dsp >= _focusVibrationUntil) StopVibration();
            var pause = _player.Suspended || !ShiftSettings.AllowsSimulation(_player.Input.Focused) ||
                Time.timeScale <= 0f || !_player.Combat.Alive;
            if (pause)
            {
                _player.CameraRig.ClearPhaseRailShot();
                FreezeScore(dsp);
                _hud.SetVisible(false);
                _player.WeaponView?.SetBeatCue(default);
                return;
            }

            double now;
            if (_grid.Frozen)
            {
                var pausedAt = _grid.Seconds(dsp);
                _grid.Resume(dsp);
                var start = _grid.Dsp(System.Math.Max(0d, pausedAt));
                _resumeAt = start;
                if (InBridge && pausedAt < _bridgeEnd)
                {
                    _phaseQueuedAt = QueueBridge(_bridgeStart, start);
                }
                else
                {
                    if (InBridge) LandBridge();
                    _audio.Play((int)_phase, _stems, start,
                        DeadAirAudio.PlaybackSample(_phase, _phaseMusicOffset, 0d,
                            System.Math.Max(0d, pausedAt - _phaseStartSeconds)));
                    if (_raiseAt != long.MaxValue && pausedAt < BeatTime(_raiseAt))
                        _audio.SetStems(_scheduledStems, _grid.Dsp(BeatTime(_raiseAt)));
                }
            }
            _hud.SetVisible(true);
            now = _grid.Seconds(dsp);
            // During the music lookahead continue the approach show. The carrier
            // attack clock, scoring, hazards and projectiles still start at zero.
            if (now >= 0d) UpdateFightClock(now, dsp);
        }

        private void LateUpdate()
        {
#if UNITY_EDITOR
            if (_qaClock) return;
#endif
            if (_cleaned || _director == null || !_director.HasLivingPlayer || Time.timeScale <= 0f) return;
            var player = _director.ControlledPlayer;
            if (!player || player.Suspended || !ShiftSettings.AllowsSimulation(player.Input.Focused)) return;
            var dsp = AudioSettings.dspTime;
            if (_grid != null)
            {
                if (_grid.Frozen || _grid.Seconds(dsp) >= 0d) return;
                _approachSeconds = System.Math.Max(0d, _carrierVisualBase + _grid.Seconds(dsp));
            }
            else if (_approachScore != null && _approachScore.TryAnnexPreviewSeconds(dsp, out var sourceSeconds))
                _approachSeconds = sourceSeconds;
            else
                // Direct test scene or genuinely missing music: idle art still moves.
                _approachSeconds += Time.unscaledDeltaTime;

            var phase = DeadAirPhase.Carrier;
            var beat = DeadAirBeatGrid.At(_approachSeconds, phase);
            var pulse = Mathf.Clamp01((float)((_approachSeconds - DeadAirBeatGrid.Time(beat, phase)) /
                DeadAirBeatGrid.SecondsPerBeat(phase)));
            _arena.Signal(player.AimRay.origin, player.AimUp, player.CameraRig.Heading, phase, _approachSeconds,
                pulse, DeadAirBeatGrid.IsCue(phase, beat), false, 0, player.ReducedMotion, 0f, approach: true);
            Crowd.Preview(_approachSeconds);
        }

        private void UpdateFightClock(double now, double dsp, bool qa = false)
        {
            AdvanceClock(now);
            if (!Active) return;
            PaintAt(now);
            ClockAttacks(now);
            ClockBeatProjectiles(now);
            PaintTiming(now, dsp, qa);
        }

        private void ClockAttacks(double now)
        {
            var seconds = now - _phaseStartSeconds;
            StageMoves.Clock(_phase, seconds, Attacks.PhraseBusy, now);
            Attacks.Clock(_phase, seconds);
            Crowd.Clock(_phase, seconds, _phase == DeadAirPhase.Carrier ? _carrierVisualBase : 0d);
            // ThreatTell can articulate the imported body after PaintAt. The
            // final visible frame must agree with the unchanged gameplay core.
            _arena.FinalizeThreatPose();
        }

        private void PaintAt(double now)
        {
            var phaseSeconds = now - _phaseStartSeconds;
            var phaseBeat = DeadAirBeatGrid.At(phaseSeconds, _phase);
            var silent = !InBridge && DeadAirBeatGrid.IsSilent(_phase, phaseBeat);
            var cue = !InBridge && DeadAirBeatGrid.IsCue(_phase, phaseBeat);
            var pulsePhase = Mathf.Clamp01((float)((phaseSeconds - DeadAirBeatGrid.Time(phaseBeat, _phase)) / DeadAirBeatGrid.SecondsPerBeat(_phase)));
            var impulse = Mathf.Clamp01((float)(1d - (now - _lastHitAt) * 4d));
            var progress = InBridge ? Mathf.Clamp01((float)((now - _bridgeStart) / DeadAirBeatGrid.BridgeSeconds)) : 0f;
            _arena.PresentDischarge(now);
            _arena.Signal(_player.AimRay.origin, _player.AimUp, _player.CameraRig.Heading, _phase, phaseSeconds,
                pulsePhase, cue, silent, _stems, _player.ReducedMotion, impulse, progress, InBridge ? _phase + 1 : default,
                beamSeconds: _phase == DeadAirPhase.Carrier ? phaseSeconds + _carrierVisualBase : phaseSeconds);

        }

        private void PaintTiming(double now, double dsp, bool qa)
        {
            var phaseSeconds = now - _phaseStartSeconds;
            var live = _wonAt == long.MaxValue && phaseSeconds >= -1e-9d && (qa || dsp >= _resumeAt);
            // The HUD and weapon instrument consume the same calibrated DSP frame.
            var frame = InBridge && live
                ? new DeadAirCueFrame(true, false, false, false, false, long.MinValue, 0d, 0f, _phase, DeadAirFeedback.None, 0f, transition: true)
                : _grid.Describe(phaseSeconds, _phase, _phaseStart, _nextPhase, DeadAirSettings.LatencyMilliseconds * .001f,
                    DeadAirSettings.Assist, live, _director.CanAffectWorld && _cassette.Ready, _feedback, now - _feedbackAt);
            _hud.Present(frame, _unlockEnd >= 0d);
            _player.WeaponView?.SetBeatTracerTarget(this);
            var cassette = _cassette.View(now);
            _player.WeaponView?.SetPhaseRail(frame, cassette);
            _audio.PresentCassette(cassette, live);
        }

        private bool CanInput(double dsp)
            => Active && !InBridge && _wonAt == long.MaxValue && !_grid.Frozen && dsp >= _resumeAt && _grid.Seconds(dsp) >= 0d &&
                _player.Combat.Alive && !_player.Suspended && _player.Input.Focused;

        internal bool RequestReload(double dsp)
        {
            if (!CanInput(dsp) || !_director.CanAffectWorld) return false;
            var now = _grid.Seconds(dsp);
            AdvanceClock(now);
            return ReloadAt(now);
        }

        private bool ReloadAt(double now)
        {
            if (!Active || InBridge || _wonAt != long.MaxValue || !_cassette.TryReload(now)) return false;
            return true;
        }

        internal bool Fire(double dsp, Ray aim)
        {
            if (!CanInput(dsp)) return false;
            var now = _grid.Seconds(dsp);
            AdvanceClock(now);
            var muzzle = _player.WeaponView?.SampleBeatMuzzle(aim, _player.AimUp);
            if (_player.WeaponView is { } view && view.TrySampleGlyph(aim, _player.AimUp, out var glyphAim, out _))
                aim = glyphAim;
            return Active && !InBridge && FireAt(now, dsp, aim, _director.CanAffectWorld, muzzle);
        }

        private Vector3 VisualMuzzle(Ray aimed)
        {
            return _player.WeaponView?.SampleBeatMuzzle(aimed, _player.AimUp) ?? aimed.GetPoint(.6f);
        }

        private void RegisterHit(double now, long token)
        {
            if (_phaseDamage >= PhaseBudget) return;
            _hits++;
            _phaseDamage = Mathf.Min(PhaseBudget, _phaseDamage + StageMoves.IncomingDamageUnits);
            // Stems respond to successfully landed beats, not visible HP removed.
            if (_phase == DeadAirPhase.Reprise)
            {
                var stage = DeadAirRules.StemsForReprise(_hits);
                if (stage > _scheduledStems)
                {
                    _scheduledStems = stage;
                    _raiseAt = System.Math.Max(token + 1, BeatAt(now + DeadAirBeatGrid.ScheduleLead) + 1);
                    _audio.SetStems(stage, _grid.Dsp(BeatTime(_raiseAt)));
                }
            }

            if (_phaseDamage >= PhaseBudget)
                _nextPhase = _phaseStart + DeadAirBeatGrid.NextBar(now - _phaseStartSeconds, DeadAirRules.MinBeats(_phase), _phase);
        }

        private void AdvanceClock(double now)
        {
            if (!Active || _grid.Frozen) return;
            _cassette.Advance(now);
            if (InBridge)
            {
                if (now + 1e-9d < _bridgeEnd) return;
                LandBridge();
            }
            var beat = BeatAt(now);
            if (now < 0d) return;

            if (_nextPhase != long.MaxValue && beat >= _nextPhase)
            {
                if (_phase < DeadAirPhase.Reprise)
                {
                    _player.CameraRig.ClearPhaseRailShot();
                    _bridgeStart = BeatTime(_nextPhase);
                    _bridgeEnd = _bridgeStart + DeadAirBeatGrid.BridgeSeconds;
                    if (_phaseQueuedAt < 0d) _phaseQueuedAt = QueueBridge(_bridgeStart);
                    Attacks.StopPhrase();
                    StageMoves.StopPhrase();
                    Crowd.StopPhrase();
                    if (now >= _bridgeEnd) AdvanceClock(now);
                    return;
                }
                else
                {
                    _wonAt = _nextPhase;
                    _nextPhase = long.MaxValue;
                    Attacks.StopPhrase();
                    StageMoves.EndEncounter();
                    Crowd.StopPhrase();
                    _audio.PlayCue("Rebuilt");
                }
            }
            else if (_nextPhase != long.MaxValue && _phase < DeadAirPhase.Reprise && _phaseQueuedAt < 0d &&
                BeatTime(_nextPhase) - now <= .28d)
            {
                _phaseQueuedAt = QueueBridge(BeatTime(_nextPhase));
            }

            if (_raiseAt != long.MaxValue && beat >= _raiseAt)
            {
                _stems = _scheduledStems;
                _raiseAt = long.MaxValue;
            }

            if (_wonAt != long.MaxValue)
            {
                var coda = now - BeatTime(_wonAt);
                var returnOnBar = DeadAirBeatGrid.Time(8, DeadAirPhase.Reprise);
                if (coda >= returnOnBar - .34d && !_restored)
                {
                    _hud.Dark(1f);
                    _unlockEnd = System.Math.Max(now + .16d, BeatTime(_wonAt) + returnOnBar);
                    Restore(true, resetHistory: true);
                }
                else if (_restored && now >= _unlockEnd)
                {
                    Finish(true, resetHistory: false);
                }
                return;
            }

            Guide(now);
        }

        private void Guide(double now)
        {
            if (!DeadAirSettings.Guide) return;
            var upcoming = BeatAt(now + .18d);
            if (upcoming <= _lastGuide || upcoming >= _nextPhase || _grid.IsRetired(_phaseStart, upcoming) ||
                !DeadAirBeatGrid.IsCue(_phase, upcoming - _phaseStart)) return;
            var cue = _grid.Dsp(BeatTime(upcoming));
            var delay = cue - AudioSettings.dspTime;
            if (delay < .025d || delay > .18d) return;
            _lastGuide = upcoming;
            _audio.PlayCueAt("Guide", cue);
        }

        private long BeatAt(double seconds) => _phaseStart + DeadAirBeatGrid.At(seconds - _phaseStartSeconds, _phase);
        private double BeatTime(long beat) => _phaseStartSeconds + DeadAirBeatGrid.Time(beat - _phaseStart, _phase);

        private double QueueBridge(double start, double notBefore = double.NegativeInfinity)
        {
            var startDsp = _grid.Dsp(start);
            _audio.Bridge((int)_phase + 1, startDsp, _grid.Dsp(start + DeadAirBeatGrid.BridgeSeconds), notBefore);
            return startDsp;
        }

        private void LandBridge()
        {
            var beat = _nextPhase;
            _phaseStartSeconds = _bridgeEnd;
            _cassette.Refill(_phaseStartSeconds);
            _bridgeStart = _bridgeEnd = -1d;
            _phase++;
            _phaseMusicOffset = 0;
            _phaseStart = beat;
            _nextPhase = long.MaxValue;
            _phaseQueuedAt = -1d;
            _hits = _phaseDamage = 0;
            _feedback = DeadAirFeedback.None;
            _route.CompletePhase(100 + (int)_phase);
        }

        private void StopVibration()
        {
            if (_vibrating == null) return;
            _vibrating.SetMotorSpeeds(0f, 0f);
            _vibrating = null;
        }

        private void Restore(bool victorious, bool resetHistory)
        {
            if (_restored) return;
            _restored = true;
            if (victorious) _gravity?.End(_arena.Exit);
            else _gravity?.Dispose();
            _gravity = null;
            if (_player != null && _player.Combat != null)
            {
                _player.CameraRig.ClearPhaseRailShot();
                _player.Combat.Weapon.EndBeatGun();
                _player.WeaponView?.SetPhaseRail(default, default);
                _player.WeaponView?.SetBeatTracerTarget(null);
            }
            if (resetHistory && _player != null)
            {
                _director.RequireNewFirePress();
                _director.SealHistory();
            }
        }

        private void Finish(bool victorious, bool resetHistory)
        {
            if (_cleaned) return;
            _cleaned = true;
            ClearBeatProjectiles();
            Attacks.StopPhrase();
            StageMoves.EndEncounter();
            Crowd.StopPhrase();
            StopVibration();
            _audio?.Stop();
            _arena?.Hatch(true);
            if (_hud != null) Destroy(_hud.gameObject);
            Restore(victorious, resetHistory);
            VictoryReady = victorious;
        }

        private void OnDisable()
        {
            if (_grid != null) Finish(false, resetHistory: false);
        }

        private void OnDestroy()
        {
            if (_grid != null) Finish(false, resetHistory: false);
        }
    }
}









