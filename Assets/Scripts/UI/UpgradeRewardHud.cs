using DG.Tweening;
using TMPro;
using UnityEngine.UI;
using static Overtime.ProtocolInk;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Overtime
{
    internal sealed class UpgradeRewardHud : MonoBehaviour
    {
        [SerializeField] private SectorRoute _route;
        [SerializeField] private TemporalDirector _director;
        [SerializeField] private CanvasGroup _overlay;
        [SerializeField] private ProtocolCard[] _cards;

        private Tween _fade;
        private bool _open;
        private float _pointerArmTime;
        private Sequence _fanfare;
        private CombatAudio _audio;
        private RectTransform _sheet;
        private TMP_Text _status;
        private int _focus = -1;

        private void Awake()
        {
            _audio = GetComponentInParent<CombatAudio>();
            for (var index = 0; index < _cards.Length; index++)
            {
                var card = index;
                _cards[index].Button.onClick.AddListener(() => { if (_overlay.interactable && _director.ControlledPlayer.Input.Focused) Choose(card); });
            }

            _overlay.gameObject.SetActive(false);
        }

        private void Layout()
        {
            var root = _overlay.transform;
            _overlay.GetComponent<Image>().color = new Color32(9, 12, 19, 253);
            _sheet = new GameObject("Protocol Console", typeof(RectTransform)).GetComponent<RectTransform>();
            _sheet.SetParent(root, false);
            _sheet.sizeDelta = new Vector2(1456f, 880f);
            // Keep the serialized controls and button bindings. Scale the sheet, not the scrim.
            _sheet.anchorMin = _sheet.anchorMax = _sheet.pivot = Vector2.one * 0.5f;
            _sheet.anchoredPosition = Vector2.zero;
            while (root.childCount > 1)
            {
                root.GetChild(0).SetParent(_sheet, false);
            }

            var heading = _sheet.Find("Protocol Selection Title").GetComponent<TMP_Text>();
            Place(heading.rectTransform, 0, 765, 1010, 86);
            Style(heading, 68, Paper, FontStyles.Bold, minimum: 52);
            heading.SetText("Choose a perk");
            var help = _sheet.Find("Protocol Selection Subtitle").GetComponent<TMP_Text>();
            Place(help.rectTransform, 0, 714, 1456, 40);
            Style(help, 25, Muted, minimum: 19);
            help.SetText("Pick one perk. A bonus stamp marks a choice that unlocks an extra perk this shift.");
            var controls = _sheet.Find("Protocol Selection Controls").GetComponent<TMP_Text>();
            Place(controls.rectTransform, 0, 11, 1456, 40);
            Style(controls, 18, Muted, FontStyles.Bold);
            controls.characterSpacing = 2f;
            controls.SetText("1   2   3      /      CLICK      /      ARROWS + ENTER      /      D-PAD + A");

            var divider = _sheet.Find("Header Divider").GetComponent<Image>();
            Place(divider.rectTransform, 0, 702, 1456, 2);
            divider.enabled = false;
            var accent = _sheet.Find("Header Accent").GetComponent<Image>();
            Place(accent.rectTransform, 0, 701, 196, 4);
            accent.enabled = false;
            _status = Label("Issue Status", _sheet, heading);
            Place(_status.rectTransform, 1010, 788, 446, 42);
            Style(_status, 20, Muted, FontStyles.Bold, minimum: 16);
            _status.alignment = TextAlignmentOptions.Right;
            _status.characterSpacing = 2f;
        }

        private void Fit()
        {
            var size = ((RectTransform)_overlay.transform).rect.size;
            var scale = Mathf.Min(1f, Mathf.Min(size.x / 1540f, size.y / 934f));
            _sheet.localScale = Vector3.one * Mathf.Max(0.01f, scale);
        }

        private void OnDestroy()
        {
            _fade?.Kill();
            _fanfare?.Kill();
        }

        private void Update()
        {
            var showProtocols = _director.RewardSelection && !_route.SelectingSecondary && !_route.SelectingRoute;
            if (showProtocols != _open)
            {
                if (showProtocols)
                {
                    Show();
                    return;
                }

                Hide();
            }

            if (!_open)
            {
                return;
            }

            Fit();
            TickPointerGate(Time.unscaledTime);
            if (!_director.ControlledPlayer.Input.Focused)
            {
                _navigation.Reset();
                return;
            }
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            var count = _route.Progression.Selection.Count;
            if (count == 0)
            {
                return;
            }

            if (keyboard?.digit1Key.wasPressedThisFrame == true || keyboard?.numpad1Key.wasPressedThisFrame == true)
            {
                Choose(0);
                return;
            }
            if (keyboard?.digit2Key.wasPressedThisFrame == true || keyboard?.numpad2Key.wasPressedThisFrame == true)
            {
                Choose(1);
                return;
            }
            if (keyboard?.digit3Key.wasPressedThisFrame == true || keyboard?.numpad3Key.wasPressedThisFrame == true)
            {
                Choose(2);
                return;
            }

            var navigation = _navigation.Read(pad?.leftStick.ReadValue() ?? Vector2.zero);
            var left = navigation.x < 0 || keyboard?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true;
            var right = navigation.x > 0 || keyboard?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true;
            if (left || right)
            {
                var sign = right ? 1 : -1;
                _focus = _focus < 0 ? (right ? 0 : count - 1) : (_focus + count + sign) % count;
            }
            else if (Mouse.current?.delta.ReadValue().sqrMagnitude > 0.1f)
            {
                _focus = -1;
            }

            var pointer = Mouse.current?.position.ReadValue() ?? Vector2.zero;
            for (var index = 0; index < count; index++)
            {
                _cards[index].Focus(index == _focus, _focus >= 0);
                _cards[index].Tilt(pointer, _director.ReducedMotion);
            }

            if (pad?.buttonSouth.wasPressedThisFrame == true || _focus >= 0 && (keyboard?.enterKey.wasPressedThisFrame == true || keyboard?.numpadEnterKey.wasPressedThisFrame == true))
            {
                Choose(Mathf.Max(0, _focus));
            }
        }

        private ControllerNavigation _navigation;

        internal void TickPointerGate(float now, System.Func<bool> readBusy = null)
        {
            // A pointer-up that belongs to a shot is never a card click.
            if (!_open || _overlay.interactable || now < _pointerArmTime || (readBusy?.Invoke() ?? PointerBusy())) return;
            _overlay.blocksRaycasts = true;
            _overlay.interactable = true;
        }

        private static bool PointerBusy()
        {
            // Mouse.current can change after another device moves or the Editor releases its
            // pointer lock. A shot still held on any connected mouse must not arm the overlay.
            foreach (var device in InputSystem.devices)
            {
                if (device is Mouse mouse && (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame))
                    return true;
            }

            return false;
        }

        private void Show()
        {
            _navigation.Reset();
            if (_sheet == null)
            {
                Layout();
            }
            _open = true;
            _focus = -1;
            _overlay.transform.SetAsLastSibling();
            _fade?.Kill();
            _overlay.gameObject.SetActive(true);
            _overlay.alpha = _director.ReducedMotion ? 1f : 0f;
            _overlay.interactable = false;
            _overlay.blocksRaycasts = false;
            _pointerArmTime = Time.unscaledTime + .22f;
            var progression = _route.Progression;
            Fit();
            var issue = progression.Selection.Priority ? "PRIORITY" : "MERIDIAN";
            _status.SetText($"{issue}   /   ISSUE {progression.Build.Revision + 1:00}");
            var count = progression.Selection.Count;
            var highest = UpgradeRarity.Common;
            for (var index = 0; index < _cards.Length; index++)
            {
                if (index < count)
                {
                    var offer = progression.Selection.Offer(index);
                    if (offer.Rarity > highest) highest = offer.Rarity;
                    _cards[index].Present(offer, progression.Build, index, count, _director.ReducedMotion);
                }
                else
                {
                    _cards[index].gameObject.SetActive(false);
                }
            }

            _fanfare?.Kill();
            if (_audio != null && highest >= UpgradeRarity.Epic)
            {
                // One reveal motif per deal, even with multiple foil cards.
                _fanfare = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                    .AppendCallback(() => _audio.PlayInterface(FieldCue.RareLoot))
                    .AppendInterval(highest == UpgradeRarity.Legendary ? .14f : .21f)
                    .AppendCallback(() => _audio.PlayInterface(FieldCue.Hover));
                if (highest == UpgradeRarity.Legendary)
                    _fanfare.AppendInterval(.14f).AppendCallback(() => _audio.PlayInterface(FieldCue.Protocol));
            }

            if (!_director.ReducedMotion)
            {
                _fade = DOTween.To(() => _overlay.alpha, value => _overlay.alpha = value, 1f, 0.17f).SetUpdate(true);
            }
        }

        private void Choose(int index)
        {
            if (!_open || index < 0 || index >= _route.Progression.Selection.Count || !_route.ConfirmUpgrade(index))
            {
                return;
            }

            _cards[index].MarkSelected();
            Hide();
        }

        private void Hide()
        {
            _open = false;
            _fanfare?.Kill();
            _overlay.interactable = false;
            _overlay.blocksRaycasts = false;
            _fade?.Kill();
            if (_director.ReducedMotion)
            {
                _overlay.gameObject.SetActive(false);
                return;
            }

            _fade = DOTween.To(() => _overlay.alpha, value => _overlay.alpha = value, 0f, 0.19f).SetUpdate(true).OnComplete(() => _overlay.gameObject.SetActive(false));
        }
    }
}
