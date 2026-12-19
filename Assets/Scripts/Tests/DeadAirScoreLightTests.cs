
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirScoreLightTests
    {
        private static float CompositeEnergy(Color x)=>Mathf.Max(x.r,x.g,x.b)*x.a;

        [Test]
        public void LargeForecastAndActiveFieldNeverReachBloomButThinBrightRidgeDoes()
        {
            foreach(var tint in new[]{new Color(2.5f,.89f,.13f),new Color(1.36f,.29f,2.71f),new Color(2.65f,.16f,1.18f)})
            foreach(bool reduced in new[]{false,true})
            for(int i=0;i<100;i++)
            {
                float beat=i*.01f;
                var pulse=DeadAirScoreLight.Pulse(beat,.29f,reduced);
                Assert.That(CompositeEnergy(DeadAirScoreLight.Field(tint,true,false,false,1f)),Is.LessThan(.08f));
                Assert.That(CompositeEnergy(DeadAirScoreLight.Field(tint,false,true,false,1f)),Is.LessThan(.16f));
                Assert.That(CompositeEnergy(DeadAirScoreLight.Field(tint,false,false,true,1f)),Is.LessThan(.035f));
                Assert.That(CompositeEnergy(DeadAirScoreLight.Glint(tint,.9f,pulse)),Is.GreaterThan(3.60f));
            }
        }

        [Test]
        public void BeatGrooveHasContinuousWaveAndReducedQuietsItsModulationWithoutHidingIt()
        {
            for(int i=0;i<320;i++)
            {
                float a=i*.0125f;
                var n=DeadAirScoreLight.Pulse(a,0f,false);
                var r=DeadAirScoreLight.Pulse(a,0f,true);
                Assert.That(Mathf.Abs(n-DeadAirScoreLight.Pulse(a+.001f,0f,false)),Is.LessThan(.001f));
                Assert.That(Mathf.Abs(r-DeadAirScoreLight.Pulse(a+.001f,0f,true)),Is.LessThan(.0003f));
                Assert.That(n,Is.InRange(.739f,.961f));Assert.That(r,Is.InRange(.869f,.926f));
            }
            Assert.That(DeadAirScoreLight.PoleFalloff(0f,18.128f),Is.EqualTo(1f));
            Assert.That(DeadAirScoreLight.PoleFalloff(Mathf.PI*.5f*18.128f,18.128f),Is.EqualTo(0f));
        }
    }
}
