
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // One temporary, non-interactive HUD strip. It is never created in ordinary rooms
    // or in the stock no-pending finish, and cannot capture keyboard, gamepad or mouse.
    internal sealed class ContractClockOutHud : MonoBehaviour
    {
        private PlaygroundPlayer _player;
        private TemporalDirector _director;
        private Canvas _view;
        private TMP_Text _heading;
        private TMP_Text _detail;
        private Action _resetExit;
        private string _caption = "";

        internal static ContractClockOutHud Create(Transform parent, PlaygroundPlayer player,
            TemporalDirector director, Action resetExit)
        {
            var root = new GameObject("Held contracts at clock-out", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(ContractClockOutHud));
            root.transform.SetParent(parent,false);
            var view = root.GetComponent<ContractClockOutHud>();
            view._player = player;
            view._director = director;
            view._resetExit = resetExit;
            view._view = root.GetComponent<Canvas>();
            view._view.renderMode = RenderMode.ScreenSpaceOverlay;
            view._view.sortingOrder = 35;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f,1080f);
            scaler.matchWidthOrHeight = .35f;
            var strip = new GameObject("Notice plate",typeof(RectTransform),typeof(Image));
            strip.transform.SetParent(root.transform,false);
            var box = (RectTransform)strip.transform;
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(.5f,1f);
            box.anchoredPosition = new Vector2(0f,-112f);
            box.sizeDelta = new Vector2(735f,78f);
            var plate = strip.GetComponent<Image>();
            plate.color = new Color32(9,21,24,239);
            plate.raycastTarget = false;
            view._heading = Text(box,"Title",27f,0f,new Color32(176,243,235,255));
            view._detail = Text(box,"Detail",20f,-36f,new Color32(224,233,238,255));
            view._view.enabled = false;
            return view;
        }

        internal void Display(string heading,string detail)
        {
            _caption = heading;
            if (_detail.text != detail) _detail.text = detail;
            PaintHeading();
        }

        private void LateUpdate()
        {
            var available = _player != null && _director != null && _director.HasLivingPlayer && _director.CanAffectWorld &&
                !_player.Suspended && !_director.RewardSelection && _player.Input.Focused && !SectorRoute.ClockOutInspectionRequested();
            if (available)
            {
                PaintHeading();
                _view.enabled = _caption.Length > 0;
            }
            else
            {
                _view.enabled = false;
                _resetExit?.Invoke();
            }
        }

        private void PaintHeading()
        {
            if (_player == null) return;
            var label = _player.Input.OrientationLabel("Interact");
            var text = _caption.Replace("INTERACT", $"[{label}]");
            if (_heading.text != text) _heading.text = text;
        }

        private static TMP_Text Text(RectTransform parent,string name,float size,float y, Color32 color)
        {
            var root = new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));
            root.transform.SetParent(parent,false);
            var box = (RectTransform)root.transform;
            box.anchorMin = new Vector2(0f,1f);
            box.anchorMax = new Vector2(1f,1f);
            box.pivot = new Vector2(.5f,1f);
            box.anchoredPosition = new Vector2(0f,y-7f);
            box.sizeDelta = new Vector2(-32f,32f);
            var text = root.GetComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }
    }
}
