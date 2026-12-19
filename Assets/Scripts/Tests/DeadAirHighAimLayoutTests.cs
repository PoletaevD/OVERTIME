using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    internal sealed class DeadAirHighAimLayoutTests
    {
        [TestCase(0, 504)]
        [TestCase(14, 4056)]
        [TestCase(12, 1992)]
        public void ActualBossCenteredBeforeFramesRequirePeripheralCue(int seen, int total)
        {
            // Genuine before-frame counts: Integration/ThreatInk-Live.json.
            // A handful of frame-edge vertices doesn't tell someone where the hazard is.
            var evidence = new DeadAirInkInView(seen,total,Vector2.one * .72f);
            Assert.That(DeadAirHighAimLayout.ShellReadable(evidence,false), Is.False);
            Assert.That(DeadAirHighAimLayout.ShellReadable(evidence,true), Is.False);
        }

        [Test]
        public void InViewFootprintTurnsOffLocatorAndNarrowHysteresisOnlyPreventsJitter()
        {
            Assert.That(DeadAirHighAimLayout.ShellReadable(new DeadAirInkInView(26,153,new(.26f,.13f)),false), Is.True);
            Assert.That(DeadAirHighAimLayout.ShellReadable(new DeadAirInkInView(5,150,new(.15f,.08f)),false), Is.False);
            Assert.That(DeadAirHighAimLayout.ShellReadable(new DeadAirInkInView(5,150,new(.15f,.08f)),true), Is.True);
            Assert.That(DeadAirHighAimLayout.ShellReadable(new DeadAirInkInView(91,150,new(.008f,.013f)),true), Is.False);
        }

        [TestCase(1.333333f)]
        [TestCase(1.777778f)]
        [TestCase(2.388889f)]
        public void LocatorLivesOnlyAtAViewportMarginWithNoCenterBeatOverlap(float aspect)
        {
            for (var angle = 0; angle < 360; angle++)
            {
                var a = angle * Mathf.Deg2Rad;
                var bearing = new Vector3(Mathf.Cos(a),Mathf.Sin(a), -2f);
                var edge = DeadAirHighAimLayout.Edge(bearing,.64f,aspect,out var direction);
                var lo = DeadAirHighAimLayout.EdgeMin;
                var hi = DeadAirHighAimLayout.EdgeMax;
                Assert.That(edge.x, Is.InRange(lo.x - .0001f,hi.x + .0001f));
                Assert.That(edge.y, Is.InRange(lo.y - .0001f,hi.y + .0001f));
                Assert.That(Vector2.Distance(edge,new Vector2(.5f,.5f)), Is.GreaterThan(.345f));
                Assert.That(Vector2.Dot(new Vector2(bearing.x/ aspect,bearing.y).normalized,direction), Is.GreaterThan(.999f));
                Assert.That(Mathf.Min(Mathf.Abs(edge.x-lo.x),Mathf.Abs(edge.x-hi.x),
                    Mathf.Abs(edge.y-lo.y),Mathf.Abs(edge.y-hi.y)), Is.LessThan(.0001f));
            }
            var directlyBehind = DeadAirHighAimLayout.Edge(new(0f,0f,-1f),.64f,aspect,out var down);
            Assert.That(down, Is.EqualTo(Vector2.down));
            Assert.That(directlyBehind.y, Is.EqualTo(DeadAirHighAimLayout.EdgeMin.y).Within(.00001f));
        }

        [TestCase(DeadAirThreat.Sector, 0)]
        [TestCase(DeadAirThreat.Sector, 1)]
        [TestCase(DeadAirThreat.Reverse, 0)]
        [TestCase(DeadAirThreat.Reverse, 1)]
        public void EscapeLocatorStaysInsideSafeOpeningsThroughoutActualTravel(DeadAirThreat threat, int token)
        {
            var frame = new DeadAirThreatFrame { Kind = threat, Radius = 18.128f,
                Pole = Vector3.up, Gap = Vector3.right, Token = token };
            var center = new Vector3(3f,4f,-2f);
            var view = center + Vector3.forward * 17f;
            var forecast = (DeadAirHighAimLayout.LookOrEscape(frame,center,19f,view,true)-center).normalized;
            for (var step=0; step<=16; step++)
            {
                frame.Age = threat == DeadAirThreat.Sector
                    ? Mathf.Lerp(DeadAirCounterplay.SectorStart,DeadAirCounterplay.SectorEnd,step / 16f)
                    : Mathf.Lerp(0f,DeadAirCounterplay.ReverseFinish,step / 16f);
                var gap = DeadAirCounterplay.GapAt(frame,frame.Age);
                Assert.That(DeadAirCounterplay.InGap(frame.Pole,gap,forecast), Is.True);
                var dynamic = (DeadAirHighAimLayout.LookOrEscape(frame,center,19f,view,false)-center).normalized;
                Assert.That(DeadAirCounterplay.InGap(frame.Pole,gap,dynamic), Is.True);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        public void DirectionalSectorAudioUsesARealDangerEdgeNeverAnEscapeOpening(int token)
        {
            var frame = new DeadAirThreatFrame { Kind = DeadAirThreat.Sector, Radius = 18.128f,
                Pole = Vector3.up, Gap = Vector3.right, Age = DeadAirCounterplay.SectorStart, Token = token };
            var center = new Vector3(3f,4f,-2f);
            var view = center + Vector3.forward * 17f;
            var point = DeadAirHighAimLayout.DangerPoint(frame,center,19f,view,true);
            var danger = (point-center).normalized;
            var open = (DeadAirHighAimLayout.LookOrEscape(frame,center,19f,view,true)-center).normalized;
            Assert.That((point-center).magnitude, Is.EqualTo(18.82f).Within(.0001f));
            Assert.That(DeadAirCounterplay.SectorTouches(frame,danger), Is.True);
            Assert.That(DeadAirCounterplay.SectorTouches(frame,open), Is.False);
            Assert.That(Vector3.Dot(danger,open), Is.LessThan(.999f));
        }

        [Test]
        public void SameWorldSourceSwapsSidesAcrossListenerYawAndOverheadKeepsNeutralBearing()
        {
            // Mapping-only regression. Native listener waveform/speakers are separately verified.
            var source = new Vector3(0f,2f,10f);
            var first = Quaternion.Inverse(Quaternion.Euler(0f,-48f,0f)) * source;
            var second = Quaternion.Inverse(Quaternion.Euler(0f,48f,0f)) * source;
            Assert.That(first.x, Is.GreaterThan(2f));
            Assert.That(second.x, Is.LessThan(-2f));
            Assert.That(Mathf.Abs(first.x), Is.EqualTo(Mathf.Abs(second.x)).Within(.0001f));
            var overhead = Quaternion.Inverse(Quaternion.Euler(0f,39f,0f)) * new Vector3(0f,8f,0f);
            Assert.That(overhead.x, Is.EqualTo(0f).Within(.0001f));
        }

        [Test]
        public void EchoLocatorNeverLeaksUnsnappedTargetAndTheThreeThreatsHaveDifferentSilhouettes()
        {
            var frame = new DeadAirThreatFrame { Kind = DeadAirThreat.Echo, Echo = Vector3.right,
                Target = Vector3.forward * 18f, Age = .53f, Radius = 18.128f };
            var prefire = DeadAirHighAimLayout.LookOrEscape(frame,Vector3.zero,19f,Vector3.up,true).normalized;
            var second = DeadAirHighAimLayout.LookOrEscape(frame,Vector3.zero,19f,Vector3.up,false).normalized;
            Assert.That(prefire, Is.EqualTo(Vector3.forward));
            Assert.That(second, Is.EqualTo(Vector3.right));
            Assert.That(DeadAirHighAimLayout.Shape(DeadAirThreat.Echo,false), Is.EqualTo(DeadAirHighMark.Echo));
            Assert.That(DeadAirHighAimLayout.Shape(DeadAirThreat.Sector,false), Is.EqualTo(DeadAirHighMark.Sector));
            Assert.That(DeadAirHighAimLayout.Shape(DeadAirThreat.Reverse,false), Is.EqualTo(DeadAirHighMark.Fold));
            Assert.That(DeadAirHighAimLayout.Shape(DeadAirThreat.Reverse,true), Is.EqualTo(DeadAirHighMark.Returning));
        }
    }
}

