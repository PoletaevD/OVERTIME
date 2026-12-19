using NUnit.Framework;
using UnityEngine;
namespace Overtime.Tests
{
    public sealed class DeadAirBlackroomTests
    {
        [Test] public void NewArchGeometryFitsTheOriginalSphereWithoutCollidingWithPlayers()
        {
            var m=DeadAirBlackroom.Architecture(DeadAirIngress.Radius);
            try
            {
                Assert.That(m.vertexCount,Is.InRange(5000,23000));
                Assert.That(m.subMeshCount,Is.EqualTo(1));
                Assert.That(m.bounds.extents.x,Is.InRange(17.7f,19.5f));
                Assert.That(m.bounds.extents.z,Is.InRange(17.7f,19.5f));
            }
            finally{Object.DestroyImmediate(m);}
        }

        [Test] public void VenueHouseKeysRemainInsideTheSamePlayableVolume()
        {
            for(int i=0;i<6;i++)Assert.That(DeadAirBlackroom.HousePosition(i).magnitude,Is.LessThan(DeadAirIngress.Radius));
            Assert.That(DeadAirBlackroom.HousePosition(0).z,Is.GreaterThan(10f));
            Assert.That(DeadAirBlackroom.HousePosition(5).z,Is.LessThan(-5f));
            Assert.That(Resources.Load<Shader>("DeadAir/DA_Blackroom"),Is.Not.Null);
        }
    }
}
