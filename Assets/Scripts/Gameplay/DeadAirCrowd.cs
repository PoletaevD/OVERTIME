using UnityEngine;

namespace Overtime
{
    // Floor model becomes a world actor; DSP never comes from the actor's history.
    [DisallowMultipleComponent]
    internal sealed class DeadAirCrowd : TemporalActor<DeadAirCrowdFrame>
    {
        private DeadAirEncounter _owner;
        private DeadAirArena _arena;
        private TemporalDirector _director;
        private DeadAirCrowdLook _look;
        private DeadAirCrowdFrame _live;
        private DeadAirPhase _phase;
        private double _beats, _beatOffset;
        private float _localBeat;
        private DeadAirPhase _dancePhase;
        private int _generation, _dead;
        private bool _armed;
        private readonly Vector3[] _death = new Vector3[DeadAirCrowdRules.Count];
        private EncounterLoot _loot;
        internal int DeadMask => _dead;
        internal int ActiveCount => 0; // No hostile performers.
        
        internal static DeadAirCrowd Attach(DeadAirEncounter owner, DeadAirArena arena, TemporalDirector director)
        {
            var a = owner.gameObject.AddComponent<DeadAirCrowd>();
            a._owner = owner;
            a._arena = arena;
            a._director = director;
            a._look = new DeadAirCrowdLook(owner.transform);
            a.Print();
            return a;
        }

        internal bool IsDead(int index) => index >= 0 && index < DeadAirCrowdRules.Count && (_dead & (1 << index)) != 0;
        internal DeadAirDancerMood Mood(int index) => IsDead(index) ? DeadAirDancerMood.Dead :
            DeadAirDancerMood.Idle;

        internal override void ResetState() => StopPhrase();

        internal void StopPhrase()
        {
            ++_generation;
            _armed = false;
            _phase = default;
            _live = new DeadAirCrowdFrame { Generation = _generation, Foreground = -1 };
            Print();
        }

        internal void Clock(DeadAirPhase phase, double seconds, double carrierOffset = 0d)
        {
            if (!_owner.Active || seconds < 0d) return;
            if (_phase != phase)
            {
                StopPhrase();
                _phase = phase;
            }
            _armed = true;
            if (_dancePhase != phase) { _dancePhase=phase; _beatOffset=_beats; }
            _localBeat=(float)(seconds/DeadAirBeatGrid.SecondsPerBeat(phase));
            _beats = _beatOffset + _localBeat + carrierOffset / DeadAirBeatGrid.SecondsPerBeat(phase);
            Print();
        }

        internal void Preview(double seconds)
        {
            // A pose sample cannot arm targets or change history/loot state.
            var beat = (float)(seconds / DeadAirBeatGrid.SecondsPerBeat(DeadAirPhase.Carrier));
            Print(DeadAirPhase.Carrier, beat, beat);
        }

        internal Vector3 TargetPoint(int index)
        {
            var radial = Radial(index);
            return _arena.Center + radial * (FootRadius - DeadAirCrowdRules.HitHeight);
        }

        private float FootRadius => _arena.Radius - .075f;
        internal Vector3 Radial(int index)
        {
            if (IsDead(index)) return _death[index];
            return Port(index);
        }
        private Vector3 Port(int index) => _arena.transform.TransformDirection(DeadAirCrowdRules.Port(index)).normalized;

        internal bool FindTarget(Ray aim, out int index, out float distance)
        {
            index = -1;
            distance = float.PositiveInfinity;
            if (!_armed || !_owner.AttackDamageAllowed || !_look.Authentic) return false;
            for (var i = 0; i < DeadAirCrowdRules.Count; ++i)
            {
                if (IsDead(i) || !DeadAirAmpWave.RayDistance(aim, TargetPoint(i), DeadAirCrowdRules.HitRadius,out var along) || along >= distance) continue;
                index = i; distance = along;
            }
            return index >= 0;
        }

        internal bool DestroyDancer(int index)
        {
            if (!_armed || !_owner.AttackDamageAllowed || (uint)index >= DeadAirCrowdRules.Count || IsDead(index)) return false;
            _death[index] = Radial(index);
            _dead |= 1 << index;
            _look.Cue(false, _arena.Center + _death[index] * (FootRadius - .8f));
            // EncounterLoot owns payment and perks. The irreversible dead mask
            // prevents paying again if either timeline crosses the same hit twice.
            if (!_loot) _loot = GetComponent<EncounterLoot>();
            _loot?.DropDancerSupply(_arena.Center + _death[index] * (FootRadius - .70f), -_death[index]);
            Print();
            return true;
        }

        internal bool BlocksSpiderPressure => false;
        internal override void Simulate(float step) { } // Choreography follows the conductor, not AI ticks.

        private void Print() => Print(_dancePhase, _localBeat, (float)_beats);

        private void Print(DeadAirPhase dancePhase, float localBeat, float beat)
        {
            if (_look == null) return;
            var center = _arena.Center;
            for (var i = 0; i < DeadAirCrowdRules.Count; ++i)
            {
                var radial = Radial(i);
                var heading = GravityFrame.Tangent(-_arena.transform.right * .24f + _arena.transform.forward, radial);
                // Galleries catch the beat in sequence around the sphere.
                var dance = DeadAirRave.CueBreak(dancePhase,localBeat - (1f+radial.y)*.33f,0f,_director.ReducedMotion);
                _look.Pose(i, center + radial * FootRadius, -radial, heading, Mood(i),
                    (float)beat, 0f, 0f, _director.ReducedMotion,dance.Power);
            }
        }

        private protected override DeadAirCrowdFrame CaptureState() => _live;
        private protected override void RestoreState(in DeadAirCrowdFrame snapshot)
        {
            // Dancing remains on the song clock. Paid drops/deaths do not rewind.
        }

        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces) => Print();
        private void OnDestroy() => _look?.Dispose();
    }
}
