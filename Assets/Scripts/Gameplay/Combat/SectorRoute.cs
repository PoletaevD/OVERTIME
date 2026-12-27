using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Overtime
{
    internal sealed partial class SectorRoute : MonoBehaviour
    {
        [SerializeField] private EncounterController[] _rooms;
        [SerializeField] private RoomDefinition[] _library;
        [SerializeField] private RoomDefinition _executorChamber;
        [SerializeField] private RouteTransfer _transfer;
        [SerializeField] private bool _seamless;
        [SerializeField, Tooltip("Use typed procedural department rooms; requires the complete Blender kit.")] private bool _useDepartmentRooms = false;
        [SerializeField] private Texture _rewardIcons;
        [SerializeField] private GameObject[] _pickupModels;
        [SerializeField, HideInInspector] private Sprite[] _ammoIcons; // Retained for the old room builder.
        [SerializeField] private TemporalProjectileEmitter _enemyProjectiles;
        [SerializeField] private RunProgression _progression;
        [SerializeField] private WeaponDefinition[] _secondaryOptions;
        [SerializeField, Min(0f)] private float _lightEnemyEnergy = 10f;
        [SerializeField, Min(0f)] private float _heavyEnemyEnergy = 17f;

        private readonly HashSet<int> _paidRooms = new();
        // Cue acknowledged once per run, outside the reversible combat timeline.
        private readonly HashSet<(int room, int phase)> _paidPhases = new();
        private bool _draftAtExit;
        private RouteNode[] _contractOptions;
        private sealed class ContractEntitlement
        {
            internal RoomRuntime Origin;
            internal RouteNode Node;
            internal int SourceId;
            internal bool Approach;
            internal Vector3 Preferred;
            internal RoomReward Reward;
            internal WeaponInstance Gun;
            internal long Key => EncounterLoot.ContractAwardKey(SourceId, Approach);
            internal int DraftId => Approach ? unchecked(SourceId + 2000000) : SourceId;
        }
        private readonly List<ContractEntitlement> _pendingContractAwards=new();
        private readonly HashSet<long> _contractEntitlements=new();
        private double _nextContractPlacement;
        internal int UndeliveredContractAwards => _pendingContractAwards.Count;
        private bool _useRoomContracts;
        private bool UseRoomContracts => _seamless && _campaign != null && _useRoomContracts;
#if UNITY_EDITOR
        [SerializeField] private RoomRuntime _executorTestRoom;
        private RoomDefinition _crossfirePilot;
#endif
        private MeridianCampaign _campaign;
        private RoomDefinition _orientationRoom;
        private SecurityEnemy _wallCrawlerPoolPrefab;
        internal MeridianOrientation Orientation { get; private set; }
        private RouteNode[] _visited;
        private Bounds[] _visitedBounds;
        private readonly Pose[] _candidatePlacements = new Pose[2];
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private RoomRuntime _activeRoom;
        private RouteNode _next;
        private RoomRuntime _stagedRoom;
        private RoomRuntime _certifiedDestination;
        private RoomRuntime _certifiedForInstall;
        private VendingShop _certifiedSupply;
        private TemporalActor[] _certifiedFractures;
        private int _certifiedBranch=-1;
        private RoutePassage _passage;
        private EncounterLoot _loot;
        private VendingShop _vending;
        private WeaponDefinition[] _lootDefinitions;
        private readonly WeaponLootRoll _lootRoll = new();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private int _debugReward;
        private int _debugLootId = 1000000;
#endif

        internal RoomRuntime ActiveRoom => _activeRoom;
        internal CombatWeapon Weapon => _player.Combat.Weapon;

        internal float KillEnergy(SecurityEnemyKind kind)
        {
            return kind is SecurityEnemyKind.Auditor or SecurityEnemyKind.Enforcer ? _heavyEnemyEnergy : _lightEnemyEnergy;
        }

        internal bool SelectingSecondary { get; private set; }
        internal WeaponDefinition[] SecondaryOptions => _secondaryOptions;
        internal int RoomIndex { get; private set; }
        internal int RoomCount => Generated ? Plan.Count : _rooms.Length;
        internal RunProgression Progression => _progression;
        internal EncounterController Current => Generated ? _activeRoom.Encounter : _rooms[RoomIndex];
        internal RoutePlan Plan { get; private set; }
        internal RouteNode CurrentNode => _visited[RoomIndex];
        internal IReadOnlyList<RouteNode> Visited => _visited;
        internal bool Generated => _library is { Length: > 0 };
        internal bool SelectingRoute => Generated && !_seamless && Current.State == EncounterState.RouteSelection;
        internal bool Seamless => _seamless;
        internal bool InPassage => _seamless && _passage != null;
        internal RoutePassage Passage => _passage;
        internal bool VendingOpen => _vending != null && _vending.Opened;
        internal string VendingHint => _vending == null ? string.Empty : _vending.Hint;
        internal WeaponInstance HoveredWeapon => VendingOpen || VendingHint.Length > 0 ? null : _loot?.Hovered;
        internal string LootHint => _loot == null ? string.Empty : _loot.Hint;
        internal bool Transferring { get; private set; }
        internal IReadOnlyList<RouteNode> RouteOptions => _contractOptions ?? Plan.At(RoomIndex + 1);
        internal int EnemiesDefeated { get; private set; }
        internal int PowersUsed { get; private set; }
        internal double Elapsed { get; private set; }
        internal bool Finished { get; private set; }
        internal bool UsesTerminalResults =>
            _seamless && TryGetComponent<MeridianShell>(out var shell) && shell.isActiveAndEnabled;
        internal TemporalProjectileEmitter EnemyProjectiles => _enemyProjectiles;

        internal TemporalActor[] Prepare(TemporalDirector director, PlaygroundPlayer player)
        {
            _director = director;
            _player = player;
            if (Generated)
            {
                if (_seamless)
                {
                    // Arc requisitions augment the room reward pool only, not the authored
                    // starting pistol or the three legacy secondary choices.
                    _lootDefinitions = ArcArmory.AppendTo(Weapon.AuthoredPrimary, _secondaryOptions[0], _secondaryOptions[1], _secondaryOptions[2]);
                    Weapon.StartWithWeapon(_secondaryOptions[2]);
                }

                Plan = new RouteGenerator(_progression.Seed, _library, _seamless ? _executorChamber : null).Generate();
                if (_seamless && gameObject.scene.name == MeridianShell.RunScene && MeridianShell.TakeOrientationRequest())
                {
                    var template = System.Array.Find(_library, x => x != null && x.Id == "checkpoint");
                    _orientationRoom = template.CampaignRoom("orientation", "Orientation Lobby", "Practice or clock in.", true);
                    Plan = new RoutePlan(new[] { new[] { new RouteNode(1,1,_orientationRoom,0,RoomReward.None) } });
                }
                else if (_seamless && _executorChamber != null && gameObject.scene.name == MeridianShell.RunScene)
                {
                    _campaign = new MeridianCampaign();
                    var riskDoors = System.Environment.GetEnvironmentVariable("OVERTIME_RISK_DOORS") == "1";
                    _useRoomContracts = !riskDoors && System.Environment.GetEnvironmentVariable("OVERTIME_ROOM_CONTRACTS") == "1";
                    Plan = _campaign.Compose(Plan, _library, _progression.Seed, contracts:_useRoomContracts);
                    if (riskDoors) Plan = Plan.WithRiskDoorPilot();
                    if ((_useDepartmentRooms || System.Environment.GetEnvironmentVariable("OVERTIME_ROOM_GRAMMAR") == "1") && DepartmentKit.Ready) DepartmentRecipe.Assign(Plan, _progression.Seed);
                }
#if UNITY_EDITOR
                if (_executorTestRoom != null)
                {
                    var node = new RouteNode(8, 1, _executorChamber, 0, RoomReward.None);
                    Plan = new RoutePlan(new[] { new[] { node } });
                    var random = new System.Random();
                    var standard = new[] { Weapon.AuthoredPrimary, _secondaryOptions[0], _secondaryOptions[1], _secondaryOptions[2] };
                    var primary = random.Next(standard.Length);
                    var secondary = (primary + random.Next(1, standard.Length)) % standard.Length;
                    Weapon.StartWithWeapon(standard[primary]);
                    Weapon.DebugEquip(standard[secondary]);
                    Weapon.DebugActivate(0);
                    RefillExecutorTestAmmo();
                }
#endif
                _visited = new RouteNode[Plan.Count];
                _visitedBounds = new Bounds[Plan.Count];
                return PrepareRoom(Plan.At(0)[0]);
            }

            _visited = new RouteNode[_rooms.Length];
            foreach (var room in _rooms)
            {
                room.Prepare();
            }

            return FixedRoomActors();
        }

        internal void Advance(double elapsed, bool interact = false)
        {
            if (Orientation != null)
            {
                if (interact) Orientation.Interact();
                return;
            }
            Elapsed += elapsed;
            if (_vending != null && _vending.Advance(InPassage, interact))
                return; // the E edge belongs to the kiosk, not another pickup
            // Own already-cleared custody independent of transient HUD, life and time state.
            // Re-evaluate the exact successful final-room predicate before a stock exit tick.
            if (_clockOutRoom == null && UseRoomContracts && _pendingContractAwards.Count != 0)
                TryBeginClockOut(Current);
            var heldTerminal = _clockOutRoom != null && _clockOutRoom == _activeRoom;
            var terminalAuthority = heldTerminal && HasClockOutAuthority();
            var terminalExit = heldTerminal && InsideClockOutExit();
            var terminalPickup = terminalAuthority && !terminalExit;
            if (_loot != null)
            {
                _loot.Advance(_player, _director.CanAffectWorld && _director.HasLivingPlayer, InPassage && !heldTerminal,
                    interact && (!heldTerminal || terminalPickup), terminalPickup ? _clockOutActive?.Key : null);
            }

            if (heldTerminal && AdvanceClockOut(interact, terminalAuthority, terminalExit)) return;

            if (UseRoomContracts && _pendingContractAwards.Count>0 && !_director.RewardSelection)
                AdvanceContractAwards();
            // Draft UI can still intentionally suspend traversal. A pending physical placement never does.
            if (UseRoomContracts && _director.RewardSelection && InPassage)return;

            if (InPassage)
            {
                AdvancePassage();
                return;
            }

            var room = Current;
            var before = room.State;
            room.Advance(_director, _player, this);
            if (before == room.State)
            {
                return;
            }

            if (room.State == EncounterState.RewardSelection)
            {
                ClearRoom(room);
            }
            else if (room.State == EncounterState.Completed)
            {
                if (RoomIndex + 1 == RoomCount)
                {
                    _director.SealHistory();
                    CompleteSector();
                    return;
                }

                if (Generated)
                {
                    BeginTransfer(_next, RoomIndex + 1);
                }
                else
                {
                    RoomIndex++;
                    _director.ReplaceEncounter(FixedRoomActors());
                }
            }
        }

        internal void StartRun()
        {
            if (_seamless)
            {
                if (gameObject.scene.name == MeridianShell.RunScene && !TryGetComponent<MeridianShell>(out _))
                {
                    gameObject.AddComponent<MeridianShell>().Bind(this, _director, _player);
                }
                return;
            }

            if (_secondaryOptions is { Length: > 0 })
            {
                SelectingSecondary = true;
                _director.SetRewardSelection(true);
            }
            else
            {
                OpenReward(0);
            }
        }

        internal bool ConfirmSecondary(int choice)
        {
            if (!SelectingSecondary || choice < 0 || choice >= _secondaryOptions.Length || !_player.Combat.Weapon.EquipSecondary(_secondaryOptions[choice]))
            {
                return false;
            }

            SelectingSecondary = false;
            _director.SealHistory();
            if (!OpenReward(0))
            {
                _director.SetRewardSelection(false);
            }

            return true;
        }

        internal bool ConfirmUpgrade(int card)
        {
            if (SelectingSecondary || SelectingRoute || !_director.RewardSelection || !_progression.Confirm(card))
            {
                return false;
            }

            _director.SealHistory();
            if (_clockOutDraft != null)
            {
                _pendingContractAwards.Remove(_clockOutDraft);
                _clockOutDraft = null;
                _clockOutExit.Reset();
                _nextClockOutPlacement = Elapsed;
            }
            if (Current.State == EncounterState.RewardSelection)
            {
                if (UseRoomContracts && InPassage) _director.SetRewardSelection(false);
                else ResolveReward();
            }
            else
            {
                _director.SetRewardSelection(false);
            }

            return true;
        }

        internal bool ConfirmRoute(int choice)
        {
            if (!SelectingRoute || choice < 0 || choice >= RouteOptions.Count)
            {
                return false;
            }

            _next = RouteOptions[choice];
            Current.UnlockExit(_player);
            _director.SetRewardSelection(false);
            return true;
        }

        private void ClearRoom(EncounterController room)
        {
            _activeRoom?.DisableHazards();
            var id = Generated ? CurrentNode.Id : RoomIndex + 1;
            var firstClear = _paidRooms.Add(id);
            if (room.DeadAir != null)
            {
                if (firstClear) EnemiesDefeated++;
                _director.SealHistory();
                room.UnlockExit(_player);
                TryBeginClockOut(room);
                return;
            }
            if (room.Registrar is { } registrar)
            {
                registrar.CommitDestruction();
                if (firstClear) EnemiesDefeated++;
                _director.SealHistory();
                room.UnlockExit(_player);
                return;
            }

            if (room.Boss is { } boss)
            {
                boss.CommitDestruction();
                if (firstClear)
                {
                    EnemiesDefeated++;
                    var drops = _lootRoll.Roll(_progression.Seed, CurrentNode, _lootDefinitions);
                    _loot?.DropWeapons(CurrentNode.Id, drops, _player.ReducedMotion);
                }
                _director.SealHistory();
                if (_seamless && RoomIndex + 1 < RoomCount) OpenPassage();
                else room.UnlockExit(_player);
                return;
            }

            _director.SealHistory();
            var defeated = 0;
            foreach (var enemy in room.Enemies)
            {
                // Deployment can close an irrecoverably obstructed slot so
                // the room remains playable. It was never a defeated actor.
                if (enemy.Health.Alive) continue;
                enemy.CommitDeath();
                defeated++;
            }

            var reward = Generated ? CurrentNode.Reward : RoomReward.None;
            if (firstClear)
            {
                EnemiesDefeated += defeated;
                if (!_seamless)
                {
                    _player.Combat.Weapon.ReplenishRoom(room.ReserveReward);
                }

                if (Generated && CurrentNode.RiskReward == RiskDoorReward.Medical)
                    _loot?.DropRiskMedkit();
                else if (!UseRoomContracts)
                    GrantSupplies(reward);
                _director.CommitPlayerBaseline();
            }

            if (Generated && RoomIndex + 1 == RoomCount)
            {
                room.Complete();
                CompleteSector();
                return;
            }

            if (UseRoomContracts)
            {
                // Contracts add the chosen room perk, supplies or kiosk; they do not erase
                // the released ordinary field-weapon acquisition. PremiumWeapon owns that
                // room's one enhanced weapon reward, and quiet transit still pays no field loot.
                if (firstClear && !CurrentNode.Room.IsQuiet && reward != RoomReward.PremiumWeapon)
                    DropOrdinaryFieldWeapons(id);
                if (firstClear && RoomRewardChoices.IsContract(reward) && reward!=RoomReward.DeluxeVending)
                {
                    QueueContractAward(CurrentNode,reward,false,default);
                    AdvanceContractAwards(force:true);
                }
                if (!_director.RewardSelection) OpenPassage();
                return;
            }

            if (Generated && CurrentNode.Room.IsQuiet)
            {
                ResolveReward();
                return;
            }

            if (_seamless)
            {
                if (CurrentNode.RiskReward == RiskDoorReward.RareWeapon)
                {
                    if (firstClear)
                    {
                        var rare = _lootRoll.RiskDoorWeapon(_progression.Seed, CurrentNode, _lootDefinitions);
                        if (rare != null)
                        {
                            _loot.DropWeapons(id, new[] { rare }, _player.ReducedMotion);
                            _director.Sound(FieldCue.RareLoot, Current.ExitZone.transform.position);
                        }
                    }
                    _draftAtExit = firstClear;
                    OpenPassage();
                    return;
                }
                if (CurrentNode.RiskReward != RiskDoorReward.Medical)
                    DropOrdinaryFieldWeapons(id);
                // Keep the room playable for field pickups. Only the player's capsule
                // crossing the corridor throat may open this draft, never the final shot.
                _draftAtExit = firstClear;
                OpenPassage();
                return;
            }

            if (RoomIndex + 1 == RoomCount || !OpenReward(id, reward == RoomReward.PriorityProtocol))
            {
                ResolveReward();
            }
        }

        private void DropOrdinaryFieldWeapons(int id)
        {
            var drops = _lootRoll.RollAcquisition(_progression.Seed, CurrentNode, _lootDefinitions, LegendaryAcquisition.FieldWeaponReward);
            _loot.DropWeapons(id, drops, _player.ReducedMotion);
            foreach (var gun in drops)
            {
                if (gun.Rarity < WeaponRarity.Rare) continue;
                _director.Sound(FieldCue.RareLoot, Current.ExitZone.transform.position);
                break;
            }
        }

        private void GrantSupplies(RoomReward reward)
        {
            switch (reward)
            {
                case RoomReward.MedicalSupplies:
                    var health = _player.Combat.Health;
                    health.Restore(health.Current + 25);
                    break;
                case RoomReward.ChronoCache:
                    _director.Energy.AddEnergy(35f);
                    break;
                case RoomReward.AmmunitionCache when !_seamless:
                    _player.Combat.Weapon.GrantAmmoCache();
                    break;
            }
        }

        private void ResolveReward()
        {
            if (_seamless)
            {
                OpenPassage();
                return;
            }

            if (Generated && RouteOptions.Count > 1)
            {
                Current.RequestRoute();
                _director.SetRewardSelection(true);
                return;
            }

            if (Generated)
            {
                _next = RouteOptions[0];
            }

            Current.UnlockExit(_player);
            _director.SetRewardSelection(false);
        }

        private bool RewardEligible(RouteNode node, RoomReward reward)
        {
            return reward switch
            {
                RoomReward.PremiumProtocol => _progression.Selection.HasPremium(),
                RoomReward.PremiumWeapon => _lootRoll.CanRollPremium(node,_lootDefinitions),
                RoomReward.DeluxeVending => !RoomRewardChoices.IsMandatory(node) &&
                    !VendingShop.IsBossAntecedent(Plan,RoomIndex+1) && _certifiedBranch>=0 &&
                    ReferenceEquals(node,Plan.At(RoomIndex+1)[_certifiedBranch]),
                _ => RoomRewardChoices.IsContract(reward)
            };
        }

        private void QueueContractAward(RouteNode node,RoomReward reward,bool approach,Vector3 preferred)
        {
            var sourceId=CurrentNode.Id;
            var key=EncounterLoot.ContractAwardKey(sourceId,approach);
            if(!_contractEntitlements.Add(key))return;
            var award=new ContractEntitlement{Origin=_activeRoom,Node=node,SourceId=sourceId,Approach=approach,
                Preferred=preferred,Reward=reward};
            if(reward==RoomReward.PremiumWeapon)
                award.Gun=_lootRoll.RollPremium(_progression.Seed,node,_lootDefinitions,approach);
            _pendingContractAwards.Add(award);
        }

        private void AdvanceContractAwards(bool force=false,bool arrival=false)
        {
            if (_loot==null || !_director.HasLivingPlayer || _director.RewardSelection || !_director.CanAffectWorld ||
                _pendingContractAwards.Count==0 || (!force && Elapsed<_nextContractPlacement))return;
            if(!arrival && Current.State is not (EncounterState.Cleared or EncounterState.RewardSelection))return;
            _nextContractPlacement=Elapsed+.45d;
            // No contract prize or draft in either boss arena or across its threshold.
            if (RoomRewardChoices.IsBossGate(CurrentNode) ||
                (arrival && CurrentNode.Room==_orientationRoom) ||
                (InPassage && RoomRewardChoices.FindBossGate(RouteOptions)!=null))return;
            for(var i=0;i<_pendingContractAwards.Count;i++)
            {
                var award=_pendingContractAwards[i];
                if(!TryDeliverContractAward(award))continue;
                _pendingContractAwards.RemoveAt(i);
                break; // At most one real placement/draft per attempt, no indefinite burst.
            }
            _passage?.SetDeferredPickupNotice(_pendingContractAwards.Count>0);
        }

        private bool TryDeliverContractAward(ContractEntitlement award)
        {
            if(award.Reward==RoomReward.PremiumProtocol)
            {
                // Do not call Open with an empty premium pool; it would claim the award ID.
                return _progression.Selection.HasPremium() && OpenReward(award.DraftId,priority:true,premiumOnly:true);
            }
            // Eligibility already certifies a concrete premium weapon. If a custom catalog corrupts
            // that promise, retain it as undelivered rather than silently paying smaller credits.
            if(award.Reward==RoomReward.PremiumWeapon && award.Gun==null)
            {
                award.Gun=_lootRoll.RollPremium(_progression.Seed,award.Node,_lootDefinitions,award.Approach);
                if(award.Gun==null)return false;
            }
            var carried=award.Origin!=_activeRoom;
            if(!_loot.SpawnContractReward(_player,roomId:award.SourceId,approach:award.Approach,
                preferred:award.Preferred,reward:award.Reward,gun:award.Gun,promotedToArrival:carried))return false;
            if(award.Gun!=null)_director.Sound(FieldCue.RareLoot,_player.transform.position);
            return true;
        }

        private void OpenPassage()
        {
            if (_passage!=null) return;
            var entrance = _activeRoom.Exit;
            var root = new GameObject("MERIDIAN Route Passage");
            root.transform.SetParent(_activeRoom.transform, false);
            root.transform.SetPositionAndRotation(entrance.position - entrance.up * _activeRoom.EntryHeight, entrance.rotation);
            _passage = root.AddComponent<RoutePassage>();
            var options = RouteOptions;
            var boss=UseRoomContracts ? RoomRewardChoices.FindBossGate(options) : null;
            if(boss!=null)
            {
                DiscardUnchosenCertification();
                _contractOptions=new[]{RoomRewardChoices.UnrewardedBossGate(boss)};
                options=_contractOptions;
            }
            // A boss is one real path with the stock informational plaque and corridor finish.
            _passage.Build(_activeRoom, options, _rewardIcons, Weapon,deferSigns:UseRoomContracts && boss==null);
            for (var index = 0; index < options.Count; index++)
            {
                _candidatePlacements[index] = PlanPlacement(options[index], _passage.DestinationSocket(index));
            }

            if (UseRoomContracts && boss==null)
            {
                CertifyRolledSupply(options);
                _contractOptions=RoomRewardChoices.RerollUnavailable(options,_progression.Seed,
                    RoomIndex+1,CurrentNode.Id,RewardEligible);
                _passage.PublishSigns(_activeRoom,_contractOptions,_rewardIcons,Weapon);
            }
            _director.ReplaceEncounter(new TemporalActor[] { _enemyProjectiles });
            Current.UnlockExit(_player);
            _passage.Open(_player.ReducedMotion);
            if(UseRoomContracts&&boss==null)_passage.SetDeferredPickupNotice(_pendingContractAwards.Count>0);
            if (_activeRoom.TryGetComponent<AnnexNightLighting>(out var night))
                night.OpenPassage(_passage);
            _director.SetRewardSelection(false);
        }

        private RoomRuntime BuildSeamlessDestination(RouteNode node,Pose placement)
        {
            var room=Instantiate(node.Room.Prefab,placement.position,placement.rotation,transform);
            room.name=node.Title;
            MeridianHall.Fit(room,node,_progression.Seed,_director,
                AnnexNightLighting.Progress(Plan,RoomIndex+1,node));
            return room;
        }

        private void CertifyRolledSupply(IReadOnlyList<RouteNode> options)
        {
            if(VendingShop.IsBossAntecedent(Plan,RoomIndex+1)) return;
            // Distinct rewards imply at most one rolled Deluxe branch. Use its
            // actual final pose, deck, template, variant, shader-backed office
            // geometry and final closed entry seal. Do not prepare enemies,
            // run world ticks, make a shop, grant an item or open any passage.
            for (var branch=0;branch<options.Count;branch++)
            {
                var node=options[branch];
                if (node.Reward!=RoomReward.DeluxeVending || RoomRewardChoices.IsMandatory(node)) continue;
                RoomRuntime room=null;
                try
                {
                    room=BuildSeamlessDestination(node,_candidatePlacements[branch]);
                    room.SetArrivalSeal(true);
                    // Prepare only local static breakable geometry here. Encounter actors/UI/currency
                    // are not started; this exact geometry and real cabinet survive selection.
                    var fractures=MeridianFracture.AddTo(System.Array.Empty<TemporalActor>(),room,node,_director);
                    var cabinet=VendingShop.ReserveDeluxe(room,node,this,_director,_lootDefinitions);
                    if (cabinet!=null)
                    {
                        _certifiedDestination=room;
                        _certifiedSupply=cabinet;
                        _certifiedFractures=fractures;
                        _certifiedBranch=branch;
                    }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    else Debug.LogWarning($"Deluxe offer withheld before sign: seed {_progression.Seed}, {node.Title}, variant {node.Variant}, branch {branch}.",this);
#endif
                }
                finally
                {
                    if (room!=null)
                    {
                        room.gameObject.SetActive(false);
                        if (_certifiedDestination!=room) Destroy(room.gameObject);
                        Physics.SyncTransforms();
                    }
                }
                return;
            }
        }

        private void DiscardUnchosenCertification()
        {
            if (_certifiedDestination!=null)
            {
                _certifiedDestination.gameObject.SetActive(false);
                Destroy(_certifiedDestination.gameObject);
            }
            _certifiedDestination=null;
            _certifiedForInstall=null;
            _certifiedSupply=null;
            _certifiedFractures=null;
            _certifiedBranch=-1;
        }

        private Pose PlanPlacement(RouteNode node, Pose socket)
        {
            var prefab = node.Room.Prefab;
            if (prefab.SocketOpening != _activeRoom.SocketOpening)
            {
                throw new System.InvalidOperationException($"Incompatible entrance aperture for {node.Room.Id}.");
            }

            var placement = prefab.ConnectEntrance(socket);
            var bounds = node.Interior != null ? node.Interior.Bounds(placement) : prefab.ArenaBounds(placement,node.Deck > 0 && MeridianGallery.Supports(node.Room.Id));
            for (var depth = 0; depth <= RoomIndex; depth++)
            {
                if (bounds.Intersects(_visitedBounds[depth]))
                {
                    throw new System.InvalidOperationException($"The entrance placement for {node.Room.Id} overlaps a visited arena.");
                }
            }

            return placement;
        }

        private void AdvancePassage()
        {
            if (!_director.HasLivingPlayer)
            {
                return;
            }

            var capsule = _player.Capsule;
            var position = capsule.transform.TransformPoint(capsule.center);
            if (_draftAtExit && _passage.transform.InverseTransformPoint(position).z >= 0.55f)
            {
                _draftAtExit = false;
                if (OpenReward(CurrentNode.Id, CurrentNode.Reward == RoomReward.PriorityProtocol)) return;
            }

            if (_stagedRoom == null)
            {
                var branch = _passage.Crossing(position);
                if (branch < 0 || !_passage.Select(branch, _player.ReducedMotion))
                {
                    return;
                }

                _next = RouteOptions[branch];
                var placement = _candidatePlacements[branch];
                if (branch==_certifiedBranch && _next.Reward==RoomReward.DeluxeVending && _certifiedDestination!=null)
                {
                    _stagedRoom=_certifiedDestination;
                    _certifiedForInstall=_stagedRoom;
                    _certifiedDestination=null;
                    _certifiedBranch=-1;
                    _stagedRoom.gameObject.SetActive(true);
                }
                else
                {
                    DiscardUnchosenCertification();
                    _stagedRoom=BuildSeamlessDestination(_next,placement);
                    _certifiedForInstall=_stagedRoom;
                    _certifiedFractures=MeridianFracture.AddTo(System.Array.Empty<TemporalActor>(),_stagedRoom,_next,_director);
                    _certifiedSupply=VendingShop.Reserve(_stagedRoom,_next,this,_director,_lootDefinitions,
                        VendingShop.IsBossAntecedent(Plan,RoomIndex+1));
                }
                _stagedRoom.SetArrivalSeal(false);
                Physics.SyncTransforms();
                if (_next.ApproachReward != RoomReward.None)
                {
                    QueueContractAward(_next,_next.ApproachReward,true,_passage.TurnPoint(branch));
                    AdvanceContractAwards(force:true);
                }
                return;
            }

            if (_director.RewardSelection || !_stagedRoom.HasEntered(position))
            {
                return;
            }

            var previous = _activeRoom;
            _clockOutForcedArrival = false;
            previous.Encounter.Complete();
            _stagedRoom.SetArrivalSeal(true);
            _activeRoom = _stagedRoom;
            _stagedRoom = null;
            _passage = null;
            _contractOptions=null;
            RoomIndex++;
            _visited[RoomIndex] = _next;
            RecordRoomBounds();
            var actors = PrepareEncounter(_next);
            _next = null;
            previous.gameObject.SetActive(false);
            Destroy(previous.gameObject);
            _director.ReplaceEncounter(actors);
            if(UseRoomContracts)AdvanceContractAwards(force:true,arrival:true);
            if(!_director.RewardSelection)Current.Advance(_director,_player,this);
        }

        private bool OpenReward(int reward, bool priority = false, bool premiumOnly = false)
        {
            if (_progression == null || !_progression.Selection.Open(reward, priority, premiumOnly))
            {
                return false;
            }

            _director.SetRewardSelection(true);
            return true;
        }

        private TemporalActor[] PrepareRoom(RouteNode node)
        {
#if UNITY_EDITOR
            if (_executorTestRoom != null) _activeRoom = _executorTestRoom;
            else
#endif
                _activeRoom = Instantiate(node.Room.Prefab, transform.position, Quaternion.identity, transform);
            _activeRoom.name = node.Title;
            if (_seamless)
                MeridianHall.Fit(_activeRoom, node, _progression.Seed, _director,
                    AnnexNightLighting.Progress(Plan, RoomIndex, node));
            if(UseRoomContracts && node.Reward==RoomReward.DeluxeVending)
            {
                // Direct debug travel has no public offer yet; use the same physical commitment
                // against the final clone, or explicitly report the special offer unavailable.
                _activeRoom.SetArrivalSeal(true);
                var fractures=MeridianFracture.AddTo(System.Array.Empty<TemporalActor>(),_activeRoom,node,_director);
                var cabinet=VendingShop.ReserveDeluxe(_activeRoom,node,this,_director,_lootDefinitions);
                _certifiedForInstall=_activeRoom;
                _certifiedFractures=fractures;
                _certifiedSupply=cabinet;
                if(cabinet==null)
                {
                    Debug.LogWarning($"Direct route debug travel: {node.Title} has no supported Deluxe cabinet; no offer was published.",this);
                    node=node.WithReward(RoomReward.None);
                }
            }
            _visited[RoomIndex] = node;
            RecordRoomBounds();
            var actors = PrepareEncounter(node);
            _player.PlaceAt(_activeRoom.Entry.position, _activeRoom.Entry.rotation);
            if (node.Room == _orientationRoom)
            {
                Orientation = gameObject.AddComponent<MeridianOrientation>();
                var target = Orientation.Install(this, _activeRoom, _player, _director);
                System.Array.Resize(ref actors, actors.Length + 1);
                actors[actors.Length-1] = target;
            }
            return actors;
        }

        private void RecordRoomBounds()
        {
            var room = _activeRoom.transform;
            _visitedBounds[RoomIndex] = _activeRoom.ArenaBounds(new Pose(room.position, room.rotation));
        }

        internal void CompleteExecutorPhase(ExecutorPhase phase)
        {
            if (phase != ExecutorPhase.Lockdown) CompletePhase((int)phase);
        }

        internal void CompletePhase(int phase)
        {
            if (!_seamless || !_paidPhases.Add((CurrentNode.Id, phase))) return;
            _director.Sound(FieldCue.Protocol, _player.transform.position);
        }

        private TemporalActor[] PrepareEncounter(RouteNode node)
        {
            if (_campaign != null && _wallCrawlerPoolPrefab == null)
                _wallCrawlerPoolPrefab = WallCrawlerRoster.FindCampaignPrefab(_library);
            var reserved=_certifiedForInstall==_activeRoom;
            var actors=_activeRoom.Prepare(node,_director,_enemyProjectiles,_progression.Seed,_wallCrawlerPoolPrefab);
            if(reserved && _certifiedFractures!=null)
            {
                // Keep the already certified shell and real cabinet. Initial enemy deployment
                // and subsequent destruction now see those solids on the final room clone.
                var before=actors.Length;
                System.Array.Resize(ref actors,before+_certifiedFractures.Length);
                System.Array.Copy(_certifiedFractures,0,actors,before,_certifiedFractures.Length);
            }
            else actors=MeridianFracture.AddTo(actors,_activeRoom,node,_director);
            actors=TemporalDestructionRoom.AddTo(actors,_activeRoom,node,_director);
            if (_seamless && node.Room != _orientationRoom)
            {
                _loot = _activeRoom.gameObject.AddComponent<EncounterLoot>();
                _loot.Prepare(_activeRoom, node, _progression.Seed, this, _director, _pickupModels);
                var mandatorySupply = VendingShop.IsBossAntecedent(Plan, RoomIndex);
                // A staged room already rolled once, including a legitimate no-shop result.
                var cabinet=reserved ? _certifiedSupply
                    : VendingShop.Reserve(_activeRoom,node,this,_director,_lootDefinitions,mandatorySupply);
                _vending=cabinet?.AttachRoom(_activeRoom,node,this,_director,_loot);
                _certifiedForInstall=null;
                _certifiedSupply=null;
                _certifiedFractures=null;
            }
            else
            {
                _vending = null;
            }

            var deployment = _activeRoom.GetComponent<EncounterReinforcements>();
            deployment?.MountTurrets();
            if (deployment != null && deployment.MountGenerator(node) is { } generator)
            {
                System.Array.Resize(ref actors, actors.Length + 1);
                actors[^1] = generator;
            }
            return actors;
        }

        private void BeginTransfer(RouteNode destination, int roomIndex)
        {
            // Generated seamless campaigns normally enter via AdvancePassage. Direct or debug
            // travel keeps stock finishing behavior until a real next threshold is traversed.
            EndClockOut();
            _clockOutForcedArrival = true;
            Transferring = true;
            _director.SetTransfer(true);
            StartCoroutine(Transfer(destination, roomIndex));
        }

        private IEnumerator Transfer(RouteNode destination, int roomIndex)
        {
            var reduced = _player.ReducedMotion;
            _transfer.Fade(true, reduced);
            yield return new WaitForSecondsRealtime(reduced ? 0.05f : RouteTransfer.CloseSeconds);

            _director.DetachEncounter();
            _activeRoom.gameObject.SetActive(false);
            Destroy(_activeRoom.gameObject);
            RoomIndex = roomIndex;
            _contractOptions=null;
            DiscardUnchosenCertification();
            // Debug/forced transitions do not discard an already earned contract entitlement.
            _next = null;
            _director.AttachEncounter(PrepareRoom(destination));

            _transfer.Fade(false, reduced);
            if (reduced)
            {
                yield return null;
            }
            else
            {
                yield return new WaitForSecondsRealtime(RouteTransfer.OpenSeconds);
            }

            Transferring = false;
            _director.SetTransfer(false);
        }

        private void CompleteSector()
        {
            EndClockOut();
            Finished = true;
            _player.SetGameOver(true);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal RoomDefinition[] DebugLibrary => _library;

        internal void DebugUseLegacyFlow()
        {
            _seamless = false;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                var routeHud = root.GetComponentInChildren<RouteSelectionHud>(true);
                if (routeHud != null)
                {
                    routeHud.enabled = true;
                }

                var weaponHud = root.GetComponentInChildren<WeaponSelectionHud>(true);
                if (weaponHud != null)
                {
                    weaponHud.enabled = true;
                }
            }
        }
        internal bool DebugLootWeapon(WeaponId type, WeaponRarity rarity, int modifiers, int seed, bool equip)
        {
            if (_loot == null || Weapon.HasBeatGun || _director.RewardSelection || Finished || !_director.HasLivingPlayer)
            {
                return false;
            }

            var definition = System.Array.Find(_lootDefinitions, candidate => candidate.Id == type);
            if (definition == null || rarity==WeaponRarity.Legendary &&
                LegendaryArmory.SignatureOf(definition.Id)==WeaponSignature.None) return false;
            var random = new System.Random(seed);
            var id = ++_debugLootId;
            var instance = modifiers == 0 ? _lootRoll.Create(random, id, definition, rarity) : _lootRoll.CreateSpecified(random, id, definition, rarity, modifiers);
            if (equip)
            {
                Weapon.DebugEquipInstance(instance);
                _director.SealHistory();
                return true;
            }

            _loot.DebugSpawnWeapon(instance, _player.AimRay.GetPoint(1.8f), _player.ReducedMotion);
            return true;
        }

        internal bool DebugLootRecovery(bool chrono)
        {
            if (_loot == null || _director.RewardSelection || Finished) return false;
            _loot.DebugSpawnRecovery(chrono, _player.AimRay.GetPoint(1.8f));
            return true;
        }

        internal bool RewardClaimed(int id) => _paidRooms.Contains(id);

        internal bool DebugOffer()
        {
            if (!_director.HasLivingPlayer || Finished || _director.RewardSelection || Transferring)
            {
                return false;
            }

            _director.SealHistory();
            return OpenReward(--_debugReward);
        }

#if UNITY_EDITOR
        internal WeaponDefinition[] DebugLegendaryWeapons => System.Array.FindAll(
            _lootDefinitions ?? System.Array.Empty<WeaponDefinition>(),
            definition => definition != null && LegendaryArmory.SignatureOf(definition.Id) != WeaponSignature.None);

        internal bool DebugSpawnLegendary(WeaponDefinition definition, int seed)
        {
            if (_loot == null || Weapon.HasBeatGun) return false;
            var instance = _lootRoll.Create(new System.Random(seed), _debugLootId + 1, definition, WeaponRarity.Legendary);
            if (!_loot.DebugSpawnConsolePickup(_player, instance)) return false;
            _debugLootId++;
            return true;
        }

        internal bool DebugTravelForum()=>DebugTravelProgramme(1,0,82741);
        internal bool DebugTravelProgramme(int deck,int index,int seed)
        {
            if(!CanDebugTravel() || _campaign==null || Orientation!=null || _director.Mode!=TemporalMode.Normal)return false;
            var shell=System.Array.Find(_library,room=>room!=null && room.Id=="cargo");
            if(deck==2){
                shell=null;
                for(int i=0;i<Plan.Count && shell==null;i++)
                    foreach(var option in Plan.At(i))
                        if(option.Deck==2 && option.Interior!=null){shell=option.Room;break;}
            }
            if(shell==null)return false;
            var node=new RouteNode(41002+index+16*(deck-1),RoomIndex+1,shell,0,RoomReward.None,deck);
            node.Interior=new DepartmentRecipe(MeridianVariantCatalog.Get(deck,index),seed);
            BeginTransfer(node,RoomIndex);
            return true;
        }

        internal bool DebugTravelCrossfire()
        {
            if (!CanDebugTravel() || _campaign == null || Orientation != null || _director.Mode != TemporalMode.Normal)
                return false;
            var atrium = System.Array.Find(_library, room => room != null && room.Id == "atrium");
            if (_crossfirePilot == null && atrium != null) _crossfirePilot = atrium.MakeCrossfirePilot();
            if (_crossfirePilot == null) return false;

            // Reserved debug ID avoids colliding with campaign rooms and reward IDs. Stock route remains untouched.
            var node = new RouteNode(41001, RoomIndex + 1, _crossfirePilot, 0, RoomReward.None);
            BeginTransfer(node, RoomIndex);
            return true;
        }
#endif

        internal bool DebugTravelCampaign(int index, int branch)
        {
            if (_campaign == null || !CanDebugTravel() || index < 0 || index >= Plan.Count) return false;
            var options=Plan.At(index);
            if (branch < 0 || branch >= options.Count) return false;
            BeginTransfer(options[branch],index);
            return true;
        }

        internal bool DebugTravelRegistrar()
        {
            if (_campaign?.LegacyRegistrar == null || !CanDebugTravel()) return false;
            var old = Plan.At(Plan.Count - 1)[0];
            BeginTransfer(new RouteNode(old.Id + 25000, old.Depth, _campaign.LegacyRegistrar, 0, RoomReward.None, 2), Plan.Count - 1);
            return true;
        }

        internal bool DebugTravel(int libraryIndex, int variant)
        {
            if (!CanDebugTravel() || libraryIndex < 0 || libraryIndex >= _library.Length)
            {
                return false;
            }

            var room = _library[libraryIndex];
            if (variant < 0 || variant >= room.Variants.Length)
            {
                return false;
            }

            BeginTransfer(new RouteNode(100 + libraryIndex, RoomIndex + 1, room, variant, RoomReward.None), RoomIndex);
            return true;
        }

        internal bool DebugRestartRoom()
        {
            if (!CanDebugTravel())
            {
                return false;
            }

            BeginTransfer(CurrentNode, RoomIndex);
            return true;
        }

        internal bool DebugClearRoom()
        {
            if (!CanDebugTravel() || Current.DeadAir != null || Current.State != EncounterState.Active || _director.Mode != TemporalMode.Normal)
            {
                return false;
            }

            Current.DebugReleaseAll();
            for (var pass = 0; pass < 2; pass++)
            {
                foreach (var enemy in Current.Enemies)
                {
                    if (!enemy.Health.Alive || (pass == 0) != (enemy.Duty == AnnexDuty.Surety))
                    {
                        continue;
                    }

                    // Clear protectors first; an ablative field counts as a separate hit.
                    var hit = _director.DamageTarget(enemy, enemy.Body, 1000f, out _);
                    if (hit.Absorbed && enemy.EscalationShield <= 0f)
                    {
                        _director.DamageTarget(enemy, enemy.Body, 1000f, out _);
                    }
                }
            }

            _director.Advance(0d, default);
            return true;
        }

        internal bool DebugNextRoom()
        {
            if (!CanDebugTravel() || RoomIndex + 1 >= RoomCount)
            {
                return false;
            }

            BeginTransfer(_next ?? RouteOptions[0], RoomIndex + 1);
            return true;
        }

#if UNITY_EDITOR
        internal const int ExecutorTestAmmoMultiplier = 4;
        internal void RefillExecutorTestAmmo() => Weapon.DebugRefill(ExecutorTestAmmoMultiplier);
#endif

        internal bool DebugHasExecutor => _executorChamber != null;

        internal bool DebugTravelToExecutor()
        {
            if (!DebugHasExecutor || !CanDebugTravel() || Current.Boss != null) return false;
            for (int index = 0; index < Plan.Count; index++)
            {
                var node = Plan.At(index)[0];
                if (node.Room != _executorChamber) continue;
                BeginTransfer(node, index);
                return true;
            }
            return false;
        }

        private bool CanDebugTravel()
        {
            return Generated && !Transferring && !InPassage && !Finished && !_director.RewardSelection && !VendingOpen && _director.HasLivingPlayer;
        }
#endif

        private void OnDestroy()
        {
            EndClockOut();
            _campaign?.Dispose();
            if (_orientationRoom != null) Destroy(_orientationRoom);
#if UNITY_EDITOR
            if (_crossfirePilot != null) Destroy(_crossfirePilot);
#endif
        }

        internal void CountMode(TemporalMode mode)
        {
            if (mode != TemporalMode.Normal)
            {
                PowersUsed++;
            }
        }

        internal void Restart()
        {
            if (Orientation != null && TryGetComponent<MeridianShell>(out var shell))
            {
                shell.DepartOrientation(reset:true);
                return;
            }
            var scene = gameObject.scene;
#if UNITY_EDITOR
            if (scene.buildIndex < 0)
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(scene.buildIndex);
        }

        private TemporalActor[] FixedRoomActors()
        {
            var enemies = Current.Enemies;
            var actors = new TemporalActor[enemies.Length + 1];
            enemies.CopyTo(actors, 1);
            actors[0] = _enemyProjectiles;
            return actors;
        }
    }
}
