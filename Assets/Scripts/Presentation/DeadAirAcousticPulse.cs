using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Overtime
{
    // Geometry travelling with the real note position. A compressed leading wavefront
    // and successively wider pressure fronts, not a tracing line or a billboard glyph.
    internal sealed class DeadAirAcousticPulse : IDisposable
    {
        private const int Packets = 7;
        private static readonly int s_tint = Shader.PropertyToID("_PulseTint");
        private static readonly int s_alpha = Shader.PropertyToID("_Opacity");
        private static readonly int s_cycle = Shader.PropertyToID("_Phase");
        private readonly Material _material;
        private readonly Mesh _headMesh, _wakeMesh, _chargeMesh;
        private readonly MaterialPropertyBlock _ink = new();
        private readonly MeshRenderer[,] _voices = new MeshRenderer[2, Packets];
        private readonly MeshRenderer _coil;
        private readonly MeshRenderer _chargeWake;

        internal DeadAirAcousticPulse(Transform parent)
        {
            var shader = Resources.Load<Shader>("DeadAir/DeadAir_Acoustic_Pulse");
            if (shader == null) return;
            _material = new Material(shader) { hideFlags = HideFlags.DontSave, name = "DEAD AIR / pressure spectrum" };
            _headMesh = Mesh("Compressed acoustic front", false, 1f);
            _wakeMesh = Mesh("Open harmonics", true, 1f);
            _chargeMesh = Mesh("Emitter charge teeth", true, .75f);
            for (var voice = 0; voice < 2; voice++)
                for (var i = 0; i < Packets; i++)
                    _voices[voice, i] = Make(parent, "Pressure " + voice + " / harmonic " + i, i == 0 ? _headMesh : _wakeMesh);
            _coil = Make(parent, "DEAD AIR / charging coil on boss", _chargeMesh);
            _chargeWake = Make(parent, "DEAD AIR / prefire standing wave", _wakeMesh);
        }

        private MeshRenderer Make(Transform parent, string label, Mesh mesh)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var draw = go.AddComponent<MeshRenderer>();
            draw.sharedMaterial = _material;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.enabled = false;
            return draw;
        }

        internal void Charge(in DeadAirThreatFrame frame, float progress)
        {
            if (_coil == null) return;
            var direction = Vector3.up;
            var normal = frame.Origin - frame.Target;
            if (normal.sqrMagnitude > .025f) direction = normal.normalized;
            var pose = Quaternion.LookRotation(direction, GravityFrame.Tangent(Vector3.up, direction));
            var color = Color.Lerp(ColorFor(frame.Kind, 0), new Color(2.12f, 1.05f, .51f), .69f);
            var compression = Mathf.SmoothStep(0f, 1f, progress);
            var origin = frame.Origin + direction * .22f;
            Draw(_coil, origin, pose * Quaternion.AngleAxis(45f * progress, Vector3.forward),
                Mathf.Lerp(1.11f, .43f, compression), color, .60f + .35f * compression, progress * 1.65f);
            Draw(_chargeWake, origin - direction * .14f, pose * Quaternion.AngleAxis(-36f * progress, Vector3.forward),
                Mathf.Lerp(1.48f, .78f, compression), Color.Lerp(color, new Color(1.4f, .93f, .46f), .38f),
                .28f + .25f * compression, .3f + progress * .72f);
        }

        internal void Show(in DeadAirThreatFrame frame, Vector3 center, float radius)
        {
            if (_material == null) return;
            if (!DeadAirThreatRules.IsNote(frame.Kind))
            {
                HideVoices();
                return;
            }
            Voice(frame, 0, frame.Age, center, radius);
            Voice(frame, 1, frame.Age - DeadAirThreatRules.ChordDelay, center, radius);
        }

        private void Voice(in DeadAirThreatFrame frame, int voice, float age, Vector3 center, float radius)
        {
            var target = voice == 0 ? frame.Target : frame.Second;
            var direction = (target - frame.Origin).normalized;
            var basis = Quaternion.LookRotation(direction, GravityFrame.Tangent(Vector3.up, direction));
            var color = ColorFor(frame.Kind, voice);
            var flight = DeadAirThreatRules.NoteFlight(frame, voice == 1);
            for (var i = 0; i < Packets; i++)
            {
                var draw = _voices[voice, i];
                var history = age - i * .028f;
                if ((voice == 1 && frame.Kind != DeadAirThreat.Chord) || (frame.HitMask & (1 << voice)) != 0 ||
                    history < 0f || history > flight + .075f)
                {
                    draw.enabled = false;
                    continue;
                }

                var position = DeadAirThreatRules.NotePosition(frame, history, voice == 1);
                var edge = (radius - .18f);
                if ((position - center).sqrMagnitude >= edge * edge)
                {
                    draw.enabled = false;  // stop visibly at the real wall, never beyond its seams
                    continue;
                }
                var growth = i == 0 ? 1.17f : 1.02f + i * .15f;
                var alpha = i == 0 ? 1f : .68f - (i - 1) * .10f;
                var spin = 43f * i + age * (voice == 0 ? 138f : -144f);
                var fade = i == 0 ? color : Color.Lerp(color, new Color(.70f, .46f, 2.05f), i * .145f);
                Draw(draw, position, basis * Quaternion.AngleAxis(spin, Vector3.forward), growth, fade, alpha, age * 5.2f - i * .24f);
            }
        }

        private static Color ColorFor(DeadAirThreat kind, int voice) => kind switch
        {
            DeadAirThreat.Bass => new Color(.83f, .35f, 2.45f),
            DeadAirThreat.Kick => new Color(2.5f, .61f, .19f),
            DeadAirThreat.Chord when voice == 1 => new Color(1.56f, .59f, 2.45f),
            DeadAirThreat.Chord => new Color(2.4f, .44f, .65f),
            DeadAirThreat.Echo => new Color(1.84f, .76f, 2.33f),
            _ => new Color(.64f, 1.72f, 2.56f)
        };

        private void Draw(MeshRenderer draw, Vector3 position, Quaternion pose, float scale, Color color, float alpha, float phase)
        {
            draw.enabled = true;
            draw.transform.SetPositionAndRotation(position, pose);
            draw.transform.localScale = Vector3.one * scale;
            _ink.Clear();
            _ink.SetColor(s_tint, color);
            _ink.SetFloat(s_alpha, alpha);
            _ink.SetFloat(s_cycle, phase);
            draw.SetPropertyBlock(_ink);
        }

        internal void HideWarning()
        {
            if (_coil != null) _coil.enabled = _chargeWake.enabled = false;
        }

        private void HideVoices()
        {
            if (_material == null) return;
            foreach (var draw in _voices) draw.enabled = false;
        }

        internal void Clear()
        {
            HideWarning();
            HideVoices();
        }

        // Every pulse packet has raised acoustic grooves. The front is a bounded curved
        // four-ring disc; trailing harmonics have a hollow center and dark breaks.
        private static Mesh Mesh(string name, bool segmented, float taper)
        {
            const int sectors = 72;
            var radii = segmented ? new[] { .27f, .335f, .388f, .435f } : new[] { .025f, .11f, .192f, .270f, .344f, .394f, .438f };
            var verts = new Vector3[radii.Length * (sectors + 1)];
            var uv = new Vector2[verts.Length];
            var tris = new System.Collections.Generic.List<int>(verts.Length * 6);
            for (var row = 0; row < radii.Length; ++row)
            {
                var r = radii[row];
                for (var sector = 0; sector <= sectors; ++sector)
                {
                    var q = sector / (float)sectors;
                    var angle = q * 2f * Mathf.PI;
                    var form = r * (1f + Mathf.Cos(angle * 4f) * (segmented ? .075f : .038f)) * taper;
                    var z = .22f * (1f - r / .44f) + .022f * Mathf.Cos(angle * 8f) * (r / .44f);
                    var a = row * (sectors + 1) + sector;
                    verts[a] = new Vector3(form * Mathf.Cos(angle), form * Mathf.Sin(angle), z);
                    uv[a] = new Vector2(q, r / .438f);
                    if (row == radii.Length - 1 || sector == sectors || segmented && sector % 18 is 15 or 16 or 17) continue;
                    var b = a + sectors + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            }

            return new Mesh { name = name, vertices = verts, triangles = tris.ToArray(), uv = uv };
        }

        public void Dispose()
        {
            if (_material != null) Object.Destroy(_material);
            if (_headMesh != null) Object.Destroy(_headMesh);
            if (_wakeMesh != null) Object.Destroy(_wakeMesh);
            if (_chargeMesh != null) Object.Destroy(_chargeMesh);
        }
    }
}
