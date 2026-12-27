#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overtime.Tests
{
    public sealed class MagneticLaunchPlayTests
    {
        private TemporalProjectileEmitter _pool;
        private SecurityEnemy _target;
        private Ray _nearMiss;

        [UnitySetUp]
        public IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Security Route Stage 05A.1");
            yield return null;
            var route = Object.FindAnyObjectByType<SectorRoute>();
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var director = Object.FindAnyObjectByType<TemporalDirector>();
            player.enabled = false;
            director.SetRewardSelection(false);
            if (route.Current.State == EncounterState.Waiting)
            {
                var bounds = route.Current.CombatZone.bounds;
                player.PlaceAt(new Vector3(bounds.center.x, .89f, bounds.min.z + .55f), Quaternion.identity);
                director.Advance(.05d, default);
            }
            route.Current.DebugReleaseAll();
            _pool = director.PlayerProjectiles;
            _target = route.Current.Enemies.First(enemy => enemy.Kind == SecurityEnemyKind.Guard);
            _target.ConfigureFieldOrder(FieldOrder.Standard);
            _target.SetEncounterReady(true);
            // Campaign guards may spawn with an ablative shield; these fixtures measure body health.
            if (_target.EscalationShield>0f)
                ((ICombatDamageable)_target).Hit(_target.MagneticBody,1000f,true,out _);
            Assert.That(_target.EscalationShield,Is.Zero);
            foreach (var actor in route.Current.Enemies)
            {
                if (actor == _target) continue;
                actor.transform.position = new Vector3(30f, 130f, 24f);
            }

            _target.PlaceDeployment(new Pose(new Vector3(2f, 130f, 14f), Quaternion.identity));
            Physics.SyncTransforms();
            var body = _target.Body.bounds;
            _nearMiss = new Ray(body.center - new Vector3(body.extents.x + .16f, 0f, 11f), Vector3.forward);
        }

        [Test]
        public void EachPelletFollowsAnEarlyContinuousArcAndReplaysIt()
        {
            var ray = new Ray(_nearMiss.origin - Vector3.right * 2f, Vector3.forward);
            Launch(ray, 3);
            var start = Position(0);
            var side = _target.Body.bounds.center.x-start.x;
            Assert.That(_pool.TryReadFlight(0, out var initial, out _, out _), Is.True);
            Assert.That(Vector3.Angle(initial.direction,ray.direction), Is.LessThan(.01f), "No instant launch snap.");
            for (int i=0;i<11;i++) _pool.Simulate(1f/120f);
            var quarter = Position(0);
            Assert.That((quarter.x-start.x)/side, Is.InRange(.09f,.24f), $"Actual quarter point: {quarter-start}");
            for (int slot=1;slot<3;slot++)
                Assert.That(Vector3.Distance(Position(slot),quarter), Is.LessThan(.001f), "Identical pellet lanes use identical arcs.");
            _pool.Capture(2);
            for (int i=0;i<11;i++) _pool.Simulate(1f/120f);
            var middle = Position(0);
            Assert.That((middle.x-start.x)/side, Is.InRange(.39f,.64f));
            Assert.That(middle.x-quarter.x, Is.GreaterThan((quarter.x-start.x)*1.3f), "Path is curved, not a straight redirected shot.");
            _pool.Restore(2);
            for (int i=0;i<11;i++) _pool.Simulate(1f/120f);
            Assert.That(Vector3.Distance(Position(0),middle), Is.LessThan(.0001f));
            var hp = _target.Health.PreciseCurrent;
            for (int i=0;i<28;i++) _pool.Simulate(1f/120f);
            Assert.That(_target.Health.PreciseCurrent, Is.LessThan(hp), "A physical body contact, not a visual-only bend.");
        }

        private Vector3 Position(int slot)
        {
            Assert.That(_pool.TryReadFlight(slot, out var ray, out _, out _), Is.True);
            return ray.origin;
        }

        [Test]
        public void DirectAimWideMissOutsideReachAndSolidCoverRetainTheirMeaning()
        {
            var body = _target.Body.bounds;
            var direct = new Ray(_nearMiss.origin, (body.center - _nearMiss.origin).normalized);
            Launch(direct);
            Assert.That(_pool.ReadMagneticBend(0), Is.Zero, "A directly aimed shot retains its actual hit zone.");
            _pool.ClearProjectiles();
            Launch(new Ray(body.center-new Vector3(6f,0f,4f), Vector3.forward));
            Assert.That(_pool.ReadMagneticBend(0), Is.Zero, "Far outside any magnetic cone.");
            _pool.ClearProjectiles();
            Launch(new Ray(body.center-new Vector3(1f,0f,16f), Vector3.forward));
            Assert.That(_pool.ReadMagneticBend(0), Is.Zero, "Tier I still has a finite 15m reach.");
            _pool.ClearProjectiles();
            Launch(_nearMiss, range:6f);
            Assert.That(_pool.ReadMagneticBend(0), Is.Zero, "The shot cannot spend range it doesn't have.");
            _pool.ClearProjectiles();

            var wall = new GameObject("Magnetic cover witness");
            wall.transform.position = (_nearMiss.origin + body.center) * .5f;
            var cover = wall.AddComponent<BoxCollider>();
            cover.size = new Vector3(5f, 4f, .22f);
            Physics.SyncTransforms();
            try
            {
                Launch(_nearMiss);
                Assert.That(_pool.ReadMagneticBend(0), Is.Zero, "No attraction through cover.");
                _pool.ClearProjectiles();
                cover.enabled = false;
                Physics.SyncTransforms();
                Launch(_nearMiss);
                Assert.That(_pool.ReadMagneticBend(0), Is.Positive);
                cover.enabled = true;
                Physics.SyncTransforms();
                var hp = _target.Health.PreciseCurrent;
                for (int i=0;i<60;i++) _pool.Simulate(1f/120f);
                Assert.That(_target.Health.PreciseCurrent, Is.EqualTo(hp), "Late cover blocks the actual curved projectile too.");
            }
            finally { Object.DestroyImmediate(wall); }
        }

        [Test]
        public void TorsoAttractionAndAimedHeadshotUseActualHumanoidZones()
        {
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            var region=HitRegion.None;
            director.DamageConfirmed+=(actor,_,damage,_,_)=>{ if (ReferenceEquals(actor,_target)) region=damage.Region; };
            Launch(new Ray(_nearMiss.origin-Vector3.right,Vector3.forward));
            for(int i=0;i<60;i++) _pool.Simulate(1f/120f);
            Assert.That(region,Is.EqualTo(HitRegion.Body));
            _pool.ClearProjectiles();
            region=HitRegion.None;
            var head=_target.GetComponentsInChildren<Collider>().Single(c=>c.name=="Shot: Head");
            var ray=new Ray(head.bounds.center-Vector3.forward*3f,Vector3.forward);
            Launch(ray);
            Assert.That(_pool.ReadMagneticBend(0),Is.Zero);
            for(int i=0;i<20;i++) _pool.Simulate(1f/120f);
            Assert.That(region,Is.EqualTo(HitRegion.Head),"The modifier doesn't turn an intentional head hit into a body hit.");
        }

        [TestCase("ARC-00 Directive", 1)]
        [TestCase("ARC-01 Compliance", 2)]
        [TestCase("ARC-03 Deadline", 3)]
        [TestCase("ARC-06 Restructuring", 1)]
        [TestCase("ARC-07 Chain of Command", 3)]
        [TestCase("ARC-09 Severance", 2)]
        [TestCase("ARC-13 Overtime", 3)]
        [TestCase("Severance MkII", 1)]
        [TestCase("ARC-02 Termination", 2)]
        [TestCase("ARC-04 Micromanagement", 3)]
        public void EquippedWeaponsFireVisibleEarlyBendsWithTheSameDamageTradeoff(string name, int rank)
        {
            var def = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/"+name+".asset") ??
                UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Resources/ARC Armory/"+name+".asset");
            Assert.That(def, Is.Not.Null);
            var player = Object.FindAnyObjectByType<PlaygroundPlayer>();
            var gun = player.Combat.Weapon;
            var item = new WeaponInstance(-909,def,WeaponRarity.Epic,
                new WeaponAffix(WeaponModifier.MagneticRounds,1f,(WeaponModTier)(rank-1)));
            gun.DebugEquipInstance(item);
            var body=_target.Body.bounds;
            // Deliberately outside the old 20/22.5/25° rim. Do not aim directly at the guard.
            var ray=new Ray(body.center-new Vector3(5f,0f,8f),Vector3.forward);
            for (var tick=0;tick<150 && _pool.ActiveCount==0;tick++)
                gun.Simulate(TemporalTimeline.TickDuration,tick==0,false,true,ray,Vector3.up,_pool,
                    fireHeld:def.Type==WeaponType.Charged && tick<90,presentation:player.WeaponView);
            var echo=def.Id==WeaponId.Overtime;
            Assert.That(_pool.ActiveCount,Is.EqualTo(def.Tuning.Pellets+(echo?1:0)));
            var start=Position(0);
            for(int i=0;i<def.Tuning.Pellets;i++)
            {
                Assert.That(_pool.ReadMagneticBend(i),Is.Positive,name+" pellet "+i);
                Assert.That(_pool.TryReadProjectile(i,out _,out _,out var damage,out _),Is.True);
                Assert.That(damage,Is.EqualTo(gun.DamageFor(gun.ActiveSlot)*.85f*(echo?ArcProfile.EchoPrimary:1f)).Within(.0001f));
            }
            Assert.That(_pool.TryReadFlight(0,out _,out var speed,out _),Is.True);
            _pool.Simulate(2f/speed);
            _pool.SimulateArc(2f/speed);
            Assert.That(Position(0).x-start.x,Is.GreaterThan(.3f),"Already curved in the first quarter.");
            var hp=_target.Health.PreciseCurrent;
            for(int i=0;i<220;i++) { _pool.Simulate(1f/120f); _pool.SimulateArc(1f/120f); }
            Assert.That(_target.Health.PreciseCurrent,Is.LessThan(hp));
        }

        [Test]
        public void RenderedTrailBendsBeforeHalfRangeAndTheShootersColliderIsIgnored()
        {
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            var player=director.ControlledPlayer;
            var ray=new Ray(_nearMiss.origin-Vector3.right*4.85f,Vector3.forward);
            player.PlaceAt(ray.origin,Quaternion.identity);
            // Put a second collider belonging to the shooter directly in the physical swept path.
            var ownerPiece=new GameObject("Owner collider witness");
            ownerPiece.transform.SetParent(director.PlayerCapsule.transform,false);
            ownerPiece.transform.position=ray.origin+Vector3.forward;
            ownerPiece.AddComponent<SphereCollider>().radius=.35f;
            Physics.SyncTransforms();
            try
            {
                Launch(ray);
                var start=Position(0);
                for (int i=0;i<18;i++) _pool.Simulate(1f/120f);
                _pool.Present(director.WorldTimeline,TemporalMode.Normal,true);
                var line=_pool.transform.Find("Player Projectile 01").GetComponent<LineRenderer>();
                Assert.That(line.enabled,Is.True);
                var trace=new Vector3[line.positionCount];
                line.GetPositions(trace);
                Assert.That(trace.Length,Is.GreaterThan(2));
                var chord=trace[trace.Length-1]-trace[0];
                var bow=Vector3.Cross(trace[trace.Length/2]-trace[0],chord.normalized).magnitude;
                Assert.That(bow,Is.GreaterThan(.025f), "Check the visible ribbon, not just the proxy position.");
                Assert.That(Vector3.Distance(line.transform.position,Position(0)),Is.LessThan(.01f));
                Assert.That(Position(0).z-start.z,Is.GreaterThan(4f));
                for (int i=0;i<10;i++) _pool.Simulate(1f/120f);
                _pool.Present(director.WorldTimeline,TemporalMode.Normal,true);
                Assert.That(Vector3.Distance(line.GetPosition(0),line.GetPosition(line.positionCount-1)),Is.GreaterThan(5f),
                    "Keep enough of the long bend visible together, rather than a short straight-looking streak.");
            }
            finally { Object.DestroyImmediate(ownerPiece); }
        }

        [Test]
        public void CloseMissRequiresTheModifierAndARealContact()
        {
            var body=_target.Body.bounds;
            var ray=new Ray(body.center-new Vector3(body.extents.x+.112f,0f,3.25f),Vector3.forward);
            var hp=_target.Health.PreciseCurrent;
            Launch(ray,guidance:0f);
            for (int i=0;i<20;i++) _pool.Simulate(1f/120f);
            Assert.That(_target.Health.PreciseCurrent,Is.EqualTo(hp));
            _pool.ClearProjectiles();
            Launch(ray);
            Assert.That(_pool.TryReadFlight(0,out var initial,out _,out _),Is.True);
            Assert.That(Vector3.Angle(ray.direction,initial.direction),Is.LessThan(.01f));
            for (int i=0;i<20;i++) _pool.Simulate(1f/120f);
            Assert.That(_target.Health.PreciseCurrent,Is.LessThan(hp));
        }

        [Test]
        public void MovingGuardTakesAPhysicalHitFromTheAnticipatedBodyArc()
        {
            var clock=Object.FindAnyObjectByType<TemporalDirector>().WorldTimeline;
            if (clock.AtStart) clock.RecordNext();
            var home=_target.transform.position;
            var travel=Vector3.right*.025f;
            _target.transform.position=home-travel;
            _target.Capture(clock.Slot(clock.Cursor-1));
            _target.transform.position=home;
            _target.Capture(clock.Slot(clock.Cursor));
            Physics.SyncTransforms();
            Launch(new Ray(_nearMiss.origin-Vector3.right*1.1f,Vector3.forward));
            Assert.That(_pool.ReadMagneticBend(0),Is.Positive);
            var hp=_target.Health.PreciseCurrent;
            for(int i=0;i<50;i++)
            {
                _target.transform.position+=travel;
                Physics.SyncTransforms();
                _pool.Simulate(1f/120f);
            }
            Assert.That(_target.Health.PreciseCurrent,Is.LessThan(hp),
                "The guard moved more than a metre after launch; only a physical contact counts.");
        }

        [Test]
        public void SplitterMagneticBranchesAcquireFromTheirOwnLaunchDirections()
        {
            var profile = new ProjectileBallistics(WeaponId.Directive, 1, 0, 0, 0, 0, 0, 0, 0,
                splitDistance: 2f, magneticGuidance: 1f, magneticTier: WeaponModTier.II);
            var ray = new Ray(_target.Body.bounds.center - Vector3.forward * 10, Vector3.forward);
            Assert.That(_pool.TryLaunchVolley(ray, Vector3.up, Vector3.zero, 30f, 1f, 20f, .02f, 20f,
                Physics.DefaultRaycastLayers, false, false, profile, 1, 0, 0, 0), Is.True);
            Assert.That(_pool.ReadMagneticBend(0), Is.Zero, "Direct shot keeps the original aim.");
            for (int i = 0; i < 30 && _pool.ActiveCount < 3; ++i) _pool.Simulate(1f / 120f);
            for (int i = 1; i < 3; ++i)
            {
                Assert.That(_pool.ReadMagneticBend(i), Is.Positive, "Each off-axis fork can use its own guidance.");
                Assert.That(_pool.TryReadProjectile(i, out _, out _, out var damage, out _), Is.True);
                Assert.That(damage, Is.EqualTo(20f * TemporalProjectileEmitter.SmartAmmoDamage * .55f).Within(.0001f),
                    "The launch discount is not charged a second time.");
            }
        }


        [TestCase(5f)]
        [TestCase(12f)]
        public void EquippedShotgunKeepsDistinctLanesIntoTheTorso(float depth)
        {
            var def=UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Settings/Weapons/ARC-02 Termination.asset");
            var gun=Object.FindAnyObjectByType<PlaygroundPlayer>().Combat.Weapon;
            gun.DebugEquipInstance(new WeaponInstance(-909,def,WeaponRarity.Epic,
                new WeaponAffix(WeaponModifier.MagneticRounds,1f,WeaponModTier.I)));
            var torso=_target.MagneticBody.bounds;
            var ray=new Ray(torso.center-new Vector3(depth*.36f,0f,depth),Vector3.forward);
            Object.FindAnyObjectByType<PlaygroundPlayer>().PlaceAt(ray.origin-Vector3.up*.7f,Quaternion.identity);
            for (int tick=0;tick<150 && _pool.ActiveCount==0;tick++)
                gun.Simulate(TemporalTimeline.TickDuration,tick==0,false,true,ray,Vector3.up,_pool);
            var count=def.Tuning.Pellets;
            Assert.That(_pool.ActiveCount,Is.EqualTo(count));
            var director=Object.FindAnyObjectByType<TemporalDirector>();
            var ends=new Vector3[count];
            var hp=_target.Health.PreciseCurrent;
            for (int i=0;i<800 && _pool.ActiveCount>0;i++)
            {
                if(i==Mathf.RoundToInt(depth*.62f/def.Tuning.Speed*1000f))
                {
                    _pool.Present(director.WorldTimeline,TemporalMode.Normal,true);
                    var line=_pool.transform.Find("Player Projectile 01").GetComponent<LineRenderer>();
                    Assert.That(line.enabled,Is.True);
                    var heads=Enumerable.Range(0,count).Select(Position).ToArray();
                    Assert.That(heads.Max(p=>p.y)-heads.Min(p=>p.y),Is.GreaterThan(depth*.055f),
                        "Pellets must stay apart mid-flight too, not converge and fan out again.");
                    var tail=Vector3.Distance(line.GetPosition(0),line.GetPosition(line.positionCount-1));
                    Assert.That(tail,Is.LessThan(2.2f),"A magnetic shotgun should keep short, readable pellet trails.");
                }
                for (int j=0;j<count;j++)
                    if (_pool.TryReadFlight(j,out var flight,out _,out _)) ends[j]=flight.origin;
                _pool.Simulate(1f/1000f);
            }
            Assert.That(_target.Health.PreciseCurrent,Is.LessThan(hp));
            var width=ends.Max(p=>p.x)-ends.Min(p=>p.x);
            var height=ends.Max(p=>p.y)-ends.Min(p=>p.y);
            TestContext.WriteLine($"At {depth}m, impact footprint {width:F3} x {height:F3}m");
            Assert.That(height,Is.GreaterThan(torso.size.y*.32f),"The eight lanes must not pinch into one centre point.");
            Assert.That(width,Is.GreaterThan(torso.size.x*.32f));
        }

        [TestCase(false,1)]
        [TestCase(true,1)]
        [TestCase(false,8)]
        public void MagneticBankAcquiresOnlyAfterReflectionAndDoesNotChargeDamageTwice(bool covered,int pellets)
        {
            // The guard is outside the initial forward cone; the angled wall exposes it on the return flight.
            var body=_target.MagneticBody.bounds.center;
            var bank=body-new Vector3(7f,0f,1.4f);
            var wall=new GameObject("Angled bank witness");
            wall.transform.SetPositionAndRotation(bank,Quaternion.LookRotation((Vector3.right-Vector3.forward).normalized));
            wall.AddComponent<BoxCollider>().size=new Vector3(3f,3f,.05f);
            var cover=new GameObject("Return cover");
            cover.transform.position=Vector3.Lerp(bank,body,.55f);
            cover.AddComponent<BoxCollider>().size=new Vector3(.1f,4f,5f);
            cover.SetActive(covered);
            Physics.SyncTransforms();
            try
            {
                var ray=new Ray(bank-Vector3.forward*3f,Vector3.forward);
                var profile=new ProjectileBallistics(WeaponId.Directive,1,1,0f,.8f,0f,0f,0f,0f,magneticGuidance:1f);
                Assert.That(_pool.TryLaunchVolley(ray,Vector3.up,Vector3.zero,30f,1f,20f,.02f,10f,
                    Physics.DefaultRaycastLayers,false,false,profile,pellets,pellets>1 ? 5f : 0f,0,0),Is.True);
                Assert.That(_pool.ReadMagneticBend(0),Is.Zero);
                var hp=_target.Health.PreciseCurrent;
                var hits=0;
                Object.FindAnyObjectByType<TemporalDirector>().DamageConfirmed+=
                    (actor,_,damage,_,_)=>{ if(ReferenceEquals(actor,_target) && damage.Amount>0) hits++; };
                for(int i=0;i<32;i++) _pool.Simulate(1f/240f);
                if (covered)
                {
                    Assert.That(_pool.ReadMagneticBend(0),Is.Zero,"No guidance through cover after a bank.");
                    for(int i=0;i<100;i++) _pool.Simulate(1f/240f);
                    Assert.That(_target.Health.PreciseCurrent,Is.EqualTo(hp));
                    return;
                }
                Assert.That(_pool.ReadMagneticBend(0),Is.Positive,"Fresh magnetic arc after the bank.");
                Assert.That(_pool.TryReadProjectile(0,out _,out var remaining,out var outgoing,out _),Is.True);
                Assert.That(outgoing,Is.EqualTo(10f*.85f*.8f).Within(.0001f),"Only the bank retention applies to the already-discounted shot.");
                Assert.That(remaining,Is.Zero);
                if (pellets>1)
                {
                    Assert.That(Enumerable.Range(0,pellets).Count(j=>_pool.ReadMagneticBend(j)>0f),Is.GreaterThan(1));
                    var heads=Enumerable.Range(0,pellets).Select(Position).ToArray();
                    Assert.That(heads.Max(p=>p.y)-heads.Min(p=>p.y),Is.GreaterThan(.1f),"Reflected volley still fans out.");
                }
                _pool.Capture(2);
                for(int i=0;i<12;i++) _pool.Simulate(1f/240f);
                var onArc=Position(0);
                _pool.Restore(2);
                for(int i=0;i<12;i++) _pool.Simulate(1f/240f);
                Assert.That(Vector3.Distance(onArc,Position(0)),Is.LessThan(.0001f));
                for(int i=0;i<100;i++) _pool.Simulate(1f/240f);
                Assert.That(_target.Health.PreciseCurrent,Is.LessThan(hp));
                if(pellets==1) Assert.That(hits,Is.EqualTo(1),"One physical impact on the guard after replaying the bank.");
            }
            finally { Object.DestroyImmediate(cover); Object.DestroyImmediate(wall); }
        }

        private void Launch(Ray ray, int pellets = 1, float range = 30f, float guidance = 1f)
        {
            var profile = new ProjectileBallistics(WeaponId.Directive, 1, 0, 0f, 0f, 0f, 0f, 0f, 0f,
                magneticGuidance: guidance);
            Assert.That(_pool.TryLaunchVolley(ray, Vector3.up, Vector3.zero, 30f, 1f, range, .02f, 14f,
                Physics.DefaultRaycastLayers, false, false, profile, pellets, 0f, 0f, 0f), Is.True);
        }
    }
}
#endif
