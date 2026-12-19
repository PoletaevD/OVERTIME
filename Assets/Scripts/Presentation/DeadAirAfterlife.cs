using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    // One static shell liner, projected in Blender from the south approach. The sign never follows
    // the camera. The FBX occupies R19.004..19.025, behind the walk surface and all danger paint.
    internal sealed class DeadAirAfterlife : MonoBehaviour
    {
        internal const string Asset = "DeadAir/DeadAirAfterlife";
        private const float Bore = 19f;
        private Texture2D _film;
        private Material _ink;

        internal static void Attach(Transform anchor, float radius, bool showBroadcastCells = false)
        {
            if (anchor == null || !Mathf.Approximately(radius, Bore)) return;
            var model = Resources.Load<GameObject>(Asset);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (model == null || shader == null || !shader.isSupported ||
                !TrySurvey(model, out var registration, out var mirror)) return;

            var seat = new GameObject("AFTERLIFE / acoustic liner").transform;
            seat.SetParent(anchor, false);
            if (mirror) seat.localScale = new Vector3(-1f, 1f, 1f);
            var art = Instantiate(model, seat, false).transform;
            art.localRotation = registration * art.localRotation;
            var owner = seat.gameObject.AddComponent<DeadAirAfterlife>();
            owner._film = MakeFilm();
            owner._ink = new Material(shader)
            {
                name = "AFTERLIFE / lacquer and glass",
                globalIlluminationFlags = MaterialGlobalIlluminationFlags.None
            };
            owner._ink.SetTexture("_BaseMap", owner._film);
            foreach (var draw in art.GetComponentsInChildren<MeshRenderer>(true))
            {
                draw.shadowCastingMode = ShadowCastingMode.Off;
                draw.receiveShadows = false;
                draw.lightProbeUsage = LightProbeUsage.Off;
                draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
                draw.sharedMaterial = owner._ink;
            }
            owner.BindGlass(anchor, art, shader, showBroadcastCells);
        }

        // FBX import can apply a root rotation or change handedness. Reject rescaling, shifted pivots,
        // truncated geometry or accidental physics: the unmodified venue remains fully playable.
        internal static bool TrySurvey(GameObject model, out Quaternion registration, out bool mirror)
        {
            registration = Quaternion.identity;
            mirror = false;
            if (model == null || model.GetComponentInChildren<Collider>(true) != null ||
                model.GetComponentInChildren<Light>(true) != null) return false;
            var meshes = model.GetComponentsInChildren<MeshFilter>(true);
            if (meshes.Length != 3) return false;
            foreach (var filter in meshes)
                if (filter.sharedMesh == null || filter.sharedMesh.subMeshCount != 1 ||
                    !filter.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord0) ||
                    !filter.TryGetComponent<MeshRenderer>(out _)) return false;

            var nodes = model.GetComponentsInChildren<Transform>(true);
            Transform Find(string key)
            {
                foreach (var node in nodes)
                    if (node.name == key) return node;
                return null;
            }

            var origin = Find("AfterlifeOrigin");
            var north = Find("AfterlifeNorth");
            var stage = Find("AfterlifeStage");
            var side = Find("AfterlifeSync");
            var eyes = Find("AfterlifeEyes");
            var jaw = Find("AfterlifeJaw");
            var notch = Find("AfterlifeNotch");
            if (origin == null || north == null || stage == null || side == null ||
                eyes == null || jaw == null || notch == null || origin.position.sqrMagnitude > .000001f) return false;
            if (!TryBasis(stage.position, north.position, side.position, out registration, out mirror)) return false;
            var eyeAt = registration * eyes.position;
            var jawAt = registration * jaw.position;
            var keyAt = registration * notch.position;
            return eyeAt.z > 14f && eyeAt.y < -10f && jawAt.y < eyeAt.y && keyAt.y > eyeAt.y &&
                (mirror ? -keyAt.x : keyAt.x) > .3f;
        }

        internal static bool TryBasis(Vector3 stage, Vector3 north, Vector3 side, out Quaternion turn, out bool mirror)
        {
            turn = Quaternion.identity;
            mirror = false;
            if (Mathf.Abs(stage.magnitude - Bore) > .001f || Mathf.Abs(north.magnitude - Bore) > .001f ||
                Mathf.Abs(side.magnitude - Bore) > .001f || Mathf.Abs(Vector3.Dot(stage, north)) > .01f) return false;
            turn = Quaternion.Inverse(Quaternion.LookRotation(stage, north));
            var right = turn * side;
            mirror = right.x < 0f;
            return right.y * right.y + right.z * right.z < .000001f;
        }

        // U interpolates the baked bevel/filament highlight. V addresses the commissioned kit's
        // seven material slots + trim. The quieter second bank keeps the peripheral rails subordinate.
        // One opaque, depth-tested URP material; no glow pass, lights, transparent sorting or updates.
        private static Texture2D MakeFilm()
        {
            var film = new Texture2D(2, 16, TextureFormat.RGBAHalf, mipChain: false, linear: true)
            {
                name = "AFTERLIFE / bent glass gradient",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0
            };
            var palette = new Color[32];
            void Row(int index, Color low, Color high, float background)
            {
                var j = index * 2;
                palette[j] = low;
                palette[j + 1] = high;
                palette[j + 16] = low * background;
                palette[j + 17] = high * background;
            }

            // Linear, not sRGB. Saturation is intentional; the game does not require bloom to read this.
            Row(0, new Color(.008f, .009f, .023f), new Color(.041f, .037f, .087f), 1.17f);
            Row(1, new Color(.020f, .025f, .058f), new Color(.109f, .135f, .220f), .93f);
            Row(2, new Color(.056f, .066f, .112f), new Color(.39f, .46f, .65f), .78f);
            Row(3, new Color(.64f, .011f, .287f), new Color(1.69f, .155f, .78f), .37f);
            Row(4, new Color(.214f, .025f, .69f), new Color(.662f, .238f, 1.71f), .44f);
            Row(5, new Color(.073f, .224f, .68f), new Color(.417f, .836f, 1.62f), .38f);
            Row(6, new Color(.048f, .009f, .108f), new Color(.252f, .024f, .42f), .54f);
            Row(7, new Color(.057f, .063f, .115f), new Color(.14f, .17f, .31f), .82f);
            film.SetPixels(palette);
            film.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return film;
        }

        private static readonly int s_nightInk = Shader.PropertyToID("_NightInk");
        private static readonly int s_base = Shader.PropertyToID("_BaseColor");
        private static readonly int s_expression = Shader.PropertyToID("_Expression");
        private Material _portrait, _counter;
        private Texture2D _console;
        private Vector4 _lastExpression;

        private void BindGlass(Transform anchor, Transform art, Shader unlit, bool showBroadcastCells)
        {
            var dynamicGlass = Resources.Load<Shader>("DeadAir/DA_AfterlifeExpression");
            if (dynamicGlass != null && dynamicGlass.isSupported)
            {
                foreach (var draw in art.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (draw.name != "AfterlifeSkull") continue;
                    _portrait = new Material(dynamicGlass) { name = "AFTERLIFE / expressive glass" };
                    _portrait.SetTexture("_BaseMap", _film);
                    var toBowl = anchor.worldToLocalMatrix * draw.transform.localToWorldMatrix;
                    _portrait.SetMatrix("_ToBowl", toBowl);
                    _portrait.SetMatrix("_FromBowl", toBowl.inverse);
                    draw.sharedMaterial = _portrait;
                    Present(DeadAirPhase.Carrier, 0d, true, 0f, default);
                    break;
                }
            }

            // The six RigGlass panels are optional scenery, not part of this skull, its
            // face logic, the main stage instrument, the DJ, or any of the cue paths.
            if (!showBroadcastCells) return;

            // Match the native Venue38 FBX by three shared, surveyed control points, never via
            // an assumed centre/scale or the player camera. Closed aperture fallback has no rig.
            var house = Resources.Load<GameObject>("DeadAir/DeadAirBoothRig");
            if (house == null || house.GetComponentInChildren<Collider>(true) != null ||
                house.GetComponentInChildren<Light>(true) != null) return;
            var pole = Landmark(anchor, "IngressPole");
            var mouth = Landmark(anchor, "IngressStart");
            var corner = Landmark(anchor, "AcousticGallery_01_OptionalLight");
            if (pole == null || mouth == null || corner == null) return;

            var rig = Instantiate(house, anchor, false).transform;
            var sourcePole = Landmark(rig, "RigPole");
            var sourceMouth = Landmark(rig, "RigMouth");
            var sourceCorner = Landmark(rig, "RigFirstBay");
            var cells = rig.GetComponentsInChildren<MeshRenderer>(true);
            if (sourcePole != null && sourceMouth != null && sourceCorner != null)
            {
                var wanted = Quaternion.LookRotation(mouth.position - pole.position, anchor.position - pole.position);
                var authored = Quaternion.LookRotation(sourceMouth.position - sourcePole.position, anchor.position - sourcePole.position);
                rig.rotation = wanted * Quaternion.Inverse(authored) * rig.rotation;
            }
            if (cells.Length != 6 || !Matches(pole, sourcePole) || !Matches(mouth, sourceMouth) || !Matches(corner, sourceCorner))
            {
                rig.gameObject.SetActive(false);
                Destroy(rig.gameObject);
                return;
            }

            _console = MakeConsoleFilm();
            _counter = new Material(unlit) { name = "AFTERLIFE / sapphire sound towers",
                globalIlluminationFlags = MaterialGlobalIlluminationFlags.None };
            _counter.SetTexture("_BaseMap", _console);
            foreach (var draw in cells)
            {
                draw.shadowCastingMode = ShadowCastingMode.Off;
                draw.receiveShadows = false;
                draw.lightProbeUsage = LightProbeUsage.Off;
                draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
                draw.sharedMaterial = _counter;
            }
        }

        private static Transform Landmark(Transform root, string key)
        {
            foreach (var item in root.GetComponentsInChildren<Transform>(true))
                if (item.name == key) return item;
            return null;
        }

        private static bool Matches(Transform a, Transform b) =>
            a != null && b != null && (a.position - b.position).sqrMagnitude < .000009f;

        // Surfaces remain in place. Only the small bent glass branches articulate.
        // Slow four-beat expressions are a pure function of the existing transport, including rewinds.
        internal static Vector4 Expression(DeadAirPhase phase, double seconds, bool reduced, float bridge, DeadAirPhase incoming)
        {
            Vector4 Pose(DeadAirPhase p, double at)
            {
                var beats = System.Math.Max(0d, at) / DeadAirBeatGrid.SecondsPerBeat(p);
                var hold = reduced ? 0f : (float)System.Math.Sin(beats * System.Math.PI * .5d);
                var accent = reduced ? 0f : Mathf.Pow(Mathf.Max(0f, -hold), 4f);
                return p switch
                {
                    DeadAirPhase.Blackout => new Vector4(.04f, .62f + .12f * hold, -.09f, .72f),
                    DeadAirPhase.Reprise => new Vector4(-.18f, .20f + .20f * accent, 1.09f + .13f * hold, 1.035f),
                    _ => new Vector4(.50f + .16f * hold, .08f + .15f * accent, .59f + .10f * hold, .18f)
                };
            }

            var here = Pose(phase, seconds);
            if (incoming <= phase || incoming > DeadAirPhase.Reprise) return here;
            return Vector4.Lerp(here, Pose(incoming, 0d), Mathf.SmoothStep(0f, 1f, bridge));
        }

        internal void Present(DeadAirPhase phase, double seconds, bool reduced, float bridge, DeadAirPhase incoming)
        {
            if (_portrait == null) return;
            var next = Expression(phase, seconds, reduced, bridge, incoming);
            if ((_lastExpression - next).sqrMagnitude < .0000001f) return;
            _portrait.SetVector(s_expression, next);
            _lastExpression = next;
        }

        internal void MixNight(in DeadAirNightclub.Look look)
        {
            // Filament glass is the landmark, not a room light or a cue indicator.
            if (_portrait != null)
            {
                var portraitTint = look.Key * (.65f * look.Themes.x + .51f * look.Themes.z) +
                    (new Color(.82f,.24f,.29f)*look.Themes.y*.45f);
                _portrait.SetVector(s_nightInk,new Vector4(portraitTint.r,portraitTint.g,portraitTint.b,1f));
            }
            _ink?.SetColor(s_base,new Color(.36f,.42f,.56f));
            _counter?.SetColor(s_base,new Color(.28f,.33f,.49f));
        }

        private static Texture2D MakeConsoleFilm()
        {
            var film = new Texture2D(2, 8, TextureFormat.RGBAHalf, mipChain: false, linear: true)
            {
                name = "AFTERLIFE / studio rack anodising",
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0
            };
            film.SetPixels(new Color[]
            {
                new(.007f,.010f,.024f), new(.035f,.044f,.076f),
                new(.020f,.028f,.052f), new(.116f,.139f,.208f),
                new(.060f,.075f,.105f), new(.277f,.322f,.44f),
                new(.019f,.044f,.29f), new(.043f,.235f,1.56f),
                new(.120f,.027f,.41f), new(.56f,.103f,1.48f),
                new(.04f,.111f,.52f), new(.18f,.408f,1.56f),
                new(.014f,.016f,.06f), new(.052f,.09f,.221f),
                new(.045f,.031f,.13f), new(.136f,.071f,.28f)
            });
            film.Apply(false, true);
            return film;
        }


        private void OnDestroy()
        {
            if (_portrait != null) Destroy(_portrait);
            if (_counter != null) Destroy(_counter);
            if (_console != null) Destroy(_console);
            if (_ink != null) Destroy(_ink);
            if (_film != null) Destroy(_film);
        }
    }
}
