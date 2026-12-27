using UnityEngine;
namespace Overtime
{
    internal sealed partial class EncounterLoot
    {
        // Every defeated performer pays its original drop; the crowd death mask is deliberately
        // irreversible. A bonus roll adds a real pickup without suppressing the other type.
        internal void DropDancerSupply(Vector3 position, Vector3 surfaceUp)
        {
            if (_lootRandom == null) return;
            void Toss(bool chrono,Vector3 pad)
            {
                var drop=AddRecovery(chrono,pad);
                EmitDrop(drop,position,pad,surfaceUp,true);
            }
            Toss(_lootRandom.NextDouble() >= .075d,position);
            var orbBonus = _build?.Bonus(UpgradeId.EnergyOrbChance) ?? 0f;
            var kitBonus = _build?.Bonus(UpgradeId.MedkitChance) ?? 0f;
            var tangent=Vector3.Cross(surfaceUp,Mathf.Abs(surfaceUp.y)>.9f ? Vector3.forward : Vector3.up).normalized*.48f;
            if(orbBonus>0f && _lootRandom.NextDouble()<.925d*orbBonus*RandomChronoDropScale) Toss(true,position+tangent);
            if(kitBonus>0f && _lootRandom.NextDouble()<.075d*kitBonus) Toss(false,position-tangent);
        }
    }
}
