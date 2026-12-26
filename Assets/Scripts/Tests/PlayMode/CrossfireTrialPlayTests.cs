#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    internal sealed class CrossfireTrialPlayTests
    {
        private TemporalDirector _director;
        private TemporalProjectileEmitter _pool;
        private CombatTarget[] _nodes;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/BH01 - Cross Index.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _director.ControlledPlayer.enabled = false;
            _pool = _director.WorldActors.OfType<TemporalProjectileEmitter>().Single();
            _nodes = _director.WorldActors.OfType<CombatTarget>().ToArray();
        }

        [Test]
        public void WarnsBeforeFirstBankAndRewindsHitsAndProjectileGeneration()
        {
            for (var i = 0; i < 250 && !_nodes[0].transform.Find("Charging tell").gameObject.activeSelf; i++) Step();
            Assert.That(_nodes[0].transform.Find("Charging tell").gameObject.activeSelf, Is.True);
            Assert.That(_nodes[2].transform.Find("Charging tell").gameObject.activeSelf, Is.False);
            Assert.That(_pool.Generation, Is.Zero);
            for (var i = 0; i < 125 && _pool.Generation == 0; i++) Step();
            Assert.That(_pool.Generation, Is.EqualTo(14));
            Assert.That(_pool.ActiveCount, Is.EqualTo(14));
            for (var i = 0; i < 12; i++) Step();
            var reset = new TemporalSelection();
            reset.Press(TemporalMode.Reset);
            for (var i = 0; i < 90 && _pool.Generation > 0; i++) Step(reset);
            Assert.That(_pool.Generation, Is.Zero, "A world rewind must remove launched bolts and rewind the bank clock");
            for (var i = 0; i < 125 && _pool.Generation == 0; i++) Step();
            Assert.That(_pool.Generation, Is.EqualTo(14));
        }

        [Test]
        public void KillingOneNodeHalvesItsBankAndTheOtherBankHasItsOwnTurn()
        {
            _nodes[0].Hit(_nodes[0].GetComponentInChildren<Collider>(), 1000f, true, out _);
            Assert.That(_nodes[0].Health.Alive, Is.False);
            for (var i = 0; i < 1000 && !_nodes[2].transform.Find("Charging tell").gameObject.activeSelf; i++) Step();
            Assert.That(_pool.Generation, Is.EqualTo(21));
            Assert.That(_pool.ActiveCount, Is.Zero, "The change of bank leaves a safe window, even at full lifetime");
            for (var i = 0; i < 125 && _pool.Generation == 21; i++) Step();
            Assert.That(_pool.Generation, Is.EqualTo(35));
            Assert.That(_director.ControlledPlayer.Combat.Health.Current, Is.EqualTo(_director.ControlledPlayer.Combat.Health.Maximum));
        }

        private void Step(TemporalSelection selection = default) =>
            _director.Advance(TemporalTimeline.TickDuration, new TemporalInput(default, default, false, false, false, selection));
    }
}
#endif
