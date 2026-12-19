using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    public sealed class ShiftMusicJourney
    {
        [UnityTest]
        public IEnumerator TheSevenPartTransportKeepsItsPlaceAcrossLobbyGameplayAndPause()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.TitleScene);
            yield return null;
            var shell = Object.FindAnyObjectByType<MeridianShell>();
            var conductor = shell.Score.Conductor;
            var music = ShiftSettings.Music;
            var effects = ShiftSettings.Effects;
            try
            {
                ShiftSettings.Music = .76f;
                ShiftSettings.Effects = .4f;
                yield return WaitFor(conductor,ShiftMood.Lobby);
                Assert.That(conductor.Track(0).volume,Is.Positive);
                var voices = Enumerable.Range(0,ShiftArrangement.Layers).Select(i=>conductor.Track(i)).ToArray();
                foreach (var voice in voices)
                {
                    Assert.That(voice.clip,Is.Not.Null);
                    Assert.That(voice.loop,Is.True);
                    Assert.That(voice.ignoreListenerVolume,Is.True);
                    // Lockdown is an eight-bar ostinato. All other stems span 32 bars.
                    var bars = voice.clip.name == "Lockdown" ? 8 : 32;
                    Assert.That(voice.clip.samples,Is.EqualTo(voice.clip.frequency*2*bars).Within(2),voice.clip.name);
                    Assert.That(voice.pitch,Is.EqualTo(1f));
                }
                for (var i=1;i<=(int)ShiftCue.Reconciled;++i)
                    Assert.That(conductor.HasCue((ShiftCue)i),Is.True,((ShiftCue)i).ToString());
                var epoch = conductor.Elapsed;
                shell.Choose(3);
                shell.Accept();
                var deadline = Time.realtimeSinceStartup+25f;
                while (shell != null && Time.realtimeSinceStartup<deadline) yield return null;
                yield return null;
                shell = Object.FindAnyObjectByType<MeridianShell>();
                Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo(MeridianShell.RunScene));
                Assert.That(shell.Score.Conductor,Is.SameAs(conductor));
                Assert.That(Object.FindObjectsByType<ShiftConductor>(FindObjectsSortMode.None).Length,Is.EqualTo(1));
                Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length,Is.EqualTo(1));
                Assert.That(Object.FindAnyObjectByType<SectorRoute>().Orientation, Is.Not.Null);
                shell.DepartOrientation();
                deadline = Time.realtimeSinceStartup+25f;
                while (shell != null && Time.realtimeSinceStartup<deadline) yield return null;
                yield return null;
                shell = Object.FindAnyObjectByType<MeridianShell>();
                Assert.That(shell.Score.Conductor,Is.SameAs(conductor));
                var route=Object.FindAnyObjectByType<SectorRoute>();
                var player=Object.FindAnyObjectByType<PlaygroundPlayer>();
                var director=Object.FindAnyObjectByType<TemporalDirector>();
                player.enabled=false;
                yield return WaitFor(conductor,ShiftMood.Transit);
                Assert.That(conductor.Elapsed,Is.GreaterThan(epoch));
                player.PlaceAt(route.ActiveRoom.transform.TransformPoint(new Vector3(0,.87f,5.64f)),route.ActiveRoom.transform.rotation);
                Physics.SyncTransforms();
                director.Advance(TemporalTimeline.TickDuration,default);
                yield return WaitFor(conductor,ShiftMood.Contact);
                Assert.That(conductor.Track(1).volume, Is.Positive);
                shell.Cancel();
                Assert.That(shell.Page,Is.EqualTo(MeridianShell.Sheet.Paused));
                yield return new WaitForSecondsRealtime(.63f);
                Assert.That(conductor.Track(1).volume, Is.LessThan(.01f));
                Assert.That(conductor.Track(0).volume, Is.Positive);
                ShiftSettings.Music = 0;
                yield return new WaitForSecondsRealtime(.66f);
                foreach(var voice in voices) Assert.That(voice.volume,Is.LessThan(.001f));
                Assert.That(AudioListener.volume,Is.EqualTo(.4f).Within(.001f));
                ShiftSettings.Music = music;
                ShiftSettings.Effects = effects;
                shell.Accept();
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                for(int i=0;i<voices.Length;i++)
                    Assert.That(conductor.Track(i),Is.SameAs(voices[i]));
            }
            finally
            {
                ShiftSettings.Music = music;
                ShiftSettings.Effects = effects;
                if (shell != null && shell.Page==MeridianShell.Sheet.Paused) shell.Accept();
            }
        }

        private static IEnumerator WaitFor(ShiftConductor conductor, ShiftMood expected)
        {
            var deadline = Time.realtimeSinceStartup+5;
            while(conductor.Mix.Playing != expected && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            yield return null;
            Assert.That(conductor.Mix.Playing,Is.EqualTo(expected));
        }
    }
}
