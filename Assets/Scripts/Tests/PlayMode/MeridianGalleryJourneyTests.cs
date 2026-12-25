using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class MeridianGalleryJourneyTests
    {
        private TemporalDirector _director;
        private SectorRoute _route;
        private PlaygroundPlayer _player;
        private CapsuleCollider _capsule;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync(MeridianShell.RunScene);
            yield return null;
            _route = Object.FindAnyObjectByType<SectorRoute>();
            _director = Object.FindAnyObjectByType<TemporalDirector>();
            _player = _director.ControlledPlayer;
            _player.enabled = false;
            _director.ExecutorTestInvulnerable = true;
            _capsule = _director.PlayerCapsule;
        }

        [UnityTest]
        public IEnumerator AtriumBrokenPaneAndFormerReturnRemainImpassableOnFootAndInTheAir()
        {
            yield return Atrium();
            var room = _route.ActiveRoom;
            var gallery = room.GetComponentInChildren<MeridianGallery>();
            Assert.That(gallery, Is.Not.Null);
            var pane = room.GetComponentsInChildren<MeridianFracture>().Single(p => p.IsServicePane);
            var glass = pane.GetComponentsInChildren<BoxCollider>(true).Single(c => c.name == "Intact foil");
            var up = room.transform.up;
            var outward = -room.transform.right;
            var towardReturn = room.transform.forward;
            var heading = Quaternion.LookRotation(outward, up);
            _player.PlaceAt(gallery.World(-1.65f,.89f,gallery.EntryDepth), heading);
            Tick(15);
            Assert.That(_player.Motor.Grounded, Is.True);

            float FromInnerEdge() => Vector3.Dot(_player.transform.position-gallery.World(0,.89f,gallery.EntryDepth),outward);
            float TowardHatch() => Vector3.Dot(_player.transform.position-gallery.World(0,.89f,gallery.ReturnDepth),towardReturn);
            var fins=gallery.GetComponentsInChildren<BoxCollider>().Where(c=>c.name=="Permanent safety fin").ToArray();
            Assert.That(fins,Has.Length.EqualTo(22));

            // A real motor approach must respect intact glass before the break.
            Tick(55,Vector2.up);
            Assert.That(FromInnerEdge(),Is.InRange(-.75f,-.1f),"Walk the ordinary motor into the intact pane first.");
            for(int i=0;i<80 && FromInnerEdge()>-1.6f;i++)Tick(1,Vector2.down);
            Tick(22);
            Assert.That(_player.Motor.Grounded, Is.True, "Settle before jumping into the new path.");
            var settled = _player.transform.position;
            _director.DamageTarget(pane,glass,250f,out _);
            Assert.That(pane.State.Broken,Is.True);
            bool jumped = false;
            var farthest=float.NegativeInfinity;
            for(int i=0;i<100;i++)
            {
                Tick(1,Vector2.up,default,i==0);
                jumped |= !_player.Motor.Grounded && Vector3.Dot(_player.transform.position-settled,up)>.17f;
                farthest=Mathf.Max(farthest,FromInnerEdge());
            }
            Assert.That(jumped, Is.True,$"Expected a real jump edge and rising capsule while crossing the aperture: {settled} → {_player.transform.position}, grounded={_player.Motor.Grounded}.");
            Assert.That(farthest,Is.InRange(-.49f,.12f),"A real forward jump must reach but never cross the visible fixed grille.");
            for(int i=0;i<90 && !_player.Motor.Grounded;i++) Tick(1);
            Assert.That(_player.Motor.Grounded,Is.True);
            // Approximate sideways entry from the former return opening. No pane here,
            // so this also exercises the grille independently of the destructible state.
            _player.PlaceAt(gallery.World(-1.65f,.89f,gallery.ReturnDepth),heading);
            Tick(15);
            Assert.That(Mathf.Abs(TowardHatch()),Is.LessThan(.1f));
            Tick(90,Vector2.up);
            Assert.That(FromInnerEdge(),Is.InRange(-.50f,.12f));
            var beforeMount=_player.transform.position;
            for (int i=0;i<110;i++)
                _director.Advance(TemporalTimeline.TickDuration,new TemporalInput(Vector2.up,default,i==0,true,false,default(TemporalSelection)));
            Assert.That(FromInnerEdge(),Is.LessThan(.12f),"Gravity alignment or wall-running must not open the former hatch.");
            Assert.That(fins.All(fin=>fin.enabled),Is.True);
            // Physical alignment may change the motor basis, but the center always
            // remains on the room side and no grille geometry is animated.
            Assert.That(Vector3.Distance(beforeMount,_player.transform.position),Is.LessThan(4f));
            AssertNoSolidOverlap(room);
        }

        [UnityTest]
        public IEnumerator RecallAndOverrideDoNotChangeThePermanentBarrier()
        {
            yield return Atrium();
            var pane = _route.ActiveRoom.GetComponentsInChildren<MeridianFracture>().Single(p => p.IsServicePane);
            var glass = pane.GetComponentsInChildren<BoxCollider>(true).Single(c => c.name == "Intact foil");
            var gallery=_route.ActiveRoom.GetComponentInChildren<MeridianGallery>();
            var guards=gallery.GetComponentsInChildren<BoxCollider>().Where(c=>c.name=="Permanent safety fin").ToArray();
            var anchors=guards.Select(c=>c.transform.position).ToArray();
            var up=_route.ActiveRoom.transform.up;
            var outward=-_route.ActiveRoom.transform.right;
            var inner=gallery.World(0,.89f,gallery.EntryDepth);
            var heading=Quaternion.LookRotation(outward,up);
            float Cross()=>Vector3.Dot(_player.transform.position-inner,outward);
            _player.PlaceAt(gallery.World(-2.35f,.89f,gallery.EntryDepth),heading);
            Tick(170);
            Assert.That(glass.gameObject.activeInHierarchy&&glass.enabled,Is.True);
            _director.Advance(.05d,new TemporalInput(default,default,false,false,true,default(TemporalSelection)));
            for(int i=0;i<30&&!pane.State.Broken;i++)Tick(1);
            Assert.That(pane.State.Broken,Is.True,"The ordinary weapon hits the laminate before the steel grille.");
            Tick(130,Vector2.up);
            Assert.That(Cross(),Is.LessThan(.12f));
            var recall=new TemporalSelection();
            recall.Press(TemporalMode.Recall);
            Tick(44,default,recall);
            Assert.That(_director.Mode,Is.EqualTo(TemporalMode.Recall));
            Assert.That(pane.State.Broken,Is.True,"Player-only rewind cannot restore the window.");
            Tick(70,Vector2.up);
            var worldMode=new TemporalSelection();
            worldMode.Press(TemporalMode.Override);
            _director.Energy.Recharge();
            var reversed=false;
            for(int i=0;i<100 && pane.State.Broken;i++)
            {
                _director.Advance(.03d,new TemporalInput(Vector2.up,default,false,false,false,worldMode));
                reversed|=_director.Mode==TemporalMode.Override;
                Assert.That(Cross(),Is.LessThan(.12f),"Override cannot bypass the safety bars.");
            }
            Assert.That(reversed,Is.True,"World rewind did not enter.");
            Assert.That(pane.State.Broken,Is.False,"World rewind restores the laminate.");
            Tick(95,Vector2.down);
            Assert.That(Cross(),Is.LessThan(-.85f),"The player can retreat to the room on the same side of the window.");
            Assert.That(guards.Select(c=>c.transform.position),Is.EqualTo(anchors));
            Assert.That(guards.All(c=>c.enabled),Is.True);
            Assert.That(glass.gameObject.activeInHierarchy && glass.enabled, Is.True);
            AssertNoSolidOverlap(_route.ActiveRoom);
        }

        [UnityTest]
        public IEnumerator AnnexWithoutAnApertureDoesNotSpawnTheFloatingOpticalScreen()
        {
            Assert.That(_route.DebugTravelCampaign(13,0),Is.True);
            yield return Arrive();
            Assert.That(_route.CurrentNode.Deck,Is.EqualTo(2));
            var room=_route.ActiveRoom;
            Assert.That(room.GetComponentInChildren<MeridianGallery>(),Is.Null);
            var actors=room.GetComponentsInChildren<MeridianFracture>(true);
            Assert.That(actors.Select(a=>a.name),Is.EqualTo(new[]{"Sacrificial wall enamel"}),
                "Keep the opaque impact prop but do not synthesize glass without a fitted opening.");
            Assert.That(room.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Optical service screen"),Is.False);
            AssertNoSolidOverlap(room);
        }

        private IEnumerator Atrium()
        {
            var definition = _route.DebugLibrary.Single(room=>room.Id=="atrium");
            var node = new RouteNode(1400,2,definition,0,RoomReward.None,1);
            // Use the ordinary room transfer and attach flow, but choose the fixture
            // deliberately instead of making placement depend on a random run seed.
            typeof(SectorRoute).GetMethod("BeginTransfer",BindingFlags.NonPublic|BindingFlags.Instance)
                .Invoke(_route,new object[] { node, 1 });
            yield return Arrive();
        }

        private IEnumerator Arrive()
        {
            var deadline=Time.realtimeSinceStartup+9f;
            while(_route.Transferring&&Time.realtimeSinceStartup<deadline)
            {
                _director.Advance(.05d,default);
                yield return null;
            }
            Assert.That(_route.Transferring,Is.False);
        }

        private void Tick(int ticks,Vector2 move=default,TemporalSelection selection=default,bool jump=false)
        {
            for(int i=0;i<ticks;i++)
                _director.Advance(TemporalTimeline.TickDuration,new TemporalInput(move,default,jump&&i==0,false,false,selection));
        }

        private void AssertNoSolidOverlap(RoomRuntime room)
        {
            Physics.SyncTransforms();
            foreach(var solid in room.GetComponentsInChildren<Collider>())
            {
                if(!solid.enabled || solid.isTrigger || solid==_capsule) continue;
                if((Physics.DefaultRaycastLayers & (1<<solid.gameObject.layer)) == 0) continue;
                if(!Physics.ComputePenetration(_capsule,_capsule.transform.position,_capsule.transform.rotation,
                    solid,solid.transform.position,solid.transform.rotation,out _,out var depth)) continue;
                Assert.That(depth,Is.LessThan(.09f),solid.name);
            }
        }
    }
}
