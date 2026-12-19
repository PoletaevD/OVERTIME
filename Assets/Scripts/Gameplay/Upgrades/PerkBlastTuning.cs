using UnityEngine;

namespace Overtime
{
    internal sealed class PerkBlastTuning : ScriptableObject
    {
        [SerializeField] private WeaponDefinition _sidearm;
        [SerializeField] private WeaponDefinition _shotgun;
        [SerializeField] private WeaponDefinition _revolver;
        [SerializeField] private Vector3 _radii = new(2.2f, 2.6f, 3.2f);

        internal bool TryRead(int rank, out float damage, out float radius)
        {
            damage = radius = 0f;
            var weapon = rank switch { 1 => _sidearm, 2 => _shotgun, 3 => _revolver, _ => null };
            if (weapon == null) return false;

            // The shotgun reference is a full unmodified shell, not one pellet.
            damage = weapon.Tuning.Damage * weapon.Tuning.Pellets;
            radius = Mathf.Max(.1f, _radii[rank - 1]);
            return damage > 0;
        }
    }
}
