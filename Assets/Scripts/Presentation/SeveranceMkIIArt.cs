using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Overtime
{
    // One imported art source for the shop stand and weapon camera. No geometry
    // is generated here and the registry won't offer a missing or misbound model.
    internal sealed class SeveranceMkIIArt
    {
        internal const string Resource = "Weapons/SeveranceMkII/SeveranceMkII";
        private const float MinimumEyeRelief = .258f;
        private const float ReceiverClearance = .225f;
        private const float OpticalOverclearance = .027f;
        private const string RootName = "Severance_Chrono_Root";
        private static readonly int s_emission = Shader.PropertyToID("_EmissionColor");
        private static GameObject s_model;

        private readonly Transform _drum;
        private readonly Quaternion _drumRest;
        private readonly Vector3 _drumPosition;
        private readonly Vector3 _drumAxis, _drumSide, _drumUp;
        private readonly List<(Renderer Surface, int Material, bool Amber)> _emitters = new(2);
        private readonly MaterialPropertyBlock _ink = new();
        private float _pulse;
        private float _turn;

        internal WeaponViewmodel View { get; }

        internal static bool Ready
        {
            get
            {
                s_model ??= Resources.Load<GameObject>(Resource);
                return s_model != null && Bind(s_model.transform, out _, out _) &&
                    s_model.GetComponentInChildren<MeshRenderer>(true) != null &&
                    s_model.GetComponentInChildren<Collider>(true) == null;
            }
        }

        internal static Transform Find(Transform parent, string name)
        {
            if (parent == null || parent.name == name) return parent;
            for (var index = 0; index < parent.childCount; index++)
            {
                if (Find(parent.GetChild(index), name) is { } child) return child;
            }

            return null;
        }

        private readonly struct ArtSockets
        {
            internal readonly Transform Muzzle, Grip, Glyph, Drum, Aim, Cell;
            internal readonly Transform FrontSight, OpticMount, MuzzleAxisRear;

            internal Transform OpticSeat => OpticMount != null ? OpticMount : Aim;

            internal ArtSockets(Transform root)
            {
                Muzzle = Find(root, "Muzzle_Point");
                Grip = Find(root, "Grip_R");
                Glyph = Find(root, "Glyph_Socket");
                Drum = Find(root, "EnergyDrum_Pivot");
                Aim = Find(root, "ViewModelAim");
                Cell = Find(root, "TimeCell_FX");
                FrontSight = Find(root, "Front_Sight");
                OpticMount = Find(root, "Optic_Mount");
                MuzzleAxisRear = Find(root, "Muzzle_AxisRear");
            }

            internal bool TryBasis(out Quaternion frame)
            {
                frame = Quaternion.identity;
                if (Muzzle == null || Grip == null || Glyph == null || Drum == null || Aim == null || Cell == null) return false;

                var receiver = Muzzle.position - Grip.position;
                // Revision C's front marker is above the emitter; the rear
                // iron opening is deliberately far behind it. Legacy FBX
                // assets use the old forward optic datum for this basis check.
                var crown = (FrontSight != null ? FrontSight.position : Aim.position) - Muzzle.position;
                // Two independent authored baselines. Unity's importer may assign an
                // Empty's local +Z to world +Y; never treat an Empty axis as shot forward.
                if (receiver.magnitude is < .28f or > 1.15f || crown.magnitude is < .025f or > .3f) return false;
                var lift = crown.normalized;
                var up = Aim.right;
                if (Mathf.Abs(Vector3.Dot(Aim.up, lift)) > Mathf.Abs(Vector3.Dot(up, lift))) up = Aim.up;
                if (Mathf.Abs(Vector3.Dot(Aim.forward, lift)) > Mathf.Abs(Vector3.Dot(up, lift))) up = Aim.forward;
                var score = Vector3.Dot(up, lift);
                if (Mathf.Abs(score) < .75f) return false;
                if (score < 0f) up = -up;
                var bore = MuzzleAxisRear != null ? Muzzle.position - MuzzleAxisRear.position : receiver;
                if (bore.sqrMagnitude < .01f) return false;
                var heading = Vector3.ProjectOnPlane(bore, up).normalized;
                if (Vector3.Dot(heading, receiver.normalized) < .83f) return false;
                if (FrontSight != null)
                {
                    var sightLine = FrontSight.position - Aim.position;
                    if (sightLine.magnitude is < .18f or > .8f || Vector3.Dot(sightLine.normalized, heading) < .995f) return false;
                }

                // Check the physical module attachment is between grip and bore and
                // preserve handedness: LookRotation produces a rotation, never a mirror.
                var front = Vector3.Dot(receiver, heading);
                var mount = Vector3.Dot(Glyph.position - Grip.position, heading);
                var cell = Vector3.Dot(Cell.position - Grip.position, heading);
                if (mount <= 0f || mount >= front || cell <= 0f || cell >= mount) return false;
                frame = Quaternion.LookRotation(heading, up);
                return true;
            }
        }

        private static bool Bind(Transform source, out ArtSockets sockets, out Quaternion frame)
        {
            sockets = new ArtSockets(Find(source, RootName));
            return sockets.TryBasis(out frame);
        }

        private static GameObject Instantiate(Transform parent, bool firstPerson, out ArtSockets sockets)
        {
            sockets = default;
            if (!Ready) return null;
            var model = Object.Instantiate(s_model, parent, false);
            if (!Bind(model.transform, out sockets, out var authoredFrame))
            {
                Object.Destroy(model);
                return null;
            }

            // Rotate the FBX, preserving material sides and winding. The authored
            // marker positions are unchanged relative to the mesh and define the shot.
            var relative = Quaternion.Inverse(parent.rotation) * authoredFrame;
            model.transform.localRotation = Quaternion.Inverse(relative) * model.transform.localRotation;
            sockets.Muzzle.rotation = sockets.MuzzleAxisRear != null
                ? Quaternion.LookRotation(sockets.Muzzle.position - sockets.MuzzleAxisRear.position, parent.up) : parent.rotation;
            sockets.Aim.rotation = sockets.FrontSight != null
                ? Quaternion.LookRotation(sockets.FrontSight.position - sockets.Aim.position, parent.up) : parent.rotation;
            sockets.OpticSeat.rotation = sockets.FrontSight == null || sockets.OpticMount != null ? parent.rotation : sockets.Aim.rotation;
            sockets.Glyph.rotation = parent.rotation;
            if (firstPerson)
            {
                model.transform.localPosition += new Vector3(0f, -.115f, .09f);
            }
            else
            {
                var centre = parent.InverseTransformPoint((sockets.Muzzle.position + sockets.Grip.position) * .5f);
                model.transform.localPosition += new Vector3(0f, .08f, 0f) - centre;
            }

            foreach (var child in model.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = parent.gameObject.layer;
            if (sockets.FrontSight == null || sockets.OpticMount != null)
                ClearOpticalSeat(model.transform, sockets.OpticSeat);
            return model;
        }

        internal static Transform BuildPickup(WeaponInstance item, Transform parent)
        {
            if (!Ready) return null;
            var holder = FieldMesh.Child(parent, "World Model");
            var model = Instantiate(holder, false, out _);
            if (model == null)
            {
                Object.Destroy(holder.gameObject);
                return null;
            }

            new WeaponModules(holder, model.GetComponentInChildren<MeshRenderer>().sharedMaterial).Equip(item, nativeModel: holder);
            return holder;
        }

        internal static SeveranceMkIIArt BuildView(Transform pivot)
        {
            if (!Ready) return null;
            var holder = FieldMesh.Child(pivot, "SEVERANCE / MK II Viewmodel");
            holder.gameObject.SetActive(false);
            var model = Instantiate(holder, true, out var sockets);
            if (model == null)
            {
                Object.Destroy(holder.gameObject);
                return null;
            }

            return new SeveranceMkIIArt(holder, model, sockets);
        }

        private static void ClearOpticalSeat(Transform model, Transform optic)
        {
            // Lens center is raised just above the visual envelope. Never
            // shift the authored iron marker or its actual painted front blade.
            var lift = 0f;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var bounds = renderer.localBounds;
                var axis = renderer.localToWorldMatrix.transpose.MultiplyVector(optic.up);
                var extent = Vector3.Dot(new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)), bounds.extents);
                var silhouette = Vector3.Dot(renderer.transform.TransformPoint(bounds.center) - optic.position, optic.up) + extent;
                lift = Mathf.Max(lift, silhouette + OpticalOverclearance);
            }
            optic.position += optic.up * lift;
        }

        internal static float EyeRelief(Transform model, Transform sight)
        {
            // The authored sight is forward of the long receiver. Keep its actual
            // rear-most vertex bounds in front of the camera even under recoil.
            // Named asset geometry (not the world/level or any screen-space overlay)
            // defines how far the eye must sit behind the physical optic.
            var clearance = MinimumEyeRelief;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.transform.IsChildOf(sight)) continue;
                var bounds = renderer.localBounds;
                var direction = renderer.transform.localToWorldMatrix.transpose.MultiplyVector(sight.forward);
                var extent = Vector3.Dot(new Vector3(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z)), bounds.extents);
                var d = Vector3.Dot(sight.position - renderer.transform.TransformPoint(bounds.center), sight.forward) + extent;
                clearance = Mathf.Max(clearance, d + ReceiverClearance);
            }
            return clearance;
        }

        private SeveranceMkIIArt(Transform holder, GameObject model, in ArtSockets sockets)
        {
            _drum = sockets.Drum;
            _drumRest = _drum.localRotation;
            _drumPosition = _drum.localPosition;
            _drumAxis = _drum.InverseTransformDirection(holder.forward);
            _drumSide = _drum.parent.InverseTransformVector(holder.right);
            _drumUp = _drum.parent.InverseTransformVector(holder.up);
            var surfaces = model.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var renderer in surfaces)
            {
                var materials = renderer.sharedMaterials;
                for (var slot = 0; slot < materials.Length; slot++)
                {
                    if (materials[slot] == null) continue;
                    var name = materials[slot].name;
                    if (name.Contains("ChronoSlotEmissive")) _emitters.Add((renderer, slot, false));
                    else if (name.Contains("DrumTimeSeal")) _emitters.Add((renderer, slot, true));
                }
            }

            View = holder.gameObject.AddComponent<WeaponViewmodel>();
            View.BindImported(sockets.Muzzle, sockets.Aim, sockets.FrontSight, sockets.OpticSeat,
                EyeRelief(model.transform, sockets.Aim), EyeRelief(model.transform, sockets.OpticSeat), surfaces[0].sharedMaterial);
        }

        internal void Hide()
        {
            _pulse = 0f;
            _drum.localPosition = _drumPosition;
            View.SetScopeView(false);
            View.gameObject.SetActive(false);
        }

        internal Transform ReloadDrum => _drum;
        internal void Pulse() => _pulse = 1f;

        private static float Ease(float from, float to, float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        internal void Present(CombatWeapon gun, bool reduced)
        {
            if (gun == null) return;
            var dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, .05f);
            var reload = gun.ReloadProgress;
            var draw = gun.IsReloading ? Ease(.17f, .40f, reload) * (1f - Ease(.62f, .87f, reload)) : 0f;
            var transfer = gun.IsReloading ? Ease(.44f, .64f, reload) : 0f;
            var click = gun.IsReloading ? Ease(.81f, .883f, reload) * (1f - Ease(.884f, .97f, reload)) : 0f;
            // One click of a six-cell register per spent round. The exchange is driven entirely
            // by the normalized service clock, including resume/cancel/rewind.
            var indexAngle = 360f / Mathf.Max(1, gun.MagazineCapacity);
            var fan = gun.IsReloading ? Ease(.245f, .43f, reload) * (1f - Ease(.68f, .84f, reload)) : 0f;
            var angle = -indexAngle * (gun.MagazineCapacity - gun.Magazine) * (1f - transfer)
                + draw * Mathf.Lerp(-24f, 24f, transfer) + fan * (reduced ? 12f : 71f);
            _turn = reduced ? angle : Mathf.LerpAngle(_turn, angle, 1f - Mathf.Exp(-dt * 17f));
            _drum.localRotation = _drumRest * Quaternion.AngleAxis(_turn, _drumAxis);
            // Exchange towards the visible side; positive local X would bury the
            // cell into the far shell in hip view. The lift keeps its rim visible.
            var preload = gun.IsReloading ? Ease(.075f, .15f, reload) * (1f - Ease(.15f, .23f, reload)) : 0f;
            var depart = gun.IsReloading ? Ease(.20f, .39f, reload) * (1f - Ease(.61f, .815f, reload)) : 0f;
            // Small opposite anticipation, clear independent arc, then a short compression on seating.
            var lateral = -.126f * draw - .135f * depart + .012f * preload;
            var lift = .037f * draw + .027f * Mathf.Sin(Mathf.PI * depart) - .019f * click;
            _drum.localPosition = _drumPosition + (_drumSide * lateral + _drumUp * lift) * (reduced ? .44f : 1f);
            _pulse = reduced ? 0f : Mathf.MoveTowards(_pulse, 0f, dt * 5.2f);
            var pink = Color.Lerp(new Color(1.8f, .07f, .28f), new Color(4.2f, .72f, 1.25f), Mathf.Clamp01(_pulse + draw * .24f));
            var feed = reduced ? 0f : Mathf.Clamp01(_pulse * .42f + draw * .47f * transfer + click * .64f);
            var amber = Color.Lerp(new Color(2.65f, .98f, .12f), new Color(5.3f, 2.45f, .42f), feed);
            foreach (var (surface, slot, isAmber) in _emitters)
            {
                surface.GetPropertyBlock(_ink, slot);
                _ink.SetColor(s_emission, isAmber ? amber : pink);
                surface.SetPropertyBlock(_ink, slot);
            }
        }
    }
}
