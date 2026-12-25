using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed class CombatImpact : MonoBehaviour
    {
        private static readonly int s_color = Shader.PropertyToID("_BaseColor");
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        private static readonly int s_ink = Shader.PropertyToID("_HitInk");
        private static readonly int s_accent = Shader.PropertyToID("_HitAccent");
        private static readonly int s_signal = Shader.PropertyToID("_HitSignal");
        private static readonly int s_substrate = Shader.PropertyToID("_Substrate");

        [SerializeField] private PlaygroundPlayer _player;
        [SerializeField] private TemporalDirector _director;
        [SerializeField] private Renderer[] _sparks;

        internal enum Signature : byte { Surface, Confirmed, Weak, Block, Bank, Burst, Blade, Phase, Hostile, Terminal }

        private Impact[] _pool;
        private MaterialPropertyBlock _properties;
        private Material _print;
        private int _next;
        private int _nextCritical;
        private float _particleRate = 1f;
        private readonly Recent[] _recent = new Recent[10];

        private struct Recent
        {
            internal bool Valid;
            internal Vector3 Point;
            internal double At;
        }
        private DischargeParticles _debris;
        private DischargeParticles _hostileDebris;
        private ReloadPulseInk _reloadInk;
        private TemporalProjectileEmitter _reloadPool;

        private void Awake()
        {
            _debris = new DischargeParticles(transform, gameObject.layer, 144);
            _hostileDebris = new DischargeParticles(transform, gameObject.layer, 48);
            _properties = new MaterialPropertyBlock();
            var shader = Resources.Load<Shader>("MERIDIAN Contact Print");
            if (shader != null && shader.isSupported)
            {
                _print = new Material(shader) { name = "MERIDIAN / contact print" };
            }
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var authored = _sparks?.Length ?? 0;
            _pool = new Impact[Mathf.Clamp(Mathf.Max(authored, _print != null ? 24 : 0), 0, 24)];
            for (var index = 0; index < _pool.Length; index++)
            {
                var old = index < authored ? _sparks[index] : null;
                if (old != null)
                {
                    old.enabled = false;
                }
                var draw = _print != null && quad != null ? Create(index, quad) : old;
                _pool[index] = new Impact(draw, draw != old);
            }
        }

        private MeshRenderer Create(int index, Mesh quad)
        {
            var host = new GameObject("Contact print " + index, typeof(MeshFilter), typeof(MeshRenderer)) { layer = gameObject.layer };
            host.transform.SetParent(transform, false);
            host.GetComponent<MeshFilter>().sharedMesh = quad;
            var draw = host.GetComponent<MeshRenderer>();
            draw.sharedMaterial = _print;
            draw.enabled = false;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.lightProbeUsage = LightProbeUsage.Off;
            draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
            draw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return draw;
        }

        private void OnEnable()
        {
            _director.ProjectileHit += OnImpact;
            _director.ModeChanged += OnModeChanged;
        }

        private void OnDisable()
        {
            _director.ProjectileHit -= OnImpact;
            _director.ModeChanged -= OnModeChanged;
            if(_reloadPool!=null)_reloadPool.ReloadPulsePlayed-=OnReloadPulse;
            _reloadPool=null;
            Clear();
        }

        private void OnDestroy()
        {
            if (_print != null)
            {
                Destroy(_print);
            }
        }

        internal static Signature ReadSignature(in ProjectileImpact shot)
        {
            // Reserve shield and weak-point shapes for their actual gameplay events; an installed
            // element never claims it pierced a block or applied a status.
            if (shot.Shielded) return Signature.Block;
            if (shot.Explosion) return Signature.Burst;
            if (shot.Ricochet) return Signature.Bank;
            if (shot.WeakPoint) return Signature.Weak;
            if (shot.Melee) return Signature.Blade;
            if (shot.SurfaceOnly) return Signature.Surface;
            if (!shot.FromPlayer) return Signature.Hostile;
            if (shot.Piercing) return Signature.Phase;
            if (shot.Damage.Killed) return Signature.Terminal;
            return shot.Damage.Amount > 0 ? Signature.Confirmed : Signature.Surface;
        }

        private static (Color tint, int count, float diameter, float seconds) Stamp(Signature kind) => kind switch
        {
            Signature.Block => (new Color(.43f, .70f, .96f), 9, .91f, .246f),
            Signature.Burst => (new Color(1f, .49f, .19f), 15, 1.36f, .324f),
            Signature.Bank => (new Color(1f, .77f, .44f), 7, .72f, .226f),
            Signature.Weak => (new Color(1f, .84f, .44f), 8, .91f, .285f),
            Signature.Blade => (new Color(.72f, .76f, .98f), 6, .63f, .181f),
            Signature.Hostile => (new Color(1f, .17f, .043f), 7, .76f, .233f),
            Signature.Phase => (new Color(.67f, .57f, 1f), 7, .73f, .228f),
            Signature.Terminal => (new Color(1f, .62f, .40f), 11, .83f, .255f),
            Signature.Confirmed => (new Color(.53f, .84f, .91f), 8, .59f, .189f),
            _ => (new Color(.74f, .80f, .79f), 5, .44f, .160f)
        };

        internal static ImpactSurface Substrate(in ProjectileImpact shot)
        {
            var kind = ReadSignature(shot);
            return kind is Signature.Surface or Signature.Bank or Signature.Hostile ? shot.Surface : ImpactSurface.Unknown;
        }

        private void OnImpact(ProjectileImpact shot)
        {
            if (shot.ExecutorContact || _player.Suspended || !_director.CanDamageWorld)
            {
                return; // Executor keeps its own weak-point and armour cues.
            }

            var kind = ReadSignature(shot);
            var critical = kind is Signature.Block or Signature.Weak or Signature.Burst or Signature.Terminal;
            var time = Now;
            ref var last = ref _recent[(int)kind];
            // Adjacent pellets sculpt a readable strike rather than stacking a white plate.
            if (last.Valid && time >= last.At && time - last.At < (critical ? .019d : .037d) &&
                (last.Point - shot.Point).sqrMagnitude < (critical ? .056f : .092f)) return;
            last = new Recent { Valid = true, Point = shot.Point, At = time };

            var surface = kind is Signature.Surface or Signature.Bank or Signature.Hostile ? shot.Surface : ImpactSurface.Unknown;
            var (color, count, diameter, seconds) = Stamp(kind);
            var reduced = _player.ReducedMotion;
            var surfaceBlast = kind == Signature.Burst && shot.FromPlayer && shot.BlastRadius > 0f;
            var normal = shot.Normal.sqrMagnitude > .001f ? shot.Normal.normalized : Vector3.up;
            var incoming = shot.Incoming.sqrMagnitude > .001f ? shot.Incoming.normalized : -normal;
            var reflected = Vector3.Reflect(incoming, normal);
            var aligned = Vector3.ProjectOnPlane(reflected, normal);
            var axis = shot.Piercing ? -normal : shot.Ricochet ? reflected : Vector3.Slerp(normal, reflected, .34f);
            var ring = kind is Signature.Block or Signature.Burst;
            var spread = shot.Ricochet ? .26f : shot.Melee ? 2.15f : .91f;
            var speed = kind == Signature.Burst ? 4.9f : 2.8f;
            var grain = kind == Signature.Burst ? .058f : .027f;
            if (kind == Signature.Hostile)
            {
                // Keep impacts close to the camera compact, but let a miss on a wall
                // draw a short directional fan toward the escape side.
                var distance = (shot.Point - _director.PlayerAim.origin).sqrMagnitude;
                axis = Vector3.Slerp(normal, reflected, .64f);
                spread = .57f;
                speed = distance < 1f ? 1.45f : 4.12f;
                if (distance < 1f) { diameter *= .52f; count = 3; }
            }
            if (kind == Signature.Surface)
            {
                switch (surface)
                {
                    case ImpactSurface.Alloy:
                        color = new Color(.97f,.74f,.43f);
                        axis = Vector3.Slerp(normal, reflected, .59f);
                        count = 8; speed = 4.35f; spread = .47f; diameter *= 1.15f;
                        break;
                    case ImpactSurface.Optical:
                        color = new Color(.54f,.91f,.98f);
                        count = 6; speed = 2.8f; spread = 1.41f; grain = .022f; diameter *= 1.34f;
                        break;
                    case ImpactSurface.Grip:
                        color = new Color(.69f,.72f,.68f);
                        count = 3; speed = 1.35f; spread = .78f; grain = .024f; diameter *= .86f;
                        break;
                    case ImpactSurface.Ceramic:
                        color = new Color(.91f,.85f,.72f);
                        count = 6; speed = 2.47f; spread = 1.13f; grain = .024f;
                        break;
                }
            }

            // The chrono slug pushes a wider, chunkier contact footprint, never a fake blast.
            // Preserve material language, and don't mask block/weak/kill confirmations.
            if (shot.FromPlayer && shot.Look == ProjectileFlightVisual.Form.ChronoBolt &&
                (kind is Signature.Surface or Signature.Confirmed))
            {
                diameter *= 1.43f;
                seconds *= 1.19f;
                if (!reduced)
                {
                    count += 2;
                    grain *= 1.57f;
                    speed *= .84f;
                }
            }

            if (!shot.FromPlayer && shot.Look == ProjectileFlightVisual.Form.Overstamp)
            {
                var distant = (shot.Point - _director.PlayerAim.origin).sqrMagnitude > 1f;
                color = new Color(1f, .16f, .11f);
                ring = distant;
                if (distant)
                {
                    diameter *= 1.32f;
                    count = 10;
                    speed = 5.1f;
                    spread = .96f;
                }
            }

            var lens = ProjectileFlightVisual.Lens(shot.Look, shot.FromPlayer);
            var payload = shot.Chilled && shot.PayloadInk == WeaponPayload.None ? WeaponPayload.Cryo : shot.PayloadInk;
            if (kind is Signature.Burst or Signature.Block or Signature.Hostile or Signature.Surface or Signature.Bank)
            {
                payload = WeaponPayload.None;
            }
            else if ((shot.Look is ProjectileFlightVisual.Form.MicroPulse or ProjectileFlightVisual.Form.Pellet) && kind == Signature.Confirmed)
            {
                // Compact contact for a micro stream; one airy stamp, not a row of persistent decals.
                diameter *= .74f;
                seconds *= .85f;
                count = Mathf.Min(count, 3);
            }
            var accent = payload == WeaponPayload.None ? color : WeaponModCatalog.Color(payload);
            if (payload != WeaponPayload.None && (kind is Signature.Phase or Signature.Confirmed))
            {
                color = Color.Lerp(color, accent, .23f);
            }

            var particles = shot.FromPlayer ? _debris : _hostileDebris;
            var angle = Vector3.Dot(normal, axis);
            if (kind == Signature.Burst && shot.FromPlayer && !shot.Melee)
            {
                // Compact ignition, a small neutral gas ring and heavy coarse sparks instead
                // of a white plate. Existing critical pool and debris budget still own life.
                color = new Color(1.42f,.37f,.09f);
                accent = new Color(.83f,.38f,.26f);
                diameter *= reduced?.87f:1.26f;
                seconds *= 1.10f;
                count = reduced?2:13;
                spread = 1.24f;
                grain *= 1.12f;
            }
            if (surfaceBlast)
            {
                // A grounded grenade-like contact cloud, at the same extent as the
                // gameplay blast. Keep the flash restrained next to the first-person camera.
                diameter = shot.BlastRadius * (reduced ? 1.35f : 1.66f);
                color *= reduced ? .53f : .76f;
                seconds *= 1.34f;
                count = reduced ? 2 : 18;
                spread = 1.58f;
                speed *= 1.22f;
            }
            var sparkPoint = shot.Point + normal * (angle < 0f ? -.013f : .025f);
            var sparkTint = Color.Lerp(color, new Color(1f,.96f,.86f), critical ? .27f : .12f);
            sparkTint.a = reduced ? .46f : kind == Signature.Surface ? .71f : .86f;
            particles.Burst(sparkPoint, axis, sparkTint, reduced ? Mathf.Min(count, 2) : count,
                spread, reduced ? speed * .74f : speed, grain, ring && !reduced);

            if (_pool.Length == 0)
            {
                return;
            }
            // Extremely close hits keep their actual spark but do not put a transparent plate in the reticle.
            var aim = _director.PlayerAim;
            if (!surfaceBlast && Vector3.Dot(shot.Point - aim.origin, aim.direction) < .24f)
            {
                return;
            }

            var reserved = _pool.Length >= 16 ? 8 : 0;
            var ordinary = _pool.Length - reserved;
            var index = critical && reserved != 0
                ? ordinary + (_nextCritical = (_nextCritical + 1) % reserved)
                : (_next = (_next + 1) % ordinary);
            var impact = _pool[index];
            var up = aligned.sqrMagnitude > .12f ? aligned.normalized
                : Vector3.ProjectOnPlane(Mathf.Abs(normal.y) > .84f ? Vector3.forward : Vector3.up, normal).normalized;
            var point = shot.Point + normal * .027f;
            impact.Show(point, Quaternion.LookRotation(normal, up), diameter, seconds, time, kind, lens, surface, payload, color, accent, reduced, _properties);
        }

        private double Now => _director.WorldTimeline?.Position ?? Time.unscaledTimeAsDouble;

        private void OnReloadPulse(ReloadPulseCue cue)
        {
            if(!_director.CanDamageWorld || _player.Suspended) return;
            _reloadInk ??= ReloadPulseInk.Create(transform);
            _reloadInk.Trigger(cue,Now);
        }

        private void LateUpdate()
        {
            if(_reloadPool==null && _director.PlayerProjectiles is { } pool)
            {
                _reloadPool=pool;
                _reloadPool.ReloadPulsePlayed+=OnReloadPulse;
            }
            if (_director.WorldTimeline?.Direction==TemporalDirection.Reverse) _reloadInk?.Clear();
            else _reloadInk?.Show(Now,_director.PlayerAim.origin,_player.ReducedMotion);
            TickParticleRate();
            var time = Now;
            foreach (var impact in _pool)
            {
                if (impact.Active)
                {
                    impact.Advance(time, _properties);
                }
            }
        }

        private void OnModeChanged(TemporalMode mode)
        {
            TickParticleRate();
            if (!_director.CanDamageWorld)
            {
                Clear();
            }
        }

        private void TickParticleRate()
        {
            var timeline = _director.WorldTimeline;
            var rate = _player.Suspended || Time.timeScale <= 0f || timeline?.Direction == TemporalDirection.Reverse
                ? 0f : Mathf.Max(0f, timeline?.Rate ?? 1f);
            if (rate == _particleRate) return;
            _particleRate = rate;
            _debris.SetRate(rate);
            _hostileDebris.SetRate(rate);
        }

        private void Clear()
        {
            System.Array.Clear(_recent, 0, _recent.Length);
            _reloadInk?.Clear();
            _debris?.Clear();
            _hostileDebris?.Clear();
            if (_pool == null)
            {
                return;
            }
            foreach (var impact in _pool)
            {
                impact.Reset();
            }
        }

        private sealed class Impact
        {
            private readonly Renderer _draw;
            private readonly bool _optical;
            private float _size;
            private float _duration;
            private double _start;
            private Signature _kind;
            private int _lens;
            private ImpactSurface _surface;
            private WeaponPayload _payload;
            private Color _color;
            private Color _accent;
            private bool _reduced;
            private float _last;

            internal bool Active { get; private set; }

            internal Impact(Renderer draw, bool optical)
            {
                _draw = draw;
                _optical = optical;
            }

            internal void Show(Vector3 point, Quaternion rotation, float size, float duration, double start,
                Signature kind, int lens, ImpactSurface surface, WeaponPayload payload, Color color, Color accent, bool reduced, MaterialPropertyBlock block)
            {
                if (_draw == null)
                {
                    return;
                }
                _size = size;
                _duration = duration;
                _start = start;
                _kind = kind;
                _lens = lens;
                _surface = surface;
                _payload = payload;
                _color = color;
                _accent = accent;
                _reduced = reduced;
                _last = -1f;
                Active = true;
                _draw.transform.SetPositionAndRotation(point, rotation);
                _draw.enabled = true;
                Advance(start, block);
            }

            internal void Reset()
            {
                Active = false;
                if (_draw != null)
                {
                    _draw.enabled = false;
                }
            }

            internal void Advance(double time, MaterialPropertyBlock block)
            {
                var progress = (float)((time - _start) / _duration);
                if (progress >= 1f || progress < -.0001f)
                {
                    Reset();
                    return;
                }
                progress = Mathf.Clamp01(progress);
                if (progress == _last)
                {
                    return;
                }
                _last = progress;

                block.Clear();
                if (_optical)
                {
                    var reach = _size * (_reduced ? .82f : Mathf.Lerp(.79f, 1.24f, Mathf.Sqrt(progress)));
                    var aspect = _kind == Signature.Bank ? 1.25f : _surface == ImpactSurface.Alloy ? 1.14f : 1f;
                    _draw.transform.localScale = new Vector3(reach, reach * aspect, reach);
                    block.SetColor(s_ink, _color);
                    block.SetColor(s_accent, new Color(_accent.r, _accent.g, _accent.b, (float)_payload));
                    block.SetVector(s_signal, new Vector4((float)_kind, progress, _lens, _reduced ? 1f : 0f));
                    block.SetFloat(s_substrate, (float)_surface);
                }
                else
                {
                    var fade = 1f - progress;
                    _draw.transform.localScale = new Vector3(.35f,.26f,.13f) * (_size * fade);
                    block.SetColor(s_color, _color * fade);
                    block.SetColor(s_emission, _color * fade);
                }
                _draw.SetPropertyBlock(block);
            }
        }
    }
}
