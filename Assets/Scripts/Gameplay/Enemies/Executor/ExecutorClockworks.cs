using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Overtime
{
    // One 24-hour instrument, fitted around the existing magnetic envelope. Paint only the
    // columns guaranteed to survive this seed; nothing should float when the panels fall away.
    internal sealed class ExecutorClockworks : IDisposable
    {
        private static readonly int s_base = Shader.PropertyToID("_BaseColor");
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        private static readonly int s_baseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int s_smoothness = Shader.PropertyToID("_Smoothness");
        private readonly List<Mesh> _meshes = new(7);
        private Texture2D _calibrationFinish;
        private readonly Transform _hand;

        internal ExecutorClockworks(ExecutorArena arena)
        {
            FinishCalibrationFloor(arena);
            var frame = new Sheet();
            var trim = new Sheet();
            var ink = new Sheet();
            var lamps = new Sheet();
            var hand = new Sheet();
            var radius = arena.Radius;
            var height = arena.Height;
            var half = arena.WallWidth * .5f;
            for (var side = 0; side < ExecutorArena.Sides; side++)
            {
                var angle = arena.Angle(side);
                var normal = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                var right = new Vector3(normal.z, 0f, -normal.x);
                var span = right * half;
                var top = normal * (radius - .29f) + Vector3.up * (height - .66f);
                var edge = normal * (radius - .32f) + right * (half - .075f) + Vector3.up * (height * .5f);
                var lintel = normal * (radius - .27f) + Vector3.up * 5.025f;

                // Crown, seams, rib returns and minute index. All ribs share one batch.
                frame.Plate(top, span, Vector3.up * .52f);
                frame.Plate(edge, right * .097f, Vector3.up * (height * .5f - .15f));
                trim.Plate(edge + right * .041f - normal * .012f, right * .02f, Vector3.up * 6.72f);
                trim.Plate(edge - right * .094f + normal * .105f, right * .01f - normal * .11f, Vector3.up * 6.75f);
                frame.Plate(lintel, span, Vector3.up * .078f);
                trim.Plate(lintel - normal * .012f, span * .89f, Vector3.up * .016f);
                for (var i = 0; i < 10; i++)
                {
                    var tick = top - normal * .023f + span * ((i - 5) / 5f);
                    var major = i == 5;
                    var halfLength = major ? .32f : i == 0 ? .20f : .092f;
                    var bars = major && side % 2 == 0 ? lamps : ink;
                    bars.Plate(tick + Vector3.up * (halfLength - .32f), right * (major ? .075f : .025f), Vector3.up * halfLength);
                }

                if (side == 0 || side == ExecutorArena.Sides / 2)
                {
                    // Oversized airlock counters keep the two silhouettes distinct from across the chamber.
                    var center = normal * (radius - .05f) + Vector3.up * 10f;
                    frame.Plate(center, right * 2.38f, Vector3.up * 3.76f);
                    ink.Index(center - normal * .03f, right, Vector3.up, side, 3.12f);
                    for (var i = -3; i <= 3; i++)
                        lamps.Plate(center - normal * .04f + right * (i * .53f) - Vector3.up * 2.86f,
                            right * .18f - Vector3.up * .10f, Vector3.up * .054f);
                    continue;
                }

                // Aperture-shaped diamond breaks and signed wall locations double as a navigation key.
                if (!arena.WallPanels.IsContinuousColumn(side)) continue;
                var sign = normal * (radius - .265f) + right * .41f + Vector3.up * 2.97f;
                frame.Index(sign, right, Vector3.up, side, 2.05f);
                var spine = normal * (radius - .285f) + right * 2.08f;
                lamps.Plate(spine + Vector3.up * 7.30f, right * .041f, Vector3.up * 6.32f);
                frame.Plate(spine - right * .19f + Vector3.up * 7.30f, right * .068f, Vector3.up * 6.32f);
                for (var index = 0; index < 3; index++)
                {
                    var p = normal * (radius - .284f) + Vector3.up * (4.22f + index * 4.93f) + right * .08f;
                    for (var flank = -1; flank <= 1; flank += 2)
                        lamps.Plate(p + right * (flank * .42f), right * .425f - Vector3.up * (flank * .17f), Vector3.up * .056f);
                }
                // Outside the removable deck and roof tiles. Approach arrows point towards a continuous wall.
                var basePoint = normal * (radius - 3.65f);
                for (var signIndex = -1; signIndex <= 1; signIndex += 2)
                {
                    var point = basePoint + right * (.55f * signIndex);
                    var axis = right * .555f - normal * (.33f * signIndex);
                    lamps.Plate(point + Vector3.up * .049f, axis, normal * .084f);
                    lamps.Plate(point + Vector3.up * (height - .23f), -axis, normal * .084f);
                }
            }

            // Dual register. The second hand is the only moving batch; it reads encounter time,
            // not wall time, so that Override visibly winds it back and Recall does not.
            var pivot = Vector3.up * (height - .27f);
            for (var i = 0; i < 120; i++)
            {
                var angle = Mathf.PI * i / 60f;
                var axis = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                var right = new Vector3(axis.z, 0f, -axis.x);
                var hour = i % 10 == 0;
                var halfLength = hour ? .55f : i % 2 == 0 ? .23f : .125f;
                var stroke = right * (hour ? .102f : .038f);
                var marks = hour ? lamps : ink;
                marks.Plate(pivot + axis * (8.53f - halfLength), -stroke, axis * halfLength);
                marks.Plate(axis * (9.91f - halfLength) + Vector3.up * .043f, stroke, axis * halfLength);
                if (hour)
                {
                    var numeral = i == 0 ? 12 : i / 10;
                    // The observer is under this dial, so its horizontal axis is mirrored.
                    ink.Index(pivot + axis * 6.68f, -right, axis, 12 - i / 10, .84f);
                    frame.Index(axis * 7.98f + Vector3.up * .039f, right, axis, numeral, .89f);
                }
            }
            hand.Plate(pivot + Vector3.forward * 3.64f - Vector3.up * .055f, Vector3.left * .048f, Vector3.forward * 4.67f);
            hand.Plate(pivot + Vector3.forward * 7.36f - Vector3.up * .06f, Vector3.left * .115f, Vector3.forward * .63f);
            hand.Plate(pivot - Vector3.forward * 1.14f - Vector3.up * .06f, Vector3.left * .22f, Vector3.forward * .19f);

            var ceramic = arena.WallCladding.sharedMaterial;
            var glow = arena.AlertRails is { Length: > 0 } ? arena.AlertRails[0].sharedMaterial : ceramic;
            var parent = arena.Center;
            Mount(frame, parent, "EX-01 - recessed graphite", ceramic, new Color(.057f, .079f, .089f));
            Mount(trim, parent, "EX-01 - titanium trims", ceramic, new Color(.38f, .47f, .50f));
            Mount(ink, parent, "EX-01 - ivory indexes", glow, new Color(.91f, .88f, .79f), new Color(.28f, .27f, .236f));
            Mount(lamps, parent, "EX-01 - continuous route inlays", glow, new Color(.10f, .38f, .42f), new Color(.10f, .92f, 1.05f));
            _hand = Mount(hand, parent, "EX-01 - second hand", glow, new Color(.89f, .87f, .75f), new Color(1.3f, 1.27f, .99f));
        }

        // Planished steel under the existing dial. This is a material finish on the
        // live floor renderers, not a second floor, overlay, light or collision mesh.
        private void FinishCalibrationFloor(ExecutorArena arena)
        {
            var deck = arena.transform.Find("Architecture/Continuous gravity envelope/Deck");
            var tile = arena.transform.Find("Architecture/Porcelain, graphite and containment rails/Conductive Deck Tile");
            var finish = new MaterialPropertyBlock();
            Apply(deck, new Color(.49f, .52f, .55f), .37f);
            Apply(tile, new Color(.35f, .39f, .44f), .33f);

            // Coat every removable face identically. Its appearance must not reveal if
            // this seed will shed it. Warning/falling plates keep their own renderers.
            foreach (Transform child in arena.Center)
            {
                if (child.name != "Deck service panel" || !child.TryGetComponent<MeshRenderer>(out var cover)) continue;
                cover.GetPropertyBlock(finish);
                finish.SetColor(s_base, new Color(.52f, .55f, .57f));
                finish.SetFloat(s_smoothness, .37f);
                cover.SetPropertyBlock(finish);
            }

            void Apply(Transform surface, Color tone, float smoothness)
            {
                if (surface == null || !surface.TryGetComponent<MeshFilter>(out var filter) ||
                    !surface.TryGetComponent<MeshRenderer>(out var renderer) || filter.sharedMesh == null ||
                    !filter.sharedMesh.isReadable || renderer.sharedMaterial == null || !renderer.sharedMaterial.HasProperty(s_baseMap)) return;

                _calibrationFinish ??= CreateCalibrationFinish();
                var mesh = Object.Instantiate(filter.sharedMesh);
                mesh.name = filter.sharedMesh.name + " / calibration finish";
                _meshes.Add(mesh);
                var points = mesh.vertices;
                var uv = new Vector2[points.Length];
                var inChamber = arena.Center.worldToLocalMatrix * surface.localToWorldMatrix;
                var scale = .5f / arena.Radius;
                for (var index = 0; index < points.Length; index++)
                {
                    var p = inChamber.MultiplyPoint3x4(points[index]);
                    uv[index] = new Vector2(.5f + p.x * scale, .5f + p.z * scale);
                }
                mesh.uv = uv;
                // Both calibration meshes are small. Keep their live vertices
                // readable so the surface hazard can paint the actual steel and
                // its tile layer rather than just the exposed service covers.
                mesh.UploadMeshData(false);
                filter.sharedMesh = mesh;

                renderer.GetPropertyBlock(finish);
                finish.SetTexture(s_baseMap, _calibrationFinish);
                finish.SetFloat(s_smoothness, smoothness);
                finish.SetColor(s_base, tone);
                renderer.SetPropertyBlock(finish);
            }
        }

        private static Texture2D CreateCalibrationFinish()
        {
            const int size = 512;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                pixels[y * size + x] = CalibrationPigment(x, y, size);

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "EX-01 / planished neutral steel",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 4
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        internal static Color32 CalibrationPigment(int x, int y, int size)
        {
            var nx = (x + .5f) * (2f / size) - 1f;
            var ny = (y + .5f) * (2f / size) - 1f;
            var radius = Mathf.Sqrt(nx * nx + ny * ny);

            // Wide turning-tool bands blend softly into one another. The graphic hour
            // marks remain the only hard lines. Absent are arrowheads, red, and pulses.
            var polish = .5f + .5f * Mathf.Cos(radius * 33.3f + .21f * Mathf.Sin(nx * 11.6f - ny * 7.2f));
            var survey = (1f - Mathf.SmoothStep(0f, 1f, (radius - .59f) * 2.45f)) * 11f;
            var brush = .5f + .5f * Mathf.Sin(nx * 92f + .4f * Mathf.Sin(ny * 17f));
            var tooth = Grain(x, y) * 7f;
            var value = (byte)Mathf.Clamp(Mathf.RoundToInt(214f + survey + polish * 16f + brush * 4f + tooth), 214, 252);
            return new Color32(value, (byte)(value + 1), (byte)(value + 3), 255);
        }

        private static float Grain(int x, int y)
        {
            unchecked
            {
                var cell = (uint)x * 0x9E3779B9u + (uint)y * 0x85EBCA77u + 0xC2B2AE3Du;
                cell ^= cell >> 15;
                cell *= 0x7FEB352Du;
                return (cell >> 24) / 255f;
            }
        }


        internal void Present(in ExecutorBossController.Frame frame)
        {
            _hand.localRotation = Quaternion.AngleAxis(frame.Clock * -6f, Vector3.up);
        }

        private Transform Mount(Sheet sheet, Transform parent, string title, Material material, Color tint, Color emission = default)
        {
            var child = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(parent, false);
            var mesh = new Mesh { name = title };
            _meshes.Add(mesh);
            mesh.SetVertices(sheet.Positions);
            mesh.SetTriangles(sheet.Indices, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            child.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            var properties = new MaterialPropertyBlock();
            properties.SetColor(s_base, tint);
            properties.SetColor(s_emission, emission);
            renderer.SetPropertyBlock(properties);
            return child.transform;
        }

        public void Dispose()
        {
            foreach (var mesh in _meshes) Object.Destroy(mesh);
            if (_calibrationFinish != null) Object.Destroy(_calibrationFinish);
        }

        // Stencilled seven-segment alphabet. Clock and signage are world-space faces, not a second UI.
        private sealed class Sheet
        {
            private static readonly int[] s_digits = { 0x3f, 0x06, 0x5b, 0x4f, 0x66, 0x6d, 0x7d, 0x07, 0x7f, 0x6f };
            internal readonly List<Vector3> Positions = new();
            internal readonly List<int> Indices = new();

            internal void Plate(Vector3 center, Vector3 right, Vector3 up)
            {
                var start = Positions.Count;
                Positions.Add(center - right - up);
                Positions.Add(center - right + up);
                Positions.Add(center + right + up);
                Positions.Add(center + right - up);
                Indices.Add(start); Indices.Add(start + 1); Indices.Add(start + 2);
                Indices.Add(start); Indices.Add(start + 2); Indices.Add(start + 3);
            }

            internal void Index(Vector3 center, Vector3 right, Vector3 up, int number, float height)
            {
                right *= height;
                up *= height;
                Digit(center - right * .305f, right, up, number / 10);
                Digit(center + right * .305f, right, up, number % 10);
            }

            private void Digit(Vector3 center, Vector3 right, Vector3 up, int digit)
            {
                var mask = s_digits[digit];
                if ((mask & 1) != 0) Plate(center + up * .45f, right * .247f, up * .05f);
                if ((mask & 2) != 0) Plate(center + right * .197f + up * .225f, right * .05f, up * .162f);
                if ((mask & 4) != 0) Plate(center + right * .197f - up * .225f, right * .05f, up * .162f);
                if ((mask & 8) != 0) Plate(center - up * .45f, right * .247f, up * .05f);
                if ((mask & 16) != 0) Plate(center - right * .197f - up * .225f, right * .05f, up * .162f);
                if ((mask & 32) != 0) Plate(center - right * .197f + up * .225f, right * .05f, up * .162f);
                if ((mask & 64) != 0) Plate(center, right * .247f, up * .05f);
            }
        }
    }
}
