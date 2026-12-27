using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // Cosmetic furnishing with one authored contact plane. No physical debris,
    // free-running particle clocks or audio played from restored frames.
    internal sealed class MeridianFracture : TemporalActor<MeridianFracture.Frame>, ICombatDamageable
    {
        internal enum MaterialKind { Optical, Cladding }
        internal struct Frame
        {
            internal bool Broken;
            internal float Age, Integrity;
        }

        private sealed class Piece
        {
            internal Mesh Mesh;
            internal Transform Body;
            internal Vector3 Home, Velocity, Axis;
            internal float Spin, Life;
        }

        private readonly Piece[] _pieces = new Piece[10];
        private Frame _frame;
        private Collider _skin;
        private Transform _intact;
        private GameObject _debris;
        private AudioSource _crack;
        private MeridianGallery _service;
        private RoomRuntime _bay;
        private TMPro.TextMeshPro _safety;
        private Bounds _opening;
        private bool _hasOpened;
        internal bool IsServicePane => _service != null;
        internal bool WaitingForClearance { get; private set; }
        private TemporalDirector _director;
        private Mesh _panel;
        private Material _material,_mount;
        private MaterialKind _kind;
        private float _floor;
        internal Frame State => _frame;
        internal int Capacity => _pieces.Length;
        public CombatHealth Health { get; private set; }
        public int RewardId => 0;
        internal override bool AllowsGravityAttachment => false;

        internal static TemporalActor[] AddTo(TemporalActor[] initial, RoomRuntime room, RouteNode node, TemporalDirector director)
        {
            if (node.Deck == 0 && node.Room.Id != "orientation") return initial;
            var shell=room.transform.Find("Architecture");
            var deck=shell==null?null:shell.Find("Room Deck");
            if (deck==null) return initial;
            var output=new List<TemporalActor>(initial);
            var zone=room.Encounter.CombatZone;
            float w=zone.size.x*.5f;
            float n=deck.localScale.z;
            if(w<4.2f||n<15f)return initial;
            int side=(node.Id&1)==0 ? 1 : -1;
            var fx=Resources.Load<Shader>("MERIDIAN Fracture");
            if(fx==null||!fx.isSupported)return initial;
            Physics.SyncTransforms();
            var gallery = room.GetComponentInChildren<MeridianGallery>();
            if (node.Interior != null)
            {
                // There is no service aperture in a generated department shell.
                // Keep the opaque impact prop; never float a glazed frame in front of the solid wall.
                var hand = -side;
                var seat = DepartmentRoom.SideBay(node.Interior.Plan, hand, .61f);
                output.Add(Install(room,director,fx,MaterialKind.Cladding,
                    hand, seat.x, seat.y, node.Id+797));
                return output.ToArray();
            }
            // The fitted gallery owns a real opening and permanent safety fins.
            // Fixed rooms without that opening no longer get a freestanding optical screen.
            if (gallery != null)
                output.Add(Install(room,director,fx,MaterialKind.Optical,
                    MeridianGallery.Side,w,gallery.EntryDepth,node.Id,gallery));
            output.Add(Install(room,director,fx,MaterialKind.Cladding,-side,w,FindBay(room,-side,w,n,.61f),node.Id+797));
            return output.ToArray();
        }

        private static float FindBay(RoomRuntime room,int side,float width,float length,float aim)
        {
            // Reserve a firing lane into the trim; the licensed shell may put thick
            // pilasters between its glass bays. Check the actual instantiated room.
            var space=room.transform;
            var direction=space.right*side;
            float best=length*aim;
            int cover=int.MaxValue;
            var scratch=new RaycastHit[12];
            for(int i=0;i<15;i++)
            {
                float z=Mathf.Clamp(length*aim + (i%2==0?1f:-1f)*((i+1)/2)*.91f,5.6f,length-4.5f);
                int hits=0;
                for(int lane=-1;lane<=1;lane++)
                for(int y=0;y<2;y++)
                {
                    var from=space.TransformPoint(new Vector3(side*(width-5.0f),1.52f+y*.84f,z+lane*.8f));
                    int found=Physics.RaycastNonAlloc(from,direction,scratch,4.27f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    for(int entry=0;entry<found;entry++)
                        if(scratch[entry].collider.transform.IsChildOf(space)) hits++;
                }
                if(hits>=cover)continue;
                best=z;
                cover=hits;
                if(hits==0)break;
            }
            return best;
        }

        private static MeridianFracture Install(RoomRuntime room,TemporalDirector director,Shader shader,MaterialKind kind,int side,float width,float depth,int seed,MeridianGallery service=null)
        {
            var root=new GameObject(kind==MaterialKind.Optical?"Optical service screen":"Sacrificial wall enamel");
            root.transform.SetParent(room.transform,false);
            root.transform.localRotation=Quaternion.Euler(0,side>0?-90f:90f,0);
            var y=service!=null ? MeridianGallery.Roof*.5f : 2.02f;
            root.transform.localPosition=new Vector3(side*(width+(service!=null?.047f:-.74f)),y,depth);
            var cell=root.AddComponent<MeridianFracture>();
            cell._kind=kind;
            cell._director=director;
            cell._floor=y;
            cell._service=service;
            cell._bay=room;
            cell.Health=root.AddComponent<CombatHealth>();
            cell.Build(shader,seed);
            if(service!=null)
            {
                Physics.SyncTransforms();
                cell._opening=cell._skin.bounds;
                cell._opening.Expand(.18f);
                var sign=new GameObject("Held open / safety");
                sign.transform.SetParent(root.transform,false);
                sign.transform.localPosition=new Vector3(0,MeridianGallery.Roof*.5f+.24f,.11f);
                sign.transform.localRotation=Quaternion.Euler(0,180,0);
                sign.transform.localScale=Vector3.one*.145f;
                cell._safety=sign.AddComponent<TMPro.TextMeshPro>();
                cell._safety.rectTransform.sizeDelta=new Vector2(30,2f);
                cell._safety.fontSize=2.45f;
                cell._safety.alignment=TMPro.TextAlignmentOptions.Center;
                cell._safety.color=new Color(1f,.77f,.42f);
                cell._safety.text="LAMINATE HELD / STEP BACK";
                sign.SetActive(false);
            }
            cell._crack=root.AddComponent<AudioSource>();
            cell._crack.playOnAwake=false;
            cell._crack.spatialBlend=1f;
            cell._crack.minDistance=2.2f;
            cell._crack.maxDistance=20f;
            cell._crack.volume=.32f;
            cell._crack.clip=Resources.Load<AudioClip>(kind==MaterialKind.Optical
                ? "Meridian Fracture Audio/Film Crack" : "Meridian Fracture Audio/Enamel Split");
            cell.ResetState();
            return cell;
        }

        private void Build(Shader shader,int seed)
        {
            bool glass=_kind==MaterialKind.Optical;
            _material=new Material(shader){name=glass?"View foil / wired glass":"Impact enamel / charcoal"};
            _material.SetColor("_Ink",glass?new Color(.38f,.76f,.83f,.57f):new Color(.21f,.31f,.38f,.94f));
            _material.SetFloat("_Opaque",glass?0f:1f);
            _mount=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            _mount.SetColor("_BaseColor",new Color(.14f,.18f,.18f));
            var face=new GameObject("Intact foil");
            face.transform.SetParent(transform,false);
            _intact=face.transform;
            Vector2 size=_service!=null ? new Vector2(_service.WindowWidth,MeridianGallery.Roof) :
                glass?new Vector2(2.46f,1.81f):new Vector2(2.16f,1.54f);
            var half=size*.5f;
            _panel=MeshOf(new Vector2(-half.x,-half.y),new Vector2(-half.x,half.y),new Vector2(half.x,half.y),new Vector2(half.x,-half.y));
            BindMesh(face,_panel);
            var collider=face.AddComponent<BoxCollider>();
            collider.center=new Vector3(0,0,.009f);
            collider.size=new Vector3(size.x,size.y,.095f);
            _skin=collider;
            FrameBar(new Vector3(0,half.y+.065f,-.03f),new Vector3(size.x+.19f,.15f,.14f));
            FrameBar(new Vector3(0,-half.y-.065f,-.03f),new Vector3(size.x+.19f,.15f,.14f));
            FrameBar(new Vector3(-half.x-.07f,0,-.045f),new Vector3(.14f,size.y,.15f));
            FrameBar(new Vector3(half.x+.07f,0,-.045f),new Vector3(.14f,size.y,.15f));
            _debris=new GameObject("Tracked fragment set");
            _debris.transform.SetParent(transform,false);
            var rand=new System.Random(unchecked(seed*21637+905));
            var origin=new Vector2((float)(rand.NextDouble()-.5)*.49f,(float)(rand.NextDouble()-.5)*.43f);
            var rim=new []
            {
                new Vector2(-half.x,-half.y),new Vector2(-half.x,-half.y*.08f),new Vector2(-half.x,half.y),
                new Vector2(-half.x*.24f,half.y),new Vector2(half.x*.53f,half.y),new Vector2(half.x,half.y),
                new Vector2(half.x,half.y*.24f),new Vector2(half.x,-half.y*.52f),new Vector2(half.x,-half.y),
                new Vector2(half.x*.12f,-half.y)
            };
            for(int i=0;i<rim.Length;i++)
            {
                var a=rim[i];var b=rim[(i+1)%rim.Length];
                var center=(origin+a+b)/3f;
                var mesh=MeshOf(origin-center,a-center,b-center);
                var part=new GameObject("Culture scuff "+i);
                part.transform.SetParent(_debris.transform,false);
                BindMesh(part,mesh);
                float rate=(float)rand.NextDouble();
                var velocity=new Vector3(center.x*(2.45f+rate), .62f+center.y + rate*2.1f, 1.9f+rate*3.9f);
                _pieces[i]=new Piece {Mesh=mesh,Body=part.transform,Home=new Vector3(center.x,center.y,.025f),
                    Velocity=velocity,Axis=new Vector3(.35f+rate,.77f-rate,.36f+center.x).normalized,
                    Spin=glass?180+rate*410f:62f+rate*240f,Life=glass?.68f+rate*.87f:.98f+rate*.63f};
                float contact=FirstContact(_pieces[i].Home,velocity,_floor);
                if(contact<_firstContact){_firstContact=contact;_firstPiece=i;}
            }
        }

        private void FrameBar(Vector3 position,Vector3 scale)
        {
            var bar=new GameObject("Die-cast sleeve");
            bar.transform.SetParent(transform,false);
            bar.transform.localPosition=position;
            bar.transform.localScale=scale;
            bar.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            bar.AddComponent<MeshRenderer>().sharedMaterial=_mount;
        }

        private void BindMesh(GameObject obj,Mesh mesh)
        {
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=obj.AddComponent<MeshRenderer>();
            r.sharedMaterial=_material;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
        }

        private static Mesh MeshOf(params Vector2[] corners)
        {
            var mesh=new Mesh{name="Fracture polygon / deterministic"};
            var points=new Vector3[corners.Length];
            var uv=new Vector2[corners.Length];
            for(int i=0;i<corners.Length;i++)
            {
                points[i]=new Vector3(corners[i].x,corners[i].y,0);
                uv[i]=(corners[i]+Vector2.one*1.35f)/2.7f;
            }
            mesh.vertices=points;
            mesh.uv=uv;
            mesh.triangles=corners.Length==3?new[]{0,1,2}:new[]{0,1,2,0,2,3};
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private bool _scrubbing;
        private float _firstContact=float.PositiveInfinity;
        private int _firstPiece;

        public DamageResult Hit(Collider hit,float amount,bool reducedMotion,out bool weak)
        {
            weak=false;
            if(_frame.Broken||hit!=_skin||amount<=0f)return default;
            _frame.Integrity-=amount;
            if(_frame.Integrity<=0f)
            {
                _frame.Broken=true;
                _frame.Age=0f;
                Health.Restore(0);
                Display();
                if(!MeridianSpatialAudio.Break(_director,transform,_kind==MaterialKind.Optical)&&_crack.clip!=null) _director.SoundTransport.Play(_crack, false);
            }
            return new DamageResult(Mathf.Min(25,amount),false);
        }

        internal override void ResetState()
        {
            _frame=new Frame{Integrity=_kind==MaterialKind.Optical?8f:18f};
            _hasOpened=false;
            _scrubbing=false;
            WaitingForClearance=false;
            Health.Restore(Health.Maximum);
            Display();
        }
        internal override void CollectColliders(List<Collider> colliders) => colliders.Add(_skin);
        internal override void Simulate(float step)
        {
            if(!_frame.Broken)return;
            var before=_frame.Age;
            _frame.Age=Mathf.Min(2f,before+step);
            if(before<_firstContact && _frame.Age>=_firstContact)
            {
                var p=_pieces[_firstPiece];
                var contact=transform.TransformPoint(PositionAt(p.Home,p.Velocity,_firstContact,_floor));
                MeridianSpatialAudio.Debris(_director,transform,contact,_kind==MaterialKind.Optical);
            }
        }
        private protected override Frame CaptureState()=>_frame;
        private protected override void RestoreState(in Frame snapshot)
        {
            if(_frame.Broken && !snapshot.Broken)
            {
                if(_crack!=null)_crack.Stop();
                MeridianSpatialAudio.Restore(_director,transform,_kind==MaterialKind.Optical);
            }
            _frame=snapshot;
            Health.Restore(_frame.Broken?0:Health.Maximum);
            SyncSkin();
        }
        internal override void Present(TemporalTimeline timeline,TemporalMode mode,bool showTraces)
        {
            if(mode!=TemporalMode.Reset && mode!=TemporalMode.Override)_scrubbing=false;
            else if(!_scrubbing && _frame.Broken && _frame.Age<1.65f)
            {
                _scrubbing=true;
                MeridianSpatialAudio.Scrub(_director,transform,_kind==MaterialKind.Optical);
            }
            Display();
        }

        private const float PieceGravity=11.4f;
        private static float FirstContact(Vector3 home,Vector3 velocity,float floor)
        {
            float h=Mathf.Max(.08f,home.y+floor);
            return (velocity.y+Mathf.Sqrt(velocity.y*velocity.y+2*PieceGravity*h))/PieceGravity;
        }

        internal static Vector3 PositionAt(Vector3 home,Vector3 velocity,float age,float floor)
        {
            // Frozen coefficients, continuous flight then a single diminishing floor bounce.
            // Re-evaluate the exact pose for this world time rather than resimulating PhysX.
            const float g=PieceGravity;
            float contact=FirstContact(home,velocity,floor);
            if(age<contact)return home+velocity*age+Vector3.down*(g*.5f*age*age);
            float t=age-contact;
            float rebound=(contact*g-velocity.y)*.27f;
            float y=Mathf.Max(0f,(rebound-g*.5f*t)*t);
            return new Vector3(home.x+velocity.x*(contact+t*.37f),-floor+.07f+y,home.z+velocity.z*(contact+t*.37f));
        }

        private void Display()
        {
            if(_intact==null)return;
            SyncSkin();
            bool shown=_frame.Broken&&_frame.Age<1.65f;
            if(_debris.activeSelf!=shown)_debris.SetActive(shown);
            if(!shown)return;
            var reduced=ShiftSettings.ReduceMotion;
            for(int i=0;i<_pieces.Length;i++)
            {
                var p=_pieces[i];
                bool active = _frame.Age<p.Life && (!reduced||i%2==0);
                if(p.Body.gameObject.activeSelf!=active)p.Body.gameObject.SetActive(active);
                if(!active)continue;
                p.Body.localPosition=PositionAt(p.Home,p.Velocity,_frame.Age,_floor);
                p.Body.localRotation=Quaternion.AngleAxis(_frame.Age*p.Spin,p.Axis);
                var disappear=Mathf.Clamp01((p.Life-_frame.Age)*7f);
                p.Body.localScale=Vector3.one*disappear;
            }
        }

        private void SyncSkin()
        {
            if (_intact == null) return;
            _hasOpened |= _frame.Broken;
            WaitingForClearance = !_frame.Broken && _hasOpened && _service!=null && Occupied();
            if(!_frame.Broken && !WaitingForClearance) _hasOpened=false;
            bool solid=!_frame.Broken && !WaitingForClearance;
            if(_intact.gameObject.activeSelf!=solid)_intact.gameObject.SetActive(solid);
            if(_safety!=null && _safety.gameObject.activeSelf!=WaitingForClearance)
                _safety.gameObject.SetActive(WaitingForClearance);
        }

        private bool Occupied()
        {
            var capsule=_director.PlayerCapsule;
            if(capsule!=null && capsule.enabled && _opening.Intersects(capsule.bounds))return true;
            foreach(var enemy in _bay.Encounter.Enemies)
            {
                var body=enemy.Body;
                if(body!=null&&body.enabled&&body.gameObject.activeInHierarchy&&_opening.Intersects(body.bounds))return true;
            }
            return false;
        }

        private void OnDestroy()
        {
            Destroy(_panel);Destroy(_material);Destroy(_mount);
            foreach(var p in _pieces) if(p!=null)Destroy(p.Mesh);
        }
    }
}
