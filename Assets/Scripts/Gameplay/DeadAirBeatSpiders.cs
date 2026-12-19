using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Overtime
{
    // One temporal actor for the pair; no generic AI ticks, pathfinding or gate counts.
    // These are actual campaign WallCrawler prefabs using their combat rig and clips.
    internal sealed class DeadAirBeatSpiders : TemporalActor<DeadAirSpiderFormation>
    {
        private DeadAirEncounter _owner;
        private DeadAirArena _arena;
        private TemporalDirector _director;
        private readonly SecurityEnemy[] _model = new SecurityEnemy[DeadAirSpiderMarch.Cap];
        private readonly WallCrawlerPresentation[] _pose = new WallCrawlerPresentation[DeadAirSpiderMarch.Cap];
        private readonly LineRenderer[] _marks = new LineRenderer[DeadAirSpiderMarch.Cap];
        private Material _glow;
        private DeadAirSpiderFormation _live, _forecast, _next;
        private int _epoch;
        private long _lastToken = -1;
        private bool _armed;
        private double _phaseTime, _shownAt;
        private float _pulse;
        private readonly long[] _stompSpent = { -1, -1 };

        internal int ActiveCount => (_live.HpFirst > 0 ? 1 : 0) +
            (_live.HpSecond > 0 && _live.Age >= DeadAirSpiderMarch.Delay ? 1 : 0);
        internal int WarnedCount => _forecast.HpFirst > 0 ? 2 : 0;
        internal float WorldAge => _live.Age;
        internal bool HasAuthenticRig => _model[0] != null && _pose[0] != null && _model[0].Kind == SecurityEnemyKind.WallCrawler;

        internal static DeadAirBeatSpiders Attach(DeadAirEncounter owner, DeadAirArena arena, TemporalDirector director)
        {
            var unit = owner.gameObject.AddComponent<DeadAirBeatSpiders>();
            unit._owner = owner;
            unit._arena = arena;
            unit._director = director;
            return unit;
        }

        internal void Bind(SectorRoute route)
        {
            if (_model[0] != null || route.Plan == null) return;
            SecurityEnemy source = null;
            // Resolve the original prefab via the actual authored campaign marker;
            // debug travel does not change the first checkpoint definition.
            for (var index = 0; index < route.Plan.Count && source == null; index++)
                foreach (var node in route.Plan.At(index))
                    foreach (var slot in node.Room.Prefab.Markers)
                        if (slot?.Enemy != null && slot.Enemy.Kind == SecurityEnemyKind.WallCrawler)
                        {
                            source = slot.Enemy;
                            break;
                        }
            if (source == null) return;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                _glow = new Material(shader) { hideFlags = HideFlags.DontSave, name = "DEAD AIR / encore port indicator" };
                _glow.SetColor("_BaseColor", new Color(.40f, 1.15f, .93f));
            }

            for (var i = 0; i < _model.Length; i++)
            {
                _model[i] = Instantiate(source, transform);
                _model[i].name = "DEAD AIR / Encore WallCrawler " + (i + 1);
                _pose[i] = _model[i].GetComponent<WallCrawlerPresentation>();
                foreach (var shape in _model[i].GetComponentsInChildren<Collider>(true)) shape.enabled = false;
                _model[i].gameObject.SetActive(false);
                var mark = new GameObject("Encore wall port " + (i + 1));
                mark.transform.SetParent(transform, false);
                var line = mark.AddComponent<LineRenderer>();
                line.positionCount = 33;
                line.sharedMaterial = _glow;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                _marks[i] = line;
            }
        }

        internal override void ResetState()
        {
            StopPhrase();
            _lastToken = -1;
            _phaseTime = 0d;
        }

        internal void StopPhrase()
        {
            _epoch++;
            _armed = false;
            _forecast = _next = _live = default;
            _stompSpent[0] = _stompSpent[1] = -1;
            HideMarks();
            foreach (var item in _model)
                if (item != null) item.gameObject.SetActive(false);
        }

        internal void Clock(DeadAirPhase phase, double t)
        {
            if (phase != DeadAirPhase.Reprise || !_owner.AttackDamageAllowed || !HasAuthenticRig || t < _phaseTime) return;
            _armed = true;
            _phaseTime = t;
            _pulse = Mathf.Pow(1f - (float)(t / DeadAirSpiderMarch.Delay % 1d), 4f);
            if (!DeadAirSpiderMarch.Phrase(t, out var token, out var warn, out var spawn)) return;
            var forward = _director.WorldTimeline.Direction == TemporalDirection.Forward;
            if (!forward) _next = default;
            if (WarnedCount > 0 && (t >= spawn || _forecast.Token != token))
            {
                if (forward && _forecast.Token == token && t - spawn <= .15d && t - _shownAt >= .75d)
                    _next = _forecast;
                _forecast = default;
                HideMarks();
            }
            // Beat classification is epsilon-tolerant; do not spend a cue at a DSP
            // sample just below the exact warning boundary.
            if (token > _lastToken && t >= warn)
            {
                _lastToken = token;
                if (forward && t <= spawn - .78d && _live.HpFirst + _live.HpSecond == 0 &&
                    _next.HpFirst == 0 && _live.Age <= 0f && TryArrange(token, out var arranged))
                {
                    _forecast = arranged;
                    _shownAt = t;
                }
            }

            if (WarnedCount > 0)
            {
                Mark(0, _forecast.First, (float)((t - _shownAt) / (spawn - _shownAt)));
                Mark(1, _forecast.Second, (float)((t - _shownAt) / (spawn - _shownAt)));
            }
            else if (_live.Generation == _epoch && _live.Age > 0f)
            {
                for (var lane = 0; lane < _model.Length; lane++)
                {
                    var age = _live.Age - lane * DeadAirSpiderMarch.Delay;
                    if (age >= 0f && age < .64f || age > 4.65f && age < DeadAirSpiderMarch.Span)
                        Mark(lane, lane == 0 ? _live.First : _live.Second, age < .64f ? 1f - age / .64f : Mathf.InverseLerp(4.65f, DeadAirSpiderMarch.Span, age));
                    else _marks[lane].enabled = false;
                }
            }
            else HideMarks();
        }

        private bool TryArrange(long token, out DeadAirSpiderFormation frame)
        {
            frame = default;
            var radial = (_director.ControlledPlayer.transform.position - _arena.Center).normalized;
            for (var bank = 0; bank < 2; bank++)
            {
                var a = LocalPort(0, token, bank);
                var b = LocalPort(1, token, bank);
                if (!DeadAirSpiderMarch.SafePort(a, radial, -transform.up, _arena.Radius) ||
                    !DeadAirSpiderMarch.SafePort(b, radial, -transform.up, _arena.Radius)) continue;
                frame = new DeadAirSpiderFormation
                {
                    Generation = _epoch, Token = token, First = a, Second = b, HpFirst = 2, HpSecond = 2
                };
                return true;
            }
            return false;
        }

        private Vector3 LocalPort(int lane, long token, int bank) =>
            transform.TransformDirection(DeadAirSpiderMarch.Port(lane, token, bank));

        internal override void Simulate(float step)
        {
            if (!_armed || !_owner.AttackDamageAllowed || step <= 0f) return;
            if (_next.HpFirst > 0)
            {
                _live = _next;
                _next = default;
            }
            if (_live.HpFirst == 0 && _live.HpSecond == 0 && _live.Age <= 0f) return;
            var previous = _live.Age;
            _live.Age += step;
            if (_live.HpFirst == 0) _live.FadeFirst += step;
            if (_live.HpSecond == 0) _live.FadeSecond += step;
            if (_live.Age > DeadAirSpiderMarch.Span + DeadAirSpiderMarch.Delay)
            {
                _live = default;
                return;
            }

            // Optional control hazard: visible lift/stomp if you stand in formation.
            // One modest contact per crawler, never while a conductor attack is active.
            Stomp(0, previous, _live.Age, _live.HpFirst);
            Stomp(1, previous - DeadAirSpiderMarch.Delay, _live.Age - DeadAirSpiderMarch.Delay, _live.HpSecond);
        }

        private void Stomp(int lane, float before, float after, int hp)
        {
            var impact = DelayForStomp;
            if (hp <= 0 || before >= impact || after < impact || _stompSpent[lane] == _live.Token ||
                _owner.Attacks.Current.Kind != DeadAirThreat.None || _owner.StageMoves.ReservesForeground || _owner.Crowd.BlocksSpiderPressure ||
                !_director.CanDamagePlayer) return;
            var source = Position(_live, lane, after);
            var toward = _director.ControlledPlayer.transform.position - source;
            if (toward.sqrMagnitude < 1.35f * 1.35f && _director.DamagePlayer(6, source)) _stompSpent[lane] = _live.Token;
        }

        private const float DelayForStomp = 4.5f * DeadAirSpiderMarch.Delay;

        internal bool TryPulse(in Ray aim, out Vector3 impact)
        {
            impact = aim.GetPoint(15f);
            if (!_armed || _live.Generation != _epoch || !_director.CanAffectWorld) return false;
            var closest = float.PositiveInfinity;
            var pick = -1;
            for (var i = 0; i < _model.Length; i++)
            {
                var hp = i == 0 ? _live.HpFirst : _live.HpSecond;
                var age = _live.Age - i * DeadAirSpiderMarch.Delay;
                if (hp <= 0 || age < 0f || age > DeadAirSpiderMarch.Span) continue;
                var shell = Position(_live, i, age);
                var to = shell - aim.origin;
                var along = Vector3.Dot(to, aim.direction);
                if (along <= .25f || along > closest || (to - aim.direction * along).sqrMagnitude > .66f * .66f) continue;
                closest = along;
                pick = i;
                impact = aim.GetPoint(along);
            }
            if (pick < 0) return false;
            if (pick == 0) _live.HpFirst--;
            else _live.HpSecond--;
            _director.InvalidateWorldFrame();
            return true;
        }

        private Vector3 Position(in DeadAirSpiderFormation frame, int lane, float age)
        {
            var baseDirection = transform.InverseTransformDirection(lane == 0 ? frame.First : frame.Second);
            var track = DeadAirSpiderMarch.Walk(baseDirection, _arena.Radius, Mathf.Clamp(age, 0f, DeadAirSpiderMarch.Span), lane);
            return _arena.Center + transform.TransformDirection(track) * (_arena.Radius - DeadAirSpiderMarch.Clearance);
        }

        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces)
        {
            var fraction = (float)TemporalTimeline.TickDuration *
                (timeline.Direction == TemporalDirection.Reverse ? -timeline.PreviewFraction : timeline.ForwardFraction);
            for (var lane = 0; lane < _model.Length; lane++)
            {
                var model = _model[lane];
                if (model == null) continue;
                var age = _live.Age + fraction - lane * DeadAirSpiderMarch.Delay;
                var hp = lane == 0 ? _live.HpFirst : _live.HpSecond;
                var fade = lane == 0 ? _live.FadeFirst : _live.FadeSecond;
                var visible = _armed && _live.Generation == _epoch && age >= 0f && age <= DeadAirSpiderMarch.Span && (hp > 0 || fade < .52f);
                model.gameObject.SetActive(visible);
                if (!visible) continue;
                var point = Position(_live, lane, age);
                var up = (_arena.Center - point).normalized;
                var face = GravityFrame.Tangent(transform.forward, up);
                var turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 5f, age / DeadAirSpiderMarch.Delay));
                var ahead = Quaternion.AngleAxis((lane == 0 ? -180f : 180f) * turn, up) * face;
                model.transform.SetPositionAndRotation(point, Quaternion.LookRotation(ahead, up));
                model.Health.Restore(hp * 45);
                var windup = hp > 0 && age >= DelayForStomp - WallCrawlerPresentation.WindupSeconds &&
                    age < DelayForStomp && (_director.ControlledPlayer.transform.position - point).sqrMagnitude < 2.2f * 2.2f;
                var gait = new SecurityEnemy.AiState
                {
                    State = hp == 0 ? SecurityEnemyState.Dead : windup ? SecurityEnemyState.Aiming : SecurityEnemyState.Moving,
                    DeathTime = fade,
                    PhaseRemaining = Mathf.Max(0f, DelayForStomp - age),
                    StrideDistance = .87f * age / DeadAirSpiderMarch.Delay,
                    CrawlerHitFlash = (hp < 2 ? .10f : .042f) * _pulse
                };
                _pose[lane].Present(gait, _director.ReducedMotion);
            }
        }

        private void Mark(int lane, Vector3 normal, float charge)
        {
            if (_glow == null) return;
            var line = _marks[lane];
            line.enabled = true;
            line.widthMultiplier = Mathf.Lerp(.032f, .094f, charge);
            var forward = GravityFrame.Tangent(transform.forward, normal);
            var arc = Mathf.Lerp(1.19f, .61f, charge) / _arena.Radius;
            for (var i = 0; i < line.positionCount; i++)
            {
                var azimuth = i * 2f * Mathf.PI / (line.positionCount - 1);
                var radial = DeadAirThreatRules.OnRing(normal, forward, arc * (1f + .065f * Mathf.Sin(azimuth * 6f)), azimuth);
                line.SetPosition(i, _arena.Center + radial * (_arena.Radius - .09f));
            }
        }

        private void HideMarks()
        {
            foreach (var mark in _marks) if (mark != null) mark.enabled = false;
        }

        private protected override DeadAirSpiderFormation CaptureState() => _live;

        private protected override void RestoreState(in DeadAirSpiderFormation snapshot)
        {
            _next = default;
            _live = _armed && snapshot.Generation == _epoch ? snapshot : default;
        }

        internal override void ReleaseHistory()
        {
            StopPhrase();
            base.ReleaseHistory();
        }

        private void OnDestroy()
        {
            if (_glow != null) Object.Destroy(_glow);
        }
    }
}
