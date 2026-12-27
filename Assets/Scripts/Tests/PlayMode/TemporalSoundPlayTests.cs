using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class TemporalSoundPlayTests
    {
        [UnityTest]
        public IEnumerator ExistingWorldCueFollowsItsOwnClockAndUiDoesNot()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var owner = director.ControlledPlayer;
            owner.enabled = false;
            var audio = Object.FindAnyObjectByType<CombatAudio>();
            var ui = audio.GetComponents<AudioSource>().Single(s => s.outputAudioMixerGroup?.name == "UI");
            for (int i = 0; i < 32; ++i) director.Advance(.025, default);
            var held = new TemporalSelection();
            held.Press(TemporalMode.BulletTime);
            var input = new TemporalInput(default, default, false, false, false, held);
            director.Advance(.025, input);
            director.Sound(FieldCue.LaserLive, owner.transform.position);
            var source = director.GetComponentsInChildren<AudioSource>().First(s => s.clip?.name == "LaserLive");
            yield return new WaitForSecondsRealtime(.18f);
            Assert.That(director.Mode, Is.EqualTo(TemporalMode.BulletTime));
            Assert.That(source.pitch, Is.EqualTo(director.WorldTimeline.Rate).Within(.025f), "world must use the actual clock, not a local launch-time approximation");
            Assert.That(ui.pitch, Is.EqualTo(1f));
        }
        [UnityTest]
        public IEnumerator RewindsReadOnlyAffectedGameVoicesBackwardAndNeverReissuePickup()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var owner = director.ControlledPlayer;
            owner.enabled = false;
            var ui = Object.FindAnyObjectByType<CombatAudio>().GetComponents<AudioSource>().Single(s => s.outputAudioMixerGroup?.name == "UI");
            int pickups = 0;
            director.PickupConfirmed += _ => ++pickups;
            foreach (var mode in new[] { TemporalMode.Override, TemporalMode.Recall, TemporalMode.Reset })
            {
                director.SealHistory();
                for (int i = 0; i < 32; ++i) director.Advance(.025, default);
                var at = owner.transform.position + owner.transform.forward;
                director.Advance(.025, new TemporalInput(default, default, false, false, false, default, meleePressed:true));
                director.Sound(FieldCue.LaserLive, at);
                for (int i = 0; i < 8; ++i) director.Advance(.025, default);
                director.ConfirmCreditPickup(0);
                var before = pickups;
                for (int i = 0; i < 4; ++i) director.Advance(.025, default);
                var held = new TemporalSelection();
                held.Press(mode);
                director.Advance(.008, new TemporalInput(default, default, false, false, false, held));
                Assert.That(director.Mode, Is.EqualTo(mode));
                var voices = director.GetComponentsInChildren<AudioSource>();
                var world = voices.FirstOrDefault(s => s.name == "Rewound World SFX" && s.clip?.name == "LaserLive" && s.isPlaying);
                var player = voices.FirstOrDefault(s => s.name == "Rewound Player SFX" && s.clip?.name == "Knife" && s.isPlaying);
                Assert.That(world != null, Is.EqualTo(mode != TemporalMode.Recall), mode.ToString());
                Assert.That(player != null, Is.EqualTo(mode != TemporalMode.Override), mode.ToString());
                var reverse = world != null ? world : player;
                Assert.That(reverse.pitch, Is.LessThan(0f));
                if (world != null)
                {
                    Assert.That(world.spatialBlend, Is.EqualTo(1f));
                    Assert.That(Vector3.Distance(world.transform.position, at), Is.LessThan(.001f));
                }
#if UNITY_EDITOR
                // Short clips may finish inside one game frame. When they do, Unity
                // reports their original seek position; capture actual DSP output instead.
                var meter = reverse.GetComponent<ShiftAudioMeter>() ?? reverse.gameObject.AddComponent<ShiftAudioMeter>();
                meter.Arm(1);
                yield return new WaitForSecondsRealtime(.28f);
                meter.Finish();
                var peak = 0f;
                for (int i=0; i<meter.Samples; ++i) peak = Mathf.Max(peak, Mathf.Abs(meter.SamplesBuffer[i]));
                Assert.That(peak, Is.GreaterThan(.0001f), $"{mode}: {reverse.clip.name} must output actual PCM");
#endif
                Assert.That(ui.pitch, Is.EqualTo(1f));
                Assert.That(pickups, Is.EqualTo(before), "Audio playback cannot collect the reward again.");
                director.Advance(0, default);
                yield return new WaitForSecondsRealtime(.15f);
                Assert.That(reverse.isPlaying, Is.False, "No lingering reverse voice after release");
            }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator LiveWorldWarningProducesPcmAtNormalSlowAndReverseRates()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            var owner = director.ControlledPlayer;
            owner.enabled = false;
            var at = owner.transform.position + owner.transform.forward;
            var held = new TemporalSelection();
            var folder = UnityEditor.SessionState.GetString("Overtime.TemporalSoundProofDirectory", "");
            string[] beds = { "Plenum Drift", "Servo Rhythm", "Shaft Pressure", "Tram Gallery", "Tram Motor" };
            foreach (var id in beds)
            {
                var clip = Resources.Load<AudioClip>("Meridian Spatial/" + id);
                Assert.That(clip.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad), id + " must support reverse sample playback");
            }
            // Each tap lives on a single spatial SFX emitter, never on a listener, score or UI bus.
            for (int i=0; i<2; ++i)
            {
                director.Sound(FieldCue.LaserLive, at);
                var source = director.GetComponentsInChildren<AudioSource>().First(s => s.clip?.name=="LaserLive" && s.isPlaying);
                source.gameObject.AddComponent<ShiftAudioMeter>();
                source.Stop();
            }
            director.SealHistory();
            for (int i=0; i<40; ++i) director.Advance(.025, default);
            foreach (var mode in new[]{TemporalMode.Normal, TemporalMode.BulletTime, TemporalMode.Override})
            {
                held = new TemporalSelection();
                if (mode != TemporalMode.Normal) held.Press(mode);
                var input = new TemporalInput(default, default, false, false, false, held);
                director.Advance(0, default);
                director.SealHistory();
                for (int i=0; i<40; ++i) director.Advance(.025, default);
                if (mode==TemporalMode.Override)
                {
                    director.Sound(FieldCue.LaserLive, at);
                    for (int i=0; i<21; ++i) director.Advance(.025, default);
                    director.Advance(.008, input);
                }
                else
                {
                    director.Advance(.008, input);
                    yield return new WaitForSecondsRealtime(.18f);
                    foreach(var tap in director.GetComponentsInChildren<ShiftAudioMeter>()) tap.Arm(4);
                    director.Sound(FieldCue.LaserLive, at);
                }
                var source = director.GetComponentsInChildren<AudioSource>().First(s => s.clip?.name=="LaserLive"
                    && s.isPlaying && (mode==TemporalMode.Override ? s.name=="Rewound World SFX" : s.name=="Combat Audio Voice"));
                var meter = source.GetComponent<ShiftAudioMeter>();
                if (meter==null) { meter=source.gameObject.AddComponent<ShiftAudioMeter>(); meter.Arm(4); }
                yield return new WaitForSecondsRealtime(mode==TemporalMode.BulletTime ? 2.45f : .65f);
                meter.Finish();
                if (mode == TemporalMode.Override)
                {
                    var roomBeds = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
                        .Where(a => a.loop && a.clip != null && System.Array.IndexOf(beds, a.clip.name) >= 0).ToArray();
                    Assert.That(roomBeds.Length, Is.GreaterThan(0), "Expected actual room ambience in the campaign scene");
                    float until = Time.realtimeSinceStartup + 3f;
                    while (!roomBeds.Any(a => a.pitch < -.05f) && Time.realtimeSinceStartup < until) yield return null;
                    Assert.That(roomBeds.Any(a => a.pitch < -.05f), "Unity must accept negative pitch on the room beds");
                }
                var n = meter.Samples;
                Assert.That(n, Is.GreaterThan(0), $"No audio thread output from the actual {mode} emitter");
                float peak=0f;
                for(int i=0;i<n;++i) peak=Mathf.Max(peak,Mathf.Abs(meter.SamplesBuffer[i]));
                Assert.That(peak, Is.GreaterThan(.0001f), $"Silent {mode} emitter");
                if (!string.IsNullOrEmpty(folder))
                {
                    System.IO.Directory.CreateDirectory(folder);
                    using var file = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(folder, mode+".wav")));
                    var channels = (short)meter.Channels;
                    int rate=AudioSettings.outputSampleRate;
                    file.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); file.Write(36+n*2);
                    file.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); file.Write(16); file.Write((short)1);
                    file.Write(channels); file.Write(rate); file.Write(rate*channels*2); file.Write((short)(channels*2));
                    file.Write((short)16); file.Write(System.Text.Encoding.ASCII.GetBytes("data")); file.Write(n*2);
                    for(int i=0;i<n;++i) file.Write((short)(Mathf.Clamp(meter.SamplesBuffer[i],-1f,1f)*32767f));
                }
            }
        }
#endif
    }
}
