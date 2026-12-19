using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Overtime.ProtocolInk;

namespace Overtime
{
    internal sealed class ProtocolCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button _button;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _frame;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _category;
        [SerializeField] private TMP_Text _rarity;
        [SerializeField] private TMP_Text _description;
        [SerializeField] private TMP_Text _numbers;
        [SerializeField] private TMP_Text _level;
        [SerializeField] private TMP_Text _key;
        [SerializeField] private TMP_Text _synergy;

        private RectTransform _rect;
        private Vector2 _rest;
        private Sequence _entry;
        private Tween _hoverTween;
        private CombatAudio _audio;
        private bool _hovered;
        private bool _selected;
        private bool _reducedMotion;
        private bool _focused;
        private bool _navigating;
        private Color _accent;
        private ProtocolSeal _seal;
        private TMP_Text _linkEffect;
        private Image _linkBand,_bonusIcon;
        private Image _plate;
        private Image _foil;
        private Image _inset;
        private Image _tier;

        internal Button Button => _button;

        private void Awake()
        {
            _audio = GetComponentInParent<CombatAudio>();
            _rect = (RectTransform)transform;
            _rect.sizeDelta = new Vector2(464f, 592f);
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = Vector2.one * 0.5f;
            _button.transition = Selectable.Transition.None;
            _plate = (Image)_button.targetGraphic;
            _plate.color = Color.clear;
            Place(_plate.rectTransform, 2, 2, 460, 588);
            _foil = Rail("Protocol foil", 586, 6);
            _inset = Rail("Second impression", 578, 2);
            _tier = Rail("Grade stamp", 0, 4);

            Image Rail(string title, float y, float height)
            {
                var rail = new GameObject(title, typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Image>();
                rail.rectTransform.SetParent(transform, false);
                rail.raycastTarget = false;
                Place(rail.rectTransform, 0, y, 464, height);
                return rail;
            }

            _seal = new GameObject("Meridian Seal", typeof(RectTransform)).AddComponent<ProtocolSeal>();
            _seal.rectTransform.SetParent(_plate.transform, false);
            _seal.raycastTarget = false;
            Place(_seal.rectTransform, 0, 436, 460, 152);
            Place(_icon.rectTransform, 54, 478, 74, 74);
            Place(_category.rectTransform, 177, 463, 258, 48);
            Style(_category, 24, Paper, FontStyles.Bold, minimum: 18);
            Place(_rarity.rectTransform, 177, 514, 258, 32);
            Style(_rarity, 18, Muted, FontStyles.Bold);
            _rarity.characterSpacing = 6f;
            Place(_title.rectTransform, 28, 361, 408, 64);
            Style(_title, 40, Paper, FontStyles.Bold, minimum: 23);
            Place(_description.rectTransform, 28, 276, 408, 82);
            Style(_description, 24, Muted, wrap: true, minimum: 20);
            _description.alignment = TextAlignmentOptions.TopLeft;
            Place(_numbers.rectTransform, 28, 203, 408, 68);
            Style(_numbers, 23, Paper, FontStyles.Bold, wrap: true, minimum: 15);

            _linkBand = transform.Find("Icon Backplate").GetComponent<Image>();
            _linkBand.name = "Circuit Bay";
            Place(_linkBand.rectTransform, 16, 79, 5, 120);
            _bonusIcon=new GameObject("Bonus perk stamp",typeof(RectTransform)).AddComponent<Image>();
            _bonusIcon.rectTransform.SetParent(transform,false);
            _bonusIcon.raycastTarget=false;_bonusIcon.preserveAspect=true;_bonusIcon.color=Power;
            Place(_bonusIcon.rectTransform,30,128,57,57);
            Place(_synergy.rectTransform, 98, 161, 339, 40);
            Style(_synergy, 19, Power, FontStyles.Bold, minimum: 16);
            _synergy.characterSpacing = 2f;
            _linkEffect = Label("Circuit Effect", transform, _description);
            Place(_linkEffect.rectTransform, 98, 75, 339, 85);
            Style(_linkEffect, 19, Muted, wrap: true, minimum: 14);
            _linkEffect.alignment = TextAlignmentOptions.TopLeft;
            var divider = transform.Find("Selection Divider").GetComponent<Image>();
            Place(divider.rectTransform, 28, 68, 404, 2);
            divider.color = Seam;
            Place(_key.rectTransform, 28, 11, 220, 48);
            Style(_key, 21, Paper, FontStyles.Bold);
            Place(_level.rectTransform, 253, 11, 183, 48);
            Style(_level, 17, Muted, FontStyles.Bold);
            _level.alignment = TextAlignmentOptions.Right;
        }

        private void OnDestroy()
        {
            _entry?.Kill();
            _hoverTween?.Kill();
        }

        internal void Present(RunUpgradeDefinition definition, RunUpgradeState build, int index, int count, bool reducedMotion)
        {
            gameObject.SetActive(true);
            _reducedMotion = reducedMotion;
            _hovered = false;
            _focused = false;
            _navigating = false;
            _selected = false;
            _hoverTween?.Kill();
            _entry?.Kill();
            _rect.localScale = Vector3.one;
            _rect.localRotation = Quaternion.identity;
            _rest = new Vector2((index - (count - 1) * 0.5f) * 496f, -56f);
            _rect.anchoredPosition = _rest;
            var gold = definition.Rarity == UpgradeRarity.Legendary;
            var premium = definition.Rarity >= UpgradeRarity.Epic;
            _accent = definition.Rarity switch
            {
                UpgradeRarity.Legendary => new Color32(255, 202, 92, 255),
                UpgradeRarity.Epic => new Color32(204, 139, 255, 255),
                _ => CategoryColor(definition.Category)
            };
            _foil.enabled = _tier.enabled = premium;
            _inset.enabled = gold;
            _foil.color = _tier.color = _inset.color = _accent;
            _foil.rectTransform.localScale = _inset.rectTransform.localScale = _tier.rectTransform.localScale = Vector3.one;
            _seal.rectTransform.localRotation = Quaternion.identity;
            _seal.Stamp(definition.Id, _accent);
            _icon.sprite = definition.Icon;
            _icon.color = _accent;
            _title.SetText(definition.Title);
            _category.SetText(CategoryName(definition.Category));
            _category.color = _accent;
            _rarity.SetText(definition.Rarity.ToString().ToUpperInvariant());
            _rarity.color = definition.Rarity switch
            {
                UpgradeRarity.Legendary or UpgradeRarity.Epic => _accent,
                UpgradeRarity.Rare => new Color32(134, 194, 255, 255),
                UpgradeRarity.Uncommon => new Color32(152, 223, 200, 255),
                _ => Muted
            };
            _description.SetText(definition.Description);
            int rank=build.Level(definition.Id);
            int offered=Mathf.Min(rank+1,definition.MaxLevel);
            _numbers.SetText(rank>0 ? $"{definition.ValueTextAt(rank)}   в†’   {definition.ValueTextAt(offered)}" : definition.ValueTextAt(offered));
            _numbers.color=_accent;
            _level.SetText($"RANK   {offered} / {definition.MaxLevel}");
            var state=RunLinkPresentation.Read(build,definition.Id,out var bonus,out var partner);
            // A card bears a bonus stamp ONLY when this choice grants a new, distinct perk now.
            bool awards=state==LinkDisplay.Available;
            _linkBand.enabled=awards;
            _linkBand.color=Power;
            _bonusIcon.sprite=awards?bonus.Icon:null;_bonusIcon.enabled=awards && _bonusIcon.sprite!=null;
            _synergy.color=Power;
            _synergy.SetText(awards?"UNLOCKS BONUS: "+bonus.Title:string.Empty);
            _linkEffect.color=Paper;
            _linkEffect.SetText(awards?$"With {partner}\n{bonus.Effect}":string.Empty);
            _key.SetText($"{index + 1:00}    INSTALL");
            Paint(false);
            _group.alpha = reducedMotion ? 1f : 0f;
            if (reducedMotion)
            {
                return;
            }

            _rect.anchoredPosition -= Vector2.up * 22f;
            _entry = DOTween.Sequence().SetUpdate(true).SetDelay(index * 0.047f)
                .Append(DOTween.To(() => _group.alpha, value => _group.alpha = value, 1f, 0.2f))
                .Join(DOTween.To(() => _rect.anchoredPosition, value => _rect.anchoredPosition = value, _rest, 0.22f).SetEase(Ease.OutCubic));
            if (premium)
            {
                _entry.Insert(.08f, _foil.rectTransform.DOScaleX(1f, .29f).From(0f).SetEase(Ease.OutCubic));
                _entry.Insert(.15f, _tier.rectTransform.DOScaleX(1f, .29f).From(0f).SetEase(Ease.OutCubic));
                _entry.Insert(.10f, _seal.rectTransform.DOLocalRotate(Vector3.zero, .45f).From(Vector3.forward * (gold ? -85f : -35f)).SetEase(Ease.OutCubic));
                if (gold) _entry.Insert(.25f, _inset.rectTransform.DOScaleX(1f, .31f).From(0f).SetEase(Ease.OutCubic));
            }
        }

        internal void MarkSelected()
        {
            _audio?.PlayInterface(FieldCue.Protocol);
            _entry?.Kill();
            _rect.anchoredPosition = _rest;
            _group.alpha = 1f;
            _frame.color = Color.clear;
            _key.color = Paper;
            _plate.color = new Color(_accent.r,_accent.g,_accent.b,.17f);
            _key.SetText("INSTALLED");
            _hovered = false;
            _selected = true;
            _hoverTween?.Kill();
            if (!_reducedMotion)
            {
                _hoverTween = _rect.DOPunchScale(Vector3.one * 0.035f, 0.16f, 3, 0.35f).SetUpdate(true);
            }
        }

        internal void Tilt(Vector2 pointer, bool reducedMotion)
        {
            if (reducedMotion || !_hovered || _navigating)
            {
                _rect.localRotation = Quaternion.Slerp(_rect.localRotation, Quaternion.identity, reducedMotion ? 1f : Time.unscaledDeltaTime * 18f);
                return;
            }

            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, pointer, null, out var local);
            var pitch = Mathf.Clamp(local.y / 240f, -1f, 1f) * -.8f;
            var yaw = Mathf.Clamp(local.x / 200f, -1f, 1f) * .8f;
            _rect.localRotation = Quaternion.Slerp(_rect.localRotation, Quaternion.Euler(pitch, yaw, 0f), Time.unscaledDeltaTime * 15f);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            if (!_navigating)
            {
                _audio?.PlayInterface(FieldCue.Hover);
                Hover(true);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            Hover(_focused);
        }

        internal void Focus(bool active, bool navigating)
        {
            if (_focused == active && _navigating == navigating)
            {
                return;
            }

            _focused = active;
            _navigating = navigating;
            Hover(active || (_hovered && !navigating));
            if (active && !_hovered)
            {
                _audio?.PlayInterface(FieldCue.Hover);
            }
        }

        private void Paint(bool active)
        {
            _frame.color = Color.clear;
            _key.color = active ? _accent : Muted;
            _key.fontStyle = active ? FontStyles.Bold | FontStyles.Underline : FontStyles.Bold;
            _title.color = active ? _accent : Paper;
            _plate.color = _foil.enabled ? new Color(_accent.r, _accent.g, _accent.b, active ? .13f : .055f) : Color.clear;
        }

        private void Hover(bool active)
        {
            if (_selected)
            {
                return;
            }

            Paint(active);
            _hoverTween?.Kill();
            if (!_reducedMotion)
            {
                _hoverTween = _rect.DOScale(active ? 1.022f : 1f, 0.13f).SetEase(Ease.OutCubic).SetUpdate(true);
            }
        }

        internal static string CategoryName(UpgradeCategory category)
        {
            return category == UpgradeCategory.BulletTime ? "BULLET TIME" : category.ToString().ToUpperInvariant();
        }

        internal static Color CategoryColor(UpgradeCategory category)
        {
            return category switch
            {
                UpgradeCategory.Gravity => new Color(1f, 0.52f, 0.23f),
                UpgradeCategory.Reset => new Color(0.40f, 0.90f, 1f),
                UpgradeCategory.Override => new Color(0.79f, 0.63f, 1f),
                UpgradeCategory.Recall => new Color(1f, 0.72f, 0.40f),
                UpgradeCategory.BulletTime => new Color(0.36f, 0.93f, 0.81f),
                UpgradeCategory.Energy => new Color(0.47f, 0.73f, 1f),
                UpgradeCategory.Melee => new Color(1f, 0.47f, 0.34f),
                UpgradeCategory.Aim => new Color(0.66f, 0.91f, 1f),
                UpgradeCategory.Scavenging => new Color(0.96f, 0.77f, 0.35f),
                _ => new Color(0.90f, 0.94f, 0.96f)
            };
        }
    }
}
