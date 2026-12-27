using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace Overtime.Tests
{
    internal sealed class TemporalGradePlayTests
    {
        [UnityTest] public IEnumerator ForumRetargetsFromTheRenderedLook()=>Exercise(1);
        [UnityTest] public IEnumerator DispatchRetargetsWithReducedMotion()=>Exercise(2);

        private IEnumerator Exercise(int deck)
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var route=Object.FindAnyObjectByType<SectorRoute>();
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            var player=director.ControlledPlayer;
            player.enabled=false;
            director.ExecutorTestInvulnerable=true;
            Assert.That(route.DebugTravelProgramme(deck,deck==1?0:2,82741),Is.True);
            float limit=Time.realtimeSinceStartup+30f;
            while(route.Transferring && Time.realtimeSinceStartup<limit){director.Advance(.05,default);yield return null;}
            Assert.That(route.Transferring,Is.False);
            var room=route.ActiveRoom.transform;
            player.PlaceAt(room.TransformPoint(deck==1?new Vector3(-3,.89f,5):new Vector3(8,.9f,7)),
                Quaternion.LookRotation(room.TransformDirection(deck==1?new Vector3(.2f,.055f,1):new Vector3(.49f,.07f,1)),room.up));
            Physics.SyncTransforms();

            var effects=Object.FindAnyObjectByType<TemporalEffects>();
            const BindingFlags priv=BindingFlags.Instance|BindingFlags.NonPublic;
            var readouts=MeridianReadouts.Active;
            readouts.SelectDisplay(true);
            T Readout<T>(string name)=>(T)typeof(MeridianReadouts).GetField(name,priv).GetValue(readouts);
            var modeLabel=Readout<TMP_Text>("_mode");
            var powerIcons=Readout<UnityEngine.UI.RawImage[]>("_sigil");
            var chronoReserve=Readout<ChronoReserveArc>("_reserveArc");
            float ScreenY(RectTransform rect,Vector2 point)
            {
                var canvas=rect.GetComponentInParent<Canvas>();
                return RectTransformUtility.WorldToScreenPoint(
                    canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,rect.TransformPoint(point)).y;
            }
            var vol=typeof(TemporalEffects).GetField("_volume",priv).GetValue(effects);
            var vt=vol.GetType();
            float Weight()=>(float)vt.GetField("weight").GetValue(vol);
            var profile=vt.GetProperty("profile").GetValue(vol);
            var parts=((IEnumerable)profile.GetType().GetField("components").GetValue(profile)).Cast<object>().ToArray();
            Assert.That(parts.Any(p=>p.GetType().Name=="MotionBlur" || p.GetType().Name=="DepthOfField"),Is.False);
            var split=parts.SingleOrDefault(p=>p.GetType().Name=="SplitToning");
            Assert.That(split,Is.Not.Null,"Use a separate shadow/highlight overlay, not a replacement room LUT or tint flash.");
            var field=split.GetType().GetField("shadows").GetValue(split);
            Color Shadow()=>(Color)field.GetType().GetProperty("value").GetValue(field);
            var input=Object.FindAnyObjectByType<PlaygroundInput>();
            var actions=(InputActionAsset)typeof(PlaygroundInput).GetField("_instance",priv).GetValue(input);
            var pad=InputSystem.AddDevice<Gamepad>();
            bool oldReduced=ShiftSettings.ReduceMotion;
            var lockMode=Cursor.lockState;bool visible=Cursor.visible;
            bool capture=File.Exists("Temp/MeridianTimeCapture.flag");
            const string dir="Builds/Forum-QA/V05c";
            IEnumerator Photo(string title)
            {
                if(!capture)yield break;
                yield return new WaitForEndOfFrame();
                var pic=ScreenCapture.CaptureScreenshotAsTexture();
                try{Directory.CreateDirectory(dir);File.WriteAllBytes($"{dir}/{deck}-{title}.png",pic.EncodeToPNG());}
                finally{Object.Destroy(pic);}
            }
            try
            {
                ShiftSettings.ReduceMotion=deck==2;
                actions.devices=new InputDevice[]{pad};
                typeof(PlaygroundInput).GetMethod("OnApplicationFocus",priv).Invoke(input,new object[]{true});
                IEnumerator Frame(GamepadState state,TemporalMode expect)
                {
                    InputState.Change(pad,state,InputUpdateType.Dynamic);
                    input.Poll();
                    director.Advance(.003,new TemporalInput(default,default,false,false,false,input.TakeTemporalSelection()));
                    Assert.That(director.Mode,Is.EqualTo(expect),"Real bound pad action must reach the director.");
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(.8f);
                yield return Photo("00-normal");
                // Entry can seal history on the first presented frame. Record after that boundary.
                for(int i=0;i<100;i++)director.Advance(.02,default);
                Assert.That(route.InPassage,Is.False);
                Assert.That(director.WorldTimeline.AtStart,Is.False,"Room must contain real rewind history.");
                InputState.Change(pad,new GamepadState{leftStick=new Vector2(.6f,0)},InputUpdateType.Dynamic);input.Poll();
                InputState.Change(pad,new GamepadState(),InputUpdateType.Dynamic);input.Poll();
                var colors=new System.Collections.Generic.List<Vector3>();
                var buttons=new[]{GamepadButton.LeftShoulder,GamepadButton.DpadRight,GamepadButton.DpadUp,GamepadButton.RightShoulder};
                var names=new[]{"RESET","WORLD","SELF","SLOW"};
                for(int n=0;n<4;n++)
                {
                    var mode=(TemporalMode)(n+1);
                    var state=new GamepadState().WithButton(buttons[n]);
                    var previous=Shadow();float previousWeight=Weight();
                    // A change of input must not rewrite this very frame's rendered grade.
                    InputState.Change(pad,state,InputUpdateType.Dynamic);input.Poll();
                    var selection=input.TakeTemporalSelection();
                    Assert.That(selection.Held & (1 << (int)mode),Is.Not.Zero,"Bound action must have received the press.");
                    director.Advance(.003,new TemporalInput(default,default,false,false,false,selection));
                    Assert.That(director.Mode,Is.EqualTo(mode),"Live encounter must permit the ability.");
                    Assert.That(Shadow(),Is.EqualTo(previous));Assert.That(Weight(),Is.EqualTo(previousWeight));
                    float elapsed=0f;
                    do{yield return Frame(state,mode);elapsed+=Mathf.Min(.04f,Time.unscaledDeltaTime);}while(elapsed<.09f);
                    if(n==0){Assert.That(Weight(),Is.InRange(.01f,.75f));yield return Photo("01-entry");}
                    do{yield return Frame(state,mode);elapsed+=Mathf.Min(.04f,Time.unscaledDeltaTime);}while(elapsed<.65f);
                    var c=Shadow();var rgb=new Vector3(c.r,c.g,c.b);
                    Assert.That(colors.All(other=>Vector3.Distance(other,rgb)>.12f),Is.True,"Held modes must remain visually distinct.");
                    colors.Add(rgb);
                    Assert.That(modeLabel.text,Does.StartWith(names[n]));
                    modeLabel.ForceMeshUpdate();
                    float labelBottom=ScreenY(modeLabel.rectTransform,modeLabel.textBounds.min);
                    var iconsAndReserve=powerIcons.Select(icon=>icon.rectTransform).Append(chronoReserve.rectTransform);
                    foreach(var rect in iconsAndReserve)
                        Assert.That(labelBottom,Is.GreaterThan(Mathf.Max(
                            ScreenY(rect,new Vector2(rect.rect.xMin,rect.rect.yMax)),
                            ScreenY(rect,rect.rect.max))),$"{mode} status must read above {rect.name}.");
                    yield return Photo($"{n+2:D2}-{mode}");
                }
                yield return Frame(default,TemporalMode.Normal);
                Assert.That(Weight(),Is.Positive,"Releasing fades rather than cutting.");
                yield return new WaitForSecondsRealtime(.09f);yield return Photo("06-release");
                for(int i=0;i<200 && Weight()>0;i++)yield return null;
                Assert.That(Weight(),Is.Zero);yield return Photo("07-restored");
            }
            finally
            {
                ShiftSettings.ReduceMotion=oldReduced;actions.devices=null;
                if(pad.added)InputSystem.RemoveDevice(pad);
                Cursor.lockState=lockMode;Cursor.visible=visible;
            }
        }
    }
}
