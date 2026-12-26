using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Overtime.Editor
{
    internal sealed class ShiftDeveloperConsole : EditorWindow
    {
        private const int HistoryLimit = 64;
        private static readonly Color Ink = new Color32(228, 231, 221, 255);
        private static readonly Color Ember = new Color32(255, 155, 91, 255);
        private static ShiftDeveloperConsole s_window;

        private readonly List<string> _history = new();
        private int _historyIndex;
        private TextField _prompt;
        private ScrollView _transcript;
        private EditorWindow _returnTo;
        private bool _inPlay;
        private bool _pausedByUs;
        private CursorLockMode _previousLock;
        private bool _previousVisibility;
        private TemporalDirector _director;
        private PlaygroundInput _claimedInput;

        [InitializeOnLoadMethod]
        private static void RegisterHotkey()
        {
            InputSystem.onAfterUpdate -= PollGameView;
            InputSystem.onAfterUpdate += PollGameView;
        }

        private static void PollGameView()
        {
            if (s_window != null || !EditorApplication.isPlaying || EditorApplication.isPaused || !Application.isFocused ||
                Keyboard.current?.backquoteKey.wasPressedThisFrame != true) return;

            // Never interrupt an input-system update to create an editor window or change Play Mode.
            EditorApplication.delayCall -= OpenFromGameView;
            EditorApplication.delayCall += OpenFromGameView;
        }

        private static void OpenFromGameView()
        {
            if (s_window == null && EditorApplication.isPlaying && !EditorApplication.isPaused) Toggle();
        }

        [MenuItem("OVERTIME/Developer Console _F6", false, 1)]
        internal static void Toggle()
        {
            if (s_window != null)
            {
                s_window.Close();
                return;
            }

            var previous = focusedWindow;
            var window = CreateInstance<ShiftDeveloperConsole>();
            window._returnTo = previous;
            window.titleContent = new GUIContent("OVERTIME  /  Developer Console");
            window.minSize = new Vector2(510f, 290f);
            var view = previous != null ? previous.position : new Rect(160, 160, 800, 600);
            window.position = new Rect(view.x + Mathf.Max(0f, (view.width - 650f) * .5f), view.y + 42f, 650, 400);
            window.ShowUtility();
            window.Focus();
        }

        private void OnEnable()
        {
            s_window = this;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            _inPlay = EditorApplication.isPlaying;
            if (!_inPlay) return;

            // The simulation uses unscaled time and multiple input consumers; pause the Editor,
            // not timeScale. Preserve a manual pause, including when opened for frame inspection.
            _director = FindFirstObjectByType<TemporalDirector>();
            _previousLock = Cursor.lockState;
            _previousVisibility = Cursor.visible;
            _pausedByUs = !EditorApplication.isPaused;
            if (_pausedByUs) EditorApplication.isPaused = true;
            EditorApplication.pauseStateChanged += OnPauseStateChanged;
            var player = _director != null ? _director.ControlledPlayer : null;
            var route = FindFirstObjectByType<SectorRoute>();
            if (player != null && !player.Suspended && !_director.RewardSelection && route != null &&
                !route.Transferring && !route.Finished && _director.HasLivingPlayer)
            {
                // This gate belongs to the input map, not the director's reward flow. It also
                // flushes held powers and requires fresh fire/jump edges when closing.
                _claimedInput = player.Input;
                _claimedInput.SetRewardSelection(true);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnPauseStateChanged(PauseState state)
        {
            if (state != PauseState.Unpaused || !_inPlay) return;
            _pausedByUs = false;
            Close();
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode && state != PlayModeStateChange.ExitingEditMode) return;
            _inPlay = false;
            Close();
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.pauseStateChanged -= OnPauseStateChanged;
            if (s_window == this) s_window = null;
            if (!_inPlay || !EditorApplication.isPlaying) return;

            if (_returnTo != null) _returnTo.Focus();
            // The command itself may have opened a perk picker or started travel.
            var route = FindFirstObjectByType<SectorRoute>();
            if (_director != null && (_director.RewardSelection || route != null && route.Transferring))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = _director.RewardSelection;
            }
            else
            {
                if (_claimedInput != null) _claimedInput.SetRewardSelection(false);
                Cursor.lockState = _previousLock;
                Cursor.visible = _previousVisibility;
            }

            if (_pausedByUs) EditorApplication.isPaused = false;
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.backgroundColor = (Color)new Color32(17, 24, 31, 255);
            root.style.paddingLeft = root.style.paddingRight = 12f;
            root.style.paddingTop = root.style.paddingBottom = 10f;
            var title = new Label("MERIDIAN     /     SHIFT CONSOLE                                      EDITOR ONLY");
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = Ember;
            title.style.marginBottom = 8f;
            root.Add(title);

            var shortcuts = new VisualElement();
            shortcuts.style.flexDirection = FlexDirection.Row;
            shortcuts.style.flexWrap = Wrap.Wrap;
            foreach (var command in new[] { "status", "rooms", "boss 1", "boss 2", "reward", "heal", "chrono", "legendary", "help" })
            {
                shortcuts.Add(new Button(() => Run(command)) { text = command });
            }

            root.Add(shortcuts);
            _transcript = new ScrollView(ScrollViewMode.Vertical);
            _transcript.style.flexGrow = 1f;
            _transcript.style.flexBasis = 0f;
            _transcript.style.marginTop = _transcript.style.marginBottom = 7f;
            root.Add(_transcript);
            Write(ShiftConsoleCommands.Help, Ink);
            if (_inPlay) Write(ShiftConsoleCommands.Execute("status"), Ink);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            _prompt = new TextField { maxLength = 160, name = "shift-command" };
            _prompt.style.flexGrow = 1f;
            row.Add(_prompt);
            row.Add(new Button(() => Run(_prompt.value)) { text = "Run  ↵" });
            root.Add(row);
            var note = _inPlay ? (_pausedByUs ? "Paused until closed" : "Already paused · stays paused") : "Start a shift for live commands";
            var footer = new Label(note + "     /     ↑ ↓  History     /     Esc or F6  Close");
            footer.style.color = (Color)new Color32(164, 184, 197, 255);
            footer.style.marginTop = 6f;
            root.Add(footer);
            root.RegisterCallback<KeyDownEvent>(KeyDown, TrickleDown.TrickleDown);
            root.schedule.Execute(() => _prompt.Focus());
        }

        private void KeyDown(KeyDownEvent evt)
        {
            switch (evt.keyCode)
            {
                case KeyCode.Escape:
                case KeyCode.BackQuote:
                    evt.StopImmediatePropagation();
                    Close();
                    return;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    Run(_prompt.value);
                    break;
                case KeyCode.UpArrow:
                case KeyCode.DownArrow:
                    _historyIndex = Mathf.Clamp(_historyIndex + (evt.keyCode == KeyCode.UpArrow ? -1 : 1), 0, _history.Count);
                    var recalled = _historyIndex < _history.Count ? _history[_historyIndex] : "";
                    _prompt.SetValueWithoutNotify(recalled);
                    _prompt.SelectRange(recalled.Length, recalled.Length);
                    break;
                default:
                    return;
            }

            evt.StopImmediatePropagation();
        }

        private void Run(string line)
        {
            var command = line.Trim();
            if (command.Length == 0) return;
            if (_history.Count == HistoryLimit) _history.RemoveAt(0);
            _history.Add(command);
            _historyIndex = _history.Count;
            Write("›  " + command, Ember);
            Write(ShiftConsoleCommands.Execute(command), Ink);
            _prompt.SetValueWithoutNotify("");
            _prompt.Focus();
        }

        private void Write(string line, Color color)
        {
            var label = new Label(line) { enableRichText = false };
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.color = color;
            label.style.marginBottom = 5f;
            _transcript.Add(label);
            while (_transcript.contentContainer.childCount > HistoryLimit * 2)
            {
                _transcript.contentContainer.RemoveAt(0);
            }

            _transcript.schedule.Execute(() => _transcript.verticalScroller.value = _transcript.verticalScroller.highValue);
        }
    }
}
