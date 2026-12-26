using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One world-time actor per active room. Shards are a collision-swept presentation:
    // no Rigidbody, collider, enemy hitbox, loot, controller or game-clock particle.
    [DisallowMultipleComponent]
    internal sealed class TemporalDestructionRoom : TemporalActor
    {
        internal const int Capacity = 32;
        internal const int MaxBurstPerTick = 10;
        private const int MaxSections = 64;
        private const int NoSection = -1;
        private const int FlightTicksPerSecond = TemporalTimeline.TicksPerSecond/2;
        private const float ViewDistance = 32f;
        private const float MaxSweepSpeed = 11f;
        private const int ChipCooldownTicks = 10;
        private const int MaxBlastSections = 12;
        private const int MaxBlastDecor = 2;
        private static readonly Dictionary<TemporalDirector,TemporalDestructionRoom> s_active = new();

        private readonly Dictionary<Collider,Contact> _contacts = new();
        private readonly HashSet<Collider> _sweepWorld = new();
        private readonly List<Section> _sections = new();
        private readonly List<Collider> _removedSolids = new();
        private readonly List<Collider> _registered = new();
        private readonly RaycastHit[] _sweepHits = new RaycastHit[12];
        private readonly RaycastHit[] _visibleHits = new RaycastHit[24];
        private readonly Collider[] _overlap = new Collider[96];
        private readonly int[] _blastOrderedIds = new int[96];
        private readonly Shard[] _shards = new Shard[Capacity];
        private readonly Transform[] _views = new Transform[Capacity];
        private readonly GameObject[] _viewObjects = new GameObject[Capacity];
        private readonly MeshRenderer[] _viewRenderers = new MeshRenderer[Capacity];
        private readonly Material[] _materials = new Material[4];
        private readonly Mesh[] _meshes = new Mesh[3];

        private TemporalDirector _director;
        private RoomRuntime _room;
        private ulong _pendingRestore;
        private int _seed;
        private int _poolLimit;
        private RoomFrame _frame;
        private float[] _hp;
        private float[] _hpHistory;
        private RoomFrame[] _history;
        private Shard[] _shardHistory;

        internal int RegisteredContacts => _contacts.Count;
        internal int RegisteredSections => _sections.Count;
        internal int ActiveShards => _frame.Active;
        internal int LastForwardSweepCount { get; private set; }
        internal int WorldAge => _frame.Tick;
        internal int BrokenSections
        {
            get
            {
                if (_hp==null) return 0;
                int count=0; foreach (float hp in _hp) if (hp<=0f) count++;
                return count;
            }
        }

        private readonly struct Contact
        {
            internal readonly int Section, Id;
            internal readonly FractureFinish Finish;
            internal Contact(int section,int id,FractureFinish finish) { Section=section; Id=id; Finish=finish; }
        }

        private sealed class Section
        {
            internal Collider[] Receivers;
            internal bool[] ReceiverEnabled;
            internal Bounds[] ReceiverBounds;
            internal Renderer[] Visuals;
            internal bool[] VisualEnabled;
            internal float Integrity;
        }

        private struct RoomFrame
        {
            internal int Tick, Serial, Active, BudgetUsed;
            internal int LastChipContact, LastChipTick;
            internal Vector3 LastChipPoint;
        }

        private struct Shard
        {
            internal Vector3 Position, Velocity, Axis;
            internal Quaternion Rotation;
            internal float Spin, Size;
            internal ushort Age, Life;
            internal byte Look, MeshIndex, Bounces;
            internal bool Resting;
            internal bool Active => Life!=0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRouting() => s_active.Clear();

        internal static TemporalActor[] AddTo(TemporalActor[] initial,RoomRuntime room,RouteNode node,TemporalDirector director)
        {
            if (room==null || node.Deck<1 || room.Encounter.Boss!=null ||
                node.Room.Id==DeadAirArena.RoomId || node.Room.Id=="annex-registrar") return initial;
            var root=new GameObject("MERIDIAN / TEMPORAL FRACTURES");
            root.transform.SetParent(room.transform,false);
            var system=root.AddComponent<TemporalDestructionRoom>();
            system._director=director;
            system._seed=unchecked(node.Id*291431+(room.GetComponentInChildren<DepartmentRoom>()?.Plan?.Seed??0));
            system.Bind(room);
            if (system.RegisteredContacts==0)
            {
                Destroy(root);
                return initial;
            }
            Array.Resize(ref initial,initial.Length+1);
            initial[initial.Length-1]=system;
            return initial;
        }

        private void Bind(RoomRuntime room)
        {
            _room=room;
            foreach (var preset in room.GetComponentsInChildren<TemporalBreakable>())
            {
                if (!preset.isActiveAndEnabled) continue;
                if (preset.Mode==FractureMode.Decorative)
                {
                    if (preset.DecorativeReceivers==null) continue;
                    foreach (var c in preset.DecorativeReceivers)
                        if (ValidCollider(c,preset.transform))
                            Register(c,NoSection,preset.Finish);
                }
                else RegisterSections(preset);
            }

            foreach (var collider in room.GetComponentsInChildren<Collider>())
            {
                if (!ValidCollider(collider,room.transform)) continue;
                if (IsStructuralShell(collider,room.transform,out var finish))
                {
                    Register(collider,NoSection,finish);
                    _sweepWorld.Add(collider);
                }
                else if (IsStationaryWorld(collider,room.transform))
                    _sweepWorld.Add(collider);
            }
            _hp=new float[_sections.Count];
        }

        private void Register(Collider c,int section,FractureFinish finish)
        {
            if (c!=null && !_contacts.ContainsKey(c))
            {
                _contacts.Add(c,new Contact(section,_registered.Count+1,finish));
                _registered.Add(c);
            }
        }

        private void RegisterSections(TemporalBreakable preset)
        {
            // Validate the full preset atomically before binding even its first part.
            var parts=preset.Parts;
            if (!preset.OptionalProp || parts==null || parts.Length==0 ||
                (preset.Mode==FractureMode.Full?parts.Length!=1:parts.Length<2||parts.Length>8) ||
                _sections.Count+parts.Length>MaxSections) return;

            var distinctReceivers=new HashSet<Collider>();
            var distinctVisuals=new HashSet<Renderer>();
            var room=preset.GetComponentInParent<RoomRuntime>();
            if (room==null) return;
            foreach (var input in parts)
            {
                if (input==null || input.Receivers==null || input.Receivers.Length==0 ||
                    input.Visuals==null || input.Visuals.Length==0 ||
                    !(input.Integrity>=1f) || float.IsInfinity(input.Integrity)) return;
                foreach (var c in input.Receivers)
                    if (!ValidCollider(c,preset.transform) || IsStructuralShell(c,room.transform,out _) ||
                        _contacts.ContainsKey(c) || !distinctReceivers.Add(c) || !IsStationaryWorld(c,room.transform) || IsProtectedArchitecture(c,room.transform)) return;
                foreach (var r in input.Visuals)
                    if (r==null || !r.transform.IsChildOf(preset.transform) || !distinctVisuals.Add(r)) return;
            }

            foreach (var input in parts)
            {
                var idx=_sections.Count;
                var section=new Section {
                    Receivers=(Collider[])input.Receivers.Clone(), Visuals=(Renderer[])input.Visuals.Clone(),
                    ReceiverEnabled=new bool[input.Receivers.Length], ReceiverBounds=new Bounds[input.Receivers.Length],
                    VisualEnabled=new bool[input.Visuals.Length],
                    Integrity=Mathf.Clamp(input.Integrity,1f,600f)
                };
                for (int i=0;i<section.Receivers.Length;i++)
                {
                    var c=section.Receivers[i];
                    section.ReceiverEnabled[i]=c.enabled;
                    section.ReceiverBounds[i]=CurrentBodyBounds(c);
                    section.ReceiverBounds[i].Expand(.025f);
                    _removedSolids.Add(c);
                    _sweepWorld.Add(c);
                    Register(c,idx,preset.Finish);
                }
                for (int i=0;i<section.Visuals.Length;i++) section.VisualEnabled[i]=section.Visuals[i].enabled;
                _sections.Add(section);
            }
        }

        private static bool ValidCollider(Collider c,Transform root) =>
            c!=null && c.enabled && !c.isTrigger && c.attachedRigidbody==null &&
            c.transform.IsChildOf(root) && c.gameObject.activeInHierarchy &&
            c is BoxCollider or SphereCollider or CapsuleCollider or MeshCollider;

        internal static bool IsStationaryWorld(Collider c,Transform room)
        {
            if (c.gameObject.layer==2) return false;
            // ClockPunch is a room-level TemporalActor, not the owner of all props.
            // Only check components on the physical candidate's branch below that root.
            for (var t=c.transform;t!=null && t!=room;t=t.parent)
                if (t.TryGetComponent<TemporalActor>(out _) || t.TryGetComponent<EncounterGate>(out _) ||
                    t.TryGetComponent<TemporalSlidingDoor>(out _) || t.TryGetComponent<CombatShield>(out _) ||
                    t.TryGetComponent<MeridianGallery>(out _) || t.name.Contains("Door",StringComparison.OrdinalIgnoreCase))
                    return false;
            return true;
        }

        private static bool IsProtectedArchitecture(Collider c,Transform room)
        {
            for (var t=c.transform;t!=null && t!=room;t=t.parent)
            {
                var s=t.name;
                if (s.Equals("Architecture",StringComparison.OrdinalIgnoreCase) ||
                    s.Contains("Arrival",StringComparison.OrdinalIgnoreCase) || s.Contains("Threshold",StringComparison.OrdinalIgnoreCase) ||
                    s.Contains("walkway",StringComparison.OrdinalIgnoreCase) || s.Contains("ramp",StringComparison.OrdinalIgnoreCase) ||
                    s.Contains("stair",StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool IsStructuralShell(Collider c,Transform room,out FractureFinish finish)
        {
            finish=FractureFinish.Cladding;
            var t=c.transform;
            // Department geometry aggregates dozens of BoxColliders on this root.
            // Classify horizontal faces at impact instead of guessing child names.
            if (t.name=="Solid department envelope") return true;
            if (t.parent==null || t.parent.name!="Architecture" || t.parent.parent!=room) return false;
            if (t.name=="Room Deck") { finish=FractureFinish.Terrazzo; return true; }
            return t.name=="Room Ceiling" || t.name.StartsWith("Room Wall",StringComparison.OrdinalIgnoreCase) ||
                t.name.StartsWith("Room Side",StringComparison.OrdinalIgnoreCase) ||
                t.name.StartsWith("Load Wall",StringComparison.OrdinalIgnoreCase) || t.name.StartsWith("Room Load Wall",StringComparison.OrdinalIgnoreCase);
        }

        internal override bool AllowsGravityAttachment => false;

        internal override void CollectColliders(List<Collider> colliders) => colliders.AddRange(_removedSolids);

        internal override void Initialize(int capacity)
        {
            _history=new RoomFrame[capacity];
            _shardHistory=new Shard[capacity*Capacity];
            _hpHistory=new float[capacity*_sections.Count];
            s_active[_director]=this;
            PreparePool();
            ResetState();
        }

        internal override void ResetState()
        {
            _pendingRestore=0;
            _frame=default;
            Array.Clear(_shards,0,_shards.Length);
            for (int i=0;i<_sections.Count;i++)
            {
                _hp[i]=_sections[i].Integrity;
                ApplySection(i,true);
            }
            ApplyViews();
        }

        internal override void ReleaseHistory()
        {
            if (!ReferenceEquals(_director,null) && s_active.TryGetValue(_director,out var owner) && owner==this)
                s_active.Remove(_director);
            _history=null;
            _shardHistory=null;
            _hpHistory=null;
            _pendingRestore=0;
            _frame=default;
            Array.Clear(_shards,0,_shards.Length);
            ApplyViews();
        }

        internal override void Capture(int slot)
        {
            _history[slot]=_frame;
            Array.Copy(_shards,0,_shardHistory,slot*Capacity,Capacity);
            Array.Copy(_hp,0,_hpHistory,slot*_sections.Count,_sections.Count);
        }

        internal override void Restore(int slot)
        {
            _frame=_history[slot];
            Array.Copy(_shardHistory,slot*Capacity,_shards,0,Capacity);
            for (int i=0;i<_sections.Count;i++)
            {
                float old=_hp[i];
                float next=_hpHistory[slot*_sections.Count+i];
                _hp[i]=next;
                if (old>0f && next<=0f)
                {
                    _pendingRestore&=~(1UL<<i);
                    ApplySection(i,false);
                }
                else if (old<=0f && next>0f)
                {
                    // World restore can precede player restore, so do not query or
                    // enable the collider until the final body poses are in place.
                    _pendingRestore|=1UL<<i;
                }
            }
        }

        private void ResolveRestoredSections()
        {
            if (_pendingRestore==0) return;
            var capsule=_director.PlayerCapsule;
            var enemies=_room.Encounter.Enemies;
            for (int i=0;i<_sections.Count && _pendingRestore!=0;i++)
            {
                ulong bit=1UL<<i;
                if ((_pendingRestore&bit)==0) continue;
                var section=_sections[i];
                if (BlocksSolidReturn(section,capsule)) continue;
                bool blocked=false;
                foreach(var enemy in enemies)
                {
                    if (enemy!=null && BlocksSolidReturn(section,enemy.Body))
                    {
                        blocked=true;
                        break;
                    }
                }
                if (blocked) continue;
                _pendingRestore&=~bit;
                ApplySection(i,true);
            }
        }

        private static bool BlocksSolidReturn(Section section,Collider occupant)
        {
            // The real player's capsule temporarily becomes a trigger during Reset.
            // It is still a body for clearance, just as a restored enemy is.
            if (occupant==null || !occupant.enabled || !occupant.gameObject.activeInHierarchy) return false;
            var body=CurrentBodyBounds(occupant);
            for (int j=0;j<section.ReceiverBounds.Length;j++)
                if (section.ReceiverEnabled[j] && section.ReceiverBounds[j].Intersects(body)) return true;
            return false;
        }

        // Primitive bounds follow current Transform even before the next PhysX sync;
        // receiver geometry is cached when intact because disabled Collider.bounds is
        // empty. The conservative per-body/per-receiver AABB delays rather than
        // risk trapping on a rotated corner; never query or toggle arbitrary geometry.
        private static Bounds CurrentBodyBounds(Collider c)
        {
            var t=c.transform;
            var scale=t.lossyScale;
            scale=new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z));
            switch(c)
            {
                case BoxCollider b:
                    var x=t.TransformVector(Vector3.right*(b.size.x*.5f));
                    var y=t.TransformVector(Vector3.up*(b.size.y*.5f));
                    var z=t.TransformVector(Vector3.forward*(b.size.z*.5f));
                    return new Bounds(t.TransformPoint(b.center),2f*new Vector3(
                        Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),
                        Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),
                        Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z)));
                case CapsuleCollider cap:
                    var axis=cap.direction==0?Vector3.right:cap.direction==1?Vector3.up:Vector3.forward;
                    var axial=scale[cap.direction];
                    var radius=cap.radius*Mathf.Max(scale[(cap.direction+1)%3],scale[(cap.direction+2)%3]);
                    var line=t.TransformDirection(axis)*Mathf.Max(0,cap.height*axial*.5f-radius);
                    return new Bounds(t.TransformPoint(cap.center),2f*(Vector3.one*radius+
                        new Vector3(Mathf.Abs(line.x),Mathf.Abs(line.y),Mathf.Abs(line.z))));
                case SphereCollider sphere:
                    var r=sphere.radius*Mathf.Max(scale.x,Mathf.Max(scale.y,scale.z));
                    return new Bounds(t.TransformPoint(sphere.center),2f*r*Vector3.one);
                default:
                    return c.bounds;
            }
        }

        private void ApplySection(int index,bool intact)
        {
            var s=_sections[index];
            for (int i=0;i<s.Receivers.Length;i++)
                if (s.Receivers[i]!=null) s.Receivers[i].enabled=intact && s.ReceiverEnabled[i];
            for (int i=0;i<s.Visuals.Length;i++)
                if (s.Visuals[i]!=null) s.Visuals[i].enabled=intact && s.VisualEnabled[i];
        }

        private static bool Lookup(TemporalDirector director,out TemporalDestructionRoom system)
        {
            system=null;
            return director!=null && director.CanDamageWorld &&
                s_active.TryGetValue(director,out system) && system!=null && system.isActiveAndEnabled;
        }

        // Calls only from authoritative existing world collision/attack routes, not VFX.
        internal static bool Impact(TemporalDirector director,Collider hit,Vector3 point,Vector3 normal,Vector3 incoming,float damage)
            => Lookup(director,out var s) && s.Hit(hit,point,normal,incoming,damage);

        internal static void Blast(TemporalDirector director,Vector3 center,float radius,float damage,
            Transform owner,Collider exclude)
        {
            if (Lookup(director,out var s)) s.BlastHere(center,radius,damage,owner,exclude);
        }

        internal static void Knife(TemporalDirector director,Ray aim,float range,float damage,Transform owner)
        {
            if (!Lookup(director,out var s) || !s.FirstVisible(aim.origin,aim.direction,range,owner,out var hit)) return;
            s.Hit(hit.collider,hit.point,hit.normal,aim.direction,damage);
        }

        private void BlastHere(Vector3 center,float radius,float damage,Transform owner,Collider exclude)
        {
            if (!(radius>.01f) || !(damage>0f)) return;
            int n=Physics.OverlapSphereNonAlloc(center,radius,_overlap,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if (n==_overlap.Length) return; // Cannot conservatively choose targets from a truncated overlap.
            ulong spent=0; int damaged=0, decor=0;
            // Overlap ordering is not contractual. Sort only the registered hits from
            // this small overlap, not every architectural collider in the room.
            int selected=0;
            for (int j=0;j<n;j++)
            {
                var item=_overlap[j];
                if (item==null || item==exclude || !_contacts.TryGetValue(item,out var known)) continue;
                int p=selected;
                while (p>0 && _blastOrderedIds[p-1]>known.Id) { _blastOrderedIds[p]=_blastOrderedIds[p-1]; p--; }
                _blastOrderedIds[p]=known.Id; selected++;
            }
            for (int j=0;j<selected && (damaged<MaxBlastSections || decor<MaxBlastDecor);j++)
            {
                var receiver=_registered[_blastOrderedIds[j]-1];
                if (receiver==null || !receiver.enabled || !_contacts.TryGetValue(receiver,out var contact)) continue;
                if (contact.Section>=0)
                {
                    if (damaged>=MaxBlastSections || _hp[contact.Section]<=0f ||
                        (spent&(1UL<<contact.Section))!=0) continue;
                    if (exclude!=null && _contacts.TryGetValue(exclude,out var direct) && direct.Section==contact.Section) continue;
                }
                else if (decor>=MaxBlastDecor) continue;
                // ClosestPoint accepts primitive and convex mesh colliders only.
                var point=receiver is MeshCollider m && !m.convex?receiver.bounds.ClosestPoint(center):receiver.ClosestPoint(center);
                var delta=point-center;
                float distance=delta.magnitude;
                if (distance<.0001f || distance>radius) continue;
                var direction=delta/distance;
                if (!FirstVisible(center,direction,distance+.025f,owner,out var hit) || hit.collider!=receiver) continue;
                if (!Hit(receiver,hit.point,hit.normal,direction,damage*Mathf.Lerp(1f,.35f,distance/radius))) continue;
                if (contact.Section>=0) { spent|=1UL<<contact.Section; damaged++; }
                else decor++;
            }
        }

        private bool FirstVisible(Vector3 origin,Vector3 direction,float reach,Transform owner,out RaycastHit closest)
        {
            closest=default;
            int n=Physics.RaycastNonAlloc(origin,direction,_visibleHits,reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if (n==_visibleHits.Length) return false;
            float best=reach+.001f;
            int id=int.MaxValue;
            for (int i=0;i<n;i++)
            {
                ref var h=ref _visibleHits[i];
                if (h.collider==null || owner!=null && h.collider.transform.IsChildOf(owner)) continue;
                var key=h.collider.GetInstanceID();
                if (h.distance>best || h.distance==best && key>=id) continue;
                closest=h; best=h.distance; id=key;
            }
            return closest.collider!=null;
        }

        private bool Hit(Collider collider,Vector3 point,Vector3 normal,Vector3 incoming,float damage)
        {
            if (collider==null || !collider.enabled || !_contacts.TryGetValue(collider,out var c) ||
                !(damage>0f) || float.IsInfinity(damage)) return false;
            if (normal.sqrMagnitude<.001f)
            {
                if (c.Section<0) return false; // No guessed opening for an inside-surface overlap.
                normal=incoming.sqrMagnitude>.001f?-incoming.normalized:Vector3.up;
            }
            else normal.Normalize();
            if (Vector3.Dot(normal,incoming)>0f) normal=-normal;
            // Generated single-object shell contains floor, ceiling and wall colliders.
            var finish=c.Section<0 && c.Finish==FractureFinish.Cladding && normal.y>.8f &&
                collider.name=="Solid department envelope"?FractureFinish.Terrazzo:c.Finish;
            if (c.Section>=0)
            {
                if (_hp[c.Section]<=0f) return false;
                _hp[c.Section]=Mathf.Max(0f,_hp[c.Section]-damage);
                if (_hp[c.Section]==0f)
                {
                    Bounds brokenBounds=collider.bounds;
                    foreach (var receiver in _sections[c.Section].Receivers)
                        if (receiver!=null && receiver.enabled) brokenBounds.Encapsulate(receiver.bounds);
                    ApplySection(c.Section,false);
                    Emit(point,normal,incoming,finish,brokenBounds);
                }
                _director.InvalidateWorldFrame();
                return true; // No kill ledger or target identity.
            }
            if (_frame.LastChipContact==c.Id && _frame.Tick-_frame.LastChipTick<ChipCooldownTicks &&
                (_frame.LastChipPoint-point).sqrMagnitude<.36f*.36f) return false;
            if (!Emit(point,normal,incoming,finish)) return false;
            _frame.LastChipContact=c.Id;
            _frame.LastChipPoint=point;
            _frame.LastChipTick=_frame.Tick;
            _director.InvalidateWorldFrame();
            return true;
        }

        private bool Emit(Vector3 point,Vector3 n,Vector3 incoming,FractureFinish finish,Bounds? bounds=null)
        {
            bool large=bounds.HasValue;
            if (_poolLimit==0 || _frame.Active>=_poolLimit || _frame.BudgetUsed>=MaxBurstPerTick ||
                (_director.ControlledPlayer.transform.position-point).sqrMagnitude>ViewDistance*ViewDistance)
                return false;

            var t=Vector3.Cross(n,Mathf.Abs(n.y)<.9f?Vector3.up:Vector3.right).normalized;
            var side=Vector3.Cross(n,t);
            var run=Vector3.ProjectOnPlane(incoming,n)*.72f;
            bool reduced=_director.ReducedMotion;
            int count=large?(reduced?4:8):(reduced?1:3);
            int created=0;
            var rng=new RoomRandom(RoomRandom.Mix(_seed,++_frame.Serial,_frame.Tick));
            for (int i=0;i<_poolLimit && created<count && _frame.BudgetUsed<MaxBurstPerTick;i++)
            {
                if (_shards[i].Active) continue;
                float scale=(large?2.45f:1f)*(rng.Range(6,14)*.01f);
                var radial=t*(rng.Range(-90,91)*.025f)+side*(rng.Range(-90,91)*.025f);
                float forward=rng.Range(17,45)*.13f*(large?1.02f:1f);
                var from=point;
                if (bounds.HasValue)
                {
                    // Rearrange only the removable volume's surface, not the nearby intact
                    // cladding. Spread larger sections over its own bounds so it reads as a
                    // cabinet fracture rather than a tiny bullet spark floating in mid-air.
                    from=bounds.Value.ClosestPoint(point+radial*.24f);
                    from.y=Mathf.Max(from.y,bounds.Value.min.y+scale*.23f);
                }
                _shards[i]=new Shard {
                    Position=from+n*(scale*.24f+.022f)+radial*.012f,
                    Velocity=n*forward+radial+run,
                    Rotation=Quaternion.AngleAxis(rng.Range(0,359),n),
                    Axis=(n+t*(rng.Range(-80,81)*.013f)+side).normalized,
                    Spin=rng.Range(160,440),Size=scale,
                    Life=(ushort)(large?rng.Range(65,92):rng.Range(35,63)),
                    MeshIndex=(byte)(i%3),Look=(byte)finish
                };
                created++;_frame.Active++;_frame.BudgetUsed++;
            }
            return created!=0;
        }

        internal override void Simulate(float step)
        {
            ResolveRestoredSections();
            _frame.Tick++;
            _frame.BudgetUsed=0;
            LastForwardSweepCount=0;
            if (_frame.Active==0 || (_frame.Tick&1)!=0) return;
            const float dt=1f/FlightTicksPerSecond;
            for (int i=0;i<_poolLimit;i++)
            {
                ref var p=ref _shards[i];
                if (!p.Active) continue;
                if (++p.Age>=p.Life) { p=default; _frame.Active--; continue; }
                if (p.Resting) continue;
                p.Velocity=Vector3.ClampMagnitude(p.Velocity+Vector3.down*(10.7f*dt),MaxSweepSpeed);
                var delta=p.Velocity*dt;
                float distance=delta.magnitude;
                if (distance<.001f) continue;
                var direction=delta/distance;
                LastForwardSweepCount++;
                var n=Physics.SphereCastNonAlloc(p.Position,p.Size*.22f,direction,_sweepHits,distance,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if (n==_sweepHits.Length) { p.Resting=true; continue; }
                int nearest=-1;var length=distance+.001f;
                for (int j=0;j<n;j++)
                {
                    ref var hit=ref _sweepHits[j];
                    if (hit.collider==null || !_sweepWorld.Contains(hit.collider) || hit.distance>=length) continue;
                    length=hit.distance; nearest=j;
                }
                if (nearest<0) p.Position+=delta;
                else
                {
                    var normal=_sweepHits[nearest].normal;
                    p.Position+=direction*Mathf.Max(0f,length-.012f)+normal*.004f;
                    p.Velocity=Vector3.Reflect(p.Velocity,normal)*.39f; p.Spin*=.56f;
                    if (++p.Bounces>=3 || p.Velocity.sqrMagnitude<.82f && normal.y>.42f) p.Resting=true;
                }
                p.Rotation=Quaternion.AngleAxis(dt*p.Spin,p.Axis)*p.Rotation;
            }
        }

        internal override void Present(TemporalTimeline timeline,TemporalMode mode,bool showTraces)
        {
            ResolveRestoredSections();
            ApplyViews();
        }

        private void ApplyViews()
        {
            for (int i=0;i<_poolLimit;i++)
            {
                var g=_viewObjects[i];
                if (g==null) continue;
                ref var s=ref _shards[i];
                if (g.activeSelf!=s.Active) g.SetActive(s.Active);
                if (!s.Active) continue;
                var t=_views[i];
                t.SetPositionAndRotation(s.Position,s.Rotation);
                t.localScale=Vector3.one*(s.Size*Mathf.Clamp01((s.Life-s.Age)/12f));
                var mat=_materials[s.Look];
                if (_viewRenderers[i].sharedMaterial!=mat) _viewRenderers[i].sharedMaterial=mat;
            }
        }

        private void PreparePool()
        {
            if (_poolLimit!=0) return;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if (shader==null || !shader.isSupported) return; // Structural state still works.
            _poolLimit=Capacity;
            var colors=new[] { new Color(.37f,.32f,.25f),new Color(.14f,.13f,.12f),
                new Color(.36f,.42f,.45f),new Color(.56f,.44f,.24f) };
            for (int i=0;i<_materials.Length;i++)
            {
                var m=new Material(shader) {name="MERIDIAN shard / "+(FractureFinish)i};
                m.SetColor("_BaseColor",colors[i]);
                m.SetFloat("_Metallic",i==2?.55f:0f);
                m.SetFloat("_Smoothness",i==3?.56f:.26f);
                _materials[i]=m;
            }
            for (int i=0;i<_meshes.Length;i++) _meshes[i]=ShardMesh(i);
            for (int i=0;i<_poolLimit;i++)
            {
                var g=new GameObject("Swept shard "+i) {layer=2};
                g.SetActive(false);g.transform.SetParent(transform,false);
                var renderer=g.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                renderer.sharedMaterial=_materials[0];
                g.AddComponent<MeshFilter>().sharedMesh=_meshes[i%3];
                _views[i]=g.transform;_viewObjects[i]=g;_viewRenderers[i]=renderer;
            }
        }

        private static Mesh ShardMesh(int i)
        {
            var v=new[] {
                new Vector3(-.72f,.13f,-.21f),new Vector3(.04f,.36f,.53f),
                new Vector3(.63f,.19f,-.38f),new Vector3(-.39f,-.26f,-.18f),
                new Vector3(.14f,-.28f,.42f),new Vector3(.55f,-.31f,-.31f)
            };
            v[0].x+=.14f*i; v[2].z-=.12f*i; v[4].y+=.06f*i;
            int[] ids={0,1,2, 5,4,3, 0,3,4, 0,4,1, 1,4,5, 1,5,2, 2,5,3, 2,3,0};
            var vertices=new Vector3[ids.Length];
            for (int j=0;j<ids.Length;j++) { vertices[j]=v[ids[j]]; ids[j]=j; }
            var mesh=new Mesh {name="MERIDIAN faceted chip "+i,vertices=vertices,triangles=ids};
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private void OnDestroy()
        {
            ReleaseHistory();
            foreach (var m in _materials) if (m!=null) Destroy(m);
            foreach (var m in _meshes) if (m!=null) Destroy(m);
        }
    }
}
