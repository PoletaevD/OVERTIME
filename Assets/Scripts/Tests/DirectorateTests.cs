using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DirectorateTests
    {
        [Test]
        public void TimecardSelectionIsReproducibleAndUsesAllSixDies()
        {
            var dies = new HashSet<PunchDie>();
            for (var i = 1; i < 128; i++)
            {
                var seed = MeridianHall.Seed(i ^ 0x116327,"annex-audit",1);
                var die = ClockPunch.SelectPattern(seed);
                dies.Add(die);
                Assert.That(ClockPunch.SelectPattern(seed), Is.EqualTo(die));
            }
            Assert.That(dies.Count, Is.EqualTo(6));
        }

        [Test]
        public void NewDiesLeaveActualSafePockets()
        {
            bool Hit(PunchDie die,float x,float z) => ClockPunch.Contains(die,new Vector3(x,0,z));
            Assert.That(Hit(PunchDie.Cross,0,3.54f),Is.True);
            Assert.That(Hit(PunchDie.Cross,1,1),Is.False);
            Assert.That(Hit(PunchDie.Shutter,2.4f,3.6f),Is.True);
            Assert.That(Hit(PunchDie.Shutter,1.22f,3.6f),Is.False);
            Assert.That(Hit(PunchDie.Switchback,-2,-2),Is.True);
            Assert.That(Hit(PunchDie.Switchback,-2,2),Is.False);
            Assert.That(Hit(PunchDie.Switchback,2,2),Is.True);
        }

        [Test]
        public void AlternatingDieTurnsOnlyBetweenWarnings()
        {
            var p = new Vector3(1.11f,0f,.01f);
            var pattern = PunchDie.Shutter;
            bool Hit(int i) => ClockPunch.Contains(pattern, ClockPunch.ToDie(pattern,i,p));
            Assert.That(Hit(1),Is.False);
            Assert.That(Hit(2),Is.True);
            Assert.That(Hit(3),Is.False);
            Assert.That(Hit(2),Is.True);
            var first = ClockPunch.Footprint(pattern,1);
            Assert.That(ClockPunch.Footprint(pattern,2),Is.EqualTo(new Vector2(first.y,first.x)));
        }

        [Test]
        public void EveryMarkFitsItsReservedEnvelope()
        {
            foreach (var pattern in new[] { PunchDie.Cross,PunchDie.Shutter,PunchDie.Switchback })
            for (int cycle = 1; cycle <= 2; cycle++)
            {
                var e = ClockPunch.Footprint(pattern,cycle);
                Assert.That(e.x, Is.InRange(2f,4f));
                Assert.That(e.y, Is.InRange(2f,4f));
                Assert.That(ClockPunch.Contains(pattern,Vector3.zero), Is.True);
                for (int a=-40;a<=40;a++)
                for (int b=-40;b<=40;b++)
                {
                    var point = new Vector3(a*.1f,0,b*.1f);
                    if (Mathf.Abs(point.x)<=e.x && Mathf.Abs(point.z)<=e.y) continue;
                    if (ClockPunch.Contains(pattern,ClockPunch.ToDie(pattern,cycle,point)))
                        Assert.Fail($"{pattern}, {cycle}: {point} falls outside {e}");
                }
            }
        }
    }
}
