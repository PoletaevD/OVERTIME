using System;
using UnityEngine;

namespace Overtime
{
    [Serializable]
    internal sealed class EnemySpawn
    {
        [SerializeField] private SecurityEnemy _enemy;
        [SerializeField] private Transform _point;
        [SerializeField] private Transform[] _patrol;
        [SerializeField] private Vector3 _flightHalfExtents;
        [SerializeField] private GameObject _warning;

        internal SecurityEnemy Enemy => _enemy;
        internal Transform Point => _point;
        internal Transform[] Patrol => _patrol;
        internal Vector3 FlightHalfExtents => _flightHalfExtents;
        internal void SetDepartmentPatrolSpace(Vector3 halfExtents) => _flightHalfExtents = halfExtents;
        internal GameObject Warning => _warning;
    }

    internal sealed class RoomRuntime : MonoBehaviour
    {
        [SerializeField] private EncounterController _encounter;
        [SerializeField] private Transform _entry;
        [SerializeField] private Transform _exit;
        [SerializeField] private BoxCollider _arrivalZone;
        [SerializeField] private Vector2 _socketOpening = new(4.8f, 3.6f);
        [SerializeField] private EnemySpawn[] _markers;
        [SerializeField] private Transform[] _ammoSockets = Array.Empty<Transform>();
        [SerializeField] private TemporalActor[] _worldActors = Array.Empty<TemporalActor>();

        internal EncounterController Encounter => _encounter;
        internal ClockPunch Punch { get; private set; }
        internal Transform Entry => _entry;
        internal Transform Exit => _exit;
        internal Vector2 SocketOpening => _socketOpening;
        internal EnemySpawn[] Markers => _markers;
        internal Transform[] AmmoSockets => _ammoSockets;
        internal float EntryHeight => transform.InverseTransformPoint(_entry.position).y;

        internal Pose ConnectEntrance(Pose socket)
        {
            var localRotation = Quaternion.Inverse(transform.rotation) * _entry.rotation;
            var localPoint = transform.InverseTransformPoint(_entry.position);
            var exposedOpening = new Vector3(localPoint.x, 0f, 0f);
            var rotation = socket.rotation * Quaternion.Inverse(localRotation);
            return new Pose(socket.position - rotation * exposedOpening, rotation);
        }

        internal Bounds ArenaBounds(Pose placement, bool planningGallery=false)
        {
            var zone = _encounter.CombatZone;
            var center = transform.InverseTransformPoint(zone.transform.TransformPoint(zone.center));
            var extents = zone.size * 0.5f;
            var entry = transform.InverseTransformPoint(_entry.position);
            var exit = transform.InverseTransformPoint(_exit.position);
            var margin = planningGallery || GetComponentInChildren<MeridianGallery>() != null ? MeridianGallery.Shelf : 0f;
            var minimum = new Vector3(center.x - extents.x - 0.62f - margin, -0.78f, entry.z - 2.2f);
            var maximum = new Vector3(center.x + extents.x + 0.62f, center.y + extents.y + 0.72f, exit.z + 0.28f);
            var bounds = new Bounds(placement.position + placement.rotation * minimum, Vector3.zero);
            for (var corner = 1; corner < 8; corner++)
            {
                var point = new Vector3((corner & 1) != 0 ? maximum.x : minimum.x, (corner & 2) != 0 ? maximum.y : minimum.y, (corner & 4) != 0 ? maximum.z : minimum.z);
                bounds.Encapsulate(placement.position + placement.rotation * point);
            }

            return bounds;
        }

        internal bool HasEntered(Vector3 position)
        {
            var point = transform.InverseTransformPoint(position);
            var arrival = _arrivalZone != null ? _arrivalZone : _encounter.CombatZone;
            return point.z >= 3.75f && arrival.bounds.Contains(position) &&
                   (!TryGetComponent<DepartmentRoom>(out var generated) || generated.ContainsFootprint(position));
        }

        internal void SetArrivalSeal(bool closed)
        {
            transform.Find("Architecture/Arrival Door").gameObject.SetActive(closed);
        }

        internal TemporalActor[] Prepare(RouteNode node, TemporalDirector director, TemporalProjectileEmitter pool, int seed,
            SecurityEnemy crawler = null)
        {
            _encounter.NameRoom(node.Title);
            if (node.Room.Id == DeadAirArena.RoomId)
            {
                _encounter.DeadAir = DeadAirEncounter.Attach(this, director);
                _encounter.DeadAir.Attacks.ScoreSeed = unchecked(seed ^ node.Id * 7919);
                _encounter.AssignEnemies(Array.Empty<SecurityEnemy>());
                _encounter.Prepare();
                Physics.SyncTransforms();
                return new TemporalActor[] { pool, _encounter.DeadAir.Attacks, _encounter.DeadAir.StageMoves, _encounter.DeadAir.Crowd };
            }
            MeridianPracticalLights.Install(this, node);
            var variant = node.Room.Variants[node.Variant];
            if (node.Room.Id == "annex-registrar")
            {
                var registrar = MeridianRegistrar.Attach(this, director, node.Id * 10000 + 99, seed);
                _encounter.Registrar = registrar;
                MeridianBossScenery.InstallRegistrar(this);
                Physics.SyncTransforms();
                MeridianArenaResponse.Install(this, registrar);
                _encounter.AssignEnemies(Array.Empty<SecurityEnemy>());
                _encounter.Prepare();
                return new TemporalActor[] { pool, registrar };
            }
            if (_encounter.Boss is { } boss)
            {
                boss.Bind(director, pool, node.Id * 10000 + 99, seed);
                MeridianBossScenery.Install(boss.Arena);
                MeridianArenaResponse.Install(boss);
                _encounter.AssignEnemies(Array.Empty<SecurityEnemy>());
                _encounter.Prepare();
                return new TemporalActor[] { pool, boss };
            }

            var markers = variant.Markers;
            var enemies = new SecurityEnemy[markers.Length];
            var signals = new GameObject[markers.Length];
            var reinforcement = gameObject.AddComponent<EncounterReinforcements>();
            if (!node.Room.IsQuiet && node.Room.Category != RoomCategory.Entry && HazardCount(variant.HazardMask) < 2 &&
                TryGetComponent<MeridianHall>(out var hall)) Punch = hall.AddTimecard(node, seed);
            var actors = new TemporalActor[2 + markers.Length + _worldActors.Length + (Punch != null ? 1 : 0)];
            if (Punch != null) actors[actors.Length-1] = Punch;
            actors[0] = pool;
            actors[1] = reinforcement;
            _worldActors.CopyTo(actors, 2);
            var hazardIndex = 0;
            foreach (var actor in _worldActors)
            {
                if (actor is ArenaMechanism mechanism)
                {
                    mechanism.Bind(director, _encounter);
                }
                else if (actor is ArenaHazard hazard)
                {
                    hazard.Bind(director, _encounter, (variant.HazardMask & (1 << hazardIndex)) != 0);
                    hazardIndex++;
                }
            }

            bool reader = node.Deck == 2 && node.Room.Id is not ("annex-spool" or "annex-vault" or "annex-dispatch");
            bool ward = node.Deck == 2 && node.Room.Id is not ("annex-index" or "annex-cold" or "annex-negative");
            WallCrawlerRoster.TryPick(node,seed,_markers,crawler,transform,reader,ward,out var crawlerSlot,out var crawlerPose);
            // Every authored Enforcer room also contains an ordinary ground Guard asset.
            var guard = node.Deck == 1 ? Array.Find(_markers, s => s?.Enemy != null && s.Enemy.Kind == SecurityEnemyKind.Guard)?.Enemy : null;
            for (var index = 0; index < markers.Length; index++)
            {
                var markerIndex = markers[index];
                var marker = _markers[markerIndex];
                var isCrawlerSlot = index == crawlerSlot;
                var template = isCrawlerSlot ? crawler : marker.Enemy;
                bool alternate = template.Kind == SecurityEnemyKind.Enforcer && node.Deck > 0 &&
                    FieldOrders.AlternateEnforcer(seed, node.Id, node.Variant, index);
                if (alternate && node.Deck == 1 && guard != null) template = guard;
                var enemy = Instantiate(template,
                    isCrawlerSlot ? crawlerPose.position : marker.Point.position,
                    isCrawlerSlot ? crawlerPose.rotation : marker.Point.rotation, transform);
                // Keep the original marker IDs; extra slots use the remaining two-digit target mask space.
                var repeated = index >= variant.OriginalCount;
                var rewardSlot = repeated ? _markers.Length + index - variant.OriginalCount : markerIndex;
                var rewardId = node.Id * 10000 + node.Variant * 100 + rewardSlot + 1;
                enemy.BindEncounter(director, pool, rewardId, isCrawlerSlot ? Array.Empty<Transform>() : marker.Patrol,
                    isCrawlerSlot ? Vector3.zero : marker.FlightHalfExtents, seed);
                if (alternate && node.Deck >= 2)
                    enemy.GetComponent<ComplianceEnforcerRig>().EquipLauncher();
                if (isCrawlerSlot && marker.Warning != null && marker.Warning.transform != marker.Point)
                    marker.Warning.transform.position += crawlerPose.position - marker.Point.position;
                if (reader && enemy.Kind == SecurityEnemyKind.Auditor)
                {
                    enemy.ConfigureAnnex(index);
                    reader = false;
                }
                if (ward && enemy.Kind == SecurityEnemyKind.Guard)
                {
                    enemy.ConfigureAnnex(index);
                    ward = false;
                }
                enemies[index] = enemy;
                signals[index] = repeated && marker.Warning != null
                    ? Instantiate(marker.Warning, marker.Point.position, marker.Warning.transform.rotation, marker.Warning.transform.parent)
                    : marker.Warning;
                actors[2 + _worldActors.Length + index] = enemy;
            }

            SecurityEnemy.AssignAnnexSpecialist(node, seed, enemies, _worldActors);
            SecurityEnemy.AssignPlant(node, seed, enemies, _worldActors);
            SecurityEnemy.AssignReturnToSender(node, enemies, _encounter.CombatZone);
            bool legacyOrderAssigned = false;
            if (node.Deck > 0 && node.Room.Category != RoomCategory.Entry)
            {
                int eligible = 0;
                int initial = Mathf.Min(variant.InitialActive, enemies.Length);
                for (int index = 0; index < initial; index++)
                    if (enemies[index].Duty == AnnexDuty.None && !enemies[index].IsReturnToSender && FieldOrders.Eligible(enemies[index].Kind)) eligible++;
                var order = FieldOrder.Commander;
                int slot = node.Depth > 1 && !node.Room.IsQuiet && enemies.Length >= 2
                    ? FieldOrders.PickCommander(seed, node.Id, node.Deck, eligible) : -1;
                if (slot < 0) slot = FieldOrders.Pick(seed, node.Id, node.Deck, eligible, out order);
                if (slot >= 0)
                    for (int index = 0; index < initial; index++)
                        if (enemies[index].Duty == AnnexDuty.None && !enemies[index].IsReturnToSender && FieldOrders.Eligible(enemies[index].Kind) && slot-- == 0)
                        {
                            enemies[index].ConfigureFieldOrder(order);
                            legacyOrderAssigned = true;
                            break;
                        }
            }
            var securityTactics = new SecurityTactics(enemies);
            foreach (var enemy in enemies)
            {
                enemy.BindSecurityTactics(securityTactics);
                enemy.ConfigureEscalation(node, seed);
            }

            if (!legacyOrderAssigned && node.Deck > 0 && !node.Room.IsQuiet && node.Room.Category != RoomCategory.Entry)
            {
                int eligible = 0;
                int initial = Mathf.Min(variant.InitialActive, enemies.Length);
                for (int index = 0; index < initial; index++)
                    if (enemies[index].EligibleForSupplementalFieldOrder) eligible++;
                int slot = FieldOrders.PickSupplemental(seed, node.Id, node.Deck, eligible,
                    legacyOrderAssigned, out var order);
                if (slot >= 0)
                    for (int index = 0; index < initial; index++)
                        if (enemies[index].EligibleForSupplementalFieldOrder && slot-- == 0)
                        {
                            enemies[index].ConfigureFieldOrder(order);
                            break;
                        }
            }

            reinforcement.Configure(enemies, signals, variant, director, this,
                unchecked(seed ^ node.Id * 7919 ^ node.Variant * 104729));
            _encounter.AssignEnemies(enemies);
            _encounter.SetReinforcements(reinforcement);
            _encounter.Prepare();
            return actors;
        }

        internal TemporalActor[] WorldActors => _worldActors;

        internal int HazardCount(int mask)
        {
            var count = 0;
            var index = 0;
            foreach (var actor in _worldActors)
            {
                if (actor is ArenaHazard)
                {
                    count += (mask >> index) & 1;
                    index++;
                }
            }

            return count;
        }

        internal void DisableHazards()
        {
            if (Punch != null) Punch.Disarm();
            foreach (var actor in _worldActors)
            {
                if (actor is ArenaHazard hazard)
                {
                    hazard.Disarm();
                }
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (_markers == null)
            {
                return;
            }

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(_entry.position, 0.42f);
            Gizmos.DrawRay(_entry.position, _entry.forward * 1.8f);
            Gizmos.DrawWireSphere(_exit.position, 0.42f);
            Gizmos.DrawRay(_exit.position, _exit.forward * 1.8f);
            var zone = _encounter.CombatZone;
            var matrix = Gizmos.matrix;
            Gizmos.matrix = zone.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(zone.center, zone.size);
            Gizmos.matrix = matrix;
            Gizmos.color = Color.yellow;
            foreach (var socket in _ammoSockets)
            {
                Gizmos.DrawWireSphere(socket.position, 0.27f);
            }

            Gizmos.DrawWireSphere(_exit.position - _exit.forward * 1.7f + _exit.right * 1.3f, 0.46f);
            Gizmos.DrawWireSphere(_exit.position - _exit.forward * 1.7f - _exit.right * 1.3f, 0.46f);
            foreach (var marker in _markers)
            {
                if (marker.Point == null || marker.Enemy == null)
                {
                    continue;
                }

                Gizmos.color = marker.Enemy.Kind == SecurityEnemyKind.Drone ? Color.cyan : new Color(1f, 0.5f, 0.2f);
                var position = marker.Point.position;
                Gizmos.DrawWireSphere(position, 0.35f);
                Gizmos.DrawRay(position, marker.Point.forward * 0.9f);
                if (marker.Enemy.Kind == SecurityEnemyKind.Drone)
                {
                    Gizmos.DrawWireCube(position, marker.FlightHalfExtents * 2f);
                }

                foreach (var waypoint in marker.Patrol)
                {
                    Gizmos.DrawLine(position, waypoint.position);
                    position = waypoint.position;
                }
            }
        }
#endif
    }
}
