using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirEqualizerTests
    {
        [Test]
        public void OneOfFourReprisePhrasesAndNeverEarlier()
        {
            for(int i=0;i<36;i++)
            {
                Assert.That(DeadAirEqualizer.Selected(DeadAirPhase.Carrier,i),Is.False);
                Assert.That(DeadAirEqualizer.Selected(DeadAirPhase.Blackout,i),Is.False);
                Assert.That(DeadAirEqualizer.Selected(DeadAirPhase.Reprise,i),Is.EqualTo(i%4==1));
            }
        }

        [Test]
        public void MovingBarsCannotResizeTheFixedHeadAndBothStayOrJumpStrategiesRemainReal()
        {
            foreach(var support in new[]{Vector3.down,Vector3.right,Vector3.up})
            {
                var m=DeadAirHighway.Make(support,new Vector3(.4f,.3f,.6f),Vector3.right,18.127f,
                    DeadAirPhase.Reprise,false,1,3,default,default);
                var p=m.Metres(support);
                var c=DeadAirEqualizer.At(m,p.x);
                var f=new DeadAirThreatFrame{Kind=DeadAirThreat.EqualizerJump,Club=m,Age=c};
                Assert.That(DeadAirClubScore.Touches(f,c-.012f,support*m.Radius,3,out _),Is.True);
                Assert.That(DeadAirClubScore.Touches(f,c-.012f,support*(m.Radius-.565f),3,out _),Is.True);
                Assert.That(DeadAirClubScore.Touches(f,c-.012f,support*(m.Radius-.585f),3,out _),Is.False);
                Assert.That(DeadAirClubScore.Touches(f,c-.012f,m.Unit(p.x,0f)*m.Radius,3,out _),Is.False);
                Assert.That(DeadAirEqualizer.Lean(c,p.y,true),Is.InRange(-.0201f,.0201f));
                Assert.That(DeadAirEqualizer.Peak(2f,p.y,false),Is.InRange(.14f,.81f));
            }
        }
    }
}
