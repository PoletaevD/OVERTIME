using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirStageLightingTests
    {
        private const float R = 19f;
        private const float Ball = DeadAirStageLighting.MirrorRadius;

        [Test]
        public void MirrorGhostsOnlyInFrontOfActualCombatPortrait()
        {
            var dj=Vector3.forward*24f;var a=Vector3.zero;
            Assert.That(DeadAirStageLighting.MirrorObstruction(a,dj,new Vector3(.1f,.1f,8f)),Is.GreaterThan(.98f));
            var edge=DeadAirStageLighting.MirrorObstruction(a,dj,new Vector3(1.65f,0f,8f));
            Assert.That(edge,Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(DeadAirStageLighting.MirrorObstruction(a,dj,new Vector3(2.9f,0f,8f)),Is.Zero);
            Assert.That(DeadAirStageLighting.MirrorObstruction(a,dj,new Vector3(0f,0f,27f)),Is.Zero);
            Assert.That(DeadAirStageLighting.MirrorObstruction(a,dj,new Vector3(0f,0f,-4f)),Is.Zero);
            var rot=Quaternion.Euler(89,44,137);var off=new Vector3(4,-17,10);
            Assert.That(DeadAirStageLighting.MirrorObstruction(off,off+rot*dj,off+rot*new Vector3(1.65f,0,8)),Is.EqualTo(edge).Within(.00003f));
        }

        [Test]
        public void FrontFacetReflectsTheIncidentRayOntoTheActualInnerSphere()
        {
            Assert.That(DeadAirStageLighting.FacetHit(new Vector3(-9f,0f,0f), Vector3.zero, Vector3.left,
                Ball, R, out var hit, out var reflected, out var angle), Is.True);
            Assert.That(Vector3.Distance(hit,new Vector3(-19f,0f,0f)), Is.LessThan(.0001f));
            Assert.That(Vector3.Dot(reflected,Vector3.left), Is.GreaterThan(.999f));
            Assert.That(angle, Is.EqualTo(1f).Within(.0001f));
            Assert.That(DeadAirStageLighting.FacetHit(new Vector3(-9f,0f,0f), Vector3.zero, Vector3.right,
                Ball, R, out _, out _, out _), Is.False);
        }

        [Test]
        public void OffAxisMirrorPreservesIncidenceAndReflectance()
        {
            var origin = new Vector3(-12.15f,10.05f,1.8f);
            var ball = new Vector3(-2f,13.35f,1.7f);
            var normal = new Vector3(-.84f,-.41f,-.29f).normalized;
            var facet = ball + normal * Ball;
            var incident = (facet - origin).normalized;
            Assert.That(DeadAirStageLighting.FacetHit(origin,ball,normal,Ball,R,out var point,out var outgoing,out var weight), Is.True);
            Assert.That(point.magnitude, Is.EqualTo(R).Within(.0001f));
            Assert.That(Vector3.Dot(outgoing,normal), Is.EqualTo(-Vector3.Dot(incident,normal)).Within(.0001f));
            Assert.That(Vector3.Dot(outgoing,(point-facet).normalized), Is.GreaterThan(.9999f));
            Assert.That(weight, Is.GreaterThan(.12f));
        }

        [Test]
        public void Canonical384PhysicalFacetsAreUniqueAndMovingNormalsMoveTheFlecks()
        {
            var emitter = new Vector3(-12.15f,10.05f,1.8f);
            var ball = new Vector3(-2f,13.35f,1.7f);
            var normals = new HashSet<Vector3>();
            var lit = 0;
            var moved = 0;
            var rotation = Quaternion.AngleAxis(7f,Vector3.up);
            for (var index=0;index<DeadAirStageLighting.FacetCount;index++)
            {
                var normal = DeadAirStageLighting.LocalFacetNormal(index);
                normals.Add(normal);
                Assert.That(normal.sqrMagnitude, Is.EqualTo(1f).Within(.0001f));
                if (!DeadAirStageLighting.FacetHit(emitter,ball,normal,Ball,R,out var a,out _,out _)) continue;
                lit++;
                if (!DeadAirStageLighting.FacetHit(emitter,ball,rotation*normal,Ball,R,out var b,out _,out _)) continue;
                if (Vector3.Distance(a,b) > .3f) moved++;
            }
            Assert.That(normals.Count, Is.EqualTo(384));
            Assert.That(lit, Is.GreaterThan(90));
            Assert.That(moved, Is.GreaterThan(60));
        }

        [Test]
        public void ShellExitAcceptsUnnormalizedRaysAndRejectsAnExteriorEmitter()
        {
            Assert.That(DeadAirStageLighting.ExitPoint(new Vector3(3f,4f,0f),Vector3.forward*3f,R,out var hit), Is.True);
            Assert.That(hit.magnitude, Is.EqualTo(R).Within(.0001f));
            Assert.That(hit.z, Is.GreaterThan(0f));
            Assert.That(DeadAirStageLighting.ExitPoint(Vector3.up*20f,Vector3.down,R,out _), Is.False);
            Assert.That(DeadAirStageLighting.ExitPoint(Vector3.zero,Vector3.zero,R,out _), Is.False);
        }

        [Test]
        public void PhasesOwnDifferentPalettesAndRepriseGetsEnergyAsStemsReturn()
        {
            var first = DeadAirStageLighting.EvaluateLook(DeadAirPhase.Carrier,0d,0f,true,false,0,false,false);
            var second = DeadAirStageLighting.EvaluateLook(DeadAirPhase.Blackout,0d,0f,true,false,0,false,false);
            var quiet = DeadAirStageLighting.EvaluateLook(DeadAirPhase.Reprise,0d,0f,true,false,0,false,false);
            var full = DeadAirStageLighting.EvaluateLook(DeadAirPhase.Reprise,0d,0f,true,false,3,false,false);
            Assert.That(first.Key, Is.Not.EqualTo(second.Key));
            Assert.That(second.Echo, Is.Not.EqualTo(full.Echo));
            Assert.That(full.Brightness, Is.GreaterThan(quiet.Brightness * 2f));
            Assert.That(full.BeamAmount, Is.GreaterThan(quiet.BeamAmount * 2f));
            var bridge = DeadAirStageLighting.EvaluateLook(DeadAirPhase.Carrier,0d,0f,true,false,0,false,false,.5f,DeadAirPhase.Blackout);
            Assert.That(bridge.Key, Is.EqualTo(Color.Lerp(first.Key,second.Key,.5f)));
        }

        [Test]
        public void ReducedLookHasNoBeatDependentBlinksAndDangerCapsTheOptics()
        {
            var phase = DeadAirPhase.Blackout;
            var first = DeadAirStageLighting.EvaluateLook(phase,12.6d,0f,true,false,0,true,false);
            var next = DeadAirStageLighting.EvaluateLook(phase,13.1d,.83f,false,true,0,true,false);
            var live = DeadAirStageLighting.EvaluateLook(phase,12.6d,0f,true,false,0,false,false);
            var danger = DeadAirStageLighting.EvaluateLook(phase,12.6d,0f,true,false,0,false,true);
            Assert.That(first.Brightness, Is.EqualTo(next.Brightness).Within(.00001f));
            Assert.That(first.BeamAmount, Is.LessThan(live.BeamAmount * .5f));
            Assert.That(first.Turn, Is.LessThan(live.Turn * .2f));
            Assert.That(danger.BeamAmount/live.BeamAmount, Is.EqualTo(.60f).Within(.0001f));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void EachPhaseCoversBothHemispheresAndLeavesTheWalkThroatClear(int phaseIndex)
        {
            var phase = (DeadAirPhase)phaseIndex;
            var style = DeadAirStageLighting.EvaluateLook(phase,1.6d,.38f,true,false,phaseIndex == 3 ? 3 : 0,false,false);
            var reduced = DeadAirStageLighting.EvaluateLook(phase,1.6d,.38f,true,false,3,true,false);
            foreach (var low in new[] { 4, 5 })
            {
                var mount = DeadAirStageLighting.FixtureOrigin(low);
                Assert.That(mount.magnitude + 1.3f, Is.LessThan(16.3f));
                Assert.That(Mathf.Abs(mount.x), Is.GreaterThan(8f));
                Assert.That(mount.y, Is.LessThan(-5f));
                var early = DeadAirStageLighting.SweepTarget(low, .1d, R, style.Sweep, false);
                var later = DeadAirStageLighting.SweepTarget(low, 3.1d, R, style.Sweep, false);
                var quiet = DeadAirStageLighting.SweepTarget(low, 3.1d, R, reduced.Sweep, true);
                Assert.That(later.magnitude, Is.EqualTo(R).Within(.0001f));
                Assert.That(later.y, Is.LessThan(-5f));
                Assert.That(quiet.y, Is.LessThan(-5f));
                Assert.That(Vector3.Distance(early,later), Is.GreaterThan(.5f));
                Assert.That(Mathf.Abs(later.x), Is.GreaterThan(5f)); // never point into central ingress collar
            }
            foreach (var upper in new[] { 2, 3 })
                Assert.That(DeadAirStageLighting.SweepTarget(upper,3.1d,R,style.Sweep,false).y, Is.GreaterThan(4.5f));
        }

        [Test]
        public void UpperSweepStaysAboveTheFightAndDoesNotJumpAtTwoMinutes()
        {
            var a = DeadAirStageLighting.SweepTarget(2,119.999d,R,.90f,false);
            var b = DeadAirStageLighting.SweepTarget(2,120.001d,R,.90f,false);
            var other = DeadAirStageLighting.SweepTarget(3,120.001d,R,.90f,false);
            Assert.That(Vector3.Distance(a,b), Is.LessThan(.08f));
            Assert.That(Vector3.Distance(b,other), Is.GreaterThan(6f));
            Assert.That(a.y, Is.GreaterThan(4.5f));
            Assert.That(b.magnitude, Is.EqualTo(R).Within(.0001f));
        }
    }
}
