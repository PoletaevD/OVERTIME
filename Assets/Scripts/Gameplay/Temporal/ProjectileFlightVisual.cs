using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed class ProjectileFlightVisual
    {
        internal enum Form
        {
            Compliance, Pellet, Deadline, Directive, Sentinel, Drone, Blast, Slug, KnifeWave, ExecutorPulse, ExecutorLance,
            MicroPulse, ReformCharge, CommandPulse, Disk, OvertimePulse, EchoPulse, EchoAnchor, ChronoBolt, Overstamp, AuditPearl
        }

        private static readonly int s_tint = Shader.PropertyToID("_Tint");
        private static readonly int s_lens = Shader.PropertyToID("_FlightStyle");
        private static readonly int s_accent = Shader.PropertyToID("_FlightAccent");
        private static readonly int s_emissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int s_magneticGuide = Shader.PropertyToID("_MagneticGuide");
        private static readonly Vector4 s_playerColor = new(1f, 0.76f, 0.012f, 1f);
        private static readonly Vector4 s_enemyColor = new(1f, 0.024f, 0.035f, 1f);

        private readonly Transform _root;
        private readonly MeshFilter _filter;
        private readonly MeshRenderer _body;
        private readonly MeshRenderer _halo;
        private readonly LineRenderer _trace;
        private readonly Assets _assets;
        private readonly bool _player;
        private Form _form;
        private float _rear;
        private bool _courier, _paperCut;
        private float _rotationPerMetre;
        private float _traceWidth;
        private float _traceLength;
        private float _magneticGuide;
        private bool _wake;
        private float _baseScale;
        private Vector4 _traceTint;
        private Vector4 _accentTint;
        private int _lens;
        private int _paintMode = int.MinValue;
        private bool _quiet;
        private int _samples;

        internal ProjectileFlightVisual(Transform root, Assets assets, bool player)
        {
            _root = root;
            _assets = assets;
            _player = player;
            _filter = GetOrAdd<MeshFilter>(root);
            _body = GetOrAdd<MeshRenderer>(root);
            _body.sharedMaterial = assets.Metal;
            _body.shadowCastingMode = ShadowCastingMode.Off;
            _body.receiveShadows = true;
            _body.lightProbeUsage = LightProbeUsage.BlendProbes;
            _body.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            _body.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

            var halo = new GameObject("Flight Halo");
            halo.layer = root.gameObject.layer;
            halo.transform.SetParent(root, false);
            halo.AddComponent<MeshFilter>().sharedMesh = assets.HaloQuad;
            _halo = halo.AddComponent<MeshRenderer>();
            _halo.sharedMaterial = assets.Halo;
            // The shader turns the quad toward the camera and grows distant, undersized sprites.
            _halo.localBounds = new Bounds(Vector3.zero, Vector3.one * 4f);
            ConfigureUnlitRenderer(_halo);

            // Older scenes already have a renderer on each pool slot.
            _trace = GetOrAdd<LineRenderer>(root);
            _trace.sharedMaterial = assets.Tracer;
            _trace.useWorldSpace = true;
            _trace.alignment = LineAlignment.View;
            _trace.textureMode = LineTextureMode.Stretch;
            _trace.textureScale = Vector2.one;
            _trace.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
            _trace.numCapVertices = 0;
            _trace.numCornerVertices = 0;
            _trace.positionCount = 2;
            ConfigureUnlitRenderer(_trace);
            _trace.enabled = false;
        }

        internal void SetStyle(Form form, float radius, float referenceRadius, bool hot, WeaponPayload payload = WeaponPayload.None, float magneticBend = 0f, bool paperCut = false, byte auditInk = 0)
        {
            _form = form;
            _magneticGuide = Mathf.Clamp01(magneticBend);
            _courier = _player && _assets.CanSculpt(form);
            _paperCut = _player && form == Form.KnifeWave && paperCut && _assets.PaperCutMaterial != null;
            _filter.sharedMesh = _paperCut ? _assets.PaperCutMesh : _assets.MeshFor(form, _courier);
            _body.sharedMaterial = _paperCut ? _assets.PaperCutMaterial : _courier ? _assets.Courier : _assets.Metal;
            if (_paperCut) _body.SetPropertyBlock(null);
            _rotationPerMetre = form switch
            {
                Form.Disk => 78f,
                Form.ReformCharge => 46f,
                Form.CommandPulse => 21f,
                Form.MicroPulse => 51f,
                Form.Deadline => 18f,
                Form.OvertimePulse => 27f,
                Form.EchoPulse => -27f,
                Form.ChronoBolt => 17f,
                _ => 0f
            };
            var scale = Mathf.Clamp(1f + (radius / referenceRadius - 1f) * 0.55f, 0.65f, 1.45f);
            _baseScale = scale;
            _root.localScale = Vector3.one * scale;
            _rear = -_filter.sharedMesh.bounds.min.z * Mathf.Abs(_root.lossyScale.z);
            var (width, length, haloDiameter) = _courier ? PlayerTrace(form) : form switch
            {
                Form.Pellet => (0.042f, 0.22f, 0.085f),
                Form.Directive => (0.070f, 0.48f, 0.158f),
                Form.Deadline => (0.086f, 1.24f, 0.177f),
                Form.Slug => (0.088f, 0.62f, 0.182f),
                Form.Drone => (0.094f, 0.51f, 0.196f),
                Form.Sentinel => (0.106f, 0.70f, 0.226f),
                Form.Blast => (0.108f, 0.76f, 0.215f),
                Form.ExecutorPulse => (0.145f, 1.00f, 0.34f),
                Form.ExecutorLance => (0.090f, 1.28f, 0.25f),
                _ => (0.072f, 0.65f, 0.164f)
            };
            // Hostile optics must read against both paperwork-white walls and dark stairwells.
            // Only the presentation changes: no scaling of the collision shape or the trajectory.
            if (!_player)
            {
                (width, length, haloDiameter) = form switch
                {
                    Form.Pellet => (.112f, 1.24f, .29f),
                    Form.Drone => (.157f, 1.65f, .44f),
                    Form.ExecutorPulse => (.202f, 2.12f, .57f),
                    Form.ExecutorLance => (.156f, 2.71f, .48f),
                    Form.AuditPearl => (.086f, .34f, .49f),
                    Form.Overstamp => (.228f, 1.16f, .41f),
                    _ => (.169f, 1.92f, .46f)
                };
            }
            _traceWidth = width * scale;
            _traceLength = length;
            _halo.transform.localScale = Vector3.one * haloDiameter;

            var color = _player ? PlayerInk(form) : form == Form.ExecutorLance
                ? new Vector4(1f, .44f, .22f, 1f) : form == Form.Overstamp ? new Vector4(1.7f, .19f, .14f, 1f) : s_enemyColor;
            if (form == Form.AuditPearl)
                color = auditInk == 1 ? new Vector4(.012f,.63f,1.4f,1) : auditInk == 2 ? new Vector4(1.45f,.34f,.018f,1) : new Vector4(.91f,.025f,1.25f,1);
            // Colour carries allegiance/family; a small independent edge shows the status.
            // In particular, a status never makes a hostile shot look friendly.
            var accent = payload == WeaponPayload.None ? color : (Vector4)WeaponModCatalog.Color(payload);
            _accentTint = accent;
            _accentTint.w = _player && form == Form.Blast && payload == WeaponPayload.None ? 7f : (float)payload;
            _traceTint = color;
            _traceTint.w = hot ? 1.07f : form is Form.Pellet or Form.MicroPulse ? .73f : .89f;
            if (!_player) _traceTint.w = form == Form.Pellet ? .83f : 1.12f;
            else _traceTint.w = hot ? 1.12f : form is Form.Pellet or Form.MicroPulse ? .89f : 1.04f;
            _lens = Lens(form, _player);

            if (!_courier && !_paperCut)
            {
                var properties = _assets.Properties;
                properties.Clear();
                properties.SetVector(s_emissionColor, color * (form is Form.ExecutorLance or Form.Overstamp ? 3.45f : hot ? 2.54f : 1.86f));
                _body.SetPropertyBlock(properties);
            }
            _paintMode = int.MinValue;
            Paint(0, _quiet);

            _body.enabled = form != Form.AuditPearl;
            _halo.enabled = form is not (Form.KnifeWave or Form.EchoAnchor);
            _trace.enabled = false;
        }

        // World-space lengths remain limited to the actually travelled leg.
        // Clipped micro bolts and pellet dots never look like the precision lance.
        internal static (float width, float length, float halo) PlayerTrace(Form form) => form switch
        {
            Form.Directive => (.154f, 3.55f, .26f),
            Form.Compliance => (.174f, 4.1f, .29f),
            Form.Pellet => (.086f, 1.53f, .163f),
            Form.Slug => (.225f, 3.36f, .33f),
            Form.Deadline => (.225f, 7.65f, .41f),
            Form.Blast => (.203f, 3.25f, .42f),
            Form.MicroPulse => (.098f, 1.72f, .190f),
            Form.ReformCharge => (.255f, 2.87f, .66f),
            Form.CommandPulse => (.209f, 4.38f, .47f),
            Form.Disk => (.359f, 4.28f, .81f),
            Form.OvertimePulse => (.213f, 4.63f, .419f),
            Form.EchoPulse => (.161f, 2.90f, .312f),
            Form.ChronoBolt => (.314f, 4.26f, .58f),
            _ => (.012f, 0f, .08f)
        };

        internal static Vector4 PlayerInk(Form form) => form switch
        {
            Form.Directive => (Vector4)MuzzleFlashVfx.Profile(WeaponId.Directive).Tint,
            Form.Compliance => (Vector4)MuzzleFlashVfx.Profile(WeaponId.Compliance).Tint,
            Form.Deadline => (Vector4)MuzzleFlashVfx.Profile(WeaponId.Deadline).Tint,
            Form.Pellet or Form.Slug => (Vector4)MuzzleFlashVfx.Profile(WeaponId.Termination).Tint,
            Form.MicroPulse => (Vector4)ArcProfile.Read(WeaponId.Micromanagement).Color,
            Form.ReformCharge => (Vector4)ArcProfile.Read(WeaponId.Restructuring).Color,
            Form.CommandPulse => (Vector4)ArcProfile.Read(WeaponId.ChainOfCommand).Color,
            Form.Disk => (Vector4)ArcProfile.Read(WeaponId.Severance).Color,
            Form.ChronoBolt => new Vector4(1f, .47f, .118f, 1f),
            Form.OvertimePulse => (Vector4)ArcProfile.Read(WeaponId.Overtime).Color,
            Form.EchoPulse or Form.EchoAnchor => new Vector4(1f,.62f,.43f,1f),
            _ => s_playerColor
        };

        // Shader IDs are stable for existing marks. No friendly signal can recolour hostiles.
        internal static int Lens(Form form, bool player) => form == Form.AuditPearl ? 16 : !player ? 7 : form switch
        {
            Form.MicroPulse => 2,
            Form.ReformCharge or Form.Blast => 3,
            Form.CommandPulse => 4,
            Form.Disk => 5,
            Form.OvertimePulse or Form.EchoAnchor => 6,
            Form.Sentinel or Form.Drone or Form.ExecutorPulse or Form.ExecutorLance => 7,
            Form.Directive => 8,
            Form.Pellet => 9,
            Form.Deadline or Form.ChronoBolt => 10,
            Form.Slug => 11,
            Form.EchoPulse => 12,
            _ => 1
        };

        internal Vector3 SetPose(Vector3 position, Vector3 direction, float segment, Vector3 muzzleOffset, float joinDistance, Vector3 surfaceUp = default)
        {
            var blend = MuzzleWeight(segment, joinDistance);
            var heading = blend > 0f ? (direction - muzzleOffset * (2f * blend / joinDistance)).normalized : direction;
            if (heading == Vector3.zero)
            {
                heading = direction;
            }

            var attitude = surfaceUp.sqrMagnitude > .1f
                ? Quaternion.LookRotation(heading, ArcProfile.SafeUp(heading, surfaceUp)) : Quaternion.LookRotation(heading);
            _root.SetPositionAndRotation(position + muzzleOffset * (blend * blend), attitude);
            return heading;
        }

        private static float MuzzleWeight(float distance, float joinDistance) => joinDistance > 0f ? Mathf.Clamp01(1f - distance / joinDistance) : 0f;

        internal void Present(Vector3 position, Vector3 direction, float segment, float speed, Ray view, bool showTraces, bool rewind, bool slowMotion,
            Vector3 muzzleOffset, float joinDistance, Vector3 surfaceUp = default, float remaining = 0f,
            Vector3 arcRoundAxis = default, TemporalProjectileEmitter.BodyLockCurve magnetic=default)
        {
            var bowed = arcRoundAxis.sqrMagnitude > .5f;
            // A shotgun volley is read as separate dots with short tails, not long overlapping ribbons.
            var smartTrail = magnetic.Valid ? (_form == Form.Pellet ? _traceLength : Mathf.Clamp(magnetic.Span*.65f,4.4f,9f)) : 0f;
            var smart = magnetic.Valid && segment > magnetic.Start && segment < magnetic.Start + magnetic.Span + smartTrail;
            var tangent = bowed || smart
                ? (direction + arcRoundAxis * TemporalProjectileEmitter.ArcRoundBowSlope(segment) + magnetic.Slope(segment)).normalized
                : direction;
            var visualDirection = SetPose(position, tangent, segment, muzzleOffset, joinDistance, surfaceUp);
            // Spin is a function of recorded travel, not Time.time or transform
            // accumulation. Replaying a pose (even on a reused slot) is exact.
            if (_courier && showTraces && _rotationPerMetre != 0f)
            {
                var axis = _form == Form.Disk ? Vector3.up : Vector3.forward;
                var travel = _form == Form.ReformCharge ? segment + 2f * (1f - remaining) : segment;
                // Do not present the wafer edge-on down the barrel. A fixed rake keeps the
                // moving teeth readable even when its path is exactly the centre of the view.
                if (_form == Form.Disk) _root.rotation *= Quaternion.AngleAxis(24f, Vector3.right);
                _root.rotation *= Quaternion.AngleAxis(travel * _rotationPerMetre, axis);
            }
            if (_form is Form.ReformCharge or Form.EchoAnchor)
            {
                // Both indicators contract using recorded simulation time. No unscaled flicker.
                var size = _form == Form.ReformCharge ? Mathf.Lerp(1.20f, .86f, remaining)
                    : Mathf.Lerp(.56f, 1.13f, remaining);
                _root.localScale = Vector3.one * (_baseScale * (showTraces ? size : 1f));
            }
            if (_paperCut)
            {
                // Expand into the broad silhouette after the near-eye start.
                // Its solid red centre stays on the existing damage sweep;
                // thin dark-red wings are the visual swing, not extra hit boxes.
                var bloomIn = Mathf.SmoothStep(.56f, 1f, Mathf.InverseLerp(.30f, .88f, segment));
                _root.localScale = Vector3.one * (_baseScale * bloomIn);
            }

            var visiblePosition = _root.position;
            var depth = _player ? Vector3.Dot(visiblePosition - view.origin, view.direction) : float.PositiveInfinity;
            var visible = depth > (_courier ? .27f + _rear : .24f);
            _body.enabled = visible && _form != Form.AuditPearl;
            _halo.enabled = visible && _form is not (Form.KnifeWave or Form.EchoAnchor);
            var wake = rewind || slowMotion;
            var mode = rewind ? -1 : wake ? 1 : 0;
            Paint(showTraces ? mode : 0, !showTraces);
            if (!showTraces || !visible || _form is Form.KnifeWave or Form.EchoAnchor)
            {
                _trace.enabled = false;
                return;
            }

            var available = segment;
            if (_player)
            {
                var heading = Vector3.Dot(visualDirection, view.direction);
                if (heading > 0.001f)
                {
                    // Keep the ribbon out of the near-camera weapon view.
                    available = Mathf.Min(available, Mathf.Max(0f, depth - 0.36f) / heading);
                }
            }

            var length = Mathf.Min(_traceLength, speed * (_form == Form.ReformCharge ? .14f : _courier ? .105f : .043f));
            if (wake)
            {
                length = Mathf.Min(_courier ? _traceLength * 1.21f : 1.28f, speed * .115f);
                if (_form is Form.Pellet or Form.MicroPulse)
                {
                    length *= _player ? .81f : .43f;
                }
            }

            // Enemy projectiles often travel straight at the camera. Leave a long side-on streak,
            // but respect travelled distance and the last surface even after a history restore.
            if (!_player)
                length = Mathf.Min(_traceLength * (wake ? 1.29f : 1f), speed * (wake ? .166f : .105f));

            // Keep the curved physical approach visible as one trace. It stays bounded
            // and cannot cross a bank or appear in front of this round.
            if (smart) length = Mathf.Max(length, Mathf.Min(smartTrail, speed * .30f));
            else if (bowed) length = Mathf.Max(length, Mathf.Min(4.4f, speed * .15f));
            // Segment distance resets at launch and ricochet, including when restored from history.
            var trailLength = Mathf.Min(available - _rear, length);
            _trace.enabled = trailLength > 0.012f;
            if (!_trace.enabled)
            {
                return;
            }

            if (_player)
            {
                var nominal = _traceWidth * (wake ? 1.20f : 1f);
                _trace.widthMultiplier = Mathf.Max(nominal, Mathf.Min(nominal * 1.7f, depth * .0061f));
            }

            // Sample the recorded muzzle join only while the curvature is actually on screen. No historical
            // line of particles survives ricochet, interrupted fire, or rewind; straight paths stay two points.
            var samples = smart ? 13 : bowed ? 9 : _form == Form.ReformCharge || joinDistance > 0f && segment - trailLength - _rear < joinDistance ? 5 : 2;
            if (samples != _samples)
            {
                _samples = samples;
                _trace.positionCount = samples;
            }
            if (!smart) _trace.SetPosition(0, visiblePosition - visualDirection * _rear);
            for (var i = smart ? 0 : 1; i < samples; i++)
            {
                var along = _rear + trailLength * i / (samples - 1);
                var bend = MuzzleWeight(segment - along, joinDistance);
                var arcTime = _form == Form.ReformCharge ? along / Mathf.Max(speed, .1f) : 0f;
                var arc = Physics.gravity * (.5f * ArcProfile.FuseGravityScale * arcTime * arcTime);
                if (bowed) arc += arcRoundAxis * (TemporalProjectileEmitter.ArcRoundBow(segment - along) -
                    TemporalProjectileEmitter.ArcRoundBow(segment));
                var sample = position - direction * along + muzzleOffset * (bend * bend) + arc;
                if (smart) sample += magnetic.Offset(segment-along)-magnetic.Offset(segment);
                if ((bowed || smart) && _player)
                {
                    var sampleDepth = Vector3.Dot(sample - view.origin, view.direction);
                    if (sampleDepth < .36f) sample += view.direction * (.36f - sampleDepth);
                }
                _trace.SetPosition(i, sample);
            }
        }

        private void Paint(int mode, bool quiet)
        {
            if (_paintMode == mode && _quiet == quiet)
            {
                return;
            }

            _paintMode = mode;
            _quiet = quiet;
            var wake = mode != 0;
            if (_wake != wake)
            {
                _wake = wake;
                _trace.sharedMaterial = wake ? _assets.Wake : _assets.Tracer;
            }
            _trace.widthMultiplier = _traceWidth * (wake ? 1.24f : 1f);
            _trace.startColor = Color.white;
            _trace.endColor = new Color(1f, 1f, 1f, 0f);

            var block = _assets.Properties;
            block.Clear();
            block.SetVector(s_tint, _traceTint);
            block.SetVector(s_accent, _accentTint);
            // Independent trail seam: never replaces another payload's ink
            // and stays zero on unassisted / copied / pooled projectiles.
            block.SetFloat(s_magneticGuide, _magneticGuide);
            block.SetVector(s_lens, new Vector4(_lens, _player ? 1f : 0f, quiet ? 1f : 0f, mode));
            if (_courier) _body.SetPropertyBlock(block);
            if (_player && _form == Form.ChronoBolt)
                block.SetVector(s_lens, new Vector4(15f, 1f, quiet ? 1f : 0f, mode));
            _halo.SetPropertyBlock(block);
            _trace.SetPropertyBlock(block);
        }

        private static void ConfigureUnlitRenderer(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        private static T GetOrAdd<T>(Transform slot) where T : Component
        {
            return slot.TryGetComponent<T>(out var component) ? component : slot.gameObject.AddComponent<T>();
        }

        internal sealed class Assets : IDisposable
        {
            private readonly ArcProjectileGeometry _arc = new();
            private const string Folder = "Projectile Forms/";

            internal readonly Material Metal = Resources.Load<Material>(Folder + "Ballistic Metals");
            internal readonly Material Tracer = Resources.Load<Material>(Folder + "Flight Tracer");
            internal readonly Material Wake = Resources.Load<Material>(Folder + "Powder Wake");
            internal readonly Material Halo = Resources.Load<Material>(Folder + "Flight Halo");
            internal readonly Mesh HaloQuad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            internal readonly MaterialPropertyBlock Properties = new();
            internal readonly Mesh[] Forms =
            {
                Load("Compliance"), Load("Termination"), Load("Deadline"), Load("Directive"), Load("Sentinel"),
                Load("Drone"), Load("Blast"), Load("Slug"), Load("Knife Wave"), Load("Blast"), Load("Deadline")
            };

            private Material _paperCutMaterial;
            private Mesh _paperCutMesh;
            private bool _paperCutShaderChecked;

            internal Material PaperCutMaterial
            {
                get
                {
                    if (_paperCutShaderChecked) return _paperCutMaterial;
                    _paperCutShaderChecked = true;
                    var shader = Resources.Load<Shader>("DeadAir/NeonPulse");
                    if (shader == null || !shader.isSupported) return null;
                    _paperCutMaterial = new Material(shader)
                    {
                        name = "MERIDIAN / PAPER CUT / saturated red",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    _paperCutMaterial.SetFloat("_Strength", 2.45f);
                    return _paperCutMaterial;
                }
            }

            internal Mesh PaperCutMesh => _paperCutMesh != null ? _paperCutMesh : _paperCutMesh = MakePaperCutArc();

            private static Mesh MakePaperCutArc()
            {
                const int rows = 29;
                const int bands = 5;
                var vertices = new Vector3[rows * bands];
                var colors = new Color[vertices.Length];
                var triangles = new int[(rows - 1) * (bands - 1) * 6];
                var index = 0;
                for (var row = 0; row < rows; ++row)
                {
                    var u = row / (float)(rows - 1);
                    var t = (u * 2f - 1f) * 1.21f;
                    var x = Mathf.Sin(t) * .79f;
                    var curve = Mathf.Cos(t);
                    var y = (curve - .71f) * .33f;
                    var z = (curve - 1f) * .39f;
                    var taper = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(u * Mathf.PI)), .62f);
                    var centre = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.19f, .38f, Mathf.Abs(x)));
                    for (var lane = 0; lane < bands; ++lane)
                    {
                        var v = lane * .5f - 1f;
                        var edge = 1f - Mathf.Abs(v);
                        var width = (.031f + .091f * centre) * taper;
                        var colour = new Color(Mathf.Lerp(.54f, 1f, centre),
                            Mathf.Lerp(.005f, .052f, centre * edge),
                            Mathf.Lerp(.016f, .043f, centre * edge),
                            edge * taper * Mathf.Lerp(.23f, .98f, centre));
                        var i = row * bands + lane;
                        vertices[i] = new Vector3(x, y + v * width, z - Mathf.Abs(v) * .051f);
                        colors[i] = colour;
                        if (row == rows - 1 || lane == bands - 1) continue;
                        triangles[index++] = i; triangles[index++] = i + bands; triangles[index++] = i + 1;
                        triangles[index++] = i + 1; triangles[index++] = i + bands; triangles[index++] = i + bands + 1;
                    }
                }
                var mesh = new Mesh
                {
                    name = "PAPER CUT / 1.48m red sweep, 0.46m collision unchanged",
                    hideFlags = HideFlags.HideAndDontSave,
                    vertices = vertices, colors = colors, triangles = triangles
                };
                mesh.UploadMeshData(true);
                return mesh;
            }

            private Material _courier;
            internal Material Courier => _courier != null ? _courier : _courier = new Material(Resources.Load<Shader>(Folder + "Meridian Courier"))
            {
                name = "MERIDIAN / Ceramic courier",
                hideFlags = HideFlags.HideAndDontSave
            };

            internal bool CanSculpt(Form form) => form is not (Form.KnifeWave or Form.Sentinel or Form.Drone or Form.ExecutorPulse or Form.ExecutorLance or Form.Overstamp or Form.AuditPearl);

            internal Mesh MeshFor(Form form, bool courier) => form == Form.AuditPearl ? Forms[(int)Form.Blast] : courier || (int)form >= Forms.Length ? _arc.Read(form) : Forms[(int)form];

            internal void WarmCouriers()
            {
                _ = Courier;
                foreach (Form form in Enum.GetValues(typeof(Form)))
                    if (CanSculpt(form)) _arc.Read(form);
            }

            public void Dispose()
            {
                _arc.Dispose();
                if (_courier != null) UnityEngine.Object.Destroy(_courier);
                if (_paperCutMaterial != null) UnityEngine.Object.Destroy(_paperCutMaterial);
                if (_paperCutMesh != null) UnityEngine.Object.Destroy(_paperCutMesh);
            }

            private static Mesh Load(string name)
            {
                return Resources.Load<GameObject>(Folder + name).GetComponentInChildren<MeshFilter>().sharedMesh;
            }
        }
    }
}
