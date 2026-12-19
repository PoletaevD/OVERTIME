using UnityEngine;

namespace Overtime
{
    // One world-space highway for floor, wall and ceiling play. y is signed arc
    // length from the protected great circle; x is longitude around the whole globe.
    internal static class DeadAirHighway
    {
        internal const float Reaction = .52f, ReverseVelocity = .31f, Margin = .65f;
        internal const float SafeHalf = 3.15f, CrestHalf = 1.55f;
        internal const float NeedleBeats = 6f, GateOffsetBeats = 1f, GateTravelBeats = 6f;
        internal const float DropTravelBeats = 4f, DropTransferBeats = 5f;
        internal const int Cells = 24;
        internal static double Lead(DeadAirPhase phase) => phase==DeadAirPhase.Carrier?6d:5d;
        internal static double Period(DeadAirPhase phase) => phase==DeadAirPhase.Reprise?20d:16d;
        internal static float LongEdge(in DeadAirClubMap m)=>Mathf.PI*m.Radius;
        internal static float PoleEdge(in DeadAirClubMap m)=>Mathf.PI*.5f*m.Radius;
        internal static float Shift(in DeadAirClubMap m) => m.HighwayShift;
        internal static float TransferStart(in DeadAirClubMap m)=>DropTravelBeats*m.Beat;
        internal static float TransferEnd(in DeadAirClubMap m)=>(DropTravelBeats+DropTransferBeats)*m.Beat;
        internal static float Duration(in DeadAirThreatFrame f)=>f.Kind switch
        {
            DeadAirThreat.NeedleSweep=>NeedleBeats*f.Club.Beat,
            DeadAirThreat.EqualizerJump=>DeadAirEqualizer.Beats*f.Club.Beat,
            DeadAirThreat.AmpGate=>(GateOffsetBeats+GateTravelBeats)*f.Club.Beat,
            _=>(DropTravelBeats*2f+DropTransferBeats)*f.Club.Beat
        };
        internal static bool InTransfer(in DeadAirThreatFrame f)=>f.Kind==DeadAirThreat.DropCells &&
            f.Age>=TransferStart(f.Club) && f.Age<TransferEnd(f.Club);
        internal static bool Second(in DeadAirThreatFrame f)=>f.Kind==DeadAirThreat.DropCells && f.Age>=TransferEnd(f.Club);

        internal static DeadAirClubMap Make(Vector3 support,Vector3 boss,Vector3 viewRight,float radius,
            DeadAirPhase phase,bool safe,int sign,byte pods,Vector3 a,Vector3 b)
        {
            var p=support.normalized;
            var tangent=Vector3.ProjectOnPlane(boss.normalized,p);
            if(tangent.sqrMagnitude<.0005f)tangent=Vector3.ProjectOnPlane(viewRight,p);
            if(tangent.sqrMagnitude<.0005f)tangent=Vector3.Cross(p,Mathf.Abs(p.y)<.8f?Vector3.up:Vector3.right);
            tangent.Normalize();
            // The first visible track passes across what the real player is looking at.
            // Targeted seeds start inside a pressure lane; safe seeds start on the cyan track.
            var across=Vector3.Cross(p,tangent).normalized;
            var offset=safe?0f:sign*(phase==DeadAirPhase.Carrier?7.8f:9.25f);
            var tilt=offset/radius;
            var normal=across*Mathf.Cos(tilt)+p*Mathf.Sin(tilt);
            var zero=Vector3.ProjectOnPlane(p,normal).normalized;
            var side=Vector3.Cross(normal,zero).normalized;
            if(Vector3.Dot(tangent,side)<0f)side=-side;
            var m=new DeadAirClubMap
            {
                Highway=true,Pole=normal,Zero=zero,Across=side,PodA=a,PodB=b,Radius=radius,Latitude=0f,
                Beat=(float)DeadAirBeatGrid.SecondsPerBeat(phase),SafePocket=safe,GateHand=sign,
                Speakers=pods,HighwayLead=(float)Lead(phase),HighwayShift=sign*(safe?2.45f:7.45f)
            };
            m.GateHand=pods==1?-sign:pods==2?sign:Mathf.Sign(Vector3.Dot(b-a,normal));
            var ba=m.Metres(boss.normalized);
            m.BossX=ba.x;
            m.EndX=LongEdge(m);
            return m;
        }

        internal static Vector3 Unit(in DeadAirClubMap m,float x,float y)
        {
            var longi=x/m.Radius;
            var lat=Mathf.Clamp(y/m.Radius,-Mathf.PI*.5f,Mathf.PI*.5f);
            return (m.Zero*Mathf.Cos(longi)+m.Across*Mathf.Sin(longi))*Mathf.Cos(lat)+m.Pole*Mathf.Sin(lat);
        }

        internal static Vector2 Metres(in DeadAirClubMap m,Vector3 direction)
        {
            var theta=Mathf.Atan2(Vector3.Dot(direction,m.Across),Vector3.Dot(direction,m.Zero));
            var lat=Mathf.Asin(Mathf.Clamp(Vector3.Dot(direction,m.Pole),-1f,1f));
            return new Vector2(theta,lat)*m.Radius;
        }

        internal static float Center(in DeadAirThreatFrame f,bool next=false) =>
            f.Kind==DeadAirThreat.DropCells && (next || Second(f))?Shift(f.Club):0f;

        internal static int Breath(in DeadAirClubMap m,Vector2 p)
        {
            var edge=LongEdge(m);var step=edge*2f/Cells;
            int k=Mathf.Clamp(Mathf.FloorToInt((p.x+edge)/step),0,Cells-1);
            // Sections are spread around the full dome; three narrow neighbours in a
            // row cannot conceal the same escape from the normal gameplay camera.
            return (k+(p.y<0f?2:0))&3;
        }

        internal static int Forecast(in DeadAirThreatFrame f,Vector2 at,byte alive)
        {
            if(Mathf.Abs(at.y-Center(f))<=SafeHalf)return -1;
            if(f.Kind==DeadAirThreat.AmpGate)
            {
                var lane=at.y*f.Club.GateHand<0f?0:1;
                return (f.Club.Speakers&alive&(1<<lane))!=0?lane:-1;
            }
            return 0;
        }

        internal static Vector2 Escape(in DeadAirThreatFrame f,Vector2 at,byte alive)
        {
            if(InTransfer(f))
            {
                // In doubt hold the next open lane, not the old one.
                var next=Shift(f.Club);
                return Mathf.Abs(at.y-next)<=SafeHalf-Margin?at:new Vector2(at.x,next);
            }
            if(Forecast(f,at,alive)<0)return at;
            var c=Center(f);
            return new Vector2(at.x,c+Mathf.Sign(at.y-c)*(SafeHalf-Margin));
        }

        internal static double Need(Vector2 start,Vector2 end,float baseSpeed) =>
            Reaction+ReverseVelocity+Vector2.Distance(start,end)/Mathf.Max(.1f,baseSpeed*.72f);

        internal static float Front(in DeadAirClubMap m,float age,int lane,int totalBeats)
        {
            if(lane==1)age-=GateOffsetBeats*m.Beat;
            var k=Mathf.Clamp01(age/(totalBeats*m.Beat));
            return Mathf.Lerp(LongEdge(m),-LongEdge(m),k);
        }

        private static bool Cross(float x,float edge,float newer,float older,float half)
            => In(x,newer,older,half) || In(x-edge*2f,newer,older,half) ||
               In(x+edge*2f,newer,older,half);

        private static bool In(float x,float next,float last,float h)=>x>=next-h && x<=last+h;

        internal static bool Touch(in DeadAirThreatFrame f,Vector2 c,float previous,byte live,out int zone)
        {
            zone=-1;
            if(f.Age<0f || previous>Duration(f))return false;
            if(InTransfer(f))return false;
            zone=Forecast(f,c,live);if(zone<0)return false;
            var m=f.Club;
            if(f.Kind==DeadAirThreat.DropCells)
            {
                int pulse=Second(f)?1:0;
                float age=f.Age-(pulse==0?0f:TransferEnd(m));
                float old=previous-(pulse==0?0f:TransferEnd(m));
                float active=(Breath(m,c)+0f)*m.Beat;
                zone=pulse;
                // Separate hatches light in puzzle order, one segment family per beat.
                return age>=active && old<=active+.36f;
            }
            bool gate=f.Kind==DeadAirThreat.AmpGate;
            float offset=gate&&zone==1?GateOffsetBeats*m.Beat:0f;

            int total=gate?(int)GateTravelBeats:f.Kind==DeadAirThreat.EqualizerJump?DeadAirEqualizer.Beats:(int)NeedleBeats;
            if(f.Age<offset || previous>offset+total*m.Beat)return false;
            var lane=gate?zone:0;
            var half=f.Kind==DeadAirThreat.EqualizerJump?DeadAirEqualizer.Half:CrestHalf;
            return Cross(c.x,LongEdge(m),Front(m,f.Age,lane,total),Front(m,previous,lane,total),half);
        }
    }
}

