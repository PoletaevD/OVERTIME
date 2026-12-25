using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal sealed class FieldOptics
    {
        private readonly Transform _mount;
        private readonly List<Renderer> _shuttered = new(8);
        private Transform _glass;
        private MeshRenderer _iris;
        private WeaponInstance _bound;

        internal bool Installed => _glass != null;
        internal Vector3 Centre { get; private set; }
        private Vector3 _axis = Vector3.forward;
        internal Vector3 Forward => Centre + _axis * 0.141f;
        internal float Relief { get; private set; }

        internal FieldOptics(Transform mount)
        {
            _mount = mount;
        }

        // Calibrated against the authored model frames, not the current sway pose.
        private static (Vector3 location, float scale, float eye) Socket(WeaponId id) => id switch
        {
            WeaponId.Directive => (new Vector3(0f, 0.109f, 0.074f), 0.72f, 0.21f),
            WeaponId.Compliance => (new Vector3(0f, 0.151f, 0.171f), 0.86f, 0.237f),
            WeaponId.Termination => (new Vector3(0f, 0.166f, 0.215f), 0.92f, 0.258f),
            WeaponId.Deadline => (new Vector3(0f, 0.16f, 0.102f), 1f, 0.26f),
            _ => (new Vector3(0f, 0.158f, 0.104f), 1f, 0.258f)
        };

        // Preserve the original material, enable states and scope renderer cache throughout.
        private static bool FixedDisplay(WeaponId id, string label) => id switch
        {
            WeaponId.Deadline => label is "Optic Geometry" or "Optic Glass",
            WeaponId.Directive => label.StartsWith("FrontOptic_", System.StringComparison.Ordinal)
                || label.StartsWith("RearOptic_", System.StringComparison.Ordinal),
            WeaponId.Termination => label is "DisplayGlass_Unity" or "DisplayReticle_Unity",
            WeaponId.Compliance => label is "DisplayGlass" or "DisplayReticle" or "DisplayRearGasket" or "DisplayMount"
                or "DisplayBody" or "DisplayDetails" or "DisplayEmissive" or "DisplayHood",
            _ => false
        };

        internal void Install(WeaponInstance item, Transform model, float scale, Vector3 offset, bool firstPerson)
        {
            if (_bound == item)
            {
                return;
            }
            _bound = item;
            if (_glass != null)
            {
                _glass.gameObject.SetActive(false);
                Object.Destroy(_glass.gameObject);
                _glass = null;
                _iris = null;
            }
            foreach (var original in _shuttered)
            {
                if (original != null)
                {
                    original.enabled = true;
                }
            }
            _shuttered.Clear();
            if (item?.Definition == null)
            {
                return;
            }

            var id = item.Definition.Id;
            // The serial's native sniper tube is already present in the imported mesh.
            // Never mount a second scope or create another reticle for this edition.
            if (id == WeaponId.Deadline && item.HasNativeDeadlineScope) return;
            if (item.Optic == WeaponOptic.Standard && StockSightArt.Supports(id) &&
                StockSightArt.TryInstall(id,model,_mount,_shuttered,out var stock,out var rear,out var forward,out var eyeRelief))
            {
                _glass = stock;
                Centre = rear;
                _axis = forward;
                Relief = eyeRelief;
                foreach (var original in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (original.enabled && FixedDisplay(id,original.name))
                    {
                        _shuttered.Add(original);
                        original.enabled=false;
                    }
                }
                return;
            }
            var mkII = id == WeaponId.SeveranceMkII;
            var nativeSight = mkII && SeveranceMkIIArt.Find(model, "Front_Sight") != null;
            if (nativeSight && item.Optic == WeaponOptic.Standard)
                return; // Real front and rear irons; no old stand-in cage.

            if (!ArcFieldArt.Supports(id) && id != WeaponId.SeveranceMkII)
            {
                if (item.Optic == WeaponOptic.Standard)
                {
                    return;
                }
                if (model != null)
                {
                    foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (r.enabled && FixedDisplay(id, r.name))
                        {
                            _shuttered.Add(r);
                            r.enabled = false;
                        }
                    }
                }
            }

            var (location, size, eye) = Socket(id);
            _axis = Vector3.forward;
            var rotation = Quaternion.identity;
            if (mkII && model != null)
            {
                var view = model.GetComponent<WeaponViewmodel>();
                var aim = view?.OpticSocket ?? SeveranceMkIIArt.Find(model, "Optic_Mount") ??
                    SeveranceMkIIArt.Find(model, "ViewModelAim");
                if (aim != null)
                {
                    location = _mount.InverseTransformPoint(aim.position);
                    rotation = Quaternion.Inverse(_mount.rotation) * aim.rotation;
                    _axis = rotation * Vector3.forward;
                    eye = view != null && view.OpticSocket == aim ? view.OpticRelief : SeveranceMkIIArt.EyeRelief(model, aim);
                    size = .82f;
                }
            }
            Centre = location;
            Relief = eye;
            var optic = item.Optic.ToString();
            _glass = FieldMesh.Child(_mount, "MERIDIAN / " + optic);
            _glass.localPosition = location * scale + offset;
            _glass.localRotation = rotation;
            _glass.localScale = Vector3.one * (size * scale);
            var ink = new MaterialPropertyBlock();
            ArcFieldArt.Tint(ink, id, item.Payload);
            foreach (var section in FieldMesh.Read(optic))
            {
                FieldMesh.Draw(_glass, section, ink);
                if (firstPerson && !item.AimProfile.Fullscreen && section.Kind == FieldMesh.Role.Glass)
                    _iris = FieldOpticIris.Mount(_glass, item.Optic, section.Shape.bounds);
            }
            if (_iris == null && firstPerson && !item.AimProfile.Fullscreen &&
                item.Optic == WeaponOptic.Standard && ArcFieldArt.Supports(id))
            {
                _iris = FieldOpticIris.MountOpenStandard(_glass);
            }
        }

        internal void SetAim(float aim)
        {
            if (_iris != null)
            {
                var visible = aim > .55f;
                if (_iris.enabled != visible) _iris.enabled = visible;
            }
        }

        internal void SetVisible(bool visible)
        {
            if (_glass != null && _glass.gameObject.activeSelf != visible)
            {
                _glass.gameObject.SetActive(visible);
            }
        }

    }
}
