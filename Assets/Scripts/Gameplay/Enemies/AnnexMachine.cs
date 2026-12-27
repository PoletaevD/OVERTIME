using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;

namespace Overtime
{
    // One articulated FBX, one surface material, one action ink and one mono voice.
    // The flight rig, deployment shutter, hitbox, collapse and wreck still belong
    // to the original socket. No collider, clock, camera or per-attack allocation.
    internal sealed class AnnexMachine : MonoBehaviour
    {
        private const int Steps = 32;
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        private static readonly int s_albedo = Shader.PropertyToID("_BaseColor");
        private static readonly uint[] s_film =
        {
            0x171f26, 0xe6e2da, 0x7c8790, 0x060e15, 0xb87442, 0xff7024, 0xffeaba, 0x57f2e5,
            0xc6fffb, 0x333e48, 0x9eacb4, 0xb44018, 0x094145, 0x116763, 0xeab960, 0x5b686f
        };

        private readonly AudioClip[] _sounds = new AudioClip[3];
        private readonly LineRenderer[] _strokes = new LineRenderer[4];
        private AudioSource _voice;
        private Material _shell;
        private Material _ink;
        private Texture2D _base;
        private Texture2D _glow;
        private Transform _body;
        private Joint _left;
        private Joint _right;
        private Joint _plate;
        private bool _carbon;

        internal static bool Validate(GameObject model, string id)
        {
            if (model == null || model.GetComponentInChildren<Collider>(true) != null) return false;
            var parts = model.GetComponentsInChildren<Transform>(true);
            var forward = Find(parts, "North");
            var up = Find(parts, "Vertical");
            if (forward == null || up == null || Mathf.Abs(forward.position.magnitude - 1f) > .005f ||
                Mathf.Abs(up.position.magnitude - 1f) > .005f || Mathf.Abs(Vector3.Dot(forward.position, up.position)) > .005f) return false;
            foreach (var suffix in new[] { "Hull", "Left", "Right", "Plate" })
            {
                var joint = Find(parts, id + suffix);
                if (joint == null || !joint.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null ||
                    filter.sharedMesh.subMeshCount != 1 || !filter.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord0) ||
                    !joint.TryGetComponent<MeshRenderer>(out _)) return false;
            }
            return true;
        }

        private static Transform Find(Transform[] parts, string id)
        {
            foreach (var part in parts)
                if (part.name == id) return part;
            return null;
        }

        internal static AnnexMachine Fit(SecurityEnemy actor, AnnexDuty duty)
        {
            var id = duty.ToString();
            var model = Resources.Load<GameObject>("Annex/" + id);
            var skin = actor.transform.Find("Model");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (skin == null || !Validate(model, id) || lit == null || unlit == null) return null;
            var rig = new GameObject("Annex / " + id).AddComponent<AnnexMachine>();
            rig.transform.SetParent(actor.transform, false);
            rig._carbon = duty == AnnexDuty.Carbon;
            rig.CreateMaterials(id, lit, unlit);
            rig.FitBody(model, skin, id);
            rig.PrepareInk();
            rig.PrepareVoice(id);
            return rig;
        }

        private void CreateMaterials(string id, Shader lit, Shader unlit)
        {
            _base = Palette(false);
            _glow = Palette(true);
            _shell = new Material(lit) { name = id + " / printed ceramic" };
            _shell.SetTexture("_BaseMap", _base);
            _shell.SetTexture("_EmissionMap", _glow);
            _shell.SetFloat("_Metallic", .29f);
            _shell.SetFloat("_Smoothness", .56f);
            _shell.EnableKeyword("_EMISSION");
            _shell.SetColor(s_emission, Color.white);
            _ink = new Material(unlit) { name = id + " / trace" };
        }

        internal static Texture2D Palette(bool glow)
        {
            var texture = new Texture2D(16, 1, TextureFormat.RGBAHalf, false, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
                name = glow ? "Annex / lens" : "Annex / enamel"
            };
            for (var i = 0; i < s_film.Length; i++)
            {
                var hex = s_film[i];
                var tone = new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f).linear;
                if (glow) tone *= i is 5 or 7 ? 2.4f : i is 6 or 8 ? 3f : .092f;
                tone.a = 1f;
                texture.SetPixel(i, 0, tone);
            }
            texture.Apply(false, true);
            return texture;
        }

        private void FitBody(GameObject model, Transform skin, string id)
        {
            foreach (var old in skin.GetComponentsInChildren<Renderer>(true))
                if (old is MeshRenderer) old.forceRenderingOff = true;
            _body = new GameObject(id + " / articulated").transform;
            _body.SetParent(skin, false);
            var art = Instantiate(model, _body, false).transform;
            var parts = art.GetComponentsInChildren<Transform>(true);
            Vector3 Local(string label) => _body.InverseTransformPoint(Find(parts, label).position);
            art.localRotation = Quaternion.Inverse(Quaternion.LookRotation(Local("North"), Local("Vertical"))) * art.localRotation;
            foreach (var draw in art.GetComponentsInChildren<MeshRenderer>(true))
                draw.sharedMaterial = _shell;
            _left = new Joint(_body, Find(parts, id + "Left"));
            _right = new Joint(_body, Find(parts, id + "Right"));
            _plate = new Joint(_body, Find(parts, id + "Plate"));
        }

        private readonly struct Joint
        {
            private readonly Transform _part;
            private readonly Quaternion _rest;
            private readonly Vector3 _at;
            internal Joint(Transform root, Transform part)
            {
                _part = part;
                _rest = Quaternion.Inverse(root.rotation) * part.rotation;
                _at = root.InverseTransformPoint(part.position);
            }

            internal void Pose(Transform root, float turn, float spread, float travel)
            {
                var sign = Mathf.Sign(_at.x);
                _part.SetPositionAndRotation(root.TransformPoint(_at + new Vector3(spread * sign, 0f, travel)),
                    root.rotation * Quaternion.AngleAxis(turn * sign, Vector3.forward) * _rest);
            }
        }

        private void PrepareVoice(string id)
        {
            var mixer = Resources.Load<AudioMixer>("Meridian SFX");
            _voice = new GameObject("Annex / relay").AddComponent<AudioSource>();
            _voice.transform.SetParent(transform, false);
            _voice.playOnAwake = false;
            _voice.outputAudioMixerGroup = mixer.FindMatchingGroups("Enemy Weapons")[0];
            _voice.spatialBlend = 1f;
            _voice.dopplerLevel = 0f;
            _voice.rolloffMode = AudioRolloffMode.Linear;
            _voice.minDistance = 5f;
            _voice.maxDistance = 32f;
            _voice.volume = .43f;
            _voice.priority = 52;
            _sounds[0] = Resources.Load<AudioClip>("Annex/" + id + "Lead");
            _sounds[1] = Resources.Load<AudioClip>("Annex/" + id + "Seal");
            _sounds[2] = Resources.Load<AudioClip>("Annex/Interrupt");
        }

        internal void Cue(int index, Vector3 at, TemporalDirector director)
        {
            _voice.Stop();
            if (_sounds[index] == null || director.WorldTimeline?.Direction == TemporalDirection.Reverse) return;
            _voice.transform.position = at;
            _voice.pitch = 1f;
            _voice.clip = _sounds[index];
            director.SoundTransport.Play(_voice, false);
        }

        private void PrepareInk()
        {
            for (var i = 0; i < _strokes.Length; i++)
            {
                var line = new GameObject(_carbon ? "Impression" : "Bond").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.useWorldSpace = true;
                line.loop = _carbon || i >= 2;
                line.positionCount = line.loop ? Steps : Steps + 1;
                line.sharedMaterial = _ink;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                _strokes[i] = line;
            }
        }

        internal void Display(in SecurityEnemy.AiState ai, bool marking, Collider ally, float clock, bool quiet, bool reversing)
        {
            if (reversing && _voice.isPlaying) _voice.Stop();
            var active = ai.State == SecurityEnemyState.Attacking;
            var doing = marking || ally != null;
            var lead = _carbon ? SecurityEnemy.CarbonDelay : SecurityEnemy.BondLead;
            var t = !doing ? 0f : active ? 1f : Mathf.Clamp01(1f - ai.PhaseRemaining / lead);
            var servo = quiet ? 0f : Mathf.Sin(clock * 4.1f) * 2.3f;
            var recoil = ai.Archive.Hit;
            var open = Mathf.SmoothStep(0f, 1f, t);
            var angle = (_carbon ? 4f - open * 26f : 22f - open * 28f) + servo + recoil * 12f;
            var spread = _carbon ? open * .055f : .023f * open;
            _left.Pose(_body, angle, spread, 0f);
            _right.Pose(_body, angle, spread, 0f);
            _plate.Pose(_body, _carbon ? 0f : clock * 95f, 0f, .046f * open - ai.Recoil * .055f);
            _shell.SetColor(s_emission, Color.white * (ai.State == SecurityEnemyState.Dead ? .12f : 1f + .56f * t + recoil));
            _shell.SetColor(s_albedo, Color.Lerp(Color.white, new Color(2f, .57f, .26f), recoil * (quiet ? .33f : 1f)));
            foreach (var stroke in _strokes) stroke.enabled = doing;
            if (marking) Impression(ai, t, active);
            else if (ally != null) Bond(ally, t, clock, active, quiet);
        }

        private void Impression(in SecurityEnemy.AiState ai, float t, bool active)
        {
            var up = ai.Archive.Up;
            var center = ai.Archive.Center;
            var radius = SecurityEnemy.CarbonRadius;
            var collapse = active ? Mathf.Clamp01(ai.PhaseRemaining / .18f) : 1f;
            _ink.SetColor(s_albedo, Color.Lerp(new Color(1.7f, .51f, .09f), new Color(2.6f, .12f, .046f), t));
            // An unchanging boundary plus converging scan bands. The top and
            // bottom rings are cross-sections of the actual spherical volume.
            var x = Vector3.Cross(up, Mathf.Abs(up.z) < .9f ? Vector3.forward : Vector3.right).normalized;
            var z = Vector3.Cross(up, x);
            var height = .84f * (1f - t);
            var band = Mathf.Sqrt(radius * radius - height * height);
            for (var i = 0; i < Steps; i++)
            {
                var a = i * (2f * Mathf.PI / Steps);
                var dir = x * Mathf.Cos(a) + z * Mathf.Sin(a);
                _strokes[0].SetPosition(i, center + radius * dir);
                _strokes[1].SetPosition(i, center + (band * dir + up * height) * collapse);
                _strokes[2].SetPosition(i, center + (band * dir - up * height) * collapse);
                var tick = i % 4 == 0 ? .14f : 0f;
                _strokes[3].SetPosition(i, center + (radius - tick) * dir * collapse + up * .55f * collapse);
            }
            _strokes[0].widthMultiplier = .028f;
            _strokes[1].widthMultiplier = _strokes[2].widthMultiplier = active ? .091f * collapse : .012f + t * .026f;
            _strokes[3].widthMultiplier = .013f;
        }

        private void Bond(Collider ally, float t, float clock, bool active, bool quiet)
        {
            var bounds = ally.bounds;
            var center = bounds.center;
            var origin = _body.TransformPoint(0f, -.1f, .44f);
            var charge = Mathf.SmoothStep(0f, 1f, t);
            var lead = Color.Lerp(new Color(.07f, .85f, .98f), new Color(.07f, 1.28f, 1.33f), charge);
            _ink.SetColor(s_albedo, active ? new Color(.10f, 1.86f, 1.63f) : lead);
            Weave(origin, center, charge, quiet ? 0f : clock, active);
            Clasp(ally, bounds, charge, active);
        }

        private void Weave(Vector3 origin, Vector3 center, float charge, float clock, bool active)
        {
            // A flat sine vanishes edge-on. Pin both strands to the sockets,
            // advancing the wave toward the receiver on the reversible world clock.
            var link = center - origin;
            var axis = link.normalized;
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) < .98f ? Vector3.up : Vector3.forward).normalized;
            var normal = Vector3.Cross(axis, side);
            var distance = link.magnitude;
            var turns = Mathf.Clamp(distance * .25f, .85f, 1.8f);
            var radius = Mathf.Clamp(distance * .024f, .052f, .115f);
            var reach = Mathf.Lerp(.25f, 1f, charge);
            var width = active ? .035f : .024f;
            _strokes[0].widthMultiplier = _strokes[1].widthMultiplier = width;
            for (var i = 0; i <= Steps; i++)
            {
                var u = i / (float)Steps;
                var angle = 2f * Mathf.PI * turns * reach * u - clock * 5f;
                var taper = Mathf.Clamp01(7f * Mathf.Min(u, 1f - u));
                var offset = (side * Mathf.Cos(angle) + normal * Mathf.Sin(angle)) * (radius * taper);
                var point = origin + link * (u * reach);
                _strokes[0].SetPosition(i, point + offset);
                _strokes[1].SetPosition(i, point - offset);
            }
        }

        private void Clasp(Collider ally, Bounds bounds, float charge, bool active)
        {
            // Start outside the hull, not inside it. The two open jaws only
            // become continuous bands once the damage reduction is in force.
            var frame = ally.transform;
            var extent = ally is BoxCollider box ? Vector3.Scale(box.size, frame.lossyScale) * .5f : bounds.extents;
            var radius = Mathf.Clamp(Mathf.Max(extent.x, extent.z) + .16f, .62f, 1.10f) + .11f * (1f - charge);
            var height = Mathf.Clamp(extent.y * .37f, .18f, .32f);
            var right = frame.right * radius;
            var forward = frame.forward * radius;
            var up = frame.up;
            var width = active ? .041f : .027f;
            _strokes[2].widthMultiplier = _strokes[3].widthMultiplier = width;
            _strokes[2].loop = _strokes[3].loop = active;
            var span = active ? 2f * Mathf.PI : Mathf.Lerp(.78f, 1.64f, charge) * Mathf.PI;
            var segments = active ? Steps : Steps - 1;
            for (var i = 0; i < Steps; i++)
            {
                var angle = (i / (float)segments - .5f) * span;
                var rim = right * Mathf.Cos(angle) + forward * Mathf.Sin(angle);
                var latch = active && i % 8 == 0 ? .10f : 0f;
                var jaw = rim + up * (height + latch);
                _strokes[2].SetPosition(i, bounds.center + jaw);
                _strokes[3].SetPosition(i, bounds.center - jaw);
            }
        }

        private void OnDestroy()
        {
            if (_shell != null) Destroy(_shell);
            if (_ink != null) Destroy(_ink);
            if (_base != null) Destroy(_base);
            if (_glow != null) Destroy(_glow);
        }
    }
}
