using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    // A suspended registry press. The jaws are not a platform; the authored surfaces remain the traversal route.
    internal sealed class MeridianRegistrar : TemporalActor<MeridianRegistrar.Record>, ICombatDamageable
    {
        internal const float AuditFraction = .62f;
        internal const float FastFraction = .35f;
        internal enum Pattern { Index, Divide, Audit }
        internal enum Beat { Dormant, Tell, Stroke, Open, Collapse, Done }
        internal struct Record
        {
            internal Beat Beat;
            internal Pattern Pattern;
            internal int Cycle;
            internal float Clock, Health, Mark;
            internal bool Hit;
        }

        private TemporalDirector _director;
        private Record _record;
        private int _offset;
        private float _width, _length, _ceiling, _grace;
        private Vector3 _center;
        private CombatHealth _health;
        private Transform _engine, _left, _right;
        private readonly BoxCollider[] _nodes = new BoxCollider[3];
        private readonly GameObject[] _lines = new GameObject[2];
        private BoxCollider _body;
        private Material _enamel, _carbon, _pulse, _weak, _warnInk, _liveInk;
        private TMPro.TextMeshPro _label;
        public CombatHealth Health => _health;
        public int RewardId { get; private set; }
        internal bool VictoryReady => _record.Beat == Beat.Done;
        internal bool IsWorldReversing => _director.WorldTimeline?.Direction == TemporalDirection.Reverse;
        internal Record State => _record;

        internal static MeridianRegistrar Attach(RoomRuntime room, TemporalDirector director, int rewardId, int seed)
        {
            var root = new GameObject("RG-02 / REGISTRAR");
            root.transform.SetParent(room.transform, false);
            var boss = root.AddComponent<MeridianRegistrar>();
            boss._director = director;
            boss.RewardId = rewardId;
            boss._offset = (seed & int.MaxValue) % 6;
            var zone = room.Encounter.CombatZone;
            boss._center = root.transform.InverseTransformPoint(zone.transform.TransformPoint(zone.center));
            boss._length = Mathf.Max(3f, zone.size.z * .46f);
            boss._width = Mathf.Max(3f, zone.size.x * .46f);
            boss._ceiling = Mathf.Max(3.25f, boss._center.y + zone.size.y * .5f - .35f);
            boss._center.y = 0f;
            boss._health = root.AddComponent<CombatHealth>();
            boss.Build();
            boss.ResetState();
            return boss;
        }

        internal void Begin()
        {
            if (_record.Beat != Beat.Dormant) return;
            PrepareTell();
            _record.Clock += .8f;
            Display();
        }

        internal void CommitDestruction()
        {
            _record.Beat = Beat.Done;
            _health.Restore(0);
            Display();
        }

        internal override void ResetState()
        {
            _health.Restore(_health.Maximum);
            _record = new Record { Health = _health.PreciseCurrent };
            _grace = 0f;
            Display();
        }

        internal static Pattern SelectPattern(int cycle, int seedOffset, float remaining)
        {
            if (remaining > AuditFraction) return (cycle + seedOffset) % 2 == 0 ? Pattern.Index : Pattern.Divide;
            return (Pattern)((cycle + seedOffset) % 3);
        }

        private void PrepareTell()
        {
            var player = _director.PlayerCapsule;
            var local = transform.InverseTransformPoint(player.transform.TransformPoint(player.center)) - _center;
            _record.Pattern = SelectPattern(_record.Cycle++, _offset, _health.PreciseCurrent / _health.Maximum);
            _record.Mark = Mathf.Clamp(_record.Pattern == Pattern.Divide ? local.z : local.x, -(_record.Pattern == Pattern.Divide ? _length : _width) + 1.2f, (_record.Pattern == Pattern.Divide ? _length : _width) - 1.2f);
            _record.Beat = Beat.Tell;
            _record.Clock = _record.Pattern == Pattern.Audit ? 1.54f : 1.29f;
            _record.Hit = false;
            _director.Sound(FieldCue.TrapWarn, transform.TransformPoint(_center));
        }

        internal override void Simulate(float step)
        {
            if (_record.Beat is Beat.Dormant or Beat.Done) return;
            _grace = Mathf.Max(0f, _grace - step);
            _record.Clock -= step;
            if (_record.Clock <= 0f)
            {
                switch (_record.Beat)
                {
                    case Beat.Tell:
                        _record.Beat = Beat.Stroke;
                        _record.Clock += .27f;
                        _director.Sound(FieldCue.GridLive, transform.TransformPoint(_center));
                        break;
                    case Beat.Stroke:
                        _record.Beat = Beat.Open;
                        _record.Clock += _health.PreciseCurrent > FastFraction * _health.Maximum ? 2.8f : 2.45f;
                        break;
                    case Beat.Open: PrepareTell(); break;
                    case Beat.Collapse: _record.Beat = Beat.Done; break;
                }
                Display();
            }

            if (_record.Beat != Beat.Stroke || _record.Hit || _grace > 0f || !_director.CanDamagePlayer) return;
            var player = _director.PlayerCapsule;
            var local = transform.InverseTransformPoint(player.transform.TransformPoint(player.center)) - _center;
            var reach = Mathf.Abs(Vector3.Dot(transform.up, player.transform.up)) * (player.height * .5f - player.radius) + player.radius;
            if (Mathf.Abs(local.x) > _width + .4f || Mathf.Abs(local.z) > _length + .4f) return;
            if (Exposed(_record.Pattern, local, reach, _record.Mark, _ceiling))
                _record.Hit = _director.DamagePlayer(_record.Pattern == Pattern.Audit ? 28 : 20, transform.TransformPoint(_center + Vector3.up * 2f));
        }

        internal static bool Exposed(Pattern pattern, Vector3 local, float reach, float mark, float ceiling)
        {
            if (pattern == Pattern.Divide)
                return (local.y - reach < 1.25f || local.y + reach > ceiling - 1.25f) && Mathf.Abs(local.z - mark) < 1.7f;
            if (pattern == Pattern.Audit)
                return local.y - reach < 1.43f && Mathf.Abs(local.x - mark) > 1.55f;
            return local.y - reach < 1.68f && Mathf.Abs(local.x - mark) < 1.75f;
        }

        public DamageResult Hit(Collider collider, float amount, bool reducedMotion, out bool weakPoint)
        {
            weakPoint = false;
            if (!_health.Alive || _record.Beat == Beat.Dormant || !_director.CanAffectWorld) return default;
            weakPoint = _record.Beat == Beat.Open && collider == _nodes[(int)_record.Pattern];
            // Normalize ordinary weapon damage against a compact percent-health record. Closed armor is not the intended kill route.
            var hit = _health.ApplyFractionalDamage(Mathf.Max(0f, amount) * (weakPoint ? .16f : .004f));
            _record.Health = _health.PreciseCurrent;
            if (hit.Killed)
            {
                _record.Beat = Beat.Collapse;
                _record.Clock = 1.4f;
                Display();
            }
            // Keep player damage feedback in weapon units, not percentages.
            return new DamageResult(hit.PreciseAmount * 6.25f, hit.Killed);
        }

        internal override void CollectColliders(List<Collider> colliders)
        {
            colliders.Add(_body);
            colliders.AddRange(_nodes);
        }

        private protected override Record CaptureState() => _record;
        private protected override void RestoreState(in Record snapshot)
        {
            _record = snapshot;
            _health.RestorePrecise(snapshot.Health);
            _grace = .44f;
            Display();
        }

        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces)
        {
            var open = _record.Beat == Beat.Open;
            var travel = open ? .48f : _record.Beat == Beat.Tell ? .1f + .12f * Mathf.Clamp01(_record.Clock) : 0f;
            _left.localPosition = new Vector3(-1.16f-travel, 0, 0);
            _right.localPosition = new Vector3(1.16f+travel, 0, 0);
            var p = _engine.localPosition;
            p.y = _record.Beat is Beat.Collapse or Beat.Done ? 2.1f - (1f - Mathf.Clamp01(_record.Clock/1.4f)) * 1.2f : 2.1f;
            _engine.localPosition = p;
        }

        private void Display()
        {
            var active = _record.Beat is Beat.Tell or Beat.Stroke;
            for (int i=0; i<_nodes.Length; i++)
                _nodes[i].gameObject.SetActive(_record.Beat == Beat.Open && (int)_record.Pattern == i);
            _body.enabled = _health.Alive;
            foreach (var line in _lines) line.SetActive(active);
            if (active)
            {
                if (_record.Pattern == Pattern.Audit)
                {
                    var lo = _record.Mark - 1.55f;
                    var hi = _record.Mark + 1.55f;
                    PlaceLine(0, (_width+lo)*.5f, _length*2, (lo-_width)*.5f, 0, .015f);
                    PlaceLine(1, (_width-hi)*.5f, _length*2, (hi+_width)*.5f, 0, .015f);
                }
                else if (_record.Pattern == Pattern.Divide)
                {
                    PlaceLine(0, _width, 3.4f, 0, _record.Mark, .015f);
                    PlaceLine(1, _width, 3.4f, 0, _record.Mark, _ceiling);
                }
                else
                {
                    PlaceLine(0, 1.75f, _length*2, _record.Mark, 0, .015f);
                    _lines[1].SetActive(false);
                }
            }

            _label.text = _record.Beat switch
            {
                Beat.Dormant => "RG-02   /   REGISTRAR",
                Beat.Tell => _record.Pattern switch { Pattern.Index => "INDEX  /  LEAVE STRIPE", Pattern.Divide => "DIVIDE  /  MOVE OFF BAND", _ => "AUDIT  /  SAFE IN GAP" },
                Beat.Stroke => "PRESS  /  LIVE",
                Beat.Open => "COUNTERSIGN   /   OPEN PORT",
                _ => "RECORD VOID"
            };
        }

        private void PlaceLine(int index, float half, float length, float x, float z, float y)
        {
            var line = _lines[index].transform;
            line.localPosition = _center + new Vector3(x,y,z);
            // Three visible edges and a dashed lane, not a luminous filled screen.
            line.localScale = new Vector3(Mathf.Max(.04f,half*2f),1f,length);
            var renderer = line.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _record.Beat == Beat.Stroke ? _liveInk : _warnInk;
        }

        private void Build()
        {
            _enamel = Paint(new Color(.77f,.80f,.77f), .1f);
            _carbon = Paint(new Color(.09f,.13f,.18f), .12f);
            _pulse = Paint(new Color(.96f,.38f,.10f), 1.2f);
            _weak = Paint(new Color(.15f,.95f,.83f), 1.7f);
            _warnInk = LineInk(new Color(1f,.44f,.12f));
            _liveInk = LineInk(new Color(1f,.69f,.35f));
            _engine = new GameObject("Suspended spindle").transform;
            _engine.SetParent(transform,false);
            _engine.localPosition = _center + Vector3.up * 2.1f;
            var frame = Block(_engine, "Impact platen", Vector3.zero, new Vector3(1.8f,1.7f,1.06f),_carbon);
            _body = frame.AddComponent<BoxCollider>();
            _left = Block(_engine,"Ivory jaw / L",new Vector3(-1.16f,0,0),new Vector3(.62f,2.5f,1.43f),_enamel).transform;
            _right = Block(_engine,"Ivory jaw / R",new Vector3(1.16f,0,0),new Vector3(.62f,2.5f,1.43f),_enamel).transform;
            Block(_engine,"Registration spindle",new Vector3(0,1.63f,0),new Vector3(.38f,1.65f,.36f),_carbon);
            Block(_engine,"Hanging header",new Vector3(0,1.22f,.02f),new Vector3(2.9f,.25f,.72f),_enamel);
            Block(_engine,"Feed return",new Vector3(0,-.69f,.13f),new Vector3(2.36f,.22f,1.02f),_carbon);
            Block(_engine,"Name strip",new Vector3(0,.99f,-.559f),new Vector3(1.62f,.21f,.05f),_carbon);
            Engrave(_engine,"M E R I D I A N     /     R G - 0 2",new Vector3(0,.99f,-.597f),.13f);
            for(int i=0;i<5;i++)
            {
                float x=(i-2)*.215f;
                Block(_engine,"Gate at datum",new Vector3(x,.69f,-.61f),new Vector3(.15f,.31f,.14f),_enamel);
                Block(_engine,"Indexed tooth",new Vector3(x,.69f,-.697f),new Vector3(.081f,.198f,.043f),_pulse);
            }
            for(int side=-1;side<=1;side+=2)
            {
                var jaw=side<0?_left:_right;
                Block(jaw,"Insulator face",new Vector3(0,-.015f,-.52f),new Vector3(.71f,.76f,.13f),_carbon);
                for(int fin=0;fin<6;fin++)
                    Block(jaw,"Counterweight fin "+fin,new Vector3(0,.31f-fin*.112f,-.605f),new Vector3(.64f,.037f,.15f),_enamel);
                Block(jaw,"Alignment tell",new Vector3(-side*.205f,-.31f,-.66f),new Vector3(.16f,.071f,.04f),_pulse);
                Block(jaw,"Jaw foot",new Vector3(0,-.465f,.035f),new Vector3(1.09f,.091f,1.10f),_carbon);
                Engrave(jaw,side<0?"A":"B",new Vector3(0,.358f,-.678f),.133f);
                for (int i=0;i<3;i++)
                {
                    float x=side*(.97f+i*.15f);
                    var strut=Block(_engine,"Compressed link",new Vector3(x,1.21f+i*.16f,0),new Vector3(.17f,.61f,.31f),_carbon);
                    strut.transform.localRotation=Quaternion.Euler(0,0,-side*37f);
                }
            }
            var ports = new[]{ new Vector3(-.55f,.15f,-.67f), new Vector3(.55f,.15f,-.67f), new Vector3(0,.94f,-.68f) };
            for(int i=0;i<3;i++)
                _nodes[i]=Block(_engine,"Exposed seal "+i, ports[i],new Vector3(.44f,.37f,.24f),_weak).AddComponent<BoxCollider>();

            for (int i=0;i<2;i++)
            {
                var region = new GameObject("Projected hazard boundary");
                region.transform.SetParent(transform,false);
                var v=new List<Vector3>();
                var tri=new List<int>();
                void Strip(float xmin,float xmax,float zmin,float zmax)
                {
                    var a=v.Count;
                    v.Add(new Vector3(xmin,0,zmin)); v.Add(new Vector3(xmin,0,zmax));
                    v.Add(new Vector3(xmax,0,zmax)); v.Add(new Vector3(xmax,0,zmin));
                    tri.AddRange(new[]{a,a+1,a+2,a,a+2,a+3,a+2,a+1,a,a+3,a+2,a});
                }
                Strip(-.5f,-.475f,-.5f,.5f);Strip(.475f,.5f,-.5f,.5f);
                for(int dash=0;dash<12;dash++) Strip(-.032f,.032f,-.5f+dash/12f,-.465f+dash/12f);
                var mesh=new Mesh {name="Registrar lane stencil"};
                mesh.SetVertices(v); mesh.SetTriangles(tri,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                region.AddComponent<MeshFilter>().sharedMesh=mesh;
                region.AddComponent<MeshRenderer>().sharedMaterial=_warnInk;
                _lines[i]=region;
            }
            var label=new GameObject("Safety notice");
            label.transform.SetParent(_engine,false);
            label.transform.localPosition=new Vector3(0,1.78f,-.62f);
            _label=label.AddComponent<TMPro.TextMeshPro>();
            _label.rectTransform.sizeDelta=new Vector2(8,1);
            _label.fontSize=3.9f;
            _label.alignment=TMPro.TextAlignmentOptions.Center;
            _label.color=Color.white;
            label.transform.localScale=Vector3.one*.64f;
        }

        private static void Engrave(Transform parent,string text,Vector3 point,float size)
        {
            var part = new GameObject("Silkscreen");
            part.transform.SetParent(parent,false);
            part.transform.localPosition = point;
            part.transform.localScale = Vector3.one * size;
            var ink = part.AddComponent<TMPro.TextMeshPro>();
            ink.fontSize = 2.18f;
            ink.alignment = TMPro.TextAlignmentOptions.Center;
            ink.rectTransform.sizeDelta = new Vector2(14,2);
            ink.text = text;
            ink.color = new Color(.74f,.86f,.89f);
        }

        private static GameObject Block(Transform parent,string title,Vector3 p,Vector3 s,Material material)
        {
            var item=new GameObject(title);
            item.transform.SetParent(parent,false);item.transform.localPosition=p;item.transform.localScale=s;
            item.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            item.AddComponent<MeshRenderer>().sharedMaterial=material;
            return item;
        }

        private static Material LineInk(Color ink)
        {
            // The stencil has faces on both sides. Keep it unlit so its coincident
            // opposing normals never feed a specular calculation or a bloom burst.
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", ink);
            return material;
        }

        private static Material Paint(Color tint,float emission)
        {
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color=tint; material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor",tint*emission);
            return material;
        }

        private void OnDestroy()
        {
            foreach(var line in _lines)
                if(line != null) Destroy(line.GetComponent<MeshFilter>().sharedMesh);
            Destroy(_enamel);Destroy(_carbon);Destroy(_pulse);Destroy(_weak);
            Destroy(_warnInk);Destroy(_liveInk);
        }
    }
}
