using UnityEngine;

namespace Overtime
{
    internal sealed partial class EncounterLoot
    {
        internal bool DispenseVendedWeapon(WeaponInstance item, Vector3 socket, Vector3 landing,
            Collider cabinet, PlaygroundPlayer player, out VendingEjection flight)
        {
            flight = null;
            if (item?.Definition == null || !VendingEjection.CanLaunch(socket, landing, cabinet)) return false;
            var model = BuildGun(item, socket, reduced: true);
            flight = VendingEjection.Launch(model, socket, landing, cabinet, player.Capsule, player.ReducedMotion);
            _guns.Add(new GunDrop
            {
                Instance = item,
                Model = model,
                Ejection = flight,
                Flux = model.GetComponentInChildren<WeaponAffixVfx>(true)
            });
            return true;
        }

        internal bool DispenseVendedSupply(bool chrono, Vector3 socket, Vector3 landing, Collider cabinet, PlaygroundPlayer player, out VendingEjection flight)
        {
            flight = null;
            if (!VendingEjection.CanLaunch(socket, landing, cabinet)) return false;
            var drop = new Supply { Chrono = chrono, VendingSphere = true };
            SpawnSupply(drop, socket);
            drop.Ejection = flight = VendingEjection.Launch(drop.Model.gameObject, socket, landing, cabinet, player.Capsule, player.ReducedMotion);
            StartDropEffects(drop);
            _supplies.Add(drop);
            return true;
        }
    }
}
