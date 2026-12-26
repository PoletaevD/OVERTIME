using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Overtime.ProtocolInk;

namespace Overtime
{
    internal sealed partial class VendingShopHud
    {
        private const float DeluxeHeight = 418f;
        private RectTransform _deluxeList, _deluxeViewport, _deluxeContent, _deluxeThumb;
        private TMP_Text _deluxeRange;
        private Image _deluxeBack, _deluxeNext;
        private readonly List<Row> _deluxeRows = new(11);
        private readonly List<VendingShopRow> _deluxeStock = new(11);
        private readonly TMP_Text[] _deluxeHeadings = new TMP_Text[ShopShelfLayout.BandCount];
        private readonly ShopShelfLayout _deluxeLayout = new(11);
        private float _deluxeOffset;

        private bool IsDeluxe => _session is IDeluxeVendingShopSession { Deluxe: true };

        private void ConstructDeluxe()
        {
            _deluxeList = Plate(_paper, "Deluxe shelves", 32, 146, 855, 438, Inset).rectTransform;
            _deluxeViewport = Plate(_deluxeList, "Visible shelves", 9, 10, 787, DeluxeHeight, Inset).rectTransform;
            _deluxeViewport.gameObject.AddComponent<RectMask2D>();
            _deluxeContent = Plate(_deluxeViewport, "Scroll content", 0, 0, 787, 0, Color.clear).rectTransform;
            var rail = Plate(_deluxeList, "Scroll rail", 817, 58, 12, 322, Chassis).rectTransform;
            _deluxeThumb = Plate(rail, "Scroll position", 2, 0, 8, 24, Power).rectTransform;
            _deluxeNext = PageButton("Page down", 11, "▼", 1);
            _deluxeBack = PageButton("Page up", 385, "▲", -1);
            _deluxeRange = T(_paper, "Deluxe stock range", 483, 596, 388, 37, 17, Muted, "", true, true);
            _deluxeList.gameObject.SetActive(false);
            _deluxeRange.gameObject.SetActive(false);
        }

        private Image PageButton(string name, float y, string icon, int direction)
        {
            var control = Plate(_deluxeList, name, 801, y, 44, 42, Chassis, true);
            var label = T(control.rectTransform, "Page mark", 1, 0, 42, 42, 21, Power, icon, true);
            label.alignment = TextAlignmentOptions.Center;
            Pointer(control.rectTransform, () =>
            {
                if (CanInput && IsDeluxe) SetDeluxeScroll(_deluxeOffset + direction * (DeluxeHeight - 70f));
            });
            return control;
        }

        private void SetDeluxeMode(bool deluxe)
        {
            if (deluxe && _deluxeList == null) ConstructDeluxe();
            _list.gameObject.SetActive(!deluxe);
            if (_deluxeList != null) _deluxeList.gameObject.SetActive(deluxe);
            if (_deluxeRange != null) _deluxeRange.gameObject.SetActive(deluxe);
            _stationTitle.text = deluxe ? "SHIFT SUPPLY / DELUXE" : "SHIFT SUPPLY";
            _stationTitle.color = deluxe ? s_cream : Paper;
            _caption.text = deluxe ? "EXPANDED STOCK" : "STATION STOCK";
            _deluxeOffset = 0f;
        }

        private void PaintDeluxe(int count, int coins)
        {
            _hint.text = _pad
                ? "D-PAD  INSPECT / SECTION     A  PURCHASE     B  LEAVE"
                : "↑↓ / CLICK  INSPECT     ←→  SECTION     WHEEL  SCROLL     ENTER  BUY     ESC  LEAVE";

            _deluxeStock.Clear();
            for (int i = 0; i < count; i++) _deluxeStock.Add(_session.GetRow(i));
            _deluxeLayout.Rebuild(_deluxeStock);
            for (int band = 0; band < ShopShelfLayout.BandCount; band++)
            {
                float start = _deluxeLayout.HeaderTop(band);
                var heading = _deluxeHeadings[band];
                if (start >= 0f)
                {
                    if (heading == null)
                    {
                        heading = T(_deluxeContent, "Category " + band, 16, 0, 750, 30, 17, Power,
                            ShopShelfLayout.BandTitle(band), true);
                        _deluxeHeadings[band] = heading;
                        heading.characterSpacing = 3f;
                        Plate(heading.rectTransform, "Category rule", 0, 1, 737, 1, Seam);
                    }
                    Place(heading.rectTransform, 16, _deluxeLayout.Height - start - 33f, 750, 30);
                }
                if (heading != null) heading.gameObject.SetActive(start >= 0f);
            }

            for (int i = 0; i < Mathf.Max(count, _deluxeRows.Count); i++)
            {
                var cell = i < _deluxeRows.Count ? _deluxeRows[i] : AddRow(i, _deluxeContent, _deluxeRows);
                cell.Rect.gameObject.SetActive(i < count);
                if (i >= count) continue;
                var row = _deluxeStock[i];
                bool selected = i == _selected;
                LayOutDeluxeRow(cell, _deluxeLayout.Height - _deluxeLayout.Top(i) - ShopShelfLayout.RowHeight);
                string kind = row.Kind.ToString();
                Color tint = Tint(row.Rarity, kind);
                cell.Plate.color = selected ? new Color32(41,58,64,255) : Chassis;
                cell.Edge.color = selected ? Power : Seam;
                cell.Kicker.color = selected ? Power : tint;
                string stockNumber = (i + 1).ToString("00");
                cell.Kicker.text = (selected ? ">   " : "") + stockNumber + "  /  " +
                    (kind is "Health" or "Chrono" ? kind.ToUpperInvariant() : (row.Rarity ?? kind).ToUpperInvariant());
                cell.Name.text = row.Title;
                string reason = DeluxeReason(row, coins);
                string cost = row.Price + " COINS";
                // Show the actual blocking condition ahead of a spending deficit.
                string status = row.Sold ? "SOLD" : !string.IsNullOrWhiteSpace(row.Unavailable) &&
                    !row.Unavailable.Equals("Not enough credits", System.StringComparison.OrdinalIgnoreCase) ? "UNAVAILABLE" :
                    coins < row.Price ? (row.Price - coins) + " SHORT" : "IN STOCK";
                cell.Price.text = cost + "\n" + status;
                cell.Price.color = row.Sold ? Muted : reason.Length > 0 ? s_coral : Power;
                SetArt(cell.Art, cell.Service, row, tint, row.Kind is VendingSku.Health or VendingSku.Chrono or VendingSku.Revive);
                if (selected) Detail(row, coins, reason, kind, tint);
            }
            SetDeluxeScroll(_deluxeOffset);
        }

        private static void LayOutDeluxeRow(Row row, float bottom)
        {
            const float width = 769f, height = ShopShelfLayout.RowHeight;
            Place(row.Rect, 9, bottom, width, height);
            Place(row.Edge.rectTransform, 0, 0, 4, height);
            Place(row.Art.rectTransform, 14, 8, 60, height - 16);
            Place(row.Service.rectTransform, 14, 8, 60, height - 16);
            Place(row.Kicker.rectTransform, 86, 38, 470, 21);
            Place(row.Name.rectTransform, 86, 4, 470, 33);
            Place(row.Price.rectTransform, 565, 4, 180, 59);
            row.Kicker.fontSizeMax = 15f;
            row.Name.fontSizeMax = 23f;
            row.Price.fontSizeMax = 17f;
            row.Price.alignment = TextAlignmentOptions.MidlineRight;
        }

        private void SetDeluxeScroll(float value)
        {
            float total = _deluxeLayout.Height;
            float max = Mathf.Max(0f, total - DeluxeHeight);
            _deluxeOffset = Mathf.Clamp(value, 0f, max);
            Place(_deluxeContent, 0, DeluxeHeight - total + _deluxeOffset, 787, total);
            const float track = 322f;
            float height = total > DeluxeHeight ? Mathf.Max(22f, track * DeluxeHeight / total) : track;
            float ratio = max > 0f ? 1f - _deluxeOffset / max : 1f;
            Place(_deluxeThumb, 2, (track - height) * ratio, 8, height);
            _deluxeBack.color = _deluxeOffset > .5f ? Chassis : Inset;
            _deluxeNext.color = max - _deluxeOffset > .5f ? Chassis : Inset;
            _deluxeLayout.VisibleRange(_deluxeOffset, DeluxeHeight, out int first, out int last);
            _deluxeRange.text = first >= 0 ? $"SHOWING {first + 1:00}–{last + 1:00} / {_session.Count:00}" : "NO SHELVES";
        }

        private void RevealDeluxeSelection()
        {
            if (_deluxeViewport != null && _selected < _deluxeLayout.Count)
                SetDeluxeScroll(_deluxeLayout.Reveal(_selected, _deluxeOffset, DeluxeHeight));
        }

        internal static float ScrollSteps(float wheel) =>
            Mathf.Clamp(Mathf.Abs(wheel) < 8f ? wheel : wheel / 120f, -3f, 3f);

        internal static string DeluxeReason(VendingShopRow row, int coins) =>
            !row.Sold && coins < row.Price && row.Unavailable != null &&
            row.Unavailable.Equals("Not enough credits", System.StringComparison.OrdinalIgnoreCase)
                ? $"NEED {row.Price - coins} MORE {(row.Price - coins == 1 ? "COIN" : "COINS")}"
                : Reason(row, coins);

        private void DeluxeInput(Keyboard key, Gamepad pad, Vector2Int stick)
        {
            // No simultaneous double step. Adjacent moves traverse every individual price tag.
            if (key?.homeKey.wasPressedThisFrame == true) { Pick(0); RevealDeluxeSelection(); }
            else if (key?.endKey.wasPressedThisFrame == true) { Pick(_session.Count - 1); RevealDeluxeSelection(); }
            else if (key?.pageUpKey.wasPressedThisFrame == true) SetDeluxeScroll(_deluxeOffset - DeluxeHeight + 70f);
            else if (key?.pageDownKey.wasPressedThisFrame == true) SetDeluxeScroll(_deluxeOffset + DeluxeHeight - 70f);
            else if (key?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true || stick.y > 0)
                Pick(_selected - 1);
            else if (key?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true || stick.y < 0)
                Pick(_selected + 1);
            else if (key?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true || stick.x < 0)
                Pick(_deluxeLayout.JumpToBand(_selected, -1));
            else if (key?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true || stick.x > 0)
                Pick(_deluxeLayout.JumpToBand(_selected, 1));
            var mouse = Mouse.current;
            float wheel = mouse?.scroll.ReadValue().y ?? 0f;
            if (Mathf.Abs(wheel) > .01f && mouse != null)
            {
                var canvas = _deluxeViewport.GetComponentInParent<Canvas>();
                var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                if (RectTransformUtility.RectangleContainsScreenPoint(_deluxeList, mouse.position.ReadValue(), camera))
                    SetDeluxeScroll(_deluxeOffset - ScrollSteps(wheel) * 112f);
            }
        }
    }

    // Row geometry and section semantics are free of global input, timing or game state.
    internal sealed class ShopShelfLayout
    {
        internal const int BandCount = 4;
        internal const float RowHeight = 64f;
        private const float Gap = 7f;
        private const float SectionHeight = 35f;
        private readonly List<(int band, float top)> _cells;
        private readonly float[] _header = new float[BandCount];
        internal float Height { get; private set; }
        internal int Count => _cells.Count;

        internal ShopShelfLayout(int capacity) => _cells = new(capacity);
        internal float Top(int index) => _cells[index].top;
        internal float HeaderTop(int band) => _header[band];

        internal static int Band(VendingSku kind) => kind switch
        { VendingSku.Weapon => 0, VendingSku.Perk => 1, VendingSku.Revive => 3, _ => 2 };

        internal static string BandTitle(int band) => band switch
        { 0 => "01 / WEAPONS", 1 => "02 / PERKS", 2 => "03 / PHYSICAL SUPPLIES", _ => "04 / REVIVAL SERVICE" };

        internal void Rebuild(IReadOnlyList<VendingShopRow> stock)
        {
            _cells.Clear();
            for (int i = 0; i < BandCount; i++) _header[i] = -1f;
            float y = 0f;
            for (int i = 0; i < stock.Count; i++)
            {
                int band = Band(stock[i].Kind);
                if (_header[band] < 0f)
                {
                    _header[band] = y;
                    y += SectionHeight;
                }
                _cells.Add((band, y));
                y += RowHeight + Gap;
            }
            Height = y;
        }

        internal int JumpToBand(int selected, int direction)
        {
            if (_cells.Count == 0) return 0;
            selected = Mathf.Clamp(selected, 0, _cells.Count - 1);
            int band = _cells[selected].band;
            if (direction > 0)
            {
                for (int i = selected + 1; i < _cells.Count; i++)
                    if (_cells[i].band != band) return i;
                return selected;
            }
            int first = selected;
            while (first > 0 && _cells[first - 1].band == band) first--;
            if (first == 0) return selected;
            first--;
            int previous = _cells[first].band;
            while (first > 0 && _cells[first - 1].band == previous) first--;
            return first;
        }

        internal float Reveal(int index, float offset, float viewport)
        {
            float top = Top(index);
            if (index == 0 || _cells[index - 1].band != _cells[index].band) top = HeaderTop(_cells[index].band);
            float bottom = Top(index) + RowHeight;
            return Mathf.Clamp(Mathf.Max(bottom - viewport, Mathf.Min(top, offset)), 0f, Mathf.Max(0f, Height - viewport));
        }

        internal void VisibleRange(float offset, float viewport, out int first, out int last)
        {
            first = last = -1;
            for (int i = 0; i < Count; i++)
            {
                float top = Top(i);
                if (top + RowHeight <= offset || top >= offset + viewport) continue;
                if (first < 0) first = i;
                last = i;
            }
        }
    }
}
