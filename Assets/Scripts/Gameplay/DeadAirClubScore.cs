using System;
using UnityEngine;

namespace Overtime
{
    // Fixed surface chart in metres. Snap it once at the first visible frame; both the
    // painter and the solver use this chart until the phrase ends, including after rewind.
    internal struct DeadAirClubMap
    {
        internal Vector3 Pole, Zero, Across, PodA, PodB;
        internal float Radius, Latitude, BossX, EndX, GateShift, GateHand, MarkY;
        internal bool SafePocket, Highway;
        internal float Beat, HighwayShift, HighwayLead;
        internal byte Speakers, GroundSpeaker;
        internal float Parallel => Radius * Mathf.Cos(Latitude);
        // Pole itself is a singular line; trim just before it, never fold ink and
        // contact back around where a parallel's unique coordinates disappear.
        internal float BandLimit => Radius*(Mathf.PI*.5f-Mathf.Abs(Latitude))-.64f;
        internal const float StartX = -11f;
        internal Vector3 Unit(float x,float y)
        {
            if(Highway)return DeadAirHighway.Unit(this,x,y);
            var heading=x/Parallel;
            var lat=Latitude+Mathf.Clamp(y,-BandLimit,BandLimit)/Radius;
            return (Zero*Mathf.Cos(heading)+Across*Mathf.Sin(heading))*Mathf.Cos(lat)+Pole*Mathf.Sin(lat);
        }
        internal Vector2 Metres(Vector3 v)
        {
            if(Highway)return DeadAirHighway.Metres(this,v);
            var heading=Mathf.Atan2(Vector3.Dot(v,Across),Vector3.Dot(v,Zero));
            // Center the branch cut opposite our bounded arc. Handles antipodes and
            // floor->ceiling transitions without assuming the world's y axis.
            var mid=.5f*(StartX+EndX)/Parallel;
            var angle=mid+Mathf.DeltaAngle(mid*Mathf.Rad2Deg,heading*Mathf.Rad2Deg)*Mathf.Deg2Rad;
            return new Vector2(angle*Parallel,(Mathf.Asin(Mathf.Clamp(Vector3.Dot(v,Pole),-1f,1f))-Latitude)*Radius);
        }
        internal float Lane(int index) => Highway ? (index==0?-1f:1f)*GateHand*(DeadAirHighway.SafeHalf+2.4f) : SafePocket ? ((index==0?-1f:1f)*GateHand*DeadAirClubScore.GateSpacing*.5f) : (index == GroundSpeaker ? 0f : GateShift*2f);
        internal Vector2 Cell(int index) => index==3 ? new Vector2(0f,MarkY) : new Vector2(Mathf.Clamp(BossX-5.2f,22.6f,23.5f),(index-1)*22.6f);
    }

    internal static class DeadAirClubScore
    {
        internal const float NeedleHalf=10.0f, GateHalf=9.30f, CellX=10.65f, CellY=10.15f;
        internal const float GateSpacing=21.90f, NeedleCrestHalf=1.55f;
        internal const float Reaction=.46f, ReverseVelocity=.30f, SafeBuffer=.54f;
        internal const double WarningBeats=5d;
        // Stable per run/phase/phrase, not UnityEngine.Random (which changes under rollback).
        private static uint Pattern(int seed,DeadAirPhase phase,long token)
        {
            unchecked
            {
                uint n=(uint)seed^(uint)phase*277803737u^(uint)token*374761393u;
                n^=n>>16;n*=0x7feb352du;n^=n>>15;n*=0x846ca68bu;n^=n>>16;
                return n;
            }
        }
        internal static bool StartsInSafePocket(int seed,DeadAirPhase phase,long token)=>Pattern(seed,phase,token)%100u<30u;
        internal static int PocketSide(int seed,DeadAirPhase phase,long token)=>(Pattern(seed,phase,token)&2048u)==0u?1:-1;
        internal static float EscapeMetres(DeadAirThreat kind) => (kind==DeadAirThreat.NeedleSweep?NeedleHalf:
            kind==DeadAirThreat.AmpGate?GateHalf:CellY)+SafeBuffer;
        internal static double RequiredWarning(DeadAirThreat kind,float walkingSpeed) =>
            Reaction+ReverseVelocity+EscapeMetres(kind)/Mathf.Max(.01f,walkingSpeed*.72f);
        internal const float Downbeat=.04f, GateHold=.61f, CellHold=.48f;
        internal static bool TryRead(DeadAirPhase phase,double time,out DeadAirAttackCue cue)
        {
            cue=default;
            var beat=DeadAirBeatGrid.SecondsPerBeat(phase);
            const double first=3.0, phrase=8.0;
            if (!double.IsFinite(time) || time/beat+1e-9d<first) return false;
            var bar=(long)Math.Floor((time/beat-first+1e-9d)/phrase);
            var kind=phase switch
            {
                DeadAirPhase.Carrier => DeadAirThreat.NeedleSweep,
                DeadAirPhase.Blackout => bar%2==0?DeadAirThreat.AmpGate:DeadAirThreat.NeedleSweep,
                _ => bar%3==0?DeadAirThreat.DropCells:bar%3==1?DeadAirThreat.AmpGate:DeadAirThreat.NeedleSweep
            };
            var start=(first+bar*phrase)*beat;
            cue=new DeadAirAttackCue(bar,kind,start,start+WarningBeats*beat);
            return true;
        }

        internal static bool TryHighway(DeadAirPhase phase,double time,out DeadAirAttackCue cue)
        {
            cue=default;
            var beat=DeadAirBeatGrid.SecondsPerBeat(phase);
            double interval=DeadAirHighway.Period(phase);
            const double intro=3d;
            if(!double.IsFinite(time) || time/beat+1e-9< intro)return false;
            var bar=(long)Math.Floor((time/beat-intro+1e-9)/interval);
            var kind=phase==DeadAirPhase.Carrier?DeadAirThreat.NeedleSweep:phase==DeadAirPhase.Blackout
                ? bar%3==2?DeadAirThreat.NeedleSweep:DeadAirThreat.AmpGate
                : bar%3==2?DeadAirThreat.AmpGate:DeadAirThreat.DropCells;
            double warns=(intro+bar*interval)*beat;
            cue=new DeadAirAttackCue(bar,kind,warns,warns+DeadAirHighway.Lead(phase)*beat);
            return true;
        }

        internal static DeadAirClubMap Make(DeadAirThreat kind,Vector3 player,Vector3 boss,Vector3 eyeUp,
            Vector3 eyeRight,float radius,long token, byte mask,Vector3 podA,Vector3 podB,int pocketSide=0)
        {
            var p=player.normalized; var b=boss.normalized;
            // Keep the support on the equator of this local chart so any announced
            // width on a floor, wall or ceiling has a real transverse escape.
            var n=Vector3.Cross(p,b);
            if (n.sqrMagnitude<.0004f) n=Vector3.Cross(p,eyeRight);
            if (n.sqrMagnitude<.0004f) n=Vector3.Cross(p,Mathf.Abs(p.y)<.8f?Vector3.up:Vector3.right);
            n.Normalize();
            var z=Vector3.ProjectOnPlane(p,n).normalized;
            var t=Vector3.Cross(n,z).normalized;
            if(Vector3.Dot(b,t)<-.0001f || Mathf.Abs(Vector3.Dot(b,t))<=.0001f && Vector3.Dot(eyeRight,t)<0f) t=-t;
            var m=new DeadAirClubMap {Pole=n,Zero=z,Across=t,Radius=Mathf.Max(5f,radius),
                Latitude=Mathf.Asin(Mathf.Clamp(Vector3.Dot(n,p),-1f,1f)),Speakers=mask,PodA=podA,PodB=podB};
            m.BossX=Mathf.Acos(Mathf.Clamp(Vector3.Dot(Vector3.ProjectOnPlane(b,n).normalized,z),-1f,1f))*m.Parallel;
            m.EndX=Mathf.Max(17f,m.BossX+7f);
            // One live pod ALWAYS owns the lane under the player. The dark seam
            // between parallel gates is intentionally offset from that snapshot.
            m.GateHand=Vector3.Dot(podB-podA,m.Unit(m.BossX,1f)-m.Unit(m.BossX,-1f))<0f?-1f:1f;
            m.GroundSpeaker=(byte)((mask&1)==0?1:(mask&2)==0?0:((token/2)&1L));
            m.GateShift=(m.GroundSpeaker==0?1f:-1f)*m.GateHand*GateSpacing*.5f;
            m.SafePocket=pocketSide!=0;
            if(m.SafePocket){m.GateShift=0f;m.MarkY=Mathf.Sign(pocketSide)*11.25f;}
            return m;
        }

        internal static float NeedleDuration(in DeadAirClubMap m)=>Mathf.Clamp((m.EndX-DeadAirClubMap.StartX)/30f,.75f,1.45f);
        internal static float NeedleX(in DeadAirClubMap m,float age)=>Mathf.Lerp(m.EndX,DeadAirClubMap.StartX,
            Mathf.Clamp01((age-Downbeat)/NeedleDuration(m)));
        internal static float End(in DeadAirThreatFrame f) => f.Club.Highway ? DeadAirHighway.Duration(f) : f.Kind==DeadAirThreat.NeedleSweep
            ? Downbeat+NeedleDuration(f.Club) : Downbeat+(f.Kind==DeadAirThreat.AmpGate?GateHold:CellHold);
        internal static float Tail(in DeadAirThreatFrame f)=>End(f)+.24f;
        internal static int Footprint(in DeadAirThreatFrame f,Vector2 c,byte survivors)
        {
            var m=f.Club;
            if(m.Highway)return DeadAirHighway.Forecast(f,c,survivors);
            if(Mathf.Abs(c.y)>m.BandLimit)return -1;
            if(f.Kind==DeadAirThreat.DropCells)
            {
                for(int i=0;i<4;i++)
                {
                    var d=c-m.Cell(i);
                    if(Mathf.Abs(d.x)<=CellX && Mathf.Abs(d.y)<=CellY)return i;
                }
                return -1;
            }
            if(c.x<DeadAirClubMap.StartX || c.x>m.EndX)return -1;
            if(f.Kind==DeadAirThreat.NeedleSweep)return Mathf.Abs(c.y-m.MarkY)<=NeedleHalf?0:-1;
            if(f.Kind!=DeadAirThreat.AmpGate)return -1;
            for(int i=0;i<2;i++)if((m.Speakers & survivors & (1<<i))!=0 && Mathf.Abs(c.y-m.Lane(i))<=GateHalf)return i;
            return -1;
        }
        internal static Vector2 FindExit(in DeadAirThreatFrame f,Vector2 support,byte survivors,int lateral=0)
        {
            if(f.Club.Highway)return DeadAirHighway.Escape(f,support,survivors);
            var zone=Footprint(f,support,survivors);
            if(zone<0)return support;
            var half=f.Kind==DeadAirThreat.NeedleSweep?NeedleHalf:f.Kind==DeadAirThreat.AmpGate?GateHalf:CellY;
            var c=f.Kind==DeadAirThreat.AmpGate?f.Club.Lane(zone):f.Kind==DeadAirThreat.DropCells?f.Club.Cell(zone).y:f.Club.MarkY;
            var sign=lateral!=0?Mathf.Sign(lateral):Mathf.Abs(support.y-c)<.035f
                ? (f.Kind==DeadAirThreat.AmpGate?Mathf.Sign(f.Club.GateShift-f.Club.Lane(zone)):1f) : Mathf.Sign(support.y-c);
            var exit=c+sign*(half+SafeBuffer);
            if(Mathf.Abs(exit)>f.Club.BandLimit)
                exit=c-sign*(half+SafeBuffer); // never aim past a folded longitude
            return new Vector2(support.x,exit);
        }

        internal static bool Touches(in DeadAirThreatFrame f,float before,Vector3 bodyFromCenter,byte survivors,out int zone)
        {
            zone=-1; var r=bodyFromCenter.magnitude;
            float clearance=f.Kind==DeadAirThreat.EqualizerJump ? DeadAirEqualizer.Height : .85f;
            if(r<.01f || r<f.Club.Radius-clearance || f.Age<Downbeat || before>End(f)) return false;
            var c=f.Club.Metres(bodyFromCenter/r);
            if(f.Club.Highway)return DeadAirHighway.Touch(f,c,before,survivors,out zone);
            zone=Footprint(f,c,survivors);
            if(zone<0)return false;
            if(f.Kind!=DeadAirThreat.NeedleSweep)return true;
            return c.x>=NeedleX(f.Club,f.Age)-NeedleCrestHalf && c.x<=NeedleX(f.Club,before)+NeedleCrestHalf;
        }
    }
}

