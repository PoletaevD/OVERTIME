using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed class WeaponModVisuals
    {
        private static readonly int s_tint = Shader.PropertyToID("_Tint");
        private static readonly int s_lens = Shader.PropertyToID("_FlightStyle");
        private static readonly int s_accent = Shader.PropertyToID("_FlightAccent");
        private readonly Transform _parent;
        private readonly int _capacity;
        private readonly MaterialPropertyBlock _properties = new();
        private LineRenderer[] _marks;
        private bool _canDraw = true;

        internal WeaponModVisuals(Transform parent, int capacity)
        {
            _parent = parent;
            _capacity = capacity;
        }

        internal void Present(WeaponModEffects.Cue[] cues, int visible, Ray view, bool reduced)
        {
            if (visible == 0)
            {
                Clear();
                return;
            }

            if (!_canDraw || _marks == null && !Build())
            {
                return;
            }

            for (var index = 0; index < cues.Length; index++)
            {
                ref readonly var cue = ref cues[index];
                var first = _marks[index * 2];
                var second = _marks[index * 2 + 1];
                var point = cue.Remaining > 0f ? cue.Origin.Position : Vector3.zero;
                if (cue.Remaining <= 0f || Vector3.Dot(view.direction, point - view.origin) < 0.25f)
                {
                    if (first.enabled) first.enabled = false;
                    if (second.enabled) second.enabled = false;
                    continue;
                }

                var normal = cue.Origin.Direction;
                var horizontal = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.92f ? Vector3.forward : Vector3.up).normalized;
                var vertical = Vector3.Cross(normal, horizontal);
                var time = Mathf.Clamp01(1f - cue.Remaining / cue.Length);
                var opacity = Mathf.Lerp(reduced ? 0.48f : 0.79f, 0.07f, time * time);
                var tint = WeaponModCatalog.Color(cue.Payload);
                tint.a = opacity;
                Ink(first, tint, reduced ? .032f : .042f, cue.Payload, reduced);
                Ink(second, tint * new Color(.86f,.86f,.86f,.79f), reduced ? .025f : .030f, cue.Payload, reduced);
                second.enabled = false;

                switch (cue.Payload)
                {
                    case WeaponPayload.Arc:
                        if (cue.Stage != WeaponModStage.Discharged || (cue.EndPoint-point).sqrMagnitude<.015f)
                        { first.enabled=false; break; }
                        Link(first, point, cue.EndPoint, reduced, time);
                        first.widthMultiplier=reduced?.038f:.068f;
                        if (!reduced)
                        {
                            second.enabled = true;
                            Ring(second, cue.EndPoint, horizontal, vertical, 0.20f + time * 0.24f, 8, 0f, 1f);
                        }
                        break;
                    case WeaponPayload.Thermic:
                        var rise = vertical * (reduced ? 0f : time * 0.23f);
                        Ring(first, point + rise, horizontal, vertical, 0.19f + time * 0.18f, 3, 0.55f, 0.45f);
                        second.enabled = true;
                        Ring(second, point + rise * 0.75f, horizontal, vertical, 0.12f + time * 0.1f, 3, 0.03f, 0.43f);
                        break;
                    case WeaponPayload.Stasis:
                        var reach = (reduced ? 0.31f : Mathf.Lerp(0.43f, 0.28f, time));
                        Bracket(first, point, horizontal, vertical, reach);
                        second.enabled = true;
                        Bracket(second, point, -horizontal, -vertical, reach);
                        break;
                    case WeaponPayload.Phase:
                        var offset = (cue.EndPoint - point).normalized * (reduced ? 0.13f : 0.11f + time * 0.18f);
                        Transit(first, point-offset, horizontal, vertical, .19f);
                        second.enabled = true;
                        Transit(second, point+offset, horizontal, vertical, .25f);
                        break;
                    case WeaponPayload.Echo:
                        if (cue.Stage == WeaponModStage.Discharged)
                        {
                            var spread = Mathf.Lerp(.24f,cue.Radius,Mathf.SmoothStep(0f,1f,time));
                            first.widthMultiplier=reduced?.025f:.043f;
                            Ring(first, point, horizontal, vertical, spread, 12, 0f, 1f);
                            second.enabled = !reduced;
                            if (!reduced) Ring(second, point, horizontal, vertical, Mathf.Max(.19f,spread-.31f), 18, 0.05f, 1f);
                        }
                        else
                        {
                            var edge = reduced ? 0.32f : Mathf.Lerp(0.47f, 0.22f, time);
                            Ring(first, point, horizontal, vertical, edge, 16, 0f, 1f);
                            second.enabled = true;
                            Ring(second, point, horizontal, vertical, edge*.72f, 16, .08f, .82f);
                        }
                        break;
                    default:
                        first.enabled = false;
                        break;
                }
            }
        }

        private bool Build()
        {
            var material = Resources.Load<Material>("Projectile Forms/Flight Tracer");
            _canDraw = material != null;
            if (!_canDraw)
            {
                return false;
            }

            var root = new GameObject("ARC — effect marks").transform;
            root.SetParent(_parent, false);
            _marks = new LineRenderer[_capacity * 2];
            for (var index = 0; index < _marks.Length; index++)
            {
                var obj = new GameObject("Material trace");
                obj.transform.SetParent(root, false);
                var line = obj.AddComponent<LineRenderer>();
                line.enabled = false;
                line.sharedMaterial = material;
                line.useWorldSpace = true;
                line.alignment = LineAlignment.View;
                line.textureMode = LineTextureMode.Stretch;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.lightProbeUsage = LightProbeUsage.Off;
                line.reflectionProbeUsage = ReflectionProbeUsage.Off;
                line.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                line.numCornerVertices = 2;
                line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
                _marks[index] = line;
            }

            return true;
        }

        internal void Clear()
        {
            if (_marks == null)
            {
                return;
            }

            foreach (var mark in _marks) if (mark.enabled) mark.enabled = false;
        }

        private void Ink(LineRenderer renderer, Color tint, float width, WeaponPayload payload, bool reduced)
        {
            renderer.enabled = true;
            renderer.widthMultiplier = width;
            _properties.Clear();
            var lens = payload switch
            {
                WeaponPayload.Thermic => 3f,
                WeaponPayload.Arc => 4f,
                WeaponPayload.Phase => 5f,
                WeaponPayload.Echo => 6f,
                _ => 1f
            };
            _properties.SetVector(s_tint, tint);
            _properties.SetVector(s_lens, new Vector4(lens, 2f, reduced ? 1f : 0f, 0f));
            _properties.SetVector(s_accent, new Vector4(tint.r, tint.g, tint.b, (float)payload));
            renderer.SetPropertyBlock(_properties);
        }

        private static void Link(LineRenderer line, Vector3 from, Vector3 to, bool reduced, float age)
        {
            var delta = to - from;
            var perpendicular = Vector3.Cross(delta, Vector3.up).normalized;
            if (perpendicular.sqrMagnitude < 0.0001f) perpendicular = Vector3.right;
            line.positionCount = reduced ? 5 : 10;
            line.SetPosition(0, from);
            line.SetPosition(line.positionCount - 1, to);
            for (var index = 1; index < line.positionCount - 1; index++)
            {
                var progress = index / (line.positionCount - 1f);
                var serration=(index%2==0?1f:-1f)*Mathf.Sin(progress*Mathf.PI)*
                    (reduced?.062f:.21f)*(1f-age*.55f);
                if(!reduced)serration*=.83f+.17f*Mathf.Cos((index+1)*5.97f);
                line.SetPosition(index, Vector3.Lerp(from, to, progress) + perpendicular * serration);
            }
        }

        private static void Ring(LineRenderer line, Vector3 center, Vector3 x, Vector3 y, float radius, int segments, float start, float sweep)
        {
            line.positionCount = segments + 1;
            for (var index = 0; index <= segments; index++)
            {
                var angle = (start + index * sweep / segments) * (2f * Mathf.PI);
                line.SetPosition(index, center + radius * (Mathf.Cos(angle) * x + Mathf.Sin(angle) * y));
            }
        }

        private static void Bracket(LineRenderer line, Vector3 center, Vector3 x, Vector3 y, float radius)
        {
            line.positionCount = 4;
            line.SetPosition(0, center + radius * (0.66f * x - y));
            line.SetPosition(1, center + radius * (x - y));
            line.SetPosition(2, center + radius * (x + y));
            line.SetPosition(3, center + radius * (0.66f * x + y));
        }

        private static void Transit(LineRenderer line, Vector3 center, Vector3 x, Vector3 y, float radius)
        {
            line.positionCount = 5;
            line.SetPosition(0, center + radius * (-x*.66f - y));
            line.SetPosition(1, center + radius * (-x*.66f + y));
            line.SetPosition(2, center + radius * ( x*.66f + y));
            line.SetPosition(3, center + radius * ( x*.66f - y));
            line.SetPosition(4, center + radius * (-x*.66f - y));
        }
    }
}
