using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirNightclubTests
    {
        [Test] public void ShowOrderMatchesTheThreeSelectedNightclubReferences()
        {
            var blue=DeadAirNightclub.Sample(DeadAirPhase.Carrier,8,false,0,default);
            var amber=DeadAirNightclub.Sample(DeadAirPhase.Blackout,8,false,0,default);
            var velvet=DeadAirNightclub.Sample(DeadAirPhase.Reprise,8,false,0,default);
            Assert.That(blue.Themes,Is.EqualTo(Vector3.right));
            Assert.That(amber.Themes,Is.EqualTo(Vector3.up));
            Assert.That(velvet.Themes,Is.EqualTo(Vector3.forward));
            Assert.That(blue.Key.b,Is.GreaterThan(blue.Key.r*3));
            Assert.That(amber.Key.r,Is.GreaterThan(amber.Key.b*3));
            Assert.That(velvet.Key.r,Is.GreaterThan(velvet.Key.g*3));
            Assert.That(amber.Practical(4),Is.GreaterThan(amber.Practical(2)*4));
            Assert.That(blue.Beam(2),Is.GreaterThan(blue.Beam(3)*4));
            Assert.That(velvet.Beam(3),Is.GreaterThan(velvet.Beam(2)*4));
        }

        [TestCase(1,2)]
        [TestCase(2,3)]
        public void TransitionEndsOnTheIncomingPaletteWithoutALightJump(int ai,int bi)
        {
            var a=(DeadAirPhase)ai;var b=(DeadAirPhase)bi;
            var start=DeadAirNightclub.Sample(a,17,false,0,b);
            var half=DeadAirNightclub.Sample(a,17,false,.5f,b);
            var end=DeadAirNightclub.Sample(a,17,false,1,b);
            var next=DeadAirNightclub.Sample(b,0,false,0,default);
            Assert.That(Vector3.Distance(half.Themes,Vector3.Lerp(start.Themes,next.Themes,.5f)),Is.LessThan(.0001f));
            Assert.That(end.Themes,Is.EqualTo(next.Themes));
            Assert.That(end.Breath,Is.EqualTo(next.Breath));
            Assert.That(end.Release,Is.EqualTo(next.Release));
            Assert.That(end.Beam(2),Is.EqualTo(next.Beam(2)));
        }

        [Test] public void NoRegularStrobeAndQuietModeKeepsLocalPracticalBrightness()
        {
            for(int i=1;i<=3;i++)
            {
                var p=(DeadAirPhase)i;
                var previous=DeadAirNightclub.Sample(p,0,false,0,default);
                var quiet=DeadAirNightclub.Sample(p,0,true,0,default);
                for(int s=1;s<2000;s++)
                {
                    var t=s/60d;
                    var motion=DeadAirNightclub.Sample(p,t,false,0,default);
                    var still=DeadAirNightclub.Sample(p,t,true,0,default);
                    Assert.That(still.Key,Is.EqualTo(quiet.Key));
                    Assert.That(still.Practical(4),Is.EqualTo(quiet.Practical(4)));
                    Assert.That(still.Breath+still.Release,Is.Zero);
                    Assert.That(Mathf.Abs(motion.Beam(2)-previous.Beam(2)),Is.LessThan(.001f));
                    if(t>9) Assert.That(motion.Release,Is.Zero);
                    previous=motion;
                }
            }
            Assert.That(DeadAirNightclub.DancerGain(0),Is.GreaterThan(DeadAirNightclub.DancerGain(10)*5f));
            Assert.That(DeadAirNightclub.PhosphorGain,Is.InRange(1.3f,1.8f));
        }
    }
}
