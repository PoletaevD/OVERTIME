using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class VisorSwayTests
    {
        [UnityTest]
        public IEnumerator LivePeripheralReadoutsTurnInDepthWhileTheSightStaysRegistered()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var hud = Object.FindAnyObjectByType<PlaygroundHud>();
            var clock = Object.FindAnyObjectByType<TemporalDirector>();
            var player = clock.ControlledPlayer;
            player.enabled = false;
            player.Input.SendMessage("OnApplicationFocus", true);
            hud.ApplyReducedMotion(false);
            MeridianReadouts.Active.SelectDisplay(true);
            var view = player.WeaponView.GetComponentInParent<Camera>();
            var plane = view.transform.Find("Visor glass") as RectTransform;
            Assert.That(plane, Is.Not.Null, "The peripheral HUD needs a real perspective canvas on the weapon camera.");
            Assert.That(plane.GetComponent<Canvas>().renderMode, Is.EqualTo(RenderMode.WorldSpace));
            Assert.That(plane.GetComponent<Canvas>().worldCamera, Is.SameAs(view));
            foreach (var name in new[]{"Condition","Chrono reserve","Wallet","On issue","Magazine","Recordable time"})
                Assert.That(plane.Find("Peripheral/"+name), Is.Not.Null, name);
            var scope = (RectTransform)hud.transform.Find("Deadline Optical Sight");
            var warning = hud.transform.Find("Live indicators/Timed floor");
            Assert.That(warning, Is.Not.Null);
            var rest = scope.anchoredPosition;
            IEnumerator Drive(bool turn, bool aim, float seconds)
            {
                double end = Time.realtimeSinceStartupAsDouble + seconds;
                for (int i=0; i<seconds*TemporalTimeline.TicksPerSecond || Time.realtimeSinceStartupAsDouble < end; i++)
                {
                    clock.Advance(TemporalTimeline.TickDuration,new TemporalInput(default, turn ? Vector2.right*(3400f*Time.unscaledDeltaTime) : default,
                        false,false,false,default,aimHeld:aim));
                    yield return null;
                    Assert.That(scope.anchoredPosition, Is.EqualTo(rest));
                }
            }
            void SafeEdges()
            {
                foreach(var name in new[]{"Deck folio/Current deck","Condition","Wallet","Magazine"})
                {
                    var corners=new Vector3[4];
                    ((RectTransform)plane.Find("Peripheral/"+name)).GetWorldCorners(corners);
                    foreach(var corner in corners)
                    {
                        var p=view.WorldToViewportPoint(corner);
                        Assert.That(p.x, Is.InRange(.006f,.994f),name);
                        Assert.That(p.y, Is.InRange(.006f,.994f),name);
                        Assert.That(p.z, Is.GreaterThan(view.nearClipPlane));
                    }
                }
            }
            // Optional real Game-view proof; no image files are written in ordinary test runs.
            IEnumerator Capture(string state)
            {
                if (!System.IO.File.Exists("Temp/H02-capture.flag")) yield break;
                yield return new WaitForEndOfFrame();
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                try { System.IO.File.WriteAllBytes("Temp/H02-"+state+".png",shot.EncodeToPNG()); }
                finally { Object.Destroy(shot); }
            }
            yield return Drive(false,false,.4f);
            yield return Capture("idle");
            float Yaw() => Mathf.Abs(Mathf.DeltaAngle(0f,plane.localEulerAngles.y));
            yield return Drive(true,false,.45f);
            float hip = Yaw();
            yield return Capture("turn");
            Assert.That(hip, Is.GreaterThan(1.2f), "Design feedback: the visor should visibly tilt in perspective.");
            SafeEdges();
            yield return Drive(true,true,.45f);
            Assert.That(Yaw(),Is.LessThan(hip*.85f));
            yield return Capture("ads");
            yield return Drive(false,false,.4f);
            for (int tick=0; tick<48; tick++)
            {
                clock.Advance(TemporalTimeline.TickDuration,new TemporalInput(Vector2.up,default,tick==10,tick<20,tick==15,default,
                    fireHeld:tick==15,reloadPressed:tick==23));
                yield return null;
                if(tick==15) yield return Capture("jump-shot");
                SafeEdges();
                if(tick==45) yield return Capture("reload");
            }
            MeridianReadouts.Active.SelectDisplay(false);
            Assert.That(hud.transform.Find("Live indicators/Recordable time"), Is.Not.Null);
            hud.ApplyReducedMotion(true);
            yield return Drive(true,false,.25f);
            Assert.That(Quaternion.Angle(plane.localRotation,Quaternion.identity),Is.LessThan(.01f));
        }
    }
}
