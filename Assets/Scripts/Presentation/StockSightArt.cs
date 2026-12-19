using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Overtime
{
    // Cosmetic Blender modules fitted to landmarks on the shipping FBX. No player ray,
    // projectile, HUD or weapon action is read or changed by this class.
    internal static class StockSightArt
    {
        internal static bool Supports(WeaponId id) => id is WeaponId.Compliance or WeaponId.Termination or WeaponId.Deadline;
        private static readonly int s_base = Shader.PropertyToID("_BaseColor");
        private static readonly int s_emit = Shader.PropertyToID("_EmissionColor");

        private static string Landmark(WeaponId id, int index) => id switch
        {
            WeaponId.Compliance => index == 0 ? "ADS Rear" : index == 1 ? "ADS Front" : "Muzzle_Point",
            WeaponId.Termination => index == 0 ? "ADS_Rear_Unity" : index == 1 ? "ADS_Front_Unity" : "Emitter_Origin_Unity",
            _ => index == 0 ? "Optic_View_Point" : index == 1 ? "Optic_Front_Point" : "Emitter_Point"
        };

        // Component names aren't unique across the first-person pivot's inactive weapons.
        // Look up the actual imported receiver by its unique third marker first.
        private static Transform Find(Transform parent, string name)
        {
            if (parent == null || parent.name == name) return parent;
            for (var i = 0; i < parent.childCount; i++)
                if (Find(parent.GetChild(i), name) is { } result) return result;
            return null;
        }
        private static Quaternion Frame(Vector3 a, Vector3 b, Vector3 c)
            => Quaternion.LookRotation(b-a, Vector3.ProjectOnPlane(a-c,b-a));

        internal static bool TryInstall(WeaponId id, Transform source, Transform host, List<Renderer> hidden,
            out Transform visual, out Vector3 rear, out Vector3 heading, out float relief)
        {
            visual = null; rear = default; heading = default; relief = 0f;
            if (!Supports(id) || source == null || host == null) return false;
            var muzzle = Find(source,Landmark(id,2));
            if (muzzle == null) return false;
            var receiver = muzzle.parent;
            Transform targetA = null, targetB = null;
            while (receiver != null)
            {
                targetA = Find(receiver,Landmark(id,0)); targetB = Find(receiver,Landmark(id,1));
                if (targetA != null && targetB != null) break;
                if (receiver == source) return false;
                receiver = receiver.parent;
            }
            if (targetA == null || targetB == null) return false;
            var prefab = Resources.Load<GameObject>("Stock Sights/" + id);
            if (prefab == null) return false;
            var kit = Object.Instantiate(prefab,host,false).transform;
            kit.name = "MERIDIAN / Stock " + id;
            var a=Find(kit,"StockDock0"); var b=Find(kit,"StockDock1"); var c=Find(kit,"StockDock2");
            var rearLine=Find(kit,"StockLineRear"); var frontLine=Find(kit,"StockLineFront");
            bool Fail() { kit.gameObject.SetActive(false); Object.Destroy(kit.gameObject); return false; }
            if (a == null || b == null || c == null || rearLine == null || frontLine == null ||
                (b.position-a.position).sqrMagnitude < .000001f) return Fail();
            var pose = Frame(targetA.position,targetB.position,muzzle.position) * Quaternion.Inverse(Frame(a.position,b.position,c.position));
            kit.rotation = pose * kit.rotation;
            kit.localScale *= Vector3.Distance(targetA.position,targetB.position)/Vector3.Distance(a.position,b.position);
            kit.position += targetA.position-a.position;
            // Under differing authored pickup scales a rigid fit must still recover the full third point.
            if (Vector3.Distance(c.position,muzzle.position) > .023f * Mathf.Max(1f,Vector3.Distance(targetA.position,muzzle.position)))
                return Fail();
            var originalChassis = id == WeaponId.Termination ? Find(receiver,"Chassis_Unity")?.GetComponent<MeshRenderer>() : null;
            var alternate = id == WeaponId.Termination ? Find(kit,"StockChassis")?.GetComponent<MeshRenderer>() : null;
            if (id == WeaponId.Termination && (originalChassis == null || alternate == null ||
                alternate.GetComponent<MeshFilter>().sharedMesh.subMeshCount != originalChassis.GetComponent<MeshFilter>().sharedMesh.subMeshCount))
                return Fail();

            var surfaces = kit.GetComponentsInChildren<MeshRenderer>(true);
            var coat = Resources.Load<Material>("Weapons/SeveranceMkII/Paint/S2_GunmetalChamfers");
            var emissive = Resources.Load<Material>("Weapons/SeveranceMkII/Paint/S2_ChronoSlotEmissive");
            var block = new MaterialPropertyBlock();
            var color = id == WeaponId.Deadline ? new Color(1f,.49f,.11f)
                : id == WeaponId.Termination ? new Color(.21f,.81f,1f) : new Color(.22f,.94f,.81f);
            foreach (var t in kit.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = host.gameObject.layer;
            foreach (var draw in surfaces)
            {
                if (draw == alternate)
                {
                    // Same native chassis/material slots; just six holo-cage mesh islands were removed in Blender.
                    draw.sharedMaterials = originalChassis.sharedMaterials;
                    continue;
                }
                var luminous = draw.name.Contains("Signal") || draw.name.Contains("Emitter") || draw.name.Contains("Insert");
                if ((luminous ? emissive : coat) != null) draw.sharedMaterial = luminous ? emissive : coat;
                block.Clear();
                block.SetColor(s_base,luminous ? color : new Color(.16f,.18f,.20f));
                if (luminous) block.SetColor(s_emit,color * 1.65f);
                draw.SetPropertyBlock(block);
            }
            if(originalChassis != null && originalChassis.enabled)
            { hidden.Add(originalChassis); originalChassis.enabled=false; }
            visual = kit;
            rear = host.InverseTransformPoint(rearLine.position);
            heading = (host.InverseTransformPoint(frontLine.position) - rear).normalized;
            relief = id == WeaponId.Compliance ? .205f : id == WeaponId.Termination ? .265f : .285f;
            return true;
        }
    }
}

