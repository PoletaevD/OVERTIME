using UnityEngine;

namespace Overtime
{
    // Surface-integrated glass meters. Uses only song-clock samples from the existing transport;
    // no collider, lighting spill, camera effect, hit cue, extra display, particle, or timing change.
    internal sealed class DeadAirBossInsets
    {
        private const int MeterCount = 7;
        private static readonly int s_emissionColor = Shader.PropertyToID("_EmissionColor");
        private readonly MaterialPropertyBlock _ink = new();
        private readonly Renderer[] _meters = new Renderer[MeterCount];
        private Renderer _browL;
        private Renderer _browR;

        internal static DeadAirBossInsets Attach(GameObject machine)
        {
            var art = Resources.Load<GameObject>("DeadAir/DeadAirBossInsets");
            if (art == null || machine == null) return null;
            var model = machine.transform;
            var body = Find(model, "BodyRoot");
            var deck = Find(model, "Deck_L");
            var platter = Find(model, "Turntable_L");
            var frontAnchor = Find(model, "FrontAnchor");
            var target = Find(model, "BeatTarget");
            if (body == null || deck == null || platter == null || frontAnchor == null || target == null)
                return null;  // Optional retrofit; don't risk a drifting plate on unrelated old art.
            var retrowave = Object.Instantiate(art, body, false);
            var artRoot = retrowave.transform;
            var origin = Find(artRoot, "InsetBasisOrigin");
            var up = Find(artRoot, "InsetBasisUp");
            var front = Find(artRoot, "InsetBasisFront");
            if (origin == null || up == null || front == null ||
                !TryBasis(platter.position - deck.position, frontAnchor.position - target.position, out var actual) ||
                !TryBasis(up.position - origin.position, front.position - origin.position, out var authored))
            {
                retrowave.SetActive(false);
                Object.Destroy(retrowave);
                return null;
            }
            artRoot.rotation = actual * Quaternion.Inverse(authored) * artRoot.rotation;
            artRoot.position += body.position - origin.position;
            foreach (var solid in retrowave.GetComponentsInChildren<Collider>(true)) solid.enabled = false;
            DeadAirMaterials.Apply(retrowave);
            var package = new DeadAirBossInsets
            {
                _browL = Bind(artRoot, "BrowLens_L"),
                _browR = Bind(artRoot, "BrowLens_R")
            };
            for (var i = 0; i < MeterCount; ++i) package._meters[i] = Bind(artRoot, "MixerLens_0" + (i + 1));
            package.Present(DeadAirPhase.Carrier, 0d, 0f, false);
            return package;
        }

        private static Renderer Bind(Transform root, string name)
        {
            var node = Find(root, name);
            if (node == null || !node.TryGetComponent<Renderer>(out var draw)) return null;
            // DeadAirMaterials made these local owned URP materials; shared imported assets stay pristine.
            foreach (var surface in draw.sharedMaterials)
                if (surface != null && surface.HasProperty(s_emissionColor))
                {
                    surface.EnableKeyword("_EMISSION");
                    surface.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
            return draw;
        }

        internal void Present(DeadAirPhase phase, double phaseSeconds, float beatPosition, bool reduced,
            float bridge = 0f, DeadAirPhase incoming = default)
        {
            var mix = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(bridge));
            var changing = incoming > phase && incoming is DeadAirPhase.Blackout or DeadAirPhase.Reprise;
            var left = LineTint(phase, left: true);
            var right = LineTint(phase, left: false);
            if (changing)
            {
                left = Color.Lerp(left, LineTint(incoming, left: true), mix);
                right = Color.Lerp(right, LineTint(incoming, left: false), mix);
            }

            var movement = reduced ? 0f : OrnamentGain(phaseSeconds, beatPosition, -.28f);
            Paint(_browL, left * (.70f + .11f * movement));
            Paint(_browR, right * (.68f + .13f * movement));
            for (var i = 0; i < _meters.Length; ++i)
            {
                var shade = MeterTint(i);
                var envelope = reduced ? 0f : OrnamentGain(phaseSeconds, beatPosition, i * .73f);
                Paint(_meters[i], shade * (.56f + .23f * envelope));
            }
        }

        internal void PresentNight(in DeadAirNightclub.Look look)
        {
            // The cabinet emissives hold their pattern instead of joining the theatre beat.
            var left = Color.Lerp(new Color(.14f,.38f,.76f),look.Key,.49f);
            var right = Color.Lerp(new Color(.44f,.24f,.52f),look.Echo,.54f);
            Paint(_browL,left*.98f);
            Paint(_browR,right*.86f);
            for (var i=0;i<_meters.Length;++i)
                Paint(_meters[i],Color.Lerp(MeterTint(i),left,.34f)*.78f);
        }

        // Continuous across the seam of a beat, intentionally too gentle to imitate the combat timing cue.
        internal static float OrnamentGain(double seconds, float beat, float offset)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || float.IsNaN(beat) || float.IsInfinity(beat))
                return .5f;
            var barByBar = .5f + .5f * Mathf.Cos((float)(seconds % (12d * System.Math.PI)) * .833333f + offset);
            var smoothBeat = .5f + .5f * Mathf.Cos(Mathf.Repeat(beat, 1f) * 2f * Mathf.PI + offset);
            return .68f * barByBar + .32f * smoothBeat;
        }

        private static Color LineTint(DeadAirPhase phase, bool left) => phase switch
        {
            DeadAirPhase.Blackout => left ? new Color(.53f, .29f, .55f) : new Color(.69f, .34f, .43f),
            DeadAirPhase.Reprise => left ? new Color(.45f, .24f, .73f) : new Color(.72f, .34f, .64f),
            _ => left ? new Color(.46f, .25f, .63f) : new Color(.68f, .30f, .48f)
        };

        private static Color MeterTint(int index) => index switch
        {
            0 or 1 or 4 => new Color(.46f, .23f, .69f),
            2 or 3 => new Color(.68f, .26f, .51f),
            _ => new Color(.72f, .43f, .23f)
        };

        private void Paint(Renderer target, Color color)
        {
            if (target == null) return;
            target.GetPropertyBlock(_ink);
            color.a = 1f;
            _ink.SetColor(s_emissionColor, color);
            target.SetPropertyBlock(_ink);
        }

        internal static bool TryBasis(Vector3 up, Vector3 forward, out Quaternion frame)
        {
            frame = Quaternion.identity;
            if (up.sqrMagnitude < .0001f || forward.sqrMagnitude < .0001f) return false;
            up.Normalize();
            forward = Vector3.ProjectOnPlane(forward, up);
            if (forward.sqrMagnitude < .0001f) return false;
            frame = Quaternion.LookRotation(forward.normalized, up);
            return true;
        }

        private static Transform Find(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (var i = 0; i < parent.childCount; ++i)
            {
                var child = Find(parent.GetChild(i), name);
                if (child != null) return child;
            }
            return null;
        }
    }
}

