using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal enum SenderVisualPhase : byte { Hidden, Drift, Draw, Commit, Burst }

    // Presentation only; plain transforms/renderers, no hitboxes and no clocks.
    // Paper nodes are moved to a sibling so the burst can hide the capsule without
    // starting a particle timeline or losing past poses on rewind.
    internal sealed class ReturnToSenderLook
    {
        internal const float BurstVisualSeconds = .56f;
        private const int RingSides = 48;
        private static readonly int s_tint = Shader.PropertyToID("_Tint");
        private static readonly int s_style = Shader.PropertyToID("_FlightStyle");
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        private static readonly string[] s_vaneNames =
            { "RTS_VaneTop_L", "RTS_VaneTop_R", "RTS_VaneLow_L", "RTS_VaneLow_R" };
        // FBX contract: flat closed bind, Blender +Y opens upper L/R +72/-72
        // and lower L/R -62/+62. Engine model-forward is Blender -Y.
        private static readonly float[] s_hatchOpenDegrees = { -72f, 72f, 62f, -62f };
        private static readonly string[] s_letterNames = { "RTS_Letter_01", "RTS_Letter_02", "RTS_Letter_03" };
        private const string SlotName = "RTS_MailSlot_Anchor";
        private const string FlapName = "RTS_MailSlot_Flap";
        private const float FlapOpenMagnitude = 86f;
        private const string BeaconName = "RTS_Beacon";
        private const string HaloName = "RTS_Halo";

        private readonly Transform[] _vanes = new Transform[s_vaneNames.Length];
        private readonly Quaternion[] _rest = new Quaternion[s_vaneNames.Length];
        private readonly Vector3[] _hinges = new Vector3[s_vaneNames.Length];
        private readonly Paper[] _papers = new Paper[s_letterNames.Length];
        private readonly MaterialPropertyBlock _ink = new();
        private Transform _pivot;
        private Transform _body;
        private Transform _paperRoot;
        private Transform _flap;
        private Quaternion _flapRest;
        private Vector3 _flapAxis;
        private float _flapOpenDegrees;
        private Renderer _beacon;
        private Renderer _halo;
        private LineRenderer _mark;
        private Vector3 _slot;

        private struct Paper
        {
            internal Transform Mesh;
            internal Vector3 Position;
            internal RotationAndScale Pose;
        }

        private struct RotationAndScale
        {
            internal Quaternion Rotation;
            internal Vector3 Scale;
        }

        internal static bool HasArtContract(GameObject model)
        {
            // Call only on the exact Resources-loaded model's Unity GameObject,
            // not a filesystem FBX path. Even a partially imported asset leaves
            // this room's ordinary drone fully intact.
            if (model == null || model.GetComponentInChildren<Collider>(true) != null) return false;
            var parts = model.GetComponentsInChildren<Transform>(true);
            if (Find(parts, SlotName) == null || !Draws(Find(parts, FlapName))) return false;
            if (!Draws(Find(parts, BeaconName)) || !Draws(Find(parts, HaloName))) return false;
            foreach (var name in s_vaneNames) if (!Draws(Find(parts, name))) return false;
            foreach (var name in s_letterNames) if (!Draws(Find(parts, name))) return false;
            return true;
        }

        private static bool Draws(Transform part) =>
            part != null && part.TryGetComponent<Renderer>(out var renderer) && renderer.sharedMaterial != null;

        private static Transform Find(Transform[] parts, string name)
        {
            Transform selected = null;
            foreach (var part in parts)
            {
                if (part.name != name) continue;
                if (selected != null) return null;
                selected = part;
            }
            return selected;
        }

        internal static ReturnToSenderLook Create(Transform host, GameObject model)
        {
            if (!HasArtContract(model)) return null;
            var result = new ReturnToSenderLook();
            var pivot = new GameObject("Return to Sender / animated display").transform;
            pivot.SetParent(host, false);
            pivot.localScale = Vector3.one * .60f;
            result._pivot = pivot;

            var root = Object.Instantiate(model, pivot, false).transform;
            root.name = "Return to Sender / enamel capsule";
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;
            result._body = root;
            var parts = root.GetComponentsInChildren<Transform>(true);
            result._beacon = Find(parts, BeaconName).GetComponent<Renderer>();
            result._halo = Find(parts, HaloName).GetComponent<Renderer>();
            var slot = Find(parts, SlotName);
            // Unity imported the authored -Y side as model-local -Z. Use the
            // named intake anchor, not an assumption about the FBX forward axis.
            var rearBind = root.InverseTransformPoint(slot.position).z < 0f;
            if (rearBind) root.localRotation = Quaternion.Euler(0f, 180f, 0f);
            result._flapOpenDegrees = rearBind ? FlapOpenMagnitude : -FlapOpenMagnitude;
            result._slot = pivot.InverseTransformPoint(slot.position);
            result._flap = Find(parts, FlapName);
            result._flapRest = result._flap.localRotation;
            result._flapAxis = result._flap.InverseTransformDirection(root.right);

            for (var index = 0; index < s_vaneNames.Length; index++)
            {
                var vane = Find(parts, s_vaneNames[index]);
                result._vanes[index] = vane;
                result._rest[index] = vane.localRotation;
                result._hinges[index] = vane.InverseTransformDirection(root.forward);
            }

            var paperRoot = new GameObject("Return to Sender / envelopes").transform;
            paperRoot.SetParent(pivot, false);
            result._paperRoot = paperRoot;
            for (var index = 0; index < s_letterNames.Length; index++)
            {
                var mesh = Find(parts, s_letterNames[index]);
                mesh.SetParent(paperRoot, true);
                result._papers[index] = new Paper
                {
                    Mesh = mesh,
                    Position = mesh.localPosition,
                    Pose = new RotationAndScale { Rotation = mesh.localRotation, Scale = mesh.localScale }
                };
            }

            var material = Resources.Load<Material>("Projectile Forms/Flight Tracer");
            if (material == null) return result;
            var mark = new GameObject("Return to Sender / locked red ring");
            mark.transform.SetParent(host, false);
            var line = mark.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = RingSides;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            line.widthMultiplier = .085f;
            line.sharedMaterial = material;
            line.enabled = false;
            result._mark = line;
            return result;
        }

        private static void Visible(Transform node, bool visible)
        {
            if (node.gameObject.activeSelf != visible) node.gameObject.SetActive(visible);
        }

        internal void ShowImmediate(bool body, bool scatter)
        {
            Visible(_body, body);
            if (!body) Visible(_paperRoot, scatter);
            if (!body && _mark != null) _mark.enabled = false;
        }

        internal void Present(SenderVisualPhase phase, float lead, float commitAge, float deathAge,
            float time, Vector3 center, Vector3 up, bool quiet)
        {
            bool body = phase is SenderVisualPhase.Drift or SenderVisualPhase.Draw or SenderVisualPhase.Commit;
            bool scatter = phase == SenderVisualPhase.Burst && deathAge < BurstVisualSeconds;
            bool marked = phase is SenderVisualPhase.Draw or SenderVisualPhase.Commit;
            ShowImmediate(body, scatter);
            Visible(_paperRoot, scatter || phase is SenderVisualPhase.Drift or SenderVisualPhase.Draw);
            if (!body && !scatter) return;

            var dive = Mathf.Lerp(24f, 14f, Mathf.Clamp01(commitAge * 3f));
            var lean = quiet ? 0f : phase switch
            {
                SenderVisualPhase.Commit => dive,
                SenderVisualPhase.Burst => dive * (1f - Ease(deathAge / .18f)),
                SenderVisualPhase.Draw => -9f * Ease(lead),
                _ => 0f
            };
            _pivot.localRotation = Quaternion.AngleAxis(lean, Vector3.right);
            _pivot.localPosition = quiet ? Vector3.zero : phase == SenderVisualPhase.Drift
                ? Vector3.up * (.085f * Mathf.Sin(time * 4.2f))
                : phase == SenderVisualPhase.Draw ? Vector3.back * (.115f * Ease(lead))
                : Vector3.zero;
            if (body) PresentBody(phase, lead, commitAge, quiet);
            PresentPaper(phase, lead, deathAge, time, quiet);
            PresentMark(marked, lead, center, up, quiet);
        }

        private void PresentBody(SenderVisualPhase phase, float lead, float commitAge, bool quiet)
        {
            var opening = phase switch
            {
                SenderVisualPhase.Draw => Ease(lead / .42f),
                SenderVisualPhase.Commit => 1f - Ease(commitAge / .14f),
                _ => 0f
            };
            for (var index = 0; index < _vanes.Length; index++)
            {
                _vanes[index].localRotation =
                    _rest[index] * Quaternion.AngleAxis(opening * s_hatchOpenDegrees[index], _hinges[index]);
            }

            // Front intake is separate from the side hatches. It opens early,
            // remains open through the last envelope, and seals before the dash.
            var intake = phase == SenderVisualPhase.Draw
                ? Ease(lead / .24f) * (1f - Ease((lead - .845f) / .11f))
                : 0f;
            _flap.localRotation = _flapRest * Quaternion.AngleAxis(intake * _flapOpenDegrees, _flapAxis);
            var pulse = quiet ? 1f : .76f + .24f * Mathf.Abs(Mathf.Sin(lead * Mathf.PI * 3f));
            var color = phase == SenderVisualPhase.Commit ? new Color(1f, .29f, .08f) * 4.35f
                : new Color(1f, .046f, .025f) * (phase == SenderVisualPhase.Draw ? (quiet ? 2.45f : 4.05f * pulse) : 1.22f);
            _ink.Clear();
            _ink.SetColor(s_emission, color);
            _beacon.SetPropertyBlock(_ink);
            _halo.SetPropertyBlock(_ink);
        }

        private void PresentPaper(SenderVisualPhase phase, float lead, float deathAge, float time, bool quiet)
        {
            if (phase is SenderVisualPhase.Commit or SenderVisualPhase.Hidden) return;
            for (var index = 0; index < _papers.Length; index++)
            {
                var paper = _papers[index];
                var winding = Mathf.Clamp01((lead - .086f * index) / .67f);
                if (phase == SenderVisualPhase.Draw && winding >= 1f)
                {
                    Visible(paper.Mesh, false);
                    continue;
                }
                Visible(paper.Mesh, true);
                var sign = index % 2 == 0 ? -1f : 1f;
                var bob = quiet ? 0f : Mathf.Sin(time * (3.4f + .35f * index) + index * 2.3f);
                var hover = paper.Position + new Vector3(sign * .048f * bob, .108f * bob, .04f * bob);
                switch (phase)
                {
                    case SenderVisualPhase.Draw:
                        // Travel in front of the face before passing through the
                        // mailbox opening. The last part narrows into the slot.
                        var front = _slot + new Vector3(sign * (.24f + index * .085f), .23f - .04f * index, .38f);
                        var inlet = _slot + Vector3.forward * .013f;
                        paper.Mesh.localPosition = winding < .58f
                            ? Vector3.Lerp(hover, front, Ease(winding / .58f))
                            : Vector3.Lerp(front, inlet, Ease((winding - .58f) / .42f));
                        var faceIn = Quaternion.Euler(0f, sign * 90f, -sign * 6f);
                        paper.Mesh.localRotation = Quaternion.Slerp(paper.Pose.Rotation, faceIn, Ease(winding));
                        paper.Mesh.localScale = paper.Pose.Scale * Mathf.Lerp(1f, .08f, Ease((winding - .65f) / .35f));
                        break;
                    case SenderVisualPhase.Burst:
                        var age = Mathf.Clamp01(deathAge / BurstVisualSeconds);
                        var scatter = EaseOut(age) * (quiet ? .52f : 1f);
                        var ray = new Vector3(index == 1 ? .17f : index == 0 ? -.98f : .90f,
                            .46f + index * .21f, .35f - index * .055f);
                        paper.Mesh.localPosition = _slot + ray * (scatter * 2.25f) + Vector3.down * (age * age * .62f);
                        paper.Mesh.localRotation = paper.Pose.Rotation * Quaternion.Euler(
                            quiet ? 0f : 145f * sign * age, quiet ? 0f : 95f * age, quiet ? 0f : sign * 155f * age);
                        paper.Mesh.localScale = paper.Pose.Scale * Mathf.Lerp(.86f, 0f, Ease((age - .56f) / .44f));
                        break;
                    default:
                        paper.Mesh.localPosition = hover;
                        paper.Mesh.localRotation = paper.Pose.Rotation * Quaternion.AngleAxis(bob * 8f, Vector3.forward);
                        paper.Mesh.localScale = paper.Pose.Scale;
                        break;
                }
            }
        }

        private static float Ease(float value)
        {
            var t = Mathf.Clamp01(value);
            return t * t * (3f - 2f * t);
        }

        private static float EaseOut(float value)
        {
            var tail = 1f - Mathf.Clamp01(value);
            return 1f - tail * tail * tail;
        }

        private void PresentMark(bool enabled, float lead, Vector3 center, Vector3 up, bool quiet)
        {
            if (_mark == null) return;
            _mark.enabled = enabled;
            if (!enabled) return;
            var normal = up.sqrMagnitude > .5f ? up.normalized : Vector3.up;
            var right = ArcProfile.SafeUp(normal, Vector3.right);
            var tangent = Vector3.Cross(normal, right).normalized;
            var pulse = .76f + .24f * Mathf.Abs(Mathf.Sin(lead * Mathf.PI * 3f));
            _ink.Clear();
            _ink.SetVector(s_tint, new Vector4(2.1f, .09f, .048f, quiet ? .74f : .66f + pulse * .21f));
            _ink.SetVector(s_style, new Vector4(3f, 2f, quiet ? 1f : 0f, 0f));
            _mark.SetPropertyBlock(_ink);
            _mark.widthMultiplier = quiet ? .082f : .068f + .033f * lead;
            for (var index = 0; index < RingSides; index++)
            {
                var angle = index * Mathf.PI * 2f / RingSides;
                var offset = right * Mathf.Cos(angle) + tangent * Mathf.Sin(angle);
                _mark.SetPosition(index, center + offset * SecurityEnemy.ReturnToSenderRadius);
            }
        }
    }
}
