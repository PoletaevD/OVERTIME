#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class ExecutorRhythmTests
    {
        private const double Step = TemporalTimeline.TickDuration;
        private ExecutorBossController _boss;
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private ExecutorTuning _tuning;
        private bool _initialPanelShedding;

        [UnitySetUp]
        public IEnumerator OpenChamber()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Boss_Executor_Test.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            _boss = Object.FindAnyObjectByType<SectorRoute>().Current.Boss;
            _tuning = _boss.Tuning;
            _initialPanelShedding = _tuning.EnableArenaPanelShedding;
            _player.enabled = false;
            _player.CameraRig.ReducedMotion = true;
            _director.ExecutorTestInvulnerable = true;
            Place(0f);
            _director.Advance(0d, default);
            Advance(_boss.Tuning.ActivationTime + .12f);
        }

        [TearDown]
        public void RestorePanelTuning()
        {
            if (_tuning != null) _tuning.EnableArenaPanelShedding = _initialPanelShedding;
        }

        [Test]
        public void CalibrationFloorHasOneMutedFinishAndKeepsTheOriginalGravitySurface()
        {
            var arena = _boss.Arena;
            var floor = arena.transform.Find("Architecture/Continuous gravity envelope/Deck");
            var tile = arena.transform.Find("Architecture/Porcelain, graphite and containment rails/Conductive Deck Tile");
            Assert.That(floor, Is.Not.Null);
            Assert.That(tile, Is.Not.Null);
            var original = floor.GetComponent<MeshCollider>().sharedMesh;
            var finish = floor.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(original.name, Is.EqualTo("Deck"));
            Assert.That(finish, Is.Not.SameAs(original));
            Assert.That(finish.bounds, Is.EqualTo(original.bounds));
            Assert.That(finish.vertexCount, Is.EqualTo(original.vertexCount));
            Assert.That(finish.GetIndexCount(0), Is.EqualTo(original.GetIndexCount(0)));

            var mapId = Shader.PropertyToID("_BaseMap");
            var baseId = Shader.PropertyToID("_BaseColor");
            var property = new MaterialPropertyBlock();
            floor.GetComponent<MeshRenderer>().GetPropertyBlock(property);
            var texture = property.GetTexture(mapId);
            Assert.That(texture, Is.Not.Null);
            tile.GetComponent<MeshRenderer>().GetPropertyBlock(property);
            Assert.That(property.GetTexture(mapId), Is.SameAs(texture));

            // SetColor/GetColor round-trips via the project's active color space.
            // Compare exact values after the same conversion, not to raw sRGB literals.
            var reference = new MaterialPropertyBlock();
            reference.SetColor(baseId, new Color(.52f, .55f, .57f));
            var panelColor = reference.GetColor(baseId);
            var tileCount = 0;
            foreach (Transform child in arena.Center)
            {
                if (child.name != "Deck service panel") continue;
                child.GetComponent<MeshRenderer>().GetPropertyBlock(property);
                Assert.That(property.GetColor(baseId), Is.EqualTo(panelColor));
                Assert.That(property.GetTexture(mapId), Is.Null);
                Assert.That(child.GetComponent<MeshCollider>(), Is.Null);
                tileCount++;
            }
            Assert.That(tileCount, Is.EqualTo(ExecutorWallPanels.HorizontalSegments));

            for (var y = 0; y < 512; y += 13)
            for (var x = 0; x < 512; x += 17)
            {
                var shade = ExecutorClockworks.CalibrationPigment(x, y, 512);
                Assert.That(shade, Is.EqualTo(ExecutorClockworks.CalibrationPigment(x, y, 512)));
                Assert.That(shade.r, Is.InRange(214, 252));
                Assert.That(shade.b - shade.r, Is.EqualTo(3));
                Assert.That(shade.a, Is.EqualTo(255));
            }
        }


        [Test]
        public void NonChargeAttacksKeepTheirWarningAndSpendLessTimeInExecution()
        {
            Enter(ExecutorPhase.Overdrive);
            var attacks = new[]
            {
                (ExecutorAttack.LaserSweep, .44f, 1.64f), (ExecutorAttack.RadialBarrage, .36f, 2.04f),
                (ExecutorAttack.GravityShockwave, .40f, 1.42f), (ExecutorAttack.EnergyBombardment, .34f, 1.90f),
                (ExecutorAttack.MechanicalPursuit, .09f, 1.31f), (ExecutorAttack.CrushingLeap, .48f, .83f),
                (ExecutorAttack.ChainLeap, .48f, .78f), (ExecutorAttack.OverdriveBarrage, .37f, 2.08f)
            };
            foreach (var (attack, tell, originalExecution) in attacks)
            {
                _boss.DebugForce(attack);
                Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Telegraph), attack.ToString());
                Assert.That(_boss.State.Duration, Is.EqualTo(tell).Within(.001f));
                Advance(.05f);
                if (attack == ExecutorAttack.EnergyBombardment)
                    Assert.That(_boss.Vfx.transform.Find("Bomb strike indicator").GetComponent<MeshRenderer>().enabled, Is.True);
                for (var i = 0; i < 180 && _boss.State.Stage != ExecutorStage.Execution; i++)
                    _director.Advance(Step, default);
                Assert.That(_boss.State.Stage, Is.EqualTo(ExecutorStage.Execution), attack.ToString());
                Assert.That(_boss.State.Duration, Is.EqualTo(originalExecution / 1.5f).Within(.005f), attack.ToString());
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FinalRollProvidesARealCounterWindow(bool twin)
        {
            Enter(ExecutorPhase.Pursuit);
            var attack = twin ? ExecutorAttack.MultiCharge : ExecutorAttack.RollingCharge;
            _boss.DebugForce(attack);
            _director.Advance(Step, default);
            var lane = _boss.Vfx.transform.Find("Charge lane");
            Assert.That(lane.GetComponent<MeshRenderer>().enabled, Is.True);
            Assert.That(Vector3.Dot(lane.up, _boss.Arena.Center.up), Is.GreaterThan(.99f));
            var ticks = 0;
            var checkedAim = false;
            var settings = _boss.Tuning.Settings(attack);
            for (var i = 0; i < 1200 && _boss.State.Attack == attack; i++)
            {
                var frame = _boss.State;
                if ((frame.OpenNodes & ExecutorNodes.Core) != 0)
                {
                    Assert.That(frame.Stage, Is.EqualTo(ExecutorStage.Recovery));
                    Assert.That(frame.Motion.Part, Is.EqualTo(settings.Count - 1));
                    ticks++;
                    if (!checkedAim)
                    {
                        var facing = frame.Heading * frame.Aim * Vector3.forward;
                        var toward = Vector3.ProjectOnPlane(_boss.Target - frame.Position, frame.SupportNormal).normalized;
                        Assert.That(Vector3.Dot(facing, toward), Is.GreaterThan(.96f));
                        Assert.That(_boss.Rig.Nodes[0].enabled, Is.True);
                        checkedAim = true;
                    }
                }
                _director.Advance(Step, default);
            }
            Assert.That(ticks * Step, Is.EqualTo(settings.Recovery + _boss.Tuning.CleanDodgeBonus).Within(.035d));
        }

        [Test]
        public void WindingBackAChargeClosesTheCoreAndRewindsTheChamberClock()
        {
            Enter(ExecutorPhase.Pursuit);
            _boss.DebugForce(ExecutorAttack.RollingCharge);
            var clockHand = _boss.Arena.Center.Find("EX-01 - second hand");
            for (var i = 0; i < 700 && _boss.State.OpenNodes == ExecutorNodes.None; i++) _director.Advance(Step, default);
            Assert.That(_boss.State.OpenNodes, Is.EqualTo(ExecutorNodes.Core));
            var angle = clockHand.localRotation;
            var time = _boss.State.Clock;
            Advance(.18f, TemporalMode.Override);
            Assert.That(_boss.State.OpenNodes, Is.EqualTo(ExecutorNodes.None));
            var elapsed = time - _boss.State.Clock;
            Assert.That(elapsed, Is.GreaterThan(.10f));
            var degrees = Vector3.SignedAngle(angle * Vector3.forward, clockHand.localRotation * Vector3.forward, Vector3.up);
            Assert.That(degrees, Is.EqualTo(6f * elapsed).Within(.035f));
            Advance(elapsed + .08f);
            Assert.That(_boss.State.OpenNodes, Is.EqualTo(ExecutorNodes.Core));
        }

        [Test]
        public void ADirectLeapDoesNotBillTwiceForItsOwnShockFront()
        {
            Enter(ExecutorPhase.Overdrive);
            _director.ExecutorTestInvulnerable = false;
            _boss.DebugForce(ExecutorAttack.CrushingLeap);
            var before = _player.Combat.Health.Current;
            for (var i = 0; i < 380 && _boss.State.Stage != ExecutorStage.Recovery; i++) _director.Advance(Step, default);
            Advance(.25f);
            var waves = _boss.State.Waves;
            Assert.That(_boss.Wavefield.At(ref waves, 0).Active, Is.True);
            Assert.That(_boss.Wavefield.At(ref waves, 0).Hit, Is.True);
            Assert.That(before - _player.Combat.Health.Current, Is.EqualTo(_boss.Tuning.Settings(ExecutorAttack.CrushingLeap).Damage));
        }

        [Test]
        public void RouteInlaysOnlyMarkTheElevenPermanentFullHeightColumns()
        {
            _tuning.EnableArenaPanelShedding = true;
            var panels = _boss.Arena.WallPanels;
            var count = 0;
            var state = new ExecutorWallPanels.State();
            for (var i = 0; i < 12000; i++) panels.Advance(ref state, _boss, ExecutorPhase.Overdrive, (float)Step);
            for (var i = 0; i < ExecutorArena.Sides; i++)
            {
                if (!panels.IsContinuousColumn(i)) continue;
                count++;
                for (var row = 0; row < 3; row++)
                {
                    var target = _boss.Arena.Center.TransformPoint(_boss.Arena.WallVertex(i, 0f, 2.56f + row * 4.93f, .89f));
                    Assert.That(panels.TryHazard(state, target, out _), Is.False);
                }
            }
            Assert.That(count, Is.EqualTo(11));
        }

        private void Enter(ExecutorPhase phase)
        {
            _boss.DebugPhase(phase);
            Advance(_boss.Tuning.TransitionTime + .025f);
            Place(0f);
        }

        private void Place(float x)
        {
            var center = _boss.Arena.Center;
            _player.PlaceAt(center.position - center.forward * 10f + center.up * .89f + center.right * x, center.rotation);
            Physics.SyncTransforms();
        }

        private void Advance(float seconds, TemporalMode mode = TemporalMode.Normal)
        {
            var selection = new TemporalSelection();
            selection.Press(mode);
            var input = new TemporalInput(default, default, false, false, false, selection);
            for (var i = 0; i < Mathf.RoundToInt(seconds / (float)Step); i++) _director.Advance(Step, input);
        }
    }
}
#endif
