using System;
using UnityEngine;

namespace Overtime
{
    // One authored slot can change species; room counts, wave order, reward IDs
    // and objective progression remain owned by the original encounter.
    internal static class WallCrawlerRoster
    {
        internal const int FirstDeckWeight = 25;
        internal const int SecondDeckWeight = 33;

        internal static SecurityEnemy FindCampaignPrefab(RoomDefinition[] rooms)
        {
            if (rooms == null) return null;
            foreach (var room in rooms)
            {
                if (room == null || room.Id != "checkpoint" || room.Prefab == null) continue;
                foreach (var marker in room.Prefab.Markers)
                    if (marker?.Enemy is { Kind: SecurityEnemyKind.WallCrawler } prefab) return prefab;
            }
            return null;
        }

        internal static bool Eligible(RouteNode node)
            => node?.Room != null && node.Deck is 1 or 2 && !node.Room.IsQuiet &&
               node.Room.Category is not (RoomCategory.Entry or RoomCategory.Executor) &&
               node.Room.Id is not ("annex-dead-air" or "annex-registrar") &&
               node.Room.Variants[node.Variant].Markers.Length > 0;

        internal static bool Roll(RouteNode node, int seed)
        {
            if (!Eligible(node)) return false;
            return Hash(node, seed) % 100u < (node.Deck == 1 ? FirstDeckWeight : SecondDeckWeight);
        }

        internal static int CandidateRank(SecurityEnemyKind kind, bool alreadyAssignedRole, bool startingWave)
        {
            if (alreadyAssignedRole) return int.MaxValue;
            var order = kind switch
            {
                SecurityEnemyKind.Guard => 0,
                SecurityEnemyKind.Auditor => 2,
                SecurityEnemyKind.Enforcer => 4,
                SecurityEnemyKind.Drone => 6,
                _ => int.MaxValue
            };
            return order == int.MaxValue ? order : order + (startingWave ? 0 : 1);
        }

        internal static bool TryPick(RouteNode node, int seed, EnemySpawn[] sockets, SecurityEnemy crawler,
            Transform room, bool keepReader, bool keepWard, out int index, out Pose pose)
        {
            index = -1;
            pose = default;
            if (crawler == null || crawler.Body is not BoxCollider body || !Roll(node,seed)) return false;
            var variant = node.Room.Variants[node.Variant];
            var slots = variant.Markers;
            if (variant.OriginalCount < slots.Length) Array.Resize(ref slots, variant.OriginalCount);
            var reader = -1;
            var ward = -1;
            var flyer = -1;
            var keepPlantCandidates = SecurityEnemy.PlantFor(node, seed) != AnnexDuty.None;
            var hasAirOrder = SecurityEnemy.SpecialistFor(node, seed) != AnnexDuty.None;
            for (var n = 0; n < slots.Length; n++)
            {
                var kind = sockets[slots[n]].Enemy.Kind;
                if (kind == SecurityEnemyKind.WallCrawler) return false;
                if (keepReader && reader < 0 && kind == SecurityEnemyKind.Auditor) reader = n;
                if (keepWard && ward < 0 && kind == SecurityEnemyKind.Guard) ward = n;
                if (hasAirOrder && flyer < 0 && kind == SecurityEnemyKind.Drone) flyer = n;
            }

            // Rooms are fitted as part of this transfer, before their first physics tick.
            Physics.SyncTransforms();
            var root = crawler.transform;
            var localCenter = root.InverseTransformPoint(body.transform.TransformPoint(body.center));
            var localRotation = Quaternion.Inverse(root.rotation) * body.transform.rotation;
            var size = Vector3.Scale(body.size, body.transform.lossyScale) * .5f - Vector3.one * .026f;
            var preferred = (int)(Mix(Hash(node,seed) ^ 0x9CC2D519u) % (uint)slots.Length);
            var best = int.MaxValue;
            for (var k = 0; k < slots.Length; k++)
            {
                var n = (k + preferred) % slots.Length;
                var spawn = sockets[slots[n]];
                var kind = spawn.Enemy.Kind;
                // The plant chooses a suitable ground seat after this pass. Leave
                // its Guard candidates intact so geometry cannot invalidate our
                // reserved choice; the weighted spider can use another socket.
                var reserved = n == reader || n == ward || n == flyer ||
                    keepPlantCandidates && kind == SecurityEnemyKind.Guard;
                var order = CandidateRank(kind,reserved,n < variant.InitialActive);
                if (order >= best) continue;
                if (!TryGround(spawn,sockets,slots,n,room,crawler.GeometryMask,localCenter,localRotation,size,out var placement))
                    continue;

                index = n;
                best = order;
                pose = placement;
                if (order == 0) break;
            }
            return index >= 0;
        }

        private static bool TryGround(EnemySpawn spawn, EnemySpawn[] sockets, int[] slots, int sourceIndex,
            Transform room, LayerMask geometry, Vector3 center, Quaternion localRotation,
            Vector3 size, out Pose placement)
        {
            placement = default;
            var point = spawn.Point;
            if (point == null) return false;
            var up = room.up;
            // Aerial-only pools may still use the floor beneath a drone socket,
            // but never put a crawler in the air or beneath an unrelated room.
            var range = spawn.Enemy.Kind == SecurityEnemyKind.Drone ? 5.2f : 1.7f;
            if (!Physics.Raycast(point.position + up * .21f, -up, out var hit, range, geometry, QueryTriggerInteraction.Ignore) ||
                !hit.collider.transform.IsChildOf(room) || Vector3.Dot(hit.normal,up) < .88f)
                return false;
            var orient = Vector3.ProjectOnPlane(point.forward,hit.normal);
            if (orient.sqrMagnitude < .04f) orient = Vector3.ProjectOnPlane(room.forward,hit.normal);
            if (orient.sqrMagnitude < .04f) return false;
            var rotation = Quaternion.LookRotation(orient,hit.normal);
            var position = hit.point + hit.normal * WallCrawlerNavigation.Clearance;
            if (Physics.CheckBox(position + rotation * center,size,rotation * localRotation,geometry,QueryTriggerInteraction.Ignore))
                return false;

            // Ground-projected flight sockets may overlap a separate guard/auditor
            // socket even though their authored airborne centers were far apart.
            if (spawn.Enemy.Kind == SecurityEnemyKind.Drone)
            {
                for (var n = 0; n < slots.Length; n++)
                {
                    if (n == sourceIndex || sockets[slots[n]].Enemy.Kind == SecurityEnemyKind.Drone) continue;
                    var offset = sockets[slots[n]].Point.position - position;
                    if (Mathf.Abs(Vector3.Dot(offset,up)) < 1f && Vector3.ProjectOnPlane(offset,up).sqrMagnitude < .9f * .9f)
                        return false;
                }
            }

            placement = new Pose(position,rotation);
            return true;
        }

        private static uint Hash(RouteNode node, int seed)
        {
            unchecked
            {
                // String.GetHashCode is process-randomized; salt by semantic
                // room instead, so choosing the other door cannot reroll this.
                var id = 2166136261u;
                foreach (var c in node.Room.Id) id = (id ^ c) * 16777619u;
                return Mix((uint)seed ^ id ^ ((uint)node.Variant * 0x9E3779B9u) ^ ((uint)node.Deck * 0x85EBCA6Bu));
            }
        }

        private static uint Mix(uint value)
        {
            unchecked
            {
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                return value ^ (value >> 16);
            }
        }
    }
}
