using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirClubMapTests
    {
        [Test]
        public void ScoreIntroducesOneMotifAndRotatesPreviouslyTaughtMotifs()
        {
            var p1=new[]{DeadAirThreat.NeedleSweep,DeadAirThreat.NeedleSweep,DeadAirThreat.NeedleSweep};
            var p2=new[]{DeadAirThreat.AmpGate,DeadAirThreat.NeedleSweep,DeadAirThreat.AmpGate};
            var p3=new[]{DeadAirThreat.DropCells,DeadAirThreat.AmpGate,DeadAirThreat.NeedleSweep};
            foreach(var phase in new[]{DeadAirPhase.Carrier,DeadAirPhase.Blackout,DeadAirPhase.Reprise})
            {
                var table=phase==DeadAirPhase.Carrier?p1:phase==DeadAirPhase.Blackout?p2:p3;
                var dt=DeadAirBeatGrid.SecondsPerBeat(phase);
                Assert.That(DeadAirClubScore.TryRead(phase,2.99d*dt,out _),Is.False);
                for(int i=0;i<12;i++){
                    Assert.That(DeadAirClubScore.TryRead(phase,(3d+i*8d)*dt,out var word),Is.True);
                    Assert.That(word.Kind,Is.EqualTo(table[phase==DeadAirPhase.Blackout?i%2:i%3]));
                    Assert.That(word.Launch-word.Warning,Is.EqualTo(DeadAirClubScore.WarningBeats*dt).Within(.00001d));
                }
            }
        }
        [Test]
        public void StableSeedLeavesSomeAlreadySafeWithoutAllowingTheFootprintToFollow()
        {
            var calls=new[]{DeadAirThreat.NeedleSweep,DeadAirThreat.AmpGate,DeadAirThreat.DropCells};
            for(int i=0;i<calls.Length;i++)
            {
                var phase=(DeadAirPhase)(i+1);var kind=calls[i];
                int safe=0,danger=0;
                for(int seed=0;seed<200;seed++)for(int repeat=0;repeat<3;repeat++)
                {
                    var start=DeadAirClubScore.StartsInSafePocket(seed,phase,repeat);
                    Assert.That(DeadAirClubScore.StartsInSafePocket(seed,phase,repeat),Is.EqualTo(start));
                    var m=DeadAirClubScore.Make(kind,Vector3.up,Vector3.forward,Vector3.down,Vector3.right,18.12f,repeat,3,
                        new Vector3(-5,4,10),new Vector3(5,4,10),start?DeadAirClubScore.PocketSide(seed,phase,repeat):0);
                    var f=new DeadAirThreatFrame{Kind=kind,Club=m,Age=1.2f};
                    if(start)safe++;else danger++;
                    Assert.That(DeadAirClubScore.Footprint(f,Vector2.zero,3)<0,Is.EqualTo(start));
                    if(!start)for(int direction=-1;direction<=1;direction+=2)
                    {
                        var leave=DeadAirClubScore.FindExit(f,Vector2.zero,3,direction);
                        Assert.That(DeadAirClubScore.Footprint(f,leave,3),Is.EqualTo(-1));
                        Assert.That(leave.magnitude,Is.GreaterThan(9.75f).And.LessThan(10.8f));
                    }
                    if(kind==DeadAirThreat.AmpGate && !start)
                        Assert.That(DeadAirClubScore.Footprint(f, Vector2.zero,(byte)(3^(1<<m.GroundSpeaker))),Is.EqualTo(-1));
                }
                Assert.That(safe,Is.InRange(120,250));Assert.That(danger,Is.GreaterThan(350));
            }
        }

        [Test]
        public void WideFootprintsCoverTheLocalDanceFloorWithoutClosingItsOtherExit()
        {
            foreach(var kind in new[]{DeadAirThreat.NeedleSweep,DeadAirThreat.AmpGate,DeadAirThreat.DropCells})
            {
                var m=DeadAirClubScore.Make(kind,Vector3.down,Vector3.forward,Vector3.up,Vector3.right,
                    18.12f,2,3,new Vector3(-5,0,12),new Vector3(5,0,12));
                var f=new DeadAirThreatFrame{Kind=kind,Club=m};
                int hit=0,total=0;
                // Player-centred 32x28 m surface strip; integrate actual spherical cell
                // area rather than counting dolled-up ports or their global collisions.
                float danger=0f,area=0f;
                for(float x=-8.5f;x<23.5f;x+=.25f)for(float y=-14f;y<14f;y+=.25f)
                {
                    float square=Mathf.Cos(y/m.Radius)*.0625f;
                    area+=square;total++;
                    if(DeadAirClubScore.Footprint(f,new Vector2(x,y),3)<0)continue;
                    danger+=square;hit++;
                }
                Assert.That(danger/area,Is.InRange(.64f,.84f),kind+" actual local surface coverage");
                Assert.That(hit,Is.LessThan(total));
                Assert.That(DeadAirClubScore.RequiredWarning(kind,8.3f),Is.LessThan(3.0d));
                Assert.That(DeadAirClubScore.RequiredWarning(kind,5f),Is.GreaterThan(3.0d),"do not squeeze a slow player into an unfair window");
            }
        }

        [TestCase(DeadAirThreat.NeedleSweep)]
        [TestCase(DeadAirThreat.AmpGate)]
        [TestCase(DeadAirThreat.DropCells)]
        public void ChartAndFootprintStayAttachedAcrossPolesAndArbitrarySurfaceFrames(DeadAirThreat kind)
        {
            var random=new System.Random(73291);
            var starts=new[]{Vector3.down,Vector3.right,Vector3.up};
            for(int r=0;r<108;r++){
                var rot=Quaternion.Euler((float)random.NextDouble()*360,(float)random.NextDouble()*360,(float)random.NextDouble()*360);
                var p=rot*starts[r%3];
                var b=r%8==0?-p:r%9==0?p:rot*new Vector3(.76f,-.12f,.42f).normalized;
                var map=DeadAirClubScore.Make(kind,p,b,-p,rot*Vector3.right,18.12f,r,3,new Vector3(-8,2,1),new Vector3(8,3,1));
                var f=new DeadAirThreatFrame{Kind=kind,Club=map,Age=.16f};
                for(int j=0;j<8;j++)
                {
                    float x=Mathf.Lerp(DeadAirClubMap.StartX,map.EndX,j/7f); float y=(j%3-1)*3f;
                    var q=map.Unit(x,y); var decoded=map.Metres(q);
                    Assert.That(q.magnitude,Is.EqualTo(1f).Within(.0001f));
                    Assert.That(decoded.x,Is.EqualTo(x).Within(.002f));Assert.That(decoded.y,Is.EqualTo(y).Within(.002f));
                }
                Assert.That(DeadAirClubScore.Footprint(f,new Vector2(0,0),3),Is.GreaterThanOrEqualTo(0));
                if(kind==DeadAirThreat.NeedleSweep){
                    var early=map.Unit(0,0)*map.Radius;
                    Assert.That(DeadAirClubScore.Touches(f,0,early,3,out _),Is.False);
                    f.Age=DeadAirClubScore.End(f);
                    Assert.That(DeadAirClubScore.Touches(f,0,early,3,out _),Is.True);
                    Assert.That(DeadAirClubScore.Touches(f,0,map.Unit(0,(DeadAirClubScore.NeedleHalf+.16f))*map.Radius,3,out _),Is.False);
                }
                if(kind==DeadAirThreat.AmpGate){
                    for(int lane=0;lane<2;lane++)
                    {
                        var pos=map.Unit(1f,map.Lane(lane))*map.Radius;
                        Assert.That(DeadAirClubScore.Touches(f,.08f,pos,3,out var id),Is.True);Assert.That(id,Is.EqualTo(lane));
                        Assert.That(DeadAirClubScore.Touches(f,.08f,pos,(byte)(3^(1<<lane)),out _),Is.False);
                    }
                    Assert.That(DeadAirClubScore.Touches(f,.08f,map.Unit(0,map.GateShift)*map.Radius,3,out _),Is.False);
                }
                if(kind==DeadAirThreat.DropCells)for(int i=0;i<4;i++){
                    var c=map.Cell(i);var pos=map.Unit(c.x,c.y);
                    Assert.That(DeadAirClubScore.Touches(f,.08f,pos*map.Radius,3,out var id),Is.True);Assert.That(id,Is.EqualTo(i));
                    Assert.That(DeadAirClubScore.Touches(f,.08f,pos*(map.Radius-1.1f),3,out _),Is.False);
                    Assert.That(DeadAirClubScore.Touches(f,.08f,map.Unit(c.x+DeadAirClubScore.CellX+.12f,c.y)*map.Radius,3,out _),Is.False);
                }
            }
        }
    }
}
