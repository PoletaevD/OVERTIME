#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirAudioTests
    {
        [TestCase("Bridge12")]
        [TestCase("Bridge23")]
        public void ImportedBridgeMatchesLengthAndEndsAtSilence(string name)
        {
            var clip = Resources.Load<AudioClip>("DeadAir/Audio/" + name);
            Assert.That(clip, Is.Not.Null);
            Assert.That(clip.frequency, Is.EqualTo(DeadAirAudio.SampleRate));
            Assert.That(clip.channels, Is.EqualTo(2));
            Assert.That(clip.samples, Is.EqualTo(38400));
            var final = new float[96];
            Assert.That(clip.GetData(final, clip.samples - final.Length / clip.channels), Is.True);
            Assert.That(System.Array.TrueForAll(final, frame => frame == 0f), Is.True);
        }

        [TestCase(1000d, 999.5d, 0)]
        [TestCase(1000d, 1000d, 0)]
        [TestCase(1000d, 1000.00002d, 1)]
        [TestCase(1000d, 1000.3825d, 18360)]
        [TestCase(1000d, 1000.8d, 38400)]
        [TestCase(1000d, 1001.8d, 38400)]
        public void ResumeSeeksTheFixedBridgeTimeWithoutStartingItAgain(double start, double cue, int expected)
        {
            Assert.That(DeadAirAudio.BridgeSample(start, cue), Is.EqualTo(expected));
        }

        [TestCase("P1_Carrier", 1, 921600)]
        [TestCase("P2_Blackout", 2, 921600)]
        [TestCase("P3_A_Heartbeat", 3, 921600)]
        [TestCase("P3_B_Machinery", 3, 921600)]
        [TestCase("P3_C_Reprise", 3, 921600)]
        public void ImportedLoopIsStereo48KhzAndMatchesItsOwnExactTempo(string name, int phase, int samples)
        {
            var clip = Resources.Load<AudioClip>("DeadAir/Audio/" + name);
            Assert.That(clip, Is.Not.Null, name);
            Assert.That(clip.channels, Is.EqualTo(2), name);
            Assert.That(clip.frequency, Is.EqualTo(DeadAirAudio.SampleRate), name);
            Assert.That(clip.samples, Is.EqualTo(samples), name);
            Assert.That(DeadAirAudio.ClipSamples((DeadAirPhase)phase), Is.EqualTo(samples), name);
            Assert.That(clip.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad), name);
        }

        [TestCase(15)]
        [TestCase(31)]
        public void ImportedBlackoutBeatHasNoPcmAndDoesNotAttenuateTheFollowingBeat(int beat)
        {
            var clip = Resources.Load<AudioClip>("DeadAir/Audio/P2_Blackout");
            Assert.That(clip, Is.Not.Null);
            var beatSamples = DeadAirBeatGrid.SamplesPerBeat(DeadAirPhase.Blackout);
            Assert.That(beatSamples, Is.EqualTo(28800));
            var samples = new float[beatSamples * 2];
            Assert.That(clip.GetData(samples, beat * beatSamples), Is.True);
            Assert.That(System.Array.TrueForAll(samples, value => value == 0f), Is.True);
            Assert.That(clip.GetData(samples, ((beat + 1) & 31) * beatSamples), Is.True);
            Assert.That(System.Array.Exists(samples, value => Mathf.Abs(value) > .10f), Is.True);
        }

        [TestCase(1, 0, 1000.0, 1000.6, 28800)]
        [TestCase(2, 0, 1000.0, 1000.6, 28800)]
        [TestCase(3, 0, 1000.0, 1000.6, 28800)]
        [TestCase(2, 0, 1000.0, 1009.0, 432000)]
        [TestCase(2, 0, 1000.0, 1018.6, 892800)]
        [TestCase(2, 0, 1000.0, 1019.2, 0)]
        [TestCase(3, 0, 1000.0, 1019.2, 0)]
        [TestCase(1, 914400, 1000.0, 1000.6, 21600)]
        [TestCase(2, 907200, 1000.0, 1000.6, 14400)]
        [TestCase(3, 912000, 1000.0, 1000.6, 19200)]
        [TestCase(3, 25005, 999.875, 1000.1, 35805)]
        [TestCase(3, 25005, 999.875, 1096.1, 35805)]
        [TestCase(3, 0, 1000.0, 999.4, 892800)]
        public void DSPSeekIsSampleExactAtPhaseSpecificBeatsAndAfterPausedFractionalSeek(int phase, int initial, double start, double cue, int expected)
        {
            Assert.That(DeadAirAudio.PlaybackSample((DeadAirPhase)phase, initial, start, cue), Is.EqualTo(expected));
        }
    }
}
#endif
