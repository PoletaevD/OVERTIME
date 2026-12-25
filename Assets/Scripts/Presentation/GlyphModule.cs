using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal static class GlyphModule
    {
        internal const string ModifierName = "GLYPH Laser";
        internal const string ModifierDescription = "Projects the actual line of fire.";
        internal const float HeldRange = 98f;

        private static GameObject s_art;
        private static Material s_dark, s_copper, s_signal, s_stencil;
        private static readonly int s_base = Shader.PropertyToID("_BaseColor");
        private static readonly int s_metal = Shader.PropertyToID("_Metallic");
        private static readonly int s_smooth = Shader.PropertyToID("_Smoothness");
        private static readonly int s_glow = Shader.PropertyToID("_EmissionColor");
        // First-person receiver planes measured on the imported mesh, in the
        // same camera-side viewmodel basis as Directive. The sockets stand
        // just outside the supporting wall; their side clamps span the gap.
        // R02 is mirrored in its source hierarchy and articulates underneath
        // that parent. Keep the positive-scale GLYPH in the weapon rig and
        // sample the actual authored near flank of the moving front rail.
        private static readonly Vector3 s_r02RailSeat = new(.0528422f, .1760785f, -.0265389f);
        private static readonly Quaternion s_r02RailAxis = new(.6645787f, 0f, 0f, .74721843f);
        private static readonly Vector3 s_mkIIFirstPerson = new(-.051f, -.024f, .407f);

        // Verified ARC model frames: the exterior, viewer-facing left shell,
        // beyond the engine's original inlay centreline and forward of the optic.
        internal static (Vector3 Center, float Scale) Socket(WeaponId id, bool beat) => beat
            ? (new Vector3(-.096f, .005f, .54f), 1.00f)
            : id switch
            {
                WeaponId.Compliance => (new Vector3(-.090f, .007f, .265f), .94f),
                WeaponId.Termination => (new Vector3(-.106f, -.020f, .240f), 1.04f),
                WeaponId.Deadline => (new Vector3(-.082f, .006f, .221f), .91f),
                WeaponId.Directive => (new Vector3(-.075f, -.012f, .164f), .79f),
                WeaponId.Micromanagement => (new Vector3(-.075f, .004f, .219f), .89f),
                WeaponId.Restructuring => (new Vector3(-.096f, .012f, .283f), 1.00f),
                WeaponId.ChainOfCommand => (new Vector3(-.096f, -.010f, .272f), 1.00f),
                WeaponId.Severance => (new Vector3(-.100f, -.004f, .358f), 1.00f),
                WeaponId.Overtime => (new Vector3(-.099f, -.015f, .572f), 1.09f),
                _ => (new Vector3(-.090f, .007f, .265f), .94f)
            };

        internal static GameObject Install(Transform mount, WeaponId id, bool firstPerson, bool beat,
            float pickupScale, Vector3 pickupOffset, out Transform aperture, Transform authored = null)
        {
            var socket = new GameObject("GLYPH Aim Module Socket") { layer = mount.gameObject.layer };
            socket.transform.SetParent(authored != null ? authored : mount, false);
            if (authored != null)
            {
                // Normalize the imported Empty scale without changing the model or the prefab.
                var scale = authored.lossyScale;
                socket.transform.localScale = new Vector3(.86f / Mathf.Max(.001f, Mathf.Abs(scale.x)),
                    .86f / Mathf.Max(.001f, Mathf.Abs(scale.y)), .86f / Mathf.Max(.001f, Mathf.Abs(scale.z)));
                if (firstPerson && id == WeaponId.SeveranceMkII)
                    socket.transform.position = mount.TransformPoint(s_mkIIFirstPerson);
            }
            else
            {
                var (center, scale) = Socket(id, beat);
                socket.transform.localPosition = firstPerson ? center : center * pickupScale + pickupOffset;
                socket.transform.localScale = Vector3.one * (scale * (firstPerson ? 1f : pickupScale));
            }

            s_art ??= Resources.Load<GameObject>("ARC Modules/Meridian Glyph");
            aperture = socket.transform;
            if (s_art == null) return socket;

            var model = Object.Instantiate(s_art, socket.transform, false);
            Transform centre = null, up = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = socket.layer;
                if (t.name == "GLYPH_Origin") aperture = t;
                else if (t.name == "GLYPH_AxisCentre") centre = t;
                else if (t.name == "GLYPH_Up") up = t;
            }
            // Unity can bake the Blender Y-up conversion into an FBX child,
            // not the prefab root. Read the actual imported authored basis;
            // it is not safe to guess that its depth is just +Z versus -Z.
            if (centre != null && up != null && aperture != socket.transform)
            {
                var socketFrame = socket.transform;
                var origin = socketFrame.InverseTransformPoint(centre.position);
                var shot = socketFrame.InverseTransformPoint(aperture.position) - origin;
                var top = socketFrame.InverseTransformPoint(up.position) - origin;
                if (shot.sqrMagnitude > .00001f && top.sqrMagnitude > .00001f)
                {
                    var imported = Quaternion.LookRotation(shot.normalized, Vector3.ProjectOnPlane(top, shot).normalized);
                    model.transform.localRotation = Quaternion.Inverse(imported) * model.transform.localRotation;
                    model.transform.localPosition -= socketFrame.InverseTransformPoint(centre.position);
                }
            }
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var baked = renderer.sharedMaterials;
                for (var i = 0; i < baked.Length; i++)
                {
                    var name = baked[i] != null ? baked[i].name : string.Empty;
                    baked[i] = name.Contains("Emissive") ? s_signal ??= Finish("GLYPH / red", new Color(.83f,.021f,.046f), .44f, new Color(2.4f,.02f,.10f))
                        : name.Contains("Copper") ? s_copper ??= Finish("GLYPH / copper", new Color(.54f,.30f,.13f), .58f)
                        : name.Contains("Stencil") ? s_stencil ??= Finish("GLYPH / stencil", new Color(.70f,.74f,.79f), .12f)
                        : s_dark ??= Finish("GLYPH / graphite", new Color(.051f,.060f,.079f), .71f);
                }
                renderer.sharedMaterials = baked;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return socket;
        }

        internal static void FollowBeatRail(Transform aperture, Transform rail)
        {
            if (aperture == null || rail == null) return;
            var socket = Frame(aperture);
            if (socket == null) return;
            var direction = rail.TransformVector(s_r02RailAxis * Vector3.forward);
            var up = rail.TransformVector(s_r02RailAxis * Vector3.up);
            socket.SetPositionAndRotation(rail.TransformPoint(s_r02RailSeat), Quaternion.LookRotation(direction, up));
        }

        internal static Transform Frame(Transform aperture)
        {
            while (aperture != null && aperture.name != "GLYPH Aim Module Socket") aperture = aperture.parent;
            return aperture;
        }

        private static Material Finish(string name, Color pigment, float metal, Color emission = default)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            mat.SetColor(s_base, pigment);
            mat.SetFloat(s_metal, metal);
            mat.SetFloat(s_smooth, .44f);
            if (emission.maxColorComponent > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(s_glow, emission);
            }
            return mat;
        }
    }

    // Store both points in one simulation eye frame. Subtracting the
    // rendered camera and later adding the simulation eye shifts the beam
    // by their difference; the offset changes on a bob/roll/preview frame.
    internal readonly struct GlyphShotFrame
    {
        private readonly Vector3 _aperture, _direction;

        private GlyphShotFrame(Vector3 aperture, Vector3 direction)
        { _aperture = aperture; _direction = direction; }

        internal static bool Capture(in Ray eye, Vector3 up, Vector3 aperture, Vector3 direction, out GlyphShotFrame pose)
        {
            pose = default;
            if (direction.sqrMagnitude < .00001f) return false;
            var inverse = Quaternion.Inverse(Quaternion.LookRotation(eye.direction, up));
            var localDirection = inverse * direction.normalized;
            if (localDirection.z <= .0001f) return false;
            pose = new GlyphShotFrame(inverse * (aperture - eye.origin), localDirection);
            return true;
        }

        internal void Along(in Ray eye, Vector3 up, out Ray aim, out Vector3 start)
        {
            var frame = Quaternion.LookRotation(eye.direction, up);
            start = eye.origin + frame * _aperture;
            // Trace that exact line from eye depth. Close cover can stop the
            // shot before the display socket, and no contact is interpolated.
            var retreat = Mathf.Clamp(_aperture.z / _direction.z, 0f, 1.65f);
            aim = new Ray(eye.origin + frame * (_aperture - _direction * retreat), frame * _direction);
        }
    }

    internal sealed class GlyphTracer
    {
        private readonly GameObject _root;
        private readonly Material _material;
        private readonly LineRenderer _beam, _edge, _dot, _bloom;
        private readonly RaycastHit[] _hits = new RaycastHit[24];

        internal GlyphTracer(Transform player)
        {
            _root = new GameObject("GLYPH World Trace");
            _root.transform.SetParent(player, false);
            var shader = Resources.Load<Shader>("DeadAir/NeonPulse");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            _material = new Material(shader);
            _material.SetFloat("_Strength", 1.84f);
            _beam = Line("Translucent shaft", .021f, .030f);
            _edge = Line("Red filament", .007f, .011f);
            _bloom = Line("Soft contact halo", .032f, .032f);
            _dot = Line("Emissive contact", .023f, .023f);
            Hide();
        }

        internal void PresentWorld(in Ray beam, Vector3 right, float range)
        {
            var distance = Trace(beam, range, out var surface);
            Present(beam.origin, beam.GetPoint(distance), beam.direction, right, surface);
        }

        internal void Present(Vector3 start, Vector3 end, Vector3 direction, Vector3 right, bool surface)
        {
            // Close cover can stop the eye-depth shot path before the rendered emitter.
            // Mark that contact without drawing a backward beam through the weapon/user.
            var forward = Vector3.Dot(end - start, direction);
            var tint = new Color(1f, .028f, .061f, .32f);
            if (forward > .015f)
            {
                Paint(_beam, start, end, tint, new Color(1f, .018f, .034f, surface ? .21f : 0f));
                Paint(_edge, start, end, new Color(1f, .19f, .23f, .63f), new Color(1f, .041f, .081f, surface ? .47f : 0f));
            }
            else
            {
                _beam.enabled = _edge.enabled = false;
            }
            _dot.enabled = _bloom.enabled = surface;
            if (!surface) return;
            var point = end - direction * .017f;
            var width = Mathf.Clamp(.017f + Mathf.Sqrt(Mathf.Abs(forward)) * .017f, .023f, .13f);
            var haloWidth = width * 1.85f;
            _dot.startWidth = _dot.endWidth = width;
            _bloom.startWidth = _bloom.endWidth = haloWidth;
            var red = new Color(1f, .29f, .36f, .97f);
            var halo = new Color(1f, .037f, .108f, .25f);
            Paint(_bloom, point - right * (haloWidth * .12f), point + right * (haloWidth * .12f), halo, halo);
            Paint(_dot, point - right * (width * .11f), point + right * (width * .11f), red, red);
        }

        internal void Hide() => _beam.enabled = _edge.enabled = _dot.enabled = _bloom.enabled = false;

        internal void Dispose()
        {
            Hide();
            if (_material != null) Object.Destroy(_material);
            if (_root != null) Object.Destroy(_root);
        }

        private float Trace(Ray ray, float limit, out bool surface)
        {
            surface = false;
            var nearest = limit;
            var count = Physics.RaycastNonAlloc(ray, _hits, limit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == _hits.Length)
            {
                foreach (var hit in Physics.RaycastAll(ray, limit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    Accept(hit, ref nearest, ref surface);
            }
            else
            {
                for (var i = 0; i < count; i++) Accept(_hits[i], ref nearest, ref surface);
            }
            return nearest;
        }

        private void Accept(RaycastHit hit, ref float nearest, ref bool surface)
        {
            if (hit.collider == null || hit.distance > nearest || hit.collider.transform.IsChildOf(_root.transform.parent)) return;
            nearest = hit.distance;
            surface = true;
        }

        private LineRenderer Line(string label, float near, float far)
        {
            var part = new GameObject(label);
            part.transform.SetParent(_root.transform, false);
            var line = part.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.startWidth = near;
            line.endWidth = far;
            line.numCapVertices = 5;
            line.sharedMaterial = _material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private static void Paint(LineRenderer line, Vector3 a, Vector3 b, Color start, Color end)
        {
            line.startColor = start;
            line.endColor = end;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
            line.enabled = true;
        }
    }

    // The drop owns its trace; hiding/collecting/retiring the drop cannot leave
    // a duplicate line behind. No player camera or crosshair is needed.
    internal sealed class GlyphPickupTrace : MonoBehaviour
    {
        private Transform _aperture;
        private Transform _frame;
        private GlyphTracer _tracer;

        internal void Bind(Transform aperture, Transform frame, Transform owner)
        {
            _aperture = aperture;
            _frame = frame;
            _tracer = new GlyphTracer(owner);
        }

        private void LateUpdate()
        {
            if (_aperture == null || _frame == null || Mathf.Abs(_frame.lossyScale.x) < .02f)
            {
                _tracer?.Hide();
                return;
            }

            _tracer?.PresentWorld(new Ray(_aperture.position, _frame.forward), _frame.right, 20f);
        }

        private void OnDisable() => _tracer?.Hide();
        private void OnDestroy() => _tracer?.Dispose();
    }

}

