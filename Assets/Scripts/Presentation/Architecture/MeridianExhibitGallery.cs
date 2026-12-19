using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    [DisallowMultipleComponent]
    internal sealed class MeridianExhibitGallery : MonoBehaviour
    {
        internal readonly struct Pose
        {
            internal readonly Vector3 Position;
            internal readonly Vector3 Scale;
            internal readonly int Side;

            internal Pose(Vector3 position, int side, Vector3 scale)
            {
                Position = position;
                Side = side;
                Scale = scale;
            }
        }

        private readonly struct Layer
        {
            internal readonly Transform Transform;
            internal readonly Vector3 Origin;
            internal readonly MeridianExhibitLibrary.Motion Motion;

            internal Layer(Transform transform, MeridianExhibitLibrary.Part part)
            {
                Transform = transform;
                Origin = part.Origin;
                Motion = part.Move;
            }
        }

        private sealed class Work
        {
            internal readonly Layer[] Layers;
            internal readonly MeshRenderer[] Renderers;
            internal readonly float Phase;
            internal readonly Vector4 Portal;
            internal readonly float Half;
            internal readonly int Side;

            internal Work(int layers, int digits, Vector4 portal, float half, int side, float phase)
            {
                Layers = new Layer[layers];
                Renderers = new MeshRenderer[layers + digits];
                Phase = phase;
                Portal = portal;
                Half = half;
                Side = side;
            }
        }

        private static readonly int s_matrix = Shader.PropertyToID("_ExhibitRoomFromWorld");
        private static readonly int s_portal = Shader.PropertyToID("_ExhibitPortal");
        private static readonly int s_roomBox = Shader.PropertyToID("_ExhibitRoomBox");
        private static readonly int s_exposure = Shader.PropertyToID("_ExhibitExposure");
        private readonly List<Work> _works = new(2);
        private MaterialPropertyBlock _ink;
        private MaterialPropertyBlock _properties => _ink ??= new MaterialPropertyBlock();
        private Transform _room;
        private TemporalDirector _director;
        private Material _finish;
        private Matrix4x4 _inverse;
        private Vector4 _roomBox;
        private bool _limited;
        private float _lastClock = float.NaN;

        internal void Bind(Transform room, TemporalDirector director, Material finish, Vector4 boundsAndHour)
        {
            _room = room;
            _inverse = room.worldToLocalMatrix;
            _director = director;
            _finish = finish;
            _roomBox = boundsAndHour;
        }

        internal void Add(string label, MeridianExhibitLibrary.Part[] parts, Pose pose, Vector4 portal, float half,
            int storey, bool register, float phase)
        {
            var group = Child(transform, "Exhibit / " + label);
            group.SetLocalPositionAndRotation(pose.Position, Quaternion.Euler(0, 90f * pose.Side, 0));
            group.localScale = pose.Scale;
            var item = new Work(parts.Length, register ? 2 : 0, portal, half, pose.Side, phase);

            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var anchor = Child(group, part.Move.ToString());
                anchor.localPosition = part.Origin;
                item.Layers[i] = new Layer(anchor, part);
                item.Renderers[i] = Attach(anchor, part.Mesh);
            }
            if (register)
            {
                storey = Mathf.Clamp(storey, 0, 99);
                for (var i = 0; i < 2; i++)
                {
                    var digit = Child(group, i == 0 ? "Register left digit" : "Register right digit");
                    digit.localPosition = new Vector3(i == 0 ? -.57f : .57f, 0f, 0f);
                    item.Renderers[parts.Length + i] = Attach(digit, MeridianExhibitLibrary.Digit(i == 0 ? storey / 10 : storey % 10));
                }
            }
            _works.Add(item);
            _lastClock = float.NaN;
            ApplyPortal(item);
        }

        private static Transform Child(Transform host, string label)
        {
            var child = new GameObject(label) { layer = host.gameObject.layer }.transform;
            child.SetParent(host, false);
            return child;
        }

        private MeshRenderer Attach(Transform target, Mesh mesh)
        {
            target.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = target.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _finish;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return renderer;
        }

        private void ApplyPortal(Work exhibit)
        {
            _properties.SetMatrix(s_matrix, _inverse);
            _properties.SetVector(s_portal, exhibit.Portal);
            _properties.SetVector(s_roomBox, _roomBox);
            _properties.SetVector(s_exposure, new Vector4(exhibit.Half, exhibit.Side, _roomBox.w, 0f));
            foreach (var mesh in exhibit.Renderers)
            {
                mesh.SetPropertyBlock(_properties);
            }
        }

        private void LateUpdate()
        {
            if (_room == null)
            {
                return;
            }
            var inverse = _room.worldToLocalMatrix;
            if (inverse != _inverse)
            {
                _inverse = inverse;
                foreach (var item in _works)
                {
                    ApplyPortal(item);
                }
            }
            var reduced = _director == null || _director.ReducedMotion || _director.WorldTimeline == null;
            var clock = reduced ? 0f : (float)_director.WorldTimeline.Position;
            if (clock == _lastClock && reduced == _limited)
            {
                return;
            }
            _lastClock = clock;
            _limited = reduced;
            foreach (var item in _works)
            {
                foreach (var layer in item.Layers)
                {
                    if (layer.Motion == MeridianExhibitLibrary.Motion.Still)
                    {
                        continue;
                    }
                    var phase = clock * .43f + item.Phase;
                    var angle = reduced ? Vector3.zero : OrnamentAngles(layer.Motion, phase);
                    var sway = reduced || layer.Motion != MeridianExhibitLibrary.Motion.Leaf ?
                        Vector3.zero : new Vector3(.015f * Mathf.Sin(phase), .031f * Mathf.Sin(phase * .73f), .019f * Mathf.Cos(phase));
                    layer.Transform.SetLocalPositionAndRotation(layer.Origin + sway, Quaternion.Euler(angle));
                }
            }
        }

        // Bounds are included in the layout contract. No hidden time source survives a world rewind.
        private static Vector3 OrnamentAngles(MeridianExhibitLibrary.Motion role, float phase) => role switch
        {
            MeridianExhibitLibrary.Motion.Turn => new(3.2f * Mathf.Sin(phase * .81f), 8.2f * Mathf.Sin(phase), 5.3f * Mathf.Cos(phase)),
            MeridianExhibitLibrary.Motion.Witness => new(2.8f * Mathf.Sin(phase), 4.7f * Mathf.Cos(phase * 1.09f), 8.9f * Mathf.Sin(-phase * .86f)),
            MeridianExhibitLibrary.Motion.Index => new(0f, 7.4f * Mathf.Cos(phase), 1.9f * Mathf.Sin(phase * .82f)),
            _ => new(3.1f * Mathf.Sin(phase), 4.2f * Mathf.Cos(phase * .65f), 5.2f * Mathf.Sin(phase * .97f))
        };

        // CPU mirror of the shader's aperture test. Included so a seam or wraparound regression
        // can be tested without depending on output resolution or screenshot matching.
        internal static bool Visible(Vector3 eye, Vector3 surface, Vector4 bounds, Vector4 gate, float half)
        {
            var side = Mathf.Sign(gate.x);
            var delta = surface - eye;
            if (Mathf.Abs(eye.x) > bounds.x - .012f || eye.y < .014f || eye.y > bounds.y - .014f ||
                eye.z < .12f || eye.z > bounds.z - .12f || delta.x * side < .001f)
            {
                return false;
            }
            var t = (gate.x - eye.x) / delta.x;
            var hit = eye + delta * t;
            return t > 0f && t < 1f && hit.y >= gate.y + .018f && hit.y <= gate.z - .018f &&
                Mathf.Abs(hit.z - gate.w) <= half;
        }
    }
}
