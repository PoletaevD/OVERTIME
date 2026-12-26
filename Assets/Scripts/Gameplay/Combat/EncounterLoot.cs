using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overtime
{
    internal sealed partial class EncounterLoot : MonoBehaviour
    {
        private sealed class GunDrop
        {
            internal WeaponInstance Instance;
            internal GameObject Model;
            internal WeaponAffixVfx Flux;
            internal VendingEjection Ejection;
            internal int? RewardGroup;
            internal long? ClockOutAward;
#if UNITY_EDITOR
            internal bool ConsolePickup;
#endif
        }

        private static readonly int s_color = Shader.PropertyToID("_BaseColor");

        private readonly List<GunDrop> _guns = new(2);
        private readonly HashSet<int> _spawnedWeaponRewards = new();
        private RoomRuntime _room;
        private CombatWeapon _weapon;
        private Material _emitter;
        private Material _shell;
        private GameObject[] _pickupModels;
        private MaterialPropertyBlock _colorBlock;
        private GunDrop _hover;
        private string _hint = string.Empty;

        internal string Hint => _hint;
        internal WeaponInstance Hovered => _hover?.Instance;

        internal void Prepare(RoomRuntime room, RouteNode node, int seed, SectorRoute route, TemporalDirector director, GameObject[] models)
        {
            _room = room;
            _weapon = route.Weapon;
            _pickupModels = models;
            _emitter = Resources.Load<Material>("ARC-01 Bolt");
            _shell = room.Encounter.Gate.transform.Find("Sliding Panel").GetComponent<MeshRenderer>().sharedMaterial;
            _colorBlock = new MaterialPropertyBlock();
            PrepareRecovery(node, seed, route, director);
        }

        internal void DropWeapons(int roomId, WeaponInstance[] rewards, bool reduced)
        {
            if (!_spawnedWeaponRewards.Add(roomId))
            {
                return;
            }

            for (var index = 0; index < rewards.Length; index++)
            {
                var position = RewardPosition(index == 0 ? -1.3f : 1.3f, 1.7f);
                AddGun(rewards[index], position, reduced, roomId);
            }
        }

        internal void Advance(PlaygroundPlayer player, bool collect, bool safe, bool interact, long? clockOutAward = null)
        {
            var aim = player.AimRay;
            AdvanceRecovery(player, collect, clockOutAward);

            GunDrop hover = null;
            var closest = 3.25f;
            foreach (var drop in _guns)
            {
                if (drop.Ejection != null && !drop.Ejection.Settled) continue;
                // Only the active clock-out parcel opts into interaction after the final fight.
                // Stock final boss weapons do not become globally collectable here.
                var eligible = safe || (collect && clockOutAward.HasValue && drop.ClockOutAward == clockOutAward);
#if UNITY_EDITOR
                eligible |= drop.ConsolePickup && collect && _director.Mode == TemporalMode.Normal;
#endif
                if (eligible)
                {
                    Animate(drop.Model, player.ReducedMotion);
                }

                drop.Flux?.PresentPickup(player.CosmeticWorldTime, player.ReducedMotion || !eligible || Time.timeScale <= 0f);
                if (!eligible)
                {
                    continue;
                }

                var offset = drop.Model.transform.position - aim.origin;
                var depth = Vector3.Dot(aim.direction, offset);
                if (depth <= 0f || depth > closest || (offset - aim.direction * depth).sqrMagnitude > 0.34f || Physics.Raycast(aim.origin, offset.normalized, offset.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                closest = depth;
                hover = drop;
            }

            if (hover != _hover)
            {
                _hover = hover;
                _hint = hover == null ? string.Empty : Describe(hover.Instance);
            }

            if (hover != null && interact && _weapon.TryCollectWeapon(hover.Instance, out var previous))
            {
                var position = hover.Model.transform.position;
                hover.Model.SetActive(false);
                Destroy(hover.Model);
                _guns.Remove(hover);
                if (hover.ClockOutAward is long key) _clockOutGunClaims.Add(key);

                if (hover.RewardGroup is int group)
                {
                    for (var index = _guns.Count - 1; index >= 0; index--)
                    {
                        var rejected = _guns[index];
                        if (rejected.RewardGroup != group)
                        {
                            continue;
                        }

                        _guns.RemoveAt(index);
                        RetireGun(rejected.Model, player.ReducedMotion);
                    }
                }

                if (previous != null)
                {
                    var replacement = AddGun(previous, position, player.ReducedMotion);
#if UNITY_EDITOR
                    if (hover.ConsolePickup)
                    {
                        replacement.ConsolePickup = true;
                        replacement.Model.transform.up = hover.Model.transform.up;
                    }
#endif
                }

                _hover = null;
                _hint = string.Empty;
                player.SealLoadout();
            }
        }

        private void RetireGun(GameObject model, bool reduced)
        {
            model.transform.DOKill();
            if (reduced)
            {
                model.SetActive(false);
                Destroy(model);
                return;
            }

            model.transform.DOScale(0f, 0.18f).SetEase(Ease.InBack).SetUpdate(true).SetLink(model).OnComplete(() => Destroy(model));
        }

        private GunDrop AddGun(WeaponInstance instance, Vector3 position, bool reduced, int? rewardGroup = null,
            long? clockOutAward = null)
        {
            var model = BuildGun(instance, position, reduced);
            var drop = new GunDrop
            {
                Instance = instance,
                Model = model,
                Flux = model.GetComponentInChildren<WeaponAffixVfx>(true),
                RewardGroup = rewardGroup, ClockOutAward = clockOutAward
            };
            _guns.Add(drop);
            return drop;
        }

#if UNITY_EDITOR
        internal bool DebugSpawnConsolePickup(PlaygroundPlayer player, WeaponInstance instance)
        {
            var aim = player.AimRay;
            var up = player.Motor.Up;
            var heading = Vector3.ProjectOnPlane(player.CameraRig.Heading, up).normalized;
            if (heading == Vector3.zero) return false;
            Physics.SyncTransforms();
            for (var index = 0; index < 2; index++)
            {
                var probe = aim.origin + heading * (1.8f - .6f * index);
                if (!TryRewardSocket(probe, up, aim.origin, true, out var point, _room.transform))
                    continue;
                if (_room.TryGetComponent<DepartmentRoom>(out var generated) && !generated.ContainsFootprint(point))
                    continue;
                var drop = AddGun(instance, point, player.ReducedMotion);
                drop.Model.transform.up = up;
                drop.ConsolePickup = true;
                return true;
            }

            return false;
        }
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void DebugSpawnWeapon(WeaponInstance instance, Vector3 position, bool reduced)
        {
            AddGun(instance, OnSurface(position), reduced);
        }

        internal void DebugSpawnRecovery(bool chrono, Vector3 position)
        {
            AddRecovery(chrono, OnSurface(position));
        }
#endif

        private string Describe(WeaponInstance instance)
        {
            var definition = instance.Definition;
            var accent = instance.Rarity switch
            {
                WeaponRarity.Legendary => "#FFD47E",
                WeaponRarity.Epic => "#D2B8EF",
                WeaponRarity.Rare => "#96CDFF",
                WeaponRarity.Uncommon => "#94E3CA",
                _ => "#D7E0E0"
            };
            var text = $"<b>{definition.DisplayName}</b>   <color={accent}>{instance.Rarity.ToString().ToUpperInvariant()}</color>\n";
            if (instance.Signature!=WeaponSignature.None)
                text += $"<color=#FFD47E><b>{LegendaryArmory.Name(instance.Signature)}</b> {LegendaryArmory.Detail(instance.Signature)}</color> ";
            if (instance.HasGlyph)
                text += $"<size=74%><b>{GlyphModule.ModifierName}</b> {GlyphModule.ModifierDescription}</size>    ";
            foreach (var affix in instance.Affixes)
            {
                text += $"<size=74%><b>{WeaponModCatalog.Name(affix)}</b> {WeaponModCatalog.Describe(affix,instance)}</size>    ";
            }

            var damage = _weapon.CompareDirect(instance);
            var equippedDamage = _weapon.DisplayDamageFor(_weapon.ActiveSlot);
            var comparison = _weapon.HasSecondary ? $" � replaces {_weapon.ActiveName}" : " � fills slot 2";
            var countLabel = instance.UnlimitedMagazine ? "\u221e" : instance.Stored.Magazine.ToString();
            return text + $"\n{damage:0.#} {CombatWeapon.DisplayDamageLabel(definition.Id)} / trigger ({equippedDamage:0.#} equipped)   {countLabel} MAG   {AmmoName(definition.Id)}\n[E] PICK UP{comparison}";
        }

        internal static string AmmoName(WeaponId type)
        {
            return type switch
            {
                WeaponId.Compliance => "CARBINE CELLS",
                WeaponId.Termination => "SCATTER SHELLS",
                WeaponId.Deadline => "RAIL CELLS",
                WeaponId.Micromanagement => "PULSE COILS",
                WeaponId.Restructuring => "FUSE CELLS",
                WeaponId.ChainOfCommand => "RELAY CELLS",
                WeaponId.Severance => "DISK CORES",
                WeaponId.Overtime => "ECHO CELLS",
            WeaponId.SeveranceMkII => "CHRONO CELLS",
                _ => "PISTOL CELLS"
            };
        }

        private Vector3 RewardPosition(float x, float distance)
        {
            var exit = _room.Exit;
            return OnSurface(exit.position + exit.right * x - exit.forward * distance);
        }

        private Vector3 OnSurface(Vector3 point)
        {
            var up = _room.transform.up;
            if (Physics.Raycast(point + up * 0.25f, -up, out var floor, 48f, 1, QueryTriggerInteraction.Ignore))
            {
                return floor.point + up * 0.52f;
            }

            return point;
        }

        private GameObject BuildGun(WeaponInstance instance, Vector3 position, bool reduced)
        {
            var root = Root(instance.Definition.DisplayName, position);
            var color = instance.Rarity switch
            {
                WeaponRarity.Legendary => new Color(2.45f, 1.18f, .29f),
                WeaponRarity.Epic => new Color(1.1f, 0.4f, 1.5f),
                WeaponRarity.Rare => new Color(0.32f, 0.72f, 1.55f),
                WeaponRarity.Uncommon => new Color(0.29f, 1.2f, 0.61f),
                _ => new Color(1.1f, 1.14f, 1.19f)
            };

            var type = instance.Definition.Type;
            var length = type == WeaponType.SemiAutomatic ? 0.64f : type == WeaponType.Charged ? 1.45f : 1.1f;
            var id = (int)instance.Definition.Id;
            var specialized = ArcFieldArt.BuildPickup(instance, root);
            var hasPickup = specialized != null;
            if (!hasPickup && _pickupModels != null && id < _pickupModels.Length && _pickupModels[id] != null)
            {
                var gun = Instantiate(_pickupModels[id], root, false);
                var model = gun.transform.Find("World Model");
                if (model != null)
                {
                    new WeaponModules(model, _shell).Equip(instance);
                    hasPickup = true;
                }
            }

            if (!hasPickup)
            {
                // A missing model must not hide an otherwise valid affix roll.
                new WeaponModules(root, _shell).Equip(instance, receiverFallback: true);
            }

            if (specialized == null && ArcProfile.IsArc(instance.Definition.Id))
            {
                // A missing cosmetic resource must not make a room reward invisible.
                var accent = ArcProfile.Read(instance.Definition.Id).Color;
                Part(root, Vector3.up * .01f, new Vector3(.21f, .18f, length * .70f), _shell);
                Part(root, Vector3.up * .11f, new Vector3(.16f, .041f, length * .38f), _emitter, accent);
            }
            Part(root, new Vector3(0f, -0.24f, 0f), new Vector3(0.29f, 0.026f, length * 0.87f), _emitter, color);

            if (!reduced)
            {
                root.DOScale(1f, 0.24f).From(0.05f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(root.gameObject);
            }

            LegendarySkinRig.Pickup(root, instance, reduced);
            return root.gameObject;
        }

        private Transform Root(string title, Vector3 position)
        {
            var model = new GameObject(title).transform;
            model.SetParent(transform, false);
            model.position = position;
            return model;
        }

        private void Part(Transform root, Vector3 position, Vector3 scale, Material material, Color? color = null)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.transform.SetParent(root, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Collider>().enabled = false;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (color.HasValue)
            {
                _colorBlock.SetColor(s_color, color.Value);
                renderer.SetPropertyBlock(_colorBlock);
            }
        }

        private void Animate(GameObject model, bool reducedMotion)
        {
            if (!reducedMotion)
            {
                model.transform.Rotate(0f, Time.unscaledDeltaTime * 30f, 0f, Space.Self);
            }
        }
    }
}
