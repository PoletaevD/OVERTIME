using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    internal sealed class ExecutorBossHud : MonoBehaviour
    {
        public SectorRoute Route;
        public AuditorEncounter Auditor;
        public CanvasGroup Panel;
        public Image[] Segments;
        public Image[] PhaseMarkers;
        public TMP_Text Protocol, Transition, HitType, HitMarker;
        private bool _visible;
        private GameObject _panelWarning;
        private TMP_Text _bossName;
        private static readonly Color s_open = new(1f, .81f, .39f);
        private static readonly Color s_held = new(.41f, .91f, .93f);
        private RectTransform _warningIcon, _warningArrow;
        private BossHealthArc _bar;
        private Object _meterOwner;
        private int _meterPhase;
        private float _refillAge;

        private void MakeBar()
        {
            _bar = new GameObject("Phase health", typeof(RectTransform), typeof(CanvasRenderer))
                .AddComponent<BossHealthArc>();
            _bar.raycastTarget = false;
            var rect = _bar.rectTransform;
            rect.SetParent(Panel != null ? Panel.transform.parent : transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
            rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -21f);
            rect.sizeDelta = new Vector2(628f, 49f);

            if (Protocol != null) _bossName = Instantiate(Protocol, rect);
            else
            {
                _bossName = new GameObject("Boss name", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                _bossName.rectTransform.SetParent(rect, false);
                _bossName.rectTransform.anchorMin = _bossName.rectTransform.anchorMax = new Vector2(.5f, 1f);
                _bossName.font = TMP_Settings.defaultFontAsset;
            }
            _bossName.name = "Boss name";
            _bossName.enabled = true;
            _bossName.alignment = TextAlignmentOptions.Center;
            _bossName.fontSize = 21f;
            _bossName.textWrappingMode = TextWrappingModes.NoWrap;
            _bossName.fontStyle = FontStyles.Bold;
            _bossName.color = new Color32(255, 244, 224, 255);
            _bossName.outlineWidth = .16f;
            _bossName.raycastTarget = false;
            _bossName.rectTransform.anchoredPosition = new Vector2(0f, -7f);
            _bossName.rectTransform.sizeDelta = new Vector2(570f, 32f);

            // Older authored scenes still contain the original boss card.
            if (Panel == null) return;
            foreach (Transform child in Panel.transform)
                if (child != HitMarker.transform) child.gameObject.SetActive(false);
        }

        private void PresentMeter(Object owner, string title, int phase, float ratio)
        {
            if (owner == null)
            {
                if (_bar != null && _bar.gameObject.activeSelf) _bar.gameObject.SetActive(false);
                _meterOwner = null;
                return;
            }
            if (_bar == null) MakeBar();
            if (!_bar.gameObject.activeSelf) _bar.gameObject.SetActive(true);
            if (owner != _meterOwner) _bossName.text = title;
            if (owner != _meterOwner || phase < _meterPhase) _refillAge = 1f;
            else if (phase > _meterPhase) _refillAge = 0f;
            else _refillAge += Time.deltaTime;
            _meterOwner = owner;
            _meterPhase = phase;
            _bar.Show(ratio * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .38f, _refillAge)));
        }

        internal static float PhaseRatio(ExecutorTuning t, ExecutorPhase phase, float current, float maximum, float entryHealth)
        {
            // Damage can overshoot a threshold. Remember the *actual* phase start in
            // the actor's rewindable frame rather than silently erasing that damage.
            var floor = maximum * (phase == ExecutorPhase.Lockdown ? t.PursuitThreshold :
                phase == ExecutorPhase.Pursuit ? t.OverdriveThreshold : 0f);
            return Mathf.InverseLerp(floor, Mathf.Max(floor, entryHealth), current);
        }

        private void LateUpdate()
        {
            var room = Route != null && Route.ActiveRoom != null ? Route.Current : null;
            var boss = room != null ? room.Boss : null;
            var frame = boss != null ? boss.State : default;
            var visible = boss != null && frame.Started && !boss.VictoryReady;
            if (visible) PresentMeter(boss, "MERIDIAN EXECUTOR / EX-01", (int)frame.Phase, PhaseRatio(boss.Tuning, frame.Phase, frame.Health, boss.Health.Maximum, frame.PhaseEntryHealth));
            else if (Auditor != null && Auditor.Health != null && Auditor.Health.Alive)
                PresentMeter(Auditor, "THE AUDITOR", Auditor.State.Phase, Auditor.Fraction);
            else if (room != null && room.DeadAir is { Active: true, VictoryReady: false } air)
                PresentMeter(air, "DEAD AIR", (int)air.Phase, air.PhaseHealth01);
            else PresentMeter(null, null, 0, 0f);
            if (Panel == null) return;
            if (visible != _visible || Panel.gameObject.activeSelf != visible)
            {
                _visible = visible;
                Panel.gameObject.SetActive(visible);
            }
            if (!visible) return;

            Panel.alpha = 1f;
            var breach = frame.BreachAge < .46f && !frame.WeakHit;
            HitMarker.text = frame.ArmoredHit && !breach ? "[ ]" : "X";
            var hitColor = frame.WeakHit ? s_open : breach ? s_held : frame.ArmoredHit ? new Color(.69f, .76f, .80f) : Color.white;
            HitMarker.color = hitColor;
            // Keep the mark centred on ultrawide and 4:3 canvases, not only at 1920 x 1080.
            var panel = (RectTransform)Panel.transform;
            var center = -((RectTransform)panel.parent).rect.height * .5f - panel.anchoredPosition.y;
            HitMarker.rectTransform.anchoredPosition = new Vector2(0f, center);
            HitMarker.alpha = Mathf.Clamp01(1f - frame.HitAge * 3.8f);
            PresentPanelWarning(boss, frame);
        }

        private void PresentPanelWarning(ExecutorBossController boss, in ExecutorBossController.Frame frame)
        {
            var source = Vector3.zero;
            var hasWarning = boss.PurgePhase(frame) is SurfaceHeatPhase.Warning or SurfaceHeatPhase.Burst or SurfaceHeatPhase.Hot;
            if (hasWarning) source = frame.PurgeSource;
            else hasWarning = !frame.Purge.Active && boss.Arena.WallPanels != null &&
                boss.Arena.WallPanels.TryWarning(frame.WallPanels, boss.Target, out source);
            if (!boss.Health.Alive || !hasWarning || Camera.main is not Camera camera)
            {
                if (_panelWarning != null) _panelWarning.SetActive(false);
                return;
            }

            if (_panelWarning == null) CreatePanelWarning();
            _panelWarning.SetActive(true);
            var local = camera.transform.InverseTransformPoint(source);
            var direction = new Vector2(local.x, local.y);
            direction = direction.sqrMagnitude > .025f ? direction.normalized : local.z < 0f ? Vector2.down : Vector2.up;
            _warningIcon.anchoredPosition = direction * 108f;
            _warningArrow.anchoredPosition = direction * 28f;
            _warningArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        }

        private void OnDestroy()
        {
            if (_bar != null) Destroy(_bar.gameObject);
        }

        private void CreatePanelWarning()
        {
            var amber = new Color(1f, .66f, .20f);
            _panelWarning = new GameObject("Wall panel danger", typeof(RectTransform));
            _warningIcon = (RectTransform)_panelWarning.transform;
            _warningIcon.SetParent(HitMarker.rectTransform, false);
            _warningIcon.sizeDelta = new Vector2(32f, 32f);
            var plate = _panelWarning.AddComponent<Image>();
            plate.color = new Color(.09f, .045f, .02f, .92f);
            plate.raycastTarget = false;

            var sign = new GameObject("Warning symbol", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            sign.rectTransform.SetParent(_warningIcon, false);
            sign.rectTransform.sizeDelta = _warningIcon.sizeDelta;
            sign.text = "!";
            sign.font = Protocol.font;
            sign.fontSize = 25f;
            sign.fontStyle = FontStyles.Bold;
            sign.alignment = TextAlignmentOptions.Center;
            sign.color = amber;
            sign.raycastTarget = false;

            _warningArrow = new GameObject("Direction to panel", typeof(RectTransform)).GetComponent<RectTransform>();
            _warningArrow.SetParent(_warningIcon, false);
            for (var index = -1; index <= 1; index += 2)
            {
                var stroke = new GameObject("Chevron stroke", typeof(RectTransform)).AddComponent<Image>();
                stroke.rectTransform.SetParent(_warningArrow, false);
                stroke.rectTransform.anchoredPosition = new Vector2(index * 4f, 0f);
                stroke.rectTransform.sizeDelta = new Vector2(3f, 12f);
                stroke.rectTransform.localRotation = Quaternion.Euler(0f, 0f, index * 43f);
                stroke.color = amber;
                stroke.raycastTarget = false;
            }
        }
    }
}

