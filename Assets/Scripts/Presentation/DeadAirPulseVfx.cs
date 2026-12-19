using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed class DeadAirPulseVfx
    {
        private const int RingSegments = 24;
        private static readonly Color s_pulse = new(.78f, .20f, 1f, 1f);
        private static readonly Color s_silent = new(.35f, .80f, 1f, 1f);
        private static readonly Color s_white = new(.94f, .86f, 1f, 1f);

        private readonly GameObject _root;
        private readonly Material _material;
        private readonly Slot[] _slots;
        private readonly Vector3[] _ring = new Vector3[RingSegments + 1];

        private sealed class Slot
        {
            internal LineRenderer Trail, Core, Launch, Shock, Lattice;
            internal Vector3 Start, Facing, Contact, Normal;
            internal double Fired = double.NegativeInfinity, Hit = double.NegativeInfinity;
            internal bool Reduced, Silent, Boss;
        }

        internal DeadAirPulseVfx(Transform parent, int count)
        {
            _root = new GameObject("DEAD AIR / swept pulse effects");
            _root.transform.SetParent(parent, false);
            var shader = Resources.Load<Shader>("DeadAir/NeonPulse");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _slots = new Slot[count];
            for (var i = 0; i < count; i++)
            {
                _slots[i] = new Slot
                {
                    Trail = Line("Violet wake", 2), Core = Line("Pulse packet", 2), Launch = Line("Aperture strike", RingSegments + 1),
                    Shock = Line("Impact wave", RingSegments + 1), Lattice = Line("Impact lattice", 9)
                };
            }
        }

        internal void Launch(int index, Vector3 start, Vector3 forward, bool silent, bool reduced, double now)
        {
            var slot = _slots[index];
            slot.Start = start;
            slot.Facing = forward;
            slot.Silent = silent;
            slot.Reduced = reduced;
            slot.Fired = now;
            slot.Hit = double.NegativeInfinity;
            slot.Shock.enabled = slot.Lattice.enabled = false;
            Fly(index, start, start + forward * .24f, silent);
            DrawRing(slot.Launch, start + .05f * forward, forward, .093f, .015f,
                Ink(silent ? s_silent : s_pulse, reduced ? .53f : 1f), 1f);
        }

        internal void Fly(int index, Vector3 tail, Vector3 head, bool silent)
        {
            var slot = _slots[index];
            var ink = silent ? s_silent : s_pulse;
            var direction = head - tail;
            var reduced = slot.Reduced;
            DrawLine(slot.Trail, tail, head, .012f, reduced ? .16f : .26f, Ink(ink, 0f), Ink(ink, reduced ? .60f : .89f));
            DrawLine(slot.Core, head - Vector3.ClampMagnitude(direction, 1.06f), head,
                .026f, .118f, Ink(ink, .35f), Ink(s_white, reduced ? .62f : 1f));
        }

        internal void Hide(int index) => _slots[index].Trail.enabled = _slots[index].Core.enabled = false;

        internal void Impact(int index, Vector3 contact, Vector3 normal, bool silent, bool reduced, double now, bool boss)
        {
            var slot = _slots[index];
            slot.Contact = contact + .045f * normal;
            slot.Normal = normal;
            slot.Hit = now;
            slot.Silent = silent;
            slot.Reduced = reduced;
            slot.Boss = boss;
        }

        internal void Clock(double now)
        {
            foreach (var slot in _slots)
            {
                var sinceShot = (float)(now - slot.Fired);
                if (sinceShot >= .095f) slot.Launch.enabled = false;
                else
                {
                    var t = Mathf.Clamp01(sinceShot / .095f);
                    var ink = slot.Silent ? s_silent : s_pulse;
                    DrawRing(slot.Launch, slot.Start + (.05f + .46f * t) * slot.Facing, slot.Facing,
                        .08f + (slot.Reduced ? .08f : .24f) * t, .018f + .033f * (1f - t),
                        Ink(ink, (slot.Reduced ? .56f : .94f) * (1f - t)), 1f);
                }

                var sinceHit = (float)(now - slot.Hit);
                var time = slot.Reduced ? .13f : .22f;
                if (sinceHit >= time)
                {
                    slot.Shock.enabled = slot.Lattice.enabled = false;
                    continue;
                }

                var progress = Mathf.Clamp01(sinceHit / time);
                var radius = Mathf.Lerp(.16f, slot.Boss ? 2.45f : .82f, 1f - (1f - progress) * (1f - progress));
                var hitInk = Color.Lerp(slot.Silent ? s_silent : s_pulse, s_white, .42f * (1f - progress));
                var alpha = (1f - progress) * (slot.Reduced ? .48f : .89f);
                DrawRing(slot.Shock, slot.Contact + slot.Normal * (radius * .13f), slot.Normal, radius,
                    .018f + .084f * (1f - progress), Ink(hitInk, alpha), 1f);
                if (slot.Reduced) continue;
                var frame = Frame(slot.Normal);
                var lattice = slot.Lattice;
                lattice.enabled = true;
                var light = Ink(slot.Silent ? s_silent : s_pulse, alpha * .57f);
                lattice.startColor = lattice.endColor = light;
                lattice.startWidth = lattice.endWidth = .020f + (1f - progress) * .044f;
                for (var i = 0; i < 9; i++)
                {
                    var azimuth = i * Mathf.PI * .25f + progress * .38f;
                    var size = radius * (i % 2 == 0 ? 1.27f : .62f);
                    var local = new Vector3(Mathf.Cos(azimuth) * size, Mathf.Sin(azimuth) * size, radius * .34f);
                    lattice.SetPosition(i, slot.Contact + frame * local);
                }
            }
        }

        internal void Dispose()
        {
            if (_root != null) Object.Destroy(_root);
            if (_material != null) Object.Destroy(_material);
        }

        private LineRenderer Line(string label, int vertices)
        {
            var mark = new GameObject(label);
            mark.transform.SetParent(_root.transform, false);
            var line = mark.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = vertices;
            line.sharedMaterial = _material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            line.numCapVertices = 2;
            return line;
        }

        private void DrawRing(LineRenderer renderer, Vector3 center, Vector3 normal, float radius, float width, Color tint, float aspect)
        {
            var frame = Frame(normal);
            for (var i = 0; i <= RingSegments; i++)
            {
                var angle = i * (2f * Mathf.PI / RingSegments);
                _ring[i] = center + frame * new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * aspect, 0f);
            }
            renderer.startColor = renderer.endColor = tint;
            renderer.startWidth = renderer.endWidth = width;
            renderer.SetPositions(_ring);
            renderer.enabled = true;
        }

        private static void DrawLine(LineRenderer renderer, Vector3 start, Vector3 end, float a, float b, Color c, Color d)
        {
            renderer.startWidth = a;
            renderer.endWidth = b;
            renderer.startColor = c;
            renderer.endColor = d;
            renderer.SetPosition(0, start);
            renderer.SetPosition(1, end);
            renderer.enabled = true;
        }

        private static Quaternion Frame(Vector3 normal) =>
            Quaternion.LookRotation(normal, Mathf.Abs(normal.y) > .9f ? Vector3.right : Vector3.up);

        private static Color Ink(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}

