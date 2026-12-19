using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirHighwayTests
    {
        private static DeadAirThreatFrame Frame(DeadAirThreat k,DeadAirPhase phase,Vector3 support,bool safe,int sign,byte pods=3)
            => new()
            {
                Kind=k,Club=DeadAirHighway.Make(support,new Vector3(.24f,.46f,.86f),Vector3.right,
                    18.122f,phase,safe,sign,pods,new Vector3(-2,4,8),new Vector3(7,6,9))
            };

        [Test]
        public void WholeSphereHasSequentialHazardWhereNoSingleInstantCoversTheDome()
        {
            foreach(var kind in new[]{DeadAirThreat.NeedleSweep,DeadAirThreat.AmpGate,DeadAirThreat.DropCells})
            {
                var phase=kind==DeadAirThreat.NeedleSweep?DeadAirPhase.Carrier:kind==DeadAirThreat.AmpGate?DeadAirPhase.Blackout:DeadAirPhase.Reprise;
                var f=Frame(kind,phase,Vector3.down,false,1);
                var m=f.Club;var bound=DeadAirHighway.LongEdge(m);
                float covered=0f,total=0f,max=0f;
                var times=new float[97];
                const int rows=40, cols=84;
                var end=DeadAirClubScore.End(f);
                for(int j=0;j<rows;j++)
                {
                    float t=(j+.5f)*Mathf.PI/rows-Mathf.PI*.5f;
                    var weight=Mathf.Cos(t);
                    for(int i=0;i<cols;i++)
                    {
                        var spot=new Vector2((i+.5f)*2f*bound/cols-bound,t*m.Radius);
                        bool hit=false;
                        for(int k=0;k<times.Length;k++)
                        {
                            f.Age=end*k/(times.Length-1f);
                            if(DeadAirHighway.Touch(f,spot,f.Age-.012f,3,out _)){times[k]+=weight;hit=true;}
                        }
                        if(hit)covered+=weight;
                        total+=weight;
                    }
                }
                foreach(var n in times)max=Mathf.Max(max,n);
                System.Console.WriteLine($"{kind}: whole-sphere cumulative {covered/total:P1}, max single sampled instant {max/total:P1}");
                Assert.That(covered/total,Is.InRange(.79f,1.001f));
                Assert.That(max/total,Is.LessThan(.33f));
            }
        }

        [Test]
        public void SeededStayAndShortestReachableEscapeOnAllThreeSupportTypes()
        {
            var random=new System.Random(33201);
            foreach(var phase in new[]{DeadAirPhase.Carrier,DeadAirPhase.Blackout,DeadAirPhase.Reprise})
            for(int i=0;i<100;i++)
            {
                var baseDirection=i==0?Vector3.down:i==1?Vector3.right:i==2?Vector3.up:
                    new Vector3((float)random.NextDouble()*2f-1f,(float)random.NextDouble()*2f-1f,(float)random.NextDouble()*2f-1f).normalized;
                bool pocket=DeadAirClubScore.StartsInSafePocket(i,phase,i%3);
                var kind=phase==DeadAirPhase.Carrier?DeadAirThreat.NeedleSweep:phase==DeadAirPhase.Blackout?DeadAirThreat.AmpGate:DeadAirThreat.DropCells;
                int side=DeadAirClubScore.PocketSide(i,phase,i%3);
                var f=Frame(kind,phase,baseDirection,pocket,side);
                var at=f.Club.Metres(baseDirection);
                Assert.That(DeadAirHighway.Forecast(f,at,3)<0,Is.EqualTo(pocket));
                var exit=DeadAirHighway.Escape(f,at,3);
                Assert.That(DeadAirHighway.Forecast(f,exit,3),Is.EqualTo(-1));
                var reaction=DeadAirHighway.Need(at,exit,9);
                Assert.That(reaction,Is.LessThan(DeadAirHighway.Lead(phase)*f.Club.Beat-.72f));
                var pos=f.Club.Unit(exit.x,exit.y);
                Assert.That(Vector3.Dot(pos,baseDirection),Is.GreaterThan(.91f),"A long run is not required.");
                if(i==2 && !pocket)
                    Assert.That(Vector2.Distance(exit,at),Is.GreaterThan(4f),"Don't retarget once moving.");
                if(pocket && kind==DeadAirThreat.DropCells)
                {
                    f.Age=DeadAirHighway.TransferEnd(f.Club)+.2f;
                    Assert.That(DeadAirHighway.Forecast(f,at,3),Is.EqualTo(-1),"Some seeds really can stay through both");
                }
            }
        }

        [Test]
        public void AmplifiersCancelOnlyOneHemisphereAndLastActMovesTheOpenTrackOnBeat()
        {
            var f=Frame(DeadAirThreat.AmpGate,DeadAirPhase.Blackout,Vector3.right,false,-1);
            var left=new Vector2(0,-f.Club.GateHand*9f);
            var right=new Vector2(0,f.Club.GateHand*9f);
            Assert.That(DeadAirHighway.Forecast(f,left,3),Is.EqualTo(0));
            Assert.That(DeadAirHighway.Forecast(f,right,3),Is.EqualTo(1));
            Assert.That(DeadAirHighway.Forecast(f,left,2),Is.EqualTo(-1));
            Assert.That(DeadAirHighway.Forecast(f,right,2),Is.EqualTo(1));
            var sole=Frame(DeadAirThreat.AmpGate,DeadAirPhase.Blackout,Vector3.right,false,-1,1);
            Assert.That(DeadAirHighway.Forecast(sole,sole.Club.Metres(Vector3.right),1),Is.EqualTo(0));
            var c=Frame(DeadAirThreat.DropCells,DeadAirPhase.Reprise,Vector3.up,false,-1);
            var m=c.Club;
            var old=new Vector2(0f,0f);
            Assert.That(DeadAirHighway.Forecast(c,old,3),Is.EqualTo(-1));
            c.Age=DeadAirHighway.TransferStart(m)+.11f;
            Assert.That(DeadAirHighway.InTransfer(c),Is.True);
            var next=DeadAirHighway.Escape(c,old,3);
            Assert.That(DeadAirHighway.Need(old,next,9f),Is.LessThan(DeadAirHighway.TransferEnd(m)-DeadAirHighway.TransferStart(m)));
            Assert.That(DeadAirHighway.Touch(c,old,c.Age-.012f,3,out _),Is.False);
            c.Age=DeadAirHighway.TransferEnd(m)+.2f;
            Assert.That(DeadAirHighway.Forecast(c,next,3),Is.EqualTo(-1));
            Assert.That(DeadAirHighway.Forecast(c,old,3),Is.EqualTo(0));
            Assert.That((DeadAirHighway.TransferEnd(m)-DeadAirHighway.TransferStart(m))/m.Beat,
                Is.EqualTo(5f).Within(.00002f));
            Assert.That(DeadAirHighway.Period(DeadAirPhase.Reprise)*m.Beat,
                Is.GreaterThan(DeadAirHighway.Lead(DeadAirPhase.Reprise)*m.Beat+DeadAirClubScore.Tail(c)));
        }
    }
}

