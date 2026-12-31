using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Перки и левелап-выбор (GDD §15). Перки — модификаторы поверх GameConfig в рантайме
/// (GameConfig.asset НИКОГДА не мутируется, GDD §12). Читатели модификаторов:
/// ShipWeapon (fireInterval/bulletSpeed/bulletRadius/Piercing), ShipController (angular),
/// ScoreManager (score mult), ScoreManager.comboWindow, MissileSpawner→Missile (turnRate).
/// Архитектурно перк применим в любой момент — задел под Wave 3 «Loadout» (Roadmap).
/// </summary>
public class PerkManager : MonoBehaviour
{
    public static PerkManager Instance { get; private set; }

    [SerializeField] private PerkConfig config;
    [SerializeField] private GameConfig gameConfig;

    private readonly Dictionary<PerkId, int> _stacks = new Dictionary<PerkId, int>();
    private int _nextThresholdIndex;
    private int _thresholdsLeftDiff; // «последняя разница» для генерации порогов после конца массива
    private int _nextThresholdValue;
    private int _lastThresholdValue; // порог, уже пройденный в текущем забеге (база для прогресс-бара HUD)
    private bool _offerPending;      // оверлей открыт/ожидает выбора — порог не тикает повторно
    private int _rerollsLeft;
    private int _freeRerollsLeft;

    /// <summary>Порог пересечён, оверлей должен открыться (GameManager → GameUI).</summary>
    public event System.Action<PerkDefinition[]> OnLevelUpOffer;

    /// <summary>Перк применён по тапу игрока (звук/флоатинг-текст).</summary>
    public event System.Action<PerkDefinition> OnPerkChosen;

    public void InitFrom(PerkConfig cfg, GameConfig gcfg)
    {
        config = cfg;
        gameConfig = gcfg;
        ResetRun();
    }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Сброс забега: стаки перков, порог, реролл (счётчик рероллов — за забег, GDD §15.3).</summary>
    public void ResetRun()
    {
        _stacks.Clear();
        _nextThresholdIndex = 0;
        _thresholdsLeftDiff = 0;
        _nextThresholdValue = ThresholdAt(0);
        _lastThresholdValue = 0;
        _offerPending = false;
        _rerollsLeft = config != null ? config.rerollPerRun : 1;
        _freeRerollsLeft = config != null ? Mathf.Max(0, config.freeRerollsPerRun) : 1;
    }

    /// <summary>После конца массива каждый следующий интервал растёт на levelUpTailGrowth, GDD §6.</summary>
    private int ThresholdAt(int index)
    {
        int[] t = gameConfig != null ? gameConfig.levelUpScoreThresholds : null;
        if (t == null || t.Length == 0) return int.MaxValue;
        if (index < t.Length) return t[index];
        long lastDiff = t.Length > 1 ? System.Math.Max(1000L, (long)t[t.Length - 1] - t[t.Length - 2]) : 1000L;
        long growth = System.Math.Max(0, gameConfig.levelUpTailGrowth);
        long extra = (long)index - t.Length + 1;
        long threshold = t[t.Length - 1] + extra * lastDiff + growth * extra * (extra + 1) / 2;
        return (int)System.Math.Min(int.MaxValue, threshold);
    }

    private int NextThresholdValue()
    {
        int value = _nextThresholdValue;
        int nextIdx = _nextThresholdIndex + 1;
        _thresholdsLeftDiff = ThresholdAt(nextIdx) - value; // для шага вперёд
        _nextThresholdIndex = nextIdx;
        _lastThresholdValue = value;                        // HUD: база прогресса между порогами
        _nextThresholdValue = ThresholdAt(nextIdx);
        return value;
    }

    // ——— HUD: прогресс до следующего перка (GDD §15.3) ———

    /// <summary>Очки следующего порога перка (int.MaxValue — пороги не заданы).</summary>
    public int NextPerkThreshold => _nextThresholdValue;

    /// <summary>Очки предыдущего порога (0 — перк ещё не взят ни разу).</summary>
    public int LastPerkThreshold => _lastThresholdValue;

    /// <summary>true = есть осмысленный интервал до следующего перка (иначе бар в HUD скрыт).</summary>
    public bool PerkProgressAvailable => _nextThresholdValue != int.MaxValue && _nextThresholdValue > _lastThresholdValue;

    /// <summary>Прогресс очков внутри текущего интервала порогов, 0..1.</summary>
    public float PerkProgress(int score)
    {
        if (!PerkProgressAvailable) return 0f;
        return Mathf.Clamp01((score - _lastThresholdValue) / (float)(_nextThresholdValue - _lastThresholdValue));
    }

    /// <summary>
    /// Проверка порога — ТОЛЬКО в состоянии Playing (GameManager.Update). Не в slow-mo
    /// смерти, не во время фриза. Pending удерживает очередь до выбора; GameManager
    /// проверяет накопленные очки снова на следующем кадре после выбора.
    /// </summary>
    public void CheckThreshold(int score)
    {
        if (_offerPending || score < _nextThresholdValue) return;

        int threshold = NextThresholdValue();
        var offers = GenerateOffers();
        if (offers == null || offers.Length == 0)
        {
            // Сборка готова: щит, а если он уже есть — очки. БЕЗ оверлея и БЕЗ фриза (GDD §15.3)
            if (PickupManager.Instance != null && PickupManager.Instance.RestoreShield(config.fullBuildShield))
                AudioManager.Instance?.PlayPickup();
            else if (ScoreManager.Instance != null)
                ScoreManager.Instance.AddStubScore(config.stubScoreBonus > 0 ? config.stubScoreBonus : 500);
            return;
        }
        _offerPending = true;
        TimeFreeze.Freeze();
        Analytics.Log("perk_offer_shown", new Dictionary<string, object>
        {
            { "index", _nextThresholdIndex },
            { "threshold", threshold },
            { "cards", offers.Length },
        });
        OnLevelUpOffer?.Invoke(offers);
    }

    /// <summary>3 карты: без повторов, максимизированные не попадают, доступных < 3 — сколько есть (GDD §15.3).</summary>
    public PerkDefinition[] GenerateOffers()
    {
        if (config == null) return null;
        var pool = new List<PerkDefinition>();
        var perks = config.perks;
        var pilot = PilotProgressManager.Instance;
        bool slotsFull = SlotsFull;
        for (int i = 0; i < perks.Length; i++)
        {
            var p = perks[i];
            // Гейт пилота (§15.4) — общий с пикапами и экраном прокачки
            if (!p.unlockedByDefault && (pilot == null || !pilot.IsUnlocked(p.id.ToString()))) continue;
            _stacks.TryGetValue(p.id, out int st);
            if (p.requires != null && (Stacks(p.requires.id) == 0 || ForkTaken(p.requires))) continue;
            if (slotsFull && !IsUpgrade(p)) continue; // места заняты: только улучшения установленных модулей
            if (st >= p.maxStacks) continue;
            pool.Add(p);
        }

        // Обычных карт не хватает: сборка готова или почти готова, дальше растут сверхуровни.
        OverchargeOffered = slotsFull && pool.Count < config.offerCount && AddOvercharges(pool);

        int offerCount = Mathf.Min(config.offerCount, pool.Count);
        var result = new PerkDefinition[offerCount];
        for (int i = 0; i < offerCount; i++)
        {
            int j = Random.Range(i, pool.Count);
            (pool[i], pool[j]) = (pool[j], pool[i]);
            result[i] = pool[i];
        }
        if (ModulesInstalled == 0) EnsureFeaturedOffer(result, pool);
        if (config.guaranteeUpgradeOffer) EnsureUpgradeOffer(result, pool);
        CompleteFork(result, pool);
        return result;
    }

    /// <summary>Среди последних предложенных карт могли быть сверхуровни (строка в окне выбора).</summary>
    public bool OverchargeOffered { get; private set; }

    /// <summary>Сверхуровни собранных модулей; у модуля с развилкой это её второй вариант.</summary>
    private bool AddOvercharges(List<PerkDefinition> pool)
    {
        int before = pool.Count;
        if (config.overchargeLevels <= 0) return false;
        foreach (var p in config.perks)
        {
            int st = Stacks(p.id);
            bool available = p.requires != null
                ? st == 0 && ForkTaken(p.requires)
                : st >= p.maxStacks && st < p.maxStacks + config.overchargeLevels && !HasFork(p);
            if (available) pool.Add(p);
        }
        return pool.Count > before;
    }

    /// <summary>Описание карты для того уровня, который игрок получит.</summary>
    public UnityEngine.Localization.LocalizedString DescriptionFor(PerkDefinition perk)
    {
        int st = Stacks(perk.id);
        if (st >= perk.maxStacks && perk.descOvercharge != null && !perk.descOvercharge.IsEmpty) return perk.descOvercharge;
        if (st > 0 && perk.descNextLevel != null && !perk.descNextLevel.IsEmpty) return perk.descNextLevel;
        return perk.desc;
    }

    /// <summary>Выбор карты игроком: стак+1, модификаторы пересчитаны, разморозка мгновенная.</summary>
    public void Choose(PerkDefinition perk)
    {
        if (perk == null) return;
        _stacks.TryGetValue(perk.id, out int st);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        string fieldName = FieldName(perk.id);
        string oldVal = FieldValue(perk.id);
#endif
        _stacks[perk.id] = st + 1;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"[Perk] {perk.id} stack {st + 1}: {fieldName} {oldVal} → {FieldValue(perk.id)}");
#endif
        _offerPending = false;
        TimeFreeze.Unfreeze();
        OnPerkChosen?.Invoke(perk);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private static string FieldName(PerkId id) => id switch
    {
        PerkId.BulletSpeed => "bulletSpeed",
        PerkId.FireRate => "fireInterval",
        PerkId.TurnSpeed => "shipAngularSpeed",
        PerkId.BiggerBullets => "bulletRadius",
        PerkId.ComboExtension => "comboWindow",
        PerkId.ScoreMultiplier => "scoreMultiplier",
        PerkId.MissileJammer => "missileTurnMultiplier",
        PerkId.Piercing => "pierceCount",
        _ => "unknown",
    };

    private string FieldValue(PerkId id) => id switch
    {
        PerkId.BulletSpeed => BulletSpeed.ToString("0.00"),
        PerkId.FireRate => FireInterval.ToString("0.00"),
        PerkId.TurnSpeed => ShipAngularSpeed.ToString("0.0"),
        PerkId.BiggerBullets => BulletRadius.ToString("0.000"),
        PerkId.ComboExtension => ComboWindow.ToString("0.0"),
        PerkId.ScoreMultiplier => ScoreMultiplier.ToString("0.00"),
        PerkId.MissileJammer => MissileTurnMultiplier.ToString("0.00"),
        PerkId.Piercing => PierceCount.ToString(),
        _ => "?",
    };
#endif

    /// <summary>Реролл: сначала бесплатный за забег, затем за рекламу. Карты — из ТОГО ЖЕ пула
    /// (пул не расширяется, §15.3). null — рероллов не осталось.</summary>
    public PerkDefinition[] Reroll()
    {
        if (_freeRerollsLeft > 0) _freeRerollsLeft--;
        else if (_rerollsLeft > 0) _rerollsLeft--;
        else return null;
        return GenerateOffers();
    }

    /// <summary>true — следующий реролл бесплатный (реклама не нужна).</summary>
    public bool RerollIsFree => _freeRerollsLeft > 0;

    public bool RerollAvailable => _freeRerollsLeft > 0 || _rerollsLeft > 0;

    // ——— Агрегированные модификаторы (читатели: ShipWeapon/ShipController/ScoreManager/MissileSpawner) ———

    private int Stacks(PerkId id) => _stacks.TryGetValue(id, out int s) ? s : 0;

    /// <summary>Цена сильных модулей: калибратор и боковые пушки замедляют стрельбу.</summary>
    private float ModuleIntervalCost
        => (Stacks(PerkId.BiggerBullets) > 0 ? config.modules.calibratorInterval : 1f)
         * (Stacks(PerkId.SideGuns) > 0 ? config.modules.sideGunsInterval : 1f);

    /// <summary>fireInterval с перком FireRate (−20%/стак) и ценой модулей. Базовое — из GameConfig (не мутируется).</summary>
    public float FireInterval => gameConfig != null
        ? gameConfig.fireInterval * Mathf.Pow(1f + PerkValue(PerkId.FireRate), Stacks(PerkId.FireRate)) * ModuleIntervalCost
        : 0.35f;

    /// <summary>bulletSpeed (+30%/стак).</summary>
    public float BulletSpeed => gameConfig != null
        ? gameConfig.bulletSpeed * Mathf.Pow(1f + PerkValue(PerkId.BulletSpeed), Stacks(PerkId.BulletSpeed))
        : 18f;

    /// <summary>bulletRadius: калибратор вдвое крупнее, вместе с видом пули.</summary>
    public float BulletRadius => gameConfig != null
        ? gameConfig.bulletRadius * Mathf.Pow(1f + PerkValue(PerkId.BiggerBullets), Stacks(PerkId.BiggerBullets))
        : 0.08f;

    /// <summary>shipAngularSpeed (+25%/стак).</summary>
    public float ShipAngularSpeed => gameConfig != null
        ? gameConfig.shipAngularSpeed * Mathf.Pow(1f + PerkValue(PerkId.TurnSpeed), Stacks(PerkId.TurnSpeed))
        : 180f;

    /// <summary>comboWindow (+2 с/стак, аддитивно).</summary>
    public float ComboWindow => gameConfig != null
        ? gameConfig.comboWindow + PerkValue(PerkId.ComboExtension) * Stacks(PerkId.ComboExtension)
        : 3f;

    /// <summary>Множитель очков за убийство (+25%/стак).</summary>
    public float ScoreMultiplier => 1f + PerkValue(PerkId.ScoreMultiplier) * Stacks(PerkId.ScoreMultiplier);

    /// <summary>Множитель угловой скорости наведения ракет (−40%/стак) — MissileSpawner подставляет в Spawn.</summary>
    public float MissileTurnMultiplier => Mathf.Pow(1f + PerkValue(PerkId.MissileJammer), Stacks(PerkId.MissileJammer));

    /// <summary>Сколько врагов пробивает снаряд (+1/стак); «Сквозной калибр» проходит почти всё.</summary>
    public int PierceCount => Stacks(PerkId.Piercing) + (Stacks(PerkId.CalibratorLance) > 0 ? config.modules.lancePierce : 0);

    public int BulletDamage => Stacks(PerkId.BiggerBullets) > 0 ? config.modules.calibratorDamage : 1;

    /// <summary>Радиус взрыва в точке попадания; 0 = снаряд не взрывается.</summary>
    public float ImpactBlastRadius => Stacks(PerkId.CalibratorBlast) > 0 ? config.modules.impactBlastRadius : 0f;

    /// <summary>Боковые пушки: 1 = пара по бортам, 2 = ещё и кормовая, 3 = ещё две вперёд наискось.</summary>
    public int SideGunLevel => Stacks(PerkId.SideGuns);

    /// <summary>Взрывной заряд: 1 = взрыв при уничтожении, 2 = шире и сбивает ракеты, 3 = цепочка длиннее.</summary>
    public int KillBlastLevel => Stacks(PerkId.ExplosionOnKill);

    /// <summary>Рикошет: сколько раз снаряд отскакивает к следующей цели.</summary>
    public int RicochetCount => Stacks(PerkId.Ricochet);

    /// <summary>Реактор: сколько усиленных залпов даёт пролёт впритирку; 0 = модуля нет.</summary>
    public int ReactorSalvos => Stacks(PerkId.NearMissReactor) * config.modules.reactorSalvosPerLevel;

    public int DroneCount => Stacks(PerkId.WingDrone);

    public ModuleTuning Tuning => config.modules;

    private float PerkValue(PerkId id)
    {
        if (config == null) return 0f;
        var perks = config.perks;
        for (int i = 0; i < perks.Length; i++)
            if (perks[i].id == id) return perks[i].valuePerStack;
        return 0f;
    }

    /// <summary>Если среди карт только новые модули, одна случайная меняется на улучшение установленного.
    /// В pool первые offers.Length элементов — это сами карты, дальше невыбранные.</summary>
    private void EnsureUpgradeOffer(PerkDefinition[] offers, List<PerkDefinition> pool)
    {
        if (offers.Length == 0) return;
        for (int i = 0; i < offers.Length; i++)
            if (IsUpgrade(offers[i])) return;

        var upgrades = new List<PerkDefinition>();
        for (int i = offers.Length; i < pool.Count; i++)
            if (IsUpgrade(pool[i])) upgrades.Add(pool[i]);
        if (upgrades.Count > 0)
            offers[Random.Range(0, offers.Length)] = upgrades[Random.Range(0, upgrades.Count)];
    }

    /// <summary>Первый выбор забега сразу меняет стрельбу: среди карт есть модуль с featuredFirst.</summary>
    private static void EnsureFeaturedOffer(PerkDefinition[] offers, List<PerkDefinition> pool)
    {
        if (offers.Length == 0) return;
        for (int i = 0; i < offers.Length; i++)
            if (offers[i].featuredFirst) return;

        var featured = pool.FindAll(p => p.featuredFirst);
        if (featured.Count > 0)
            offers[Random.Range(0, offers.Length)] = featured[Random.Range(0, featured.Count)];
    }

    /// <summary>Развилка показывается целиком: если выпал один вариант, рядом стоит и второй.</summary>
    private static void CompleteFork(PerkDefinition[] offers, List<PerkDefinition> pool)
    {
        int first = System.Array.FindIndex(offers, p => p.requires != null);
        if (first < 0) return;
        var sibling = pool.Find(p => p != offers[first] && p.requires == offers[first].requires);
        if (sibling == null || System.Array.IndexOf(offers, sibling) >= 0) return;
        for (int i = 0; i < offers.Length; i++)
        {
            if (offers[i].requires != null) continue;
            offers[i] = sibling;
            return;
        }
    }

    /// <summary>Перк улучшает уже установленный модуль и нового места не занимает.</summary>
    public bool IsUpgrade(PerkDefinition perk)
        => perk != null && (perk.requires != null ? Stacks(perk.requires.id) > 0 : Stacks(perk.id) > 0);

    private bool HasFork(PerkDefinition module)
        => System.Array.Exists(config.perks, p => p.requires == module);

    private bool ForkTaken(PerkDefinition module)
    {
        var perks = config.perks;
        for (int i = 0; i < perks.Length; i++)
            if (perks[i].requires == module && Stacks(perks[i].id) > 0) return true;
        return false;
    }

    /// <summary>Сколько разных модулей установлено в этом забеге (варианты развилки места не занимают).</summary>
    public int ModulesInstalled
    {
        get
        {
            if (config == null) return _stacks.Count;
            int count = 0;
            var perks = config.perks;
            for (int i = 0; i < perks.Length; i++)
                if (perks[i].requires == null && Stacks(perks[i].id) > 0) count++;
            return count;
        }
    }

    /// <summary>Сборка строкой для аналитики: «SideGuns:2,BiggerBullets:1,CalibratorBlast:1».</summary>
    public string BuildSummary()
    {
        var parts = new List<string>();
        foreach (var pair in _stacks) parts.Add(pair.Key + ":" + pair.Value);
        return string.Join(",", parts);
    }

    /// <summary>Мест для модулей на корабле; 0 = без лимита.</summary>
    public int ModuleSlots => config != null ? Mathf.Max(0, config.maxModulesPerRun) : 0;

    public bool SlotsFull => ModuleSlots > 0 && ModulesInstalled >= ModuleSlots;

    /// <summary>Стаки конкретного перка (UI/дебаг).</summary>
    public int GetStacks(PerkId id) => Stacks(id);
}
