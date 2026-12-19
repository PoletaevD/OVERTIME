using System;
using UnityEngine;

namespace Overtime
{
    [DisallowMultipleComponent]
    internal sealed class DeadAirAttacks : TemporalActor<DeadAirThreatFrame>
    {
        private DeadAirEncounter _encounter;
        private DeadAirArena _arena;
        private TemporalDirector _director;
        private DeadAirClubLook _look;
        private DeadAirClubCompass _compass;
        private DeadAirMotion _conductor;
        private DeadAirThreatFrame _active, _warning, _launch;
        private int _generation;
        internal int ScoreSeed { get; set; }
        private DeadAirPhase _phase;
        private long _lastToken=-1, _paid=-1, _paidSecond=-1, _lastDropCue=-1;
        private double _phaseTime, _warnedAt, _release, _minimumLead;
        private bool _armed;

        internal DeadAirThreatFrame Current=>_active;
        internal DeadAirThreatFrame Forecast=>_warning.Kind!=DeadAirThreat.None?_warning:_launch;
        internal bool PhraseBusy=>_active.Kind!=DeadAirThreat.None || _warning.Kind!=DeadAirThreat.None || _launch.Kind!=DeadAirThreat.None;

        internal static DeadAirAttacks Attach(DeadAirEncounter encounter,DeadAirArena arena,TemporalDirector director)
        {
            var a=encounter.gameObject.AddComponent<DeadAirAttacks>();a._encounter=encounter;a._arena=arena;a._director=director;
            a._look=new DeadAirClubLook(encounter.transform);a._compass=new DeadAirClubCompass();
            a._conductor=arena.GetComponentInChildren<DeadAirMotion>(true);
            return a;
        }
        internal override void ResetState(){StopPhrase();_phase=default;}
        internal void StopPhrase()
        {
            _generation++;_armed=false;_active=_warning=_launch=default;_lastToken=_paid=_paidSecond=_lastDropCue=-1;
            _phaseTime=double.NegativeInfinity;_look?.Stop();_compass?.Clear();
        }
        internal bool TryLockedAmp(int lane,out Vector3 position)
        {
            var f=_active.Kind==DeadAirThreat.AmpGate?_active:_warning.Kind==DeadAirThreat.AmpGate?_warning:_launch;
            if(f.Kind==DeadAirThreat.AmpGate && (f.Club.Speakers&(1<<lane))!=0)
            {position=lane==0?f.Club.PodA:f.Club.PodB;return true;}
            position=default;return false;
        }
        internal void Clock(DeadAirPhase phase,double seconds)
        {
            if(_phase!=phase){StopPhrase();_phase=phase;}
            if(seconds<_phaseTime || seconds<0 || !_encounter.AttackDamageAllowed)return;
            _phaseTime=seconds;_armed=true;
            var forward=_director.WorldTimeline.Direction==TemporalDirection.Forward;
            if(!forward){_warning=_launch=default;return;}
            if(_warning.Kind!=DeadAirThreat.None)
            {
                var progress=Mathf.Clamp01((float)((seconds-_warnedAt)/(_release-_warnedAt)));
                _conductor?.ThreatTell(Pose(_warning.Kind),progress,false,_director.ReducedMotion);
                if(seconds+1e-8d>=_release)
                {
                    if(seconds-_release<=.16d && seconds-_warnedAt>=_minimumLead && _active.Kind==DeadAirThreat.None) _launch=_warning;
                    _warning=default;
                }
            }
            if(_active.Kind!=DeadAirThreat.None)_conductor?.ThreatTell(Pose(_active.Kind),_active.Age,true,_director.ReducedMotion);
            if(!DeadAirClubScore.TryHighway(phase,seconds,out var cue) || cue.Token<=_lastToken)return;
            _lastToken=cue.Token;
            if(PhraseBusy)return;
            var stage=_encounter.StageMoves;
            var kind=DeadAirEqualizer.Selected(phase,cue.Token)?DeadAirThreat.EqualizerJump:cue.Kind;
            if(kind==DeadAirThreat.AmpGate && stage.OrbitMask==0)return; // player already paid to silence both
            var p=_director.ControlledPlayer;var motor=p.Motor;var target=p.transform.position;var eye=p.AimRay;var up=p.AimUp;
            var radial=(target-_arena.Center).normalized;
            if(motor.Grounded && motor.ContactNormal.sqrMagnitude>.5f) radial=-motor.ContactNormal.normalized;
            // Airborne centres are projected back onto the same sphere. No world-down
            // assumption and no mutating the footprint when they land after the tell.
            var support=radial*motor.SurfaceLock.BodyRadius;
            bool safe=DeadAirClubScore.StartsInSafePocket(ScoreSeed,phase,cue.Token);
            int side=DeadAirClubScore.PocketSide(ScoreSeed,phase,cue.Token);
            var planned=new DeadAirThreatFrame
            {
                Generation=_generation,Token=cue.Token,Kind=kind,Origin=_arena.TargetPoint,Target=_arena.Center+support,
                Club=DeadAirHighway.Make(support,_arena.TargetPoint-_arena.Center,Vector3.Cross(up,eye.direction),
                    motor.SurfaceLock.BodyRadius,phase,safe,side,stage.OrbitMask,stage.OrbitPosition(0),stage.OrbitPosition(1))
            };
            var foot=planned.Club.Metres(radial);
            var exit=DeadAirHighway.Escape(planned,foot,stage.OrbitMask);
            _minimumLead=DeadAirHighway.Need(foot,exit,motor.MovementSpeed);
            if(cue.Launch-seconds<_minimumLead)return;
            _warning=planned;
            _warnedAt=seconds;_release=cue.Launch;
            Sound(_warning,false);
        }
        private static DeadAirThreat Pose(DeadAirThreat k)=>k==DeadAirThreat.NeedleSweep?DeadAirThreat.Echo:k==DeadAirThreat.AmpGate?DeadAirThreat.Sector:k==DeadAirThreat.EqualizerJump?DeadAirThreat.Kick:DeadAirThreat.Reverse;

        private void Sound(in DeadAirThreatFrame f,bool launch)
        {
            if(f.Kind!=DeadAirThreat.AmpGate){_look.Cue(f.Kind,launch,_arena.TargetPoint);return;}
            var mask=(byte)(f.Club.Speakers&_encounter.StageMoves.OrbitMask);
            if((mask&1)!=0)_look.Cue(f.Kind,launch,f.Club.PodA,1);
            if((mask&2)!=0)_look.Cue(f.Kind,launch,f.Club.PodB,2);
        }

        internal override void Simulate(float step)
        {
            if(!_armed || !_encounter.AttackDamageAllowed || step<=0f)return;
            if(_launch.Kind!=DeadAirThreat.None)
            {
                _active=_launch;_launch=default;Sound(_active,true);
            }
            if(_active.Kind==DeadAirThreat.None)return;
            var previous=_active.Age;_active.Age+=step;
            var mask=_encounter.StageMoves.OrbitMask;
            if(_active.Kind==DeadAirThreat.DropCells && _active.Club.Highway && _active.Token>_lastDropCue &&
                previous<DeadAirHighway.TransferEnd(_active.Club) && _active.Age>=DeadAirHighway.TransferEnd(_active.Club))
            {
                _lastDropCue=_active.Token;Sound(_active,true);
            }
            if (_director.CanDamagePlayer && DeadAirClubScore.Touches(_active,previous,
                _director.ControlledPlayer.transform.position-_arena.Center,mask,out int zone))
            {
                var source=_active.Kind==DeadAirThreat.AmpGate?(zone==0?_active.Club.PodA:_active.Club.PodB):_active.Origin;
                var dmg=_active.Kind==DeadAirThreat.DropCells?18:_active.Kind==DeadAirThreat.AmpGate?15:14;
                bool second=_active.Kind==DeadAirThreat.DropCells && _active.Club.Highway && zone==1;
                if(_active.Token>(second?_paidSecond:_paid) &&
                    _director.DamagePlayer(_encounter.StageMoves.AmpBoon(dmg),source))
                {
                    _active.HitMask|=(byte)(second?2:1);
                    if(second)_paidSecond=_active.Token;else _paid=_active.Token;
                }
            }
            if(_active.Age>DeadAirClubScore.Tail(_active))_active=default;
        }
        private protected override DeadAirThreatFrame CaptureState()=>_active;
        private protected override void RestoreState(in DeadAirThreatFrame snapshot)
        {
            _launch=_warning=default;
            _active=_armed && snapshot.Generation==_generation?snapshot:default;
        }
        internal override void Present(TemporalTimeline timeline,TemporalMode mode,bool showTraces)
        {
            if(!_armed || !_encounter.AttackDamageAllowed || !PhraseBusy){_look?.Clear();_compass?.Clear();return;}
            var warning=_active.Kind==DeadAirThreat.None;
            var f=warning?Forecast:_active;
            if(!warning)
            {
                var frac=timeline.Direction==TemporalDirection.Reverse?-timeline.PreviewFraction:timeline.ForwardFraction;
                f.Age=Mathf.Max(0f,f.Age+(float)TemporalTimeline.TickDuration*frac);
            }
            var p=_director.ControlledPlayer;var eye=p.AimRay;
            var progress=warning?Mathf.Clamp01((float)((_phaseTime-_warnedAt)/(_release-_warnedAt))):1f;
            var mask=_encounter.StageMoves.OrbitMask;
            _look.Show(f,warning,progress,_arena.Center,_arena.Radius,eye.origin,p.transform.position,_arena.TargetPoint,mask,_director.ReducedMotion);
            _compass.Show(p,_arena.TargetPoint,_arena.Center,f,mask,warning);
        }
        private void OnDestroy(){_look?.Dispose();_compass?.Dispose();}
    }
}
