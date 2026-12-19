using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal enum RoomCategory
    {
        Entry,
        Operations,
        Logistics,
        Assessment,
        Containment,
        Executor
    }

    [Flags]
    internal enum RoomGeometry
    {
        None = 0,
        CloseQuarters = 1,
        Open = 2,
        Vertical = 4,
        CoverHeavy = 8,
        LongRange = 16,
        Shielded = 32,
        DroneHeavy = 64
    }

    internal enum RoomReward
    {
        None,
        MedicalSupplies,
        ChronoCache,
        AmmunitionCache,
        PriorityProtocol
    }

    [Serializable]
    internal sealed class EncounterVariant
    {
        [SerializeField] private string _title;
        [SerializeField] private int _difficulty;
        [SerializeField] private int[] _markers;
        [SerializeField] private int _initialActive;
        [SerializeField] private int _reinforcementThreshold;
        [SerializeField] private int _reinforcementBatch = 3;
        [SerializeField] private int _hazardMask = -1;

        internal string Title => _title;
        internal int Difficulty => _difficulty;
        internal int[] Markers => _markers;
        internal int InitialActive => _initialActive > 0 ? _initialActive : _markers.Length;
        internal int ReinforcementThreshold => _reinforcementThreshold;
        internal int ReinforcementBatch => _reinforcementBatch;
        internal int HazardMask => _hazardMask;

        internal EncounterVariant AnnexCut(EnemySpawn[] spawns, string identity, int variant)
        {
            var cap = identity switch
            {
                "annex-index" or "annex-spool" => 6 + variant % 2,
                "annex-relay" or "annex-cold" => 7 + variant % 2,
                "annex-audit" or "annex-dispatch" => 9,
                _ => 8
            };
            var chosen = new List<int>(cap);
            var count = new Dictionary<SecurityEnemyKind, int>();
            void Include(int index)
            {
                if (chosen.Count >= cap || chosen.Contains(index)) return;
                var kind = spawns[index].Enemy.Kind;
                count.TryGetValue(kind, out var same);
                var limit = kind switch
                {
                    SecurityEnemyKind.Auditor => 1,
                    SecurityEnemyKind.Guard => identity == "annex-audit" || identity == "annex-dispatch" ? 3 : 2,
                    SecurityEnemyKind.Drone => identity == "annex-negative" || identity == "annex-relay" ? 3 : 2,
                    _ => 2
                };
                if (same >= limit) return;
                chosen.Add(index);
                count[kind] = same + 1;
            }

            // Put the new roles on the floor at the start, then fill the remaining
            // positions in their authored order. Keep their original collision clearance.
            foreach (var marker in _markers)
                if (spawns[marker].Enemy.Kind == SecurityEnemyKind.Auditor) { Include(marker); break; }
            foreach (var marker in _markers)
                if (spawns[marker].Enemy.Kind == SecurityEnemyKind.Guard) { Include(marker); break; }
            foreach (var marker in _markers) Include(marker);
            int reserve = identity is "annex-dispatch" or "annex-audit" ? 2 : 0;
            return new EncounterVariant
            {
                _title = _title, _difficulty = _difficulty, _markers = chosen.ToArray(),
                _hazardMask = _hazardMask, _initialActive = Mathf.Max(1, chosen.Count - reserve),
                _reinforcementThreshold = 3, _reinforcementBatch = 2
            };
        }

        internal static EncounterVariant Quiet() => new()
        {
            _title = "Transfer",
            _markers = Array.Empty<int>(),
            _hazardMask = 0
        };
    }

    internal sealed class RoomDefinition : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _title;
        [SerializeField, TextArea] private string _description;
        [SerializeField] private RoomRuntime _prefab;
        [SerializeField] private Texture2D _thumbnail;
        [SerializeField] private RoomCategory _category;
        [SerializeField] private RoomGeometry _geometry;
        [SerializeField] private int _minDepth;
        [SerializeField] private int _maxDepth;
        [SerializeField] private int _difficulty;
        [SerializeField] private EncounterVariant[] _variants;
        [SerializeField] private RoomReward[] _rewards;

        internal string Id => _id;
        internal string Title => _title;
        internal string Description => _description;
        internal RoomRuntime Prefab => _prefab;
        internal Texture2D Thumbnail => _thumbnail;
        internal RoomCategory Category => _category;
        internal RoomGeometry Geometry => _geometry;
        internal int Difficulty => _difficulty;
        internal EncounterVariant[] Variants => _variants;
        internal RoomReward[] Rewards => _rewards;

        internal bool IsQuiet { get; private set; }

        internal RoomDefinition CampaignRoom(string id, string title, string description, bool quiet)
        {
            var room = Instantiate(this);
            room.name = title;
            room.hideFlags = HideFlags.DontSave;
            room._id = id;
            room._title = title;
            room._description = description;
            room.IsQuiet = quiet;
            if (quiet) room._variants = new[] { EncounterVariant.Quiet() };
            else
            {
                room._variants = new EncounterVariant[_variants.Length];
                for (int i = 0; i < _variants.Length; i++)
                    room._variants[i] = _variants[i].AnnexCut(_prefab.Markers, id, i);
            }
            return room;
        }

        internal bool AllowsDepth(int depth)
        {
            return depth >= _minDepth && depth <= _maxDepth;
        }

        internal int HostileKinds(int variant)
        {
            var kinds = 0;
            foreach (var index in _variants[variant].Markers)
            {
                kinds |= 1 << (int)_prefab.Markers[index].Enemy.Kind;
            }

            return kinds;
        }

        internal float Threat(int variant)
        {
            var threat = 0f;
            foreach (var index in _variants[variant].Markers)
            {
                threat += _prefab.Markers[index].Enemy.Kind switch
                {
                    SecurityEnemyKind.Auditor => 1.5f,
                    SecurityEnemyKind.Enforcer => 2f,
                    _ => 1f
                };
            }

            var encounter = _variants[variant];
            return threat + encounter.InitialActive * 0.35f + (encounter.Markers.Length - encounter.InitialActive) * 0.12f + _prefab.HazardCount(encounter.HazardMask) * 1.3f;
        }
    }
}
