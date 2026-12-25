using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    internal sealed class RoutePassage : MonoBehaviour
    {
        private const float Width = 4.8f;
        private const float Height = 3.6f;
        private const float Wall = 0.36f;
        private const float ForkNear = 2f;
        private const float ForkFar = ForkNear + Width;
        private const float Center = (ForkNear + ForkFar) / 2f;
        private const float BranchCenter = 11f;
        private const float Destination = 16f;

        private readonly Transform[] _panels = new Transform[2];
        private readonly BoxCollider[] _barriers = new BoxCollider[2];
        private Material _shell;
        private Material _accent;
        private int _count;

        internal int Selected { get; private set; } = -1;

        internal void Build(RoomRuntime room, System.Collections.Generic.IReadOnlyList<RouteNode> options, Texture iconAtlas, CombatWeapon weapon,
            bool deferSigns=false)
        {
            _count = options.Count;
            var gate = room.Encounter.Gate.transform;
            var module = gate.parent;
            for (var index = 0; index < module.childCount; index++)
            {
                var item = module.GetChild(index);
                if (item != gate)
                {
                    item.gameObject.SetActive(false);
                }
            }

            _shell = gate.Find("Sliding Panel").GetComponent<MeshRenderer>().sharedMaterial;
            _accent = gate.Find("Sliding Panel/Interlock Light").GetComponent<MeshRenderer>().sharedMaterial;
            FloorAndCeiling(0f, 0f, Width, ForkFar);
            HorizontalWall(0f, ForkFar + Wall * 0.5f, Width + Wall * 2f);

            for (var index = 0; index < 2; index++)
            {
                var sign = index == 0 ? -1f : 1f;
                SideWall(sign * Width * 0.5f, 0f, ForkNear, sign);
                if (index >= _count)
                {
                    SideWall(sign * Width * 0.5f, ForkNear, ForkFar, sign);
                    continue;
                }

                BuildBranch(index, sign, options[index]);
            }
            if (!deferSigns) PublishSigns(room,options,iconAtlas,weapon);
        }

        private bool _published;
        private GameObject _deferredPickupNotice;

        internal void SetDeferredPickupNotice(bool pending)
        {
            if(!pending)
            {
                if(_deferredPickupNotice!=null)_deferredPickupNotice.SetActive(false);
                return;
            }
            if(_deferredPickupNotice!=null){_deferredPickupNotice.SetActive(true);return;}
            var notice=new GameObject("Contract Dispatch / Deferred Pickup",typeof(RectTransform),typeof(Canvas),typeof(Image));
            _deferredPickupNotice=notice;
            var rect=(RectTransform)notice.transform;
            rect.SetParent(transform,false);
            // Non-interactive route status: no reward or phantom branch marker.
            rect.localPosition=new Vector3(0f,2.52f,1.21f);
            rect.localRotation=Quaternion.identity;
            rect.localScale=Vector3.one*.0045f;
            rect.sizeDelta=new Vector2(510f,84f);
            notice.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var matte=notice.GetComponent<Image>();
            matte.color=MeridianPalette.Ink;
            matte.raycastTarget=false;
            Letter(rect,"Status","CONTRACT PAYOUT HELD\nDELIVERS AT NEXT SAFE POINT",Vector2.zero,
                new Vector2(490f,76f),22f,MeridianPalette.Pearl,TextAlignmentOptions.Center,FontStyles.Bold);
        }

        internal void PublishSigns(RoomRuntime room,System.Collections.Generic.IReadOnlyList<RouteNode> options,
            Texture iconAtlas,CombatWeapon weapon)
        {
            if (_published || options.Count!=_count)
                throw new System.InvalidOperationException("Route signs must be published once onto the same fork.");
            _published=true;
            var boards=new RectTransform[_count];
            for (var index=0;index<_count;index++)
                boards[index]=Sign(index==0?-1f:1f,options[index],iconAtlas,weapon);
            if (room.TryGetComponent<MeridianHall>(out _))
                gameObject.AddComponent<MeridianCrossing>().Build(boards, options[0].Deck == 2);
        }

        internal void Open(bool reducedMotion)
        {
            if (!_published) throw new System.InvalidOperationException("Cannot unlock an unsigned fork.");
            for (var index = 0; index < _count; index++)
            {
                OpenPanel(index, reducedMotion);
            }
        }

        internal int Crossing(Vector3 position)
        {
            var point = transform.InverseTransformPoint(position);
            if (Selected >= 0 || point.z <= ForkNear || point.z >= ForkFar || point.y < 0f || point.y > Height || Mathf.Abs(point.x) < Width * 0.5f + 0.65f)
            {
                return -1;
            }

            var branch = point.x < 0f ? 0 : 1;
            return branch < _count && !_barriers[branch].enabled ? branch : -1;
        }

        internal bool Select(int branch, bool reducedMotion)
        {
            if (Selected >= 0 || branch < 0 || branch >= _count || _barriers[branch].enabled)
            {
                return false;
            }

            Selected = branch;
            for (var index = 0; index < _count; index++)
            {
                if (index == branch)
                {
                    continue;
                }

                _barriers[index].enabled = true;
                var panel = _panels[index];
                panel.DOKill();
                if (reducedMotion)
                {
                    panel.localPosition = new Vector3(panel.localPosition.x, Height * 0.5f, Center);
                }
                else
                {
                    panel.DOLocalMoveY(Height * 0.5f, 0.25f).SetUpdate(true).SetLink(gameObject);
                }
            }

            return true;
        }

        internal Pose DestinationSocket(int branch)
        {
            var x = branch == 0 ? -BranchCenter : BranchCenter;
            return new Pose(transform.TransformPoint(new Vector3(x, 0f, Destination)), transform.rotation);
        }

        internal Vector3 CrossingPoint(int branch)
        {
            return transform.TransformPoint(new Vector3((branch == 0 ? -1f : 1f) * 3.35f, 0.9f, Center));
        }

        internal Vector3 TurnPoint(int branch)
        {
            var x = branch == 0 ? -BranchCenter : BranchCenter;
            return transform.TransformPoint(new Vector3(x, 0.9f, Center));
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            for (var branch = 0; branch < _count; branch++)
            {
                var door = CrossingPoint(branch);
                var turn = TurnPoint(branch);
                Gizmos.DrawWireSphere(door, 0.30f);
                Gizmos.DrawLine(door, turn);
                Gizmos.DrawLine(turn, DestinationSocket(branch).position);
            }
        }
#endif

        private void OpenPanel(int index, bool reducedMotion)
        {
            _barriers[index].enabled = false;
            var panel = _panels[index];
            if (reducedMotion)
            {
                panel.localPosition += Vector3.up * Height;
                return;
            }

            panel.DOLocalMoveY(Height * 1.5f, 0.28f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
        }

        private void BuildBranch(int index, float sign, RouteNode destination)
        {
            var inner = BranchCenter - Width * 0.5f;
            var outer = BranchCenter + Width * 0.5f;
            var edge = Width * 0.5f;
            FloorAndCeiling(sign * (edge + outer) * 0.5f, ForkNear, outer - edge, ForkFar);
            FloorAndCeiling(sign * BranchCenter, ForkFar, Width, Destination);
            HorizontalWall(sign * (edge + outer) * 0.5f, ForkNear - Wall * 0.5f, outer - edge);
            HorizontalWall(sign * (edge + inner) * 0.5f, ForkFar + Wall * 0.5f, inner - edge);
            SideWall(sign * outer, ForkNear - Wall, Destination, sign);
            SideWall(sign * inner, ForkFar, Destination, -sign);
            var center = new Vector3(sign * edge, Height * 0.5f, Center);
            var dimensions = new Vector3(0.28f, Height, Width);
            _panels[index] = Block("Route Door Panel", center, dimensions, _shell, false);
            _barriers[index] = gameObject.AddComponent<BoxCollider>();
            _barriers[index].center = center;
            _barriers[index].size = dimensions;
            Block("Route Door Light", new Vector3(sign * (edge - 0.16f), Height - 0.12f, Center), new Vector3(0.045f, 0.10f, Width - 0.12f), _accent, false);
            if (destination.ApproachReward != RoomReward.None)
            {
                // Both approaches are genuine corridors. Dress the LEFT as a cross-braced
                // cargo lock and the RIGHT as a parallel-light gallery so the choice reads
                // even from the far side of the fork, independently of the text.
                var accentX=sign*BranchCenter;
                for (int i=0;i<4;i++)
                {
                    var rail=Block(index==0 ? "Supply Foyer / Chevron" : "Signal Foyer / Rail",
                        new Vector3(accentX+(i%2==0 ? -.48f : .48f),Height-.12f,ForkFar+1.4f+i*1.35f),
                        new Vector3(.10f,.12f,1.3f),_accent,false);
                    if(index==0)rail.localRotation=Quaternion.Euler(0f,i%2==0 ? -32f : 32f,0f);
                }
            }
        }

        private RectTransform Sign(float sign, RouteNode destination, Texture atlas, CombatWeapon weapon)
        {
            var reward = destination.AdvertisedReward;
            var root = new GameObject("Reward Sign", typeof(RectTransform), typeof(Canvas), typeof(Image));
            var rect = (RectTransform)root.transform;
            rect.SetParent(transform, false);
            rect.localPosition = new Vector3(sign * (Width * 0.5f - 0.175f), 2.79f, Center);
            rect.localRotation = Quaternion.Euler(0f, sign * 90f, 0f);
            rect.localScale = Vector3.one * 0.006f;
            rect.sizeDelta = new Vector2(492f, 124f);
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            // Matte enamel is opaque even on the fallback material path. The card fronts the
            // luminaires and has a static metal carrier baked into the crossing, not the door.
            var matte = root.GetComponent<Image>();
            matte.color = MeridianPalette.Ink;
            matte.raycastTarget = false;
            var annex = destination.Deck == 2;
            Color32 white = annex ? MeridianPalette.Pigment(0xf0f0fb) : MeridianPalette.Pearl;

            if (reward==RoomReward.None && RoomRewardChoices.IsBossGate(destination))
            {
                // Exactly the stock informational plaques for Executor and DEAD AIR;
                // this board announces a route condition, never a choice or a payout.
                var warning = destination.Room.Id == DeadAirArena.RoomId;
                var caption = warning ? "MERIDIAN\nSIGNAL LOST" : destination.Room.Id == "annex-registrar"
                    ? "MERIDIAN\nRECORDS CONTROL" : "MERIDIAN\nTEMPORAL CONTAINMENT";
                Letter(rect, "Reward", caption, Vector2.zero,
                    new Vector2(450f, 104f), warning ? 33f : 27f, white, TextAlignmentOptions.Center, FontStyles.Bold);
                return rect;
            }

            if (destination.RiskReward != RiskDoorReward.None)
            {
                bool rare = destination.RiskReward == RiskDoorReward.RareWeapon;
                var variant = destination.Room.Variants[destination.Variant];
                var tint = MeridianPalette.Pigment(rare ? 0xf3a06f : 0xa2e1cd);
                Letter(rect, "Department", rare ? "RISK ROUTE    /    HEAVIER FIGHT" : "RISK ROUTE    /    LIGHTER FIGHT",
                    new Vector2(0f, 41f), new Vector2(440f, 22f), 14f, tint, TextAlignmentOptions.Left);
                Letter(rect, "Reward", rare ? "RARE WEAPON" : "+50 HP MEDKIT",
                    new Vector2(0f, 4f), new Vector2(440f, 42f), 29f, white, TextAlignmentOptions.Left, FontStyles.Bold);
                Letter(rect, "Detail", $"{variant.Markers.Length} HOSTILES  /  {variant.InitialActive} AT ENTRY  /  ON CLEAR",
                    new Vector2(0f, -32f), new Vector2(440f, 25f), 17f, tint, TextAlignmentOptions.Left);
                return rect;
            }

            var dispatch = RouteCard.RewardText(reward, weapon);
            var divider = dispatch.IndexOf("   ", System.StringComparison.Ordinal);
            var withIcon = atlas != null && reward != RoomReward.None && !RoomRewardChoices.IsContract(reward);
            var x = withIcon ? 49f : 0f;
            var width = withIcon ? 350f : 448f;
            var location = destination.ApproachReward != RoomReward.None
                ? (sign<0f ? "APPROACH A" : "APPROACH B") : destination.Title.ToUpperInvariant();
            if (RoomRewardChoices.IsContract(reward))
                Letter(rect,"Destination",location,new Vector2(0f,41f),new Vector2(444f,22f),16f,
                    MeridianPalette.Pigment(0x9ec8c6),TextAlignmentOptions.Left);
            else Letter(rect, "Department", annex ? "02    /    RECORDS ANNEX" : destination.Deck == 1 ? "01    /    SECURITY" : "MERIDIAN    /    TRANSFER",
                new Vector2(0f, 41f), new Vector2(444f, 22f), 13f,
                MeridianPalette.Pigment(annex ? 0xbdb7e5 : 0x9ec8c6), TextAlignmentOptions.Left).characterSpacing = 9f;
            Letter(rect, "Reward", dispatch.Substring(0, divider), new Vector2(x, 5f), new Vector2(width, 39f),
                26f, white, TextAlignmentOptions.Left, FontStyles.Bold);
            Letter(rect, "Detail", dispatch.Substring(divider + 3), new Vector2(x, -32f), new Vector2(width, 25f),
                19f, MeridianPalette.Pigment(annex ? 0xc3cade : 0xbfcbd0), TextAlignmentOptions.Left);

            if (withIcon)
            {
                var iconRoot = new GameObject("Reward Icon", typeof(RectTransform), typeof(RawImage));
                var iconRect = (RectTransform)iconRoot.transform;
                iconRect.SetParent(rect, false);
                iconRect.anchoredPosition = new Vector2(-185f, -12f);
                iconRect.sizeDelta = Vector2.one * 69f;
                var icon = iconRoot.GetComponent<RawImage>();
                // Slot 3 was a crate in pre-shift assets. Use the existing medical glyph instead.
                var slot = weapon?.InfiniteReserve == true && reward == RoomReward.AmmunitionCache ? RoomReward.MedicalSupplies : reward;
                var frame = (int)slot - 1;
                icon.texture = atlas;
                icon.uvRect = new Rect((frame & 1) * 0.5f, frame < 2 ? 0.5f : 0f, 0.5f, 0.5f);
                icon.raycastTarget = false;
            }

            return rect;
        }

        private static TextMeshProUGUI Letter(RectTransform panel, string name, string text, Vector2 position, Vector2 size,
            float fontSize, Color32 color, TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = (RectTransform)root.transform;
            rect.SetParent(panel, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var label = root.GetComponent<TextMeshProUGUI>();
            label.text = text;
            label.color = color;
            label.fontSize = fontSize;
            label.enableAutoSizing=true;
            label.fontSizeMin=fontSize*.75f;
            label.fontSizeMax=fontSize;
            label.fontStyle = style;
            label.alignment = align;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private void FloorAndCeiling(float x, float start, float width, float end)
        {
            var dimensions = new Vector3(width, Wall, end - start);
            var z = (start + end) * 0.5f;
            Block("Transfer Deck", new Vector3(x, -Wall * 0.5f, z), dimensions, _shell);
            Block("Transfer Ceiling", new Vector3(x, Height + Wall * 0.5f, z), dimensions, _shell);
        }

        private void SideWall(float x, float start, float end, float sign)
        {
            Block("Transfer Bulkhead", new Vector3(x + sign * Wall * 0.5f, Height * 0.5f, (start + end) * 0.5f), new Vector3(Wall, Height, end - start), _shell);
        }

        private void HorizontalWall(float x, float z, float width)
        {
            Block("Transfer Bulkhead", new Vector3(x, Height * 0.5f, z), new Vector3(width, Height, Wall), _shell);
        }

        private Transform Block(string title, Vector3 center, Vector3 scale, Material material, bool solid = true)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = title;
            block.transform.SetParent(transform, false);
            block.transform.localPosition = center;
            block.transform.localScale = scale;
            block.GetComponent<MeshRenderer>().sharedMaterial = material;
            block.GetComponent<Collider>().enabled = solid;
            return block.transform;
        }
    }
}
