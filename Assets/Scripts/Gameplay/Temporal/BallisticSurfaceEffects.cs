using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One world-owned journal, not a population of particles or rigidbodies.
    internal sealed class BallisticSurfaceEffects : IDisposable
    {
        internal const int MarkLimit = 64;
        internal const int BurstLimit = 16;
        private const int Sides = 8;
        private const float Near = .29f;
        private static readonly int s_cast = Shader.PropertyToID("_Cast");
        private static readonly int s_tint = Shader.PropertyToID("_Tint");
        private static readonly int s_style = Shader.PropertyToID("_FlightStyle");
        private static readonly int s_accent = Shader.PropertyToID("_FlightAccent");
        private readonly Mark[] _marks = new Mark[MarkLimit];
        private readonly Contact[] _contacts = new Contact[BurstLimit];
        private readonly LineRenderer[] _wakes = new LineRenderer[BurstLimit];
        private readonly MaterialPropertyBlock _ink = new();
        private readonly Sheet _scars, _chips, _dust;
        private Mark[] _savedMarks;
        private Contact[] _savedContacts;
        private State[] _frames;
        private State _state;

        private struct State
        {
            internal float Clock;
            internal int NextMark, NextContact, Serial;
        }
        private struct Mark
        {
            internal Collider Receiver;
            internal Vector3 Center, Normal, Axis;
            internal float Radius, Born, Seed;
            internal Vector4 First, Second;
            internal ImpactSurface Surface;
            internal bool Slash;
        }
        private struct Contact
        {
            internal Vector3 Point, Normal, Incoming, MuzzleOffset, ArcRoundAxis, Center;
            internal TemporalProjectileEmitter.BodyLockCurve Magnetic;
            internal ProjectileFlightVisual.Form Form;
            internal WeaponPayload Payload;
            internal ImpactSurface Surface;
            internal float Born, Segment, Join, Seed, Weight;
            internal bool SurfaceContact, QuietSurface, ActorHit;
        }

        internal BallisticSurfaceEffects(Transform pool, Material tracer, int historySize)
        {
            RebuildHistory(historySize);
            var shader = Resources.Load<Shader>("Projectile Forms/Ballistic Residue");
            _scars = new Sheet(pool, shader, 0, "World decals / contact scars", MarkLimit * 9, MarkLimit * 24);
            _chips = new Sheet(pool, shader, 1, "World chips / cosmetic only", BurstLimit * 84, BurstLimit * 84);
            _dust = new Sheet(pool, shader, 2, "World dust and sparks", BurstLimit * 20, BurstLimit * 30);
            for (var i = 0; i < _wakes.Length; i++)
            {
                var node = new GameObject("Player Projectile / terminal wake");
                node.transform.SetParent(pool, false);
                node.layer = pool.gameObject.layer;
                var line = node.AddComponent<LineRenderer>();
                line.sharedMaterial = tracer;
                line.useWorldSpace = true;
                line.alignment = LineAlignment.View;
                line.textureMode = LineTextureMode.Stretch;
                line.positionCount = 5;
                line.endColor = new Color(1f, 1f, 1f, 0f);
                Configure(line);
                _wakes[i] = line;
            }
        }

        internal int ActiveMarks
        {
            get
            {
                var count = 0;
                foreach (ref readonly var mark in _marks.AsSpan())
                    if (OnDisplay(mark)) count++;
                return count;
            }
        }
        internal int RenderedChipVertices => _chips.Mesh.vertexCount;
        internal int RenderedWakeCount
        {
            get
            {
                var count = 0;
                foreach (var wake in _wakes) if (wake.enabled) count++;
                return count;
            }
        }

        internal void RebuildHistory(int capacity)
        {
            _savedMarks = new Mark[capacity * MarkLimit];
            _savedContacts = new Contact[capacity * BurstLimit];
            _frames = new State[capacity];
        }
        internal void Capture(int slot)
        {
            _frames[slot] = _state;
            Array.Copy(_marks, 0, _savedMarks, slot * MarkLimit, MarkLimit);
            Array.Copy(_contacts, 0, _savedContacts, slot * BurstLimit, BurstLimit);
        }
        internal void Restore(int slot)
        {
            _state = _frames[slot];
            Array.Copy(_savedMarks, slot * MarkLimit, _marks, 0, MarkLimit);
            Array.Copy(_savedContacts, slot * BurstLimit, _contacts, 0, BurstLimit);
        }
        internal void ReleaseHistory()
        {
            _savedMarks = null;
            _savedContacts = null;
            _frames = null;
        }
        internal void Reset(bool clearHistory)
        {
            Array.Clear(_marks, 0, MarkLimit);
            Array.Clear(_contacts, 0, BurstLimit);
            if (clearHistory && _frames != null)
            {
                Array.Clear(_savedMarks, 0, _savedMarks.Length);
                Array.Clear(_savedContacts, 0, _savedContacts.Length);
                Array.Clear(_frames, 0, _frames.Length);
            }
            _state = default;
            _scars.Clear();
            _chips.Clear();
            _dust.Clear();
            foreach (var wake in _wakes) wake.enabled = false;
        }
        internal void Advance(float dt) => _state.Clock += dt;

        internal void Record(Collider receiver, Vector3 contact, Vector3 normal, Vector3 incoming,
            ProjectileFlightVisual.Form form, WeaponPayload payload, ImpactSurface surface, bool surfaceContact,
            bool noDecal, float segment, Vector3 offset, float join, bool actorHit = false, Vector3 arcRoundAxis = default,
            TemporalProjectileEmitter.BodyLockCurve magnetic=default,Vector3 arrivalCenter=default)
        {
            if (receiver == null) return;
            var seed = Pick(18.34f, ++_state.Serial);
            normal = normal.sqrMagnitude > .5f ? normal.normalized : -incoming;
            var weight = Weight(form);
            if (surfaceContact && !noDecal)
                AddMark(receiver, contact, normal, incoming, form, surface, weight, seed);

            // One coherent cone for nearby pellet strikes, not a full effect per pellet.
            if (!magnetic.Valid && form is ProjectileFlightVisual.Form.Pellet or ProjectileFlightVisual.Form.MicroPulse)
            {
                foreach (ref readonly var hit in _contacts.AsSpan())
                    if (hit.Weight > 0f && hit.Form == form && _state.Clock - hit.Born < .023f &&
                        (hit.Point - contact).sqrMagnitude < .35f * .35f) return;
            }
            _contacts[_state.NextContact] = new Contact
            {
                Point = contact, Normal = normal, Incoming = incoming, Form = form, Payload = payload,
                Segment = segment, MuzzleOffset = offset, Join = join, Surface = surface, SurfaceContact = surfaceContact,
                ArcRoundAxis = arcRoundAxis, Magnetic=magnetic, Center=arrivalCenter,
                QuietSurface = noDecal, ActorHit = actorHit, Born = _state.Clock, Weight = weight, Seed = seed
            };
            _state.NextContact = (_state.NextContact + 1) % BurstLimit;
        }

        private void AddMark(Collider receiver, Vector3 point, Vector3 normal, Vector3 incoming,
            ProjectileFlightVisual.Form form, ImpactSurface surface, float weight, float seed)
        {
            if (receiver.attachedRigidbody != null || receiver.GetComponentInParent<EncounterGate>() != null ||
                receiver.GetComponentInParent<TemporalSlidingDoor>() != null || !OnFace(receiver, point, normal, out var center))
                return;
            var radius = (surface == ImpactSurface.Optical ? .119f : Mathf.Lerp(.094f, .222f, weight))
                * Mathf.Lerp(.87f, 1.16f, seed);
            var slash = form == ProjectileFlightVisual.Form.Disk || surface == ImpactSurface.Alloy;
            var x = slash ? Vector3.ProjectOnPlane(incoming, normal).normalized : default;
            if (x.sqrMagnitude < .5f) x = Quaternion.AngleAxis(seed * 360f, normal) * ArcProfile.SafeUp(normal, Vector3.right);
            var y = Vector3.Cross(normal, x);
            foreach (ref readonly var other in _marks.AsSpan())
                if (other.Receiver == receiver && OnDisplay(other) && Vector3.Dot(other.Normal, normal) > .95f &&
                    (other.Center - center).sqrMagnitude < radius * radius * .18f) return;

            var marked = new Mark
            {
                Receiver = receiver, Center = center, Normal = normal, Axis = x, Radius = radius,
                Born = _state.Clock, Surface = surface, Seed = seed, Slash = slash
            };
            // Only project 8 short rays to the *same* receiver, clip at face edges.
            for (var i = 0; i < Sides; i++)
            {
                var radial = Rim(i * Mathf.PI * .25f, x, y);
                var extent = radius;
                if (!OnFace(receiver, center + radial * extent, normal, out _))
                {
                    extent *= .48f;
                    if (!OnFace(receiver, center + radial * extent, normal, out _)) extent = 0f;
                }
                if (i < 4) marked.First[i] = extent;
                else marked.Second[i - 4] = extent;
            }
            if (marked.First == Vector4.zero && marked.Second == Vector4.zero) return;
            _marks[_state.NextMark] = marked;
            _state.NextMark = (_state.NextMark + 1) % MarkLimit;
        }

        private static bool OnFace(Collider surface, Vector3 point, Vector3 normal, out Vector3 center)
        {
            var ray = new Ray(point + normal * .049f, -normal);
            if (surface.Raycast(ray, out var hit, .095f) && Vector3.Dot(hit.normal, normal) > .89f)
            {
                center = hit.point;
                return true;
            }
            center = default;
            return false;
        }

        private bool OnDisplay(in Mark mark) => mark.Receiver != null && mark.Receiver.enabled &&
            mark.Receiver.gameObject.activeInHierarchy &&
            (mark.Surface != ImpactSurface.Optical || _state.Clock - mark.Born < 16f);

        internal void Present(Ray view, bool quiet, bool rewind, bool slowed, float preview)
        {
            var clock = _state.Clock - (rewind ? preview : 0f);
            _scars.Begin();
            _chips.Begin();
            _dust.Begin();
            foreach (ref readonly var mark in _marks.AsSpan())
            {
                if (!OnDisplay(mark) || clock < mark.Born || (mark.Center - view.origin).sqrMagnitude > 55f * 55f) continue;
                PresentMark(mark, clock);
            }
            for (var i = 0; i < _contacts.Length; i++)
            {
                ref readonly var hit = ref _contacts[i];
                var age = clock - hit.Born;
                var distance = (hit.Point - view.origin).sqrMagnitude;
                var visible = hit.Weight > 0f && age >= 0f && age < 1.08f && distance < 39f * 39f;
                _wakes[i].enabled = visible && !quiet && Wake(_wakes[i], hit, age, view, rewind, slowed);
                if (visible && hit.SurfaceContact) Particles(hit, age, distance, view, quiet);
                else if (visible && hit.ActorHit) ContactEmbers(hit, age, view, quiet);
            }
            _scars.Flush();
            _chips.Flush();
            _dust.Flush();
        }

        private void PresentMark(in Mark mark, float clock)
        {
            var a = mark.Surface == ImpactSurface.Optical ? 1f - Mathf.InverseLerp(14f, 16f, clock - mark.Born) : 1f;
            var style = new Color((float)mark.Surface, mark.Seed, mark.Slash ? 1f : 0f, a);
            var phase = new Vector2(Mathf.Clamp01((clock - mark.Born) / .34f), 0);
            var center = mark.Center + mark.Normal * .0035f;
            var y = Vector3.Cross(mark.Normal, mark.Axis);
            var origin = _scars.Vertex(center, new Vector2(.5f, .5f), style, phase);
            for (var i = 0; i < Sides; i++)
            {
                var extent = i < 4 ? mark.First[i] : mark.Second[i - 4];
                var circle = Rim(i * Mathf.PI * .25f, Vector3.right, Vector3.up);
                var radial = mark.Axis * circle.x + y * circle.y;
                _scars.Vertex(center + radial * extent, new Vector2(.5f, .5f) + new Vector2(circle.x, circle.y) * (.5f * extent / mark.Radius), style, phase);
                _scars.Tri(origin, origin + 1 + i, origin + 1 + (i + 1) % Sides);
            }
        }

        private bool Wake(LineRenderer line, in Contact hit, float age, Ray view, bool rewind, bool slowed)
        {
            var optics = ProjectileFlightVisual.PlayerTrace(hit.Form);
            var smart = hit.Magnetic.Valid && hit.Segment > hit.Magnetic.Start;
            var hold = smart ? .175f : Mathf.Lerp(.099f, .162f, hit.Weight);
            if (age >= hold || hit.Segment < .085f) return false;
            var arcRound = hit.ArcRoundAxis.sqrMagnitude > .5f;
            var span = Mathf.Min(hit.Segment, arcRound || smart ? 4.4f : optics.length * .96f);
            var end = smart ? hit.Center : hit.Point - hit.Incoming * .027f;
            var fade = Mathf.Pow(1f - age / hold, 1.15f) * .75f;
            var depth = Vector3.Dot(end - view.origin, view.direction);
            if (depth < Near) return false;
            var heading = Vector3.Dot(hit.Incoming, view.direction);
            if (heading > .001f) span = Mathf.Min(span, (depth - Near) / heading);
            if (span < .044f) return false;

            // Hold the historic arriving leg in space, never link different
            // banks or redraw a shot from the player's current muzzle.
            var samples = smart ? 13 : arcRound ? 9 : 5;
            if (line.positionCount != samples) line.positionCount = samples;
            var axis = smart ? hit.Magnetic.Axis : arcRound ? Vector3.ProjectOnPlane(hit.Incoming, hit.ArcRoundAxis).normalized : hit.Incoming;
            for (var i = 0; i < samples; i++)
            {
                var d = span * i / (samples - 1);
                var curve = hit.Join > 0 ? Mathf.Clamp01(1f - (hit.Segment - d) / hit.Join) : 0f;
                var pos = end - axis * d + hit.MuzzleOffset * (curve * curve * Mathf.SmoothStep(0f, 1f, d / .25f));
                if (arcRound) pos += hit.ArcRoundAxis * (TemporalProjectileEmitter.ArcRoundBow(hit.Segment - d) -
                    TemporalProjectileEmitter.ArcRoundBow(hit.Segment));
                if (smart) pos += hit.Magnetic.Offset(hit.Segment-d)-hit.Magnetic.Offset(hit.Segment);
                var z = Vector3.Dot(pos - view.origin, view.direction);
                if (z < Near) pos += view.direction * (Near - z);
                line.SetPosition(i, pos);
            }
            line.widthMultiplier = Mathf.Max(optics.width * .79f, Mathf.Min(.23f, depth * .0049f));
            var color = smart ? new Vector4(.84f,1f,.32f,1f) : ProjectileFlightVisual.PlayerInk(hit.Form);
            var accent = hit.Payload == WeaponPayload.None ? color : (Vector4)WeaponModCatalog.Color(hit.Payload);
            _ink.Clear();
            _ink.SetVector(s_tint, new Vector4(color.x, color.y, color.z, fade));
            _ink.SetVector(s_style, new Vector4(ProjectileFlightVisual.Lens(hit.Form, true), 1f, 0f, rewind ? -1f : slowed ? 1f : 0f));
            _ink.SetVector(s_accent, new Vector4(accent.x, accent.y, accent.z, (float)hit.Payload));
            line.SetPropertyBlock(_ink);
            line.startColor = new Color(1f, 1f, 1f, fade);
            return true;
        }

        private void ContactEmbers(in Contact hit, float time, Ray view, bool quiet)
        {
            if (time > .28f) return;
            var x = ArcProfile.SafeUp(hit.Normal, Vector3.up);
            var y = Vector3.Cross(hit.Normal, x);
            var native = (Color)ProjectileFlightVisual.PlayerInk(hit.Form);
            var count = quiet ? 2 : 5;
            for (var i = 0; i < count; i++)
            {
                var seed = Pick(hit.Seed, 33 + i * 7);
                var phase = time / (.14f + seed*.145f);
                if (phase >= 1f) continue;
                var cobalt = Color.Lerp(new Color(.96f,.90f,.78f), native, .31f + seed*.39f);
                cobalt.a = (1f - phase) * (quiet ? .37f : .91f);
                var direction = hit.Normal * .64f + Rim((i + seed*.82f) * 1.27f, x, y);
                var center = hit.Point + hit.Normal * .057f + direction * (time * (1.55f + hit.Weight * 2.45f)) +
                    Physics.gravity * (.39f * time * time);
                Puff(center, direction, view, (.027f + seed * .029f) * (1f-phase*.44f), cobalt, seed, true);
            }
        }

        private void Particles(in Contact hit, float time, float distance, Ray view, bool quiet)
        {
            var stone = hit.Surface == ImpactSurface.Ceramic && !hit.QuietSurface;
            var metal = hit.Surface == ImpactSurface.Alloy;
            var glass = hit.Surface == ImpactSurface.Optical;
            var tangent = ArcProfile.SafeUp(hit.Normal, Vector3.up);
            var cross = Vector3.Cross(hit.Normal, tangent);
            var point = hit.Point + hit.Normal * .034f;
            var close = distance < 18f * 18f;
            var kick = stone ? Mathf.RoundToInt(Mathf.Lerp(4, 7, hit.Weight)) : 0;
            if (quiet) kick = Mathf.Min(2, kick);
            if (!close) kick = Mathf.Min(3, kick);
            var primary = stone ? new Color(.56f, .49f, .38f, 1f) : metal ? new Color(.98f, .60f, .23f, 1f)
                : glass ? new Color(.36f, .76f, .82f, 1f) : new Color(.62f, .58f, .49f, 1f);
            for (var i = 0; i < kick; i++)
            {
                var seed = Pick(hit.Seed, i * 6 + 1);
                var u = time / (.53f + seed * .55f);
                if (u >= 1f) continue;
                var heading = Rim(Pick(hit.Seed, i * 6 + 2) * 6.283185f, tangent, cross);
                var speed = Mathf.Lerp(1.35f, 3.2f, hit.Weight) * (.72f + seed) * (quiet ? .70f : 1f);
                var v = speed * (hit.Normal * (.56f + seed * .69f) + heading * (.30f + seed * .60f));
                var delta = v * time + Physics.gravity * (.44f * time * time);
                // Cosmetic bounce off the plane they were born on; no physics bodies.
                var depth = Vector3.Dot(delta, hit.Normal);
                if (depth < 0f) delta -= hit.Normal * (1.14f * depth);
                var size = (.038f + .062f * seed) * Mathf.Lerp(.78f, 1.23f, hit.Weight) * (1f - .51f * u);
                var axis = Quaternion.AngleAxis(time * (330f + seed * 220f), heading) * tangent;
                var loft = Quaternion.AngleAxis(time * (270f - seed * 210f), axis) * hit.Normal;
                Chip(point + delta, axis, loft, size, primary, seed, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.58f,1f,u)));
            }

            var dustCount = quiet ? 2 : close ? (stone ? 5 : 4) : 2;
            if (hit.QuietSurface || hit.Surface == ImpactSurface.Grip) dustCount = Mathf.Min(dustCount, 2);
            for (var i = 0; i < dustCount; i++)
            {
                var seed = Pick(hit.Seed, 36 + i * 2);
                var spark = (metal && i > 0) || (glass && i > 0 && !hit.QuietSurface);
                var u = time / (spark ? .12f + seed * .2f : .31f + seed * .37f);
                if (u >= 1f) continue;
                var spread = Rim(Pick(hit.Seed, 42 + i * 2) * 6.283185f, tangent, cross);
                var v = hit.Normal * (.44f + seed) + spread * (.27f + seed * .96f);
                var pos = point + v * (spark ? time * 3.55f : time * (.45f + hit.Weight * .53f))
                    + (spark ? Physics.gravity * (.50f * time * time) : Vector3.up * .39f * time);
                var size = spark ? .025f + seed*.038f : (.05f + u * (.21f + .19f * seed)) * (.68f + hit.Weight*.43f);
                var ink = primary;
                ink.a = (spark ? Mathf.Pow(1f-u,.66f)*.94f : (1f-u)*Mathf.Lerp(.29f,.55f,hit.Weight)) * (quiet ? .66f : 1f);
                Puff(pos,v,view,size,ink,seed,spark);
            }
        }

        private void Chip(Vector3 point, Vector3 side, Vector3 loft, float size, Color ink, float seed, float fade)
        {
            var a = point + side * size;
            var b = point + loft * (size * .72f) - side * (.48f * size);
            var c = point - loft * (size * .54f) - side * (.65f * size);
            var d = point + Vector3.Cross(side, loft) * (size * .57f) - side * (.27f * size);
            Face(a,b,c,ink,seed,.89f,fade);
            Face(a,d,b,ink,seed,.68f,fade);
            Face(b,d,c,ink,seed,1.15f,fade);
            Face(c,d,a,ink,seed,.55f,fade);
        }

        private void Face(Vector3 a, Vector3 b, Vector3 c, Color color, float seed, float light, float fade)
        {
            var facing = Vector3.Cross(b-a,c-a).normalized;
            color *= (Mathf.Abs(facing.y) * .32f + .79f) * light;
            color.a = fade;
            var data = new Vector2(seed, light);
            var i = _chips.Vertex(a, Vector2.zero, color, data);
            _chips.Vertex(b, Vector2.right, color, data);
            _chips.Vertex(c, Vector2.up, color, data);
            _chips.Tri(i, i + 1, i + 2);
        }

        private void Puff(Vector3 at, Vector3 spray, Ray view, float size, Color color, float seed, bool spark)
        {
            var eye = at - view.origin;
            if (Vector3.Dot(eye, view.direction) < Near) return;
            var facing = eye.normalized;
            var y = ArcProfile.SafeUp(facing, spark ? spray : Vector3.up) * size * (spark ? 3f : 1f);
            var x = Vector3.Cross(y.normalized, facing) * size;
            var data = new Vector2(seed, spark ? 1f : 0f);
            var i = _dust.Vertex(at - x - y, Vector2.zero, color, data);
            _dust.Vertex(at - x + y, Vector2.up, color, data);
            _dust.Vertex(at + x + y, Vector2.one, color, data);
            _dust.Vertex(at + x - y, Vector2.right, color, data);
            _dust.Tri(i,i+1,i+2);
            _dust.Tri(i,i+2,i+3);
        }

        private static float Weight(ProjectileFlightVisual.Form form) => form switch
        {
            ProjectileFlightVisual.Form.MicroPulse => .29f,
            ProjectileFlightVisual.Form.Pellet => .35f,
            ProjectileFlightVisual.Form.Directive => .47f,
            ProjectileFlightVisual.Form.Compliance => .62f,
            ProjectileFlightVisual.Form.CommandPulse => .70f,
            ProjectileFlightVisual.Form.EchoPulse => .53f,
            ProjectileFlightVisual.Form.OvertimePulse => .69f,
            ProjectileFlightVisual.Form.Disk => .87f,
            ProjectileFlightVisual.Form.Slug => .90f,
            ProjectileFlightVisual.Form.Deadline => .96f,
            _ => 1f
        };
        private static float Pick(float seed, int n) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f + n * 79.827f) * 4571.982f, 1f);
        private static Vector3 Rim(float a, Vector3 x, Vector3 y) => Mathf.Cos(a) * x + Mathf.Sin(a) * y;
        private static void Configure(Renderer draw)
        {
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.lightProbeUsage = LightProbeUsage.Off;
            draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
            draw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            draw.enabled = false;
        }

        public void Dispose()
        {
            _scars.Dispose();
            _chips.Dispose();
            _dust.Dispose();
        }

        private sealed class Sheet : IDisposable
        {
            internal readonly Mesh Mesh;
            private readonly MeshRenderer _draw;
            private readonly Material _material;
            private readonly List<Vector3> _xyz;
            private readonly List<Vector2> _uv, _data;
            private readonly List<Color> _ink;
            private readonly List<int> _indices;

            internal Sheet(Transform root, Shader shader, int cast, string name, int vertices, int indices)
            {
                Mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                Mesh.MarkDynamic();
                var item = new GameObject(name);
                item.layer = root.gameObject.layer;
                item.transform.SetParent(root, false);
                item.AddComponent<MeshFilter>().sharedMesh = Mesh;
                _draw = item.AddComponent<MeshRenderer>();
                if (shader != null)
                {
                    _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 3001 + cast };
                    _material.SetFloat(s_cast, cast);
                    _draw.sharedMaterial = _material;
                }
                Configure(_draw);
                _xyz = new List<Vector3>(vertices);
                _uv = new List<Vector2>(vertices);
                _data = new List<Vector2>(vertices);
                _ink = new List<Color>(vertices);
                _indices = new List<int>(indices);
            }

            internal int Vertex(Vector3 point, Vector2 tex, Color ink, Vector2 data)
            {
                var index = _xyz.Count;
                _xyz.Add(_draw.transform.InverseTransformPoint(point));
                _uv.Add(tex);
                _ink.Add(ink);
                _data.Add(data);
                return index;
            }
            internal void Tri(int a, int b, int c)
            {
                _indices.Add(a);
                _indices.Add(b);
                _indices.Add(c);
            }
            internal void Begin()
            {
                _xyz.Clear();
                _uv.Clear();
                _ink.Clear();
                _data.Clear();
                _indices.Clear();
            }
            internal void Clear()
            {
                Mesh.Clear();
                _draw.enabled = false;
            }
            internal void Flush()
            {
                if (_xyz.Count == 0)
                {
                    if (Mesh.vertexCount > 0) Clear();
                    return;
                }
                Mesh.Clear();
                Mesh.SetVertices(_xyz);
                Mesh.SetColors(_ink);
                Mesh.SetUVs(0, _uv);
                Mesh.SetUVs(1, _data);
                Mesh.SetTriangles(_indices, 0);
                _draw.enabled = _material != null;
            }
            public void Dispose()
            {
                if (Mesh != null) UnityEngine.Object.Destroy(Mesh);
                if (_material != null) UnityEngine.Object.Destroy(_material);
            }
        }
    }
}
