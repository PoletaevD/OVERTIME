using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One authored FBX, fixed runtime instances, an original four-state CRT atlas.
    // Callback takes actual shell axes and doesn't feed poses back into targeting.
    internal sealed class DeadAirCrowdLook
    {
        private static readonly int s_map = Shader.PropertyToID("_BaseMap");
        private static readonly int s_tint = Shader.PropertyToID("_BaseColor");
        private readonly Transform _pool;
        private readonly Rig[] _rigs = new Rig[DeadAirCrowdRules.Count];
        private readonly Material _glass;
        private readonly MaterialPropertyBlock _ink = new();
        private readonly Texture2D[] _signal = new Texture2D[11];
        private readonly AudioSource[] _speakers = new AudioSource[DeadAirCrowdRules.MaxLive];
        private readonly AudioClip _warn, _off;
        private int _currentVoice;
        internal bool Authentic { get; }

        internal DeadAirCrowdLook(Transform root)
        {
            _pool = new GameObject("DEAD AIR / floor audience").transform;
            _pool.SetParent(root, false);
            var art = Resources.Load<GameObject>("DeadAir/MonitorDancer");
            if (art == null) return;
            _glass = new Material(Shader.Find("Universal Render Pipeline/Unlit")) {
                hideFlags = HideFlags.DontSave, name = "Audience internal CRT phosphor"
            };
            for (var i = 0; i < _signal.Length; i++) _signal[i] = Signal(i);
            for (var i = 0; i < _rigs.Length; i++)
            {
                var stage = new GameObject("Dancing monitor " + (i + 1)).transform;
                stage.SetParent(_pool, false);
                var model = Object.Instantiate(art, stage, false);
                _rigs[i] = new Rig(stage, model.transform, _glass);
            }
            Authentic = _rigs[0].Authentic;
            _warn = Resources.Load<AudioClip>("DeadAir/Audio/DancerWake");
            _off = Resources.Load<AudioClip>("DeadAir/Audio/DancerCut");
            for (var i = 0; i < _speakers.Length; ++i)
            {
                var a = _speakers[i] = new GameObject("Audience spatial voice " + (i + 1)).AddComponent<AudioSource>();
                a.transform.SetParent(_pool, false);
                a.playOnAwake = false;
                a.spatialBlend = 1f;
                a.dopplerLevel = 0f;
                a.minDistance = 3.5f;
                a.maxDistance = 20f;
            }
        }

        internal void Cue(bool warning, Vector3 at)
        {
            var clip = warning ? _warn : _off;
            if (!Authentic || clip == null) return;
            var source = _speakers[_currentVoice];
            _currentVoice = (_currentVoice + 1) % _speakers.Length;
            source.transform.position = at;
            source.PlayOneShot(clip, warning ? .48f : .41f);
        }

        internal void Pose(int id, Vector3 at, Vector3 up, Vector3 heading, DeadAirDancerMood mood,
            float beat, float step, float timer, bool reduced, float release=0f)
        {
            if (!Authentic) return;
            var rig = _rigs[id];
            var tangent = GravityFrame.Tangent(heading, up);
            var side = Vector3.Cross(up, tangent);
            var stance = Quaternion.LookRotation(tangent, up) * rig.Calibrate;
            rig.Floor.SetPositionAndRotation(at, stance);
            rig.Model.localPosition = rig.Rest;
            var p = beat + .083f * id + (id % 3) * .19f;
            var pulse = Mathf.Sin(p * Mathf.PI * 2f);
            var turn = Mathf.Sin(p * Mathf.PI);
            var weight = reduced ? .55f : 1f;

            if (mood == DeadAirDancerMood.Dead)
            {
                // Dark glass, one side slumped, still a real inert body (no collider).
                rig.Floor.rotation = Quaternion.AngleAxis((id & 1) == 0 ? 20f : -20f, tangent) * stance;
                rig.Body(side, tangent, up, 28f, -8f, 12f, 5f, -16f, 11f, 19f, 35f);
                Screen(rig.Screen,10);
                return;
            }

            int display;
            if (mood is DeadAirDancerMood.Warn or DeadAirDancerMood.Wake)
            {
                var actual = mood == DeadAirDancerMood.Warn;
                var bend = Mathf.SmoothStep(0f, 1f, 1f - timer / (actual ? DeadAirCrowdRules.Warning : .72f));
                rig.Body(side, tangent, up, -14f * bend, 1f, 7f, 8f, -48f * bend, -47f * bend, 18f, 18f);
                display = 8; // clear warning diamond, not a flicker
            }
            else if (mood == DeadAirDancerMood.Strike)
            {
                var impulse = Mathf.Clamp01(timer / DeadAirCrowdRules.Strike);
                rig.Body(side, tangent, up, 18f * impulse, 1f, 0f, 8f, 61f * impulse, 42f * impulse, 26f, 25f);
                display = 9;
            }
            else if (mood is DeadAirDancerMood.Stride or DeadAirDancerMood.Retreat)
            {
                var stride = Mathf.Sin(step * Mathf.PI * 2f);
                var sway = Mathf.Sin(step * Mathf.PI * 4f);
                var drive = stride * (reduced ? 12f : 22f);
                rig.Body(side, tangent, up, 8f, sway * 2f, stride * 4f, 0f,
                    9f - drive * .60f, 9f + drive * .60f, drive, -drive);
                display = mood == DeadAirDancerMood.Stride ? 9 : IdleDisplay(id);
            }
            else
            {
                var swing = id % 2 == 0 ? turn : -turn;
                rig.Body(side, tangent, up, 3.5f * pulse * weight, 5f * turn * weight, 6.5f * pulse * weight,
                    pulse * 6f * weight, (12f + swing * 36f) * weight, (12f - swing * 29f) * weight,
                    7f * swing * weight, -8f * swing * weight);
                display = IdleDisplay(id);
            }

            var lowest = rig.Plant(up);
            rig.Model.position += up * Mathf.Clamp(lowest, -.095f, .105f);
            Screen(rig.Screen,display);
        }

        // Keep individual CRT signatures while the physical robots dance. Only true gameplay
        // state changes swap graphics; no four-frame-per-beat flashing on the dance floor.
        private static int IdleDisplay(int dancer) => dancer % 8;

        private void Screen(Renderer screen, int texture)
        {
            if (screen == null) return;
            _ink.Clear();
            _ink.SetTexture(s_map, _signal[texture]);
            var light = DeadAirNightclub.DancerGain(texture);
            _ink.SetVector(s_tint,new Vector4(light,light,light,1f));
            screen.SetPropertyBlock(_ink);
        }

        private static Texture2D Signal(int palette)
        {
            const int w = 48, h = 30;
            var bitmap = new Texture2D(w, h, TextureFormat.RGBA32, false) {
                name = "Factory CRT pattern " + palette, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var paint = new Color32[w * h];
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var dim = palette == 10 ? new Color32(12, 14, 18, 255) :
                        (y & 1) == 0 ? new Color32(8, 15, 26, 255) : new Color32(7, 13, 23, 255);
                    var u = x - w / 2;
                    var v = y - h / 2;
                    if (palette < 8 && x > 5 && x < 43 && y > 6)
                    {
                        var bar = (x - 6) / 4;
                        var amplitude = 4 + ((bar * 7 + palette * (bar % 3 + 1)) % 11);
                        if (x % 4 != 0 && y < 7 + amplitude && y % 4 != 2)
                            dim = y < 13 ? new Color32(38, 155, 228, 255) : new Color32(101, 200, 230, 255);
                    }
                    if (palette == 8)
                    {
                        var margin = Mathf.Abs(u) + Mathf.Abs(v) * 1.6f;
                        if (margin > 16f && margin < 20f || Mathf.Abs(u) < 1.7f && (v > -1f && v < 7f || v == -5))
                            dim = new Color32(251, 181, 77, 255);
                    }
                    if (palette == 9 && Mathf.Abs(v) < 10 && Mathf.Abs(Mathf.Abs(u) - Mathf.Abs(v) * 1.19f) < 2.6f)
                        dim = new Color32(251, 86, 123, 255);
                    paint[x + w * y] = dim;
                }
            bitmap.SetPixels32(paint);
            bitmap.Apply(false, true);
            return bitmap;
        }

        internal void Dispose()
        {
            if (_pool != null) Object.Destroy(_pool.gameObject);
            if (_glass != null) Object.Destroy(_glass);
            foreach (var t in _signal) if (t != null) Object.Destroy(t);
        }

        private sealed class Rig
        {
            internal readonly Transform Floor, Model;
            internal readonly Quaternion Calibrate;
            internal readonly Renderer Screen;
            internal readonly Vector3 Rest;
            internal bool Authentic => Screen != null && _hips.Node != null && _head.Node != null && _footL.Node != null && _footR.Node != null;
            private readonly Pivot _hips, _torso, _head, _armL, _armR, _foreL, _foreR, _legL, _legR, _shinL, _shinR, _footL, _footR;
            private readonly float _neutralFoot;

            internal Rig(Transform floor, Transform model, Material screenMat)
            {
                Floor = floor;
                Model = model;
                Rest = model.localPosition;
                var forward = Find(model, "DancerForward");
                var up = Find(model, "DancerUp");
                var realUp = up != null ? (up.position - floor.position).normalized : floor.up;
                var realForward = forward != null ? (forward.position - floor.position).normalized : floor.forward;
                Calibrate = Quaternion.Inverse(Quaternion.LookRotation(realForward, realUp));
                foreach (var shape in model.GetComponentsInChildren<Collider>(true)) shape.enabled = false;
                foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    if (renderer.name == "Screen" && renderer.TryGetComponent<MeshRenderer>(out _)) Screen = renderer;
                    var slots = renderer.sharedMaterials;
                    if (Screen != null) continue;
                    foreach (var m in slots)
                        if (m != null && m.name.Contains("DA_Dancer_Display")) { Screen = renderer; break; }
                }
                if (Screen != null) Screen.sharedMaterial = screenMat;
                _hips = Joint("Hips"); _torso = Joint("Torso"); _head = Joint("Head");
                _armL = Joint("UpperArm_L"); _armR = Joint("UpperArm_R");
                _foreL = Joint("LowerArm_L"); _foreR = Joint("LowerArm_R");
                _legL = Joint("UpperLeg_L"); _legR = Joint("UpperLeg_R");
                _shinL = Joint("LowerLeg_L"); _shinR = Joint("LowerLeg_R");
                _footL = Joint("Foot_L"); _footR = Joint("Foot_R");
                _neutralFoot = FootHeight(realUp);

                Pivot Joint(string name) => new Pivot(Find(model, name));
            }

            internal void Body(Vector3 side, Vector3 forward, Vector3 up, float lean, float yaw, float sway, float nod,
                float armL, float armR, float legL, float legR)
            {
                _hips.Set(forward, sway, up, yaw);
                _torso.Set(side, lean, forward, -sway * .48f);
                _head.Set(side, nod, up, -yaw * .63f);
                _armL.Set(side, -armL, forward, 17f);
                _armR.Set(side, -armR, forward, -17f);
                _foreL.Set(side, -20f - Mathf.Abs(armL) * .41f, up, 2f);
                _foreR.Set(side, -20f - Mathf.Abs(armR) * .41f, up, -2f);
                _legL.Set(side, legL, forward, -3f);
                _legR.Set(side, legR, forward, 3f);
                _shinL.Set(side, -Mathf.Max(0f, -legL) * .63f, up, 0f);
                _shinR.Set(side, -Mathf.Max(0f, -legR) * .63f, up, 0f);
                _footL.Set(side, -legL * .29f, up, 0f);
                _footR.Set(side, -legR * .29f, up, 0f);
            }

            internal float Plant(Vector3 up) => _neutralFoot - FootHeight(up);
            private float FootHeight(Vector3 up) => _footL.Node != null && _footR.Node != null ?
                Mathf.Min(Vector3.Dot(_footL.Node.position - Floor.position, up),
                    Vector3.Dot(_footR.Node.position - Floor.position, up)) : 0f;

            private static Transform Find(Transform root, string exact)
            {
                foreach (var child in root.GetComponentsInChildren<Transform>(true))
                    if (child.name == exact) return child;
                return null;
            }

            private readonly struct Pivot
            {
                internal readonly Transform Node;
                private readonly Quaternion _rest;
                internal Pivot(Transform t) { Node = t; _rest = t != null ? t.localRotation : Quaternion.identity; }
                internal void Set(Vector3 worldAxis, float angle, Vector3 worldOther, float secondary)
                {
                    if (Node == null) return;
                    var parent = Node.parent;
                    Node.localRotation = Quaternion.AngleAxis(angle, parent.InverseTransformDirection(worldAxis)) *
                        Quaternion.AngleAxis(secondary, parent.InverseTransformDirection(worldOther)) * _rest;
                }
            }
        }
    }
}
