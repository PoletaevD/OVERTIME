using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Overtime
{
    // Geometry is conformed to the exact visible shell, not a flat disk intersecting it.
    // Two reusable fields represent either shutter petals, a disc forecast, or the pressure wake.
    internal sealed class DeadAirPressureSurface : IDisposable
    {
        private const int Columns = 60, Rows = 6;
        private static readonly int s_tint = Shader.PropertyToID("_PressureTint");
        private static readonly int s_amount = Shader.PropertyToID("_Pressure");
        private static readonly int s_seed = Shader.PropertyToID("_PulsePhase");
        private static readonly int s_damage = Shader.PropertyToID("_Strike");
        private readonly Material _material;
        private readonly Mesh[] _mesh = new Mesh[2];
        private readonly MeshRenderer[] _renderer = new MeshRenderer[2];
        private readonly Vector3[] _points = new Vector3[(Columns + 1) * (Rows + 1)];
        private readonly MaterialPropertyBlock _ink = new();

        internal DeadAirPressureSurface(Transform parent)
        {
            var shader = Resources.Load<Shader>("DeadAir/DA_ShellPressure");
            if (shader == null) return;
            _material = new Material(shader) { hideFlags = HideFlags.DontSave, name = "DEAD AIR / pressure residue" };
            for (var field = 0; field < _mesh.Length; ++field)
            {
                var obj = new GameObject("Radial pressure field " + (field + 1));
                obj.transform.SetParent(parent, false);
                var mesh = new Mesh { name = "DEAD AIR / pressure skin" };
                mesh.MarkDynamic();
                mesh.vertices = new Vector3[_points.Length];
                var loop = new Vector2[_points.Length];
                var triangles = new int[Columns * Rows * 6];
                var write = 0;
                for (var row = 0; row <= Rows; ++row)
                    for (var col = 0; col <= Columns; ++col)
                    {
                        var a = row * (Columns + 1) + col;
                        loop[a] = new Vector2(col / (float)Columns, row / (float)Rows);
                        if (row == Rows || col == Columns) continue;
                        var b = a + Columns + 1;
                        triangles[write++] = a; triangles[write++] = a + 1; triangles[write++] = b;
                        triangles[write++] = a + 1; triangles[write++] = b + 1; triangles[write++] = b;
                    }
                mesh.uv = loop;
                mesh.triangles = triangles;
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                var draw = obj.AddComponent<MeshRenderer>();
                draw.shadowCastingMode = ShadowCastingMode.Off;
                draw.receiveShadows = false;
                draw.sharedMaterial = _material;
                draw.enabled = false;
                _mesh[field] = mesh;
                _renderer[field] = draw;
            }
        }

        internal void Sector(in DeadAirThreatFrame frame, Vector3 center, float radius, bool warning)
        {
            var body = DeadAirThreatRules.RadiusOf(frame);
            var extent = DeadAirThreatRules.GapHalfAngle * Mathf.Deg2Rad;
            var gap = warning ? frame.Gap : DeadAirCounterplay.GapAt(frame, frame.Age);
            var tide = Mathf.InverseLerp(DeadAirCounterplay.SectorStart, DeadAirCounterplay.SectorEnd, frame.Age);
            var alpha = warning ? .39f : Mathf.Lerp(.86f, .55f, tide) *
                (1f - Mathf.InverseLerp(DeadAirCounterplay.SectorEnd, DeadAirCounterplay.SectorEnd + .16f, frame.Age));
            var steel = warning ? new Color(1.33f, .41f, .91f) : new Color(2.07f, .37f, .80f);
            Arc(0, center, radius, frame.Pole, gap, 1.65f / body, 9.15f / body, extent, Mathf.PI - extent, steel, alpha, frame.Age, !warning);
            Arc(1, center, radius, frame.Pole, gap, 1.65f / body, 9.15f / body, Mathf.PI + extent, 2f * Mathf.PI - extent, steel, alpha, frame.Age, !warning);
        }

        internal void Echo(in DeadAirThreatFrame frame, Vector3 center, float radius)
        {
            var age = frame.Age - DeadAirCounterplay.EchoObserve;
            var until = DeadAirCounterplay.EchoStrike - frame.Age;
            if (age < 0f || frame.Echo.sqrMagnitude < .5f) { Hide(1); return; }
            var tangent = GravityFrame.Tangent(Vector3.right, frame.Echo);
            if (until >= 0f)
            {
                var alpha = Mathf.Lerp(.30f, .64f, Mathf.InverseLerp(DeadAirCounterplay.EchoStrike - DeadAirCounterplay.EchoObserve, 0f, until));
                Arc(1, center, radius, frame.Echo, tangent, .003f, DeadAirCounterplay.EchoRadius / DeadAirThreatRules.RadiusOf(frame),
                    0f, Mathf.PI * 2f, new Color(.93f, .59f, 1.66f), alpha, age, false);
            }
            else
                Ripple(1, center, radius, frame.Echo, -until, DeadAirCounterplay.EchoRecovery, new Color(1.83f, .58f, 1.29f), 2.45f);
        }

        internal void Splash(in DeadAirThreatFrame frame, Vector3 center, float radius)
        {
            if (frame.ImpactAt <= 0f || frame.Age < frame.ImpactAt || (frame.HitMask & 1) != 0) { Hide(0); return; }
            var normal = (frame.Splash - center).normalized;
            Ripple(0, center, radius, normal, frame.Age - frame.ImpactAt, DeadAirCounterplay.WaveBloom,
                new Color(.71f, 1.56f, 2.44f), 2.1f);
        }

        private void Ripple(int slot, Vector3 center, float radius, Vector3 normal, float age, float span, Color color, float metres)
        {
            var t = Mathf.Clamp01(age / span);
            if (t >= 1f) { Hide(slot); return; }
            var edge = Mathf.Lerp(.37f, metres, 1f - (1f - t) * (1f - t));
            var tang = GravityFrame.Tangent(Vector3.up, normal);
            Arc(slot, center, radius, normal, tang, Mathf.Max(.001f, edge - .63f) / radius, edge / radius,
                0f, Mathf.PI * 2f, color, .90f * (1f - t) * (1f - t), t, true);
        }

        private void Arc(int slot, Vector3 center, float radius, Vector3 normal, Vector3 gap, float from, float to,
            float left, float right, Color color, float alpha, float phase, bool strike)
        {
            if (_material == null) return;
            for (var row = 0; row <= Rows; ++row)
            {
                var theta = Mathf.Lerp(from, to, row / (float)Rows);
                for (var col = 0; col <= Columns; ++col)
                {
                    var azimuth = Mathf.Lerp(left, right, col / (float)Columns);
                    _points[row * (Columns + 1) + col] = DeadAirThreatRules.OnRing(normal, gap, theta, azimuth) * (radius - .075f);
                }
            }

            var mesh = _mesh[slot];
            mesh.SetVertices(_points);
            mesh.RecalculateBounds();
            var draw = _renderer[slot];
            draw.enabled = true;
            draw.transform.SetPositionAndRotation(center, Quaternion.identity);
            _ink.Clear();
            _ink.SetColor(s_tint, color);
            _ink.SetFloat(s_amount, alpha);
            _ink.SetFloat(s_seed, phase);
            _ink.SetFloat(s_damage, strike ? 1f : 0f);
            draw.SetPropertyBlock(_ink);
        }

        internal void Hide(int slot)
        {
            if (_renderer[slot] != null) _renderer[slot].enabled = false;
        }

        internal void Clear() { Hide(0); Hide(1); }

        public void Dispose()
        {
            if (_material != null) Object.Destroy(_material);
            foreach (var mesh in _mesh) if (mesh != null) Object.Destroy(mesh);
        }
    }
}
