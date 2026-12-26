using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal enum VendingSku : byte { Weapon, Perk, Health, Chrono, Revive }

    internal interface IVendingShopSession
    {
        bool Opened { get; }
        int Coins { get; }
        int Count { get; }
        VendingShopRow GetRow(int index);
        int RerollCost { get; }
        bool HasRerollableStock { get; }
        bool TryReroll(int quotedCost, out string message);
        bool TryBuy(int index, out string message);
        void Close();
        PlaygroundPlayer Player { get; }
    }

    internal interface IDeluxeVendingShopSession
    {
        bool Deluxe { get; }
    }

    internal readonly struct VendingShopRow
    {
        internal VendingSku Kind { get; }
        internal string Title { get; }
        internal string Description { get; }
        internal string Rarity { get; }
        internal string Unavailable { get; }
        internal int Price { get; }
        internal bool Sold { get; }
        internal WeaponInstance Weapon { get; }
        internal RunUpgradeDefinition Perk { get; }
        internal Sprite Icon => Perk?.Icon;

        internal VendingShopRow(VendingSku kind, string title, string description, string rarity,
            int price, bool sold = false, string unavailable = "", WeaponInstance weapon = null, RunUpgradeDefinition perk = null)
        {
            Kind = kind;
            Title = title;
            Description = description;
            Rarity = rarity;
            Price = price;
            Sold = sold;
            Unavailable = unavailable;
            Weapon = weapon;
            Perk = perk;
        }

        internal VendingShopRow Status(bool sold, string unavailable) =>
            new(Kind, Title, Description, Rarity, Price, sold, unavailable, Weapon, Perk);
    }

    // One cabinet per prepared room. Each shelf is independently
    // paid once. Stock, money and resurrection charges live outside rewind.
    internal sealed class VendingShop : MonoBehaviour, IVendingShopSession, IDeluxeVendingShopSession
    {
        internal const string ModelPath = "Vending/MERIDIAN-Shift-Supply";
        private const float UseDistance = 2.85f;
        private const float UseHalfWidth = .40f;
        private readonly VendingShopRow[] _shelves = new VendingShopRow[11];
        private readonly List<VendingEjection> _paidDrops = new(8);
        private SectorRoute _route;
        private EncounterLoot _loot;
        private TemporalDirector _director;
        private PlaygroundHud _hud;
        private Transform _interaction, _dispense;
        private BoxCollider _cabinet;
        private RoomRuntime _room;
        private VendingServiceStatus _status;
        private VendingEjection _inFlight;
        private VendingPlacement.Site _site;
        private RouteNode _node;
        private WeaponDefinition[] _weapons;
        private VendingPriceTable _prices;
        private int _roomId, _rerolls;
        private float _rerollUnlock;
        public int RerollCost => VendingPriceTable.RerollPrice(_rerolls);
        public bool HasRerollableStock
        {
            get
            {
                for (var i = 0; i < Count; i++)
                    if ((_sold & (1 << i)) == 0 && _shelves[i].Kind is VendingSku.Weapon or VendingSku.Perk) return true;
                return false;
            }
        }
        private ushort _sold;
        private ushort _selling;
        private bool _lockedPlayer;

        public bool Opened { get; private set; }
        public bool Deluxe { get; private set; }
        public PlaygroundPlayer Player => _director?.ControlledPlayer;
        public int Coins => _route?.Progression?.Build?.Coins ?? 0;
        public int Count { get; private set; }
        internal string Hint { get; private set; } = "";
        internal Vector3 ApproachFloor => _site.ApproachFloor;

        private static bool VendorRoom(RouteNode node,RoomRuntime room) =>
            node != null && node.Deck > 0 && node.Room != null &&
            node.Room.Category is not (RoomCategory.Entry or RoomCategory.Executor) &&
            room != null && room.Encounter != null && node.Room.Id is not (DeadAirArena.RoomId or "annex-registrar") && room.Encounter.Boss == null &&
            room.Encounter.Registrar == null && room.Encounter.DeadAir == null;

        internal static bool Eligible(RouteNode node, RoomRuntime room, bool mandatory) =>
            VendorRoom(node,room) && (mandatory || !node.Room.IsQuiet && node.Room.Variants[node.Variant].Markers is { Length: > 0 });

        internal static bool EligibleDeluxePreview(RouteNode node,RoomRuntime room)
        {
            // Preview runs before RoomRuntime.Prepare/AssignEnemies by design. Its actual fitted
            // clone has authored deployment markers but no runtime enemy roster yet.
            if(!VendorRoom(node,room) || node.Reward!=RoomReward.DeluxeVending ||
                RoomRewardChoices.IsMandatory(node) || node.Room.Prefab==null ||
                node.Room.Variants is not { } variants || (uint)node.Variant>=(uint)variants.Length ||
                variants[node.Variant]?.Markers is not { Length: > 0 } selected ||
                room.Markers is not { Length: > 0 } markers ||
                !room.gameObject.scene.IsValid() || !room.gameObject.scene.isLoaded)return false;
            // Mirror the same selected indices RoomRuntime.Prepare will instantiate, on this
            // scene clone, not all prefab nodes nor a synthetic/manual enemy list.
            var seen=new HashSet<int>();
            foreach(var index in selected)
            {
                if((uint)index>=(uint)markers.Length || !seen.Add(index) ||
                    markers[index] is not { Enemy: not null, Point: not null } marker ||
                    marker.Enemy==null || marker.Point==null || !marker.Point.IsChildOf(room.transform))return false;
            }
            return true;
        }

        internal static bool IsBossAntecedent(RoutePlan plan, int index)
        {
            if (plan == null || index < 0 || index + 1 >= plan.Count) return false;
            foreach (var next in plan.At(index + 1))
            {
                if (next?.Room == null) continue;
                if (next.Room.Id is DeadAirArena.RoomId or "annex-registrar" ||
                    next.Room.Prefab?.Encounter?.Boss != null) return true;
            }
            return false;
        }

        // A public Deluxe offer owns the real locked cabinet on the same fitted clone.
        // Its scene object and four guns already exist; there is no after-sign search.
        internal static VendingShop ReserveDeluxe(RoomRuntime room,RouteNode node,SectorRoute route,TemporalDirector director,
            WeaponDefinition[] weapons)
        {
            if (!EligibleDeluxePreview(node,room)) return null;
            var prices=Resources.Load<VendingPriceTable>(VendingPriceTable.ResourcePath);
            var model=Resources.Load<GameObject>(ModelPath);
            if (prices==null || model==null || route.Progression?.Build==null ||
                !TryAnchors(model.transform,out var normalizeFront,out var interaction,out var dispense)) return null;
            var player=director.ControlledPlayer;
            var proofBody=new VendingPlacement.StandingProof(player);
            var seed=route.Progression.Seed;
            var stockSeed=unchecked(seed ^ node.Id*20887 ^ 0x4D455249);
            var guns=DrawGuns(stockSeed,node,weapons,true);
            if (guns.Count!=4) return null;
            var siteRng=new System.Random(unchecked(seed*13007 ^ node.Id*7349 ^ node.Variant*4651 ^ 0x44454C58));
            // Caller supplies the closed-arrival geometry and local fracture shell before this proof.
            if (!VendingPlacement.TryFind(room,node,siteRng,dispense,interaction,proofBody.Eye,false,out var site,true,proofBody)) return null;
            room.SetArrivalSeal(false);
            try
            {
                // The exact same alcove must still work while the real corridor seal is open.
                if (!VendingPlacement.Revalidate(room,node,site,dispense,interaction,proofBody,true,out _)) return null;
            }
            finally { room.SetArrivalSeal(true); Physics.SyncTransforms(); }
            var shop=BuildCabinet(room,node,model,normalizeFront,site,true);
            var perkRng=new System.Random(unchecked(seed*13007 ^ node.Id*7349 ^ node.Variant*4651 ^ 0x56454E44));
            shop.Stock(node,route.Progression,prices,weapons,stockSeed,guns,DrawPerk(perkRng,route.Progression));
            return shop;
        }

        internal static VendingShop Reserve(RoomRuntime room, RouteNode node, SectorRoute route, TemporalDirector director,
            WeaponDefinition[] weapons, bool mandatory)
        {
            if (!Eligible(node,room,mandatory)) return null;
            if (node.Reward==RoomReward.DeluxeVending)
                throw new InvalidOperationException("An advertised Deluxe route must already own its locked cabinet.");
            var prices=Resources.Load<VendingPriceTable>(VendingPriceTable.ResourcePath);
            if (prices==null || route.Progression?.Build==null) return null;
            var seed=route.Progression.Seed;
            var random=new System.Random(unchecked(seed*13007 ^ node.Id*7349 ^ node.Variant*4651 ^ 0x56454E44));
            if (!mandatory && random.NextDouble()>=prices.RoomChance) return null;
            var model=Resources.Load<GameObject>(ModelPath);
            if (model==null || !TryAnchors(model.transform,out var normalizeFront,out var interaction,out var dispense)) return null;
            var player=director.ControlledPlayer;
            var capsule=player?.Capsule;
            if (capsule==null) return null;
            var bodyCentre=capsule.transform.TransformPoint(capsule.center);
            var cameraAboveCentre=Vector3.Dot(player.AimRay.origin-bodyCentre,player.AimUp);
            var standingEye=capsule.height*Mathf.Abs(capsule.transform.lossyScale.y)*.5f+cameraAboveCentre;
            var perk=DrawPerk(random,route.Progression);
            // Preserve the guaranteed ordinary pre-boss shop even when all perks are owned.
            if (perk==null && !mandatory) return null;
            var stockSeed=unchecked(seed ^ node.Id*20887 ^ 0x4D455249);
            var guns=DrawGuns(stockSeed,node,weapons,false);
            if (guns.Count!=2)
            {
                if(mandatory) Debug.LogError($"Shift Supply weapon catalog underfilled in {node.Title}: {guns.Count}.",room);
                return null;
            }
            var proofBody=mandatory?new VendingPlacement.StandingProof(player):default;
            if (!VendingPlacement.TryFind(room,node,random,dispense,interaction,standingEye,mandatory,out var site,false,proofBody))
            {
                if(mandatory)Debug.LogError($"Required Shift Supply has no clear alcove in {node.Title}/{node.Variant}; reserve an authored, certified site.",room);
                return null;
            }
            var shop=BuildCabinet(room,node,model,normalizeFront,site,false);
            shop.Stock(node,route.Progression,prices,weapons,stockSeed,guns,perk);
            return shop;
        }

        private static VendingShop BuildCabinet(RoomRuntime room,RouteNode node,GameObject model,Quaternion normalizeFront,
            in VendingPlacement.Site site,bool deluxe)
        {
            var host=new GameObject(deluxe?"MERIDIAN / Shift Supply Deluxe":"MERIDIAN / Shift Supply");
            host.transform.SetParent(room.transform,false);
            host.transform.SetPositionAndRotation(site.Position,Quaternion.LookRotation(site.Forward,room.transform.up));
            var art=Instantiate(model,host.transform,false);
            art.transform.localPosition=Vector3.zero;
            // Preserve the authored imported root axis; only the outer heading is applied.
            art.transform.localRotation=normalizeFront*art.transform.localRotation;
            foreach(var visualCollider in art.GetComponentsInChildren<Collider>(true))visualCollider.enabled=false;
            var body=host.AddComponent<BoxCollider>();
            body.center=new Vector3(0f,VendingPlacement.Height*.5f,0f);
            body.size=new Vector3(VendingPlacement.Width,VendingPlacement.Height,VendingPlacement.Depth);
            var shop=host.AddComponent<VendingShop>();
            shop.Deluxe=deluxe;
            shop._roomId=node.Id;
            shop._site=site;
            shop._room=room;
            shop._cabinet=body;
            shop._interaction=Find(art.transform,"InteractionPoint");
            shop._dispense=Find(art.transform,"DispenseOrigin");
            shop._status=VendingServiceStatus.Bind(art,Find(art.transform,"CoinSlot"),site.Forward);
            return shop;
        }

        internal VendingShop AttachRoom(RoomRuntime room,RouteNode node,SectorRoute route,TemporalDirector director,EncounterLoot loot)
        {
            if (_room!=room || node.Id!=_roomId || gameObject.transform.parent!=room.transform ||
                Deluxe!=(node.Reward==RoomReward.DeluxeVending) || _route!=null || loot==null)
                throw new InvalidOperationException("A prepared cabinet cannot change rooms, be recreated, or attach twice.");
            _route=route;
            _director=director;
            _loot=loot;
            _hud=director.ControlledPlayer.GetComponentInChildren<PlaygroundHud>(true)??FindAnyObjectByType<PlaygroundHud>();
            if(_hud!=null)VendingShopHud.Attach(_hud,director);
            return this;
        }

        private void Stock(RouteNode node,RunProgression progression,VendingPriceTable prices,WeaponDefinition[] weapons,int stockSeed,
            List<WeaponInstance> guns,RunUpgradeDefinition perk)
        {
            _node = node;
            _weapons = weapons;
            _prices = prices;
            foreach(var gun in guns)Add(QuoteWeapon(gun,prices));
            AddPerk(perk,prices);
            if(Deluxe&&perk!=null)AddPerk(DrawPerk(new System.Random(unchecked(stockSeed ^ 0x5045524B)),progression,perk),prices);
            var copies=Deluxe?2:1;
            for(var i=0;i<copies;i++)Add(new VendingShopRow(VendingSku.Health,"HP SPHERE","Dispenses one healing sphere into the tray.","Supply",prices.HealthPrice));
            for(var i=0;i<copies;i++)Add(new VendingShopRow(VendingSku.Chrono,"CHRONO SPHERE","Dispenses one chrono orb into the tray.","Supply",prices.ChronoPrice));
            var saleRoll=new System.Random(unchecked(stockSeed ^ 0x52455649)).NextDouble();
            if(prices.CanStockRevive(node.Depth,saleRoll))
                Add(new VendingShopRow(VendingSku.Revive,"REVIVAL CHARGE",
                    "Carry up to two. Uses one on a fatal hit only if there is not enough energy to rewind.","Legendary",prices.RevivePrice));
        }

        internal static VendingShopRow QuoteWeapon(WeaponInstance weapon, VendingPriceTable prices) =>
            new(VendingSku.Weapon, weapon.Definition.DisplayName, "Dispenses as a floor pickup.",
                weapon.Rarity.ToString(), prices.WeaponPrice(weapon.Rarity), weapon: weapon);

        private void Add(in VendingShopRow item) => _shelves[Count++] = item;

        private void AddPerk(RunUpgradeDefinition offer, VendingPriceTable prices)
        {
            if (offer != null)
                Add(QuotePerk(offer, prices));
        }

        private static VendingShopRow QuotePerk(RunUpgradeDefinition offer, VendingPriceTable prices) =>
            new(VendingSku.Perk, offer.Title, offer.Description, offer.Rarity.ToString(), prices.PerkPrice(offer.Rarity), perk: offer);

        private bool TryDraftReroll(out VendingShopRow[] stock)
        {
            stock = (VendingShopRow[])_shelves.Clone();
            var seed = unchecked(_route.Progression.Seed * 13007 ^ _node.Id * 7349 ^ (_rerolls + 1) * 65537 ^ 0x524F4C4C);
            var rng = new System.Random(seed);
            var changed = false;
            var weaponCount = 0;
            while (weaponCount < Count && _shelves[weaponCount].Kind == VendingSku.Weapon) weaponCount++;
            var allWeapons = (1 << weaponCount) - 1;
            // Keep each paid weapon and its instance ID. Do not retry for better rarity.
            for (var attempt = 0; (_sold & allWeapons) != allWeapons && attempt < 8; attempt++)
            {
                var guns = DrawGuns(rng.Next(), _node, _weapons, Deluxe);
                if (guns.Count != weaponCount) continue;
                var models = new HashSet<WeaponId>();
                var ids = new HashSet<int>();
                var legendaries = 0;
                var different = false;
                for (var i = 0; i < weaponCount; i++)
                {
                    var gun = (_sold & (1 << i)) == 0 ? guns[i] : _shelves[i].Weapon;
                    models.Add(gun.Definition.Id);
                    ids.Add(gun.InstanceId);
                    if (gun.Signature != WeaponSignature.None) legendaries++;
                    different |= !Array.Exists(_shelves, row => row.Weapon != null && SameOffer(row.Weapon, gun));
                }
                if (!different || models.Count != weaponCount || ids.Count != weaponCount || legendaries > 1) continue;
                for (var i = 0; i < weaponCount; i++)
                    if ((_sold & (1 << i)) == 0) stock[i] = QuoteWeapon(guns[i], _prices);
                changed = true;
                break;
            }

            var excluded = new HashSet<RunUpgradeDefinition>();
            for (var i = 0; i < Count; i++)
                if (_shelves[i].Perk != null) excluded.Add(_shelves[i].Perk);
            for (var i = 0; i < Count; i++)
            {
                if ((_sold & (1 << i)) != 0 || _shelves[i].Kind != VendingSku.Perk) continue;
                var offer = DrawPerk(rng, _route.Progression, excluded: excluded);
                if (offer == null) continue;
                stock[i] = QuotePerk(offer, _prices);
                excluded.Add(offer);
                changed = true;
            }
            return changed;
        }

        private static bool SameOffer(WeaponInstance a, WeaponInstance b)
        {
            if (a.Definition.Id != b.Definition.Id || a.Rarity != b.Rarity || a.Signature != b.Signature ||
                a.HasGlyph != b.HasGlyph || a.HasNativeDeadlineScope != b.HasNativeDeadlineScope || a.Affixes.Count != b.Affixes.Count) return false;
            foreach (var affix in a.Affixes)
            {
                var found = false;
                foreach (var other in b.Affixes)
                    if (other.Kind == affix.Kind && other.Tier == affix.Tier) { found = true; break; }
                if (!found) return false;
            }
            return true;
        }

        internal static List<WeaponInstance> DrawGuns(int stockSeed, RouteNode node, WeaponDefinition[] weapons, bool deluxe)
        {
            var draft = new WeaponLootRoll();
            var lead = new RouteNode(200000 + node.Id, node.Depth, node.Room, node.Variant, RoomReward.None, node.Deck);
            // The first pair is the same immutable ordinary acquisition quote, including
            // the vendor's original one-roll Legendary chance. The extra pair does not reroll rarity promotion.
            var result = new List<WeaponInstance>(draft.RollAcquisition(stockSeed, lead, weapons,
                LegendaryAcquisition.VendingOffer));
            if (result.Count > 1 && result[0].Definition.Id == result[1].Definition.Id) result.RemoveAt(1);
            if (!deluxe || weapons == null) return result;
            var target = 4;
            // Start the extra row in its own ID/seed range. If a custom
            // catalog has conditional rarity/depth models, retry without
            // repeating an offered model or bypassing the normal loot rules.
            for (var attempt = 0; result.Count < target && attempt < 12; attempt++)
            {
                var remaining = Array.FindAll(weapons, item => item != null &&
                    !result.Exists(line => line.Definition.Id == item.Id));
                if (remaining.Length == 0) break;
                var extra = new RouteNode(300000 + node.Id + attempt * 16384, node.Depth, node.Room, node.Variant,
                    RoomReward.None, node.Deck);
                var more = draft.Roll(unchecked(stockSeed ^ 0x44454C58 ^ attempt * 3851), extra, remaining);
                foreach (var gun in more)
                {
                    if (result.Count == target) break;
                    if (!result.Exists(line => line.Definition.Id == gun.Definition.Id)) result.Add(gun);
                }
            }
            return result;
        }

        private static bool TryAnchors(Transform model, out Quaternion normalizeFront,
            out Vector3 interactionOffset, out Vector3 dispenserOffset)
        {
            normalizeFront = Quaternion.identity;
            interactionOffset = Vector3.zero;
            dispenserOffset = Vector3.zero;
            var interaction = Find(model, "InteractionPoint");
            var screen = Find(model, "ScreenOrigin");
            var tray = Find(model, "DispenseOrigin");
            var slot = Find(model, "CoinSlot");
            if (interaction == null || screen == null || tray == null || slot == null) return false;

            // Convert an authored child into the parent of the imported model root,
            // retaining its local axis correction and scale (not its local translation).
            // This models exactly what Place instantiates with localPosition zero.
            Vector3 AuthoredOffset(Transform anchor) => model.localRotation *
                Vector3.Scale(model.localScale, model.InverseTransformPoint(anchor.position));
            var authoredInteraction = AuthoredOffset(interaction);
            var front = Vector3.ProjectOnPlane(authoredInteraction, Vector3.up);
            if (front.sqrMagnitude < .01f)
                front = Vector3.ProjectOnPlane(AuthoredOffset(screen), Vector3.up);
            if (front.sqrMagnitude < .01f) return false;
            normalizeFront = Quaternion.Inverse(Quaternion.LookRotation(front, Vector3.up));
            interactionOffset = normalizeFront * authoredInteraction;
            dispenserOffset = normalizeFront * AuthoredOffset(tray);
            // Refuse malformed or floor-buried sockets, rather than enlarging interaction
            // range or letting a wall bypass or sink below the deck on an invalid import.
            var frontFace = VendingPlacement.Depth * .5f;
            return interactionOffset.y > .55f && interactionOffset.y < VendingPlacement.Height &&
                   interactionOffset.z > frontFace && dispenserOffset.y > .16f &&
                   dispenserOffset.y < VendingPlacement.Height && dispenserOffset.z > frontFace;
        }

        private static Transform Find(Transform parent, string label)
        {
            if (parent.name == label) return parent;
            foreach (Transform child in parent)
                if (Find(child, label) is { } result) return result;
            return null;
        }

        internal static RunUpgradeDefinition DrawPerk(System.Random random, RunProgression progression,
            RunUpgradeDefinition exclude = null, HashSet<RunUpgradeDefinition> excluded = null)
        {
            var catalog = progression?.Catalog;
            var build = progression?.Build;
            if (catalog?.Definitions == null || build == null) return null;
            var eligible = new List<RunUpgradeDefinition>(catalog.Definitions.Length);
            var counts = new int[(int)UpgradeRarity.Legendary + 1];
            foreach (var candidate in catalog.Definitions)
            {
                if (candidate == null || candidate == exclude || excluded?.Contains(candidate) == true || !build.CanAcquire(candidate)) continue;
                eligible.Add(candidate);
                counts[(int)candidate.Rarity]++;
            }
            if (eligible.Count == 0) return null;
            var total = 0d;
            foreach (var item in eligible)
                total += catalog.RarityWeight(item.Rarity) / counts[(int)item.Rarity];
            if (total <= 0d) return null;
            var choice = random.NextDouble() * total;
            foreach (var item in eligible)
            {
                choice -= catalog.RarityWeight(item.Rarity) / counts[(int)item.Rarity];
                if (choice < 0d) return item;
            }
            return eligible[eligible.Count - 1];
        }

        private bool Cleared => _route.ActiveRoom == _room && _room.Encounter.State == EncounterState.Cleared &&
            !_director.IsRewinding && !_route.Transferring && !_route.Finished && _director.HasLivingPlayer;

        internal static bool ProvesUseDistance(Vector3 eye,Vector3 socket) =>
            (eye-socket).sqrMagnitude <= UseDistance*UseDistance;

        internal bool Advance(bool safe, bool interact)
        {
            Hint = "";
            var available = safe && Cleared;
            if (Opened && !available) Close();
            if (_interaction == null || Player == null) return false;
            var ray = Player.AimRay;
            var offset = _interaction.position - ray.origin;
            var depth = Vector3.Dot(ray.direction, offset);
            var near = offset.sqrMagnitude <= UseDistance * UseDistance &&
                       !Physics.Raycast(ray.origin, offset.normalized, offset.magnitude, 1, QueryTriggerInteraction.Ignore);
            _status?.Present(!available, near, interact, Player.ReducedMotion, Player.Input.Focused && !_director.IsRewinding);
            if (Opened) return true;
            if (!available || !near || _hud == null || Player.Suspended || _director.RewardSelection ||
                Player.Combat.Weapon.HasBeatGun || depth <= .12f ||
                (offset - ray.direction * depth).sqrMagnitude > UseHalfWidth * UseHalfWidth) return false;
            Hint = Deluxe ? "Open Shift Supply Deluxe" : "Open Shift Supply";
            return interact && Open();
        }

        private void Update()
        {
            // The simulation driver is suspended when the modal is open. Do
            // not let a stale click buy from a destroyed/restarted encounter.
            if (Opened && !Cleared) Close();
        }

        private bool Open()
        {
            if (!Cleared || _hud == null || Player.Suspended || _director.RewardSelection) return false;
            Opened = true;
            Hint = "";
            _lockedPlayer = true;
            Player.Suspended = true;
            _director.RequireNewFirePress();
            Player.Combat.Weapon.AdvanceAim(1f, false, true);
            Player.SetRewardSelection(true);
            VendingShopHud.Open(_hud, this);
            return true;
        }

        public VendingShopRow GetRow(int index)
        {
            if (index < 0 || index >= Count) return default;
            var row = _shelves[index];
            if(_route==null)return row.Status(false,"Reserved until arrival");
            var sold = (_sold & (1 << index)) != 0;
            return row.Status(sold, sold ? "Sold" : Unavailable(index, row));
        }

        private string Unavailable(int index, in VendingShopRow row)
        {
            var build = _route.Progression.Build;
            if (row.Kind == VendingSku.Revive && !build.CanReceivePurchasedRevive) return "Already carrying two revival charges";
            if (row.Kind == VendingSku.Perk && !build.CanAcquire(row.Perk)) return "No further rank available";
            if (row.Kind is VendingSku.Weapon or VendingSku.Health or VendingSku.Chrono)
            {
                if (_inFlight != null && !_inFlight.Settled) return "Tray is dispensing";
                if (!TryDispenseLanding(index, out _)) return Deluxe ? "Clear the dispensing area" : "Tray blocked";
            }
            return build.CanAfford(row.Price) ? "" : "Not enough credits";
        }

        private bool TryDispenseLanding(int index, out Vector3 landing)
        {
            landing = default;
            if (_dispense == null || (_inFlight != null && !_inFlight.Settled)) return false;
            if (!Deluxe)
            {
                // Use the shelf kind rather than a hard-coded index if the
                // pool is exhausted and a mandatory vendor has no perk left.
                var kind = _shelves[index].Kind;
                var pad = kind == VendingSku.Weapon ? index : kind == VendingSku.Health ? 3 : 4;
                landing = _site.DropFor(pad);
                return VendingEjection.CanLaunch(_dispense.position, landing, _cabinet);
            }

            var count = _site.LandingCount;
            for (var attempt = 0; attempt < count; attempt++)
            {
                var target = _site.LandingAt((index + attempt) % count);
                var free = true;
                foreach (var paid in _paidDrops)
                {
                    if (paid == null || !paid.gameObject.activeInHierarchy) continue;
                    if ((target - paid.transform.position).sqrMagnitude >= .70f * .70f) continue;
                    free = false;
                    break;
                }
                if (!free || !VendingEjection.CanLaunch(_dispense.position, target, _cabinet)) continue;
                landing = target;
                return true;
            }
            return false;
        }

        internal static long TransactionId(int room, int shelf) => ((long)(uint)room << 32) | (uint)(0x56454E00 + shelf);

        public bool TryReroll(int quotedCost, out string message)
        {
            message = "Shift Supply is unavailable";
            if (!Opened || !Cleared || _director.RewardSelection || Player.Combat.Weapon.HasBeatGun) return false;
            if (quotedCost != RerollCost || Time.unscaledTime < _rerollUnlock) { message = "Check the new price"; return false; }
            var wallet = _route.Progression.Build;
            if (!wallet.CanAfford(quotedCost)) { message = "Not enough credits"; return false; }
            if (!HasRerollableStock || !TryDraftReroll(out var next)) { message = "No different equipment available"; return false; }
            var receipt = ((long)(uint)_roomId << 32) | (0x80000000u | (uint)_rerolls);
            if (!wallet.TryPurchase(receipt, quotedCost, () => { Array.Copy(next, _shelves, Count); return true; })) return false;
            _rerolls++;
            _rerollUnlock = Time.unscaledTime + .32f;
            _director.SealHistory();
            message = "Equipment refreshed. Sold items stay sold.";
            return true;
        }

        public bool TryBuy(int index, out string message)
        {
            if (!Opened || !Cleared || index < 0 || index >= Count || _director.RewardSelection || Player.Combat.Weapon.HasBeatGun)
            {
                if (Opened && !Cleared) Close();
                message = "Shift Supply is unavailable";
                return false;
            }
            var flag = (ushort)(1 << index);
            if ((_sold & flag) != 0 || (_selling & flag) != 0)
            {
                message = "Sold";
                return false;
            }
            var item = _shelves[index];
            message = Unavailable(index, item);
            if (message.Length != 0) return false;
            _selling |= flag;
            try
            {
                if (!_route.Progression.Build.TryPurchase(TransactionId(_roomId, index), item.Price, () => Deliver(index, item)))
                {
                    message = "Could not complete the purchase";
                    return false;
                }
                _sold |= flag;
                // Paid drops/charges/coins are permanent; new health/ranks are
                // also sealed so an earlier frame cannot undo a paid grant.
                _director.SealHistory();
                message = item.Kind is VendingSku.Weapon or VendingSku.Health or VendingSku.Chrono
                    ? "Dispensed to the tray" : "Purchase complete";
                return true;
            }
            finally
            {
                _selling &= (ushort)~flag;
            }
        }

        private bool Deliver(int index, in VendingShopRow item)
        {
            switch (item.Kind)
            {
                case VendingSku.Weapon:
                    if (!TryDispenseLanding(index, out var weaponLanding) ||
                        !_loot.DispenseVendedWeapon(item.Weapon, _dispense.position, weaponLanding, _cabinet, Player, out _inFlight))
                        return false;
                    if (Deluxe) _paidDrops.Add(_inFlight);
                    return true;
                case VendingSku.Perk:
                    return _route.Progression.TryGrantExternal(item.Perk);
                case VendingSku.Health:
                case VendingSku.Chrono:
                    if (!TryDispenseLanding(index, out var recoveryLanding) ||
                        !_loot.DispenseVendedSupply(item.Kind == VendingSku.Chrono, _dispense.position, recoveryLanding,
                            _cabinet, Player, out _inFlight)) return false;
                    if (Deluxe) _paidDrops.Add(_inFlight);
                    return true;
                case VendingSku.Revive:
                    return _route.Progression.Build.TryAddPurchasedRevive();
                default:
                    return false;
            }
        }

        public void Close()
        {
            if (!Opened) return;
            Opened = false;
            Hint = "";
            if (_lockedPlayer)
            {
                _lockedPlayer = false;
                if (Player != null)
                {
                    _director.RequireNewFirePress();
                    Player.SetRewardSelection(false);
                    Player.Suspended = false;
                }
            }
            VendingShopHud.CloseView(this);
        }

        private void OnDisable() => Close();
    }
}
