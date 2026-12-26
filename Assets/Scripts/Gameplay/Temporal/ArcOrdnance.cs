using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal enum ArcKind { None, Micro, Fuse, Command, Disk, Echo, Chrono }

    internal enum ArcCue
    {
        SeveranceBounce,
        RestructuringBounce,
        RestructuringBurst,
        CommandLink,
        OvertimeArmed,
        OvertimeEcho
    }

    internal readonly struct ArcPose
    {
        internal readonly Ray Aim;
        internal readonly Vector3 Up;

        internal ArcPose(Ray aim, Vector3 up)
        {
            Aim = aim;
            Up = up;
        }
    }

    internal readonly struct ArcProfile
    {
        internal const int LookbackTicks = 42; // 0.35 s of player time
        internal const float EchoDelay = .85f;
        // Keep the total direct budget exactly 1.30, with most committed to the delayed copy.
        internal const float EchoPrimary = .46f;
        internal const float EchoSecondary = .84f;
        internal const int FuseBounces = 4;
        internal const float FuseDuration = 1.18f;
        internal const float FuseRadius = 5.25f;
        internal const float FuseGravityScale = 1.65f;
        internal const float FuseBounceDamping = .79f;
        internal const float CommandRange = 10.4f;
        internal const int CommandLinks = 2;
        internal const int BankBounces = 5;
        internal const int BankLimit = 7;
        private const int BankPowerLimit = 5;
        internal const float BankGain = .30f;
        internal const float ChronoContact = 1.7f;

        internal static float DiskPower(int banks) => 1f + Mathf.Clamp(banks, 0, BankPowerLimit) * BankGain;

        internal readonly ArcKind Kind;
        internal readonly int ActiveLimit;
        internal readonly Color Color;

        private ArcProfile(ArcKind kind, int activeLimit, Color color)
        {
            Kind = kind;
            ActiveLimit = activeLimit;
            Color = color;
        }

        internal static ArcProfile Read(WeaponId id) => id switch
        {
            WeaponId.Micromanagement => new ArcProfile(ArcKind.Micro, 36, new Color(1f, .73f, .27f)),
            WeaponId.Restructuring => new ArcProfile(ArcKind.Fuse, 6, new Color(1f, .40f, .14f)),
            WeaponId.ChainOfCommand => new ArcProfile(ArcKind.Command, 10, new Color(.26f, .77f, 1f)),
            WeaponId.Severance => new ArcProfile(ArcKind.Disk, 15, new Color(1f, .52f, .23f)),
            WeaponId.Overtime => new ArcProfile(ArcKind.Echo, 8, new Color(1f, .79f, .41f)),
            WeaponId.SeveranceMkII => new ArcProfile(ArcKind.Chrono, 6, new Color(1f, .24f, .46f)),
            _ => default
        };

        internal static bool IsArc(WeaponId id) => Read(id).Kind != ArcKind.None;

        internal static int CommandLinkBudget(bool extended) => CommandLinks + (extended ? 1 : 0);

        // Preserve the two authored values. The third follows the same
        // approximately 0.62 attenuation per hop (.38 * .62).
        internal static float CommandRetention(int hop) => hop switch
        {
            0 => .62f,
            1 => .38f,
            _ => .2356f
        };

        // A grazing disk stays on its current plane. A floor/wall/roof strike carries the old
        // cross-section into the reflected frame; it does not snap back to world gravity.
        internal static Vector3 ReframeUp(Vector3 up, Vector3 direction, Vector3 reflected)
        {
            var transported = Quaternion.FromToRotation(direction, reflected) * up;
            return SafeUp(reflected, transported);
        }

        internal static Vector3 SafeUp(Vector3 direction, Vector3 up)
        {
            var tangent = Vector3.ProjectOnPlane(up, direction);
            if (tangent.sqrMagnitude < .0001f)
                tangent = Vector3.ProjectOnPlane(Mathf.Abs(direction.y) < .9f ? Vector3.up : Vector3.right, direction);
            return tangent.normalized;
        }
    }

    internal static class ArcArmory
    {
        private static readonly string[] s_requisitions =
        {
            "ARC-04 Micromanagement", "ARC-06 Restructuring", "ARC-07 Chain of Command",
            "ARC-09 Severance", "ARC-13 Overtime", "Severance MkII"
        };

        internal static WeaponDefinition[] AppendTo(params WeaponDefinition[] authored)
        {
            var result = new List<WeaponDefinition>(authored.Length + s_requisitions.Length);
            var ids = new HashSet<WeaponId>();
            foreach (var item in authored)
                if (item != null && ids.Add(item.Id)) result.Add(item);

            // Never scan/replace the authored starting loadout. Keep the explicit manifest order
            // stable across datasets and never add duplicates for the same serial.
            foreach (var name in s_requisitions)
            {
                var item = Resources.Load<WeaponDefinition>("ARC Armory/" + name);
                if (item != null && (item.Id != WeaponId.SeveranceMkII || SeveranceMkIIArt.Ready) && ids.Add(item.Id)) result.Add(item);
            }

            return result.ToArray();
        }
    }
}
