using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Overtime.ProtocolInk;

namespace Overtime
{
    // One terminal at the lobby and at each suspended shift. Pausing gates the simulation driver
    // itself: ordinary Time.timeScale cannot suspend OVERTIME's independent timelines.
    [DefaultExecutionOrder(-160)]
    internal sealed class MeridianShell : MonoBehaviour
    {
        internal const string TitleScene = "OVERTIME";
        internal const string RunScene = "Security Route Stage 05B";
        internal enum Sheet { Closed, Title, Paused, Manual, Settings, DeadAirSettings, Finished, Leave, Exit, Loading }

        private sealed class Row
        {
            internal RectTransform Box;
            internal TMP_Text Caption;
            internal TMP_Text Detail;
        }

        // The printed selection mark spans y=17..50, centred on a 67-unit row.
        private const float RowHeight = 67f;
        private const float SettingsRowHeight = 60f;
        internal const int NightShiftOption = 4;
        // Opt-in prototype is paused. Retain its menu, scheduler and presentation for reactivation.
        internal static bool VariantShiftAvailable { get; set; } = false;
        private static int TitleQuitOption => NightShiftOption + (VariantShiftAvailable ? 1 : 0);
        private const int BackgroundOption = 5;
        private const int TimingOption = 6;
        private const int SettingsBack = 7;
        private readonly Row[] _rows = new Row[8];
        private readonly TMP_Text[] _codes = new TMP_Text[7];
        private readonly TMP_Text[] _operations = new TMP_Text[7];
        private static readonly Color32 s_sunset = new(255, 142, 76, 255);
        private RectTransform _paper;
        private RectTransform _highlight;
        private RectTransform _clip;
        private CanvasGroup _overlay;
        private ShiftPrint _wordmark;
        private TMP_Text _title, _line, _hint, _meta;
        private Image _blackout, _dim;
        private Canvas _occludedHud;
        private MeridianCalibre _machine;
        private ShiftScore _score;
        private PlaygroundPlayer _player;
        private PlaygroundHud _hud;
        private TemporalDirector _director;
        private SectorRoute _route;
        private Sheet _returnTo;
        private int _returnIndex;
        private int _selected;
        private int _count;
        private bool _initialized;
        private bool _menuHadFocus;
        private ControllerNavigation _navigation;
        private bool _wasPaused;
        private bool _optionsDirty;
        private bool _padHints;
        private bool _endSeen;
        private float _endDelay;
        private float _intro;
        private float _outro;
        private float _openAge;
        private float _savedTimeScale;
        private Vector2 _lastMouse;
        private string _destination;
        private AsyncOperation _loading;

        internal Sheet Page { get; private set; }
        internal int Selection => _selected;
        internal ShiftScore Score => _score;
        internal static int? ReplaySeed { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearSeed()
        {
            ReplaySeed = null;
            _orientationRequested = false;
        }

        private static bool _orientationRequested;

        internal static bool TakeOrientationRequest()
        {
            bool requested = _orientationRequested;
            _orientationRequested = false;
            return requested;
        }

        internal void DepartOrientation(bool reset = false)
        {
            if (_route != null && _route.Orientation != null && Page is Sheet.Closed or Sheet.Leave)
                Travel(RunScene, orientation: reset);
        }

        internal static int ResolveSeed(int natural)
        {
            var result = ReplaySeed ?? natural;
            ReplaySeed = null;
            return result;
        }

        private void Start()
        {
            if (_initialized || gameObject.scene.name != TitleScene) return;
            ShiftSettings.Load();
            _machine = gameObject.AddComponent<MeridianCalibre>();
            _machine.Setup();
            Prepare();
            Show(Sheet.Title);
        }

        internal void Bind(SectorRoute route, TemporalDirector director, PlaygroundPlayer player)
        {
            if (_initialized) return;
            _route = route;
            _director = director;
            _player = player;
            _player.Input.PauseManaged = true;
            _hud = _player.GetComponentInChildren<PlaygroundHud>();
            ShiftSettings.Load();
            Apply();
            Prepare();
            Page = Sheet.Closed;
            _overlay.gameObject.SetActive(false);
            MeridianLuminance.Attach(gameObject, route, director);
            if (gameObject.scene.name == RunScene && NightShiftPilot.TakeRequest() && VariantShiftAvailable)
                NightShiftPilot.Attach(route,director);
            if (_hud != null) gameObject.AddComponent<MeridianReadouts>().Bind(_hud,director,route);
        }

        private void Prepare()
        {
            _initialized = true;
            _menuHadFocus = _player != null ? _player.Input.Focused : Application.isFocused;
            _score = gameObject.AddComponent<ShiftScore>();
            _score.Bind(_route, _director);
            var view = new GameObject("MERIDIAN / Shift terminal", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            view.transform.SetParent(transform,false);
            var canvas = view.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            var scaler = view.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.matchWidthOrHeight = 1f;
            _overlay = view.GetComponent<CanvasGroup>();
            _clip = (RectTransform)view.transform;
            _paper = new GameObject("Screen print", typeof(RectTransform)).GetComponent<RectTransform>();
            _paper.SetParent(_clip, false);
            Place(_paper,0,0,1920,1080);
            if (_route != null)
            {
                _dim = Fill("Dim", _clip, new Color32(7, 12, 17, 179));
                _dim.transform.SetAsFirstSibling();
            }
            Print(ShiftPrint.Cut.Field,0,0,1280,1080,Color.white);
            Print(ShiftPrint.Cut.Emblem,108,944,85,39,Paper);
            Text("MERIDIAN", 208,938,234,46,28,Paper,FontStyles.Bold).characterSpacing=7.4f;
            _meta = Text("",459,938,397,44,18,s_sunset,FontStyles.Bold);
            _meta.alignment = TextAlignmentOptions.Right;
            _meta.characterSpacing = 4;
            _wordmark = Print(ShiftPrint.Cut.Wordmark,98,716,710,100,Paper);
            _wordmark.rectTransform.localScale = new Vector3(1.10f,1.10f,1);
            _title = Text(string.Empty,99,690,741,139,83,Paper,FontStyles.Bold);
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 48;
            _title.fontSizeMax = 83;
            _line = Text(string.Empty,109,632,761,60,27,Muted);
            _highlight = Print(ShiftPrint.Cut.Selection,108,493,34,RowHeight,s_sunset).rectTransform;
            for (var i=0; i<_rows.Length; i++)
            {
                var row = new Row();
                _rows[i] = row;
                row.Box = new GameObject($"Option {i:00}",typeof(RectTransform)).GetComponent<RectTransform>();
                row.Box.SetParent(_paper,false);
                Place(row.Box,108,494-i*79,638,RowHeight);
                row.Caption = Text(string.Empty,60,0,373,RowHeight,32,Paper,FontStyles.Bold,row.Box);
                row.Caption.characterSpacing = .65f;
                row.Detail = Text(string.Empty,421,0,201,RowHeight,28,s_sunset,FontStyles.Bold,row.Box);
                row.Detail.alignment = TextAlignmentOptions.Right;
            }
            for (var i=0; i<_codes.Length; i++)
            {
                var y = 555-i*55;
                _codes[i] = Text("",109,y,200,50,21,s_sunset,FontStyles.Bold);
                _operations[i] = Text("",310,y,525,50,23,Paper);
            }
            _hint = Text("",109,78,764,43,22,Muted);
            _blackout = Fill("Cut to shift",_clip,Color.clear);
            _blackout.gameObject.SetActive(false);
        }

        private TMP_Text Text(string text, float x, float y, float width, float height, float size, Color tint,
            FontStyles style = FontStyles.Normal, Transform parent = null)
        {
            var label = new GameObject("Type",typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent ?? _paper, false);
            Place(label.rectTransform,x,y,width,height);
            label.font = TMP_Settings.defaultFontAsset;
            Style(label,size,tint,style);
            label.SetText(text);
            return label;
        }

        private ShiftPrint Print(ShiftPrint.Cut cut,float x,float y,float width,float height,Color tint)
        {
            var mark = new GameObject(cut.ToString(),typeof(RectTransform),typeof(CanvasRenderer)).AddComponent<ShiftPrint>();
            mark.rectTransform.SetParent(_paper,false);
            mark.raycastTarget = false;
            mark.Shape = cut;
            mark.color = tint;
            Place(mark.rectTransform,x,y,width,height);
            return mark;
        }

        private Image Line(float x,float y,float width,float height,Color tint, Transform parent = null)
        {
            var line = Fill("Rule",parent ?? _paper,tint);
            Place(line.rectTransform,x,y,width,height);
            return line;
        }

        private static Image Fill(string label, Transform parent, Color tint)
        {
            var image = new GameObject(label,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent,false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.sizeDelta = Vector2.zero;
            image.rectTransform.anchoredPosition = Vector2.zero;
            image.raycastTarget = false;
            image.color = tint;
            return image;
        }

        private void Show(Sheet next, int selected = 0)
        {
            if (Page == Sheet.Settings && _optionsDirty)
            {
                ShiftSettings.Save();
                _optionsDirty = false;
            }
            Page = next;
            if (_dim != null)
                _dim.color = new Color32(7, 12, 17, next == Sheet.Finished ? (byte)224 : (byte)179);
            _overlay.gameObject.SetActive(true);
            _openAge = 0;
            _navigation.Reset();
            _lastMouse = Mouse.current?.position.ReadValue() ?? Vector2.zero;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _count = 0;
            _wordmark.enabled = next == Sheet.Title;
            _title.enabled = !_wordmark.enabled;
            var manual = next == Sheet.Manual;
            // Eight settings hitboxes fit between the footer (top 121) and subtitle (bottom 632).
            var settings = next == Sheet.Settings;
            var firstRow = settings ? 557f : manual ? 139f : 508f;
            var pitch = settings ? 62f : next == Sheet.DeadAirSettings ? 72f : 81f;
            var rowHeight = settings ? SettingsRowHeight : RowHeight;
            _highlight.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight);
            foreach (var code in _codes) code.enabled = manual;
            foreach (var item in _operations) item.enabled = manual;
            _hint.SetText(_padHints ? "Stick to move     /     A to select" : "Arrows to move     /     Enter to select");
            _meta.SetText(_route == null ? "" : $"SHIFT   /   {unchecked((uint)_route.Progression.Seed):X8}");
            void Heading(string label, string sub)
            {
                _title.SetText(label);
                _line.SetText(sub);
            }
            void Action(string caption, string detail = "")
            {
                var row = _rows[_count];
                row.Box.anchoredPosition = new Vector2(108f, firstRow - _count * pitch);
                row.Box.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight);
                row.Caption.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight);
                row.Detail.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight);
                row.Caption.SetText(caption);
                row.Detail.SetText(detail);
                row.Box.gameObject.SetActive(true);
                _count++;
            }
            switch (next)
            {
                case Sheet.Title:
                    Heading("", "Your shift ended at 18:00. The tower disagrees.");
                    Action("START SHIFT");
                    Action("FIELD MANUAL");
                    Action("SETTINGS");
                    Action("PRACTICE LOBBY");
                    if (VariantShiftAvailable) Action("VARIANT SHIFT");
                    if (!Application.isEditor) Action("QUIT");
                    break;
                case Sheet.Paused:
                    Heading("ON HOLD", $"Floor  {_route.RoomIndex+1:00}   /   {_route.Current.RoomName}");
                    Action("RESUME");
                    Action("FIELD MANUAL");
                    Action("SETTINGS");
                    Action(_route.Orientation != null ? "LEAVE LOBBY" : "END SHIFT");
                    DeviceHints();
                    break;
                case Sheet.Finished:
                    var seconds = (int)_route.Elapsed;
                    Heading(_route.Finished ? "CLOCKED OUT" : "SHIFT ENDED",
                        $"Floor {_route.RoomIndex+1:00}    /    {seconds/60:00}:{seconds%60:00}    /    {_route.EnemiesDefeated} down    /    {_route.PowersUsed} time shifts");
                    Action("NEW SHIFT");
                    Action("REPLAY SEED");
                    Action("TITLE");
                    _hint.SetText("Replay the same route or roll a new tower.");
                    break;
                case Sheet.Manual:
                    Heading("FIELD MANUAL","Take one weapon. Cross the exit to pick a protocol.");
                    ManualBindings();
                    Action("BACK");

                    break;
                case Sheet.Settings:
                    Heading("SETTINGS", "Changes apply immediately.");
                    Action("MUSIC");
                    Action("SOUND EFFECTS");
                    Action("LOOK SPEED");
                    Action("REDUCE MOTION");
                    Action("HUD");
                    Action("RUN IN BACKGROUND");
                    Action("DEAD AIR TIMING");
                    Action("BACK");
                    Values();
                    DeviceHints();
                    break;
                case Sheet.DeadAirSettings:
                    Heading("DEAD AIR TIMING", "Split marks cue silent beats. +ms allows a later press.");
                    Action("TIMING WINDOW");
                    Action("INPUT OFFSET");
                    Action("GUIDE CLICK");
                    Action("CONTROLLER PULSE");
                    Action("BACK");
                    DeadAirSettings.Load();
                    DeadAirValues();
                    DeviceHints();
                    break;
                case Sheet.Leave:
                    Heading(_route.Orientation != null ? "LEAVE ORIENTATION?" : "END SHIFT?",
                        _route.Orientation != null ? "Practice is optional. Your run starts with fresh supplies." : "Leaving discards this run and its protocols.");
                    Action("KEEP PLAYING");
                    Action(_route.Orientation != null ? "RESET PRACTICE" : "REPLAY SEED");
                    Action(_route.Orientation != null ? "START REAL RUN" : "NEW SHIFT");
                    Action("RETURN TO TITLE");
                    break;
                case Sheet.Exit:
                    Heading("CLOCK OUT?", "Close OVERTIME and return to the desktop.");
                    Action("BACK");
                    Action("QUIT GAME");
                    break;
            }
            for (var i = _count; i < _rows.Length; i++) _rows[i].Box.gameObject.SetActive(false);
            _selected = Mathf.Clamp(selected,0,_count-1);
            Paint(true);
        }

        private void ManualBindings()
        {
            Rule(0,_padHints ? "STICK + A" : "WASD + SPACE","Move. Hold jump by a surface to attach.");
            Rule(1,_padHints ? "RT / LT / B" : "MOUSE / F","Fire, aim or strike at close range.");
            Rule(2,_padHints ? "LEFT / X / Y" : "Q / R / E","Switch, reload, take ARC.");
            Rule(3,_padHints ? "HOLD  LB" : "HOLD  1","Reset both you and the world.");
            Rule(4,_padHints ? "HOLD  RIGHT" : "HOLD  2","Rewind the world. Keep moving.");
            Rule(5,_padHints ? "HOLD  UP" : "HOLD  3","Recall yourself. The world moves on.");
            Rule(6,_padHints ? "HOLD  RB" : "HOLD  SHIFT","Slow the world. Keep your own tempo.");
            _hint.SetText(_padHints ? "View     /     Inspect your protocols" : "Tab     /     Inspect your protocols");
        }

        private void DeviceHints()
        {
            switch (Page)
            {
                case Sheet.Manual: ManualBindings(); break;
                case Sheet.DeadAirSettings:
                case Sheet.Settings: _hint.SetText(_padHints ? "Left / right to adjust     /     B to return" : "Left / right to adjust     /     Esc to return"); break;
                case Sheet.Paused: _hint.SetText(_padHints ? "Start     /     Resume this shift" : "Esc     /     Resume this shift"); break;
                case Sheet.Finished: break;
                default: _hint.SetText(_padHints ? "Stick to move     /     A to select" : "Arrows to move     /     Enter to select"); break;
            }
        }

        private void Rule(int index, string code, string action)
        {
            _codes[index].SetText(code);
            _operations[index].SetText(action);
        }

        private void Values()
        {
            _rows[0].Detail.SetText($"<  {Mathf.RoundToInt(ShiftSettings.Music*100)}%  >");
            _rows[1].Detail.SetText($"<  {Mathf.RoundToInt(ShiftSettings.Effects*100)}%  >");
            _rows[2].Detail.SetText($"<  {Mathf.RoundToInt(ShiftSettings.LookSpeed*100)}%  >");
            _rows[4].Detail.SetText(ShiftSettings.EdgeHud ? "< EDGE >" : "< DIAL >");
            _rows[3].Detail.SetText(ShiftSettings.ReduceMotion ? "<  ON  >" : "<  OFF  >");
            _rows[BackgroundOption].Detail.SetText(ShiftSettings.RunInBackground ? "[X]  ON" : "[ ]  OFF");
        }

        private void DeadAirValues()
        {
            _rows[0].Detail.SetText(DeadAirSettings.Assist ? "< WIDE >" : "< STANDARD >");
            _rows[1].Detail.SetText($"< {DeadAirSettings.LatencyMilliseconds:+0;-0;0} ms >");
            _rows[2].Detail.SetText(DeadAirSettings.Guide ? "< ON >" : "< OFF >");
            _rows[3].Detail.SetText(DeadAirSettings.Haptics ? "< ON >" : "< OFF >");
        }

        private void Paint(bool instant)
        {
            for (var i = 0; i < _count; i++)
            {
                var row = _rows[i];
                var active = _selected == i;
                var options = Page is Sheet.Settings or Sheet.DeadAirSettings;
                row.Caption.color = active ? Paper : new Color32(162,176,188,255);
                row.Caption.fontSize = options ? (active ? 35f : 31f) : (active ? 43f : 34f);
                row.Caption.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
                if (!options || i >= (Page == Sheet.DeadAirSettings ? 4 : TimingOption)) row.Detail.SetText("");
                row.Detail.color = active ? s_sunset : Muted;
            }
            if (instant || ShiftSettings.ReduceMotion) _highlight.anchoredPosition = _rows[_selected].Box.anchoredPosition;
        }

        private void Apply()
        {
            if (_player == null) return;
            _player.Input.LookMultiplier = ShiftSettings.LookSpeed;
            if (_hud != null) _hud.ApplyReducedMotion(ShiftSettings.ReduceMotion);
            else _player.CameraRig.ReducedMotion = ShiftSettings.ReduceMotion;
        }

        internal void Change(int step)
        {
            if (step == 0) return;
            if (Page == Sheet.DeadAirSettings && _selected < 4)
            {
                switch (_selected)
                {
                    case 0: DeadAirSettings.Assist = !DeadAirSettings.Assist; break;
                    case 1: DeadAirSettings.LatencyMilliseconds = Mathf.Clamp(DeadAirSettings.LatencyMilliseconds + (step < 0 ? -10 : 10), -200, 200); break;
                    case 2: DeadAirSettings.Guide = !DeadAirSettings.Guide; break;
                    case 3: DeadAirSettings.Haptics = !DeadAirSettings.Haptics; break;
                }
                DeadAirSettings.Save();
                DeadAirValues();
                _score.Select();
                return;
            }
            if (Page != Sheet.Settings || _selected >= TimingOption) return;
            var delta = Mathf.Sign(step)*.05f;
            switch (_selected)
            {
                case 0: ShiftSettings.Music = Mathf.Clamp01(ShiftSettings.Music+delta); break;
                case 1: ShiftSettings.Effects = Mathf.Clamp01(ShiftSettings.Effects+delta); break;
                case 2: ShiftSettings.LookSpeed = Mathf.Clamp(ShiftSettings.LookSpeed+delta,.25f,2.5f); break;
                case 3: ShiftSettings.ReduceMotion = !ShiftSettings.ReduceMotion; break;
                case 4:
                    ShiftSettings.EdgeHud = !ShiftSettings.EdgeHud;
                    if (MeridianReadouts.Active != null) MeridianReadouts.Active.SelectDisplay(ShiftSettings.EdgeHud);
                    break;
                case BackgroundOption:
                    ShiftSettings.RunInBackground = !ShiftSettings.RunInBackground;
                    ShiftSettings.Save();
                    break;
            }
            _optionsDirty = _selected != BackgroundOption;
            Values();
            Apply();
            _score.Select();
        }

        internal void Choose(int index)
        {
            if (index < 0 || index >= _count || index == _selected || Page is Sheet.Loading or Sheet.Closed) return;
            _selected = index;
            _score.Select();
            Paint(false);
        }

        internal void Accept()
        {
            if (Page is Sheet.Closed or Sheet.Loading) return;
            _score.Commit();
            switch (Page)
            {
                case Sheet.Title:
                case Sheet.Paused:
                    if (_selected == 0)
                    {
                        if (Page == Sheet.Title) Travel(RunScene);
                        else Resume();
                    }
                    else if (_selected == 3 && Page == Sheet.Title) Travel(RunScene, orientation: true);
                    else if (_selected == 3) Show(Sheet.Leave);
                    else if (VariantShiftAvailable && _selected == NightShiftOption && Page == Sheet.Title) Travel(RunScene, night:true);
                    else if (!Application.isEditor && _selected == TitleQuitOption && Page == Sheet.Title) Show(Sheet.Exit);
                    else
                    {
                        _returnTo = Page;
                        _returnIndex = _selected;
                        Show(_selected == 1 ? Sheet.Manual : Sheet.Settings);
                    }
                    break;
                case Sheet.Settings:
                    if (_selected == SettingsBack) Show(_returnTo,_returnIndex);
                    else if (_selected == TimingOption) Show(Sheet.DeadAirSettings);
                    else Change(1);
                    break;
                case Sheet.DeadAirSettings:
                    if (_selected == 4) Show(Sheet.Settings, TimingOption);
                    else Change(1);
                    break;
                case Sheet.Manual:
                    Show(_returnTo,_returnIndex);
                    break;
                case Sheet.Finished:
                    Travel(_selected == 2 ? TitleScene : RunScene, _selected == 1);
                    break;
                case Sheet.Leave:
                    if (_selected == 0) Resume();
                    else if (_route.Orientation != null && _selected < 3) DepartOrientation(_selected == 1);
                    else Travel(_selected == 3 ? TitleScene : RunScene, _selected == 1);
                    break;
                case Sheet.Exit:
                    if (_selected == 1 && !Application.isEditor) Application.Quit();
                    else Show(Sheet.Title,TitleQuitOption);
                    break;
            }
        }

        internal void Cancel()
        {
            switch (Page)
            {
                case Sheet.DeadAirSettings: Show(Sheet.Settings, TimingOption); break;
                case Sheet.Paused: Resume(); break;
                case Sheet.Leave: Show(Sheet.Paused,3); break;
                case Sheet.Exit: Show(Sheet.Title,TitleQuitOption); break;
                case Sheet.Manual:
                case Sheet.Settings: Show(_returnTo,_returnIndex); break;
                case Sheet.Closed: Suspend(false); break;
                default: return;
            }
            _score.Select();
        }

        private void Suspend(bool finished)
        {
            if (_route == null || _route.Transferring || Page != Sheet.Closed) return;
            if (!finished && (_director.RewardSelection || !_director.HasLivingPlayer || _route.Finished)) return;
            _player.Suspended = true;
            _director.RequireNewFirePress(); // Flush gameplay edges queued between simulation ticks.
            _player.SetRewardSelection(true);
            _savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            _wasPaused = true;
            _score.Ducked = true;
            if (finished && _hud != null && _hud.TryGetComponent<Canvas>(out var canvas) && canvas.enabled)
            {
                _occludedHud = canvas;
                canvas.enabled = false;
            }
            Show(finished ? Sheet.Finished : Sheet.Paused);
        }

        private void Resume()
        {
            Page = Sheet.Closed;
            _overlay.gameObject.SetActive(false);
            _score.Ducked = false;
            _player.SetRewardSelection(false);
            _player.Suspended = false;
            RestoreTime();
        }

        private void Travel(string destination, bool replay = false, bool orientation = false, bool night = false)
        {
            if (!Application.CanStreamedLevelBeLoaded(destination))
            {
                _hint.SetText("Scene missing. Check the active Build Profile.");
                _hint.color = s_sunset;
                return;
            }
            ReplaySeed = replay ? _route.Progression.Seed : (int?)null;
            _orientationRequested = orientation;
            NightShiftPilot.RequestNext(VariantShiftAvailable && destination == RunScene && !orientation &&
                (night || NightShiftPilot.IsOptedIn(_route)));
            if (_route != null && !_player.Suspended)
            {
                _player.Suspended = true;
                _player.SetRewardSelection(true);
            }
            _overlay.gameObject.SetActive(true);
            Page = Sheet.Loading;
            _score.Ducked = true;
            _blackout.gameObject.SetActive(true);
            _destination = destination;
            _outro = 0;
        }

        private void Update()
        {
            if (!_initialized) return;
            var dt = Mathf.Min(.08f,Time.unscaledDeltaTime);
            var hasFocus = _player != null ? _player.Input.Focused : Application.isFocused;
            // Keep presentation, loading and results ticking, but ignore all menu
            // input until the first frame after focus returns (including the focus click).
            var readInput = hasFocus && _menuHadFocus;
            _menuHadFocus = hasFocus;
            if (!readInput)
            {
                _navigation.Reset();
                _lastMouse = Mouse.current?.position.ReadValue() ?? Vector2.zero;
            }
            var keyboard = readInput ? Keyboard.current : null;
            var pad = readInput ? Gamepad.current : null;
            var escape = keyboard?.escapeKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true;
            if (Page == Sheet.Closed)
            {
                if (_route == null) return;
                if ((_player.Combat.GameOver || _route.Finished) && _route.UsesTerminalResults)
                {
                    if (!_endSeen)
                    {
                        _endDelay = ShiftSettings.ReduceMotion ? .6f : 1.8f;
                        _endSeen = true;
                    }
                    if ((_endDelay -= dt) <= 0f) Suspend(true);
                }
                else
                {
                    _endSeen = false;
                    if (escape && !VendingShopHud.BlocksPause) Cancel();
                }
                return;
            }
            if (Page == Sheet.Loading)
            {
                _outro = Mathf.Min(1f, _outro + dt*(ShiftSettings.ReduceMotion ? 8f : 1.85f));
                if (_machine != null && !ShiftSettings.ReduceMotion) _machine.Frame(_outro*_outro);
                _blackout.color = new Color(.028f,.052f,.079f,Mathf.SmoothStep(0f,1f,_outro));
                if (_outro >= 1f && _loading == null)
                {
                    RestoreTime();
                    _loading = SceneManager.LoadSceneAsync(_destination, LoadSceneMode.Single);
                }
                return;
            }
            _intro = ShiftSettings.ReduceMotion || _route != null ? 1f : Mathf.Min(1f,_intro+dt*2.7f);
            _paper.anchoredPosition = new Vector2((Mathf.SmoothStep(0f,1f,_intro)-1f)*34f,0f);
            _overlay.alpha = Mathf.Clamp01(_intro*1.6f);
            _openAge += dt;
            _highlight.anchoredPosition = Vector2.Lerp(_highlight.anchoredPosition,_rows[_selected].Box.anchoredPosition,
                ShiftSettings.ReduceMotion ? 1f : 1f-Mathf.Exp(-42f*dt));
            if (!readInput) return;
            bool viaPad = pad != null && (pad.leftStick.ReadValue().sqrMagnitude > .39f ||
                pad.dpad.ReadValue().sqrMagnitude > .25f || pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                pad.startButton.wasPressedThisFrame);
            if (viaPad != _padHints && (viaPad || keyboard?.anyKey.wasPressedThisFrame == true || Mouse.current?.leftButton.wasPressedThisFrame == true))
            {
                _padHints = viaPad;
                DeviceHints();
            }
            if (escape || pad?.buttonEast.wasPressedThisFrame == true)
            {
                Cancel();
                return;
            }
            var stick = _navigation.Read(pad?.leftStick.ReadValue() ?? Vector2.zero);
            if (keyboard?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true || stick.y < 0)
                Choose((_selected+1)%_count);
            else if (keyboard?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true || stick.y > 0)
                Choose((_selected+_count-1)%_count);
            else if (keyboard?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true || stick.x < 0)
                Change(-1);
            else if (keyboard?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true || stick.x > 0)
                Change(1);
            if (keyboard?.enterKey.wasPressedThisFrame == true || keyboard?.numpadEnterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
            {
                Accept();
                return;
            }
            var mouse = Mouse.current;
            if (mouse == null) return;
            var pointer = mouse.position.ReadValue();
            var clicked = mouse.leftButton.wasPressedThisFrame && _openAge > .07f;
            var scroll = mouse.scroll.ReadValue().y;
            if ((_lastMouse-pointer).sqrMagnitude <= 1f && !clicked && Mathf.Abs(scroll)<.01f) return;
            _lastMouse = pointer;
            for (var i=0; i<_count; i++)
            {
                var rect = _rows[i].Box;
                if (!RectTransformUtility.RectangleContainsScreenPoint(rect,pointer,null)) continue;
                Choose(i);
                if ((Page == Sheet.Settings && i < TimingOption) || (Page == Sheet.DeadAirSettings && i < 4))
                {
                    if (clicked)
                    {
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,pointer,null,out var p);
                        Change(p.x < 534f ? -1 : 1);
                    }
                    else if (Mathf.Abs(scroll) > .01f) Change(scroll < 0 ? -1 : 1);
                }
                else if (clicked) Accept();
                return;
            }
        }

        private void RestoreTime()
        {
            if (!_wasPaused) return;
            Time.timeScale = _savedTimeScale;
            _wasPaused = false;
        }

        private void OnDestroy()
        {
            if (_occludedHud != null) _occludedHud.enabled = true;
            if (_player != null && _player.Input != null) _player.Input.PauseManaged = false;
            RestoreTime();
            if (_optionsDirty) ShiftSettings.Save();
        }
    }
}
