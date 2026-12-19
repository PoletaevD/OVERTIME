using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Overtime.Tests
{
    // Drive the same approach used for the live capture with actual jump edges and
    // held input. No SetPosition, injected orientation, disabled AI or invulnerability.
    public sealed class ObservatoryJourneyTests
    {
        [UnityTest]
        public IEnumerator RunWallCornerCeilingReleaseKeepsWorldGazeAndReplaysTheRoll()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            var player=director.ControlledPlayer;
            var route=Object.FindAnyObjectByType<SectorRoute>();
            player.enabled=false;
            var room=route.DebugLibrary.Select((d,i)=>(d,i)).First(x=>x.d.Id=="observatory").i;
            Assert.That(route.DebugTravel(room,0), Is.True);
            var limit=Time.realtimeSinceStartup+5f;
            while(route.Transferring&&Time.realtimeSinceStartup<limit) yield return null;
            Assert.That(route.Transferring,Is.False);
            var motor=player.Motor;
            var camera=player.CameraRig;
            bool onWall=false;
            for (var i=0;i<126;i++)
            {
                float t=i/30f;
                float x=t<.42f||t>=3.97f ? 0:-1f;
                float z=t<.42f||t>=3.97f ? 0:t<2.85f?.10f:.06f;
                director.Advance(1d/30d,new TemporalInput(new Vector2(x,z),default,i==49,i>=49&&i<121,false,default(TemporalSelection)));
                onWall |= Vector3.Dot(motor.Up,Vector3.right)>.99f;
            }
            Assert.That(onWall,Is.True);
            Assert.That(Vector3.Dot(motor.Up,Vector3.down),Is.GreaterThan(.99f));
            camera.Look(new Vector2(-92f,397f));
            const double step=TemporalTimeline.TickDuration;
            var target=player.AimRay.direction;
            var maxError=0f;
            var worstEyeTravel=0f;
            var lastEye=player.AimRay.origin;
            int airborne=0;
            GravityCamera.Snapshot middle=default;
            for(int i=0;i<100;i++)
            {
                director.Advance(step,new TemporalInput(default,default,i==0,i<55,false,default(TemporalSelection)));
                var ray=player.AimRay;
                maxError=Mathf.Max(maxError,Vector3.Angle(target,ray.direction));
                worstEyeTravel=Mathf.Max(worstEyeTravel,Vector3.Distance(lastEye,ray.origin));
                lastEye=ray.origin;
                if (Vector3.Dot(motor.Up,Vector3.up)>.99f && ++airborne==12) middle=camera.Capture();
            }
            TestContext.WriteLine($"CEILING max gaze error {maxError:F2} deg, eye travel {worstEyeTravel:F3}m/tick, upright ticks {airborne}");
            Assert.That(airborne,Is.GreaterThan(40));
            Assert.That(maxError,Is.LessThan(.2f),"Releasing the ceiling should not aim back at the ceiling.");
            Assert.That(worstEyeTravel, Is.LessThan(.28f));
            Assert.That(middle.Transition, Is.InRange(.01f,.98f));
            camera.Restore(middle);
            var echo=camera.ReadArcPose(player.transform.position,middle);
            Assert.That(Vector3.Angle(target,echo.Aim.direction), Is.LessThan(.2f));
            Assert.That(Vector3.Angle(target,player.AimRay.direction),Is.LessThan(.2f));
            camera.AdvanceView((float)step);
            var replay=player.AimRay;
            camera.ResetView(Quaternion.identity);
            camera.Restore(middle);
            camera.AdvanceView((float)step);
            Assert.That(Vector3.Distance(replay.origin,player.AimRay.origin), Is.LessThan(.0001f));
            Assert.That(Vector3.Angle(replay.direction,player.AimRay.direction), Is.LessThan(.02f));
            camera.Look(Vector2.right*30f);
            Assert.That(Vector3.Angle(replay.direction,player.AimRay.direction), Is.GreaterThan(1f),"A live stick/mouse delta still works mid-roll.");
        }
    }
}
