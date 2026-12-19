using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // Real Act II rooms coarsen into Sub-Basement as the campaign progresses. The
    // individual room lays this palette onto its own architecture, never the camera.
    [DisallowMultipleComponent]
    internal sealed class AnnexNightLighting : MonoBehaviour
    {
        private static readonly int s_night = Shader.PropertyToID("_AnnexNight");
        private static readonly int s_modelToLintel = Shader.PropertyToID("_ModelToLintel");
        private static readonly int s_ink = Shader.PropertyToID("_Ink");
        private static readonly int s_color = Shader.PropertyToID("_BaseColor");
        private static readonly int s_legacyColor = Shader.PropertyToID("_Color");
        internal static readonly Color CombatKey = new(.67f, .82f, .96f);
        internal static readonly Color PerimeterKey = new(.16f, .52f, 1f);
        internal static readonly Color EndKey = new(.22f, .60f, .86f);
        internal const string LintelName = "AFTERLIFE / transfer lintel";
        private RoomRuntime _room;
        private RoutePassage _passage;
        private Material _ink;
        private MeshRenderer _skull;
        private float _roof;
        private float _length;
        private float _opacity;
        internal float Mood { get; private set; }
        internal float Opacity => _opacity;
        internal MeshRenderer Skull => _skull;

        internal static float Progress(RoutePlan plan, int index, RouteNode selected)
        {
            var rank = AnnexBroadcast.Rank(plan, index, selected, out var rooms);
            return rank < 0 ? -1f : rank / (float)Mathf.Max(1, rooms - 1);
        }

        internal static float Grade(float progress) => Mathf.Lerp(.065f, 1f, Mathf.SmoothStep(0f, 1f, progress));

        internal static void Install(RoomRuntime room, Material structure, float length, float roof, float progress)
        {
            // The hall owns the material instance and its original lifecycle.
            var night = room.gameObject.AddComponent<AnnexNightLighting>();
            night._room = room;
            night._length = length;
            night._roof = roof;
            night.Mood = Grade(progress);
            structure.SetFloat(s_night, night.Mood);
        }

        internal void TunePrefabBounce()
        {
            // Only the two original architecture fixtures. Target/attack and pickup lights
            // are authored outside this pass. The task light stays neutral for silhouette contrast.
            foreach (var light in _room.GetComponentsInChildren<Light>(true))
            {
                if (light.name == "Bounce Lighting")
                {
                    light.intensity *= Mathf.Lerp(1f, .65f, Mood);
                    light.color = Color.Lerp(light.color, CombatKey, Mood * .55f);
                }
                else if (light.name == "Transfer Lighting")
                {
                    light.intensity *= Mathf.Lerp(1f, .72f, Mood);
                    light.color = Color.Lerp(light.color, EndKey, Mood * .55f);
                }
            }
        }

        internal void OpenPassage(RoutePassage passage)
        {
            if (_passage != null || passage == null) return;
            _passage = passage;
            // Each room has one real transfer throat, then the path forks. The glass sits
            // over that common aperture, not on reward/selectable panels or false doors.
            TintCorridor(passage.transform);
            InstallLintel();
        }

        private void TintCorridor(Transform passage)
        {
            var paint = new MaterialPropertyBlock();
            foreach (var draw in passage.GetComponentsInChildren<MeshRenderer>())
            {
                if (draw.name is not ("Transfer Deck" or "Transfer Ceiling" or "Transfer Bulkhead")) continue;
                var m = draw.sharedMaterial;
                if (m == null) continue;
                int property = m.HasProperty(s_color) ? s_color : s_legacyColor;
                if (!m.HasProperty(property)) continue;
                var current = m.GetColor(property);
                var luma = current.r * .2126f + current.g * .7152f + current.b * .0722f;
                var graphite = new Color(.36f * luma + .023f, .56f * luma + .034f, .74f * luma + .046f, current.a);
                draw.GetPropertyBlock(paint);
                paint.SetColor(property, Color.Lerp(current, graphite, .78f * Mood));
                draw.SetPropertyBlock(paint);
            }
        }

        private void InstallLintel()
        {
            var model = Resources.Load<GameObject>(DeadAirAfterlife.Asset);
            var shader = Resources.Load<Shader>("Annex Night Sigil");
            if (shader == null || !shader.isSupported ||
                !DeadAirAfterlife.TrySurvey(model, out var registered, out var mirror)) return;

            MeshFilter original = null;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                if (f.name == "AfterlifeSkull") { original = f; break; }
            if (original == null) return;
            var mesh = original.sharedMesh;
            var orientation = Matrix4x4.Scale(new Vector3(mirror ? -1f : 1f, 1f, 1f)) *
                Matrix4x4.Rotate(registered) * original.transform.localToWorldMatrix;

            // Keep the original non-readable FBX geometry and UVs intact. Re-seat the
            // native shape in local lintel space and compress its depth, not its silhouette.
            var b = mesh.bounds;
            var authored = new Bounds(orientation.MultiplyPoint3x4(b.center), Vector3.zero);
            for (var corner = 0; corner < 8; corner++)
            {
                var ax = (corner & 1) != 0 ? b.extents.x : -b.extents.x;
                var ay = (corner & 2) != 0 ? b.extents.y : -b.extents.y;
                var az = (corner & 4) != 0 ? b.extents.z : -b.extents.z;
                authored.Encapsulate(orientation.MultiplyPoint3x4(b.center + new Vector3(ax, ay, az)));
            }

            var opening = _room.SocketOpening;
            var exitLocal = transform.InverseTransformPoint(_room.Exit.position);
            if (authored.size.x < .1f || authored.size.y < .1f ||
                !TryLintelFit(opening, _roof, exitLocal.x, authored.size.x / authored.size.y, out var panel)) return;
            var width = panel.width;
            var height = panel.height;
            var scale = height / authored.size.y;
            var fit = Matrix4x4.Scale(new Vector3(scale, scale, Mathf.Min(.06f, .16f / Mathf.Max(.1f, authored.size.z))));
            var exit = _room.Exit;
            var seat = new GameObject(LintelName);
            seat.transform.SetParent(transform, false);
            var seatPosition = new Vector3(panel.center.x, panel.center.y, _length - .69f);
            seat.transform.localPosition = seatPosition;
            seat.transform.rotation = exit.rotation;
            seat.AddComponent<MeshFilter>().sharedMesh = mesh;
            _skull = seat.AddComponent<MeshRenderer>();
            _skull.localBounds = new Bounds(Vector3.zero, new Vector3(width + .05f, height + .05f, .20f));
            _skull.shadowCastingMode = ShadowCastingMode.Off;
            _skull.receiveShadows = false;
            _skull.lightProbeUsage = LightProbeUsage.Off;
            _skull.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _ink = new Material(shader) { name = "AFTERLIFE / cyan lintel glass" };
            _ink.SetMatrix(s_modelToLintel, fit * Matrix4x4.Translate(-authored.center) * orientation);
            _ink.SetFloat(s_ink, 0f);
            _skull.sharedMaterial = _ink;
            _skull.enabled = false;
        }

        // Follows the outside of the existing clock ring, not an arbitrary offset from
        // the door centre. The corner remains part of the transfer opening in every hall.
        internal static bool TryLintelFit(Vector2 opening, float roof, float exitX, float aspect, out Rect panel)
        {
            panel = default;
            var bottom = opening.y + .51f;  // clear the 3.995 m TRANSFER face
            var clockY = roof * .5f + 1.93f;
            var clockRadius = Mathf.Min((roof - 4.1f) * .49f, 2.3f);
            var side = exitX < 0f ? -1f : 1f;
            var outer = opening.x * .5f - .095f;
            for (var height = Mathf.Min(.66f, .83f / aspect); height >= .34f; height -= .014f)
            {
                var width = height * aspect;
                var centerX = exitX + side * (outer - width * .5f);
                // Near edge conservatively projected onto the front face of the clock.
                // Keep clearance off-centre as well as straight down the transfer aisle.
                var near = Mathf.Max(0f, (Mathf.Abs(centerX) - width * .5f) * .93f - .16f);
                var ringBottom = clockY - Mathf.Sqrt(Mathf.Max(0f, clockRadius * clockRadius - near * near));
                if (bottom + height + .105f > ringBottom) continue;
                panel = new Rect(centerX - width * .5f, bottom, width, height);
                return true;
            }
            return false;
        }

        private void LateUpdate()
        {
            if (_skull == null || _passage == null) return;
            // Monotonic, static geometry even with Reduced Motion. Only fade; never scroll,
            // animate the portrait or pulse with the encounter's tempo.
            var target = Mathf.Lerp(.38f, .91f, Mood);
            if (_opacity >= target) return;
            _opacity = Mathf.MoveTowards(_opacity, target, Time.unscaledDeltaTime * .68f);
            _ink.SetFloat(s_ink, Mathf.SmoothStep(0f, target, _opacity / target));
            _skull.enabled = _opacity > .006f;
        }

        private void OnDestroy()
        {
            if (_ink != null) Destroy(_ink);
        }
    }
}
