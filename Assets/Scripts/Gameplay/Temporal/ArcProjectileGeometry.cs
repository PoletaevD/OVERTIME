using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Form = Overtime.ProjectileFlightVisual.Form;

namespace Overtime
{
    // One sculpt per family in each pool, not one object per fin. The bore, key
    // and enamel are encoded in vertex colour so even a split disk is one draw.
    internal sealed class ArcProjectileGeometry : IDisposable
    {
        private readonly Dictionary<Form, Mesh> _forms = new();

        internal Mesh Read(Form form)
        {
            if (_forms.TryGetValue(form, out var cached)) return cached;
            var draw = new Builder();
            switch (form)
            {
                case Form.Directive: // Open square stamp and opposing emerald keys.
                    draw.Spindle(4, .037f, -.115f, .155f);
                    draw.Band(4, .077f, .056f, -.084f, .04f, Ink.Bone, twist: 45f);
                    draw.Tines(2, .091f, .039f, -.117f, .091f, .027f, Ink.Key);
                    break;
                case Form.Compliance: // Six small ceramic louvers around a hot axial tooth.
                    draw.Spindle(6, .039f, -.15f, .192f);
                    draw.Band(6, .071f, .040f, -.075f, .030f, Ink.Key);
                    draw.Tines(6, .073f, .041f, -.119f, .069f, .021f, Ink.Bone);
                    break;
                case Form.Pellet: // Small three-edged chips, not eight long lines.
                    draw.Spindle(3, .035f, -.044f, .073f);
                    draw.Tines(3, .042f, .025f, -.038f, .033f, .014f, Ink.Key);
                    break;
                case Form.Slug:
                    draw.Spindle(8, .06f, -.126f, .197f);
                    draw.Band(8, .097f, .057f, -.092f, .045f, Ink.Bone);
                    draw.Band(8, .092f, .053f, .042f, .02f, Ink.Key);
                    break;
                case Form.Deadline: // Suspended rails, segmented collar, hot filament.
                    draw.Spindle(6, .044f, -.235f, .435f);
                    draw.Tines(3, .103f, .041f, -.245f, .256f, .03f, Ink.Bone, 90f);
                    draw.Band(18, .111f, .081f, -.057f, .036f, Ink.Key, 6);
                    draw.Band(12, .077f, .061f, .128f, .017f, Ink.Key, 4);
                    break;
                case Form.MicroPulse:
                    draw.Spindle(5, .033f, -.092f, .112f);
                    draw.Band(3, .066f, .035f, -.063f, .025f, Ink.Key, twist: 90f);
                    draw.Tines(2, .055f, .03f, -.093f, .037f, .015f, Ink.Bone);
                    break;
                case Form.ReformCharge: // A heavy caged, stepped octagon. Stops pulsing in quiet mode.
                case Form.Blast:
                    var scale = form == Form.Blast ? .68f : 1f;
                    draw.Spindle(8, .106f * scale, -.16f * scale, .17f * scale);
                    draw.Band(8, .168f * scale, .115f * scale, 0f, .097f * scale, Ink.Shell);
                    draw.Band(8, .171f * scale, .12f * scale, 0f, .024f * scale, Ink.Key);
                    draw.Tines(8, .136f * scale, .091f * scale, -.135f * scale, .113f * scale, .047f * scale, Ink.Bone, 22.5f);
                    break;
                case Form.CommandPulse: // Diamond staple followed by two links.
                    draw.Spindle(4, .043f, -.222f, .235f);
                    draw.Band(4, .131f, .095f, -.094f, .039f, Ink.Key);
                    draw.Band(4, .094f, .067f, .089f, .020f, Ink.Bone);
                    draw.Tines(2, .107f, .060f, -.14f, .134f, .021f, Ink.Bone);
                    break;
                case Form.Disk:
                    draw.Spindle(8, .072f, -.079f, .079f);
                    draw.Band(24, .223f, .069f, 0f, .054f, Ink.Shell, plane: true);
                    draw.Band(24, .238f, .196f, 0f, .039f, Ink.Key, plane: true);
                    draw.Band(24, .194f, .079f, .028f, .024f, Ink.Bone, 4, true);
                    draw.Band(24, .194f, .079f, -.028f, .024f, Ink.Bone, 4, true);
                    draw.Serrations(12, .228f, .29f);
                    break;
                case Form.Overstamp:
                    draw.Spindle(4, .078f, -.34f, .27f);
                    draw.Band(4, .14f, .088f, -.085f, .105f, Ink.Bone, twist: 45f);
                    draw.Tines(2, .166f, .081f, -.34f, .1f, .04f, Ink.Key);
                    break;
                case Form.ChronoBolt: // Focused capsule with two asymmetric clock registers.
                    draw.Spindle(8, .064f, -.18f, .32f);
                    draw.Band(18, .116f, .069f, -.075f, .044f, Ink.Bone, 6);
                    draw.Band(18, .090f, .064f, .09f, .031f, Ink.Key, 3, twist: 22.5f);
                    draw.Tines(2, .096f, .061f, -.17f, .13f, .029f, Ink.Key, 45f);
                    break;
                case Form.EchoAnchor:
                    draw.Band(24, .26f, .234f, .04f, .018f, Ink.Key, 4);
                    draw.Band(12, .14f, .112f, .35f, .022f, Ink.Bone, 3);
                    draw.Tines(2, .223f, .136f, .025f, .34f, .019f, Ink.Key);
                    break;
                case Form.EchoPulse:
                case Form.OvertimePulse: // Twin registers: a complete dial and its earlier echo.
                    var echo = form == Form.EchoPulse;
                    draw.Spindle(8, echo ? .044f : .065f, -.219f, .263f);
                    draw.Band(24, .124f, .092f, -.102f, .023f, Ink.Key, echo ? 3 : 6);
                    draw.Band(16, .099f, .08f, .077f, .023f, Ink.Bone, 4);
                    draw.Tines(echo ? 2 : 4, .106f, .063f, -.17f, .13f, .023f, Ink.Key, 45f);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(form));
            }

            var mesh = draw.Bake("MERIDIAN / " + form);
            _forms.Add(form, mesh);
            return mesh;
        }

        public void Dispose()
        {
            foreach (var mesh in _forms.Values) Object.Destroy(mesh);
            _forms.Clear();
        }

        private enum Ink : byte { Shell, Bone, Key, Heat }

        private sealed class Builder
        {
            private readonly List<Vector3> _positions = new();
            private readonly List<int> _indices = new();
            private readonly List<Color32> _ink = new();

            private static Vector3 Dial(float angle, float radius, float height, bool plane)
            {
                var x = radius * Mathf.Cos(angle);
                var y = radius * Mathf.Sin(angle);
                return plane ? new Vector3(x, height, y) : new Vector3(x, y, height);
            }

            internal void Spindle(int count, float radius, float back, float front)
            {
                for (var i = 0; i < count; i++)
                {
                    Vector3 On(int side, float r, float z) => Dial(side * 2f * Mathf.PI / count, r, z, false);
                    var a = On(i, radius * .55f, back);
                    var b = On(i + 1, radius * .55f, back);
                    var c = On(i + 1, radius, back * .38f);
                    var d = On(i, radius, back * .38f);
                    var e = On(i + 1, radius * .58f, front * .55f);
                    var f = On(i, radius * .58f, front * .55f);
                    Tri(Vector3.forward * back, b, a, Ink.Heat);
                    Quad(a, b, c, d, Ink.Key);
                    Quad(d, c, e, f, i % 2 == 0 ? Ink.Shell : Ink.Key);
                    Tri(f, e, Vector3.forward * front, Ink.Heat);
                }
            }

            internal void Band(int count, float outside, float inside, float offset, float thickness, Ink ink, int gaps = 0, bool plane = false, float twist = 0f)
            {
                for (var i = 0; i < count; i++)
                {
                    if (gaps > 0 && (i + 1) % gaps == 0) continue;
                    Vector3 At(int n, float r, int sign) => Dial(n * Mathf.PI * 2f / count + twist * Mathf.Deg2Rad, r, offset + sign * thickness * .5f, plane);
                    var a = At(i, outside, -1);
                    var b = At(i + 1, outside, -1);
                    var c = At(i + 1, inside, -1);
                    var d = At(i, inside, -1);
                    var e = At(i, outside, 1);
                    var f = At(i + 1, outside, 1);
                    var g = At(i + 1, inside, 1);
                    var h = At(i, inside, 1);
                    Quad(a, d, c, b, ink);
                    Quad(e, f, g, h, ink);
                    Quad(a, b, f, e, ink == Ink.Bone ? Ink.Shell : ink);
                    Quad(d, h, g, c, Ink.Shell);
                    if (gaps > 0 && i % gaps == 0) Quad(a, e, h, d, Ink.Heat);
                    if (gaps > 0 && (i + 2) % gaps == 0) Quad(b, c, g, f, Ink.Heat);
                }
            }

            internal void Serrations(int count, float root, float tip)
            {
                for (var i = 0; i < count; i++)
                {
                    Vector3 Tooth(float phase, float radius, float height) => Dial((i + phase) * 2f * Mathf.PI / count, radius, height, true);
                    var a = Tooth(0f, root, -.016f);
                    var b = Tooth(.84f, root, -.016f);
                    var c = Tooth(.91f, tip, -.013f);
                    var d = Tooth(0f, root, .016f);
                    var e = Tooth(.84f, root, .016f);
                    var f = Tooth(.91f, tip, .013f);
                    Tri(a, b, c, Ink.Key);
                    Tri(d, f, e, Ink.Bone);
                    Quad(a, c, f, d, Ink.Heat);
                    Quad(c, b, e, f, Ink.Key);
                }
            }

            internal void Tines(int count, float outside, float inside, float back, float front, float width, Ink ink, float twist = 0f)
            {
                for (var i = 0; i < count; i++)
                {
                    var radial = Dial(i * 2f * Mathf.PI / count + twist * Mathf.Deg2Rad, 1f, 0f, false);
                    var across = Vector3.Cross(Vector3.forward, radial) * width * .5f;
                    var baseA = radial * outside + Vector3.forward * back;
                    var baseB = radial * (outside - width * .57f) + Vector3.forward * back;
                    var tip = radial * inside + Vector3.forward * front;
                    Quad(baseA - across, baseA + across, tip + across * .22f, tip - across * .22f, ink);
                    Quad(baseB - across, tip - across * .22f, tip + across * .22f, baseB + across, Ink.Shell);
                    Quad(baseB - across, baseA - across, baseA + across, baseB + across, Ink.Heat);
                    Tri(baseB + across, baseA + across, tip + across * .22f, Ink.Key);
                    Tri(baseA - across, baseB - across, tip - across * .22f, Ink.Key);
                }
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Ink ink)
            {
                Tri(a, b, c, ink);
                Tri(a, c, d, ink);
            }

            private void Tri(Vector3 a, Vector3 b, Vector3 c, Ink ink)
            {
                var start = _positions.Count;
                _positions.Add(a); _positions.Add(b); _positions.Add(c);
                var mask = new Color32((byte)((int)ink * 85), 0, 0, 255);
                _ink.Add(mask); _ink.Add(mask); _ink.Add(mask);
                _indices.Add(start); _indices.Add(start + 1); _indices.Add(start + 2);
            }

            internal Mesh Bake(string name)
            {
                var result = new Mesh { name = name };
                result.SetVertices(_positions);
                result.SetColors(_ink);
                result.SetTriangles(_indices, 0);
                result.RecalculateNormals();
                result.UploadMeshData(true);
                return result;
            }
        }
    }
}
