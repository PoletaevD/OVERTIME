
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirChevronTests
    {
        [Test]
        public void FacingFollowsCurrentSphereProjectionWithoutMovingItsAnchor()
        {
            foreach(var axis in new[]{Vector3.down,Vector3.right,Vector3.up,new Vector3(.7f,-.5f,.2f).normalized})
            {
                var stageRight=Vector3.Cross(axis,Vector3.forward).normalized;
                const float shell=18.735f;
                Vector3 p=Vector3.Cross(stageRight,axis).normalized;
                foreach(float arc in new[]{-.51f,-.09f,.09f,.51f,1.93f,2.95f})
                {
                    var eye=(axis*Mathf.Cos(arc)+stageRight*Mathf.Sin(arc)).normalized;
                    var glyph=DeadAirChevron.At(axis,eye,p,shell,.61f,.48f);
                    var midpoint=.5f*(glyph.Left+glyph.Right);
                    var forward=Vector3.ProjectOnPlane(glyph.Tip-midpoint,axis).normalized;
                    var adjustment=Vector3.ProjectOnPlane(eye,axis).normalized;
                    Assert.That(Vector3.Dot(forward,adjustment),Is.GreaterThan(.999f));
                    Assert.That(glyph.Confidence,Is.GreaterThan(.99f));
                    Assert.That(Vector3.Dot(axis, (.5f*(midpoint+glyph.Tip)).normalized),Is.GreaterThan(.999999f));
                    Assert.That(glyph.Tip.magnitude,Is.EqualTo(shell).Within(.00001f));
                    Assert.That(glyph.Left.magnitude,Is.EqualTo(shell).Within(.00001f));
                    Assert.That(glyph.Right.magnitude,Is.EqualTo(shell).Within(.00001f));
                }
            }
        }

        [Test]
        public void CoincidentAndAntipodalDegeneracyFadesWithoutAVisibleDirectionFlip()
        {
            foreach(var n in new[]{Vector3.up,Vector3.down,Vector3.forward})
            foreach(int sign in new[]{-1,1})
            {
                var p=n*sign;
                var fallback=Vector3.Cross(n,Vector3.right);
                var a=DeadAirChevron.At(n,p,fallback,18.75f,.6f,.48f);
                var b=DeadAirChevron.At(n,(p+.002f*Vector3.right).normalized,fallback,18.75f,.6f,.48f);
                var c=DeadAirChevron.At(n,(p-.002f*Vector3.right).normalized,fallback,18.75f,.6f,.48f);
                Assert.That(a.Confidence,Is.EqualTo(0f));
                Assert.That(b.Confidence,Is.EqualTo(0f));
                Assert.That(c.Confidence,Is.EqualTo(0f));
                Assert.That(a.Tip,Is.EqualTo(b.Tip));
                Assert.That(a.Tip,Is.EqualTo(c.Tip));
                var lo=DeadAirChevron.At(n,(p+.028f*Vector3.right).normalized,fallback,18.75f,.6f,.48f);
                var hi=DeadAirChevron.At(n,(p+.069f*Vector3.right).normalized,fallback,18.75f,.6f,.48f);
                Assert.That(lo.Confidence,Is.InRange(.10f,.45f));
                Assert.That(hi.Confidence,Is.EqualTo(1f));
            }
        }
    }
}
