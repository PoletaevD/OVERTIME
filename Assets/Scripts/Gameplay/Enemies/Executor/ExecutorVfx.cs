using UnityEngine;

namespace Overtime
{
    internal sealed class ExecutorVfx : MonoBehaviour
    {
        public Material Energy;
        public Material Core;
        private const int BombSlots = 5;
        private Mesh _ringMesh, _beamMesh, _markMesh, _streakMesh, _laneMesh, _socketMesh;
        private Effect _closingRing;
        private Effect _beamCore, _beamShell, _impact, _path, _nextPath, _target, _rollChargeGlow;
        private Effect[] _bombs, _bolts, _sparks, _coil, _hitSparks, _nodeBeacons, _barrageMuzzles;
        private ExecutorSurfaceMesh _surfaceMesh;
        private ExecutorSurfaceField _warningField;
        private SurfaceEffect[] _waves;
        private SurfaceEffect _warning;
        private readonly Mesh[] _purgeMeshes = new Mesh[ExecutorArena.Sides + 2];
        private ExecutorPurgeReceivers _purgeReceivers;
        private int _purgeReceiverRevision = -1;
        private Material _purgeMaterial;
        private Effect _purge;
        private MeshFilter _purgeFilter;
        private Effect _hitCorona;
        private Light _flash;
        private MaterialPropertyBlock _properties;
        private static readonly int s_tint = Shader.PropertyToID("_Tint");
        private static readonly int s_clock = Shader.PropertyToID("_Clock");
        private static readonly int s_opacity = Shader.PropertyToID("_Opacity");
        private static readonly int s_surfaceFront = Shader.PropertyToID("_SurfaceFront");
        private static readonly int s_purge = Shader.PropertyToID("_SurfacePurge");
        private static readonly int s_purgeProjection = Shader.PropertyToID("_PurgeProjection");
        private static readonly int s_sourceBlend = Shader.PropertyToID("_SrcBlend");
        private static readonly int s_destinationBlend = Shader.PropertyToID("_DstBlend");
        private static readonly Color s_red = new(7.5f, .13f, .045f);
        private static readonly Color s_hot = new(5f, 2.5f, 1.5f);
        private static readonly Color s_warning = new(2.8f, .47f, .075f);
        private static readonly Color s_socket = new(2.75f, 1.53f, .24f);

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _ringMesh = Ring(96, .91f, false);
            _markMesh = Ring(48, .82f, true);
            _beamMesh = Cylinder(16);
            _streakMesh = Cylinder(5);
            _laneMesh = ChargeLane();
            _socketMesh = Ring(64, .88f, true, true);
            _waves = new SurfaceEffect[ExecutorWavefield.Capacity];
            _nodeBeacons = new Effect[6];
            for (var index = 0; index < _nodeBeacons.Length; index++) _nodeBeacons[index] = Create("Open reactor targeting rim", _socketMesh, Core);
            _impact = Create("Surface impact", _markMesh, Energy);
            _path = Create("Charge lane", _laneMesh, Energy);
            _nextPath = Create("Charge continuation", _laneMesh, Energy);
            _rollChargeGlow = Create("Charge ignition", _ringMesh, Energy);
            _target = Create("Target lock", _markMesh, Energy);
            _closingRing = Create("Impact clock", _ringMesh, Core);
            _beamCore = Create("Beam / white core", _beamMesh, Core);
            _beamShell = Create("Beam / plasma mantle", _beamMesh, Energy);
            _bombs = new Effect[BombSlots];
            _bolts = new Effect[BombSlots];
            _sparks = new Effect[16];
            _coil = new Effect[7];
            _barrageMuzzles = new Effect[2];
            _hitSparks = new Effect[11];
            _hitCorona = Create("Reactor ionization", _markMesh, Core);
            var lamp = new GameObject("Short-range plasma illumination");
            lamp.transform.SetParent(transform, false);
            _flash = lamp.AddComponent<Light>();
            _flash.type = LightType.Point;
            _flash.color = new Color(1f, .22f, .10f);
            _flash.shadows = LightShadows.None;
            _flash.range = 7f;
            _flash.enabled = false;
            for (var index = 0; index < _hitSparks.Length; index++) _hitSparks[index] = Create("Localized contact spark", _streakMesh, Core);
            for (var index = 0; index < BombSlots; index++)
            {
                _bombs[index] = Create("Bomb strike indicator", _markMesh, Energy);
                _bolts[index] = Create("Bomb flight / ignition tail", _beamMesh, Core);
            }
            for (var index = 0; index < _sparks.Length; index++) _sparks[index] = Create("Impact fragment", _streakMesh, Core);
            for (var index = 0; index < _coil.Length; index++) _coil[index] = Create("Field compression ring", _ringMesh, Energy);
            for (var index = 0; index < _barrageMuzzles.Length; index++)
                _barrageMuzzles[index] = Create("Barrage emitter flare", _markMesh, Energy);
        }

        internal void Present(ExecutorBossController boss, in ExecutorBossController.Frame frame, bool effects)
        {
            var motion = frame.Motion;
            var windup = frame.Stage is ExecutorStage.Telegraph or ExecutorStage.Windup;
            var execute = frame.Stage == ExecutorStage.Execution;
            var recover = frame.Stage == ExecutorStage.Recovery;
            var clock = frame.Clock;
            var open = windup || execute || recover;
            var beam = frame.Attack == ExecutorAttack.LaserSweep && (windup || execute);
            if (beam)
            {
                var radius = execute ? motion.Radius : .035f;
                Line(_beamCore, motion.BeamStart, motion.BeamEnd, radius * .44f, s_hot, clock, 1);
                Line(_beamShell, motion.BeamStart, motion.BeamEnd, radius, execute ? s_red : s_warning, clock, .8f);
                var direction = (motion.BeamEnd - motion.BeamStart).normalized;
                Mark(_impact, motion.BeamEnd - direction * .07f, -direction, radius * 2.6f, s_hot, clock, execute ? .87f : .52f);
                for (var index = 0; index < _coil.Length; index++)
                {
                    var p = Mathf.Repeat(index / (float)_coil.Length + clock * .9f, 1f);
                    var point = Vector3.Lerp(motion.BeamStart, motion.BeamEnd, p);
                    Mark(_coil[index], point, direction, radius * (1.1f + p), s_hot, clock + index, execute && effects ? .5f * (1f - p) : 0f);
                }
            }
            else
            {
                Hide(_beamCore, _beamShell, _impact);
                foreach (var item in _coil) item.Renderer.enabled = false;
            }

            var leap = boss.Attacks.IsLeap(frame.Attack);
            var roll = boss.Attacks.IsRoll(frame.Attack);
            var shock = frame.Attack == ExecutorAttack.GravityShockwave;
            var up = boss.Arena.Center.up;
            var pulse = effects ? .65f + Mathf.Sin(clock * 10f) * .19f : .76f;
            if (roll && windup)
            {
                var inset = boss.Tuning.Radius;
                var normal = frame.SupportNormal;
                var firstLength = Mathf.Min(motion.RollRemaining, Vector3.Distance(motion.RollCenter, motion.End));
                var start = ProjectLane(boss.Arena, motion.RollCenter, normal);
                var end = start + motion.Direction * firstLength;
                var locked = frame.Stage == ExecutorStage.Windup;
                Strip(_path, start, end, normal, inset, clock, locked);
                var remaining = motion.RollRemaining - firstLength;
                if (frame.Phase == ExecutorPhase.Overdrive && remaining > .1f && motion.NextNormal.sqrMagnitude > .95f)
                {
                    var next = motion.NextNormal;
                    var direction = Quaternion.FromToRotation(normal, next) * motion.Direction;
                    var continuation = boss.Arena.RollBoundary(motion.End, direction, inset, out _);
                    var nextStart = ProjectLane(boss.Arena, motion.End, next);
                    var nextEnd = nextStart + direction * Mathf.Min(remaining, Vector3.Distance(motion.End, continuation));
                    Strip(_nextPath, nextStart, nextEnd, next, inset, clock + .11f, locked);
                }
                else _nextPath.Renderer.enabled = false;
                Mark(_rollChargeGlow, boss.Rig.Center + motion.Direction * (inset + .12f), motion.Direction,
                    locked ? 1.28f : 1.94f - frame.Progress * .66f, locked ? s_red : s_warning, clock, pulse);
            }
            else Hide(_path, _nextPath, _rollChargeGlow);

            if (shock && windup)
            {
                var geometry = boss.Wavefield.GeometryFor(boss.Arena);
                _warningField ??= new ExecutorSurfaceField(geometry);
                _warningField.SetSource(motion.Target, motion.Normal);
                DrawSurface(ref _warning, boss.Arena, geometry, _warningField, 2.7f * pulse, .35f, s_warning, clock, pulse);
            }
            else if (_warning != null) _warning.Effect.Renderer.enabled = false;

            if (leap && (windup || execute))
            {
                var projection = ProjectLane(boss.Arena, motion.Target, motion.Normal);
                Mark(_target, projection, motion.Normal, motion.Radius, execute ? s_red : s_warning, clock, pulse);
                var countdown = execute ? 1f - frame.Progress : 1f;
                Mark(_closingRing, projection, motion.Normal, motion.Radius * (1f + .56f * countdown),
                    s_hot, clock, effects && execute ? .53f : 0f);
            }
            else Hide(_target, _closingRing);

            PresentWaves(boss, frame);
            PresentBarrage(boss, frame, windup, execute);
            PresentPurge(boss, frame, effects);

            for (var index = 0; index < _nodeBeacons.Length; index++)
            {
                var node = boss.Rig.Nodes[index];
                var active = (frame.OpenNodes & (ExecutorNodes)(1 << index)) != 0;
                if (!active)
                {
                    _nodeBeacons[index].Renderer.enabled = false;
                    continue;
                }
                var center = node.bounds.center;
                var axis = boss.Rig.ApertureNormal(index);
                var radius = index == 3 ? .56f : index >= 4 ? .46f : .38f;
                var closing = effects && frame.DebugNodes == ExecutorNodes.None ? Mathf.InverseLerp(.28f, 0f, frame.ExposureLeft) : 0f;
                Mark(_nodeBeacons[index], center + axis * .123f, axis, radius * (1f - .16f * closing),
                    s_socket, clock, .78f - closing * .21f);
            }

            var bomb = frame.Attack == ExecutorAttack.EnergyBombardment && open;
            for (var index = 0; index < BombSlots; index++)
            {
                if (!bomb || index >= boss.Tuning.Settings(frame.Attack).Count)
                {
                    Hide(_bombs[index], _bolts[index]);
                    continue;
                }
                var count = boss.Tuning.Settings(frame.Attack).Count;
                var p = execute ? boss.Attacks.BombProgress(frame.Progress, index, count) : recover ? 1f : 0f;
                var hit = (motion.Hits & (1 << index)) != 0;
                var target = motion.Bomb(index);
                var execution = boss.Tuning.Settings(frame.Attack).Execution;
                var arrival = boss.Attacks.BombArrival(index, count);
                var sinceImpact = execute ? (frame.Progress - arrival) * execution : recover ? (1f - arrival) * execution + frame.Age : 0f;
                Mark(_bombs[index], ProjectLane(boss.Arena, target, motion.Normal), motion.Normal, motion.Radius * (hit ? 1f + sinceImpact * .31f : 1f), hit ? s_hot : p > .6f ? s_red : s_warning, clock + index,
                    hit ? Mathf.Clamp01(1f - sinceImpact * 4.8f) * .9f : pulse);
                if (execute && p > 0f && p < 1f)
                    Line(_bolts[index], boss.Attacks.BombPosition(motion, index, Mathf.Max(0f, p - .13f)), boss.Attacks.BombPosition(motion, index, p), .21f, s_hot, clock, 1f);
                else _bolts[index].Renderer.enabled = false;
            }

            var collapse = frame.Stage == ExecutorStage.Collapse;
            var transition = frame.Stage == ExecutorStage.Transition;
            var flash = collapse ? Mathf.Max(0f, 1f - Mathf.Abs(frame.Progress - .63f) * 4f) :
                transition ? Mathf.Max(0f, 1f - Mathf.Abs(frame.Progress - .51f) * 4f) : motion.Flash;
            var chargeFlash = roll && execute ? .62f : 0f;
            var strike = (shock || leap) && motion.Fired > 0 ? motion.Target : bomb && motion.Hits != 0 ? motion.Bomb(LastBomb(motion.Hits)) : boss.Rig.Center;
            if (roll && execute) strike = boss.Arena.ProjectToSurface(frame.Position, frame.SupportNormal) + frame.SupportNormal * .2f;
            var brightness = Mathf.Max(flash, chargeFlash);
            var wallPulse = Mathf.Repeat(clock * .77f, 1f);
            if (effects && frame.Phase == ExecutorPhase.Overdrive && open && brightness < .015f && wallPulse < .21f)
            {
                var angle = Mathf.Floor(clock * .77f) * 137.508f;
                strike = boss.Arena.Center.position + Quaternion.AngleAxis(angle, up) * boss.Arena.Center.forward * (boss.Arena.Radius - .7f) + up * 6.1f;
                brightness = .38f * (1f - wallPulse / .21f);
            }
            _flash.enabled = effects && (brightness > .015f || beam && execute);
            if (_flash.enabled)
            {
                _flash.transform.position = beam && execute ? motion.BeamStart : strike + up * .3f;
                _flash.intensity = beam && execute ? 2f : brightness * 3.8f;
            }
            PresentHit(frame, effects);
            for (var index = 0; index < _sparks.Length; index++)
            {
                if ((!effects && index > 4) || brightness < .025f)
                {
                    _sparks[index].Renderer.enabled = false;
                    continue;
                }
                var a = index * 2.399963f;
                var direction = new Vector3(Mathf.Sin(a), .28f + (index % 5) * .2f, Mathf.Cos(a)).normalized;
                var age = 1f - flash + (index % 3) * .12f;
                var start = strike + direction * (age * (collapse ? 7f : 2.7f)) - up * (age * age * .59f);
                var end = start + direction * (.17f + brightness * .55f);
                Line(_sparks[index], start, end, .023f + index % 3 * .013f, index % 4 == 0 ? s_red : s_hot, clock, brightness);
            }
        }

        private void PresentBarrage(ExecutorBossController boss, in ExecutorBossController.Frame frame, bool windup, bool execute)
        {
            var barrage = frame.Attack is ExecutorAttack.RadialBarrage or ExecutorAttack.OverdriveBarrage;
            var amount = !barrage ? 0f : windup ? Mathf.Lerp(.25f, .65f, frame.Progress) : execute ? frame.Motion.Flash : 0f;
            for (var index = 0; index < _barrageMuzzles.Length; index++)
            {
                var muzzle = boss.Rig.Radial[index % boss.Rig.Radial.Length];
                var normal = (muzzle.position - boss.Rig.Center).normalized;
                Mark(_barrageMuzzles[index], muzzle.position + normal * .08f, normal, .35f + .58f * amount,
                    execute ? s_hot : s_red, frame.Clock + index * .17f, amount);
            }
        }

        private void PresentWaves(ExecutorBossController boss, in ExecutorBossController.Frame frame)
        {
            var waveState = frame.Waves;
            for (var index = 0; index < _waves.Length; index++)
            {
                ref var wave = ref boss.Wavefield.At(ref waveState, index);
                if (wave.Active && wave.Radius > .05f)
                {
                    var geometry = boss.Wavefield.GeometryFor(boss.Arena);
                    var field = boss.Wavefield.FieldFor(boss.Arena, index, wave);
                    DrawSurface(ref _waves[index], boss.Arena, geometry, field, wave.Radius, ExecutorWavefield.HalfWidth, s_red, frame.Clock + index * .11f, .8f);
                }
                else if (_waves[index] != null) _waves[index].Effect.Renderer.enabled = false;
            }
        }

        internal void PreparePurgeReceivers(ExecutorArena arena)
        {
            var revision = arena.WallPanels?.HeatReceiverRevision ?? 0;
            if (_purgeReceivers != null && _purgeReceiverRevision == revision) return;
            _purgeReceiverRevision = revision;
            _purgeReceivers = new ExecutorPurgeReceivers(arena);
            for (var i = 0; i < _purgeMeshes.Length; i++)
            {
                if (_purgeMeshes[i] != null) Destroy(_purgeMeshes[i]);
                _purgeMeshes[i] = null;
            }
        }

        private void PresentPurge(ExecutorBossController boss, in ExecutorBossController.Frame frame, bool effects)
        {
            var phase = boss.PurgePhase(frame);
            if (phase == SurfaceHeatPhase.Off)
            {
                if (_purgeFilter != null) _purge.Renderer.enabled = false;
                return;
            }

            var arena = boss.Arena;
            var wall = frame.PurgeSurface == ExecutorSurface.Wall;
            var key = wall ? 2 + frame.PurgeFacet : frame.PurgeSurface == ExecutorSurface.Floor ? 0 : 1;
            PreparePurgeReceivers(arena);
            var mesh = _purgeMeshes[key] ??= _purgeReceivers.Create(frame.PurgeSurface, frame.PurgeFacet);
            if (_purgeFilter == null)
            {
                // Use opacity+emission for this decal only. Existing laser/plasma
                // users of this shader must retain their additive blend.
                _purgeMaterial = new Material(Energy) { name = "EX-01 receiver heat" };
                _purgeMaterial.SetFloat(s_sourceBlend, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _purgeMaterial.SetFloat(s_destinationBlend, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _purge = Create("Containment surface purge", mesh, _purgeMaterial);
                _purgeFilter = _purge.Transform.GetComponent<MeshFilter>();
            }
            if (_purgeFilter.sharedMesh != mesh) _purgeFilter.sharedMesh = mesh;

            var age = frame.Purge.Age(frame.Clock);
            var warning = boss.Tuning.PurgeWarning;
            var countdown = Mathf.Clamp01(age / warning);
            var blast = phase == SurfaceHeatPhase.Burst ? Mathf.Clamp01(1f - (age - warning) / boss.Tuning.PurgeBlast) : 0f;
            var cooling = age - warning - boss.Tuning.PurgeBlast - boss.Tuning.PurgeHot;
            var opacity = phase switch
            {
                SurfaceHeatPhase.Warning => Mathf.Lerp(.65f, .86f, countdown),
                SurfaceHeatPhase.Burst => effects ? .92f : .78f,
                SurfaceHeatPhase.Hot => .84f,
                _ => .55f * (1f - Mathf.Clamp01(cooling / Mathf.Max(.001f, boss.Tuning.PurgeSettle)))
            };
            var flags = (phase == SurfaceHeatPhase.Warning ? 0f : 1f) + (effects ? 0f : 4f);
            _properties.SetVector(s_purge, new Vector4(1f, countdown, blast, flags));
            _properties.SetVector(s_purgeProjection, new Vector4(wall ? 1f : 0f, arena.Height, Mathf.Tan(Mathf.PI / ExecutorArena.Sides), 0f));
            Draw(_purge, arena.Center.position, arena.Center.rotation, Vector3.one,
                phase == SurfaceHeatPhase.Warning ? new Color(2.15f, .79f, .13f) : new Color(2.42f, .20f, .085f),
                frame.Clock, opacity);
            _properties.Clear();
        }

        private void DrawSurface(ref SurfaceEffect effect, ExecutorArena arena, ExecutorSurfaceField.Geometry geometry,
            ExecutorSurfaceField field, float radius, float width, Color tint, float clock, float opacity)
        {
            _surfaceMesh ??= new ExecutorSurfaceMesh(geometry);
            if (effect == null)
            {
                var mesh = _surfaceMesh.Create();
                effect = new SurfaceEffect(Create("Containment shock front", mesh, Energy), mesh, _surfaceMesh.CreateUv());
            }
            if (effect.Revision != field.Revision)
            {
                _surfaceMesh.Map(effect.Mesh, effect.Uv, field);
                effect.Revision = field.Revision;
            }
            _properties.SetVector(s_surfaceFront, new Vector4(radius, width, 0f, 0f));
            Draw(effect.Effect, arena.Center.position, arena.Center.rotation, Vector3.one, tint, clock, opacity);
            _properties.Clear();
        }

        private void PresentHit(in ExecutorBossController.Frame frame, bool effects)
        {
            var age = frame.HitAge;
            var bright = Mathf.Clamp01(1f - age / (frame.WeakHit ? .36f : .19f));
            var normal = frame.HitNormal.sqrMagnitude > .01f ? frame.HitNormal : Vector3.forward;
            var contact = frame.HitPoint;
            var tangent = Vector3.Cross(normal, Vector3.up).normalized;
            if (tangent.sqrMagnitude < .01f) tangent = Vector3.right;
            var bitangent = Vector3.Cross(normal, tangent);
            var tint = frame.WeakHit ? s_socket : new Color(3.3f, 2.8f, 2.4f);
            for (var index = 0; index < _hitSparks.Length; index++)
            {
                var item = _hitSparks[index];
                if (bright <= 0f || index > (effects && frame.WeakHit ? 10 : 4))
                {
                    item.Renderer.enabled = false;
                    continue;
                }
                var angle = index * 2.399963f;
                var axis = (normal + (Mathf.Cos(angle) * tangent + Mathf.Sin(angle) * bitangent) * (.5f + .2f * (index % 4))).normalized;
                var origin = contact + axis * (age * (5f + index * .3f));
                var end = origin + axis * (bright * (frame.WeakHit ? .52f : .27f));
                Line(item, origin, end, frame.WeakHit ? .024f : .014f, index % 4 == 0 && frame.WeakHit ? s_red : tint, frame.Clock, bright);
            }
            Mark(_hitCorona, contact + normal * .028f, normal, .11f + age * 2.4f, s_socket, frame.Clock, frame.WeakHit ? bright : 0f);
        }

        private int LastBomb(int hits)
        {
            for (var index = BombSlots - 1; index > 0; index--) if ((hits & (1 << index)) != 0) return index;
            return 0;
        }

        private static Vector3 ProjectLane(ExecutorArena arena, Vector3 point, Vector3 normal)
        {
            // Clear the removable cladding as well as the collision shell; the two are not coplanar.
            var lift = arena.SurfaceType(normal) switch
            {
                ExecutorSurface.Wall => ExecutorSurfaceField.WallEffectInset,
                ExecutorSurface.Ceiling => .31f,
                _ => .118f
            };
            return arena.ProjectToSurface(point, normal, lift);
        }

        private void Strip(Effect effect, Vector3 start, Vector3 end, Vector3 up, float width, float clock, bool locked)
        {
            var direction = end - start;
            if (direction.sqrMagnitude < .01f) { effect.Renderer.enabled = false; return; }
            Draw(effect, (start + end) / 2f, Quaternion.LookRotation(direction, up), new Vector3(width, 1f, direction.magnitude),
                locked ? s_red : s_warning, clock, locked ? .93f : .82f);
        }

        private void Mark(Effect effect, Vector3 center, Vector3 normal, float radius, Color tint, float clock, float opacity)
        {
            var along = Vector3.ProjectOnPlane(Vector3.forward, normal);
            if (along.sqrMagnitude < .01f) along = Vector3.ProjectOnPlane(Vector3.right, normal);
            Draw(effect, center, Quaternion.LookRotation(along, normal), Vector3.one * Mathf.Max(.005f, radius), tint, clock, opacity);
        }

        private void Line(Effect effect, Vector3 start, Vector3 end, float radius, Color tint, float clock, float opacity)
        {
            var delta = end - start;
            if (delta.sqrMagnitude < .000001f) { effect.Renderer.enabled = false; return; }
            Draw(effect, (start + end) * .5f, Quaternion.LookRotation(delta), new Vector3(radius, radius, delta.magnitude), tint, clock, opacity);
        }

        private void Draw(Effect effect, Vector3 point, Quaternion rotation, Vector3 scale, Color tint, float clock, float opacity)
        {
            effect.Renderer.enabled = opacity > .001f;
            if (!effect.Renderer.enabled) return;
            effect.Transform.SetPositionAndRotation(point, rotation);
            effect.Transform.localScale = scale;
            _properties.SetColor(s_tint, tint);
            _properties.SetFloat(s_clock, clock);
            _properties.SetFloat(s_opacity, opacity);
            effect.Renderer.SetPropertyBlock(_properties);
        }

        private void Hide(Effect first, Effect second)
        {
            first.Renderer.enabled = false;
            second.Renderer.enabled = false;
        }

        private void Hide(Effect first, Effect second, Effect third)
        {
            Hide(first, second);
            third.Renderer.enabled = false;
        }

        private Effect Create(string title, Mesh mesh, Material material)
        {
            var go = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.enabled = false;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return new Effect(go.transform, renderer);
        }

        private Mesh ChargeLane()
        {
            // Rails mark the swept radius; chevrons convey direction, even on a wall or the roof.
            const int arrows = 5;
            const int strips = 2 + arrows * 2;
            var vertices = new Vector3[strips * 4];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[strips * 6];
            var stroke = 0;
            for (var side = -1; side <= 1; side += 2)
            {
                Add(new Vector3(side * .98f, 0f, -.5f), new Vector3(side * .98f, 0f, .5f), Vector3.right * .025f);
                for (var index = 0; index < arrows; index++)
                {
                    var z = (index + .5f) / arrows - .5f;
                    Add(new Vector3(side * .57f, 0f, z - .036f), new Vector3(0f, 0f, z + .018f), Vector3.forward * .007f);
                }
            }
            return MakeMesh(vertices, uv, triangles, "EX-01 / projected charge envelope");

            void Add(Vector3 a, Vector3 b, Vector3 half)
            {
                var v = stroke * 4;
                var t = stroke++ * 6;
                vertices[v] = a - half; vertices[v + 1] = a + half;
                vertices[v + 2] = b - half; vertices[v + 3] = b + half;
                uv[v] = Vector2.zero; uv[v + 1] = Vector2.up;
                uv[v + 2] = Vector2.right; uv[v + 3] = Vector2.one;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
            }
        }

        private Mesh Ring(int segments, float inner, bool ticks, bool bracket = false)
        {
            var vertices = new Vector3[(segments + 1) * 4];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[(bracket ? segments / 2 : segments) * 18];
            var wedge = 0;
            for (var i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                var angle = t * 2f * Mathf.PI;
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var k = i * 4;
                vertices[k] = dir * (ticks ? inner - .055f : inner);
                vertices[k + 1] = dir * (ticks ? inner : .967f);
                vertices[k + 2] = dir + Vector3.up * (ticks ? .004f : .015f);
                vertices[k + 3] = dir * 1.006f + Vector3.up * (ticks ? .005f : .054f);
                for (var side = 0; side < 4; side++) uv[k + side] = new Vector2(t, side / 3f);
                if (i == segments || bracket && i % 16 >= 8) continue;
                var start = wedge++ * 18;
                for (var side = 0; side < 3; side++)
                {
                    var j = start + side * 6;
                    var a = k + side;
                    triangles[j] = a; triangles[j + 1] = a + 1; triangles[j + 2] = a + 4;
                    triangles[j + 3] = a + 1; triangles[j + 4] = a + 5; triangles[j + 5] = a + 4;
                }
            }
            return MakeMesh(vertices, uv, triangles, "Executor radial field mesh");
        }

        private Mesh Cylinder(int segments)
        {
            var vertices = new Vector3[(segments + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[segments * 6];
            for (var i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                var theta = t * 2f * Mathf.PI;
                var p = new Vector3(Mathf.Cos(theta), Mathf.Sin(theta), -.5f);
                var k = i * 2;
                vertices[k] = p;
                vertices[k + 1] = p + Vector3.forward;
                uv[k] = new Vector2(0f, t);
                uv[k + 1] = new Vector2(1f, t);
                if (i == segments) continue;
                var j = i * 6;
                triangles[j] = k; triangles[j + 1] = k + 1; triangles[j + 2] = k + 2;
                triangles[j + 3] = k + 1; triangles[j + 4] = k + 3; triangles[j + 5] = k + 2;
            }
            return MakeMesh(vertices, uv, triangles, "Executor cylindrical field mesh");
        }

        private Mesh MakeMesh(Vector3[] vertices, Vector2[] uv, int[] triangles, string title)
        {
            var mesh = new Mesh { name = title, vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            Destroy(_ringMesh);
            Destroy(_markMesh);
            Destroy(_beamMesh);
            Destroy(_streakMesh);
            Destroy(_laneMesh);
            Destroy(_socketMesh);
            if (_warning != null) Destroy(_warning.Mesh);
            foreach (var wave in _waves)
                if (wave != null) Destroy(wave.Mesh);
            if (_purgeMaterial != null) Destroy(_purgeMaterial);
            foreach (var mesh in _purgeMeshes)
                if (mesh != null) Destroy(mesh);
        }

        private sealed class SurfaceEffect
        {
            internal readonly Effect Effect;
            internal readonly Mesh Mesh;
            internal readonly Vector2[] Uv;
            internal int Revision;

            internal SurfaceEffect(Effect effect, Mesh mesh, Vector2[] uv) { Effect = effect; Mesh = mesh; Uv = uv; }
        }

        private readonly struct Effect
        {
            internal readonly Transform Transform;
            internal readonly MeshRenderer Renderer;
            internal Effect(Transform transform, MeshRenderer renderer) { Transform = transform; Renderer = renderer; }
        }
    }
}

