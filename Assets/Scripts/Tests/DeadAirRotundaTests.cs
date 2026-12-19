using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirRotundaTests
    {
        [Test] public void TheObsoleteHorizonIsExactAndNotTheSkull()
        {
            Assert.That(DeadAirBlackroom.IsLegacyHorizon("Single_Static_Meridian_Horizon"),Is.True);
            Assert.That(DeadAirBlackroom.IsLegacyHorizon("AfterlifeSkull"),Is.False);
            Assert.That(DeadAirBlackroom.IsLegacyHorizon("Acoustic_Bay_01_Batched"),Is.False);
        }

        [Test] public void CleanupSelectsOnlyAuthoredStandaloneDressing()
        {
            foreach(var name in new[] {"Closed_Redundant_Service_Blade_1","Closed_Redundant_Service_Blade_2",
                "Suspended_reflector_geometry","Suspended_reflector_geometry.003","Transmit_reflector_geometry.001"})
                Assert.That(DeadAirBlackroom.IsDetachedVenueDressing(name),Is.True,name);
            foreach(var name in new[] {"HatchLeaf_R","Ingress_Perimeter_Trim","Recessed_Broad_Meridian_Ribs",
                "AcousticGallery_01_Shell_and_Deep_Jambs","Depth_Stage_Truss_and_Safety_Glazing_Ribs",
                "AfterlifeSkull","Dancing monitor 6","Transmit_reflector_geometry_functional"})
                Assert.That(DeadAirBlackroom.IsDetachedVenueDressing(name),Is.False,name);
        }

        [Test] public void TheFullSurveyedSkullCrownAndOutlineStayClearAtObliqueAngles()
        {
            foreach(var lat in new[] {-56.8f,-34f,-22f,-17f,-14.35f})
            foreach(var yaw in new[] {-16.92f,0f,16.92f})
                Assert.That(DeadAirBlackroom.SkullGlass(Direction(lat,yaw)),Is.True);
            Assert.That(DeadAirBlackroom.SkullGlass(Direction(-25f,30f)),Is.False);
            Assert.That(DeadAirBlackroom.SkullGlass(Direction(-1f,0f)),Is.False);
            Assert.That(DeadAirBlackroom.SkullGlass(Direction(-28f,180f)),Is.False);

            static Vector3 Direction(float lat,float yaw)
            {
                var a=lat*Mathf.Deg2Rad;var b=yaw*Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(b)*Mathf.Cos(a),Mathf.Sin(a),Mathf.Cos(b)*Mathf.Cos(a));
            }
        }

        [Test] public void GalleryDressingFitsTheBowlWithASingleDraw()
        {
            var m=DeadAirBlackroom.Scenography(DeadAirIngress.Radius);
            try
            {
                Assert.That(m.vertexCount,Is.InRange(5000,45000));
                Assert.That(m.subMeshCount,Is.EqualTo(1));
                Assert.That(m.bounds.extents.x,Is.InRange(17f,19.65f));
                Assert.That(m.bounds.extents.z,Is.InRange(17f,19.65f));
            }
            finally{Object.DestroyImmediate(m);}
        }

        [TestCase(1,2)] [TestCase(2,4)] [TestCase(3,3)]
        public void NativeActiveHeadsMoveDuringOrdinaryPhrasesButReducedHeadsDoNot(int act,int slot)
        {
            var phase=(DeadAirPhase)act;
            var a=DeadAirNightclub.Sample(phase,1.03,false,0,default);
            var b=DeadAirNightclub.Sample(phase,3.36,false,0,default);
            var q=DeadAirNightclub.Sample(phase,1.03,true,0,default);
            var t=DeadAirNightclub.Sample(phase,3.36,true,0,default);
            Assert.That(Vector3.Angle(a.Seat(slot),b.Seat(slot)),Is.GreaterThan(2.5f));
            Assert.That(Vector3.Distance(q.Seat(slot),t.Seat(slot)),Is.LessThan(.0001f));
            Assert.That(a.WallKey(slot),Is.LessThan(.114f));
            Assert.That(q.WallKey(slot),Is.GreaterThan(.010f));
        }

        [TestCase(1,2)] [TestCase(2,3)]
        public void EndOfBridgeMeetsRealNewHeadAim(int outgoing,int incoming)
        {
            var a=DeadAirNightclub.Sample((DeadAirPhase)outgoing,30,false,1f,(DeadAirPhase)incoming);
            var b=DeadAirNightclub.Sample((DeadAirPhase)incoming,0,false,0,default);
            for(var j=2;j<6;j++)
                Assert.That(Vector3.Distance(a.Seat(j),b.Seat(j)),Is.LessThan(.0001f));
        }
    }
}
