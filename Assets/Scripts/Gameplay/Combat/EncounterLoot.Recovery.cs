using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed partial class EncounterLoot
    {
        private sealed class Supply
        {
            internal bool Chrono, Coin, PendingRoll;
            internal bool Heavy;
            internal double ChanceDraw, KindDraw;
            internal long CoinKey;
            internal SecurityEnemy Source;
            internal float BossThreshold;
            internal bool Paid;
            internal Transform Model;
            internal Transform Face;
        }

        private const float OrbCharge = 15f;
        private const int KitHealth = 20;
        private const float CommonSupplyChance = .17f;
        private const float HeavySupplyChance = .30f;
        private const double ChronoShare = .56d;
        private const float BossMinSpacing = .21f;
        private const float BossMaxSpacing = .29f;
        private readonly List<Supply> _supplies = new(12);
        private RunUpgradeState _build;
        private TemporalDirector _director;
        private SectorRoute _route;
        private CombatHealth _boss;
        private System.Random _lootRandom;
        private float _nextGate;
        private float _supplyClock;

        private void PrepareRecovery(RouteNode node, int seed, SectorRoute route, TemporalDirector director)
        {
            _route = route;
            _director = director;
            _build = route.Progression.Build;
            // A separate deterministic stream: neither the route nor the next protocol
            // changes because a player collected a drop or rewound over a kill.
            _lootRandom = new System.Random(unchecked(seed * 613 ^ node.Id * 7919 ^ node.Variant * 29 ^ 0x52455354));
            var encounter = _room.Encounter;
            _boss = encounter.Boss != null ? encounter.Boss.Health : encounter.Registrar?.Health;
            if (_boss != null)
            {
                _nextGate = 1f - GateSpacing();
                _boss.Damaged += OnBossDamage;
                return;
            }

            // Freeze random draws per authored enemy, not the build: perk levels are sampled at
            // the first real kill. Rewinding never rerolls the result or restores a paid credit.
            var coins = new System.Random(unchecked(seed*193 ^ node.Id*4093 ^ node.Variant*79 ^ 0x434F494E));
            for(var index=0; index<encounter.Enemies.Length; index++)
            {
                var enemy=encounter.Enemies[index];
                var heavy = enemy.Kind is SecurityEnemyKind.Auditor or SecurityEnemyKind.Enforcer;
                _supplies.Add(new Supply { Source=enemy, Heavy=heavy, PendingRoll=true, ChanceDraw=_lootRandom.NextDouble(), KindDraw=_lootRandom.NextDouble() });
                long key=((long)node.Id << 32) | (uint)index;
                _supplies.Add(new Supply { Source=enemy, Coin=true, CoinKey=key, PendingRoll=true, ChanceDraw=coins.NextDouble() });
            }

            // Existing cache slots are now in-room resources, not inventory credits.
            if (node.Reward is RoomReward.AmmunitionCache or RoomReward.ChronoCache)
            {
                Physics.SyncTransforms();
                var sockets = _room.AmmoSockets;
                var position = sockets.Length == 0 ? RewardPosition(1.7f, 4f) :
                    OnSurface(sockets[_lootRandom.Next(sockets.Length)].position);
                AddRecovery(node.Reward == RoomReward.ChronoCache, position);
            }
        }

        private void OnDestroy()
        {
            if (_boss != null) _boss.Damaged -= OnBossDamage;
        }

        internal static bool ResolveSupply(bool heavy, double roll, double kind, float orbBonus, float medkitBonus, out bool chrono)
        {
            var baseChance=heavy ? HeavySupplyChance : CommonSupplyChance;
            var orbChance=baseChance*ChronoShare*(1d+Mathf.Max(0f,orbBonus));
            var kitChance=baseChance*(1d-ChronoShare)*(1d+Mathf.Max(0f,medkitBonus));
            var total=orbChance+kitChance;
            chrono=kind<orbChance/total;
            return roll < System.Math.Min(1d,total);
        }
        internal static bool TryRollEnemySupply(SecurityEnemyKind kind, float bonus, System.Random random, out bool chrono) =>
            ResolveSupply(kind is SecurityEnemyKind.Auditor or SecurityEnemyKind.Enforcer,
                random.NextDouble(), random.NextDouble(),bonus,bonus,out chrono);
        internal static float CoinDropChance(float bonus) => Mathf.Clamp01(.25f*(1f+bonus));

        private float GateSpacing() => Mathf.Lerp(BossMinSpacing, BossMaxSpacing, (float)_lootRandom.NextDouble());

        private void OnBossDamage(DamageResult damage)
        {
            if (damage.Killed || damage.PreciseAmount <= 0f) return;
            var fraction = _boss.PreciseCurrent / _boss.Maximum;
            if (_room.Encounter.Registrar != null)
            {
                // Match the Registrar's existing pattern and speed changes.
                if (fraction <= MeridianRegistrar.AuditFraction) _route.CompletePhase(1);
                if (fraction <= MeridianRegistrar.FastFraction) _route.CompletePhase(2);
            }

            // Health thresholds, not hit counts. Overlapping bursts and rewinds can
            // neither reroll nor duplicate a gate. Hide unclaimed orbs before the gate.
            while (_nextGate > .04f && fraction <= _nextGate)
            {
                var position = BossLanding();
                var drop = AddRecovery(true, position);
                drop.BossThreshold = _nextGate;
                _nextGate -= GateSpacing();
            }
        }

        private Vector3 BossLanding()
        {
            var zone = _room.Encounter.CombatZone;
            var centre = zone.transform.TransformPoint(zone.center);
            var boss = _room.Encounter.Boss;
            if (boss != null) centre = Vector3.ProjectOnPlane(boss.transform.position - centre, _room.transform.up) + centre;
            var up = _room.transform.up;
            var angle = (float)_lootRandom.NextDouble() * 360f;
            for (var attempt = 0; attempt < 9; attempt++)
            {
                var radial = Quaternion.AngleAxis(angle + attempt * 137.5f, up) * _room.transform.forward;
                var probe = centre + radial * (attempt < 5 ? 4.8f : 3.2f);
                if (!zone.bounds.Contains(probe)) continue;
                if (!Physics.Raycast(probe, -up, out var hit, 48f, 1, QueryTriggerInteraction.Ignore)) continue;
                var point = hit.point + up * .52f;
                if (Vector3.Dot(hit.normal, up) > .75f && !Physics.CheckSphere(point, .31f, 1, QueryTriggerInteraction.Ignore)) return point;
            }
            return OnSurface(zone.transform.TransformPoint(zone.center));
        }

        private Supply AddRecovery(bool chrono, Vector3 position)
        {
            var drop = new Supply { Chrono = chrono };
            _supplies.Add(drop);
            SpawnSupply(drop, position);
            return drop;
        }

        private void AdvanceRecovery(PlaygroundPlayer player, bool collect)
        {
            var capsule = player.Capsule;
            var contactRadius = .66f*(1f + _build.Bonus(UpgradeId.PickupMagnet));
            var aim = player.AimRay;
            if (collect) _supplyClock += Time.unscaledDeltaTime;
            for (var i = 0; i < _supplies.Count; ++i)
            {
                var drop = _supplies[i];
                if (drop.Paid) continue;
                if (drop.Source != null)
                {
                    if (!drop.Source.EncounterReady || drop.Source.Health.Alive)
                    {
                        if (drop.Model != null && drop.Model.gameObject.activeSelf) drop.Model.gameObject.SetActive(false);
                        continue;
                    }
                    if (drop.PendingRoll)
                    {
                        drop.PendingRoll=false;
                        bool rolled=drop.Coin ? drop.ChanceDraw < CoinDropChance(_build.Bonus(UpgradeId.CoinChance)) :
                            ResolveSupply(drop.Heavy,drop.ChanceDraw,drop.KindDraw,_build.Bonus(UpgradeId.EnergyOrbChance),_build.Bonus(UpgradeId.MedkitChance),out drop.Chrono);
                        if (!rolled) { drop.Paid=true; continue; }
                    }
                    if (drop.Model == null || !drop.Model.gameObject.activeSelf)
                    {
                        var source = drop.Source.Body;
                        var pos = source.enabled ? source.bounds.center : drop.Source.transform.position;
                        SpawnSupply(drop, OnSurface(drop.Coin ? pos + _room.transform.right*.44f : pos));
                    }
                }
                if (drop.BossThreshold > 0f)
                {
                    var visible = _boss.PreciseCurrent <= drop.BossThreshold * _boss.Maximum;
                    if (visible != drop.Model.gameObject.activeSelf) drop.Model.gameObject.SetActive(visible);
                    if (!visible) continue;
                }
                var item = drop.Model.position;
                var direction = item - aim.origin;
                if (direction.sqrMagnitude > .0001f) drop.Face.rotation = Quaternion.LookRotation(direction, player.AimUp);
                var pulse = player.ReducedMotion ? 0f : Mathf.Sin(_supplyClock * 3.6f + i);
                drop.Face.localPosition = Vector3.up * (.055f * pulse);
                if (!collect) continue;
                var contact = capsule.ClosestPoint(item);
                if ((item - contact).sqrMagnitude > contactRadius * contactRadius ||
                    Physics.Linecast(contact, item, 1, QueryTriggerInteraction.Ignore)) continue;
                if (drop.Coin)
                {
                    if (!player.Combat.Alive) continue;
                    if (_build.CreditCoinOnce(drop.CoinKey,1,out var heals) && heals)
                    {
                        var hp=player.Combat.Health;
                        var previous=hp.Current; hp.RestorePrecise(hp.PreciseCurrent+3f);
                        if(hp.Current>previous) { _director.InvalidatePlayerFrame(); _director.ConfirmRecovery(hp.Current-previous,0f); }
                    }
                }
                else if (!TryCollect(drop.Chrono, player.Combat.Health)) continue;
                drop.Paid = true;
                drop.Model.gameObject.SetActive(false);
            }
        }

        private bool TryCollect(bool chrono, CombatHealth health)
        {
            if (!health.Alive) return false;
            var energy = _director.Energy;
            var hp = health.Current;
            var charge = energy.Current;
            bool ammoGained=false;
            if (chrono)
            {
                energy.AddEnergy(OrbCharge);
                var fraction=_build.Bonus(UpgradeId.OrbMagazine);
                if (fraction>0f && _weapon != null)
                    ammoGained=_weapon.TryCollectOrbAmmo(Mathf.CeilToInt(_weapon.MagazineCapacity*fraction-0.00001f),_build.Powered(Circuit.LiveCircuit));
            }
            else if (hp < health.Maximum) health.Restore(hp + KitHealth);
            else if (_build.Powered(Circuit.SupplyChain) && charge<energy.Maximum) energy.AddEnergy(5f);
            var gained=energy.Current-charge;
            if (health.Current==hp && gained<=0f && !ammoGained) return false;
            _director.InvalidatePlayerFrame();
            _director.ConfirmRecovery(health.Current - hp, gained);
            return true;
        }

        private void SpawnSupply(Supply drop, Vector3 position)
        {
            if (drop.Model != null)
            {
                drop.Model.position = position;
                drop.Model.gameObject.SetActive(true);
                return;
            }
            var tint = drop.Coin ? new Color(.52f,1.9f,2.1f) : drop.Chrono ? new Color(.15f, 2.7f, 4.4f) : new Color(.28f, 3.6f, 1.15f);
            var model = drop.Model = Root(drop.Coin ? "Meridian credit" : drop.Chrono ? "Chrono Orb" : "Medkit", position);
            var face = drop.Face = new GameObject("Recovery beacon").transform;
            face.SetParent(model, false);
            Ring(model, .29f, .018f, tint, true);
            Ring(face, .32f, .017f, tint, false);
            Part(model, new Vector3(0f, -.34f, 0f), new Vector3(.02f, .28f, .02f), _emitter, tint);
            if (drop.Coin)
            {
                var edge=Ring(face,.14f,.044f,tint,false);
                Ring(face,.095f,.016f,tint,false);
                Part(edge,Vector3.zero,new Vector3(.045f,.17f,.035f),_emitter,tint);
                Part(edge,Vector3.zero,new Vector3(.14f,.038f,.035f),_emitter,tint);
            }
            else if (drop.Chrono)
            {
                var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                core.name = "Chrono core";
                core.GetComponent<Collider>().enabled = false;
                core.transform.SetParent(face, false);
                core.transform.localScale = Vector3.one * .31f;
                var renderer = core.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.sharedMaterial = _emitter;
                _colorBlock.SetColor(s_color, tint * .6f);
                renderer.SetPropertyBlock(_colorBlock);
                var orbit = Ring(face, .26f, .027f, new Color(3.2f, 3.8f, 4f), false);
                orbit.localRotation = Quaternion.Euler(55f, 0f, 28f);
            }
            else
            {
                Part(face, Vector3.zero, new Vector3(.46f, .36f, .18f), _shell);
                Part(face, Vector3.back * .105f, new Vector3(.31f, .092f, .038f), _emitter, tint);
                Part(face, Vector3.back * .105f, new Vector3(.092f, .31f, .038f), _emitter, tint);
                Part(face, Vector3.up * .19f, new Vector3(.17f, .047f, .1f), _shell);
            }
        }

        private Transform Ring(Transform root, float radius, float width, Color color, bool floor)
        {
            var line = new GameObject(floor ? "Landing halo" : "Beacon rim").AddComponent<LineRenderer>();
            line.transform.SetParent(root, false);
            line.useWorldSpace = false;
            line.sharedMaterial = _emitter;
            line.shadowCastingMode = ShadowCastingMode.Off;
            _colorBlock.SetColor(s_color, color);
            line.SetPropertyBlock(_colorBlock);
            line.widthMultiplier = width;
            line.loop = true;
            line.positionCount = 32;
            for (int i = 0; i < line.positionCount; i++)
            {
                var t = i * (2f * Mathf.PI / line.positionCount);
                var x = radius * Mathf.Cos(t);
                var y = radius * Mathf.Sin(t);
                line.SetPosition(i, floor ? new Vector3(x, -.48f, y) : new Vector3(x, y, 0f));
            }
            return line.transform;
        }
    }
}
