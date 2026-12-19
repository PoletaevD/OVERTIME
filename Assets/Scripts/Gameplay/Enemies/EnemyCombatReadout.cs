using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed class EnemyCombatReadout
    {
        private static readonly int s_mode = Shader.PropertyToID("_Mode");
        private static readonly int s_readout = Shader.PropertyToID("_Readout");
        private static readonly int s_signal = Shader.PropertyToID("_Signal");
        private static Material s_material;
        private static Mesh s_card;
        private static Mesh s_bubble;
        private static Camera s_camera;

        private readonly Transform _owner;
        private readonly Collider _body;
        private readonly MaterialPropertyBlock _properties = new();
        private MeshRenderer _bar;
        private MeshRenderer _shell;

        internal EnemyCombatReadout(Transform owner, Collider body)
        {
            _owner = owner;
            _body = body;
        }

        internal void Hide()
        {
            if (_bar != null)
            {
                _bar.enabled = false;
            }

            if (_shell != null)
            {
                _shell.enabled = false;
            }
        }

        internal void Draw(float health, float delayed, float shield, float opacity, float impact, bool blocked, float time, bool reducedMotion)
        {
            if (s_material == null)
            {
                var shader = Resources.Load<Shader>("MERIDIAN Enemy Readout");
                if (shader == null)
                {
                    return;
                }

                s_material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }

            var showShell = shield > 0f || impact > 0f && blocked;
            if (showShell && _shell == null)
            {
                s_bubble ??= CreateBubble();
                _shell = CreateRenderer("Ablative lattice", s_bubble);
            }

            if (_shell != null)
            {
                _shell.enabled = showShell;
                if (showShell)
                {
                    PlaceShell(shield, impact, blocked, reducedMotion);
                    _properties.SetFloat(s_mode, 1f);
                    _properties.SetVector(s_readout, new Vector4(health, delayed, shield, 1f));
                    _properties.SetVector(s_signal, new Vector4(impact, blocked ? 1f : 0f, time, reducedMotion ? 0f : 1f));
                    _shell.SetPropertyBlock(_properties);
                }
            }

            if (opacity <= 0f)
            {
                if (_bar != null)
                {
                    _bar.enabled = false;
                }

                return;
            }

            if (s_camera == null || !s_camera.isActiveAndEnabled)
            {
                s_camera = Camera.main;
            }

            if (_bar == null)
            {
                s_card ??= CreateCard();
                _bar = CreateRenderer("Contact health", s_card);
            }

            if (s_camera == null)
            {
                _bar.enabled = false;
                return;
            }

            _bar.enabled = true;
            var bounds = _body.bounds;
            var cameraFrame = s_camera.transform;
            var up = cameraFrame.up;
            var support = Mathf.Abs(up.x) * bounds.extents.x + Mathf.Abs(up.y) * bounds.extents.y + Mathf.Abs(up.z) * bounds.extents.z;
            var depth = Mathf.Max(0f, Vector3.Dot(bounds.center - cameraFrame.position, cameraFrame.forward));
            var width = Mathf.Clamp(.68f + .043f * depth, .75f, 1.55f);
            var position = bounds.center + up * (support + .16f + .043f * width);
            var marker = _bar.transform;
            marker.SetPositionAndRotation(position, cameraFrame.rotation);
            var parent = _owner.lossyScale;
            marker.localScale = new Vector3(width / parent.x, .135f * width / parent.y, 1f / parent.z);
            _properties.SetFloat(s_mode, 0f);
            _properties.SetVector(s_readout, new Vector4(health, delayed, shield, opacity));
            _properties.SetVector(s_signal, new Vector4(impact, blocked ? 1f : 0f, time, reducedMotion ? 0f : 1f));
            _bar.SetPropertyBlock(_properties);
        }

        private void PlaceShell(float shield, float impact, bool blocked, bool reducedMotion)
        {
            var shell = _shell.transform;
            var expand = shield <= 0f && blocked && !reducedMotion ? 1f + .18f * (1f - impact) : 1f;
            if (_body is BoxCollider box && box.transform == _owner)
            {
                shell.localPosition = box.center;
                shell.localScale = (box.size + new Vector3(.35f, .29f, .35f)) * expand;
            }
            else
            {
                shell.position = _body.bounds.center;
                var parent = _owner.lossyScale;
                var size = _body.bounds.size;
                shell.localScale = new Vector3(size.x / parent.x + .28f, size.y / parent.y + .28f, size.z / parent.z + .28f) * expand;
            }
        }

        private MeshRenderer CreateRenderer(string label, Mesh mesh)
        {
            var visual = new GameObject(label) { layer = _owner.gameObject.layer };
            visual.transform.SetParent(_owner, false);
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = s_material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return renderer;
        }

        private static Mesh CreateCard()
        {
            var mesh = new Mesh { name = "Enemy readout card", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f) };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static Mesh CreateBubble()
        {
            const int around = 24;
            const int tall = 16;
            var vertices = new Vector3[(around + 1) * (tall + 1)];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var tris = new int[around * tall * 6];
            var write = 0;
            for (var y = 0; y <= tall; y++)
            {
                var v = y / (float)tall;
                var latitude = (v - .5f) * Mathf.PI;
                for (var x = 0; x <= around; x++)
                {
                    var u = x / (float)around;
                    var angle = u * Mathf.PI * 2f;
                    var normal = new Vector3(Mathf.Cos(angle) * Mathf.Cos(latitude), Mathf.Sin(latitude), Mathf.Sin(angle) * Mathf.Cos(latitude));
                    var at = y * (around + 1) + x;
                    normals[at] = normal;
                    vertices[at] = normal * .5f;
                    uv[at] = new Vector2(u, v);
                    if (y == tall || x == around)
                    {
                        continue;
                    }

                    tris[write++] = at;
                    tris[write++] = at + around + 1;
                    tris[write++] = at + 1;
                    tris[write++] = at + 1;
                    tris[write++] = at + around + 1;
                    tris[write++] = at + around + 2;
                }
            }

            var mesh = new Mesh { name = "Enemy ablative shell", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = tris;
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
