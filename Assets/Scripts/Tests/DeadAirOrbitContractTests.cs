#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;
namespace Overtime.Tests
{
    public sealed class DeadAirOrbitContractTests
    {
        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void FlightTracksTheShellThroughEveryPhraseWithoutChordsThroughTheCentre(int phaseNumber)
        {
            var phase = (DeadAirPhase)phaseNumber;
            foreach(var quiet in new[]{ false, true })
            {
                var old=DeadAirFlight.Sample(phase,0d,quiet);
                float best=0f;
                for(int i=1;i<=3600;++i)
                {
                    var p=DeadAirFlight.Sample(phase,i/60d,quiet);
                    Assert.That(DeadAirIngress.Radius-p.magnitude,Is.InRange(8.25f,8.54f));
                    Assert.That((p-old).magnitude,Is.LessThan(.14f), "Frame-to-frame flight must be trackable.");
                    best=Mathf.Max(best,(p-DeadAirFlight.Sample(phase,0d,quiet)).magnitude);
                    old=p;
                }
                Assert.That(best,Is.GreaterThan(7f));
            }
        }

        [TestCase(0f, 0f, 1f)]
        [TestCase(0f, 1f, 0f)]
        [TestCase(1f, .13f, -.71f)]
        public void PodFormationIsWiderAndSlowerWithoutEnteringTheDJOrTheHull(float x,float y,float z)
        {
            var c = new Vector3(3,4,5);
            var radial = new Vector3(x,y,z).normalized;
            var boss = c + radial * 12f;
            var origin = boss - radial * DeadAirAmpWave.OrbitInboard;
            var start = DeadAirAmpWave.Orbit(c,boss,Vector3.up,Vector3.right,0d,0);
            var old = start;
            float peak = 0f;
            const double dt = 1d/64d;
            for (int i=1; i<=3328; ++i)
            {
                var a = DeadAirAmpWave.Orbit(c,boss,Vector3.up,Vector3.right,i*dt,0);
                var b = DeadAirAmpWave.Orbit(c,boss,Vector3.up,Vector3.right,i*dt,1);
                Assert.That(Vector3.Distance((a+b)*.5f,origin),Is.LessThan(.00002f));
                Assert.That(Vector3.Distance(a,b),Is.InRange(13.09f,14.11f));
                Assert.That(Vector3.Distance(a,boss),Is.GreaterThan(7.79f));
                Assert.That((a-c).magnitude + DeadAirAmpWave.BodyHitRadius,Is.LessThan(12f));
                peak = Mathf.Max(peak,Vector3.Distance(a,old)/(float)dt);
                old = a;
            }
            Assert.That(Vector3.Distance(start,old),Is.LessThan(.00002f));
            // Production baseline peak relative to the DJ was 2π×2.27 / 12 ≈1.189 m/beat.
            Assert.That(peak,Is.InRange(.84f,.86f));
            Assert.That(DeadAirAmpWave.RayDistance(new Ray(boss,(start-boss).normalized),start,
                DeadAirAmpWave.BodyHitRadius,out var t),Is.True);
            Assert.That(t,Is.EqualTo(Vector3.Distance(boss,start)-1.28f).Within(.0002f));
        }

        [Test] public void WavesHaveARealWarningAndFiniteTravelPastTheOriginalTarget()
        {
            var w=new DeadAirAmpWave { Id=1, Start=new Vector3(2,3,7), End=new Vector3(2,3,18) };
            Assert.That(w.Position(DeadAirAmpWave.Tell-.001f),Is.EqualTo(w.Start));
            Assert.That(w.Position(DeadAirAmpWave.Tell+.5f).z,Is.EqualTo(12.5f).Within(.0001f));
            Assert.That(w.Position(w.EndAge).z,Is.GreaterThan(w.End.z));
        }
    }
}
#endif
