using UnityEngine;

namespace Overtime
{
    // One foreground, two clocks. DSP chooses a phrase once; its physical effects
    // are recorded by the world timeline. Scores and a paid disarm never rewind.
    [DisallowMultipleComponent]
    internal sealed class DeadAirStageMoves : TemporalActor<DeadAirStageFrame>
    {
        private DeadAirEncounter _owner;
        private DeadAirArena _arena;
        private TemporalDirector _director;
        private DeadAirStageLook _look;
        private DeadAirPhase _phase;
        private int _epoch;
        private readonly long[] _voiceKeys = new long[48];
        private double _phaseTime, _shownAt;
        private long _lastToken = -1, _received = -1;
        private DeadAirStageWord _word;
        private DeadAirStageFrame _forecast, _next, _live;
        private byte _silenced;
        private bool _armed;
        // Pod destruction is a paid rhythm decision (like boss score). Wave travel rewinds.
        private byte _orbitMask;
        private readonly DeadAirAmpWave[] _waves = new DeadAirAmpWave[2];
        private readonly long[] _paidWaves = new long[2];
        private readonly double[] _nextWave = new double[2];
        private long _sequence;
        private bool _initialPair;
        internal const int UnshieldedHit = 5;
        internal const double ReturnBeats = 24d;
        private double _showBeat;
        private readonly double[] _returnAt = { double.PositiveInfinity, double.PositiveInfinity };
        private readonly Vector3[] _mooring = new Vector3[2];
        private readonly double[] _mooredAt = { -100d, -100d };
        private double _orbitBeat, _beatOffset, _previousPhaseBeat;
        internal byte OrbitMask => _orbitMask;
        internal int LiveAmps => (_orbitMask & 1) + ((_orbitMask >> 1) & 1);
        internal int IncomingDamageUnits => UnshieldedHit - LiveAmps;
        internal int AmpBoon(int baseDamage) => Mathf.RoundToInt(baseDamage * (1f + .13f * LiveAmps));
        internal Vector3 OrbitPosition(int lane)
        {
            if(_owner.Attacks != null && _owner.Attacks.TryLockedAmp(lane,out var frozen)) return frozen;
            var free = DeadAirAmpWave.Orbit(_arena.Center,_arena.TargetPoint,
                _arena.transform.up,_arena.transform.right,_orbitBeat,lane);
            var t = Mathf.Clamp01((float)(_orbitBeat-_mooredAt[lane])/.9f);
            return t>=1f ? free : Vector3.Lerp(_mooring[lane],free,Mathf.SmoothStep(0f,1f,t));
        }
        internal DeadAirStageMove Forecast => _forecast.Kind;
        internal DeadAirStageFrame Preview => _forecast;
        internal DeadAirStageFrame Current => _live;
        internal byte Silenced => _silenced;
        internal bool Visible => _forecast.Kind != DeadAirStageMove.None || _live.Kind != DeadAirStageMove.None;
        internal bool ReservesForeground => _forecast.Kind != DeadAirStageMove.None || _next.Kind != DeadAirStageMove.None ||
            _live.Kind != DeadAirStageMove.None && _live.Age <= DeadAirStageShape.DamageEnd(_live.Kind);

        internal static DeadAirStageMoves Attach(DeadAirEncounter owner, DeadAirArena arena, TemporalDirector director)
        {
            var a = owner.gameObject.AddComponent<DeadAirStageMoves>();
            a._owner = owner;
            a._arena = arena;
            a._director = director;
            a._look = new DeadAirStageLook(owner.transform);
            return a;
        }

        internal override void ResetState()
        {
            EndEncounter();
            _phase = default;
        }

        internal void EndEncounter()
        {
            _orbitMask = 0;
            _initialPair = false;
            _showBeat = 0d;
            _returnAt[0] = _returnAt[1] = double.PositiveInfinity;
            _mooredAt[0] = _mooredAt[1] = -100d;
            _orbitBeat = _beatOffset = _previousPhaseBeat = 0d;
            StopPhrase();
        }

        internal void StopPhrase()
        {
            _epoch++;
            _phaseTime = double.NegativeInfinity;
            _lastToken = _received = -1;
            _forecast = _next = _live = default;
            _word = default;
            _silenced = 0;
            System.Array.Clear(_voiceKeys, 0, _voiceKeys.Length);
            _armed = false;
            System.Array.Clear(_waves, 0, _waves.Length);
            _look?.Clear();
        }

        internal void Clock(DeadAirPhase phase, double seconds, bool primaryBusy, double scoreSeconds)
        {
            if (_phase != phase)
            {
                StopPhrase();
                _beatOffset += _previousPhaseBeat;
                _previousPhaseBeat = 0d;
                _phase = phase;
            }
            if (!_owner.AttackDamageAllowed || seconds < 0d || seconds < _phaseTime) return;
            _armed = true;
            _phaseTime = seconds;
            var forward = _director.WorldTimeline.Direction == TemporalDirection.Forward;
            if (!forward) _next = default;
            _previousPhaseBeat = seconds / DeadAirBeatGrid.SecondsPerBeat(_phase);
            _orbitBeat = _beatOffset + _previousPhaseBeat;
            // All acts share the mastered song tempo. The continuous DSP-position
            // clock includes bridges; real-time pauses and rewinding never pay twice.
            _showBeat = scoreSeconds / DeadAirBeatGrid.SecondsPerBeat(DeadAirPhase.Carrier);
            for(int i=0;i<2;i++) if(_owner.Attacks.TryLockedAmp(i,out var moored))
            { _mooring[i]=moored; _mooredAt[i]=_orbitBeat; }
            if (!_initialPair && _orbitBeat >= 6d && forward && !primaryBusy)
            {
                _initialPair = true;
                Deploy();
            }
            // Amp Gate now owns their paired pulses and contact. Do not stack the old
            // solitary wave, Shelter or Scrape on top of a marked lane or cell.
            if(forward && _initialPair && !primaryBusy)
            {
                for(int i=0;i<2;i++)
                    if(_showBeat + 1e-9d >= _returnAt[i]) DeploySlot(i);
            }
            Draw(_live);
        }

        private DeadAirStageFrame Snapshot(in DeadAirStageWord word)
        {
            var player = _director.ControlledPlayer;
            var radial = (player.transform.position - _arena.Center).normalized;
            var forward = GravityFrame.Tangent(player.CameraRig.Heading, radial);
            var side = Vector3.Cross(player.Motor.Up, forward).normalized;
            if (side.sqrMagnitude < .5f) side = Vector3.Cross(forward, radial).normalized;
            return new DeadAirStageFrame
            {
                Kind = word.Kind, Token = word.Token, Generation = _epoch, Radius = player.Motor.SurfaceLock.BodyRadius,
                Radial = radial, Along = word.Kind == DeadAirStageMove.Scrape && (word.Token / 100) % 2 == 0 ? -forward : forward,
                Side = side
            };
        }

        internal Vector3 MoveFlight(Vector3 normal, Vector3 center)
        {
            if (_live.Kind == DeadAirStageMove.Scrape)
            {
                var age = PreviewAge(_live);
                return center + DeadAirStageShape.FlightDisplacement(_live, age, normal - center);
            }
            if (_forecast.Kind != DeadAirStageMove.Scrape || _phaseTime <= _word.Commit - .57d) return normal;
            var progress = Mathf.InverseLerp((float)(_word.Commit - .57d), (float)_word.Commit, (float)_phaseTime);
            var wind = Mathf.Sin(progress * Mathf.PI);
            return normal - _forecast.Radial * (.44f * wind * wind);
        }

        private void Deploy()
        {
            DeploySlot(0);
            DeploySlot(1);
        }

        private void DeploySlot(int lane)
        {
            // This is authoritative outside world snapshots. Once returned, a rewind
            // cannot duplicate its return cue or bring an old lane into a warning.
            _returnAt[lane]=double.PositiveInfinity;
            if((_orbitMask&(1<<lane))!=0)return;
            _orbitMask|=(byte)(1<<lane);
            _mooredAt[lane]=-100d;
            _look.Cue("BossAmpWarning", lane, OrbitPosition(lane));
        }

        private void ConductWaves(bool otherPhrase)
        {
            for (int i=0;i<2;++i)
            {
                if ((_orbitMask & (1 << i)) == 0 || _orbitBeat < _nextWave[i] || _waves[i].Id != 0)
                    continue;
                // Stagger the two mouths; never catch up missed volleys after a hitch.
                if (otherPhrase || _forecast.Kind != DeadAirStageMove.None) continue;
                _nextWave[i] = _orbitBeat + 12d;
                _nextWave[1-i] = System.Math.Max(_nextWave[1-i], _orbitBeat + 3d);
                _waves[i] = new DeadAirAmpWave { Id=++_sequence, Start=OrbitPosition(i),
                    End=_director.ControlledPlayer.transform.position };
                _look.Cue("BossAmpWarning",i,OrbitPosition(i));
            }
        }

        internal bool FindAmp(Ray aim, out int lane, out float distance)
        {
            lane = -1;
            distance = float.PositiveInfinity;
            if (!_owner.AttackDamageAllowed) return false;
            for (int i=0;i<2;++i)
                if ((_orbitMask & (1 << i)) != 0 &&
                    DeadAirAmpWave.RayDistance(aim,OrbitPosition(i),DeadAirAmpWave.BodyHitRadius,out var t) && t < distance)
                    { lane = i; distance = t; }
            return lane >= 0;
        }

        internal bool CounterAmp(int lane)
        {
            if (!_owner.AttackDamageAllowed || (uint)lane >= 2u || (_orbitMask & (1<<lane)) == 0) return false;
            _orbitMask &= (byte)~(1<<lane);
            _returnAt[lane] = _showBeat + ReturnBeats;
            _waves[lane] = default;
            _look.Cue("BossAmpCut",lane,OrbitPosition(lane));
            Draw(_live);
            return true;
        }

        private void StepWaves(float dt)
        {
            for (int i=0;i<2;++i)
            {
                ref var w = ref _waves[i];
                if(w.Id == 0 || (_orbitMask & (1 << i)) == 0) continue;
                float age = w.Age;
                if(age < DeadAirAmpWave.Tell) w.Start = OrbitPosition(i);
                w.Age += dt;
                if(w.Age < DeadAirAmpWave.Tell) continue;
                if(age < DeadAirAmpWave.Tell) _look.Cue("BossAmpCommit",i,w.Start);
                var a = w.Position(age);
                var b = w.Position(w.Age);
                var player = _director.ControlledPlayer;
                var ab = b-a;
                var near = a + ab * Mathf.Clamp01(Vector3.Dot(player.transform.position-a,ab) /
                    Mathf.Max(.000001f,ab.sqrMagnitude));
                if(_paidWaves[i] < w.Id && _director.CanDamagePlayer &&
                    (player.Capsule.ClosestPoint(near)-near).sqrMagnitude <= DeadAirAmpWave.ImpactRadius*DeadAirAmpWave.ImpactRadius &&
                    _director.DamagePlayer(9,w.Start)) _paidWaves[i] = w.Id;
                if(w.Age >= w.EndAge) w = default;
            }
        }

        internal override void Simulate(float step)
        {
            if (!_armed || !_owner.AttackDamageAllowed || step <= 0f) return;
            StepWaves(step);
            if (_next.Kind != DeadAirStageMove.None)
            {
                _live = _next;
                _next = default;
            }
            if (_live.Kind == DeadAirStageMove.None) return;
            var prev = _live.Age;
            _live.Age += step;
            var player = _director.ControlledPlayer;
            var radial = (player.transform.position - _arena.Center).normalized;
            var danger = _director.CanDamagePlayer;
            switch (_live.Kind)
            {
                case DeadAirStageMove.Scrape:
                    var scrape = _arena.Center + DeadAirStageShape.ScrapeDirection(_live, _live.Age) * (_arena.Radius - .04f);
                    if (Crossed(prev, DeadAirStageShape.ScrapeBegin) && CanVoice(_live.Token, 3)) _look.Cue("BossScrapePass", 0, scrape);
                    if (danger && DeadAirStageShape.ScrapeTouches(_live, prev, radial)) Contact(17, scrape);
                    break;
                case DeadAirStageMove.Amps:
                    if (Crossed(prev, DeadAirStageShape.AmpImpact))
                        for (var lane = 0; lane < 2; ++lane)
                        {
                            if ((_live.Silenced & (1 << lane)) != 0) continue;
                            var dir = DeadAirStageShape.AmpFootprint(_live, lane);
                            var source = _arena.Center + DeadAirStageShape.AmpPosition(_live, lane);
                            if (CanVoice(_live.Token, 3 + lane)) _look.Cue("BossAmpCommit", lane, source);
                            if (danger && DeadAirStageShape.Within(dir, radial, DeadAirStageShape.AmpDanger, _live.Radius))
                                Contact(15, source);
                        }
                    break;
                case DeadAirStageMove.Shelter:
                    if (Crossed(prev, DeadAirStageShape.ShelterImpact))
                    {
                        if (CanVoice(_live.Token, 3)) _look.Cue("BossShelterDrop", 0, _arena.Center);
                        if (danger && !DeadAirStageShape.Protected(_live, radial)) Contact(18, _arena.Center);
                    }
                    break;
            }
            if (_live.Age > DeadAirStageShape.Duration(_live.Kind)) _live = default;
        }

        private bool Crossed(float previous, float moment) => previous < moment && _live.Age >= moment;
        private bool CanVoice(long token, int index)
        {
            var key = (token + 1) * 8 + index;
            var slot = (int)(key % _voiceKeys.Length);
            if (_voiceKeys[slot] == key) return false;
            _voiceKeys[slot] = key;
            return true;
        }

        private void Contact(int amount, Vector3 source)
        {
            // Health is not charged twice if world-only rewind replays a pulse
            // against the same player, even if another phrase was shown meanwhile.
            if (_live.Token > _received && _director.DamagePlayer(AmpBoon(amount), source))
                _received = _live.Token;
        }

        private float PreviewAge(in DeadAirStageFrame f)
        {
            var timeline = _director.WorldTimeline;
            var fraction = timeline.Direction == TemporalDirection.Reverse ? -timeline.PreviewFraction : timeline.ForwardFraction;
            return Mathf.Max(0f, f.Age + (float)TemporalTimeline.TickDuration * fraction);
        }
        private void Draw(DeadAirStageFrame frame)
        {
            if (frame.Kind != DeadAirStageMove.None) frame.Age = PreviewAge(frame);
            // Keep the same physical pod visible during the subframe between DSP
            // commitment and the first world tick. This is presentation only.
            var preview = _forecast;
            if (preview.Kind == DeadAirStageMove.None && frame.Kind == DeadAirStageMove.None && _next.Kind == DeadAirStageMove.Amps)
                preview = _next;
            var progress = preview.Kind != DeadAirStageMove.None
                ? Mathf.InverseLerp((float)_shownAt, (float)_word.Commit, (float)_phaseTime) : 0f;
            _look?.Show(preview, frame, progress, _silenced, _arena.Center, _arena.Radius, _arena.TargetPoint,
                _director.ReducedMotion, _director.ControlledPlayer.transform.position, _owner.AttackDamageAllowed,
                Mathf.Max(0f, (float)(_phaseTime - _shownAt)));
            for(int i=0;i<2;++i)
                _look?.OrbitPod(i,(_orbitMask & (1<<i)) != 0,OrbitPosition(i),_arena.TargetPoint,
                    _director.ControlledPlayer.transform.position,_waves[i],_orbitBeat,_director.ReducedMotion);
        }

        private protected override DeadAirStageFrame CaptureState()
        {
            var f = _live;
            f.Generation = _epoch;
            f.WaveA = _waves[0]; f.WaveB = _waves[1];
            return f;
        }
        private protected override void RestoreState(in DeadAirStageFrame snapshot)
        {
            _next = default;
            _live = _armed && snapshot.Generation == _epoch ? snapshot : default;
            _waves[0] = (_orbitMask & 1) != 0 ? _live.WaveA : default;
            _waves[1] = (_orbitMask & 2) != 0 ? _live.WaveB : default;
        }

        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces) => Draw(_live);
        private void OnDestroy() => _look?.Dispose();
    }
}
