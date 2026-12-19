using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class MeridianSpatialAudioTests
    {
        [Test]
        public void OccludedWrapStaysSilentButTheHallReturnPrecedesTheVisibleCar()
        {
            const float length=26f;
            foreach (var reflected in new[]{ false,true })
            {
                Assert.That(MeridianSpatialAudio.Portal(-8.15f,length,reflected),Is.Zero);
                Assert.That(MeridianSpatialAudio.Portal(length+8.15f,length,reflected),Is.Zero);
                Assert.That(MeridianSpatialAudio.Portal(length*.5f,length,reflected),Is.EqualTo(1f));
                for (int i=0; i<=15; i++)
                {
                    float z=-8f+i*.79f;
                    Assert.That(MeridianSpatialAudio.Portal(z,length,reflected),
                        Is.EqualTo(MeridianSpatialAudio.Portal(length-z,length,reflected)).Within(.00001f));
                }
            }
            Assert.That(MeridianSpatialAudio.Portal(-7f,length,false),Is.Zero);
            Assert.That(MeridianSpatialAudio.Portal(-7f,length,true),Is.GreaterThan(.015f));
        }

        [TestCase("Tram Motor",307200)]
        [TestCase("Tram Gallery",307200)]
        [TestCase("Shaft Pressure",320000)]
        [TestCase("Plenum Drift",256000)]
        [TestCase("Optical Rupture",15680)]
        [TestCase("Enamel Rupture",17920)]
        public void SelectedImportedClipsStayMonoAndKeepTheirClock(string id,int expectedFrames)
        {
            var clip=Resources.Load<AudioClip>("Meridian Spatial/"+id);
            Assert.That(clip,Is.Not.Null);
            Assert.That(clip.frequency,Is.EqualTo(32000));
            Assert.That(clip.samples,Is.EqualTo(expectedFrames));
            Assert.That(clip.channels,Is.EqualTo(1));
        }
    }
}
