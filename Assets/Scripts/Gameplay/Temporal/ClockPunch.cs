using UnityEngine;
using static Overtime.MeridianPalette;

namespace Overtime
{
    internal enum PunchDie { Seal, Ledger, Split, Cross, Shutter, Switchback }

    // An occupancy check, not a homing shot. The ring is stamped once, in room coordinates.
    // The safe space at the centre of Split is just as real as the bright outer ring.
    internal sealed class ClockPunch : TemporalActor<ClockPunch.Stamp>
    {
        internal struct Stamp
        {
            internal bool Armed, Hit;
            internal HazardPhase Phase;
            internal float Remaining;
            internal Vector3 Center;
            internal int Cycle;
        }

        internal const float Telegraph = 1.36f;
        internal const float Pulse = .245f;
        internal const float Radius = 2.15f;
        internal const float Gap = 1.26f;
        internal const float Width = 4.35f;
        internal const float Depth = 1.31f;
        private const float SplitOuter = 3.80f;
        private const float First = 3.15f;
        private TemporalDirector _director;
        private EncounterController _room;
        private Material _material;
        private MeshRenderer _outline;
        private MeshRenderer _count;
        private MeshRenderer _flash;
        private ShiftScore _score;
        private float _halfWidth;
        private float _length;
        private float _mercy;
        private Stamp _now;
        private int _seed;
        private int _receipt;
        private int _damage;
        private double _refundEnds;

        internal PunchDie Pattern { get; private set; }
        internal Stamp State => _now;
        internal bool Refunded => _refundEnds > Time.unscaledTimeAsDouble;
        internal bool OnTarget => (_now.Phase is HazardPhase.Warning or HazardPhase.Active) && Exposed();

        internal void Bind(TemporalDirector director, EncounterController room, Material material, int seed, int id,
            int depth, float halfWidth, float length)
        {
            _director = director;
            _room = room;
            _material = material;
            _halfWidth = halfWidth;
            _length = length;
            _seed = seed & 0x7fffffff;
            _receipt = 400000000 + id;
            Pattern = SelectPattern(_seed);
            _damage = Mathf.Clamp(5+depth,7,10);
            Build();
        }

        internal override void ResetState()
        {
            _now = new Stamp { Armed = true, Remaining = First + (_seed%9)*.117f };
            _mercy = 0f;
            _refundEnds = 0d;
            Display();
        }

        internal void Disarm()
        {
            _now = default;
            _refundEnds = 0d;
            Display();
        }

        internal override void Simulate(float step)
        {
            if (!_now.Armed || _room.State != EncounterState.Active) return;
            _mercy = Mathf.Max(0f,_mercy-step);
            _now.Remaining -= step;
            if (_now.Remaining <= 0f)
            {
                if (_now.Phase == HazardPhase.Warning)
                {
                    _now.Phase = HazardPhase.Active;
                    _now.Remaining += Pulse;
                    Cue(true);
                }
                else if (_now.Phase == HazardPhase.Active)
                {
                    // Changing gravity before the stamp lands refunds energy once per room.
                    // Replaying the stamp cannot pay it twice or count as a takedown.
                    if (!_now.Hit && _mercy <= 0f && _director.CanDamagePlayer && _director.Energy != null &&
                        _director.Energy.Current < _director.Energy.Maximum - 1f &&
                        Vector3.Dot(_director.PlayerCapsule.transform.up,transform.up) < .20f &&
                        _director.Energy.CreditOnce(_receipt, 5f))
                    {
                        _refundEnds = Time.unscaledTimeAsDouble + 1.3;
                        _director.Sound(FieldCue.RareLoot, _director.PlayerCapsule.transform.position);
                    }
                    _now.Phase = HazardPhase.Recovery;
                    _now.Remaining += 4.45f + ((_seed%7 + _now.Cycle*3)%7)*.23f;
                }
                else
                {
                    var capsule = _director.PlayerCapsule;
                    var point = transform.InverseTransformPoint(capsule.transform.TransformPoint(capsule.center));
                    if (!_director.CanDamagePlayer || point.y > 1.5f || point.z < 4.15f || point.z > _length-3.5f)
                    {
                        _now.Remaining = .65f;
                        return;
                    }
                    var extent = Footprint(Pattern, _now.Cycle + 1);
                    float xx = extent.x, zz = extent.y;
                    _now.Center = new Vector3(Mathf.Clamp(point.x,-_halfWidth+xx+.42f,_halfWidth-xx-.42f),.034f,
                        Mathf.Clamp(point.z,3.8f+zz,_length-2.95f-zz));
                    _now.Phase = HazardPhase.Warning;
                    _now.Cycle++;
                    _now.Remaining += Telegraph;
                    _now.Hit = false;
                    Cue(false);
                }
                Display();
            }
            if (_now.Phase != HazardPhase.Active || _now.Hit || _mercy > 0f || !_director.CanDamagePlayer || !Exposed()) return;
            if (_director.DamagePlayer(_damage,transform.TransformPoint(_now.Center))) _now.Hit = true;
        }

        private void Cue(bool active)
        {
            if (_score == null) _score = FindAnyObjectByType<ShiftScore>();
            var p = transform.TransformPoint(_now.Center);
            if (_score != null) _score.Trigger(p,active);
            else _director.Sound(active ? FieldCue.GridLive : FieldCue.TrapWarn,p);
        }

        private bool Exposed()
        {
            var c = _director.PlayerCapsule;
            var center = transform.InverseTransformPoint(c.transform.TransformPoint(c.center));
            var reach = Mathf.Abs(Vector3.Dot(transform.up,c.transform.up)) * (c.height*.5f-c.radius) + c.radius;
            // Deliberately test the projected player's centre, not the capsule's outer edge.
            // A toe that touches the paint is safe. Jumping .32m clears every die.
            return center.y-reach < .32f && Contains(Pattern, ToDie(Pattern, _now.Cycle, center-_now.Center));
        }

        internal static PunchDie SelectPattern(int seed) => (PunchDie)((seed & int.MaxValue) % 6);

        // These three dies print the same rectangular bands in both artwork and gameplay.
        // Each cast is frozen at warning time. Orientation derives from the recorded cycle;
        // it must not change on restore, frame rate changes or player movement.
        private static bool Turn(PunchDie die, int cycle) =>
            (die is PunchDie.Shutter or PunchDie.Switchback) && (cycle & 1) == 0;
        internal static Vector3 ToDie(PunchDie die, int cycle, Vector3 delta) =>
            Turn(die, cycle) ? new Vector3(-delta.z, delta.y, delta.x) : delta;

        internal static Vector2 Footprint(PunchDie die, int cycle)
        {
            if (die == PunchDie.Ledger) return new Vector2(Width, Depth);
            if (die == PunchDie.Seal) return Vector2.one * Radius;
            if (die == PunchDie.Split) return Vector2.one * SplitOuter;
            Vector2 size = Vector2.zero;
            foreach (var b in Bars(die))
                size = Vector2.Max(size, Vector2.Max(-b.min,b.max));
            return Turn(die,cycle) ? new Vector2(size.y,size.x) : size;
        }

        // Open quadrants; three long lanes with two safe gaps; a zigzag with
        // alternating pockets. X and Y in Rect refer to the room's X and Z.
        private static readonly Rect[] s_cross =
        {
            new(-3.64f,-.58f,7.28f,1.16f),
            new(-.58f,-3.64f,1.16f,7.28f)
        };
        private static readonly Rect[] s_shutter =
        {
            new(-2.87f,-3.85f,.88f,7.70f), new(-.44f,-3.85f,.88f,7.70f),
            new(1.99f,-3.85f,.88f,7.70f)
        };
        private static readonly Rect[] s_switchback =
        {
            new(-3.76f,-2.62f,4.52f,1.42f), new(-.76f,-1.2f,1.52f,2.4f),
            new(-.76f,1.2f,4.52f,1.42f)
        };

        internal static Rect[] Bars(PunchDie die) => die switch
        {
            PunchDie.Cross => s_cross,
            PunchDie.Shutter => s_shutter,
            PunchDie.Switchback => s_switchback,
            _ => System.Array.Empty<Rect>()
        };

        internal static bool Contains(PunchDie die, Vector3 p)
        {
            if (die == PunchDie.Ledger) return Mathf.Abs(p.x) < Width && Mathf.Abs(p.z) < Depth;
            if (die is not (PunchDie.Split or PunchDie.Seal))
            {
                foreach (var box in Bars(die))
                    if (p.x > box.xMin && p.x < box.xMax && p.z >= box.yMin && p.z < box.yMax) return true;
                return false;
            }
            var radiusSquared = p.x*p.x + p.z*p.z;
            return die == PunchDie.Seal ? radiusSquared < Radius*Radius
                : radiusSquared > Gap*Gap && radiusSquared < SplitOuter*SplitOuter;
        }

        private void Display()
        {
            var warning = _now.Phase == HazardPhase.Warning;
            var firing = _now.Phase == HazardPhase.Active;
            _outline.enabled = warning || firing;
            _flash.enabled = firing;
            _count.enabled = warning;
            if (!warning && !firing) return;
            var orientation = Turn(Pattern,_now.Cycle) ? Quaternion.Euler(0,90,0) : Quaternion.identity;
            _outline.transform.localRotation = _flash.transform.localRotation = _count.transform.localRotation = orientation;
            _outline.transform.localPosition = _now.Center;
            _count.transform.localPosition = _now.Center;
            _flash.transform.localPosition = _now.Center;
            UpdateGauge();
        }

        private void UpdateGauge()
        {
            if (_now.Phase != HazardPhase.Warning) return;
            var scale = Mathf.Lerp(.1f,1f,Mathf.Clamp01(_now.Remaining/Telegraph));
            if (Pattern == PunchDie.Split) scale = Mathf.Lerp(Gap / SplitOuter,1f,scale);
            _count.transform.localScale = Pattern == PunchDie.Ledger ? new Vector3(1f,1f,scale) : new Vector3(scale,1f,scale);
        }

        internal override void Present(TemporalTimeline timeline, TemporalMode mode, bool showTraces) => UpdateGauge();
        private protected override Stamp CaptureState() => _now;

        private protected override void RestoreState(in Stamp snapshot)
        {
            _now = snapshot;
            // Landing inside a pulse on a new branch is not a surprise hit.
            _mercy = Pulse+.12f;
            _refundEnds = 0d;
            Display();
        }

        private static void BuildBar(MeridianMesh face, MeridianMesh strike, Rect bar)
        {
            var c = new Vector3(bar.center.x,0f,bar.center.y);
            var q = bar.height > bar.width ? Quaternion.Euler(0f,90f,0f) : Quaternion.identity;
            float w = Mathf.Max(bar.width,bar.height), d = Mathf.Min(bar.width,bar.height);
            for (int side=-1; side<=1; side+=2)
            {
                face.Box(c+q*new Vector3(0,0,side*(d-.075f)*.5f),
                    new Vector3(w,.03f,.075f),Amber,Surface.Luminous,2.2f,q);
                face.Box(c+q*new Vector3(side*(w-.075f)*.5f,0,0),
                    new Vector3(.075f,.03f,d),Amber,Surface.Luminous,2.2f,q);
                strike.Box(c+q*new Vector3(0,.122f,side*(d-.045f)*.5f),
                    new Vector3(w,.244f,.045f),Hot,Surface.Luminous,2.75f,q);
            }
            int teeth = Mathf.CeilToInt(w/.37f);
            for (int tooth=0; tooth<teeth; tooth++)
            {
                float x = w*((tooth+.5f)/teeth-.5f);
                face.Beam(c+q*new Vector3(x-.115f,.009f,-d*.43f),
                    c+q*new Vector3(x+.115f,.009f,d*.43f),.055f,.014f,Amber,Surface.Luminous,1.34f);
                strike.Box(c+q*new Vector3(x,.08f,0),new Vector3(.164f,.16f,d),Amber,Surface.Luminous,2.17f,q);
            }
        }

        private void Build()
        {
            var face = new MeridianMesh();
            var active = new MeridianMesh();
            var count = new MeridianMesh();
            var flat = Quaternion.Euler(90f,0f,0f);
            var zero = Vector3.zero;
            var bars = Bars(Pattern);
            if (bars.Length != 0)
            {
                foreach (var bar in bars) BuildBar(face,active,bar);
                // The countdown shrinks on the centre tile only. It never marks a safe lane.
                count.Arc(Vector3.up*.052f,.385f,.047f,.023f,0,360,Hot,flat,Surface.Luminous,2.5f);
            }
            else if (Pattern == PunchDie.Ledger)
            {
                for (var side=-1; side<=1; side+=2)
                {
                    face.Box(new Vector3(0,0,side*(Depth-.04f)),new Vector3(Width*2,.031f,.08f),Amber,Surface.Luminous,2.1f);
                    face.Box(new Vector3(side*(Width-.04f),0,0),new Vector3(.08f,.031f,Depth*2),Amber,Surface.Luminous,2.1f);
                    count.Box(new Vector3(0,.034f,side*Depth),new Vector3(2f*Width,.023f,.047f),Hot,Surface.Luminous,2.4f);
                }
                for (var i=-9; i<=9; i++)
                {
                    face.Beam(new Vector3(i*.43f-.39f,.007f,-Depth),new Vector3(i*.43f+.39f,.007f,Depth),.046f,.012f,Amber,Surface.Luminous,1.0f);
                    active.Box(new Vector3(i*.43f,.117f,0),new Vector3(.12f,.225f,Depth*2),Hot,Surface.Luminous,1.92f);
                }
            }
            else
            {
                var radius = Pattern == PunchDie.Seal ? Radius : SplitOuter;
                var inner = Pattern == PunchDie.Seal ? .24f : Gap;
                face.Arc(zero,radius,.066f,.032f,0,360,Amber,flat,Surface.Luminous,2f);
                face.Arc(zero,inner+.04f,.04f,.023f,0,360,Pattern == PunchDie.Seal ? Amber : Cyan,flat,Surface.Luminous,1.6f);
                count.Arc(Vector3.up*.039f,radius,.042f,.018f,0,360,Hot,flat,Surface.Luminous,2.45f);
                for (var i=0; i<24; i++)
                {
                    var q = Quaternion.Euler(0,15*i,0);
                    face.Box(q*new Vector3(0,.011f,radius-.19f),new Vector3(.11f,.016f,.19f),Amber,Surface.Luminous,1.73f,q);
                    face.Box(q*new Vector3(0,.005f,(radius+inner)*.5f),new Vector3(.017f,.012f,radius-inner),Amber,Surface.Luminous,.91f,q);
                    active.Arc(Vector3.up*.11f,radius,radius-inner,.203f,i*15,i*15+7,Amber,flat,Surface.Luminous,1.93f);
                }
                active.Arc(Vector3.up*.15f,radius,.041f,.274f,0,360,Hot,flat,Surface.Luminous,2.21f);
            }
            _outline = face.Bake(transform,"Timecard / footprint",_material);
            _count = count.Bake(transform,"Timecard / countdown",_material);
            _flash = active.Bake(transform,"Timecard / release",_material);
            Display();
        }
    }
}
