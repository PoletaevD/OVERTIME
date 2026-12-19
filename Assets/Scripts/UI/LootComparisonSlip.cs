using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // Keep comparisons off the sight line. The issue slip inherits the authored hint's font, location in
    // the canvas stack and enable/disable lifetime; all details are rebuilt only when the comparison changes.
    internal sealed class LootComparisonSlip
    {
        private const float Width = 520f;
        private const float RowHeight = 52f;
        private const float FirstRow = 165f;
        private static readonly Color32 s_ink = new(18, 24, 28, 246);
        private static readonly Color32 s_field = new(31, 40, 45, 255);
        private static readonly Color32 s_paper = new(238, 236, 228, 255);
        private static readonly Color32 s_secondary = new(178, 194, 198, 255);
        private static readonly Color32 s_key = new(105, 233, 237, 255);

        private readonly RectTransform _panel;
        private readonly RectTransform _canvas;
        private readonly CanvasGroup _group;
        private readonly TMP_Text _title;
        private readonly TMP_Text _rarity;
        private readonly TMP_Text _volleyLabel;
        private readonly TMP_Text _volley;
        private readonly TMP_Text _handling;
        private readonly TMP_Text _pattern;
        private readonly TMP_Text _stored;
        private readonly TMP_Text _action;
        private readonly TMP_Text _destination;
        private readonly Image _stripe;
        private readonly RectTransform _footer;
        private readonly RectTransform _opposing;
        private readonly TMP_Text _vs, _outgoingName, _outgoingSlot, _outgoingStats;
        private readonly Image _outgoingArt;
        private int _destinationSlot = -1;
        private readonly List<Row> _rows = new(3);

        private Tween _fade;
        private WeaponInstance _hovered;
        private WeaponInstance _equipped;
        private bool _replace;
        private Vector2 _lastSize;

        private sealed class Row
        {
            internal RectTransform Root;
            internal ModuleGlyph Glyph;
            internal TMP_Text Name;
            internal TMP_Text Effect;
        }

        internal LootComparisonSlip(TMP_Text hint)
        {
            _title = hint;
            _canvas = (RectTransform)hint.transform.parent;
            _panel = Rect(_canvas, "MERIDIAN / Equipment slip", 0f, 0f, Width, 220f);
            _panel.SetSiblingIndex(hint.transform.GetSiblingIndex());
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0f, 0.5f);
            _panel.anchoredPosition = new Vector2(40f, 0f);
            _group = _panel.gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _panel.gameObject.SetActive(false);

            Fill(_panel, s_ink);
            _stripe = Fill(Rect(_panel, "Grade band", 0, 0, Width, 4), s_secondary);
            Place(_title.rectTransform, _panel, 20, 12, 340, 40);
            SetType(_title, 27, s_paper, TextAlignmentOptions.MidlineLeft, FontStyles.Bold | FontStyles.Italic);
            _rarity = Label(_panel, "Grade", 366, 15, 134, 34, 17, s_secondary, true);
            _rarity.fontStyle = FontStyles.Bold;
            _rarity.characterSpacing = 4;
            Fill(Rect(_panel, "Separator", 20, 58, 480, 1), new Color32(68, 80, 83, 255));

            _volleyLabel = Label(_panel, "Volley label", 20, 67, 220, 18, 14, s_secondary);
            Label(_panel, "Magazine label", 231, 67, 269, 18, 14, s_secondary, true).text = "LOADED / AMMO TYPE";
            _volley = Label(_panel, "Volley comparison", 20, 85, 216, 32, 24, s_paper);
            _stored = Label(_panel, "Stored rounds", 232, 85, 268, 32, 24, s_paper, true);

            _pattern = Label(_panel, "Field behavior", 20, 118, 480, 21, 17, s_paper);
            _handling = Label(_panel, "Optical profile", 20, 139, 480, 19, 15, s_secondary);
            _opposing=Rect(_panel,"Swap comparison",8,0,504,79);
            _vs=Label(_opposing,"VS",0,15,62,47,24,s_key);
            _vs.fontStyle=FontStyles.Bold|FontStyles.Italic;
            _vs.alignment=TextAlignmentOptions.Center;
            var heldCard=Rect(_opposing,"Equipped weapon card",62,2,438,74);
            Fill(heldCard,s_field);
            Fill(Rect(heldCard,"Slot edge",0,0,4,74),s_key);
            _outgoingArt=Fill(Rect(heldCard,"Weapon silhouette",11,15,75,47),s_paper);
            _outgoingArt.preserveAspect=true;
            _outgoingSlot=Label(heldCard,"Occupied slot",94,3,335,19,14,s_key);
            _outgoingName=Label(heldCard,"Outgoing weapon",94,21,335,28,21,s_paper);
            _outgoingName.fontStyle=FontStyles.Bold;
            _outgoingStats=Label(heldCard,"Outgoing stats",94,49,335,20,15,s_secondary);
            _footer = Rect(_panel, "Transfer", 0, 0, Width, 60);
            Fill(Rect(_footer, "Key field", 20, 12, 34, 34), s_key);
            var key = Label(_footer, "Key", 20, 12, 34, 34, 20, s_ink);
            key.fontStyle = FontStyles.Bold;
            key.alignment = TextAlignmentOptions.Midline;
            key.text = "E";
            _action = Label(_footer, "Action", 65, 12, 96, 34, 19, s_key);
            _action.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _destination = Label(_footer, "Destination", 160, 12, 340, 34, 17, s_paper, true);
        }

        internal void Present(WeaponInstance hovered, CombatWeapon weapon, bool reduced)
        {
            if (hovered == null || weapon==null || weapon.HasBeatGun)
            {
                if (_hovered != null)
                {
                    _fade?.Kill();
                    _panel.gameObject.SetActive(false);
                    _hovered = null;
                    _equipped = null;
                }
                return;
            }

            int slot=weapon.HasSecondary ? weapon.ActiveSlot : 1;
            var equipped = weapon.HasSecondary ? weapon.Instance(slot) : null;
            if (_hovered != hovered || _equipped != equipped || _replace != weapon.HasSecondary || _destinationSlot != slot)
            {
                _hovered = hovered;
                _equipped = equipped;
                _replace = weapon.HasSecondary;
                _destinationSlot = slot;
                Populate(weapon);
                _panel.gameObject.SetActive(true);
                _lastSize = default;
                _fade?.Kill();
                _group.alpha = reduced ? 1f : 0f;
                if (!reduced)
                {
                    _fade = DOTween.To(() => _group.alpha, value => _group.alpha = value, 1f, 0.12f).SetUpdate(true);
                }
            }

            var size = _canvas.rect.size;
            if (size != _lastSize && size.x > 0f && size.y > 0f)
            {
                _lastSize = size;
                var fit = Mathf.Min((size.x * 0.5f - 76f) / Width, size.y * 0.55f / _panel.sizeDelta.y);
                _panel.localScale = Vector3.one * Mathf.Clamp(fit, 0.35f, 1f);
            }
        }

        internal void Dispose() => _fade?.Kill();

        private void Populate(CombatWeapon weapon)
        {
            var definition = _hovered.Definition;
            var grade = ModuleInlay.Grade(_hovered.Rarity);
            _stripe.color = _rarity.color = grade;
            _title.text = definition.DisplayName;
            _rarity.text = _hovered.Rarity.ToString().ToUpperInvariant();
            var damage = weapon.CompareDirect(_hovered);
            var current = _equipped != null ? weapon.CompareDirect(_equipped)
                : weapon.DamageFor(weapon.ActiveSlot) * weapon.PelletsFor(weapon.ActiveSlot);
            var aim = _hovered.AimProfile;
            _volleyLabel.text = definition.Id == WeaponId.Restructuring ? "PEAK BLAST / CENTRE" : "BASE DMG / VOLLEY";
            _volley.text = _equipped == null ? $"<b><i>{damage:0.#}</i></b>" : $"<b><i>{damage:0.#}</i></b> <size=70%>vs {current:0.#} held</size>";
            _pattern.text = Behavior(definition.Id);
            _handling.text = $"[RMB]  {aim.FieldOfView:0}°   /   {aim.Transition * 1000f:0} ms     MAG   +{definition.Tuning.MagazinePerLevel} per level";
            _stored.text = $"<b><i>{_hovered.Stored.Magazine:00}</i></b> <size=70%>{EncounterLoot.AmmoName(definition.Id)}</size>";
            _action.text = _replace ? "SWAP" : "TAKE";
            _destination.text = _replace ? $"Exchanges slot {_destinationSlot+1:00}" : "Fills empty slot 02";
            _vs.text = _replace ? "VS" : "+";
            _outgoingSlot.text = _replace ? $"SLOT {_destinationSlot+1:00}  /  WILL BE REPLACED" : "SLOT 02  /  AVAILABLE";
            _outgoingName.text = _equipped?.Definition.DisplayName ?? "Empty weapon slot";
            _outgoingStats.text = _equipped==null ? "Your equipped weapon stays" :
                $"{_equipped.Rarity}   /   {current:0.#} DMG   /   {weapon.Capacity(_destinationSlot)} MAG" + (_equipped.HasGlyph ? "   /   GLYPH" : "");
            _outgoingArt.sprite=_equipped?.Definition.Icon;
            _outgoingArt.enabled=_outgoingArt.sprite!=null;

            var affixCount = _hovered.Affixes.Count;
            var count = affixCount + (_hovered.HasGlyph ? 1 : 0);
            var visible = Mathf.Max(1, count);
            while (_rows.Count < visible)
            {
                var root = Rect(_panel, "Modification", 8, FirstRow + _rows.Count * RowHeight, 504, RowHeight - 2);
                Fill(root, s_field);
                var glyph = Rect(root, "Inlay", 8, 0, 50, 50).gameObject.AddComponent<ModuleGlyph>();
                glyph.raycastTarget = false;
                var name = Label(root, "Name", 66, 0, 179, 50, 18, s_paper);
                name.fontStyle = FontStyles.Bold;
                var effect = Label(root, "Effect", 251, 0, 241, 50, 17, s_secondary, true);
                _rows.Add(new Row { Root = root, Glyph = glyph, Name = name, Effect = effect });
            }
            for (var i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                row.Root.gameObject.SetActive(i < visible);
                if (i >= visible)
                {
                    continue;
                }

                row.Glyph.enabled = i < affixCount;
                if (_hovered.HasGlyph && i == affixCount)
                {
                    row.Name.text = GlyphModule.ModifierName;
                    row.Effect.text = GlyphModule.ModifierDescription;
                    row.Effect.color = new Color32(255, 119, 131, 255);
                    continue;
                }

                if (count == 0)
                {
                    row.Name.text = "Standard issue";
                    row.Effect.text = "No modifiers";
                    row.Effect.color = s_secondary;
                    continue;
                }

                var affix = _hovered.Affixes[i];
                var inlay = ModuleInlay.For(affix.Kind);
                row.Glyph.SetArtwork(inlay, grade);
                row.Name.text = inlay.Title;
                row.Effect.text = definition.Id == WeaponId.Severance && affix.Kind == WeaponModifier.RicochetChamber
                    ? "+1 rebound (max 5)" : Effect(affix);
                row.Effect.color = inlay.Accent;
            }

            var bottom = FirstRow + visible * RowHeight;
            _opposing.anchoredPosition=new Vector2(8,-bottom);
            bottom+=80f;
            _footer.anchoredPosition = Vector2.down * bottom;
            _panel.sizeDelta = new Vector2(Width, bottom + 58f);
        }

        private static string Behavior(WeaponId id) => id switch
        {
            WeaponId.Micromanagement => "Continuous fire / three short-range pulses.",
            WeaponId.Restructuring => $"Arcing blast / {ArcProfile.FuseRadius:0.##} m. Enemy hit or {ArcProfile.FuseDuration:0.##} s.",
            WeaponId.ChainOfCommand => $"Up to {ArcProfile.CommandLinks} links within {ArcProfile.CommandRange:0.#} m. Needs line of sight.",
            WeaponId.Severance => $"Banks off enemies and walls / +{ArcProfile.BankGain:0%} per bank.",
            WeaponId.Overtime => $"Instant shot / stronger echo after {ArcProfile.EchoDelay:0.##} s.",
            WeaponId.Deadline => "Hold for a charged piercing shot.",
            WeaponId.Termination => "Close-range spread / pause between volleys.",
            WeaponId.Compliance => "Sustained fire / automatic.",
            _ => "One shot per press / semi-automatic."
        };

        private static string Effect(WeaponAffix affix) => affix.Kind switch
        {
            WeaponModifier.BurstModule => $"{affix.Magnitude * 1000f:0} ms interval",
            WeaponModifier.SlugConversion => $"{affix.Magnitude:0.#}x single shot",
            WeaponModifier.Splitter => $"Split at {affix.Magnitude:0.#} m",
            WeaponModifier.ExplosiveCore => $"{affix.Magnitude:0.#} m radius",
            WeaponModifier.RicochetChamber => $"{affix.Magnitude:0%} retained",
            WeaponModifier.CryoPayload => $"{affix.Magnitude:0.#} s slow",
            WeaponModifier.FanOutput => $"{affix.Magnitude:0.#} degrees",
            WeaponModifier.GyroscopicStabilizer => $"-{affix.Magnitude:0%} recoil",
            WeaponModifier.PhaseAccelerator => "Accelerating bolt",
            WeaponModifier.OverloadCell => $"{affix.Magnitude:0.#}x last shot",
            _ => WeaponModCatalog.Summary(affix.Kind)
        };

        private TMP_Text Label(RectTransform parent, string name, float x, float y, float width, float height, float size, Color color, bool right = false)
        {
            var text = Rect(parent, name, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _title.font;
            SetType(text, size, color, right ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            return text;
        }

        private static void SetType(TMP_Text text, float size, Color color, TextAlignmentOptions alignment, FontStyles style)
        {
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.fontSize = size;
            text.fontSizeMax = size;
            text.fontSizeMin = size * 0.81f;
            text.enableAutoSizing = true;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = color;
        }

        private static Image Fill(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Rect(RectTransform parent, string name, float x, float y, float width, float height)
        {
            var child = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rect = (RectTransform)child.transform;
            Place(rect, parent, x, y, width, height);
            return rect;
        }

        private static void Place(RectTransform rect, RectTransform parent, float x, float y, float width, float height)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
