using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// UI «Menu & Transitions v2» (ArtDirection §1–§7). Панели — сценовые объекты;
/// GameUI навешивает поведение и играет переходы:
/// • Стартовый экран: только текст + линия-индикатор (никаких плашек), пульс §3.
/// • Переходы — по двум каноническим кривым (UiAnim), каскады 60–90 мс, unscaled time.
/// • HUD геймплея не тронут (только fade-появление §5 и притушивание в паузе §4.4).
/// • Шрифты — только через Typography (TypographyConfig); пустой конфиг = LiberationSans.
/// §8 (новая редакция): скрытая панель — НЕАКТИВНА (SetActive(false)) + alpha 0 + raycasts/
/// interactable off. Показ всегда начинается с активации (SetVisible / PrepareForShow).
/// </summary>
public class GameUI : MonoBehaviour
{
    public enum Screen { Start, Hud, Death, Pause }

    [Header("Панели (объекты сцены)")]
    [SerializeField] private GameObject hudRoot;
    [SerializeField] private GameObject startPanel;
    [SerializeField] private GameObject deathPanel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject pauseBtn;

    [Header("Стартовый экран (§2)")]
    [SerializeField] private TextMeshProUGUI startBest;       // подпись рекорда (ключ best_label)
    [SerializeField] private TextMeshProUGUI startBestValue;  // число рекорда (ключ best_value)
    [SerializeField] private TextMeshProUGUI ctaText;
    [SerializeField] private Button tapToPlayBtn;     // полноэкранная невидимая зона тапа (ux4-5)
    [SerializeField] private RectTransform startBand; // цветная плашка под логотипом: уходит вместе с ним
    [SerializeField] private RectTransform ctaRoot;   // плашка «ТАП — СТАРТ», ctaText внутри неё
    [SerializeField] private Image logoImage;         // «Astro Drift» — картинка вместо текста (любая локаль)

    [Header("UI v3: мета-прогрессия (GDD §11, Волна 1)")]
    [SerializeField] private TextMeshProUGUI pilotLevelText; // капшн карточки: pilot_level_label ↔ level_up_line (GDD_v3 §7)
    [SerializeField] private LevelCardUI levelCard;          // карточка уровня: число + бар 364×24 (UiProgressBar)
    [SerializeField] private RectTransform xpBarFill;        // заливка бара карточки (Filled, UiProgressBar)
    [SerializeField] private TextMeshProUGUI startXpGain;    // «+N XP» над карточкой при возврате с XP (GDD_v3 §8)
    [SerializeField] private Image perkProgressBarFill;      // HUD: прогресс до следующего перка (GDD §15.3)
    [SerializeField] private RectTransform menuButtonsRow;   // ряд нижних кнопок меню (SlideFade выхода/входа)
    [SerializeField] private Button menuUpgradeBtn;          // «ПРОКАЧКА» в ряду меню — открывает дерево разблокировок
    [SerializeField] private SettingsScreen settingsPanel;   // экран настроек (закрывается при смене Screen)
    [SerializeField] private UpgradeScreen upgradePanel;     // экран «ПРОКАЧКА» (закрывается при смене Screen)
    [SerializeField] private Button startShieldBtn;          // «Стартовый щит за рекламу»
    [SerializeField] private TextMeshProUGUI startShieldText;
    [SerializeField] private TextMeshProUGUI startShieldCaption;

    // LSE-ссылки (необязательны): нода с LocalizeStringEvent обычно та же, что TMP-ссылка,
    // поэтому GetLse берёт компонент с неё. Поля — для случая, когда владелец разнёс ноды.
    [SerializeField] private LocalizeStringEvent startBestValueLse;
    [SerializeField] private LocalizeStringEvent shieldCaptionLse;

    // §3.4: горячий путь (RefreshHud на каждую смену счёта) — гард по значению +
    // кэшированный массив. Сброс — LanguageService → ResetLanguageGuards (подписка одна).
    private readonly object[] _bestArgs = new object[1];
    private int _lastBestShown = -1;
    private string _shieldCaptionKey; // текущее состояние двухсостоятельной подписи щита
    private static readonly List<GameUI> _instances = new List<GameUI>();

    [Header("Тексты")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI comboChip;
    [SerializeField] private ScoreHudPanelView scoreHudPanel;
    private int _lastHudPerkThreshold = int.MinValue;
    private float _lastHudPerkProgress = -1f;

    [Header("Death (GDD_DeathScreen_v3 §2/§7)")]
    [SerializeField] private TextMeshProUGUI deathScore;      // только ЧИСЛО результата (ключ best_value)
    [SerializeField] private TextMeshProUGUI deathBest;       // только ЧИСЛО рекорда (ключ best_value)
    [SerializeField] private Button continueBtn;              // корень спрайт-кнопки: CanvasGroup + дети (бар/подписи)
    [SerializeField] private TextMeshProUGUI continueText;    // CTA 40 px (continue_cta)
    [SerializeField] private TextMeshProUGUI continueCaption; // подпись 22 px (continue_caption)
    [SerializeField] private RectTransform continueTimerFill; // заливка бара таймера оффера (UiProgressBar)
    [SerializeField] private RectTransform deathSkull;        // каскад §3
    [SerializeField] private RectTransform deathTitle;
    [SerializeField] private RectTransform deathSubtitle;
    [SerializeField] private RectTransform deathScorePanel;
    [SerializeField] private Button homeBtn;
    [SerializeField] private Button retryBtn;                 // «ЕЩЁ РАЗ» (v1.11): новый забег без захода в меню

    [Header("Кнопки")]
    [SerializeField] private Button pauseToggleBtn;
    [SerializeField] private Button resumeBtn;
    [SerializeField] private Button quitBtn;

    private ScoreManager _score;
    private int _lastMultiplier = 1;
    private Screen _screen;
    private float _lastLayoutH = -1f;  // кэш высоты: ре-лейаут только при смене разрешения
    private const float RefHeight = 1920f; // референс CanvasScaler — база пропорции стартовой группы

    // Авторская раскладка стартовой группы (источник истины): кэш позиций/размеров из сцены.
    private struct RestEntry { public RectTransform rt; public Vector2 basePos; public Vector2 restPos; public bool spread; }
    private readonly List<RestEntry> _restEntries = new List<RestEntry>();
    private bool _restCaptured;
    private readonly List<Coroutine> _transitions = new List<Coroutine>();
    private Coroutine _ctaPulse;
    private Coroutine _offerTimer;         // таймер предложения (§10.2.3)
    private bool _offerActive;             // предложение видно и таймер идёт (OfferRunning)
    private bool _offerPausedByFocus;      // приложение ушло в фон при OfferRunning (§9)
    private const float ReviewUnlockSeconds = 3f;
    private bool _leavingDeath;            // уход с Death-экрана начат: второй тап не должен обогнать рекламу
    private float _offerRemaining;         // остаток таймера для продолжения после фокуса
    private float _offerFullDuration;
    // §8: XP, полученный за последний забег (флаг для анимации возврата в меню). 0 = анимации нет.
    private int _pendingXpGain;
    private int _pendingXpStart;
    private bool _hasPendingRunResult;
    private Coroutine _menuProgressAnim;   // единая корутина «бар + +XP + пульс уровня» (GDD_v3 §8)
    private bool _deathContinueAvailable;  // на этой смерти continue ещё доступен (1 за забег)
    private bool _continueUsedThisRun;     // флаг «continue уже был» для GameManager
    private bool _continueDeclinedLogged;  // ТЗ §2.5: continue_declined уже отправлен в этой смерти (антидубль exit_to_home)

    // Сдвиги слоёв (px @1080×1920) — §4.1–§4.4
    private static readonly Vector2 SlideCta = new Vector2(0f, -40f);
    private static readonly Vector2 SlideTitle = new Vector2(0f, -60f);
    private static readonly Vector2 SlideScore = new Vector2(0f, 48f);
    private static readonly Vector2 SlideBest = new Vector2(0f, 32f);
    private static readonly Vector2 SlideButton = new Vector2(0f, 24f);
    private static readonly Vector2 SlidePause = new Vector2(0f, 40f);

    public void Init(ScoreManager score)
    {
        _score = score;
        if (scoreHudPanel == null && hudRoot != null)
            scoreHudPanel = hudRoot.GetComponentInChildren<ScoreHudPanelView>(true);
        if (scoreHudPanel != null)
        {
            scoreText = scoreHudPanel.ScoreText;
            comboChip = scoreHudPanel.MultiplierText;
            perkProgressBarFill = scoreHudPanel.ProgressFill;
            if (scoreHudPanel.PauseButton != null)
            {
                pauseToggleBtn = scoreHudPanel.PauseButton;
                pauseBtn = pauseToggleBtn.gameObject;
            }
            SectorHudView.Create(scoreHudPanel.transform);
        }
        ApplyAdaptiveStartLayout();

        // Поведение кнопок (структура — в сцене, обработчики — здесь).
        // Открытый экран настроек блокирует старт забега — и гардом здесь, и блокировкой
        // raycast на самом StartPanel (SettingsScreen.BlockMenu): одного гарда мало,
        // тап по пустому месту ловил бы невидимую зону Btn_TapToPlay.
        if (tapToPlayBtn != null) tapToPlayBtn.onClick.AddListener(() =>
        {
            if (settingsPanel != null && settingsPanel.IsOpen) return;
            GameManager.Instance.BeginRun();
        });

        // Локализация статичных текстов — компоненты LocalizeStringEvent на нодах
        // (владельцы: билдеры префабов §8.1 и Setup Scene §8.2 — привязка идёт в момент
        // создания ноды). GameUI владеет только динамикой: Arguments и рантайм-смена
        // entry (§3.1). Заголовок-картинка локали не требует. Рекорд меню — две ноды:
        // подпись best_label и число best_value (число обновляет RefreshHud, гард §3.4).
        if (!_instances.Contains(this)) _instances.Add(this);

        // Фикс «тап по TAP TO PLAY не стартует игру»: TMP-тексты стартового экрана
        // (перекрывающие полноэкранную невидимую зону тапа) перехватывали raycast.
        // Тексты — не интерактивные элементы: выключаем их raycastTarget, тап всегда
        // доходит до tapToPlayBtn в любой точке экрана (включая сам текст).
        foreach (var t in new[] { startBest, startBestValue, ctaText })
            if (t != null) t.raycastTarget = false;
        if (continueBtn != null) continueBtn.onClick.AddListener(OnContinueTapped);
        if (homeBtn != null) homeBtn.onClick.AddListener(HomeWithInterstitial);
        if (retryBtn != null) retryBtn.onClick.AddListener(RetryWithInterstitial);
        if (startPanel != null) ControlHint.Create(startPanel.transform.parent, startBest);
        if (startShieldBtn != null) startShieldBtn.onClick.AddListener(OnStartShieldTapped);
        // §8: XP приходит событием на каждой смерти (GrantRunXp) — подписка живёт весь рантайм,
        // флаг читает ShowStartCascade при возврате в меню.
        if (PilotProgressManager.Instance != null)
        {
            PilotProgressManager.Instance.OnRunXpGranted += OnRunXpGranted;
            PilotProgressManager.Instance.OnRunStarted += OnRunStarted;
        }
        RefreshPilotBlock();
        if (pauseToggleBtn != null) pauseToggleBtn.onClick.AddListener(TogglePause);
        if (resumeBtn != null) resumeBtn.onClick.AddListener(TogglePause);
        if (quitBtn != null) quitBtn.onClick.AddListener(GoHomeFromPause);

        _score.OnScoreChanged += OnScoreChanged;
        _score.OnComboReset += ShrinkCombo;
        PlatformServices.Lifecycle.PauseRequested += PauseFromBackground;

        RefreshPilotBlock();
        ShowStartImmediate();
        RefreshHud();
        StartCtaPulse();
        // Кнопка «ПРОКАЧКА» открывает экран UpgradePanel (MenuButtonUI: OpenUpgrade +
        // targetUpgradeScreen, ссылки ставит AstroDriftSceneSetup). Текстовой панели-заглушки
        // дерева разблокировок в GameUI больше нет — у кнопки ровно один экран.
        ValidateMandatoryRefs();
    }

    /// <summary>Обязательные ссылки: молчаливый ранний выход («if (scoreText != null)») —
    /// именно то, из-за чего «счёт всегда 0» дожил до ревью. Ошибка вместо тишины.</summary>
    private void ValidateMandatoryRefs()
    {
        if (hudRoot == null) Debug.LogError("GameUI: hudRoot не назначен.", this);
        if (scoreHudPanel == null) Debug.LogError("GameUI: scoreHudPanel не назначен — подключите ScoreHudPanel.prefab.", this);
        if (scoreText == null) Debug.LogError("GameUI: scoreText не назначен — HUD-счёт не обновится.", this);
        if (perkProgressBarFill == null) Debug.LogError("GameUI: perkProgressBarFill не назначен — бар перка не обновится (Hud/Score/PerkProgressBarBg/PerkProgressBarFill).", this);
        if (startBand == null) Debug.LogError("GameUI: startBand не назначен — плашка меню не уйдёт при старте (StartPanel/PosterBand).", this);
        if (ctaRoot == null) Debug.LogError("GameUI: ctaRoot не назначен — «ТАП — СТАРТ» останется на экране (StartPanel/CtaPlate).", this);
        if (startBestValue == null) Debug.LogError("GameUI: startBestValue не назначен — число рекорда не обновится (StartPanel/StartBestValue).", this);
        if (menuUpgradeBtn == null) Debug.LogError("GameUI: menuUpgradeBtn не назначен — кнопка «ПРОКАЧКА» не откроет дерево разблокировок (StartPanel/Menu Buttons/MenuButton_Upgrade).", this);
        if (retryBtn == null) Debug.LogError("GameUI: retryBtn не назначен — кнопка «ЕЩЁ РАЗ» не перезапустит забег (DeathPanel/Btn_Retry).", this);
        if (comboChip == null) Debug.LogWarning("GameUI: comboChip не назначен — множитель не покажется.", this);
        if (settingsPanel == null) Debug.LogWarning("GameUI: settingsPanel не назначен — «НАСТРОЙКИ» не откроют экран (StartPanel/SettingsPanel).", this);
        if (upgradePanel == null) Debug.LogWarning("GameUI: upgradePanel не назначен — экран «ПРОКАЧКА» не закроется при смене состояния (Canvas/UpgradePanel).", this);
    }

    /// <summary>
    /// Смена Screen (старт забега, возврат в меню, пауза, HUD) при открытом экране меню:
    /// экран обязан вернуться в меню сам, иначе Screen уехал бы в Hud, а поверх висел бы экран.
    /// Здесь же — ЕДИНСТВЕННАЯ точка лик-страховки корабля: alpha принудительно возвращается
    /// к 1 мгновенно, не дожидаясь анимации возврата меню. Забег не может начаться
    /// с прозрачным кораблём (вторая страховка — ShipController.BeginRun → ForceMenuVisualRestore).
    /// </summary>
    private void CloseSettingsIfOpen()
    {
        if (settingsPanel != null && settingsPanel.IsOpen) settingsPanel.Close();
        if (upgradePanel != null && upgradePanel.IsOpen) upgradePanel.Close();
        RestoreShipVisual();
    }

    /// <summary>Лик-страховка: alpha корабля = 1. Безопасна при отсутствии корабля/экранов.</summary>
    public static void RestoreShipVisual()
        => ShipController.Instance?.ForceMenuVisualRestore();

    // ——— Экран «ПРОКАЧКА» ———
    // Панель-заглушка дерева разблокировок удалена: единственный экран этой кнопки —
    // UpgradePanel.prefab (меню: AstroDrift → Build Upgrade Prefabs), содержимое строит
    // UpgradeScreenBuilder из PilotProgressConfig. Открытие/закрытие — UpgradeScreen
    // (MenuButtonUI: action = OpenUpgrade + targetUpgradeScreen).

    private void OnDestroy()
    {
        _instances.Remove(this);
        PlatformServices.Lifecycle.PauseRequested -= PauseFromBackground;
        if (PilotProgressManager.Instance != null)
        {
            PilotProgressManager.Instance.OnRunXpGranted -= OnRunXpGranted;
            PilotProgressManager.Instance.OnRunStarted -= OnRunStarted;
        }
        if (_score != null)
        {
            _score.OnScoreChanged -= OnScoreChanged;
            _score.OnComboReset -= ShrinkCombo;
        }
    }

    private void OnRunStarted()
    {
        _pendingXpGain = 0;
        _hasPendingRunResult = false;
    }

    private void OnRunXpGranted(int delta)
    {
        var pilot = PilotProgressManager.Instance;
        if (pilot == null) return;
        // Home repeats the grant with delta=0; the complete run result remains intact.
        _pendingXpGain = pilot.RunXpEarned;
        _pendingXpStart = pilot.RunStartXp;
        _hasPendingRunResult = _pendingXpGain > 0; // забег без очков: «+0 XP» в меню не показываем
    }

    private void OnScoreChanged(int s, int m) { RefreshHud(); PulseScore(); }

    /// <summary>
    /// Тап «ДОМОЙ» на Death-экране (единственная точка показа interstitial,
    /// GDD_DeathScreen_Continue §7: было Retry — стало Home; формула не меняется,
    /// добавлено тихое окно 60 с после reward внутри менеджера).
    /// Реклама не готова / формула не выполнена → GoHome мгновенно.
    /// Реклама показана → GoHome строго по закрытию (InterstitialClosed), fallback при ошибке.
    /// </summary>
    private void HomeWithInterstitial() => LeaveDeathScreen(() => GameManager.Instance.GoHome());

    /// <summary>«ЕЩЁ РАЗ»: та же формула рекламы, что у «Домой», чтобы новая кнопка
    /// не обходила показ и не делала его чаще.</summary>
    private void RetryWithInterstitial()
    {
        if (_leavingDeath) return;
        Analytics.Log("retry_tapped", new Dictionary<string, object> { { "score", _score != null ? _score.Score : 0 } });
        LeaveDeathScreen(() => GameManager.Instance.Retry());
    }

    private void LeaveDeathScreen(System.Action next)
    {
        if (_leavingDeath || GameManager.Instance == null || GameManager.Instance.State != GameState.Dead) return;
        _leavingDeath = true; // сбрасывает PlayDeathIn следующей смерти
        bool offerWasAlive = _offerActive;
        StopOfferTimer();
        _offerActive = false; // «Продолжить» под рекламой тоже не срабатывает
        if (!TryShowReview(offerWasAlive, next)) LeaveThroughAd(offerWasAlive, next);
    }

    private void LeaveThroughAd(bool offerWasAlive, System.Action next)
    {
        var ads = AdsFlow.Instance;
        if (ads != null && ads.TryShowInterstitial())
        {
            bool done = false;
            void OnClosed()
            {
                if (done) return;
                done = true;
                ads.InterstitialClosed -= OnClosed;
                FinishLeavingDeath(offerWasAlive, next);
            }
            ads.InterstitialClosed += OnClosed;
        }
        else
        {
            FinishLeavingDeath(offerWasAlive, next);
        }
    }

    /// <summary>Окно оценки занимает место рекламы: две вещи подряд между забегами не показываем.</summary>
    private bool TryShowReview(bool offerWasAlive, System.Action next)
    {
        bool waiting = true;
        Coroutine unlock = null;
        void OnReviewClosed(bool shown)
        {
            if (!waiting) return;
            waiting = false;
            if (unlock != null) StopCoroutine(unlock);
            _leavingDeath = true;
            if (shown) FinishLeavingDeath(offerWasAlive, next);
            else LeaveThroughAd(offerWasAlive, next); // окна не было, всё идёт как обычно
        }

        if (!ReviewFlow.TryShow(GameManager.Instance.Config, OnReviewClosed)) return false;
        if (waiting) unlock = StartCoroutine(UnlockIfReviewSilent());
        return true;

        // Площадка может промолчать. Сами не уходим: под открытым окном начался бы забег. Возвращаем
        // кнопки экрана смерти: если окно открыто, оно их закрывает, а если нет, игрок нажмёт ещё раз.
        IEnumerator UnlockIfReviewSilent()
        {
            yield return new WaitForSecondsRealtime(ReviewUnlockSeconds);
            if (!waiting) yield break;
            unlock = null;
            _leavingDeath = false;
            while (waiting && !_leavingDeath && GameManager.Instance.State == GameState.Dead) yield return null;
            waiting = false; // игрок ушёл сам: поздний ответ окна уже ничего не делает
        }
    }

    private void FinishLeavingDeath(bool offerWasAlive, System.Action next)
    {
        if (offerWasAlive)
        {
            _continueDeclinedLogged = true; // ТЗ §2.5: блокируем дубль в exit_to_home
            Analytics.Log("continue_declined", new Dictionary<string, object> { { "score", _score != null ? _score.Score : 0 } });
        }
        next();
    }

    // ——— Continue: тап по предложению (§10.2.4) ———

    private void OnContinueTapped()
    {
        if (!_offerActive) return; // таймер истёк / предложения нет — кнопка мертва
        StopOfferTimer();
        _offerActive = false;

        var gm = GameManager.Instance;
        var ads = AdsFlow.Instance;
        if (gm == null || ads == null) return;

        Analytics.Log("continue_ad_started", new Dictionary<string, object>
        {
            { "score", _score != null ? _score.Score : 0 },
            { "multiplier", _score != null ? _score.Multiplier : 1 },
        });

        // Панель: fade-out 0.25 s, blocksRaycasts=false (§5.3: панель скрыта целиком и не интерактивна)
        StopTransitions();
        SetVisible(continueBtn, false);
        SetVisible(homeBtn, false);
        SetVisible(retryBtn, false);
        _transitions.Add(StartCoroutine(FadeOut(deathPanel, 0.25f, 0f)));

        ads.ShowRewarded(onResult =>
        {
            if (onResult)
            {
                Analytics.Log("continue_ad_completed", new Dictionary<string, object>
                {
                    { "score", _score != null ? _score.Score : 0 },
                    { "multiplier", _score != null ? _score.Multiplier : 1 },
                });
                _continueUsedThisRun = true;
                // ТЗ §3: первый в жизни успешный continue — флаг «попробовал главную монетизационную фичу»
                Analytics.ProfileSetString("used_continue_once", "yes");
                gm.ContinueRun();
            }
            else
            {
                // Aborted / ошибка показа (§5.3): возврат на Death-экран без предложения,
                // без рестарта мира, без повторного каскада и таймера
                Analytics.Log("continue_ad_aborted");
                ShowDeathPanelNoOffer();
            }
        });
    }

    /// <summary>
    /// Возврат на Death-экран после aborted/failed-рекламы (§5.3): Score/BEST/Домой
    /// мгновенно alpha=1 — каскад НЕ переигрывается, таймер НЕ перезапускается.
    /// </summary>
    private void ShowDeathPanelNoOffer()
    {
        // Aborted-реклама может закрыться РАНЬШЕ, чем доиграет fade-out панели (§5.3):
        // его корутина в конце погасила бы заново показанную панель.
        StopTransitions();
        SetVisible(deathPanel, true);
        var panelCg = Cg(deathPanel);
        panelCg.alpha = 1f;
        panelCg.blocksRaycasts = true;
        panelCg.interactable = true;

        SetVisible(deathSkull, true);
        SetVisible(deathTitle, true);
        SetVisible(deathSubtitle, true);
        SetVisible(deathScorePanel, true);
        SetVisible(deathScore, true);
        SetVisible(deathBest, true);
        // §5: Continue-блок скрыт ЦЕЛИКОМ (одним fade гасился — оживляем корень), бар сброшен в 1.
        SetVisible(continueBtn, false);
        UiProgressBar.Set(continueTimerFill, 1f);
        SetVisible(homeBtn, true);
        SetVisible(retryBtn, true);
    }

    // ——— Таймер предложения (§10.2.3): unscaled, пауза при потере фокуса ———

    private void StartOfferTimer()
    {
        StopOfferTimer();
        float dur = GameManager.Instance != null && GameManager.Instance.Config != null
            ? GameManager.Instance.Config.continueOfferDuration : 5f;
        _offerFullDuration = dur;
        _offerRemaining = dur;
        UiProgressBar.Set(continueTimerFill, 1f); // §5: таймер всегда стартует с полного бара
        _offerActive = true;
        _offerTimer = StartCoroutine(OfferTimerRoutine());
    }

    private void StopOfferTimer()
    {
        if (_offerTimer != null) { StopCoroutine(_offerTimer); _offerTimer = null; }
    }

    private IEnumerator OfferTimerRoutine()
    {
        // §5: бар Continue убывает 1 → 0 линейно, unscaled (мир заморожен), пауза при потере фокуса.
        while (_offerRemaining > 0f)
        {
            if (!_offerPausedByFocus)
            {
                _offerRemaining -= Time.unscaledDeltaTime;
                UiProgressBar.Set(continueTimerFill, _offerRemaining / _offerFullDuration);
            }
            yield return null;
        }
        // OfferExpired (§5): interactable = false НЕМЕДЛЕННО, затем ОДИН fade CanvasGroup
        // корня Btn_Continue — гаснет весь блок (подпись + бар), Btn_Home остаётся.
        _offerActive = false;
        if (continueBtn != null) continueBtn.interactable = false;
        Analytics.Log("continue_timer_expired", new Dictionary<string, object>
        {
            { "score", _score != null ? _score.Score : 0 },
        });
        if (continueBtn != null)
        {
            var contCg = Cg(continueBtn);
            _transitions.Add(StartCoroutine(UiAnim.Fade(contCg, contCg.alpha, 0f, 0.25f, UiAnim.EaseInQuick, 0f, deactivateWhenHidden: true)));
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        // §9: предложение живёт, пока игрок на экране; таймер — на паузе в фоне
        if (Screen_DeathVisible)
            _offerPausedByFocus = !hasFocus;
        // В редакторе фокус уходит при каждом клике мимо Game View — там автопауза мешала бы проверкам.
        if (!hasFocus && !Application.isEditor) PauseFromBackground();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) PauseFromBackground();
    }

    /// <summary>Приложение свернули посреди забега или паузу попросила площадка: ставим обычную паузу (v1.11).
    /// Во время выбора модуля время уже заморожено — второй фриз не нужен.</summary>
    private void PauseFromBackground()
    {
        if (TimeFreeze.Frozen) return;
        TogglePause(); // сам проверяет State == Playing
    }

    private bool Screen_DeathVisible => _screen == Screen.Death && deathPanel != null && Cg(deathPanel).alpha > 0.5f;

    // ——— Типографика: роли носит TypeRoleTag (§3.5, задача 4); ручных применений в GameUI нет ———

    // ——— Экраны: показ/скрытие. §8: скрытое — НЕАКТИВНО (SetActive(false)) ———

    private static CanvasGroup Cg(Object c)
    {
        if (c == null) return null;
        var go = c switch
        {
            GameObject g => g,
            Component comp => comp.gameObject,
            _ => null,
        };
        if (go == null) return null;
        if (!go.TryGetComponent<CanvasGroup>(out var cg)) cg = go.AddComponent<CanvasGroup>();
        return cg;
    }

    /// <summary>Мгновенный показ/скрытие (§8: скрытое неактивно). Скрытие = alpha 0 +
    /// raycasts/interactable off + SetActive(false). НЕ звать посреди анимации: деактивация
    /// оборвала бы fade — для уходов есть FadeOut / Fade(..., deactivateWhenHidden: true).</summary>
    private static void SetVisible(Object c, bool visible) => UiAnim.SetVisible(Cg(c), visible);

    /// <summary>Подготовка узла к анимации входа: живой, но alpha 0 и не ловит raycast.
    /// Отличается от SetVisible: тот гасит объект целиком и убил бы следующий за ним SlideFade.</summary>
    private static void PrepareForShow(Object c)
    {
        var cg = Cg(c);
        if (cg == null) return;
        UiAnim.EnsureActive(cg);
        cg.alpha = 0f;
        cg.blocksRaycasts = false;
        cg.interactable = false;
    }

    private static RectTransform Rt(Object c)
    {
        return c switch
        {
            GameObject g => g.GetComponent<RectTransform>(),
            Component comp => comp.GetComponent<RectTransform>(),
            _ => null,
        };
    }

    // ——— UI v3: мета-прогрессия (GDD §11/§7, Волна 1) ———

    /// <summary>Обновление блока пилота (стартовый экран) + кнопки стартового щита.
    /// pilotLevel < 8 ИЛИ точка выключена → кнопки нет; использована сегодня → disabled; иначе активна.</summary>
    public void RefreshPilotBlock()
    {
        var pilot = PilotProgressManager.Instance;
        if (pilot == null) return;

        // ТЗ v1.10: карточка уровня — префаб LevelCard.prefab. Подпись «УРОВЕНЬ ПИЛОТА»
        // переводимая и статична (LocalizeStringEvent, ключ pilot_level_label), число
        // уровня и бар живут в LevelCardUI (тот же UiProgressBar, с анкорной заливкой).
        if (levelCard != null)
        {
            if (_menuProgressAnim == null) levelCard.Refresh();
        }
        else UiProgressBar.Set(Rt(xpBarFill), pilot.ProgressToNextLevel());

        // Кнопка стартового щита (§10.1)
        var gmCfg = GameManager.Instance != null ? GameManager.Instance.Config : null;
        bool pointEnabled = gmCfg != null && gmCfg.startShieldDailyRewarded;
        bool levelOk = gmCfg != null && pilot.PilotLevel >= gmCfg.startShieldUnlockPilotLevel;
        bool adReady = AdsFlow.Instance != null && AdsFlow.Instance.IsRewardedReady;
        bool show = pointEnabled && levelOk;
        bool usedToday = pilot.StartShieldUsedToday;

        // §8: прячем ДО возможной активации — кнопка, показанная прошлым кадром, при
        // снятом гейте должна уйти целиком (не остаться невидимой, но кликабельной).
        if (!show)
        {
            SetVisible(startShieldBtn, false);
            SetVisible(startShieldText, false);
            SetVisible(startShieldCaption, false);
        }
        else
        {
            SetVisible(startShieldBtn, true);
            SetVisible(startShieldText, true);
            SetVisible(startShieldCaption, true);
            startShieldBtn.interactable = !usedToday && adReady;
            if (usedToday)
            {
                SetShieldCaption("shield_used_today");
                SetShieldColors(Palette.Slab, Palette.SecondaryText);
            }
            else
            {
                SetShieldCaption(AdsFlow.RewardIsFree ? "shield_caption_free" : "shield_caption");
                SetShieldColors(Palette.PickupShield, Palette.Ink);
            }
        }
    }

    private void SetShieldColors(Color plate, Color text)
    {
        if (startShieldBtn.image != null) startShieldBtn.image.color = plate;
        if (startShieldText != null) startShieldText.color = text;
        if (startShieldCaption != null) startShieldCaption.color = text;
    }

    /// <summary>Клик «Стартовый щит за рекламу» (§10.1): ShowRewarded → MarkRewardedShown → следующий забег с 1 щитом.</summary>
    private void OnStartShieldTapped()
    {
        var pilot = PilotProgressManager.Instance;
        var ads = AdsFlow.Instance;
        if (pilot == null || ads == null || pilot.StartShieldUsedToday) return;

        Analytics.Log("start_shield_ad_started");
        ads.ShowRewarded(ok =>
        {
            if (!ok) { Analytics.Log("start_shield_ad_aborted"); return; }
            pilot.MarkStartShieldUsed();
            _startShieldPending = true; // BeginRun прочитает и выдаст щит
            Analytics.Log("start_shield_ad_completed");
            RefreshPilotBlock();
        });
    }

    /// <summary>Флаг «щит выдан на следующий забег» (читает/сбрасывает GameManager через UI).</summary>
    private bool _startShieldPending;
    public bool ConsumeStartShield()
    {
        bool v = _startShieldPending;
        _startShieldPending = false;
        return v;
    }

    /// <summary>Мгновенный вход в стартовый экран (только при инициализации сцены).</summary>
    public void ShowStartImmediate()
    {
        _screen = Screen.Start;
        StopTransitions();
        RestoreShipVisual(); // смена Screen (в т.ч. инициализация): корабль гарантированно непрозрачен
        ApplyAdaptiveStartLayout();
        SetVisible(startPanel, true);
        SetVisible(deathPanel, false);
        SetVisible(pausePanel, false);
        SetVisible(hudRoot, false);
        if (pauseBtn != null) pauseBtn.SetActive(false);
        // Элементы — в позиции покоя
        ResetRestAll();
        // Фикс плейтеста: XP/уровень пилота перечитываются при каждом показе меню
        // (после забега бар и текст показывали значения с момента Init).
        RefreshPilotBlock();
        // §8.4: мгновенный показ меню анимацию НЕ переигрывает — флаг сбрасывается.
        _pendingXpGain = 0;
        _hasPendingRunResult = false;
        if (_menuProgressAnim != null) { StopCoroutine(_menuProgressAnim); _menuProgressAnim = null; }
        SetVisible(startXpGain, false); // нода «+N XP» не должна пережить прерванную анимацию
        _lastBestShown = -1; // §8: ноды меню могли быть неактивны — число рекорда пишем заново
        StartCtaPulse();
    }

    // ——— Адаптивный лэйаут стартового экрана (любое соотношение сторон) ———

    /// <summary>
    /// Авторская раскладка (префаб, 1080×1920) — источник истины. Размер панели на узких и
    /// низких экранах держит PosterFit, поэтому размеры элементов не меняются. На высоких
    /// экранах середина и низ меню разъезжаются пропорционально высоте; верхняя группа
    /// (плашка, логотип, рекорд) стоит на своих отступах от верхней кромки.
    /// Вызывается при Init, перед каждым каскадом и при смене разрешения.
    /// </summary>
    private void ApplyAdaptiveStartLayout(bool force = false)
    {
        if (startPanel == null) return;
        if (startPanel.TryGetComponent<PosterFit>(out var fit)) fit.Apply();
        float h = ((RectTransform)startPanel.transform).rect.height;
        if (h <= 0f) return;
        if (!force && Mathf.Approximately(h, _lastLayoutH)) return;
        CaptureRestLayout();
        _lastLayoutH = h;

        float k = h / RefHeight;
        for (int i = 0; i < _restEntries.Count; i++)
        {
            var e = _restEntries[i];
            if (e.rt == null) continue;
            e.restPos = e.spread ? e.basePos * k : e.basePos;
            e.rt.anchoredPosition = e.restPos;
            _restEntries[i] = e;
        }
    }

    /// <summary>Кэш авторской раскладки стартовой группы (один раз, до первой правки позиций).</summary>
    private void CaptureRestLayout()
    {
        if (_restCaptured) return;
        _restCaptured = true;
        AddRest(startBand, false);
        AddRest(Rt(logoImage), false);
        AddRest(Rt(startBest), false);
        AddRest(Rt(startBestValue), false);
        AddRest(Rt(levelCard), true);
        AddRest(menuButtonsRow, true);
        AddRest(Rt(startShieldBtn), true);
        AddRest(ctaRoot, true);
    }

    private void AddRest(RectTransform rt, bool spread)
    {
        if (rt == null) return;
        _restEntries.Add(new RestEntry { rt = rt, basePos = rt.anchoredPosition, spread = spread });
    }

    /// <summary>Снимок авторской раскладки для тестов/отладки: «имя = pos|size».</summary>
    public string DumpRestLayout()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < _restEntries.Count; i++)
        {
            var e = _restEntries[i];
            if (e.rt == null) continue;
            sb.Append(e.rt.name).Append(" base=").Append(e.basePos).Append(" rest=").Append(e.restPos).Append(" now=").Append(e.rt.anchoredPosition).Append(" | ");
        }
        return sb.ToString();
    }

    /// <summary>Вернуть все элементы стартовой группы на rest-позицию текущего кадра.</summary>
    private void ResetRestAll()
    {
        for (int i = 0; i < _restEntries.Count; i++)
        {
            var e = _restEntries[i];
            if (e.rt != null) e.rt.anchoredPosition = e.restPos;
        }
    }


    private void StopTransitions()
    {
        foreach (var c in _transitions) if (c != null) StopCoroutine(c);
        _transitions.Clear();
        if (_menuProgressAnim != null)
        {
            StopCoroutine(_menuProgressAnim);
            _menuProgressAnim = null;
            if (levelCard != null) levelCard.EndRunFeedback();
            SetVisible(startXpGain, false);
        }
    }

    // ——— §4.1 Старт (тап по CTA): UI-часть (камера — в GameManager/CameraDirector) ———

    /// <summary>Вектора ухода ВВЕРХ за экран. UiAnim.SlideFade считает цель ухода как
    /// rest − offset, поэтому отрицательный Y-сдвиг = уход вверх в anchored-координатах.</summary>
    private static readonly Vector2 ExitUpTitle = new Vector2(0f, -480f);
    private static readonly Vector2 ExitUpBest = new Vector2(0f, -420f);
    private static readonly Vector2 ExitUpCard = new Vector2(0f, -300f);
    /// <summary>Нижний ряд кнопок уходит ВНИЗ за экран (положительный Y → rest + (0,−300)).
    /// Раньше ряд уезжал вверх вместе с карточкой — будучи самым нижним элементом меню.</summary>
    private static readonly Vector2 ExitDownRow = new Vector2(0f, 300f);

    /// <summary>
    /// Старт (решение владельца): UI уходит плавно и РАЗНОНАПРАВЛЕННО —
    /// логотип и рекорд улетают ВВЕРХ за экран (slide-out, EaseInQuick), «TAP TO PLAY» —
    /// чистый fade-out. Панель НЕ гасится мгновенно (резкий уход), но сразу перестаёт
    /// ловить raycast (повторный BeginRun), а после завершения анимаций скрывается целиком.
    /// Каскад 70 мс: лого → рекорд (подпись+число) → карточка уровня + ряд кнопок → щит.
    /// Раньше уходили только лого и BEST — карточка, ряд кнопок и щит оставались висеть.
    /// </summary>
    public void PlayStartToGame()
    {
        CloseSettingsIfOpen(); // забег вперёд экрана настроек — экран уходит сам
        _screen = Screen.Hud;
        StopCtaPulse();
        StopTransitions();
        // Фикс ux4-3 (сохранён): панель сразу НЕ интерактивна — её полноэкранное
        // невидимое Image больше не ловит тапы; альфа остаётся 1 — элементы уходят плавно.
        var startCg = Cg(startPanel);
        if (startCg != null)
        {
            startCg.blocksRaycasts = false;
            startCg.interactable = false;
        }
        SetVisible(hudRoot, false);
        // CTA: чистый fade-out 0.25 s EaseInQuick, 0 мс (без слайда — решение владельца)
        if (ctaRoot != null)
            _transitions.Add(StartCoroutine(UiAnim.Fade(Cg(ctaRoot), Cg(ctaRoot).alpha, 0f, 0.25f, UiAnim.EaseInQuick, 0f, deactivateWhenHidden: true)));
        // Логотип ASTRO DRIFT: улетает вверх за экран, 0.30 s, 0 мс
        SlideOut(startBand, ExitUpTitle, 0.30f, 0f);
        SlideOut(logoImage, ExitUpTitle, 0.30f, 0f);
        // Рекорд: подпись и число — вместе, 0.30 s, 70 мс
        SlideOut(startBest, ExitUpBest, 0.30f, 0.07f);
        SlideOut(startBestValue, ExitUpBest, 0.30f, 0.07f);
        // Карточка уровня + ряд кнопок + щит, 0.30 s, 140 мс.
        // Ряд кнопок — единственный, кто уходит ВНИЗ (он и стоит внизу): карточка и щит — вверх.
        SlideOut(levelCard, ExitUpCard, 0.30f, 0.14f);
        SlideOut(menuButtonsRow, ExitDownRow, 0.30f, 0.14f);
        // Щит анимируем только когда он реально показан (гейт уровня), иначе
        // SlideFade вернул бы его видимым на выходе из меню.
        if (IsShieldVisible) SlideOut(startShieldBtn, ExitUpCard, 0.30f, 0.14f);
        // Страховка: после завершения ухода панель скрыта целиком (alpha=0)
        _transitions.Add(StartCoroutine(HideStartPanelAfter(0.55f)));
    }

    /// <summary>Уход элемента стартовой группы (SlideFade out) в общий список переходов.
    /// §8: по завершении узел гасится целиком — невидимое в меню не остаётся живым.</summary>
    private void SlideOut(Object c, Vector2 offset, float dur, float delay)
    {
        var rt = Rt(c);
        if (rt == null) return;
        _transitions.Add(StartCoroutine(UiAnim.SlideFade(Cg(c), rt, offset, false, dur, delay, UiAnim.EaseInQuick, deactivateWhenHidden: true)));
    }

    /// <summary>Щит меню сейчас виден (гейт уровня 8 выполнен — решает RefreshPilotBlock).</summary>
    private bool IsShieldVisible
    {
        get
        {
            var cg = startShieldBtn != null ? Cg(startShieldBtn) : null;
            return cg != null && cg.alpha > 0.5f;
        }
    }

    private IEnumerator HideStartPanelAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        if (_screen == Screen.Hud) SetVisible(startPanel, false);
    }

    // ——— §4.2 Смерть → Death panel (каскад, вход EaseOutSoft) ———

    public void PlayDeathIn(int score, int best, bool newBest)
    {
        _screen = Screen.Death;
        StopTransitions();
        StopOfferTimer();
        _offerActive = false;
        _leavingDeath = false;
        _continueDeclinedLogged = false; // новая смерть — правило §2.5 начинается заново

        // §8: панель могла быть погашена предыдущим уходом (PlayDeathOut/PlayContinueOut/
        // PlayPanelOut) — оживляем ДО текстов: LSE на неактивной ноде обновит строку
        // только после OnEnable, иначе Death-экран показал бы прошлые значения.
        SetVisible(deathPanel, true);
        var panelCg = Cg(deathPanel);
        panelCg.alpha = 1f;
        panelCg.blocksRaycasts = true;
        panelCg.interactable = true;

        // §2/§7: DeathScore и DeathBest — только ЧИСЛА (ключ best_value), подписи — статичные LSE префаба.
        // §10: при пустых Arguments TMP показал бы литерал {0} — поэтому Arguments ставим здесь же.
        SetLocalized(deathScore, "best_value", Format(score));
        SetLocalized(deathBest, "best_value", Format(best));
        if (newBest && AudioManager.Instance != null) AudioManager.Instance.PlayRecord();

        // Реклама не готова → блок скрыт целиком (§5: не disabled-серое),
        // каскад без него, таймер не запускается. 1 continue за забег (§3).
        bool adReady = AdsFlow.Instance != null && AdsFlow.Instance.IsRewardedReady;
        bool offerVisible = adReady && !_continueUsedThisRun;

        // Плашка Continue всегда золотая с чёрным текстом; число рекорда золотеет при новом рекорде.
        if (deathBest != null)
            deathBest.color = newBest ? Palette.Gold : Palette.ScoreText;

        // Каскад §3: бар ВСЕГДА стартует полным (страховка к StartOfferTimer).
        UiProgressBar.Set(continueTimerFill, 1f);

        // Узлы-участники держим ЖИВЫМИ с alpha 0 (PrepareForShow), а не SetVisible —
        // тот погасил бы их вместе с будущей анимацией.
        PrepareForShow(deathSkull);
        PrepareForShow(deathTitle);
        PrepareForShow(deathSubtitle);
        PrepareForShow(deathScorePanel);
        // Заголовок входит с задержкой 0.07 с, поэтому его узел (как и скулл) стартует заранее
        // и остаётся живым до конца каскада.
        deathSkull.gameObject.SetActive(true);
        if (offerVisible)
        {
            if (AdsFlow.RewardIsFree)
            {
                SetLocalized(continueText, "continue_cta_free");
                HideContinueAdIcon();
            }
            // §2: гасится/показывается весь блок ОДНИМ CanvasGroup корня Btn_Continue
            PrepareForShow(continueBtn);
            if (continueBtn != null) continueBtn.interactable = true;
        }
        else
        {
            SetVisible(continueBtn, false);
        }
        PrepareForShow(homeBtn);
        PrepareForShow(retryBtn);

        // Каскад §3: Skull 0.00 → Title 0.07 → Subtitle 0.12 → ScorePanel 0.19 → Continue 0.26 → Home 0.33
        _transitions.Add(StartCoroutine(UiAnim.SlideFade(Cg(deathSkull.gameObject), deathSkull, SlideTitle, true, 0.35f, 0.00f, UiAnim.EaseOutSoft)));
        _transitions.Add(StartCoroutine(UiAnim.SlideFade(Cg(deathTitle.gameObject), deathTitle, SlideTitle, true, 0.35f, 0.07f, UiAnim.EaseOutSoft)));
        _transitions.Add(StartCoroutine(UiAnim.SlideFade(Cg(deathSubtitle.gameObject), deathSubtitle, SlideBest, true, 0.35f, 0.12f, UiAnim.EaseOutSoft)));
        _transitions.Add(StartCoroutine(UiAnim.SlideFade(Cg(deathScorePanel.gameObject), deathScorePanel, SlideScore, true, 0.40f, 0.19f, UiAnim.EaseOutSoft)));
        if (offerVisible)
        {
            _transitions.Add(StartCoroutine(UiAnim.SlideFade(Cg(continueBtn), Rt(continueBtn), SlideButton, true, 0.30f, 0.26f, UiAnim.EaseOutSoft)));
            _transitions.Add(StartCoroutine(StartOfferAfterCascade()));
        }
        _transitions.Add(StartCoroutine(UiAnim.SlideFade(Cg(homeBtn), Rt(homeBtn), SlideButton, true, 0.30f, 0.33f, UiAnim.EaseOutSoft)));
        // Та же задержка, что у «Домой»: тап по одной кнопке не обрывает въезд другой на полпути.
        _transitions.Add(StartCoroutine(UiAnim.SlideFade(Cg(retryBtn), Rt(retryBtn), SlideButton, true, 0.30f, 0.33f, UiAnim.EaseOutSoft)));

        Analytics.Log("death_screen_shown", new Dictionary<string, object>
        {
            { "score", score },
            { "new_best", newBest },
            { "ad_ready", adReady },
        });
        _deathContinueAvailable = offerVisible;
    }

    /// <summary>Таймер стартует через 0.56 s после входа панели — после каскада §3
    /// (последний слайд: Home 0.33 + 0.30 длительность).</summary>
    private IEnumerator StartOfferAfterCascade()
    {
        yield return new WaitForSecondsRealtime(0.56f);
        StartOfferTimer();
    }

    /// <summary>
    /// Continue fade-out панели 0.25 s EaseInQuick (§5.2 GDD) — вызывается из
    /// GameManager.ContinueRun. Предложение/таймер гасятся, каскад не переигрывается.
    /// </summary>
    public void PlayContinueOut()
    {
        StopOfferTimer();
        _offerActive = false;
        _deathContinueAvailable = false;
        StopTransitions();
        _transitions.Add(StartCoroutine(FadeOut(deathPanel, 0.25f, 0f)));
    }

    /// <summary>Без рекламы значок плёнки не нужен: прячем его и сдвигаем подписи на его место.</summary>
    private void HideContinueAdIcon()
    {
        var icon = continueBtn != null ? continueBtn.transform.Find("Icon") as RectTransform : null;
        if (icon == null || !icon.gameObject.activeSelf) return;
        icon.gameObject.SetActive(false);
        float left = icon.anchoredPosition.x; // у значка и подписей якорь слева, у значка pivot тоже слева
        foreach (var text in new[] { continueText, continueCaption })
            if (text != null) text.rectTransform.offsetMin = new Vector2(left, text.rectTransform.offsetMin.y);
    }

    /// <summary>Флаги для GameManager: continue на этой смерти доступен / уже использован в забеге.</summary>
    public bool DeathContinueAvailable => _deathContinueAvailable;
    public bool ContinueUsedThisRun => _continueUsedThisRun;

    /// <summary>ТЗ §2.5: continue_declined уже отправлен в этой смерти (антидубль exit_to_home).</summary>
    public bool ContinueDeclinedLogged => _continueDeclinedLogged;

    /// <summary>ТЗ §2.5: сейчас виден экран паузы (from = "pause" для exit_to_home).</summary>
    public bool IsPauseScreen => _screen == Screen.Pause;

    /// <summary>Сброс флага «continue использован» (GameManager.BeginRun — новый забег).</summary>
    public void ResetContinueFlag() => _continueUsedThisRun = false;

    /// <summary>HUD выключается сразу при смерти (§4.2). §8: скрытое — неактивно.
    /// Прежний FadeOut здесь анимировал уже нулевую альфу (SetVisible гасил её первым).</summary>
    public void HudOut()
    {
        SetVisible(hudRoot, false);
        if (pauseBtn != null) pauseBtn.SetActive(false);
    }

    // ——— §4.3 Retry: Death panel fade-out 0.25 s EaseInQuick, HUD fade-in 0.3 s на 0.45 s ———

    public void PlayDeathOut()
    {
        StopTransitions();
        _transitions.Add(StartCoroutine(FadeOut(deathPanel, 0.25f, 0f)));
    }

    /// <summary>HUD fade-in (§5: delay = startUnlockTime; §6.1: delay 0.45, dur 0.3).
    /// §8: вход начинается с активации — HUD гасится целиком на Death/в меню.</summary>
    public void HudIn(float delay, float dur)
    {
        CloseSettingsIfOpen(); // EnterMenu/новый забег: экран настроек не переживает смену состояния
        // RefreshHud может вызваться в этом же кадре после rewarded/старта. Сначала
        // переводим логический экран в HUD, иначе RefreshHud снова выключит панель,
        // увидев оставшийся Screen.Death.
        _screen = Screen.Hud;
        var cg = Cg(hudRoot);
        SetVisible(hudRoot, true); // SetActive(true): HUD мог быть погашен уходом
        // ScoreHudPanel is its own inactive prefab child in the saved menu scene.
        // Activating Hud alone does not activate that child, so bring it up explicitly.
        if (scoreHudPanel != null) scoreHudPanel.SetVisible(true);
        cg.alpha = 0f;
        // Кнопка паузы живёт вместе с HUD (v2-регрессия: после SetActive(false)
        // в Setup она больше нигде не включалась — в геймплее паузы не было).
        if (pauseBtn != null) pauseBtn.SetActive(true);
        _transitions.Add(StartCoroutine(UiAnim.Fade(cg, 0f, 1f, dur, UiAnim.EaseOutSoft, delay)));
    }

    // ——— §4.4 Pause / Resume (unscaled; выход быстрее входа) ———

    public void PauseIn()
    {
        CloseSettingsIfOpen();
        _screen = Screen.Pause;
        StopTransitions();
        // ux4-R2 (фикс №2): на Pause-экране кнопка паузы гасится (за оверлеем
        // она иначе видна и «висит» без дела), resume возвращает её.
        if (pauseBtn != null) pauseBtn.SetActive(false);
        // Стартовая панель могла остаться в середине fade-out (StopTransitions
        // убил корутины) — форсируем её скрытие: в HUD/паузе её не видно.
        SetVisible(startPanel, false);
        SetVisible(deathPanel, false);
        SetVisible(pausePanel, true);
        var cg = Cg(pausePanel);
        cg.alpha = 0f;
        _transitions.Add(StartCoroutine(UiAnim.Fade(cg, 0f, 1f, 0.25f, UiAnim.EaseOutSoft)));
        // Каскад 70 мс: заголовок → RESUME → HOME (текст + разделители, без плашек — §3)
        var title = pausePanel.transform.Find("PauseTitle") as RectTransform;
        var resume = pausePanel.transform.Find("Btn_Resume") as RectTransform;
        var home = pausePanel.transform.Find("Btn_Home") as RectTransform;
        SlideInEl(title, SlidePause, 0.30f, 0f);
        SlideInEl(resume, SlidePause, 0.30f, 0.07f);
        SlideInEl(home, SlidePause, 0.30f, 0.14f);
        // HUD score: fade 1→0.25 (притушить, не спрятать)
        var scoreCg = Cg(scoreHudPanel != null ? (Object)scoreHudPanel : scoreText);
        _transitions.Add(StartCoroutine(UiAnim.Fade(scoreCg, scoreCg.alpha, 0.25f, 0.25f, UiAnim.EaseOutSoft)));
    }

    public void PauseOut()
    {
        StopTransitions();
        if (scoreHudPanel != null && !scoreHudPanel.gameObject.activeSelf)
            scoreHudPanel.gameObject.SetActive(true);
        if (pauseBtn != null) pauseBtn.SetActive(true);
        // §8: уход доводится до неактивной панели (SetActive(false) ПОСЛЕ fade, не в середине)
        _transitions.Add(StartCoroutine(UiAnim.Fade(Cg(pausePanel), Cg(pausePanel).alpha, 0f, 0.22f, UiAnim.EaseInQuick, 0f, deactivateWhenHidden: true)));
        // HUD возвращается полностью видимым (страховка от заниженной альфы,
        // если пауза случилась посреди HUD-fade старта)
        var hudCg = Cg(hudRoot);
        _transitions.Add(StartCoroutine(UiAnim.Fade(hudCg, hudCg.alpha, 1f, 0.22f, UiAnim.EaseInQuick)));
        var scoreCg = Cg(scoreHudPanel != null ? (Object)scoreHudPanel : scoreText);
        _transitions.Add(StartCoroutine(UiAnim.Fade(scoreCg, scoreCg.alpha, 1f, 0.22f, UiAnim.EaseInQuick)));
        _screen = Screen.Hud;
    }

    private void SlideInEl(RectTransform rt, Vector2 offset, float dur, float delay)
    {
        if (rt == null) return;
        PrepareForShow(rt); // §8: узел оживает здесь — уход гасил его целиком
        _transitions.Add(StartCoroutine(UiAnim.SlideFade(Cg(rt), rt, offset, true, dur, delay, UiAnim.EaseOutSoft)));
    }

    // ——— §4.5 Home: панели уже ушли (PlayPanelOut), стартовый UI каскадом ———

    public void PlayPanelOut()
    {
        StopTransitions();
        StopCtaPulse();
        // Панели fade-out 0.25 s EaseInQuick (какая видима — та и уходит)
        if (Cg(deathPanel).alpha > 0.5f)
            _transitions.Add(StartCoroutine(FadeOut(deathPanel, 0.25f, 0f)));
        if (Cg(pausePanel).alpha > 0.5f)
            _transitions.Add(StartCoroutine(FadeOut(pausePanel, 0.25f, 0f)));
        // Фикс адаптива (адаптация экранов): HUD (счёт/чип/пауза) при выходе в меню
        // оставался видимым — «25» висело над логотипом. Из Playing напрямую GoHome
        // возможен (клавиатура/пульт), из паузы score оставался притушенным (0.25).
        var hudCg = Cg(hudRoot);
        if (hudCg != null && hudCg.alpha > 0.05f)
        {
            if (pauseBtn != null) pauseBtn.SetActive(false);
            _transitions.Add(StartCoroutine(UiAnim.Fade(hudCg, hudCg.alpha, 0f, 0.20f, UiAnim.EaseInQuick, 0f, deactivateWhenHidden: true)));
        }
    }

    /// <summary>
    /// Каскад стартового UI (возврат в меню): лого 150 мс → рекорд (подпись + число) 220 мс →
    /// карточка уровня + ряд кнопок 290 мс → щит + CTA 360 мс, по 0.35 s EaseOutSoft —
    /// ровно те же элементы и в том же порядке, что и уход в PlayStartToGame.
    /// Раньше возвращались только лого/BEST/CTA: карточка, ряд кнопок и щит оставались
    /// «уже пришедшими», и меню после старта выглядело иначе, чем до него.
    /// </summary>
    public void ShowStartCascade()
    {
        CloseSettingsIfOpen();
        _screen = Screen.Start;
        StopTransitions();
        ApplyAdaptiveStartLayout(force: true); // rest-позиции под текущий кадр ДО старта каскада
        SetVisible(startPanel, true); // §8: оживление ДО каскада (панель могла быть погашена)
        var startCg = Cg(startPanel);
        startCg.alpha = 1f;
        startCg.blocksRaycasts = true;
        if (pauseBtn != null) pauseBtn.SetActive(false);
        // Фикс плейтеста: перечитываем XP/уровень пилота при возврате в меню (Home).
        // ВАЖНО: до каскада — RefreshPilotBlock решает, виден ли щит; иначе SlideFade
        // показал бы щит всегда, даже когда гейт уровня не выполнен.
        RefreshPilotBlock();
        _lastBestShown = -1; // §8: ноды меню были неактивны — число рекорда пишем заново
        ResetRestAll(); // страховка от прерванных на середине уходов (StopTransitions)

        SlideInEl(startBand, SlideTitle, 0.35f, 0.15f);
        SlideInEl(Rt(logoImage), SlideTitle, 0.35f, 0.15f);
        SlideInEl(Rt(startBest), SlideBest, 0.35f, 0.22f);
        SlideInEl(Rt(startBestValue), SlideBest, 0.35f, 0.22f);
        SlideInEl(Rt(levelCard), SlideButton, 0.35f, 0.29f);
        // Ряд кнопок возвращается ОТРАЖЕНИЕМ ухода: снизу вверх (SlideFade: from = rest − offset).
        // Так он приходит ровно с той стороны, куда ушёл, и садится точно на rest.
        SlideInEl(menuButtonsRow, ExitDownRow, 0.35f, 0.29f);
        if (IsShieldVisible) SlideInEl(Rt(startShieldBtn), SlideButton, 0.35f, 0.36f);
        SlideInEl(ctaRoot, SlideCta, 0.35f, 0.36f);
        StartCtaPulse();

        // §8: анимация мета-прогрессии — только если в забеге реально был грант XP.
        if (_menuProgressAnim != null) { StopCoroutine(_menuProgressAnim); _menuProgressAnim = null; }
        if (_hasPendingRunResult) _menuProgressAnim = StartCoroutine(MenuProgressGainRoutine());
    }

    private IEnumerator FadeIn(GameObject go, float dur, float delay)
    {
        SetVisible(go, true);
        yield return UiAnim.Fade(Cg(go), 0f, 1f, dur, UiAnim.EaseOutSoft, delay);
    }

    /// <summary>Уход панели/HUD: по завершении объект гасится целиком (§8: скрытое — неактивно).</summary>
    private IEnumerator FadeOut(GameObject go, float dur, float delay)
    {
        yield return UiAnim.Fade(Cg(go), Cg(go).alpha, 0f, dur, UiAnim.EaseInQuick, delay, deactivateWhenHidden: true);
    }

    // ——— Result presentation in the existing pilot level card ———
    private const float XpBarAnimStart = 0.64f;
    private const float LevelPulseDur = 0.45f;

    private static float PilotProgressAt(long xp, int level)
    {
        long current = PilotProgressManager.XpForLevel(level);
        long next = PilotProgressManager.XpForLevel(level + 1);
        return Mathf.Clamp01((float)((xp - current) / (double)(next - current)));
    }

    private void ShowRunProgress(long displayedXp, int level, int startXp)
    {
        float progress = PilotProgressAt(displayedXp, level);
        int earned = (int)System.Math.Max(0, displayedXp - startXp);
        if (levelCard != null) levelCard.ShowProgress(level, progress, earned);
        else
        {
            UiProgressBar.Set(Rt(xpBarFill), progress);
            SetLocalized(startXpGain, "xp_gain", earned);
        }
    }

    private IEnumerator MenuProgressGainRoutine()
    {
        var pilot = PilotProgressManager.Instance;
        int gain = _pendingXpGain;
        int startXp = _pendingXpStart;
        _pendingXpGain = 0;
        _hasPendingRunResult = false;
        if (pilot == null) yield break;
        long endXp = (long)startXp + gain;
        long displayedXp = startXp;
        int level = PilotProgressManager.LevelFromXp(startXp);
        int initialLevel = level;
        int finalLevel = PilotProgressManager.LevelFromXp(endXp);
        float segmentDuration = Mathf.Clamp(1.35f / (finalLevel - level + 1), 0.25f, 0.8f);
        SetLocalized(pilotLevelText, "pilot_level_label");
        SetVisible(startXpGain, false);
        if (levelCard != null) levelCard.BeginRunFeedback();
        var feedback = levelCard != null ? levelCard.RunFeedback : Cg(startXpGain);
        ShowRunProgress(displayedXp, level, startXp);
        yield return new WaitForSecondsRealtime(XpBarAnimStart);
        if (feedback != null)
        {
            feedback.gameObject.SetActive(true);
            feedback.blocksRaycasts = false;
            feedback.interactable = false;
            float fade = 0f;
            while (fade < 0.16f)
            {
                feedback.alpha = Mathf.SmoothStep(0f, 1f, fade / 0.16f);
                yield return null;
                fade += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            }
            feedback.alpha = 1f;
        }
        while (displayedXp < endXp)
        {
            long threshold = PilotProgressManager.XpForLevel(level + 1);
            long segmentEnd = System.Math.Min(endXp, threshold);
            long segmentStart = displayedXp;
            float elapsed = 0f;
            while (elapsed < segmentDuration)
            {
                float t = Mathf.Clamp01(elapsed / segmentDuration);
                float eased = t * t * (3f - 2f * t);
                displayedXp = segmentStart + (long)System.Math.Round((segmentEnd - segmentStart) * (double)eased);
                ShowRunProgress(displayedXp, level, startXp);
                yield return null;
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            }
            displayedXp = segmentEnd;
            ShowRunProgress(displayedXp, level, startXp);
            if (segmentEnd == threshold)
            {
                // Let the full bar read before resetting it for the next level.
                yield return new WaitForSecondsRealtime(0.12f);
                level++;
                ShowRunProgress(displayedXp, level, startXp);
                if (levelCard != null)
                {
                    levelCard.ShowLevelMessage("run_level_up", level);
                    levelCard.PulseLevelNumber(LevelPulseDur);
                }
                yield return new WaitForSecondsRealtime(0.35f);
            }
        }
        ShowRunProgress(endXp, finalLevel, startXp);
        if (finalLevel - initialLevel > 1 && levelCard != null)
            levelCard.ShowLevelMessage("level_up_line", initialLevel, finalLevel);
        yield return new WaitForSecondsRealtime(1.3f);
        if (feedback != null)
        {
            float fade = 0f;
            while (fade < 0.25f)
            {
                feedback.alpha = 1f - Mathf.Clamp01(fade / 0.25f);
                yield return null;
                fade += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            }
        }
        if (levelCard != null) levelCard.EndRunFeedback();
        else SetVisible(startXpGain, false);
        _menuProgressAnim = null;
    }

    // ——— Пульс CTA (§3): alpha текста 1→0.9→1, период 1.8 s, синхронно с линией ———

    private void StartCtaPulse()
    {
        StopCtaPulse();
        if (ctaText == null) return;
        _ctaPulse = StartCoroutine(CtaPulseRoutine());
    }

    private void StopCtaPulse()
    {
        if (_ctaPulse != null) { StopCoroutine(_ctaPulse); _ctaPulse = null; }
        if (ctaText != null) ctaText.alpha = 1f;
    }

    // Пульс прозрачности текста CTA (§3): 100% → 90% → 100%, период 1.8 s: на золотой плашке более слабый текст выглядел бы выключенным.
    // Линия-индикатор удалена (решение владельца ux4-6) — текст остался единственным якорем.
    private IEnumerator CtaPulseRoutine()
    {
        float t = 0f;
        while (true)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Repeat(t / UiAnim.CtaPulsePeriod, 1f);
            // Текст: 100% → 90% → 100% за период (масштаб НЕ трогаем — §3.3)
            ctaText.alpha = 1f - 0.1f * (1f - Mathf.Cos(k * 2f * Mathf.PI)) * 0.5f;
            yield return null;
        }
    }

    // ——— Gameplay score HUD — presentation is stored in ScoreHudPanel.prefab. ———

    public void RefreshHud()
    {
        if (_score == null) return;
        int score = _score.Score;
        if (scoreHudPanel != null)
        {
            scoreHudPanel.SetScore(Format(score));
            bool visible = _screen == Screen.Hud || _screen == Screen.Pause;
            scoreHudPanel.SetVisible(visible);
            scoreHudPanel.SetCombo(_score.Multiplier, _score.ComboWindowRemaining01);
        }

        int multiplier = _score.Multiplier;
        if (multiplier > _lastMultiplier) PulseCombo();
        _lastMultiplier = multiplier;
        RefreshHudPerkProgress();
        RefreshBestValue(_score.Best);
    }

    private void Update()
    {
        if (_score != null && scoreHudPanel != null && (_screen == Screen.Hud || _screen == Screen.Pause))
            scoreHudPanel.SetCombo(_score.Multiplier, _score.ComboWindowRemaining01);
        RefreshHudPerkProgress();
    }

    private void RefreshHudPerkProgress()
    {
        if (_score == null || scoreHudPanel == null) return;
        PerkManager perks = PerkManager.Instance;
        bool available = perks != null && perks.PerkProgressAvailable;
        int threshold = available ? perks.NextPerkThreshold : int.MinValue;
        float progress = available ? perks.PerkProgress(_score.Score) : 0f;
        bool thresholdChanged = available && _lastHudPerkThreshold != int.MinValue && threshold != _lastHudPerkThreshold;
        bool changed = available && (!Mathf.Approximately(progress, _lastHudPerkProgress) || threshold != _lastHudPerkThreshold);
        bool animate = changed && _lastHudPerkProgress >= 0f && !thresholdChanged;
        scoreHudPanel.SetPerkProgress(available, progress, animate);
        _lastHudPerkThreshold = threshold;
        _lastHudPerkProgress = available ? progress : -1f;
    }

    private void RefreshBestValue(int best)
    {
        if (best == _lastBestShown) return;
        var lse = GetLse(startBestValueLse, startBestValue);
        if (lse == null) return;
        _lastBestShown = best;
        _bestArgs[0] = Format(best);
        lse.StringReference.Arguments = _bestArgs;
        lse.RefreshString();
    }

    /// <summary>Сброс гардов §3.4 при смене локали. Подписка на SelectedLocaleChanged
    /// ровно одна и живёт в LanguageService (§3.5) — здесь только вызываемый хук.</summary>
    public static void ResetLanguageGuards()
    {
        for (int i = 0; i < _instances.Count; i++)
        {
            var ui = _instances[i];
            if (ui == null) continue;
            ui._lastBestShown = -1;
            if (ui._score != null) ui.RefreshBestValue(ui._score.Best);
        }
    }

    /// <summary>Refreshes composed L10n.Get labels if startup continued via watchdog
    /// before the asynchronous GameTexts preload finished.</summary>
    public static void RefreshLocalizedRuntimeLabels()
    {
        for (int i = 0; i < _instances.Count; i++)
        {
            var ui = _instances[i];
            if (ui == null) continue;
            ui.RefreshHud();
            ui.RefreshPilotBlock();
        }
    }

    /// <summary>Двухсостоятельная подпись щита: смена TableEntryReference (§8.1),
    /// а не прямая запись .text (§3.6).</summary>
    private void SetShieldCaption(string key)
    {
        if (_shieldCaptionKey == key) return; // уже это состояние — загрузку не дёргаем
        _shieldCaptionKey = key;
        ApplyEntry(GetLse(shieldCaptionLse, startShieldCaption), key, null);
    }

    /// <summary>Холодный путь: entry + Arguments (динамика §8.2).</summary>
    private void SetLocalized(TextMeshProUGUI tmp, string key, params object[] args)
        => ApplyEntry(GetLse(null, tmp), key, args);

    /// <summary>Компонентный текст на ноде, которую создаёт сам GameUI (§8.0).
    /// Слушатель OnUpdateString → tmp.text вешаем в рантайме: билдеры префабов делают
    /// это persistent-listener'ом, а нода, созданная кодом, обязана получить его сама —
    /// иначе строка загружается, но в TMP не пишется (наблюдение задачи 6 по Title).</summary>
    private static void AddLocalized(TextMeshProUGUI tmp, string key)
    {
        if (tmp == null) return;
        var lse = tmp.gameObject.AddComponent<LocalizeStringEvent>();
        var captured = tmp;
        lse.OnUpdateString.AddListener(v => captured.text = v);
        ApplyEntry(lse, key, null);
    }

    /// <summary>
    /// Присваивает таблицу/entry/аргументы и ПЕРЕЗАПУСКАЕТ загрузку.
    /// Простой RefreshString() здесь не годится: он молча выходит, если операции загрузки
    /// ещё нет (нода создана кодом → OnEnable отработал на пустой ссылке; либо entry
    /// сменился после загрузки). Присваивание StringReference даёт ClearChangeHandler +
    /// RegisterChangeHandler, а первый подписчик запускает ForceUpdate → HandleLocaleChange.
    /// Таблица уже в памяти → строка приходит в том же кадре.
    /// </summary>
    private static void ApplyEntry(LocalizeStringEvent lse, string key, object[] args)
    {
        if (lse == null || string.IsNullOrEmpty(key)) return;
        var ls = lse.StringReference;
        if (ls == null) return;
        ls.TableReference = "GameTexts";
        ls.TableEntryReference = key;
        ls.Arguments = args;
        lse.StringReference = ls;
    }

    /// <summary>LSE с ноды: сериализованная ссылка (если задана), иначе компонент рядом
    /// с существующей TMP-ссылкой.</summary>
    private static LocalizeStringEvent GetLse(LocalizeStringEvent cached, TextMeshProUGUI tmp)
    {
        if (cached != null) return cached;
        return tmp != null ? tmp.GetComponent<LocalizeStringEvent>() : null;
    }

    private void PulseCombo()
    {
        if (scoreHudPanel == null || scoreHudPanel.MultiplierRoot == null) return;
        StopCoroutine(nameof(PulseComboRoutine));
        StartCoroutine(PulseComboRoutine());
    }

    private IEnumerator PulseComboRoutine()
    {
        RectTransform rt = scoreHudPanel.MultiplierRoot;
        float t = 0f;
        float dur = 0.18f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            float ease = Mathf.Sin(k * Mathf.PI);
            rt.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 1.07f, ease);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    private void PulseScore()
    {
        if (scoreText == null) return;
        StopCoroutine(nameof(PulseScoreRoutine));
        StartCoroutine(PulseScoreRoutine());
    }

    private IEnumerator PulseScoreRoutine()
    {
        RectTransform rt = scoreText.rectTransform;
        float t = 0f;
        float dur = 0.15f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            float ease = Mathf.Sin(k * Mathf.PI);
            rt.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 1.12f, ease);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    private void ShrinkCombo()
    {
        StopCoroutine(nameof(PulseComboRoutine));
        RefreshHud();
        if (scoreHudPanel == null || scoreHudPanel.MultiplierRoot == null ||
            (scoreHudPanel.CanvasGroup != null && scoreHudPanel.CanvasGroup.alpha <= 0f))
            return;
        StartCoroutine(ShrinkComboRoutine());
    }

    private IEnumerator ShrinkComboRoutine()
    {
        RectTransform rt = scoreHudPanel.MultiplierRoot;
        float t = 0f;
        float dur = 0.16f;
        Vector3 from = rt.localScale;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            rt.localScale = Vector3.Lerp(from, Vector3.one * 0.88f, k);
            yield return null;
        }
        rt.localScale = Vector3.one;
        RefreshHud(); // сброс серии: возвращаем приглушённый x1
    }

    // ——— Пауза / Home ———

    private void TogglePause()
    {
        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing || BreatherShieldOffer.AdRunning) return;
        // §0.5: установка/снятие фриза только через TimeFreeze (один владелец timeScale)
        if (!TimeFreeze.Frozen)
        {
            TimeFreeze.Freeze();
            PauseIn();
            PlatformServices.Lifecycle.GameplayStop();
            GameManager.Instance.SetPausedBanner(true); // §4.5: пауза — не геймплей, баннер скрыт
            // ТЗ §2.4: один агрегат на оба ветвления — «какой % забегов прерывается паузой?»
            Analytics.Log("pause_toggled", new Dictionary<string, object> { { "action", "open" } });
        }
        else
        {
            TimeFreeze.Unfreeze();
            PauseOut();
            PlatformServices.Lifecycle.GameplayStart();
            GameManager.Instance.SetPausedBanner(false); // §4.5: баннер вернётся, если State == Playing
            Analytics.Log("pause_toggled", new Dictionary<string, object> { { "action", "close" } });
        }
    }

    private void GoHomeFromPause()
    {
        TimeFreeze.Unfreeze(); // §0.5: EnterMenu() продублирует снятие фриза (идемпотентно)
        GameManager.Instance.GoHome();
    }

    private static string Format(int v) => v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');
}
