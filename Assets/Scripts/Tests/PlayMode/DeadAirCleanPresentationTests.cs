#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class DeadAirCleanPresentationTests
    {
        private TemporalDirector _director;
        private SectorRoute _route;
        private PlaygroundPlayer _player;

        [UnitySetUp]
        public IEnumerator OpenStation()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
            Assert.That(_route.DebugTravelCampaign(_route.RoomCount - 1, 0), Is.True);
            while (_route.Transferring) yield return null;
            DeadAirWalkIn.FromRoomEntry(_director, _route, _player);
            Assert.That(_route.Current.DeadAir.Active, Is.True);
        }

        [UnityTest]
        public IEnumerator TheLongBeatgunUsesItsVisibleBarrelForCosmeticShotOrigin()
        {
            yield return null;
            yield return null;
            var gun = _player.WeaponView;
            var aim = _player.AimRay;
            var muzzle = gun.SampleBeatMuzzle(aim, _player.AimUp);
            Assert.That(muzzle.HasValue, Is.True);
            var offset = muzzle.Value - aim.origin;
            Assert.That(Vector3.Dot(offset, aim.direction), Is.GreaterThan(.1f));
            Assert.That(offset.magnitude, Is.LessThan(1.2f));
            Assert.That(Vector3.Cross(offset, aim.direction).magnitude, Is.GreaterThan(.009f), "Reject a fake origin on the eye's aim ray.");
            Assert.That(_player.AimRay.direction, Is.EqualTo(aim.direction));
        }
    }
}
#endif
