using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    // The authored room shells provide collision, doors and encounter sockets.
    // Annex identities provide new interiors and authored assignments in that space.
    internal sealed class MeridianCampaign : IDisposable
    {
        private readonly List<RoomDefinition> _temporary = new();
        internal const int SecurityLength = 9;
        internal const int AnnexLength = 9;

        internal RoomDefinition LegacyRegistrar { get; private set; }

        internal RoutePlan Compose(RoutePlan security, RoomDefinition[] library, int seed, bool contracts = false)
        {
            var rng = new System.Random(unchecked(seed ^ 0x414E4E58));
            var levels = new List<IReadOnlyList<RouteNode>>(SecurityLength + AnnexLength);
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < security.Count; i++)
                foreach (var option in security.At(i)) used.Add(option.Room.Id);
            RoomDefinition Find(string id) => Array.Find(library, room => room != null && room.Id == id)
                ?? throw new InvalidOperationException($"Missing campaign template: {id}");
            int serial = 200;
            RouteNode Put(RoomDefinition room, RoomReward reward, int grade, int deck)
            {
                int rank = Mathf.Clamp(grade, 0, room.Variants.Length - 1);
                if (room.Variants.Length > 1 && rng.Next(3) == 0) rank = Mathf.Max(0, rank - 1);
                return new RouteNode(serial++, levels.Count + 1, room, rank, reward, deck);
            }
            void Existing(int i)
            {
                var entries = security.At(i);
                var level = new RouteNode[entries.Count];
                for (int j = 0; j < entries.Count; j++)
                {
                    var n = entries[j];
                    level[j] = new RouteNode(n.Id, levels.Count + 1, n.Room, n.Variant, n.Reward, 1);
                }
                levels.Add(level);
            }
            void Extra(string[] priority, RoomReward reward, int grade)
            {
                RoomDefinition room = null;
                foreach (var id in priority)
                    if (used.Add(id)) { room = Find(id); break; }
                if (room == null)
                    foreach (var other in library)
                        if (other != null && other.Category is not (RoomCategory.Entry or RoomCategory.Containment or RoomCategory.Executor) && used.Add(other.Id))
                        { room = other; break; }
                if (room == null) throw new InvalidOperationException("Security expansion needs three unused room identities.");
                levels.Add(new[] { Put(room, reward, grade, 1) });
            }

            Existing(0);
            Existing(1);
            Extra(new[] { "cargo", "transit", "processing", "inspection-maze" }, RoomReward.AmmunitionCache, 0);
            Existing(2);
            Extra(new[] { "junction", "shaft", "live-wire", "observatory" }, RoomReward.ChronoCache, 0);
            Existing(3);
            Extra(new[] { "turbine", "lockdown", "surveillance-center", "power" }, RoomReward.MedicalSupplies, 1);
            Existing(4);
            Existing(5);

            RoomDefinition Annex(string source, string id, string title, string premise, bool quiet = false)
            {
                var definition = Find(source).CampaignRoom("annex-" + id, title, premise, quiet);
                _temporary.Add(definition);
                return definition;
            }
            RouteNode Issue(string source, string id, string title, string premise, RoomReward reward, int grade = 0, bool quiet = false)
                => Put(Annex(source,id,title,premise,quiet),reward,grade,2);

            levels.Add(new[] { Issue("checkpoint","intake","Records Intake","Intake marks every crossing; pause to read the next branch.",RoomReward.ChronoCache,quiet:true) });
            levels.Add(new[] {
                Issue("inspection-maze","index","Cross Index","Tall stacks break sightlines between the two aisles.",RoomReward.AmmunitionCache),
                Issue("power","spool","Spool Transfer","The reel drive exposes both sides of the gallery.",RoomReward.ChronoCache)
            });
            levels.Add(new[] { Issue("junction","relay","Recall Relay","Follow the overhead relay around the interrupted line.",RoomReward.ChronoCache) });
            levels.Add(new[] {
                Issue("tactical","audit","Audit Theatre","The raised hearing booth overlooks the main floor.",RoomReward.PriorityProtocol,1),
                Issue("lockdown","vault","Sealed Folios","Find cover between the bulkhead registers.",RoomReward.MedicalSupplies)
            });
            levels.Add(new[] { Issue("transit","cold","Cold Storage","A film vault with long alternate aisles.",RoomReward.AmmunitionCache,1) });
            levels.Add(new[] { Issue("shaft","negative","Negative Shaft","Change your working surface to cross the vertical contact sheet.",RoomReward.ChronoCache,1) });
            levels.Add(new[] { Issue("cargo","dispatch","Late Dispatch","Dispatch closes the short routes as the shift ends.",RoomReward.PriorityProtocol,1) });
            levels.Add(new[] { Issue("processing","seal","Checksum Gate","Last supply stop. The next floor has gone off air.",RoomReward.MedicalSupplies,quiet:true) });
            LegacyRegistrar = Annex("atrium", "registrar", "Office of the Registrar", "An Annex keeper bound to the record clock.", true);
            levels.Add(new[] { Issue("atrium", "dead-air", "DEAD AIR", "Follow the broadcast into a sphere. Bring its signal back on-beat.", RoomReward.None, quiet: true) });
            var plan = new RoutePlan(levels.ConvertAll(level => new List<RouteNode>(level).ToArray()).ToArray());
            if (!contracts) return ExpandAnnex(plan);
            var alternateRng = new System.Random(unchecked(seed ^ 0x42595053));
            var contracted = RoomRewardChoices.Build(plan, seed, (original, index) =>
            {
                // Surprise side room, not a reskin of the same approach. Keep the same
                // authored opening size and a valid depth (Act II has its own identity pool).
                var alternatives = new List<RoomDefinition>();
                var fresh = new List<RoomDefinition>();
                foreach (var room in library)
                {
                    if (room == null || room.IsQuiet || room.Prefab == original.Room.Prefab ||
                        room.Category is RoomCategory.Entry or RoomCategory.Containment or RoomCategory.Executor ||
                        room.Prefab.SocketOpening != original.Room.Prefab.SocketOpening || room.Variants.Length == 0) continue;
                    if (original.Deck==1 && !room.AllowsDepth(Mathf.Clamp(index+1,2,4))) continue;
                    alternatives.Add(room);
                    if (!used.Contains(room.Id)) fresh.Add(room);
                }
                var pool = fresh.Count>0 ? fresh : alternatives;
                if (pool.Count==0)
                    throw new InvalidOperationException("No compatible side room for "+original.Room.Id);
                var template = pool[alternateRng.Next(pool.Count)];
                used.Add(template.Id);
                var variant = Mathf.Clamp(original.Variant,0,template.Variants.Length-1);
                var side = original.Deck==2 ? Annex(template.Id,"branch-"+index+"-"+template.Id,
                    "Annex / "+template.Title,template.Description) : template;
                return new RouteNode(original.Id+100000, original.Depth, side,variant,RoomReward.None, original.Deck);
            });
            return ExpandAnnex(contracted);
        }

        private static RoutePlan ExpandAnnex(RoutePlan plan)
        {
            // Door choices are equally weighted before the player selects one.
            float firstBudget = 0f;
            int annexRooms = 0;
            for (var depth = 0; depth < plan.Count; depth++)
            {
                var options = plan.At(depth);
                if (depth < SecurityLength)
                {
                    foreach (var node in options)
                        firstBudget += (float)node.Room.Variants[node.Variant].Markers.Length / options.Count;
                }
                else if (!options[0].Room.IsQuiet) annexRooms++;
            }

            var target = Mathf.RoundToInt(firstBudget * 2f);
            var roomIndex = 0;
            for (var depth = SecurityLength; depth < plan.Count; depth++)
            {
                var options = plan.At(depth);
                if (options[0].Room.IsQuiet) continue;
                var count = target * (roomIndex + 1) / annexRooms - target * roomIndex / annexRooms;
                foreach (var node in options) node.Room.ExpandAnnex(count);
                roomIndex++;
            }
            return plan;
        }

        public void Dispose()
        {
            foreach (var room in _temporary)
                if (room != null) UnityEngine.Object.Destroy(room);
            _temporary.Clear();
        }
    }
}
