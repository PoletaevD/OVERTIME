using UnityEngine;

namespace Overtime
{
    internal readonly struct ProjectileBallistics
    {
        internal const float PerkRicochetRetention = .8f;
        internal const int MaximumTargetCount = 7;
        internal readonly WeaponId Weapon;
        internal readonly int TargetLimit;
        internal readonly int RicochetLimit;
        internal readonly int PerkRicochets;
        internal readonly int WeaponSurfaceRicochets;
        internal readonly int AdsPiercings;
        internal readonly float PenetrationRetention;
        internal readonly float RicochetRetention;
        internal readonly float DistanceBonus;
        internal readonly float DistanceBonusLimit;
        internal readonly float CloseBonus;
        internal readonly float CloseDistance;
        internal readonly float SplitDistance;
        internal readonly float ExplosionRadius;
        internal readonly float ChillSeconds;
        internal readonly float Acceleration;
        internal readonly bool Overload;
        internal readonly bool CornerOffice;
        internal readonly bool Melee;
        internal readonly bool Slug;
        internal readonly WeaponPayload Payload;
        internal readonly float PayloadStrength;
        internal readonly float MagneticGuidance;
        internal readonly WeaponSignature Signature;
        internal readonly int SignatureInstanceId;
        internal readonly bool SignatureAimed;
        internal readonly WeaponModTier PayloadTier, SplitTier, MagneticTier;
        internal ArcKind Arc => ArcProfile.Read(Weapon).Kind;
        internal float ShieldDamageScale => Weapon == WeaponId.Severance ? 2f : 1f;

        internal ProjectileBallistics(WeaponId weapon, int targetLimit, int ricochetLimit, float penetrationRetention, float ricochetRetention, float distanceBonus, float distanceBonusLimit, float closeBonus, float closeDistance, float splitDistance = 0f, float explosionRadius = 0f, float chillSeconds = 0f, float acceleration = 0f, bool overload = false, bool melee = false, bool slug = false, WeaponPayload payload = WeaponPayload.None, float payloadStrength = 0f, int perkRicochets = 0, int adsPiercings = 0, bool cornerOffice = false, float magneticGuidance = 0f, WeaponSignature signature = WeaponSignature.None, int signatureInstanceId = 0, bool signatureAimed = false,
            WeaponModTier payloadTier = WeaponModTier.I, WeaponModTier splitTier = WeaponModTier.I, WeaponModTier magneticTier = WeaponModTier.I, int weaponSurfaceRicochets = 0)
        {
            Weapon = weapon;
            TargetLimit = targetLimit;
            RicochetLimit = ricochetLimit;
            PerkRicochets = Mathf.Clamp(perkRicochets, 0, ricochetLimit);
            WeaponSurfaceRicochets = Mathf.Clamp(weaponSurfaceRicochets, 0, PerkRicochets);
            AdsPiercings = Mathf.Clamp(adsPiercings, 0, Mathf.Max(0, targetLimit - 1));
            PenetrationRetention = penetrationRetention;
            RicochetRetention = ricochetRetention;
            DistanceBonus = distanceBonus;
            DistanceBonusLimit = distanceBonusLimit;
            CloseBonus = closeBonus;
            CloseDistance = closeDistance;
            SplitDistance = splitDistance;
            ExplosionRadius = explosionRadius;
            ChillSeconds = chillSeconds;
            Acceleration = acceleration;
            Overload = overload;
            CornerOffice = cornerOffice;
            Melee = melee;
            Slug = slug;
            Payload = payload;
            PayloadStrength = payloadStrength;
            MagneticGuidance = Mathf.Clamp01(magneticGuidance);
            // WeaponInstance has already checked receiver/rarity. Keep any
            // manually constructed projectile profile honest as well.
            Signature = LegendaryArmory.SignatureOf(weapon) == signature ? signature : WeaponSignature.None;
            SignatureInstanceId = Signature != WeaponSignature.None ? signatureInstanceId : 0;
            SignatureAimed = signatureAimed;
            PayloadTier = payloadTier;
            SplitTier = splitTier;
            MagneticTier = magneticTier;
        }

        internal int PenetrationsFor(bool withPayload, bool allowPerk = true)
        {
            // Phase is an intrinsic modifier, not a perk. An ADS rank adds on
            // top of its existing one-target pass (if the weapon has one).
            var intrinsic = WeaponModCatalog.TargetLimit(withPayload ? Payload : WeaponPayload.None, TargetLimit - AdsPiercings, PayloadTier);
            return Mathf.Clamp(intrinsic + (allowPerk ? AdsPiercings : 0), 1, MaximumTargetCount) - 1;
        }

        internal float DamageAtDistance(float damage, float distance)
        {
            return damage * (1f + Mathf.Min(DistanceBonus * distance, DistanceBonusLimit)) * (distance <= CloseDistance ? 1f + CloseBonus : 1f);
        }
    }

    internal struct ProjectileTargets
    {
        private int _first;
        private int _second;
        private int _third;
        private int _fourth;
        private int _fifth;
        private int _sixth;
        private int _seventh;
        private int _count;

        internal bool Contains(int id)
        {
            return (_count >= 1 && _first == id) || (_count >= 2 && _second == id) || (_count >= 3 && _third == id)
                || (_count >= 4 && _fourth == id) || (_count >= 5 && _fifth == id) || (_count >= 6 && _sixth == id) || (_count >= 7 && _seventh == id);
        }

        internal void Add(int id)
        {
            switch (_count)
            {
                case 0:
                    _first = id;
                    break;
                case 1:
                    _second = id;
                    break;
                case 2:
                    _third = id;
                    break;
                case 3:
                    _fourth = id;
                    break;
                case 4:
                    _fifth = id;
                    break;
                case 5:
                    _sixth = id;
                    break;
                case 6:
                    _seventh = id;
                    break;
                default:
                    return;
            }

            _count++;
        }
    }
}
