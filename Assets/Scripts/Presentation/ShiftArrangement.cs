using System;
using UnityEngine;

namespace Overtime
{
    internal enum ShiftMood { Lobby, Transit, Contact, Pressure, Lockdown, Pursuit, Overdrive, Release, Victory }
    internal enum ShiftCue { None, FoldTime, Afterimage, TimeDilation, TimeReturns, PursuitPhase, OverdrivePhase, Reconciled }

    // The score runs on musical time, never on a rewound damage or simulation clock.
    // This class has no dependency on Unity audio devices and can be replayed in tests.
    internal sealed class ShiftArrangement
    {
        internal const double Bpm = 120d;
        internal const double Loop = 64d;
        private const double Eighth = 30d / Bpm;
        internal const int Layers = 7;

        private readonly float[] _faders = new float[Layers];
        private readonly float[] _target = new float[Layers];
        private double _lastTransition, _nextStep, _pressuredUntil, _nextCue, _powerAt;
        private ShiftMood _pending;
        private TemporalMode _mode;
        private bool _started, _wasDucked;
        private int _bossReceipt;
        private bool _victoryReceipt;

        internal ShiftMood Playing { get; private set; }
        internal float Level(int i) => _faders[i];
        internal float Target(int i) => _target[i];
        internal int Phrase { get; private set; }

        internal void NewRoom()
        {
            _pressuredUntil = 0;
            _bossReceipt = 0;
            _victoryReceipt = false;
        }

        internal ShiftCue Step(double clock, float elapsed, ShiftMood request, TemporalMode mode, bool ducked, float master)
        {
            var dt = Mathf.Clamp(elapsed,0f,.125f);
            if (!_started)
            {
                Playing = _pending = request;
                _mode = mode;
                _started = true;
            }
            // A single busy frame is not a change in orchestration. A temporary lull
            // inside a deployment should not silence and immediately re-fire percussion.
            if (request == ShiftMood.Pressure) _pressuredUntil = clock + 2.4d;
            if (request == ShiftMood.Contact && clock < _pressuredUntil) request = ShiftMood.Pressure;
            if (request != _pending)
            {
                _pending = request;
                var ready = clock + (request == ShiftMood.Pressure ? .18d : .04d);
                _nextStep = Math.Ceiling(ready/Eighth)*Eighth;
            }

            ShiftCue cue = ShiftCue.None;
            bool reverse = mode is TemporalMode.Reset or TemporalMode.Override or TemporalMode.Recall;
            if (!ducked && Playing != _pending && clock >= _nextStep &&
                (clock - _lastTransition >= .36d || _pending == ShiftMood.Victory))
            {
                Playing = _pending;
                _lastTransition = clock;
            }
            if (!ducked && !reverse)
            {
                int rank = Playing == ShiftMood.Overdrive ? 2 : Playing == ShiftMood.Pursuit ? 1 : 0;
                if (rank > _bossReceipt)
                {
                    _bossReceipt = rank;
                    cue = rank == 2 ? ShiftCue.OverdrivePhase : ShiftCue.PursuitPhase;
                }
                if (Playing == ShiftMood.Victory && !_victoryReceipt)
                {
                    _victoryReceipt = true;
                    cue = ShiftCue.Reconciled;
                }
            }
            if (_mode != mode)
            {
                if (cue == ShiftCue.None && clock >= _nextCue && !_wasDucked && !ducked && Playing != ShiftMood.Victory)
                    cue = mode switch
                    {
                        TemporalMode.BulletTime => ShiftCue.TimeDilation,
                        TemporalMode.Recall => ShiftCue.Afterimage,
                        TemporalMode.Reset or TemporalMode.Override => ShiftCue.FoldTime,
                        _ => clock - _powerAt > .37d ? ShiftCue.TimeReturns : ShiftCue.None
                    };
                _powerAt = clock;
                _mode = mode;
            }
            if (cue != ShiftCue.None) _nextCue = clock + ((int)cue >= (int)ShiftCue.PursuitPhase ? 1.05d : .57d);
            _wasDucked = ducked;

            // Four-bar phrases trade the downbeat between the pulse and the machines.
            Phrase = (int)(clock/8d)%8;
            bool sparse = Phrase == 2 || Phrase == 5 || Phrase == 7;
            Array.Clear(_target,0,_target.Length);
            switch (Playing)
            {
                case ShiftMood.Lobby: Mix(.51f,0,0,0,0,0,0); break;
                case ShiftMood.Transit: Mix(.35f,sparse ? 0 : .042f,0,0,0,0,0); break;
                case ShiftMood.Contact: Mix(.26f,sparse ? .22f : .37f,0,0,sparse ? .125f : .04f,0,0); break;
                case ShiftMood.Pressure: Mix(.20f,sparse ? .24f : .35f,.093f,0,sparse ? .34f : .25f,0,0); break;
                case ShiftMood.Lockdown: Mix(.19f,.16f,.23f,0,0,.33f,0); break;
                case ShiftMood.Pursuit: Mix(.12f,.22f,.11f,0,.19f,.25f,.13f); break;
                case ShiftMood.Overdrive: Mix(.09f,.18f,.05f,0,sparse ? .19f : .30f,.08f,.42f); break;
                case ShiftMood.Release: Mix(.34f,0,0,.057f,0,0,0); break;
                case ShiftMood.Victory: Mix(.38f,0,0,0,0,0,0); break;
            }
            if (Playing != ShiftMood.Victory && mode != TemporalMode.Normal)
            {
                float bed = reverse ? .17f : .52f;
                _target[1] *= bed;
                _target[2] *= bed;
                _target[3] = mode switch
                {
                    TemporalMode.Recall => .25f,
                    TemporalMode.Override => .34f,
                    TemporalMode.Reset => .42f,
                    _ => .18f
                };
                _target[4] *= bed;
                _target[5] *= reverse ? .36f : .79f;
                _target[6] *= reverse ? .31f : .67f;
                if (mode == TemporalMode.Recall)
                {
                    // Only the player is travelling back: the world still owns its pulse.
                    _target[1] = Mathf.Max(_target[1],.14f);
                }
            }
            if (ducked) Mix(.13f,0,0,.031f,0,0,0);

            for (var i = 0; i < Layers; ++i)
            {
                var goal = _target[i]*Mathf.Clamp01(master);
                var tau = master == 0f || ducked ? .056f : i==3 || reverse ? .10f :
                    Playing is ShiftMood.Release or ShiftMood.Victory ? .38f : .245f;
                _faders[i] = Mathf.Lerp(_faders[i],goal,1f-Mathf.Exp(-dt/tau));
                if (Mathf.Abs(_faders[i]-goal) < .00025f) _faders[i]=goal;
            }
            return cue;
        }

        private void Mix(float lobby,float drive,float pulse,float glass,float counter,float oath,float fracture)
        {
            _target[0]=lobby;
            _target[1]=drive;
            _target[2]=pulse;
            _target[3]=glass;
            _target[4]=counter;
            _target[5]=oath;
            _target[6]=fracture;
        }
    }
}
