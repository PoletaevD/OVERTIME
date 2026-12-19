using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Overtime
{
    // Cosmetic only. Every active fleck is the exit point of a real incident/facet/reflected ray
    // through the surveyed 38 m shell; no Physics.Raycast, render textures, runtime probes or particle RNG.
    internal sealed class DeadAirStageLighting : IDisposable
    {
        internal const float MirrorRadius = 1.10f;
        internal const int FacetCount = 6 * 8 * 8;
        internal const int VertexBudget = 3072;
        private const float SkinInset = .012f; // Rigid navigation R19, base visible plaster R19.05.
        private const int BeamSides = 12;
        private const int MirrorCount = 2;
        private static readonly int s_portrait = Shader.PropertyToID("_StagePortrait");
        private static readonly int s_base = Shader.PropertyToID("_BaseColor");
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        private static readonly Vector3 s_ballAnchor = new(-2.0f, 13.35f, 1.7f);
        private static readonly Vector3[] s_belt = {
            new(-12.15f, 10.05f, 1.80f), new(11.20f, 10.80f, -1.65f),
            new(1.65f, 11.30f, -10.75f), new(-2.10f, 9.95f, 12.00f),
            new(-11.55f,-8.25f,-2.75f), new(10.55f,-7.10f,4.20f)
        };
        private static readonly Vector3[] s_facets = MakeFacets();
        private static readonly Vector2[] s_ring = Ring(BeamSides);
        private static readonly MeshUpdateFlags s_upload = MeshUpdateFlags.DontRecalculateBounds |
            MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontResetBoneBounds;

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            internal Vector3 Position;
            internal Vector3 Normal;
            internal Color Tint;
            // Fleck: square UV and shape=0. Cone: longitudinal, cross-section radius in metres and shape=1.
            internal Vector4 Shape;
        }

        internal readonly struct Look
        {
            internal readonly Color Key, Echo;
            internal readonly float Brightness, BeamAmount, Sweep, Turn;
            internal Look(Color key, Color echo, float brightness, float beam, float sweep, float turn)
            {
                Key = key; Echo = echo; Brightness = brightness; BeamAmount = beam; Sweep = sweep; Turn = turn;
            }
        }

        private sealed class Fixture
        {
            internal Transform Lens, Tilt;
            internal Renderer[] LensArt;
            internal Quaternion MountBasis;

            internal void Aim(Vector3 direction, Vector3 up)
            {
                if (Tilt != null) Tilt.rotation = Quaternion.LookRotation(direction, up) * MountBasis;
            }
        }

        private readonly Transform _anchor, _root, _rotor;
        private readonly Transform _mirrorCenter;
        private readonly Renderer[] _mirrorArt;
        private readonly Material[][] _mirrorOpaque, _mirrorTransparent;
        private readonly System.Collections.Generic.Dictionary<Material,Material> _ghostFinishes = new();
        private float _mirrorTransparency;
        private readonly DeadAirAfterlife _venueGlass;
        private readonly bool _night;
        private readonly Vector3 _axis;
        private readonly Quaternion _rest;
        private readonly float _radius;
        private readonly Mesh _strip;
        private readonly Material _material;
        private readonly MeshRenderer _stripRenderer;
        private readonly Vertex[] _vertices = new Vertex[VertexBudget];
        private readonly Fixture[] _spots = new Fixture[s_belt.Length];
        private readonly Light _ballKey;
        private readonly MaterialPropertyBlock _lensInk = new();
        private readonly Material[] _mirrorFinishes = new Material[5];
        private readonly Material _lensFinish;
        private int _cursor, _flecks, _beams;
        private bool _initialized, _disposed;
        private DeadAirPhase _lastPhase;
        private double _phaseTime, _trackTime;
        private float _rotation;
        internal int FleckCount => _flecks;
        internal int BeamCount => _beams;
        internal int UsedVertices => _cursor;
        internal static Vector3 FixtureOrigin(int index) => s_belt[index];

        internal static DeadAirStageLighting Attach(Transform anchor, float radius, bool night = false)
        {
            if (anchor == null || radius < 18.5f) return null;
            var orb = Resources.Load<GameObject>("DeadAir/DeadAirDiscoRig");
            var spotlight = Resources.Load<GameObject>("DeadAir/DeadAirDiscoSpot");
            var shader = Resources.Load<Shader>("DeadAir/DA_ArenaStageOptics");
            // Optional until the art rig is present. This cannot affect room activation or scoring.
            if (orb == null || spotlight == null || shader == null || !shader.isSupported) return null;
            if (Find(orb.transform, "Disco Rotor") == null || Find(spotlight.transform, "BeamOrigin") == null) return null;
            return new DeadAirStageLighting(anchor, radius, orb, spotlight, shader, night);
        }

        private DeadAirStageLighting(Transform anchor, float radius, GameObject orb, GameObject spotlight, Shader shader, bool night)
        {
            _anchor = anchor;
            _night = night;
            _venueGlass = anchor.GetComponentInChildren<DeadAirAfterlife>(true);
            _radius = radius;
            _root = NewChild(anchor, "Arena38 / Rave rig");
            var lamp = Object.Instantiate(orb, _root, false);
            lamp.name = "Mirror assembly";
            var mirrorCenter = Find(lamp.transform, "MirrorBallCenter");
            _rotor = Find(lamp.transform, "Disco Rotor");
            if (mirrorCenter != null) lamp.transform.position += _anchor.TransformPoint(s_ballAnchor) - mirrorCenter.position;
            else lamp.transform.localPosition = s_ballAnchor;
            var tip = Find(lamp.transform, "RotorAxisTip");
            var axis = tip == null ? Vector3.up : _rotor.InverseTransformDirection(tip.position - _rotor.position);
            _axis = axis.sqrMagnitude > .0001f ? axis.normalized : Vector3.up;
            _rest = _rotor.localRotation;
            RemoveColliders(lamp);
            DeadAirMaterials.Apply(lamp);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null)
            {
                _mirrorFinishes[0] = MirrorFinish(lit,"Clear",new Color(.72f,.81f,.91f), .948f,.98f);
                _mirrorFinishes[1] = MirrorFinish(lit,"Silver",new Color(.65f,.73f,.81f), .941f,.985f);
                _mirrorFinishes[2] = MirrorFinish(lit,"Smoke",new Color(.41f,.49f,.63f), .933f,.973f);
                _mirrorFinishes[3] = MirrorFinish(lit,"Champagne",new Color(.83f,.72f,.56f), .937f,.979f);
                _mirrorFinishes[4] = MirrorFinish(lit,"Edges",new Color(.31f,.35f,.43f), .85f,.822f);
                PatchMirrorFinishes(lamp);
                _lensFinish = new Material(lit) { name = "Arena38 / light guide", hideFlags = HideFlags.DontSave };
                _lensFinish.SetFloat("_Smoothness", .50f);
                _lensFinish.EnableKeyword("_EMISSION");
                _lensFinish.SetColor(s_emission, new Color(.24f, .35f, .55f));
            }

            _mirrorCenter=mirrorCenter!=null?mirrorCenter:_rotor;
            _mirrorArt=lamp.GetComponentsInChildren<Renderer>(true);
            _mirrorOpaque=new Material[_mirrorArt.Length][];
            _mirrorTransparent=new Material[_mirrorArt.Length][];
            for(int i=0;i<_mirrorArt.Length;i++) _mirrorOpaque[i]=_mirrorArt[i].sharedMaterials;

            for (var index = 0; index < _spots.Length; index++) _spots[index] = BindFixture(spotlight, index);
            var key = NewChild(_root, "Narrow mirror key (no shadows)");
            _ballKey = key.gameObject.AddComponent<Light>();
            _ballKey.type = LightType.Spot;
            _ballKey.shadows = LightShadows.None;
            _ballKey.renderMode = LightRenderMode.Auto;
            _ballKey.spotAngle = 11f;
            _ballKey.innerSpotAngle = 5f;
            _ballKey.bounceIntensity = 0f;
            _ballKey.enabled = false;

            var host = NewChild(_root, "Batched optical projections");
            var filter = host.gameObject.AddComponent<MeshFilter>();
            _stripRenderer = host.gameObject.AddComponent<MeshRenderer>();
            _material = new Material(shader) { name = "Arena38 / optical film", hideFlags = HideFlags.DontSave };
            _stripRenderer.sharedMaterial = _material;
            _stripRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _stripRenderer.receiveShadows = false;
            _stripRenderer.lightProbeUsage = LightProbeUsage.Off;
            _stripRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _stripRenderer.allowOcclusionWhenDynamic = false;
            _strip = new Mesh { name = "Arena38 optical geometry", hideFlags = HideFlags.DontSave };
            _strip.MarkDynamic();
            _strip.SetVertexBufferParams(VertexBudget,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4));
            _strip.SetIndexBufferParams(VertexBudget, IndexFormat.UInt16);
            var indices = new ushort[VertexBudget];
            for (ushort index = 0; index < VertexBudget; index++) indices[index] = index;
            _strip.SetIndexBufferData(indices, 0, 0, indices.Length, s_upload);
            _strip.subMeshCount = 1;
            _strip.bounds = new Bounds(Vector3.zero, Vector3.one * (radius * 2.08f));
            SetSubMesh(0);
            filter.sharedMesh = _strip;
            // The sculpture is lit gently even while approaching the committed entry.
            Present(_anchor.TransformPoint(-Vector3.up * radius), DeadAirPhase.Carrier, 0d, 0f, false, false, 0, true, false);
            _initialized = false;
        }

        internal void Present(Vector3 eye, DeadAirPhase phase, double phaseSeconds, float beatPhase,
            bool cue, bool silent, int stems, bool reduced, bool danger, float bridge = 0f, DeadAirPhase incoming = default,
            Vector3? portrait = null, DeadAirNightclub.Look? nightCue = null, bool clearCombatPortrait = false)
        {
            if (_disposed || _rotor == null) return;
            if(_night) PresentMirror(eye, clearCombatPortrait ? portrait : null);
            if (_night)
            {
                var house = nightCue ?? DeadAirNightclub.Sample(phase,phaseSeconds,reduced,bridge,incoming);
                _venueGlass?.Present(phase, phaseSeconds * .54d, reduced, bridge, incoming);
                _venueGlass?.MixNight(in house);
                SetNightOptics(in house,portrait);
                return;
            }
            if (_venueGlass != null) _venueGlass.Present(phase, phaseSeconds, reduced, bridge, incoming);
            var look = EvaluateLook(phase, phaseSeconds, beatPhase, cue, silent, stems, reduced, danger, bridge, incoming);
            var rave = DeadAirRave.Score(phase, phaseSeconds, silent, stems, reduced, danger, bridge);
            if (!reduced && !danger && phaseSeconds >= 0d)
            {
                // Relight the existing moving heads in the same score. The
                // dramatic change is local and gives way to actual hazards.
                var energy = Mathf.Clamp01(rave.Accent);
                look = new Look(Color.Lerp(look.Key,rave.Key,.31f),Color.Lerp(look.Echo,rave.Echo,.33f),
                    look.Brightness*(1f+energy*.55f-rave.Baton.Hush*.48f),
                    look.BeamAmount*(1.09f+energy*.62f-rave.Baton.Hush*.61f),
                    look.Sweep*(1.10f+energy*.34f), look.Turn*(1.04f+energy*.22f));
            }
            var seconds = Math.Max(0d, phaseSeconds);
            var startedPhase = !_initialized || _lastPhase != phase;
            var elapsed = startedPhase ? seconds : Math.Max(0d, seconds - _phaseTime);
            _trackTime += elapsed;
            _rotation = Mathf.Repeat(_rotation + (float)(elapsed * look.Turn), 360f);
            _phaseTime = seconds;
            _lastPhase = phase;
            _initialized = true;
            _rotor.localRotation = _rest * Quaternion.AngleAxis(_rotation, _axis);
            var rotation = Quaternion.Inverse(_anchor.rotation) * _rotor.rotation;
            var ball = _anchor.InverseTransformPoint(_rotor.position);
            var localEye = _anchor.InverseTransformPoint(eye);
            // The authored side monitors extend just beyond the 1.55 m scoring core.
            // Leave the pre-show light intact while the player is still walking in.
            _material.SetVector(s_portrait, portrait is Vector3 p ? new Vector4(p.x, p.y, p.z, 1.85f) : Vector4.zero);
            _cursor = _flecks = _beams = 0;

            for (var index = 0; index < _spots.Length; index++)
            {
                var spot = _spots[index];
                var toMirror = index < MirrorCount;
                var origin = _anchor.InverseTransformPoint(spot.Lens.position);
                var target = toMirror ? ball : SweepTarget(index, _trackTime, _radius, look.Sweep, reduced);
                if (!toMirror && !reduced && !danger && rave.Baton.Power > .004f)
                {
                    var theater = rave.Baton;
                    var railTilt = Mathf.Lerp(63f,-49f,theater.Travel);
                    if (phase == DeadAirPhase.Reprise) railTilt = -railTilt;
                    var facing = (index-2)*90f + (phase == DeadAirPhase.Blackout ? 38f : 7f);
                    var curtainTarget = Quaternion.Euler(railTilt,facing,0f) * (Vector3.forward*_radius);
                    target = Vector3.Slerp(target,curtainTarget,theater.Power*.78f);
                }
                var direction = (target - origin).normalized;
                spot.Aim(_anchor.TransformDirection(direction), _anchor.up);
                origin = _anchor.InverseTransformPoint(spot.Lens.position); // Tilt moves a real lens.
                direction = (target - origin).normalized;
                var tint = index % 2 == 0 ? look.Key : look.Echo;
                if (index >= 4) tint = Color.Lerp(tint, index % 2 == 0 ? look.Echo : look.Key, .17f);
                SetLens(spot, tint, look.Brightness);
                if (toMirror)
                {
                    if (index == 0) UpdateBallKey(origin, direction, tint, look, Vector3.Distance(ball, origin));
                    var travel = Mathf.Max(.2f, Vector3.Distance(ball, origin) - MirrorRadius * .90f);
                    Beam(origin, direction, travel, .075f, 1.11f, tint * (look.BeamAmount * .69f));
                    Reflect(index, origin, ball, rotation, localEye, tint, look, reduced);
                }
                else if (ExitPoint(origin, direction, _radius - SkinInset, out var end))
                {
                    var path = Vector3.Distance(origin, end);
                    var lower = index >= 4;
                    var spread = lower ? 1.73f : 2.15f;
                    Beam(origin, direction, path, .085f, Mathf.Clamp(.8f + path * .045f, .9f, spread),
                        tint * (look.BeamAmount * (lower ? .86f : 1f)));
                    var distanceFade = FadeNear(localEye, end);
                    Spot(end, direction, .56f, tint * (.35f * look.Brightness * distanceFade), false);
                }
            }

            if (_cursor > 0) _strip.SetVertexBufferData(_vertices, 0, 0, _cursor, 0, s_upload);
            SetSubMesh(_cursor);
            _stripRenderer.enabled = _cursor > 0;
        }

        internal static float MirrorObstruction(Vector3 eye,Vector3 portrait,Vector3 ball)
        {
            var axis=portrait-eye;var delta=ball-eye;
            var length=axis.magnitude;if(length<.1f)return 0f;
            axis/=length;var ahead=Vector3.Dot(delta,axis);
            if(ahead<.08f || ahead>length-.10f)return 0f;
            var miss=(delta-axis*ahead).magnitude;
            // Core apparent radius at the ball plane, including the CRT wings.
            var padding=1.35f*ahead/length;
            return 1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(
                MirrorRadius+padding*.42f,MirrorRadius+padding+.72f,miss));
        }

        private void PresentMirror(Vector3 eye,Vector3? portrait)
        {
            var target=portrait.HasValue?MirrorObstruction(eye,portrait.Value,_mirrorCenter.position):0f;
            var rate=target>_mirrorTransparency?22f:6f;
            var fade=portrait.HasValue?Mathf.Lerp(_mirrorTransparency,target,1f-Mathf.Exp(-rate*Time.unscaledDeltaTime)):0f;
            var active=fade>.012f;var old=_mirrorTransparency>.012f;_mirrorTransparency=fade;
            if(active!=old)
            {
                for(int i=0;i<_mirrorArt.Length;i++)
                {
                    if(active && _mirrorTransparent[i]==null)
                    {
                        var originals=_mirrorOpaque[i];var m=new Material[originals.Length];
                        for(int j=0;j<m.Length;j++)m[j]=Ghost(originals[j]);
                        _mirrorTransparent[i]=m;
                    }
                    _mirrorArt[i].sharedMaterials=active?_mirrorTransparent[i]:_mirrorOpaque[i];
                }
            }
            if(!active)return;
            foreach(var entry in _ghostFinishes)
            {
                var color=entry.Key.GetColor(s_base);
                color.a*=Mathf.Lerp(1f,.055f,fade);
                entry.Value.SetColor(s_base,color);
            }
        }

        private Material Ghost(Material source)
        {
            if(source==null || !source.HasProperty(s_base))return source;
            if(_ghostFinishes.TryGetValue(source,out var ready))return ready;
            var ghost=new Material(source){name=source.name+" / selective sight fade",hideFlags=HideFlags.DontSave};
            ghost.SetOverrideTag("RenderType","Transparent");
            ghost.SetFloat("_Surface",1);ghost.SetFloat("_Blend",0);ghost.SetFloat("_ZWrite",0);
            ghost.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);ghost.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            ghost.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);ghost.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            ghost.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            ghost.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ghost.SetShaderPassEnabled("ShadowCaster",false);
            ghost.renderQueue=(int)RenderQueue.Transparent-12;
            _ghostFinishes[source]=ghost;
            return ghost;
        }

        private void SetNightOptics(in DeadAirNightclub.Look house, Vector3? portrait)
        {
            // Keep the installed fixtures as static stage sculpture. Only a few soft beams
            // occupy the air. In particular no mirror fleck flood, lens chase or abrupt
            // danger/silence gate. Aim has an exclusion capsule in the optic shader.
            _ballKey.enabled = false;
            _rotor.localRotation = _rest;
            _material.SetVector(s_portrait,portrait is Vector3 p ? new Vector4(p.x,p.y,p.z,2.3f * DeadAirFlight.BodyScale) : Vector4.zero);
            _cursor = _flecks = _beams = 0;
            for (var i=0;i<_spots.Length;i++)
            {
                var spot = _spots[i];
                var amount = house.Beam(i);
                var ink = house.BeamTint(i);
                _lensInk.SetColor(s_base,Color.Lerp(new Color(.09f,.10f,.13f),ink,.22f));
                _lensInk.SetColor(s_emission,ink*(.06f+amount*1.6f));
                foreach (var draw in spot.LensArt) draw.SetPropertyBlock(_lensInk);
                if(i < MirrorCount) continue;
                var origin = _anchor.InverseTransformPoint(spot.Lens.position);
                var goal = house.Seat(i)*(_radius-.028f);
                var aim = (goal-origin).normalized;
                spot.Aim(_anchor.TransformDirection(aim),_anchor.up);
                origin = _anchor.InverseTransformPoint(spot.Lens.position);
                aim = (goal-origin).normalized;
                if (amount < .0005f || !ExitPoint(origin,aim,_radius-SkinInset,out var end)) continue;
                var span = Vector3.Distance(origin,end);
                // Wide theatrical lens, not a fencing beam. Local haze ends at the panel that
                // the same moving-head target lights. The shader occludes the DJ sightline.
                var spread = i>=4 ? Mathf.Clamp(span*.079f,1.4f,2.4f) : Mathf.Clamp(span*.090f,1.8f,3.0f);
                Beam(origin,aim,span,.08f,spread,ink*amount);

            }
            if (_cursor > 0) _strip.SetVertexBufferData(_vertices,0,0,_cursor,0,s_upload);
            SetSubMesh(_cursor);
            _stripRenderer.enabled = _cursor > 0;
        }

        internal static Look EvaluateLook(DeadAirPhase phase, double seconds, float beatPhase, bool cue, bool silent,
            int stems, bool reduced, bool danger, float bridge = 0f, DeadAirPhase incoming = default)
        {
            var a = Theme(phase, stems);
            if (incoming > phase)
            {
                var b = Theme(incoming, 0);
                var x = Ease(bridge);
                a = new Look(Color.Lerp(a.Key,b.Key,x), Color.Lerp(a.Echo,b.Echo,x),
                    Mathf.Lerp(a.Brightness,b.Brightness,x), Mathf.Lerp(a.BeamAmount,b.BeamAmount,x),
                    Mathf.Lerp(a.Sweep,b.Sweep,x), Mathf.Lerp(a.Turn,b.Turn,x));
            }
            var pulse = reduced || incoming > phase ? 0f : .07f * Mathf.Cos(Mathf.PI * 2f * beatPhase);
            var phrase = reduced ? 0f : .065f * Mathf.Sin((float)(seconds * .92d));
            var guard = danger ? .60f : 1f;
            // This should read as ambiance, not as the scoring or harm signaling channel.
            var gap = silent && !reduced ? Mathf.Lerp(1f, .79f, Mathf.Sin(Mathf.PI * beatPhase)) : 1f;
            var bass = (1f + pulse + phrase) * guard * gap;
            if (!cue && !reduced) bass *= .97f;
            return new Look(a.Key, a.Echo, a.Brightness * bass * (reduced ? .55f : 1f),
                a.BeamAmount * bass * (reduced ? .38f : 1f), a.Sweep * (reduced ? .15f : 1f), a.Turn * (reduced ? .15f : 1f));
        }

        private static Look Theme(DeadAirPhase phase, int stems) => phase switch
        {
            DeadAirPhase.Blackout => new Look(new Color(.49f,.31f,1.52f), new Color(1.28f,.22f,.73f), .89f, .135f, .90f, 15f),
            DeadAirPhase.Reprise => new Look(new Color(.30f,1.26f,1.08f), new Color(.83f,.48f,1.31f),
                Mathf.Lerp(.28f,.85f,Mathf.Clamp01(stems/3f)), Mathf.Lerp(.040f,.11f,Mathf.Clamp01(stems/3f)), .60f, 12f),
            _ => new Look(new Color(.43f,.74f,1.45f), new Color(1.31f,.91f,.52f), .76f, .104f, .47f, 9f)
        };

        // Upper arches sweep broadly. The two lower bays trace different lateral ellipses
        // across the curved ground and do not point at the throat, player or boss.
        internal static Vector3 SweepTarget(int index, double time, float radius, float width, bool reduced)
        {
            var root = index switch { 2 => .78f, 3 => 3.92f, 4 => .31f, _ => 3.47f };
            var rate = index switch { 4 => .46d, 5 => .63d, _ => .55d };
            var lower = index >= 4;
            var spanRate = lower ? .73f : 1f;
            var sweep = ((float)Math.Sin(time * rate + root) + .25f * (float)Math.Sin(time * rate * 2d + root * .5f)) *
                width * spanRate;
            var rise = lower
                ? (index == 4 ? -.41f : -.54f) + (reduced ? 0f : .092f * (float)Math.Sin(time * rate * .87d + root * .7f))
                : reduced ? .37f : .40f + .12f * (float)Math.Sin(time * .51d + root);
            var bearing = root + sweep;
            var span = Mathf.Sqrt(Mathf.Max(.01f,1f-rise*rise));
            return new Vector3(Mathf.Cos(bearing) * span, rise, Mathf.Sin(bearing) * span) * radius;
        }

        private void Reflect(int emitter, Vector3 origin, Vector3 ball, Quaternion rotation, Vector3 eye,
            Color tint, in Look look, bool reduced)
        {
            var axis = (ball - origin).normalized;
            for (var index = 0; index < s_facets.Length; index++)
            {
                // Checkerboard parcels retain 192 actual art normals per emitter and remain stable across frames.
                var row = index / 8;
                if (((index + row + emitter) & 1) != 0 || reduced && index % 3 != 0) continue;
                var normal = rotation * s_facets[index];
                if (!FacetHit(origin, ball, normal, MirrorRadius, _radius - SkinInset, out var hit, out var ray, out var cosine))
                    continue;
                var from = ball + normal * MirrorRadius - origin;
                var incidentAngle = Vector3.Dot(from.normalized, axis);
                var cone = Ease(Mathf.InverseLerp(.988f, .998f, incidentAngle));
                var side = Mathf.Lerp(.29f, 1f, Ease(Mathf.InverseLerp(-8f, 8f, hit.y)));
                var visual = cosine * cosine * cone * side * FadeNear(eye, hit);
                if (visual < .013f) continue;
                var travel = (ball - hit).magnitude;
                var size = .145f + travel * .0088f;
                Spot(hit, ray, size, tint * (visual * look.Brightness * .71f), true);
            }
        }

        internal static bool FacetHit(Vector3 emitter, Vector3 center, Vector3 normal, float mirrorRadius, float shellRadius,
            out Vector3 wall, out Vector3 bounced, out float strength)
        {
            wall = bounced = default;
            strength = 0f;
            if (normal.sqrMagnitude < .000001f) return false;
            normal.Normalize();
            var facet = center + normal * mirrorRadius;
            var toward = facet - emitter;
            if (toward.sqrMagnitude < .000001f) return false;
            toward.Normalize();
            strength = -Vector3.Dot(toward, normal);
            if (strength < .12f) return false; // Back-facing mirrors do not reflect the emitter through the ball.
            bounced = Vector3.Reflect(toward, normal).normalized;
            return ExitPoint(facet, bounced, shellRadius, out wall);
        }

        internal static bool ExitPoint(Vector3 origin, Vector3 direction, float radius, out Vector3 point)
        {
            point = default;
            var a = direction.sqrMagnitude;
            if (a < .000001f || radius <= 0f || origin.sqrMagnitude > radius * radius + .0002f) return false;
            var half = Vector3.Dot(origin, direction);
            var determinant = half * half - a * (origin.sqrMagnitude - radius * radius);
            if (determinant < 0f) return false;
            var t = (Mathf.Sqrt(determinant) - half) / a;
            if (t <= .001f) return false;
            point = origin + direction * t;
            return true;
        }

        internal static Vector3 LocalFacetNormal(int index) => s_facets[index];

        private void Spot(Vector3 hit, Vector3 arrival, float size, Color tint, bool actualFacet)
        {
            if (_cursor + 6 > VertexBudget) return;
            var radial = hit.normalized;
            var sweep = Vector3.ProjectOnPlane(arrival, radial);
            var over = sweep.sqrMagnitude > .0001f ? sweep.normalized :
                Vector3.Cross(radial, Mathf.Abs(radial.y) > .90f ? Vector3.right : Vector3.up).normalized;
            var perpendicular = Vector3.Cross(radial, over).normalized;
            var tilt = Mathf.Abs(Vector3.Dot(arrival, radial));
            var stretch = Mathf.Lerp(1.75f,1f,tilt);
            var shell = hit.magnitude;
            var dx = over * (size * stretch);
            var dy = perpendicular * size;
            var type = actualFacet ? 0f : 2f;
            var a = Make((hit - dx - dy).normalized*shell, -radial, tint, -1,-1,type);
            var b = Make((hit + dx - dy).normalized*shell, -radial, tint, 1,-1,type);
            var c = Make((hit + dx + dy).normalized*shell, -radial, tint, 1,1,type);
            var d = Make((hit - dx + dy).normalized*shell, -radial, tint, -1,1,type);
            Quad(a,b,c,d);
            if (actualFacet) _flecks++;
        }

        private void Beam(Vector3 origin, Vector3 axis, float span, float near, float far, Color tint)
        {
            if (span < .1f || _cursor + BeamSides*6 > VertexBudget) return;
            var tangent = Vector3.Cross(Mathf.Abs(axis.y) > .94f ? Vector3.right : Vector3.up, axis).normalized;
            var side = Vector3.Cross(axis, tangent).normalized;
            for (var index = 0; index < BeamSides; index++)
            {
                var m = tangent*s_ring[index].x + side*s_ring[index].y;
                var n = tangent*s_ring[index+1].x + side*s_ring[index+1].y;
                var end = origin + axis*span;
                Quad(Make(origin+m*near,m,tint,0f,near,1f), Make(origin+n*near,n,tint,0f,near,1f),
                    Make(end+n*far,n,tint,1f,far,1f), Make(end+m*far,m,tint,1f,far,1f));
            }
            _beams++;
        }

        private void SetSubMesh(int count)
        {
            _strip.SetSubMesh(0, new SubMeshDescriptor(0,count,MeshTopology.Triangles)
            {
                vertexCount = count, firstVertex = 0, bounds = _strip.bounds
            }, s_upload);
        }

        private void Quad(Vertex a, Vertex b, Vertex c, Vertex d)
        {
            _vertices[_cursor++] = a; _vertices[_cursor++] = b; _vertices[_cursor++] = c;
            _vertices[_cursor++] = a; _vertices[_cursor++] = c; _vertices[_cursor++] = d;
        }

        private static Vertex Make(Vector3 p, Vector3 normal, Color tint, float u, float v, float type)
        {
            tint.a = 1f;
            return new Vertex { Position = p, Normal = normal, Tint = tint, Shape = new Vector4(u,v,type,0f) };
        }

        private Fixture BindFixture(GameObject prefab, int index)
        {
            var model = Object.Instantiate(prefab, _root, false);
            model.name = "Show head " + (index + 1);
            model.transform.localPosition = s_belt[index];
            RemoveColliders(model);
            DeadAirMaterials.Apply(model);
            var lens = Find(model.transform,"BeamOrigin") ?? model.transform;
            var front = Find(model.transform,"BeamForward");
            var tilt = Find(model.transform,"SpotTilt");
            var lensArt = Find(model.transform,"Lens_Active");
            var optics = lensArt == null ? Array.Empty<Renderer>() : lensArt.GetComponentsInChildren<Renderer>(true);
            if (_lensFinish != null)
                foreach (var renderer in optics) renderer.sharedMaterial = _lensFinish;
            var forward = front != null ? (front.position - lens.position).normalized : model.transform.forward;
            var view = forward.sqrMagnitude > .001f ? forward : model.transform.forward;
            if (Mathf.Abs(Vector3.Dot(view,_anchor.up)) > .995f) view = model.transform.right;
            return new Fixture { Lens = lens, Tilt = tilt, LensArt = optics,
                MountBasis = tilt != null ? Quaternion.Inverse(Quaternion.LookRotation(view,_anchor.up))*tilt.rotation : Quaternion.identity };
        }

        private void PatchMirrorFinishes(GameObject model)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var replaced = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    var name = materials[i].name;
                    if (!name.Contains("DA_DiscoMirror_")) continue;
                    var finish = name.Contains("Champagne") ? 3 : name.Contains("Smoke") ? 2 :
                        name.Contains("Silver") ? 1 : name.Contains("Edge") ? 4 : 0;
                    materials[i] = _mirrorFinishes[finish];
                    replaced = true;
                }
                if (replaced) renderer.sharedMaterials = materials;
            }
        }

        private static Material MirrorFinish(Shader shader,string title,Color ink,float smooth, float metal)
        {
            var surface = new Material(shader) { name = "Arena38 / Mirror " + title, hideFlags = HideFlags.DontSave };
            surface.SetColor(s_base,ink);
            surface.SetFloat("_Metallic",metal);
            surface.SetFloat("_Smoothness",smooth);
            surface.EnableKeyword("_EMISSION");
            surface.SetColor(s_emission,ink*.062f);
            return surface;
        }

        private void SetLens(Fixture spot, Color tint, float intensity)
        {
            if (_lensFinish == null) return;
            _lensInk.SetColor(s_base, Color.Lerp(new Color(.135f,.14f,.17f), tint, .47f));
            _lensInk.SetColor(s_emission, tint * (.52f + .80f * intensity));
            foreach (var renderer in spot.LensArt) renderer.SetPropertyBlock(_lensInk);
        }

        private void UpdateBallKey(Vector3 origin, Vector3 direction, Color tint, in Look look, float distance)
        {
            _ballKey.transform.SetPositionAndRotation(_anchor.TransformPoint(origin), Quaternion.LookRotation(_anchor.TransformDirection(direction), _anchor.up));
            _ballKey.color = Color.Lerp(Color.white, tint / Mathf.Max(1f,tint.maxColorComponent), .51f);
            _ballKey.range = distance + MirrorRadius + .24f;
            _ballKey.intensity = .45f + look.Brightness * 1.32f;
            _ballKey.enabled = true;
        }

        private static Transform NewChild(Transform parent, string name)
        {
            var item = new GameObject(name).transform;
            item.SetParent(parent,false);
            return item;
        }

        private static void RemoveColliders(GameObject prefab)
        {
            foreach (var collider in prefab.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        }

        private static Transform Find(Transform parent, string name)
        {
            foreach (var node in parent.GetComponentsInChildren<Transform>(true))
                if (node.name == name) return node;
            return null;
        }

        private static float Ease(float value)
        {
            var x = Mathf.Clamp01(value);
            return x*x*(3f-2f*x);
        }

        private static float FadeNear(Vector3 a, Vector3 b) => Ease(Mathf.InverseLerp(1.0f, 4.1f, (a-b).magnitude));

        private static Vector2[] Ring(int count)
        {
            var steps = new Vector2[count + 1];
            for (var i=0;i<=count;i++)
            {
                var angle = i * Mathf.PI * 2f / count;
                steps[i] = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            }
            return steps;
        }

        private static Vector3[] MakeFacets()
        {
            var normals = new Vector3[FacetCount];
            var slot = 0;
            for (var axis=0;axis<3;axis++)
                for (var side=-1;side<=1;side+=2)
                    for (var y=0;y<8;y++)
                        for (var x=0;x<8;x++)
                        {
                            var v = Vector3.zero;
                            v[axis] = side;
                            v[(axis+1)%3] = -1f+(x+.5f)*.25f;
                            v[(axis+2)%3] = -1f+(y+.5f)*.25f;
                            normals[slot++] = v.normalized;
                        }
            return normals;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_root != null) Object.Destroy(_root.gameObject);
            if (_strip != null) Object.Destroy(_strip);
            if (_material != null) Object.Destroy(_material);
            foreach (var finish in _mirrorFinishes) if (finish != null) Object.Destroy(finish);
            if (_lensFinish != null) Object.Destroy(_lensFinish);
            foreach(var ghost in _ghostFinishes.Values)if(ghost!=null)Object.Destroy(ghost);
        }
    }
}
