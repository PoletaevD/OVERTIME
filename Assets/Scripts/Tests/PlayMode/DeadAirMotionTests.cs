#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirMotionTests
    {
        private GameObject _root;
        private DeadAirMotion _motion;
        private Transform _body, _wrist, _elbow, _shoulder, _disc, _needle, _beatTarget;
        private Renderer[] _displays;
        private Renderer[] _covered;

        [SetUp]
        public void BuildArtLikeRig()
        {
            _root = new GameObject("DeadAirBoss");
            _body = Child(_root.transform, "BodyRoot", Vector3.zero);
            var main = Child(_body, "CRT_Cathode", new Vector3(0f,.12f,-.26f));
            var face = Child(main, "ScreenPivot", new Vector3(0f,.01f,-.62f));
            _beatTarget = Child(face, "BeatTarget", new Vector3(0f,0f,-.093f));
            Child(face, "FrontAnchor", new Vector3(0f,0f,-1f));
            _displays = new Renderer[3];
            _covered = new Renderer[2];
            _displays[0] = Glass(face, "CRT_Active");
            var suffix = new[] { "L", "R", "Header", "Basement" };
            for (var i = 0; i < suffix.Length; i++)
            {
                var parent = Child(_body, "CRT_" + suffix[i], new Vector3((i-1.5f)*.7f,.06f,-.14f));
                var glass = Child(parent, "CRT_" + suffix[i] + "_GlassPivot", new Vector3(0f,0f,-.1f));
                var draw = Glass(glass, "CRT_" + suffix[i] + "_Raster");
                if (i < 2) _displays[i+1] = draw;
                else _covered[i - 2] = draw;
            }

            for (var i = 0; i < 2; i++)
            {
                var hand = i == 0 ? "L" : "R";
                var side = i == 0 ? -1f : 1f;
                var deck = Child(_body, "Deck_" + hand, new Vector3(side*2.08f,-.90f,-.91f));
                var disc = Child(deck, "Turntable_" + hand, new Vector3(0f,.25f,0f));
                var needle = Child(deck, "Needle_" + hand, new Vector3(side*.33f,.301f,.29f));
                var shoulder = Child(_body, "Shoulder_" + hand, new Vector3(side*1.53f,-.19f,.02f));
                var elbow = Child(shoulder, "Elbow_" + hand, new Vector3(side*.44f,.38f,-.25f));
                var wrist = Child(elbow, "Wrist_" + hand, new Vector3(side*.45f,-.42f,-.53f));
                if (i != 0) continue;
                _shoulder = shoulder;
                _elbow = elbow;
                _wrist = wrist;
                _disc = disc;
                _needle = needle;
            }
            _motion = _root.AddComponent<DeadAirMotion>();
            _motion.Bind(_root.transform);
        }

        [TearDown]
        public void DestroyRig() => Object.DestroyImmediate(_root);

        [Test]
        public void BodyHandsTonearmAndVinylChangeOnDspBeatsAndNeverAccumulate()
        {
            Assert.That(_motion.DeckCount, Is.EqualTo(2));
            Read(DeadAirPhase.Carrier,.23d);
            var initial = Pose();
            var hit = _beatTarget.position;
            Read(DeadAirPhase.Carrier,.74d);
            var mixed = Pose();
            Assert.That(Vector3.Distance(_beatTarget.position, hit), Is.GreaterThan(.03f));
            for (var i = 0; i < initial.Length; i++)
                Assert.That(Quaternion.Angle(initial[i],mixed[i]), Is.GreaterThan(.4f), "Every authored joint used by the mix can visibly move: " + i);
            Read(DeadAirPhase.Blackout,4.27d);
            Read(DeadAirPhase.Carrier,.23d);
            for (var i = 0; i < initial.Length; i++)
                Assert.That(Quaternion.Angle(initial[i], Pose()[i]), Is.LessThan(.08f), "Pose is a pure DSP sample, including after a jump in time.");
        }

        [Test]
        public void ScratchCanReverseTheVinylWithoutMovingTheAuthoritativeTempo()
        {
            var seconds = DeadAirBeatGrid.SecondsPerBeat(DeadAirPhase.Blackout);
            var rates = new float[166];
            for (var i = 0; i < rates.Length; i++)
            {
                var a = i * .023f;
                var b = a + .023f;
                var previous = DeadAirMotion.DeckAngle(a, (float)seconds*a, true, DeadAirPhase.Blackout,0,false);
                var next = DeadAirMotion.DeckAngle(b, (float)seconds*b, true, DeadAirPhase.Blackout,0,false);
                rates[i] = Mathf.DeltaAngle(previous,next);
            }
            Assert.That(rates.Min(), Is.LessThan(-1f));
            Assert.That(rates.Max(), Is.GreaterThan(2.4f));
            Assert.That(DeadAirBeatGrid.SamplesPerBeat(DeadAirPhase.Blackout), Is.Positive);
        }

        [Test]
        public void ArmsStayWithinAuthoredLinkLengthsAndFrozenPlayheadReplays()
        {
            var upper = Vector3.Distance(_shoulder.position,_elbow.position);
            var lower = Vector3.Distance(_elbow.position,_wrist.position);
            var grid = new DeadAirBeatGrid(24d);
            for (var p = 1; p <= 3; p++)
                for (var i = 0; i < 24; i++)
                {
                    Read((DeadAirPhase)p,.11d+i*.17d,i%4);
                    Assert.That(Vector3.Distance(_shoulder.position,_elbow.position), Is.EqualTo(upper).Within(.0007f));
                    Assert.That(Vector3.Distance(_elbow.position,_wrist.position), Is.EqualTo(lower).Within(.0007f));
                }
            grid.Freeze(26.25d);
            Read(DeadAirPhase.Reprise,grid.Seconds(26.25d),2);
            var frozen = Pose();
            Read(DeadAirPhase.Reprise,grid.Seconds(74d),2);
            Assert.That(Quaternion.Angle(frozen[0],_body.rotation), Is.LessThan(.08f));
            Assert.That(Quaternion.Angle(frozen[4],_disc.rotation), Is.LessThan(.08f));
        }

        [Test]
        public void AllCrtChannelsAreIndependentAndPhaseThreeRebuildsInStemOrder()
        {
            Assert.That(_motion.DisplayCount, Is.EqualTo(3), "Only the eye and two side displays carry a signal.");
            var material = _displays[0].sharedMaterial;
            Assert.That(material.shader.name, Is.EqualTo("MERIDIAN/Dead Air Phosphor"));
            var block = new MaterialPropertyBlock();
            for (var p = 1; p <= 3; p++)
            for (var stems = 0; stems <= 3; stems++)
            {
                Read((DeadAirPhase)p,.23d,stems,true,silent:p==2 && stems==1);
                for (var i = 0; i < _displays.Length; i++)
                {
                    Assert.That(_displays[i].sharedMaterial, Is.SameAs(material), "Preserve one shared shader; channel cues live in property blocks.");
                    _displays[i].GetPropertyBlock(block);
                    Assert.That(block.GetFloat("_DAChannel"), Is.EqualTo(i));
                    Assert.That(block.GetVector("_DAFrame").x, Is.EqualTo(p));
                    Assert.That(block.GetVector("_DAFrame").y, Is.EqualTo(stems));
                    if (p == 3) Assert.That(block.GetVector("_DAAim").w, Is.EqualTo(stems/3f).Within(.0001f));
                }
                Assert.That(block.GetVector("_DASignal").y, Is.EqualTo(p==2 && stems==1 ? 1f : 0f));
                Assert.That(block.GetVector("_DAAim").z, Is.EqualTo(1f));
            }
        }

        [Test]
        public void OldFiveCrtModelLeavesTheExtraTwoDarkAndTheProductionThreeNeedNoExtraBindings()
        {
            var block = new MaterialPropertyBlock();
            Read(DeadAirPhase.Reprise,4d,3);
            foreach (var cover in _covered)
            {
                cover.GetPropertyBlock(block);
                Assert.That(block.GetFloat("_DAChannel"), Is.EqualTo(5f));
                Assert.That(block.GetVector("_DAFrame"), Is.EqualTo(Vector4.zero), "The older two lenses do not receive rhythmic signals.");
            }

            var clean = new GameObject("V3 without upper and lower ports");
            try
            {
                var body = Child(clean.transform, "BodyRoot", Vector3.zero);
                Glass(body,"CRT_Active");
                Glass(body,"CRT_L_Raster");
                Glass(body,"CRT_R_Raster");
                var v3 = clean.AddComponent<DeadAirMotion>();
                v3.Bind(clean.transform);
                Assert.That(v3.DisplayCount, Is.EqualTo(3));
                v3.Present(DeadAirPhase.Blackout,3d,.6f,false,false,0,new Vector3(1,1,-7),false,0f);
            }
            finally
            {
                Object.DestroyImmediate(clean);
            }
        }

        [Test]
        public void BridgeBowsAndRidesTheDeskThenFinishesAtTheActualIncomingDownbeat()
        {
            const float length = DeadAirMotion.BridgeLength;
            var listener = Vector3.forward * -6f;
            _motion.Present(DeadAirPhase.Carrier,12d,0f,false,false,0,listener,false,0f);
            var baseline = Pose();
            _motion.Present(DeadAirPhase.Carrier,12d,0f,false,false,0,listener,false,0f,0f,DeadAirPhase.Blackout);
            var initial = Pose();
            for (var i = 0; i < initial.Length; i++)
                Assert.That(Quaternion.Angle(baseline[i],initial[i]), Is.LessThan(.08f));

            var originalY = _body.localPosition.y;
            _motion.Present(DeadAirPhase.Carrier,12d+length*.5f,.8f,false,false,0,listener,false,0f,.5f,DeadAirPhase.Blackout);
            Assert.That(_motion.BridgeProgress, Is.EqualTo(.5f));
            Assert.That(_body.localPosition.y, Is.LessThan(originalY-.27f));
            Assert.That(Quaternion.Angle(initial[3],_wrist.rotation), Is.GreaterThan(6f));
            Assert.That(_motion.Gaze.y, Is.LessThan(-.25f));

            var block = new MaterialPropertyBlock();
            foreach (var draw in _displays)
            {
                draw.GetPropertyBlock(block);
                var bridge = block.GetVector("_DABridge");
                Assert.That(bridge.x, Is.EqualTo(.5f));
                Assert.That(bridge.y, Is.EqualTo((float)DeadAirPhase.Blackout));
                Assert.That(bridge.z, Is.EqualTo(1f).Within(.0001f));
            }

            var relay = Pose();
            _motion.Present(DeadAirPhase.Carrier,12d+length*.5f,.8f,false,false,0,listener,false,0f,.5f,DeadAirPhase.Blackout);
            Assert.That(Quaternion.Angle(relay[3],_wrist.rotation), Is.LessThan(.08f), "Same authoritative time has the same paused pose.");
            _motion.Present(DeadAirPhase.Carrier,12d+length,0f,false,false,0,listener,false,0f,1f,DeadAirPhase.Blackout);
            var arrived = Pose();
            var downbeat = _body.localPosition;
            Read(DeadAirPhase.Blackout,0d);
            Assert.That(_body.localPosition, Is.EqualTo(downbeat));
            for (var i = 0; i < arrived.Length; i++)
                Assert.That(Quaternion.Angle(arrived[i],Pose()[i]), Is.LessThan(.08f));
            _displays[0].GetPropertyBlock(block);
            Assert.That(block.GetVector("_DABridge"), Is.EqualTo(Vector4.zero), "Do not retain a previous transition on the new phase.");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VinylBrakesToARealRestDuringTheBridgeAndDoesNotSnapAtEitherEnd(bool left)
        {
            const float fromBeat = 24f;
            var from = (float)DeadAirBeatGrid.Time((long)fromBeat, DeadAirPhase.Carrier);
            const float length = DeadAirMotion.BridgeLength;
            float Angle(float t) => DeadAirMotion.BridgeDeckAngle(DeadAirPhase.Carrier,DeadAirPhase.Blackout,
                from + length * t,t,left,0,false);
            var opening = DeadAirMotion.DeckAngle(fromBeat,from,left,DeadAirPhase.Carrier,0,false);
            var arrived = DeadAirMotion.DeckAngle(0f,0f,left,DeadAirPhase.Blackout,0,false);
            Assert.That(Mathf.DeltaAngle(Angle(0f),opening), Is.EqualTo(0f).Within(.001f));
            Assert.That(Mathf.DeltaAngle(Angle(1f),arrived), Is.EqualTo(0f).Within(.001f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(Angle(.53f),Angle(.57f))), Is.LessThan(.001f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(Angle(0f),Angle(.1f))), Is.GreaterThan(6f));
        }

        [Test]
        public void EyeTracksBothAxesWithoutTurningTheHitTargetIntoAPhysicsObject()
        {
            _motion.Present(DeadAirPhase.Carrier,.73d,.46f,true,false,0,new Vector3(-3,-2,-6),false,0);
            var low = _motion.Gaze;
            var target = _beatTarget.position;
            _motion.Present(DeadAirPhase.Carrier,.73d,.46f,true,false,0,new Vector3(3,3,-6),false,0);
            var high = _motion.Gaze;
            Assert.That(high.x-low.x, Is.GreaterThan(.30f));
            Assert.That(high.y-low.y, Is.GreaterThan(.25f));
            Assert.That(_beatTarget.position, Is.EqualTo(target));
            Assert.That(_root.GetComponentsInChildren<Collider>().Length, Is.Zero);
        }

        private void Read(DeadAirPhase phase, double elapsed, int stems = 0, bool quiet = false, bool silent = false)
        {
            var t = (float)(elapsed/DeadAirBeatGrid.SecondsPerBeat(phase));
            _motion.Present(phase, elapsed, Mathf.Repeat(t,1f), true, silent, stems, Vector3.forward * -6f, quiet, 0f);
        }

        private Quaternion[] Pose() => new[] { _body.rotation,_shoulder.rotation,_elbow.rotation,_wrist.rotation,_disc.rotation,_needle.rotation };
        private static Renderer Glass(Transform parent, string name) => Child(parent,name,Vector3.zero).gameObject.AddComponent<MeshRenderer>();
        private static Transform Child(Transform parent, string name, Vector3 local)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent,false);
            child.localPosition = local;
            return child;
        }
    }
}
#endif
