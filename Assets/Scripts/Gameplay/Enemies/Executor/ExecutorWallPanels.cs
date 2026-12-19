using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Overtime
{
    internal sealed class ExecutorWallPanels : IDisposable
    {
        private const int Rows = 3;
        private const int SafeColumns = 11;
        internal const int HorizontalSegments = 12;
        internal const float HorizontalRadius = 13f;
        internal const float WarningDuration = 4f;
        private const float NearbyWarning = 6f;
        private const float BeamDelay = .62f;
        private const float FallDuration = 1.65f;
        private static readonly int s_tint = Shader.PropertyToID("_Tint");
        private static readonly int s_clock = Shader.PropertyToID("_Clock");
        private static readonly int s_opacity = Shader.PropertyToID("_Opacity");

        internal struct State
        {
            internal float Clock, NextDamage, OverdriveStart;
            internal int Released, Warned, PursuitWarnings;
            internal bool Overdrive;
        }

        private sealed class Panel
        {
            internal readonly List<int> Triangles = new();
            internal int Order = -1;
            internal float PursuitWarning, OverdriveWarning;
            internal Vector3 Center, Normal, Across, Along;
            internal ExecutorSurface Surface = ExecutorSurface.Wall;
            internal Bounds Bounds;
            internal Mesh Mesh;
            internal MeshRenderer Falling, Cover;
            internal int RayStart, RayEnd;
        }

        private readonly ExecutorArena _arena;
        private readonly ExecutorTuning _tuning;
        private readonly MeshFilter _cladding;
        private readonly Mesh _original, _remaining, _beams;
        private readonly Material _claddingMaterial, _plasma;
        private readonly MeshRenderer _beamRenderer;
        private readonly Panel[,] _panels = new Panel[ExecutorArena.Sides, Rows];
        private readonly Panel[][] _horizontal = new Panel[2][];
        private readonly Panel[] _sequence;
        private readonly int _pursuitLimit;
        private readonly List<int> _visibleFaces = new(), _activeBeams = new();
        private readonly MaterialPropertyBlock _properties = new();
        private int _visibleCount = -1, _energizedCount = -1;
        private bool _presentedIntact;

        internal ExecutorWallPanels(ExecutorArena arena, MeshRenderer cladding, Material plasma, uint seed, ExecutorTuning tuning)
        {
            _arena = arena;
            _tuning = tuning;
            _claddingMaterial = cladding.sharedMaterial;
            _plasma = plasma;
            _cladding = cladding.GetComponent<MeshFilter>();
            _original = _cladding.sharedMesh;
            _remaining = Object.Instantiate(_original);
            _remaining.name = "Remaining containment cladding";
            _remaining.MarkDynamic();

            var vertices = _original.vertices;
            var normals = _original.normals;
            var uv = _original.uv;
            var triangles = _original.triangles;
            for (var index = 0; index < triangles.Length; index += 3)
            {
                var middle = (vertices[triangles[index]] + vertices[triangles[index + 1]] + vertices[triangles[index + 2]]) / 3f;
                var local = arena.Center.InverseTransformPoint(_cladding.transform.TransformPoint(middle));
                var facet = Facet(local);
                var row = Row(local.y);
                var panel = _panels[facet, row] ??= new Panel();
                for (var corner = 0; corner < 3; corner++)
                    panel.Triangles.Add(triangles[index + corner]);
            }

            var columns = new List<int>();
            for (var facet = 0; facet < ExecutorArena.Sides; facet++)
                if (_panels[facet, 0] != null) columns.Add(facet);
            var random = new System.Random(unchecked((int)seed));
            var safe = new HashSet<int>();
            var offset = random.Next(columns.Count);
            for (var index = 0; index < SafeColumns; index++)
                safe.Add(columns[(offset + index * columns.Count / SafeColumns) % columns.Count]);
            var walls = new List<Panel>();
            foreach (var facet in columns)
                for (var row = 0; row < Rows; row++)
                    if (!safe.Contains(facet) && _panels[facet, row] != null) walls.Add(_panels[facet, row]);
            var floor = BuildHorizontal(ExecutorSurface.Floor, random);
            var ceiling = BuildHorizontal(ExecutorSurface.Ceiling, random);
            Shuffle(walls, random);
            Shuffle(floor, random);
            Shuffle(ceiling, random);
            var early = new List<Panel>();
            var late = new List<Panel>();
            Distribute(walls, 8, early, late);
            Distribute(floor, 2, early, late);
            Distribute(ceiling, 2, early, late);
            Shuffle(early, random);
            Shuffle(late, random);
            _pursuitLimit = early.Count;
            early.AddRange(late);
            _sequence = early.ToArray();

            var beamVertices = new List<Vector3>();
            var beamUv = new List<Vector2>();
            var beamHost = new GameObject("Exposed containment ray banks", typeof(MeshFilter), typeof(MeshRenderer));
            beamHost.transform.SetParent(arena.Center, false);
            _beams = new Mesh { name = "Containment ray banks" };
            _beams.MarkDynamic();
            beamHost.GetComponent<MeshFilter>().sharedMesh = _beams;
            _beamRenderer = beamHost.GetComponent<MeshRenderer>();
            _beamRenderer.sharedMaterial = plasma;
            _beamRenderer.enabled = false;
            _beamRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var pursuitTime = -2f;
            var overdriveTime = -.45f;
            for (var index = 0; index < _sequence.Length; index++)
            {
                var panel = _sequence[index];
                pursuitTime += Mathf.Lerp(3.9f, 4.8f, (float)random.NextDouble());
                overdriveTime += Mathf.Lerp(.9f, 1.25f, (float)random.NextDouble());
                panel.Order = index;
                panel.PursuitWarning = pursuitTime;
                panel.OverdriveWarning = overdriveTime;
                if (panel.Surface == ExecutorSurface.Wall)
                {
                    var count = panel.Triangles.Count;
                    var points = new Vector3[count];
                    var directions = new Vector3[count];
                    var texture = new Vector2[count];
                    var faces = new int[count];
                    var bounds = new Bounds(vertices[panel.Triangles[0]], Vector3.zero);
                    foreach (var vertex in panel.Triangles) bounds.Encapsulate(vertices[vertex]);
                    panel.Center = arena.Center.InverseTransformPoint(_cladding.transform.TransformPoint(bounds.center));
                    var bearing = arena.Angle(Facet(panel.Center));
                    panel.Normal = -new Vector3(Mathf.Sin(bearing), 0f, Mathf.Cos(bearing));
                    panel.Across = Vector3.Cross(panel.Normal, Vector3.up);
                    panel.Along = Vector3.up;
                    for (var i = 0; i < count; i++)
                    {
                        var source = panel.Triangles[i];
                        var point = arena.Center.InverseTransformPoint(_cladding.transform.TransformPoint(vertices[source])) - panel.Center;
                        points[i] = point;
                        directions[i] = arena.Center.InverseTransformDirection(_cladding.transform.TransformDirection(normals[source]));
                        texture[i] = uv[source];
                        faces[i] = i;
                        panel.Bounds.Encapsulate(new Vector3(Vector3.Dot(point, panel.Across), point.y, 0f));
                    }
                    panel.Mesh = new Mesh { name = "Dislodged structural panel", vertices = points, normals = directions, uv = texture, triangles = faces };
                }
                panel.Falling = RendererFor("Falling containment panel", panel.Mesh);
                panel.Falling.enabled = false;
                panel.RayStart = beamVertices.Count;
                for (var ray = 0; ray < 7; ray++)
                {
                    var span = panel.Bounds.extents;
                    var basePoint = panel.Center + panel.Normal * (panel.Surface == ExecutorSurface.Wall ? .35f : .14f) +
                        panel.Across * ((ray - 3) * span.x * .27f);
                    var start = basePoint - panel.Along * (span.y - .12f) - panel.Across * .24f;
                    var end = basePoint + panel.Along * (span.y - .12f) + panel.Across * .24f;
                    var width = panel.Across * (ray % 2 == 0 ? .045f : .07f);
                    beamVertices.Add(start - width); beamVertices.Add(start + width); beamVertices.Add(end - width);
                    beamVertices.Add(start + width); beamVertices.Add(end + width); beamVertices.Add(end - width);
                    beamUv.Add(Vector2.zero); beamUv.Add(Vector2.up); beamUv.Add(Vector2.right);
                    beamUv.Add(Vector2.up); beamUv.Add(Vector2.one); beamUv.Add(Vector2.right);
                }
                panel.RayEnd = beamVertices.Count;
            }
            _beams.SetVertices(beamVertices);
            _beams.SetUVs(0, beamUv);
            _beams.RecalculateBounds();
        }

        internal bool Enabled => _tuning.EnableArenaPanelShedding;
        internal int Capacity => _sequence.Length;
        internal int HeatReceiverRevision => Mathf.Max(0, _visibleCount);

        internal void AddStationaryHeatCovers(List<MeshRenderer> renderers)
        {
            foreach (var surface in _horizontal)
                foreach (var panel in surface)
                    if (panel.Cover.enabled) renderers.Add(panel.Cover);
        }

        internal bool IsContinuousColumn(int facet)
        {
            for (var row = 0; row < Rows; row++)
                if (_panels[facet, row] == null || _panels[facet, row].Order >= 0) return false;
            return true;
        }

        internal void Advance(ref State state, ExecutorBossController boss, ExecutorPhase phase, float dt)
        {
            if (!Enabled)
            {
                state = default;
                return;
            }
            if (phase == ExecutorPhase.Lockdown || _sequence.Length == 0) return;
            if (phase == ExecutorPhase.Overdrive && !state.Overdrive)
            {
                state.Overdrive = true;
                state.OverdriveStart = state.Clock;
                state.PursuitWarnings = state.Warned;
            }
            state.Clock += dt;
            var limit = phase == ExecutorPhase.Pursuit ? _pursuitLimit : _sequence.Length;
            while (state.Warned < limit && state.Clock >= WarningAt(state, state.Warned))
            {
                boss.Sound(ExecutorCue.Signal, _arena.Center.TransformPoint(_sequence[state.Warned].Center), .95f);
                state.Warned++;
            }
            while (state.Released < state.Warned && state.Clock >= WarningAt(state, state.Released) + WarningDuration)
            {
                boss.Sound(ExecutorCue.ArmorHit, _arena.Center.TransformPoint(_sequence[state.Released].Center), .57f);
                state.Released++;
            }
            DamagePlayer(ref state, boss, dt);
        }

        internal void DamagePlayer(ref State state, ExecutorBossController boss, float dt)
        {
            if (!Enabled)
            {
                state = default;
                return;
            }
            state.NextDamage = Mathf.Max(0f, state.NextDamage - dt);
            if (state.NextDamage <= 0f && TryHazard(state, boss.Target, out var source) && boss.Hurt(12, source))
                state.NextDamage = .58f;
        }

        private float WarningAt(in State state, int order) => state.Overdrive && order >= state.PursuitWarnings
            ? state.OverdriveStart + _sequence[order - state.PursuitWarnings].OverdriveWarning : _sequence[order].PursuitWarning;

        internal bool TryWarning(in State state, Vector3 target, out Vector3 source)
        {
            source = default;
            if (!Enabled) return false;
            var closest = NearbyWarning * NearbyWarning;
            var found = false;
            for (var index = state.Released; index < state.Warned; index++)
            {
                var point = _arena.Center.TransformPoint(_sequence[index].Center);
                var distance = (target - point).sqrMagnitude;
                if (distance > closest) continue;
                source = point;
                closest = distance;
                found = true;
            }
            return found;
        }

        internal bool TryHazard(in State state, Vector3 target, out Vector3 source)
        {
            source = default;
            if (!Enabled) return false;
            var player = _arena.Center.InverseTransformPoint(target);
            var panel = _panels[Facet(player), Row(player.y)];
            if (ContainsBeam(state, player, panel, out source)) return true;
            if (player.y < 1.5f || player.y >= _arena.Height - 1.5f)
            {
                var horizontal = _horizontal[player.y < 1.5f ? 0 : 1];
                foreach (var cover in horizontal)
                    if (ContainsBeam(state, player, cover, out source)) return true;
            }
            return false;
        }

        private bool ContainsBeam(in State state, Vector3 player, Panel panel, out Vector3 source)
        {
            source = default;
            if (panel == null || panel.Order < 0 || panel.Order >= state.Released ||
                state.Clock - WarningAt(state, panel.Order) < WarningDuration + BeamDelay) return false;
            var fromPanel = player - panel.Center;
            var depth = Vector3.Dot(fromPanel, panel.Normal);
            if (Mathf.Abs(Vector3.Dot(fromPanel, panel.Along)) > panel.Bounds.extents.y ||
                Mathf.Abs(Vector3.Dot(fromPanel, panel.Across)) > panel.Bounds.extents.x ||
                depth < -.18f || depth > 1.26f) return false;
            source = _arena.Center.TransformPoint(panel.Center);
            return true;
        }

        internal void Present(in State snapshot, bool active, bool pauseWarnings, bool suppressBeams)
        {
            // The profile is encounter configuration, not part of a rewind frame.
            // Still normalize incoming presentation snapshots so toggling off restores an already-shed shell.
            var enabled = Enabled;
            if (!enabled && _presentedIntact) return;
            _presentedIntact = !enabled;
            var state = enabled ? snapshot : default;
            if (_visibleCount != state.Released)
            {
                _visibleCount = state.Released;
                if (state.Released == 0) _cladding.sharedMesh = _original;
                else
                {
                    _visibleFaces.Clear();
                    foreach (var panel in _panels)
                        if (panel != null && (panel.Order < 0 || panel.Order >= state.Released)) _visibleFaces.AddRange(panel.Triangles);
                    _remaining.SetTriangles(_visibleFaces, 0, false);
                    _cladding.sharedMesh = _remaining;
                }
                foreach (var surface in _horizontal)
                    foreach (var panel in surface) panel.Cover.enabled = panel.Order < 0 || panel.Order >= state.Released;
            }

            var energized = state.Released;
            while (energized > 0 && state.Clock - WarningAt(state, energized - 1) < WarningDuration + BeamDelay) energized--;
            if (_energizedCount != energized)
            {
                _energizedCount = energized;
                _activeBeams.Clear();
                for (var index = 0; index < energized; index++)
                    for (var vertex = _sequence[index].RayStart; vertex < _sequence[index].RayEnd; vertex++) _activeBeams.Add(vertex);
                _beams.SetTriangles(_activeBeams, 0, false);
            }
            _beamRenderer.enabled = active && !suppressBeams && energized > 0;
            if (_beamRenderer.enabled)
            {
                _properties.SetColor(s_tint, new Color(5.8f, .09f, .026f));
                _properties.SetFloat(s_opacity, .74f);
                _properties.SetFloat(s_clock, state.Clock);
                _beamRenderer.SetPropertyBlock(_properties);
            }

            foreach (var panel in _sequence)
            {
                var elapsed = state.Clock - WarningAt(state, panel.Order);
                var age = elapsed - WarningDuration;
                var warning = panel.Order >= state.Released && panel.Order < state.Warned;
                panel.Falling.enabled = active && (warning && !pauseWarnings || panel.Order < state.Released && age < FallDuration);
                if (!panel.Falling.enabled) continue;
                var falling = panel.Falling.transform;
                if (warning)
                {
                    if (panel.Falling.sharedMaterial != _plasma) panel.Falling.sharedMaterial = _plasma;
                    falling.localPosition = panel.Center + panel.Normal * .026f;
                    falling.localRotation = Quaternion.identity;
                    var pulse = .5f + .5f * Mathf.Cos(elapsed * Mathf.PI * (elapsed < 2.6f ? 3f : 5f));
                    _properties.SetColor(s_tint, new Color(4.5f, .55f, .07f));
                    _properties.SetFloat(s_opacity, .09f + pulse * .36f);
                    _properties.SetFloat(s_clock, state.Clock);
                    panel.Falling.SetPropertyBlock(_properties);
                    continue;
                }
                if (panel.Falling.sharedMaterial != _claddingMaterial)
                {
                    panel.Falling.sharedMaterial = _claddingMaterial;
                    panel.Falling.SetPropertyBlock(null);
                }
                falling.localPosition = panel.Surface == ExecutorSurface.Floor
                    ? panel.Center + panel.Normal * (age * 2.4f - age * age * 2.5f) + panel.Along * (age * .44f)
                    : panel.Center + panel.Normal * (age * .87f) + Vector3.down * Mathf.Min(panel.Center.y - .12f, age * age * 5.2f);
                falling.localRotation = Quaternion.AngleAxis(age * 56f, panel.Across) *
                    Quaternion.AngleAxis(age * (panel.Order % 2 == 0 ? 52f : -52f), panel.Along);
            }
        }

        private List<Panel> BuildHorizontal(ExecutorSurface surface, System.Random random)
        {
            var ceiling = surface == ExecutorSurface.Ceiling;
            var panels = new Panel[HorizontalSegments];
            _horizontal[ceiling ? 1 : 0] = panels;
            var detachable = new List<Panel>();
            var first = random.Next(2);
            for (var index = 0; index < HorizontalSegments; index++)
            {
                var rotation = Quaternion.AngleAxis(index * 360f / HorizontalSegments, Vector3.up);
                var outward = rotation * Vector3.forward;
                var panel = new Panel
                {
                    Surface = surface,
                    Center = outward * HorizontalRadius + Vector3.up * (ceiling ? _arena.Height - .15f : .07f),
                    Normal = ceiling ? Vector3.down : Vector3.up,
                    Along = ceiling ? outward : -outward,
                    Across = rotation * Vector3.right,
                    Bounds = new Bounds(Vector3.zero, new Vector3(3.9f, 4.65f, .1f))
                };
                panel.Mesh = HorizontalPlate(panel);
                panel.Cover = RendererFor(ceiling ? "Ceiling service panel" : "Deck service panel", panel.Mesh);
                panel.Cover.transform.localPosition = panel.Center;
                panels[index] = panel;
                if (index % 2 == first) detachable.Add(panel);
            }
            return detachable;
        }

        private MeshRenderer RendererFor(string title, Mesh mesh)
        {
            var host = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
            host.transform.SetParent(_arena.Center, false);
            host.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = host.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _claddingMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        private static Mesh HorizontalPlate(Panel panel)
        {
            var span = panel.Bounds.extents;
            const float cut = .26f;
            var outline = new[]
            {
                new Vector2(-span.x + cut, -span.y), new Vector2(span.x - cut, -span.y),
                new Vector2(span.x, -span.y + cut), new Vector2(span.x, span.y - cut),
                new Vector2(span.x - cut, span.y), new Vector2(-span.x + cut, span.y),
                new Vector2(-span.x, span.y - cut), new Vector2(-span.x, -span.y + cut)
            };
            var points = new List<Vector3>(outline.Length * 18);
            var uv = new List<Vector2>(points.Capacity);
            var triangles = new List<int>(points.Capacity);
            var front = panel.Normal * .026f;
            var bevel = panel.Normal * -.012f;
            var back = panel.Normal * -.067f;
            for (var index = 0; index < outline.Length; index++)
            {
                var a = panel.Across * outline[index].x + panel.Along * outline[index].y;
                var next = outline[(index + 1) % outline.Length];
                var b = panel.Across * next.x + panel.Along * next.y;
                Fan(front, a * .94f + front, b * .94f + front);
                Fan(a * .94f + front, a + bevel, b + bevel);
                Fan(a * .94f + front, b + bevel, b * .94f + front);
                Fan(a + bevel, a + back, b + back);
                Fan(a + bevel, b + back, b + bevel);
                Fan(back, b + back, a + back);
            }
            var mesh = new Mesh { name = "Beveled containment service tile" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;

            void Fan(Vector3 a, Vector3 b, Vector3 c)
            {
                for (var corner = 0; corner < 3; corner++) triangles.Add(points.Count + corner);
                points.Add(a); points.Add(b); points.Add(c);
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up);
            }
        }

        private static void Distribute(List<Panel> source, int count, List<Panel> early, List<Panel> late)
        {
            for (var index = 0; index < source.Count; index++)
                (index < count ? early : late).Add(source[index]);
        }

        private static void Shuffle(List<Panel> panels, System.Random random)
        {
            for (var index = panels.Count - 1; index > 0; index--)
            {
                var next = random.Next(index + 1);
                (panels[index], panels[next]) = (panels[next], panels[index]);
            }
        }

        private static int Facet(Vector3 local)
        {
            var bearing = Mathf.RoundToInt(Mathf.Atan2(local.x, local.z) * ExecutorArena.Sides / (2f * Mathf.PI));
            return (bearing + ExecutorArena.Sides) % ExecutorArena.Sides;
        }

        private static int Row(float height) => Mathf.Clamp(Mathf.RoundToInt((height - 2.56f) / 4.93f), 0, Rows - 1);

        public void Dispose()
        {
            Object.Destroy(_remaining);
            Object.Destroy(_beams);
            foreach (var panel in _sequence)
                if (panel.Surface == ExecutorSurface.Wall) Object.Destroy(panel.Mesh);
            foreach (var surface in _horizontal)
                foreach (var panel in surface) Object.Destroy(panel.Mesh);
        }
    }
}
