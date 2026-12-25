#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class NightShiftPilotPlayTests
    {
        private bool _initialAvailability;

        [SetUp]
        public void SaveAvailability() => _initialAvailability = MeridianShell.VariantShiftAvailable;

        [TearDown]
        public void RestoreAvailability() => MeridianShell.VariantShiftAvailable = _initialAvailability;
        [Test]
        public void ShotPulseIsAEnvelopeNotAStrobeAndAlertsAreNotShots()
        {
            Assert.That(NightShiftPilot.PulseEnvelope(0f,.58f),Is.Zero);
            Assert.That(NightShiftPilot.PulseEnvelope(.045f,.50f),Is.EqualTo(1f).Within(.0001f));
            Assert.That(NightShiftPilot.PulseEnvelope(.4f,.12f),Is.InRange(.35f,.60f));
            Assert.That(NightShiftPilot.PulseEnvelope(.58f,0f),Is.Zero);
            foreach(var cue in new[]{FieldCue.GuardFire,FieldCue.DroneFire,FieldCue.AuditorFire,FieldCue.EnforcerFire})
                Assert.That(NightShiftPilot.AudibleShot(cue),Is.True);
            foreach(var cue in new[]{FieldCue.GuardAlert,FieldCue.TrapWarn,FieldCue.Critical,FieldCue.AuditorMove})
                Assert.That(NightShiftPilot.AudibleShot(cue),Is.False);
        }

        [Test]
        public void RevealIsOccludedByRealGeometryButDoesNotTreatTriggerAsCover()
        {
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            var position=new Vector3(1500f,1500f,1500f);
            wall.transform.SetPositionAndRotation(position,Quaternion.identity);
            try
            {
                Physics.SyncTransforms();
                Assert.That(NightShiftPilot.ClearSight(position-Vector3.forward*3f,position+Vector3.forward*3f,1),Is.False);
                wall.GetComponent<Collider>().isTrigger=true;
                Physics.SyncTransforms();
                Assert.That(NightShiftPilot.ClearSight(position-Vector3.forward*3f,position+Vector3.forward*3f,1),Is.True);
            }
            finally { Object.DestroyImmediate(wall); }
        }

        [UnityTest]
        public IEnumerator RegularClockInDoesNotInstallNightSystems()
        {
            Assert.That(MeridianShell.VariantShiftAvailable, Is.False);
            yield return LoadShift(false);
            var route=Object.FindAnyObjectByType<SectorRoute>();
            Assert.That(route,Is.Not.Null);
            Assert.That(NightShiftPilot.IsOptedIn(route),Is.False);
            Assert.That(route.GetComponent<NightShiftPilot>(),Is.Null);
        }

        [UnityTest]
        public IEnumerator OptedInRuleStartsAtCombatNotWaitingAndUsesAcceptedPlayerShot()
        {
            MeridianShell.VariantShiftAvailable = true;
            yield return LoadShift(true);
            var route=Object.FindAnyObjectByType<SectorRoute>();
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            var player=director.ControlledPlayer;
            player.enabled=false;
            var pilot=route.GetComponent<NightShiftPilot>();
            Assert.That(NightShiftPilot.IsOptedIn(route),Is.True);
            Assert.That(pilot.Active,Is.False);
            Assert.That(pilot.AnnouncedRooms,Is.Zero);
            int depth=Enumerable.Range(1,route.RoomCount-1).First(i =>
                ShiftRuleSchedule.ForRoute(route,i,ShiftRule.NightShift).Rule==ShiftRule.NightShift);
            Assert.That(route.DebugTravelCampaign(depth,0),Is.True);
            float until=Time.realtimeSinceStartup+9f;
            while(route.Transferring && Time.realtimeSinceStartup<until)yield return null;
            Assert.That(route.Transferring,Is.False);
            Assert.That(route.RoomIndex,Is.EqualTo(depth));
            yield return null;
            Assert.That(route.Current.State,Is.EqualTo(EncounterState.Waiting));
            Assert.That(pilot.Active,Is.False);
            Assert.That(pilot.AnnouncedRooms,Is.Zero);
            var key=route.ActiveRoom.GetComponentsInChildren<Light>(true).Single(x=>x.name=="Overhead work lamp");
            float daylight=key.intensity;
            Assert.That(daylight,Is.Positive);
            var room=route.ActiveRoom.transform;
            player.PlaceAt(room.TransformPoint(new Vector3(0f,.89f,4.15f)),room.rotation);
            Physics.SyncTransforms();
            director.Advance(.024d,default);
            Assert.That(route.Current.State,Is.EqualTo(EncounterState.Active));
            yield return null;
            yield return null;
            Assert.That(pilot.Active,Is.True);
            Assert.That(pilot.AnnouncedRooms,Is.EqualTo(1));
            Assert.That(key.intensity,Is.LessThan(daylight));
            Assert.That(key.intensity,Is.GreaterThan(daylight*.50f));
            int magazine=route.Weapon.Magazine;
            director.Advance(.05d,new TemporalInput(default,default,false,false,true,default(TemporalSelection),fireHeld:true));
            yield return null;
            yield return null;
            Assert.That(route.Weapon.Magazine,Is.LessThan(magazine),"Only an accepted shot supplies the light.");
            Assert.That(pilot.LiveLamps,Is.Positive);
            Assert.That(pilot.AnnouncedRooms,Is.EqualTo(1));
            Assert.That(route.DebugClearRoom(),Is.True);
            yield return null;
            yield return null;
            Assert.That(pilot.Active,Is.False);
            Assert.That(pilot.LiveLamps,Is.Zero);
            Assert.That(pilot.AnnouncedRooms,Is.EqualTo(1));
        }

        private static IEnumerator LoadShift(bool night)
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.TitleScene);
            yield return null;
            var shell=Object.FindAnyObjectByType<MeridianShell>();
            Assert.That(shell,Is.Not.Null);
            shell.Choose(MeridianShell.NightShiftOption);
            Assert.That(shell.Selection, Is.EqualTo(night ? MeridianShell.NightShiftOption : 0),
                "A paused prototype cannot be reached through a stale menu index.");
            shell.Accept();
            float until=Time.realtimeSinceStartup+30f;
            while(shell && Time.realtimeSinceStartup<until)yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name,Is.EqualTo(MeridianShell.RunScene));
        }
    }
}
#endif
