using System.Collections.Generic;
using TMPro;
using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    // Prefabs own sockets, authored encounter composition, safe zones and paths. This pass is applied
    // once to each newly instantiated room, before it becomes visible through the transfer vestibule.
    [DisallowMultipleComponent]
    internal sealed partial class MeridianHall : MonoBehaviour
    {
        private RoomRuntime _room;
        private MeridianOfficeInterior _office;
        private TemporalDirector _director;
        private Material _material;
        private Texture2D _contact;
        private Transform _surround;
        private MeridianGallery _gallery;
        private Transform _dial;
        private Transform _sweep;
        private bool _cleared;
        private float _halfWidth;
        private float _roof;
        private float _length;
        private float _hour;
        private int _side;
        private int _plan;
        private int _floor;
        private string _identity;
        private Color32 _theme;
        private MeridianMesh _mesh;
        private readonly List<Bounds> _occupied = new();
        private readonly List<Bounds> _clearance = new();

        internal int Layout => _plan;
        internal int Orientation => _side;
        internal int AddedPaths { get; private set; }
        internal int StructureTriangles { get; private set; }

        internal static void Fit(RoomRuntime room, RouteNode node, int seed, TemporalDirector director,
            float annexProgress = -1f)
        {
            if (node.Room.Id == DeadAirArena.RoomId || room.Encounter.Boss != null || room.TryGetComponent<MeridianHall>(out _)) return;
            var shell = room.transform.Find("Architecture");
            var deck = shell != null ? shell.Find("Room Deck") : null;
            var fixtures = room.transform.Find("Arena Fixtures");
            if (deck == null || fixtures == null) return;
            var shader = Resources.Load<Shader>("Meridian Structure");
            if (shader == null || !shader.isSupported) return;

            var hall = room.gameObject.AddComponent<MeridianHall>();
            hall._room = room;
            room.Encounter.NameRoom(node.Title);
            hall._director = director;
            hall._length = deck.localScale.z;
            hall._halfWidth = room.Encounter.CombatZone.size.x * .5f;
            hall._roof = shell.Find("Room Ceiling").localPosition.y - .35f;
            hall._identity = node.Room.Id;
            if (node.Interior != null)
            {
                hall._length = node.Interior.Plan.Length;
                hall._halfWidth = node.Interior.Plan.Width * .5f;
                hall._roof = node.Interior.Plan.Height;
                DepartmentRoom.Remap(room, node);
            }
            else if (node.Deck > 0) hall._gallery = MeridianGallery.Fit(room, shell, hall._identity, hall._length, hall._halfWidth);
            hall._floor = node.Depth;
            var layout = new System.Random(Seed(seed, node.Room.Id, node.Variant));
            hall._plan = layout.Next(4);
            hall._side = layout.Next(2) == 0 ? -1 : 1;
            hall._hour = node.Room.Category switch
            {
                RoomCategory.Entry => .78f,
                RoomCategory.Containment => -.85f,
                RoomCategory.Logistics => -.17f,
                RoomCategory.Assessment => .16f,
                _ => node.Depth % 2 == 0 ? -.67f : .52f
            };
            hall._theme = node.Room.Category switch
            {
                RoomCategory.Containment => Plum,
                RoomCategory.Logistics => Pigment(0x9ca893),
                RoomCategory.Assessment => Pigment(0x84a8cb),
                RoomCategory.Entry => Pigment(0x87a5a9),
                _ => Pigment(0x79a8a7)
            };
            // The same physical tower runs through several different hours at once.
            hall._hour = hall._identity switch
            {
                "observatory" => -.98f, "junction" => .96f, "power" => -.83f,
                "processing" => .89f, "shaft" => -.57f, "inspection-maze" => .26f,
                "live-wire" => -.97f, "turbine" => .84f, "lockdown" => -.95f,
                "transit" => -.68f, "cargo" => .64f, "tactical" => -.36f,
                "annex-intake" => -.56f, "annex-index" => -.73f, "annex-spool" => -.94f,
                "annex-audit" => -.79f, "annex-vault" => -.88f, "annex-relay" => -.98f,
                "annex-cold" => -.65f, "annex-negative" => -.91f, "annex-dispatch" => -.58f,
                "annex-seal" => -.68f, "annex-registrar" => -.97f,
                _ => hall._hour
            };
            hall._material = new Material(shader) { name = "MERIDIAN / " + node.Title };
            hall._material.SetVector("_Extent", new Vector4(hall._halfWidth, hall._roof, hall._length, hall._hour));
            hall._material.SetColor("_Incident", (Color)Amber);
            if (node.Deck == 2 && annexProgress >= 0f)
                AnnexNightLighting.Install(room, hall._material, hall._length, hall._roof, annexProgress);
            if (node.Room.Id != "annex-registrar") hall._office = MeridianOfficeInterior.Begin(room.transform,node.Deck==2);
            if (node.Interior != null) hall.AssembleDepartment(shell, fixtures, node.Interior.Plan);
            else hall.Assemble(shell, fixtures);
            hall.FitCarriages();
            if(hall._office != null)
            {
                hall._office.RoomDoors(room);
                hall._office.Finish();
            }
        }

        // Stable across Mono, IL2CPP and process restarts. Never consume gameplay / loot RNG.
        internal static int Seed(int seed, string id, int variant)
        {
            unchecked
            {
                var hash = seed ^ 0x37a109bf;
                foreach (var c in id) hash = hash * 16777619 ^ c;
                return (hash ^ variant * 64997) * 113;
            }
        }

        private void Assemble(Transform shell, Transform fixtures)
        {
            foreach (var r in shell.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name != "Arrival Door") r.enabled = false;
            }
            foreach (Transform item in transform)
            {
                if (item.name.StartsWith("Department Sign", System.StringComparison.Ordinal)
                    || item.name == "MERIDIAN Safety Placard" || item.TryGetComponent<TMP_Text>(out _))
                {
                    item.gameObject.SetActive(false);
                }
            }

            _surround = new GameObject("MERIDIAN / " + _identity.ToUpperInvariant()).transform;
            _surround.SetParent(transform, false);
            _mesh = new MeridianMesh();
            if (_gallery != null && _identity == "atrium")
            {
                // The prefab's left staircase formerly occupied the new entry landing.
                // Turn it into an interior island; leave the opposite stair untouched.
                foreach (Transform item in fixtures)
                {
                    if (item.name != "Gallery Approach" || item.localPosition.x >= 0f) continue;
                    item.localPosition += Vector3.right * 3.2f;
                }
                Physics.SyncTransforms();
            }
            if (Lounge)
            {
                // Checkpoint's podium occupied the same coordinates as the two clocks.
                // This copy has no live encounter, so do not import any battle furniture.
                fixtures.gameObject.SetActive(false);
                _hour = .08f;
                _side = 1;
                _plan = 0;
                _theme = Oak;
                _material.SetVector("_Extent", new Vector4(_halfWidth,_roof,_length,_hour));
                Structure();
                WaitingRoom();
            }
            else
            {
                ReadObstacles(fixtures);
                Structure();
                Populate(fixtures);
                if (!BuildAnnex() && _office==null)
                {
                    Distinguish();
                    InstallObjects();
                }
                InvertedStreet();
                ConstructBypasses();
                SideAccess();
                if(_office==null){ServiceComb();PlaceMonuments();PlaceHeroRelief();PlaceHeroMotion();}
            }
            if(_office==null)PlaceCommuter();
            if (_gallery != null)
            {
                _gallery.Draw(_mesh);
                Mark(new Vector3(_gallery.InnerEdge+.14f,3.8f,_gallery.EntryDepth),
                    "LAMINATE  /  FIXED SAFETY GRILLE",.28f,Ivory,-90f,true);
                Mark(new Vector3(_gallery.InnerEdge+.14f,3.8f,_gallery.ReturnDepth),
                    "TRANSIT  /  SERVICE ACCESS SEALED",.28f,Ivory,-90f,true);
                Mark(new Vector3(_gallery.InnerEdge-1.6f,2.64f,_gallery.ReturnDepth+_gallery.WindowWidth*.5f+.145f),
                    "SERVICE  /  04",.29f,Ivory,180f,true);
            }
            BuildContactMap();
            if(_office==null)Chronometer();
            StructureTriangles = _mesh.TriangleCount;
            var shellRenderer = _mesh.Bake(_surround, "Architectural shell", _material);
            // Other parts share this material but animate in part space, not room space.
            // Keep the baked shafts, shadows and reflections on static geometry only.
            var finish = new MaterialPropertyBlock();
            finish.SetFloat("_Directorate",1f);
            shellRenderer.SetPropertyBlock(finish);
            if(_office!=null){
                // Keep side-access collision/ramps and interactive objects; retire the previous surface art, not their physics.
                shellRenderer.enabled=false;
                foreach(var txt in _surround.GetComponentsInChildren<TMP_Text>(true))txt.enabled=false;
                _office.SolidArt(fixtures);_office.SolidArt(_surround);if(Lounge)_office.LobbyFinish(_surround);if(_gallery)_office.SolidArt(_gallery.transform);
                if(Lounge)_office.Place("DoorPair", new Vector3(0,0,_length-.35f),0,new Vector3(_room.SocketOpening.x/2.4f,_room.SocketOpening.y/2.6f,1));
            }
            MeridianSpatialAudio.AttachRoom(_director,_room,_identity,_side,_halfWidth,_roof,_length,_plan);
            _mesh = null;
            _occupied.Clear();
            _clearance.Clear();
        }

        internal ClockPunch AddTimecard(RouteNode node, int seed)
        {
            var stamp = gameObject.AddComponent<ClockPunch>();
            stamp.Bind(_director, _room.Encounter, _material, Seed(seed ^ 0x116327, _identity, node.Variant),
                node.Id, node.Depth, _halfWidth, _length);
            return stamp;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
            if (_contact != null) Destroy(_contact);
            if (_aggregate != null) Destroy(_aggregate);
        }

        private void LateUpdate()
        {
            var cleared = _room.Encounter.State is EncounterState.Cleared or EncounterState.Completed;
            if (cleared != _cleared)
            {
                _cleared = cleared;
                _material.SetColor("_Incident", cleared ? (Color)Cyan : Amber);
            }
            if (_director == null || _director.WorldTimeline == null || _director.ReducedMotion) return;
            var clock = (float)(_director.WorldTimeline.Cursor * TemporalTimeline.TickDuration);
            _material.SetFloat("_Clock",clock);
            var degrees = Mathf.Floor(clock) * -6f - Mathf.SmoothStep(0f, 6f, Mathf.Repeat(clock,1f)*5f);
            if (_sweep != null) _sweep.localRotation = Quaternion.Euler(0,0,degrees + 63);
            if (_dial != null) _dial.localRotation = Quaternion.Euler(0,0,clock*1.6f - 18f);
        }

        private void Structure()
        {
            if(_office != null)
            {
                _office.Authored(_halfWidth,_roof,_length,_room.SocketOpening.x,_room.SocketOpening.y,_gallery,_plan);
                for(int sign=-1;sign<=1;sign+=2){
                    Vector3 foot=new Vector3(sign*(_halfWidth-.65f),0,sign<0?_length*.28f:_length*.73f);
                    if(!Intersects(_occupied,new Bounds(foot+Vector3.up*.83f,new Vector3(1.05f,1.66f,1.1f))) &&
                       !Intersects(_clearance,new Bounds(foot+Vector3.up*.83f,new Vector3(1.25f,1.66f,1.4f))))
                        _office.PlaceGroundedPlanter(foot,sign*19,Vector3.one,gameObject.layer);
                }
                return;
            }
            var w = _halfWidth;
            var h = _roof;
            var l = _length;
            var deck = Lounge ? Pigment(0x867869) : IsAnnex ? Pigment(0x41494e) : Pigment(0x545457);
            _mesh.Panel(new Vector3(0,0,l*.5f), Vector3.right*(2*w+.2f), Vector3.forward*l, deck, Surface.Deck);
            _mesh.Panel(new Vector3(0,h,l*.5f), Vector3.right*(2*w+.2f), Vector3.back*l, Graphite);
            var spans = Mathf.Max(4, Mathf.RoundToInt(l / 4.65f));
            var pitch = l / spans;

            for (var side = -1; side <= 1; side += 2)
            {
                var x = side * w;
                LightCourt(side,spans,pitch);
                for (var j = 0; j < spans; j++)
                {
                    var z = (j+.5f)*pitch;
                    if (_gallery != null && _gallery.InBay(side,j)) continue;
                    var glazing = Glazed(j,side,spans);
                    var baseLine = glazing ? .71f : .92f;
                    var head = h - Mathf.Min(1.6f,h*.14f);
                    if (glazing)
                    {
                        Clerestory(side,j,pitch,baseLine,head);
                        // The recessed skyline and exhibits sit behind the wall-riding plane.
                        _mesh.Box(new Vector3(x-side*.04f,baseLine+.5f,z),new Vector3(.06f,.045f,pitch-.22f),Alloy);
                        _mesh.Box(new Vector3(x-side*.07f,head-.7f,z),new Vector3(.085f,.09f,pitch-.22f),Iron);
                        for (var i = 0; i < 10; i++)
                        {
                            _mesh.Box(new Vector3(x-side*.062f,baseLine+.36f,z-pitch*.41f+i*pitch*.091f),new Vector3(.017f,.078f,.105f),Pearl);
                        }
                    }
                    else
                    {
                        // Alternating recessed galleries, fins and broad ashlar faces.
                        _mesh.Shell(new Vector3(x-side*.08f,(head+baseLine)*.5f,z),new Vector3(.13f,head-baseLine,pitch-.24f),.032f,CastStone);
                        _mesh.Box(new Vector3(x-side*.155f,head-.68f,z),new Vector3(.03f,1.08f,pitch-.5f),Ink);
                        for (var rib = 0; rib < 12; rib++)
                            _mesh.Box(new Vector3(x-side*.186f,head-.68f,z+(rib-5.5f)*((pitch-.75f)/12f)),new Vector3(.065f,1.08f,.095f),Alloy);
                        _mesh.Box(new Vector3(x-side*.155f,baseLine+.31f,z),new Vector3(.025f,.34f,pitch-.28f),Directorate);
                        Mark(new Vector3(x-side*.17f,2.4f,z),$"{_floor:00}  /  {(char)('A'+j)}",.7f,Ink,side*90f);
                    }

                    _mesh.Shell(new Vector3(x-side*.073f,baseLine*.56f,z),new Vector3(.15f,baseLine*.8f,pitch-.045f),.065f,Zinc);
                    _mesh.Box(new Vector3(x-side*.11f,.13f,z),new Vector3(.09f,.14f,pitch-.06f),Graphite);
                    _mesh.Box(new Vector3(x-side*.125f,baseLine,z),new Vector3(.13f,.08f,pitch-.13f),Alloy);
                    _mesh.Box(new Vector3(x-side*.16f,.215f,z),new Vector3(.04f,.035f,pitch*.68f),IsAnnex ? Strip : s_honey,Surface.Luminous,.68f);
                    _mesh.Box(new Vector3(x-side*.085f,h-.5f,z),new Vector3(.18f,.82f,pitch-.06f),j%3 == 0 ? Directorate : CastStone);
                    _mesh.Box(new Vector3(x-side*.16f,h-.97f,z),new Vector3(.15f,.082f,pitch-.19f),IsAnnex ? Strip : s_honey,Surface.Luminous,j%3==1 ? .13f : 1.7f);
                    _mesh.Shell(new Vector3(x-side*.145f,h*.5f,j*pitch),new Vector3(.26f,h-.1f,.33f),.08f,Alloy);
                    _mesh.Box(new Vector3(x-side*.286f,h*.46f,j*pitch),new Vector3(.045f,h*.76f,.145f),Graphite);
                    _mesh.Beam(new Vector3(x-side*.17f,h-1.6f,z),new Vector3(x-side*1.75f,h-.035f,z),.34f,.20f,Ivory);
                    _mesh.Beam(new Vector3(x-side*.18f,h-1.83f,z),new Vector3(x-side*1.94f,h-.07f,z),.22f,.13f,Iron);

                    var track = side*w*.53f;
                    _mesh.Box(new Vector3(track,h-.065f,z),new Vector3(1.25f,.125f,pitch-.08f),Iron);
                    _mesh.Box(new Vector3(track,h-.13f,z),new Vector3(.79f,.075f,pitch-.25f),Ink);
                    _mesh.Box(new Vector3(track,h-.175f,z),new Vector3(.38f,.044f,pitch-.42f),IsAnnex ? Strip : Pearl,Surface.Luminous,(j+_plan)%3==1 ? .095f : 2.45f);
                    _mesh.Box(new Vector3(track+side*.69f,h-.142f,z),new Vector3(.054f,.045f,pitch-.06f),Zinc);
                    _mesh.Box(new Vector3(track-side*.73f,h-.142f,z),new Vector3(.063f,.045f,pitch-.11f),_theme);
                    _mesh.Box(new Vector3(side*w*.795f,h-.08f,z),new Vector3(w*.31f,.16f,pitch-.14f),_hour < -.5f ? Iron : Zinc);
                    _mesh.Box(new Vector3(side*1.16f,h-.06f,z),new Vector3(.048f,.07f,pitch-.09f),Alloy);
                    _mesh.Box(new Vector3(side*.82f,h-.058f,z),new Vector3(.075f,.07f,pitch-.09f),Iron);
                    var longitudinal = w*.786f;
                    _mesh.Panel(new Vector3(side*longitudinal,.008f,z),Vector3.right*.39f,Vector3.forward*(pitch-.035f),Graphite);
                    _mesh.Panel(new Vector3(side*(longitudinal+.26f),.009f,z),Vector3.right*.081f,Vector3.forward*(pitch-.11f),Zinc);
                    _mesh.Panel(new Vector3(side*(longitudinal-.25f),.009f,z),Vector3.right*.04f,Vector3.forward*(pitch-.08f),Ivory);
                    for (var index = -4; index <= 4; index++)
                    {
                        _mesh.Panel(new Vector3(side*longitudinal,.012f,z+index*.365f),Vector3.right*.26f,Vector3.forward*.055f,Alloy);
                    }
                }
                // Long uninterrupted floor sight lines and the cut-out lane by the entrance.
                _mesh.Panel(new Vector3(side*1.65f,.012f,l*.5f),Vector3.right*.065f,Vector3.forward*(l-1f),Ivory);
                _mesh.Panel(new Vector3(side*1.8f,.014f,l*.5f),Vector3.right*.032f,Vector3.forward*(l-1f),Iron);
                for (var z = 2.9f; z < l-1; z+=2.4f)
                    _mesh.Panel(new Vector3(side*1.49f,.011f,z),Vector3.right*.075f,Vector3.forward*.51f,Cyan,Surface.Luminous,.85f);
            }
            for (var i = 0; i < spans; i++)
            {
                _mesh.Box(new Vector3(0,h-.065f,(i+.5f)*pitch),new Vector3(w*.91f,.125f,pitch-.12f),i%3==0 ? Iron : Graphite);
                _mesh.Box(new Vector3(0,h-.19f,i*pitch),new Vector3(w*1.85f,.20f,.22f),Ink);
                _mesh.Box(new Vector3(0,h-.29f,i*pitch),new Vector3(w*.77f,.025f,.074f),Alloy);
            }
            for (var i = 0; i < 3; i++)
            {
                var z = 3.9f + i*.34f;
                for (var side = -1; side <= 1; side += 2)
                {
                    _mesh.Beam(new Vector3(side*.40f,.017f,z),new Vector3(0,.017f,z+.22f),.13f,.009f, i==2 ? Cyan : Ivory,Surface.Luminous,.74f);
                }
            }
            EndWall(1);
            EndWall(-1);
        }

        private void EndWall(int sign)
        {
            var z = sign > 0 ? _length-.249f : .249f;
            var h = _roof;
            var w = _halfWidth;
            var edge = (_halfWidth-2.4f)*.5f;
            var paint = sign > 0 ? Directorate : CastStone;
            for (var side = -1; side <= 1; side += 2)
            {
                var x = side*(2.4f+edge);
                _mesh.Box(new Vector3(x,h*.5f,z),new Vector3(2*edge+.02f,h,.035f),Graphite);
                _mesh.Shell(new Vector3(x+side*.19f,h*.49f,z-sign*.068f),new Vector3(2*edge-.7f,h*.957f,.15f),.063f,side < 0 ? paint : CastStone);
                _mesh.Box(new Vector3(x+side*.18f,h*.18f,z-sign*.163f),new Vector3(2*edge-.76f,h*.23f,.049f),Iron);
                _mesh.Box(new Vector3(x,h*.19f,z-sign*.21f),new Vector3(edge*1.34f,.062f,.044f),Alloy);
                for (int rib=0;rib<6;rib++)
                {
                    float crown = side * (3.15f+(edge*2-1.6f)*(rib+.5f)/6f);
                    _mesh.Box(new Vector3(crown,h*.90f,z-sign*.201f),new Vector3(.122f,h*.18f,.142f),Iron);
                    _mesh.Box(new Vector3(crown,h*.843f,z-sign*.28f),new Vector3(.053f,h*.043f,.035f),
                        side<0?s_honey:Strip,Surface.Luminous,1.77f);
                }
                _mesh.Box(new Vector3(side*2.7f,h*.5f,z-sign*.17f),new Vector3(.56f,h,.22f),Ink);
                _mesh.Box(new Vector3(side*2.81f,1.85f,z-sign*.33f),new Vector3(.21f,3.54f,.17f),Ivory);
                _mesh.Box(new Vector3(side*2.54f,1.87f,z-sign*.29f),new Vector3(.076f,3.34f,.037f),Cyan,Surface.Interlock,1.5f);
                for (var i = 0; i < 4; i++)
                    _mesh.Box(new Vector3(side*(w-.38f-i*.18f),h*.51f,z-sign*.16f),new Vector3(.067f,h*.90f,.14f),Iron);
            }
            _mesh.Box(new Vector3(0,(h+3.6f)*.5f,z),new Vector3(4.84f,h-3.6f,.06f),Graphite);
            _mesh.Box(new Vector3(0,3.8f,z-sign*.16f),new Vector3(5.5f,.39f,.27f),Ink);
            _mesh.Box(new Vector3(0,3.635f,z-sign*.30f),new Vector3(4.76f,.056f,.048f),Cyan,Surface.Interlock,1.8f);
            Mark(new Vector3(0,3.837f,z-sign*.31f),sign > 0 ? (Lounge ? "DEPARTURES" : "TRANSFER     /     ASCEND") : (Lounge ? "MERIDIAN     /     REST" : "ENTRY     /     SEALED"),.23f,Pearl,sign < 0 ? 180 : 0);
            if (sign > 0)
            {
                Mark(new Vector3(-2.51f-edge,h*.59f,z-.177f),Lounge ? "L" : $"{_floor:00}",Mathf.Min(4.2f,h*.47f),Pearl,0,true);
                Mark(new Vector3(2.51f+edge,h*.565f,z-.177f),Lounge?"CONCOURSE":"MERIDIAN",edge*.255f,Ink,0,true);
                Mark(new Vector3(2.5f+edge,h*.458f,z-.177f),Lounge ? "REST   /   OPTIONAL PRACTICE" : _room.Encounter.RoomName.ToUpperInvariant(),edge*.092f,Ink);
            }
        }

        private void Mark(Vector3 pos, string text, float size, Color32 color, float yaw = 0, bool heavy = false)
        {
            var go = new GameObject("Stencil " + text);
            go.transform.SetParent(_surround, false);
            var label = go.AddComponent<TextMeshPro>();
            label.rectTransform.sizeDelta = new Vector2(30,8);
            label.transform.SetLocalPositionAndRotation(pos, Quaternion.Euler(0,yaw,0));
            label.fontSize = size*10;
            label.text = text;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = heavy ? FontStyles.Bold : FontStyles.Normal;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.characterSpacing = heavy ? -3 : 6;
            label.raycastTarget = false;
        }
    }
}


