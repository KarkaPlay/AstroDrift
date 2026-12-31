using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Очки, комбо, множитель, рекорд (GDD §5 / DevTask шаг 7).
/// Очки за уничтожение и за пролёт впритирку (v1.11). Комбо-таймер 3 с, множитель x1–x5 (таблица GDD §5).
/// Рекорд в PlayerPrefs.
/// </summary>
public class ScoreManager : MonoBehaviour
{
    [SerializeField] private GameConfig config;

    private const string BestKey = "AstroDrift.Best";

    public static ScoreManager Instance { get; private set; }

    public int Score { get; private set; }
    public int Multiplier { get; private set; } = 1;
    public int Best { get; private set; }
    public bool NewBest { get; private set; }

    /// <summary>Счётчики забега для аналитики (v1.11).</summary>
    public int NearMisses { get; private set; }
    public int Overdrives { get; private set; }

    /// <summary>Доля оставшегося окна комбо для HUD; 0 означает, что активной серии нет.</summary>
    public float ComboWindowRemaining01
    {
        get
        {
            if (_combo <= 0 || _comboTimer <= 0f) return 0f;
            float window = PerkManager.Instance != null
                ? PerkManager.Instance.ComboWindow
                : config != null ? config.comboWindow : 3f;
            return window > 0f ? Mathf.Clamp01(_comboTimer / window) : 0f;
        }
    }

    private int _combo;
    private float _comboTimer;
    /// <summary>Действий серии в счёт следующего форсажа.</summary>
    public int OverdriveCharge => _overdriveCharge;
    private int _overdriveCharge; // действий серии в счёт следующего форсажа

    public System.Action<int, int> OnScoreChanged; // score, multiplier
    public System.Action OnComboReset;

    private void Awake()
    {
        Instance = this;
        Best = PlatformServices.Save.GetInt(BestKey, 0);
    }

    /// <summary>Инициализация, когда конфиг назначается кодом (Bootstrap).</summary>
    public void InitFrom(GameConfig cfg)
    {
        config = cfg;
        Best = PlatformServices.Save.GetInt(BestKey, 0);
    }

    private void OnEnable()
    {
        GameEvents.AsteroidDestroyed += OnAsteroidDestroyed;
        GameEvents.MissileDestroyed += OnMissileDestroyed;
        GameEvents.MissileTimeout += OnMissileTimeout;
        GameEvents.Combo += OnComboEvent;
        GameEvents.NearMiss += OnNearMiss;
    }

    private void OnDisable()
    {
        GameEvents.AsteroidDestroyed -= OnAsteroidDestroyed;
        GameEvents.MissileDestroyed -= OnMissileDestroyed;
        GameEvents.MissileTimeout -= OnMissileTimeout;
        GameEvents.Combo -= OnComboEvent;
        GameEvents.NearMiss -= OnNearMiss;
    }

    private void Update()
    {
#if UNITY_EDITOR
        // дебаг: +100 очков (Input System API — GetKeyDown недоступен при active input handling = Input System Package)
        if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) AddKill(100);
#endif
        if (_combo > 0)
        {
            _comboTimer -= Time.deltaTime;
            if (_comboTimer <= 0f)
            {
                _combo = 0;
                Multiplier = 1;
                _overdriveCharge = 0;
                OnComboReset?.Invoke();
            }
        }
    }

    private void OnAsteroidDestroyed(Vector3 pos, AsteroidSize size, int chain)
    {
        int points = size switch
        {
            AsteroidSize.Large => config.largeAsteroidScore,
            AsteroidSize.Medium => config.mediumAsteroidScore,
            _ => config.smallAsteroidScore,
        };
        AddKill(points, chain > 0);
    }

    private void OnMissileDestroyed(Vector3 pos, int chain) => AddKill(config.missileScore, chain > 0);

    private void OnMissileTimeout(Vector3 pos) { /* тайм-аут не даёт очков */ }

    private void OnComboEvent(Vector3 pos) => AddKill(config.comboMissileAsteroid);

    private void OnNearMiss(Vector3 pos)
    {
        NearMisses++;
        AddKill(config.nearMissScore);
    }

    /// <summary>Заряд форсажа 0–1: для выхлопа корабля.</summary>
    public float OverdriveCharge01
        => config != null && config.overdriveCharge > 0 ? Mathf.Clamp01(_overdriveCharge / (float)config.overdriveCharge) : 0f;

    private void ChargeOverdrive()
    {
        if (config == null || config.overdriveCharge <= 0) return;
        // Во время форсажа и сразу после него заряд не копится: неуязвимость не должна становиться постоянной.
        var pickups = PickupManager.Instance;
        if (pickups != null && (pickups.OverdriveTimeLeft > 0f || pickups.OverdriveCooldownLeft > 0f)) return;
        if (++_overdriveCharge < config.overdriveCharge) return;
        _overdriveCharge = 0;
        Overdrives++;
        GameEvents.RaiseOverdrive();
    }

    /// <param name="byBlast">Убито взрывом: очки по текущему множителю, но серия и форсаж не растут —
    /// иначе цепочки взрывов снова сделали бы форсаж вечным.</param>
    private void AddKill(int basePoints, bool byBlast = false)
    {
        // Каждое уничтожение или пролёт впритирку увеличивает combo counter на 1 (множитель — таблица GDD §5)
        if (!byBlast) _combo++;
        Multiplier = _combo switch
        {
            >= 15 => 5,
            >= 10 => 4,
            >= 6 => 3,
            >= 3 => 2,
            _ => 1,
        };
        float perkMul = PerkManager.Instance != null ? PerkManager.Instance.ScoreMultiplier : 1f;
        Score += Mathf.RoundToInt(basePoints * perkMul) * Multiplier;
        if (!byBlast) _comboTimer = PerkManager.Instance != null ? PerkManager.Instance.ComboWindow : config.comboWindow;
        OnScoreChanged?.Invoke(Score, Multiplier);
        if (!byBlast) ChargeOverdrive();
        // Порог модуля проверяет только GameManager.Update в состоянии Playing: пуля, добившая
        // астероид уже после гибели, открывала выбор поверх экрана смерти и снимала фриз.

        // Проверка рекорда
        if (Score > Best)
        {
            Best = Score;
            NewBest = true;
            PlatformServices.Save.SetInt(BestKey, Best);
            PlatformServices.Save.Flush();
            // ТЗ §3: сегментация профиля (новички < 500 / середина / опытные > 2000)
            Analytics.ProfileSetNumber("best_score", Best);
        }
    }

    /// <summary>
    /// Continue (GDD_DeathScreen_Continue §3/§10.5): счёт и множитель сохраняются,
    /// комбо-таймер перезапускается на полное окно.
    /// </summary>
    public void RestartComboWindow()
    {
        _comboTimer = PerkManager.Instance != null
            ? PerkManager.Instance.ComboWindow
            : config != null ? config.comboWindow : 3f;
    }

    /// <summary>Заглушка «+500 очков» при пустом пуле перков (GDD §15.3): без оверлея и фриза.</summary>
    public void AddStubScore(int bonus)
    {
        _combo++;
        Score += bonus;
        _comboTimer = PerkManager.Instance != null ? PerkManager.Instance.ComboWindow : config.comboWindow;
        OnScoreChanged?.Invoke(Score, Multiplier);
    }

    /// <summary>
    /// «Сбросить прогресс» (кнопка экрана настроек): обнуляет рекорд и счёт.
    /// У ISaveService нет удаления ключа — пишем 0.
    /// </summary>
    public void ResetProgress()
    {
        Best = 0;
        Score = 0;
        NewBest = false;
        PlatformServices.Save.SetInt(BestKey, 0);
        PlatformServices.Save.Flush();
        Analytics.ProfileSetNumber("best_score", 0);
    }

    public void ResetRun()
    {
        Score = 0;
        _combo = 0;
        Multiplier = 1;
        NewBest = false;
        _comboTimer = 0f;
        NearMisses = 0;
        Overdrives = 0;
        _overdriveCharge = 0;
        PerkManager.Instance?.ResetRun(); // перки забега сбрасываются (GDD §15.3: счётчик рероллов — за забег)
    }

    /// <summary>
    /// Надёжность Android (ТЗ v3, Доработка 4): приложение может быть убито
    /// без корректного завершения — сохраняем рекорд при сворачивании.
    /// </summary>
    private void OnApplicationPause(bool paused)
    {
        if (paused) PlatformServices.Save.Flush();
    }

    // WebGL: OnApplicationPause ненадёжен — дублируем фокусом. На Android оба вызова безвредны.
    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) PlatformServices.Save.Flush();
    }
}
