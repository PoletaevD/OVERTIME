using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirCrowdRulesTests
    {
        [Test]
        public void AllSixteenPortsAreDispersedAndLeaveTheSouthernIngressEmpty()
        {
            var low=0; var mid=0; var high=0;
            for (var i=0; i<DeadAirCrowdRules.Count; i++)
            {
                var port=DeadAirCrowdRules.Port(i);
                Assert.That(port.magnitude, Is.EqualTo(1f).Within(.0001f));
                Assert.That(DeadAirCrowdRules.Distance(port, Vector3.down, 19f), Is.GreaterThan(16f));
                if (port.y < -.4f) low++; else if (port.y > .4f) high++; else mid++;
                for(var j=0; j<i; ++j)
                    Assert.That(DeadAirCrowdRules.Distance(port, DeadAirCrowdRules.Port(j), 19f), Is.GreaterThan(8f));
            }
            Assert.That((low,mid,high), Is.EqualTo((6,6,4)));
        }

        [Test]
        public void FixedCohortSlotsNeverReplaceKilledIdsAndLaterCyclesChangeSector()
        {
            for (var i=0;i<4;i++)
            {
                Assert.That(DeadAirCrowdRules.Reserved(DeadAirPhase.Carrier,i), Is.EqualTo(-1));
                Assert.That(DeadAirCrowdRules.Reserved(DeadAirPhase.Blackout,i) >= 0, Is.EqualTo(i<3));
                Assert.That(DeadAirCrowdRules.Reserved(DeadAirPhase.Reprise,i), Is.GreaterThanOrEqualTo(0));
                Assert.That(DeadAirCrowdRules.Reserved(DeadAirPhase.Reprise,i,1), Is.Not.EqualTo(DeadAirCrowdRules.Reserved(DeadAirPhase.Reprise,i)));
            }
        }

        [TestCase(0f,1f,0f)]
        [TestCase(0f,-1f,0f)]
        [TestCase(1f,0f,0f)]
        public void WalkPreservesRadiusAtPolesAndNeverOvershoots(float x,float y,float z)
        {
            var here = new Vector3(x,y,z);
            var goal = -here;
            for (var t=0;t<2200;t++)
            {
                var next=DeadAirCrowdRules.StepAlongShell(here,goal,.032f,18.92f);
                Assert.That(next.magnitude,Is.EqualTo(1f).Within(.0001f));
                Assert.That(DeadAirCrowdRules.Distance(here,next,18.92f),Is.LessThan(.0321f));
                here=next;
            }
            Assert.That(Vector3.Dot(here,goal), Is.GreaterThan(.99999f));
        }
    }
}
