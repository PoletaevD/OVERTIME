using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    internal sealed partial class MeridianOrientation : MonoBehaviour
    {
        private TemporalDirector _director;
        private PlaygroundPlayer _player;
        private SectorRoute _route;
        private RoomRuntime _orientationBay;
        private PracticeSeal _seal;
        private TMP_Text _heading, _copy;
        private CanvasGroup _notes;
        private bool _jumped, _wall, _ceiling, _reloaded;
        private bool _wasReloading;

        internal bool CanDepart => Vector3.Distance(_player.transform.position, _orientationBay.Exit.position) <= 3f;
        internal bool TrainedMovement => _jumped;
        internal bool TrainedRange => _reloaded && _seal.Witnessed;
        internal bool TrainedGravity => _wall && _ceiling;

        internal TemporalActor Install(SectorRoute route, RoomRuntime room, PlaygroundPlayer player, TemporalDirector director)
        {
            _route=route; _orientationBay=room; _player=player; _director=director;
            var enamel = BuildOrientationArt(room);
            BuildTimeDesk(room, enamel);
            _seal = PracticeSeal.Fit(room, enamel);
            BuildNotes();
            return _seal;
        }

        internal void Interact()
        {
            if (CanDepart && TryGetComponent<MeridianShell>(out var shell))
                shell.DepartOrientation();
        }

        private string Control(string action) => _player.Input.OrientationLabel(action);

        private void LateUpdate()
        {
            if (_notes == null) return;
            var shell = GetComponent<MeridianShell>();
            _notes.alpha = shell == null || shell.Page != MeridianShell.Sheet.Closed ? 0f : 1f;
            if (_notes.alpha == 0f) return;
            var local = _orientationBay.transform.InverseTransformPoint(_player.transform.position);
            float up = Vector3.Dot(_player.Motor.Up, _orientationBay.transform.up);
            var gun = _route.Weapon;
            if (local.z > 3 && local.z < 10 && local.y > 1.13f && !_player.Motor.Grounded && up > .7f) _jumped = true;
            if (Mathf.Abs(up)<.35f) _wall = true;
            if (up<-.85f && _wall) _ceiling = true;
            _reloaded |= _wasReloading && !gun.IsReloading && gun.Magazine == gun.MagazineCapacity;
            _wasReloading = gun.IsReloading;
            var chrono = TimeDeskHint();
            if (CanDepart)
            {
                Hint("DEPARTURE  /  START SHIFT", $"Press [{Control("Interact")}] to enter.\nPractice gear stays in the lobby.");
            }
            else if (chrono != null)
            {
                Hint(TimeDeskComplete ? "03   /   CLOCKS VERIFIED" : "03   /   TWO CLOCKS", chrono);
            }
            else if (local.y > 2.45f || local.z > 15.1f && local.x < -1f)
            {
                Hint(TrainedGravity ? "MAGNETIC ROUTE VERIFIED" : "MAGNETIC ROUTE", TrainedGravity
                    ? "Ceiling reached.\nReturn to the red carpet for the lift."
                    : $"Face the marked wall. Hold [{Control("Jump")}].\nFollow the lights to the ceiling.");
            }
            else if (local.z >= 8.8f && local.z < 15.5f && local.x < -.4f)
            {
                Hint(TrainedRange ? "02   /   RANGE VERIFIED" : "02   /   RANGE", TrainedRange
                    ? "Hit and reload logged.\nTry the two clocks on the right."
                    : _seal.Witnessed ? $"Hit confirmed.\nPress [{Control("Reload")}] to reload."
                        : $"Aim at the lit ring.\nPress [{Control("Attack")}] to fire.");
            }
            else if (local.z >= 4.5f && local.z < 9.3f && local.x < -.4f)
            {
                // Already in motion: don't print the entire keyboard composite (including
                // alternate arrow bindings) over the instructions. Keep the live jump binding.
                Hint(TrainedMovement ? "01   /   FOOTWORK VERIFIED" : "01   /   FOOTWORK", TrainedMovement
                    ? "Jump logged.\nNext: the lit seal in the left lane."
                    : $"Cross the floor marks.\nTap [{Control("Jump")}] to jump.");
            }
            else if (local.z > 15.5f)
            {
                Hint("MERIDIAN  /  DEPARTURES", "Start your shift at the lift.\nPractice is optional.");
            }
            else
            {
                Hint("MERIDIAN  /  ORIENTATION LOBBY", "Follow the red carpet to start.\nRange left. Clocks right. Both optional.");
            }
        }

        private void Hint(string title, string copy)
        {
            if (_heading.text != title) _heading.text = title;
            if (_copy.text != copy) _copy.text = copy;
        }

        private void BuildNotes()
        {
            var root = new GameObject("Orientation notes", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            root.transform.SetParent(transform,false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=2100;
            var scale=root.GetComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1920,1080);
            scale.matchWidthOrHeight=1f;
            _notes=root.GetComponent<CanvasGroup>();
            _notes.blocksRaycasts=false;
            _notes.interactable=false;
            var mat = new GameObject("Local reading shade",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            mat.transform.SetParent(root.transform,false);
            var shade = mat.GetComponent<Image>();
            shade.color = new Color(.015f,.033f,.045f,.84f);
            shade.raycastTarget = false;
            var bounds = shade.rectTransform;
            bounds.anchorMin=bounds.anchorMax=bounds.pivot=Vector2.up;
            bounds.anchoredPosition=new Vector2(48,-56);
            bounds.sizeDelta=new Vector2(543,128);
            _heading=Text(root.transform,"Heading",68,-73,25,new Color(.87f,1f,.96f), 36f);
            _copy=Text(root.transform,"Instruction",68,-111,21, Color.white, 65f);
        }

        private static TMP_Text Text(Transform parent, string label, float x, float y, float size, Color tint, float height)
        {
            var item = new GameObject(label,typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));
            item.transform.SetParent(parent,false);
            var text=item.GetComponent<TextMeshProUGUI>();
            var rt=text.rectTransform;
            rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.up;
            rt.anchoredPosition=new Vector2(x,y);
            rt.sizeDelta = new Vector2(503, height);
            text.textWrappingMode=TextWrappingModes.Normal;
            text.raycastTarget=false;
            text.fontSize=size;
            text.color=tint;
            text.fontStyle=FontStyles.Bold;
            var ink = item.AddComponent<Shadow>();
            ink.effectColor=new Color(.01f,.025f,.03f,.94f);
            ink.effectDistance=new Vector2(2,-2);
            return text;
        }
    }
}
