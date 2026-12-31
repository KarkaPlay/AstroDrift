using System;
using UnityEngine;

/// <summary>
/// Таблица фаз сложности (GDD §6). Всё интерполируется линейно (Lerp) между
/// контрольными точками по elapsed time. Активный ассет: Assets/Resources/DifficultyConfig.asset
/// </summary>
[CreateAssetMenu(fileName = "DifficultyConfig", menuName = "AstroDrift/DifficultyConfig")]
public class DifficultyConfig : ScriptableObject
{
    [SerializeField] private PhaseParams[] phases = Array.Empty<PhaseParams>();

    [Header("Рост после таблицы фаз (v1.12)")]
    [Tooltip("Прочность: с какой секунды средние и крупные астероиды получают +1 HP. 0 = выключено")]
    [SerializeField] private float toughnessStart = 120f;
    [Tooltip("Прочность: через сколько секунд добавляется ещё +1 HP")]
    [SerializeField] private float toughnessStep = 90f;
    [Tooltip("После последней фазы поток и скорость астероидов растут на эту долю в минуту. 0 = сложность стоит на месте")]
    [SerializeField] private float lateGrowthPerMinute = 0.15f;

    [Header("Темп роста сложности (забег около 5 минут)")]
    [Tooltip("С какой секунды сложность растёт медленнее. 0 = без замедления")]
    [SerializeField] private float slowdownStart = 45f;
    [Tooltip("Скорость, с которой идёт время сложности после slowdownStart: 0.75 = на четверть медленнее. Все времена ниже (фазы, прочность) считаются по этому замедленному времени")]
    [Range(0.1f, 1f)]
    [SerializeField] private float slowdownFactor = 0.75f;

    /// <summary>Время забега → время таблицы сложности.</summary>
    private float Paced(float t)
        => slowdownStart <= 0f || t <= slowdownStart ? t : slowdownStart + (t - slowdownStart) * slowdownFactor;

    public float ShipSpeedAt(float t) => Eval(t, p => p.shipSpeed);
    public float AsteroidSpawnRateAt(float t) => Eval(t, p => p.asteroidSpawnRate) * LateGrowthAt(t);
    public float BigAsteroidChanceAt(float t) => Eval(t, p => p.bigAsteroidChance);
    public float AsteroidSpeedMinAt(float t) => Eval(t, p => p.asteroidSpeedMin) * LateGrowthAt(t);
    public float AsteroidSpeedMaxAt(float t) => Eval(t, p => p.asteroidSpeedMax) * LateGrowthAt(t);
    public int MaxAsteroidsAt(float t) => Mathf.RoundToInt(Eval(t, p => p.maxAsteroids));
    public float MissileSpeedAt(float t) => Eval(t, p => p.missileSpeed);
    public float MissileTurnRateAt(float t) => Eval(t, p => p.missileTurnRate);
    public int MaxMissilesAt(float t) => Mathf.RoundToInt(Eval(t, p => p.maxMissiles));
    public float PickupDropMultiplierAt(float t) => Eval(t, p => p.pickupDropMultiplier);

    /// <summary>Прибавка к HP средних и крупных астероидов: веер форсажа не должен вечно сносить всё с одного попадания.</summary>
    public int BonusHpAt(float t)
    {
        t = Paced(t);
        if (toughnessStart <= 0f || t < toughnessStart) return 0;
        return 1 + Mathf.FloorToInt((t - toughnessStart) / Mathf.Max(1f, toughnessStep));
    }

    private float LateGrowthAt(float t)
    {
        if (phases.Length == 0) return 1f;
        t = Paced(t);
        return 1f + Mathf.Max(0f, lateGrowthPerMinute) * Mathf.Max(0f, t - phases[phases.Length - 1].time) / 60f;
    }

    /// <summary>Максимум maxMissiles по всем фазам (UX5.8: прогрев пула индикаторов).</summary>
    public int MaxMissilesOverall()
    {
        int max = 0;
        for (int i = 0; i < phases.Length; i++)
            max = Mathf.Max(max, Mathf.RoundToInt(phases[i].maxMissiles));
        return max;
    }

    /// <summary>Интервал спавна ракет: фаза 1 — нет, далее Lerp по фазам 2–5.</summary>
    public float MissileIntervalAt(float t)
    {
        t = Paced(t);
        if (phases.Length < 2 || t <= phases[1].time) return -1f; // «нет»
        if (t >= phases[phases.Length - 1].time) return phases[phases.Length - 1].missileInterval;
        for (int i = 1; i < phases.Length - 1; i++)
        {
            float a = phases[i].time, b = phases[i + 1].time;
            if (t >= a && t < b)
            {
                float k = Mathf.InverseLerp(a, b, t);
                return Mathf.Lerp(phases[i].missileInterval, phases[i + 1].missileInterval, k);
            }
        }
        return phases[1].missileInterval;
    }

    private float Eval(float t, Func<PhaseParams, float> select)
    {
        if (phases.Length == 0) return 0f;
        t = Paced(t);
        if (phases.Length == 1 || t <= phases[0].time) return select(phases[0]);
        if (t >= phases[phases.Length - 1].time) return select(phases[phases.Length - 1]);

        for (int i = 0; i < phases.Length - 1; i++)
        {
            float a = phases[i].time, b = phases[i + 1].time;
            if (t >= a && t < b)
            {
                float k = Mathf.InverseLerp(a, b, t);
                return Mathf.Lerp(select(phases[i]), select(phases[i + 1]), k);
            }
        }
        return select(phases[0]);
    }

    [Serializable]
    public struct PhaseParams
    {
        public PhaseParams(float dropMult)
        {
            time = 0f; shipSpeed = 0f; asteroidSpawnRate = 0f; maxAsteroids = 15f; bigAsteroidChance = 0f;
            asteroidSpeedMin = 0f; asteroidSpeedMax = 0f;
            missileInterval = 0f; missileSpeed = 0f; missileTurnRate = 0f; maxMissiles = 0;
            perkThresholdScore = 0; pickupDropMultiplier = dropMult;
            droneWaveInterval = 0f; dronesPerWave = 0; turretCount = 0;
        }
        [Header("Начало фазы (сек)")] public float time;

        [Header("Корабль")] public float shipSpeed;

        [Header("Астероиды")] public float asteroidSpawnRate; // шт/сек
        [Tooltip("Лимит астероидов на поле, вместе с осколками")] public float maxAsteroids;
        [Range(0f, 1f)] public float bigAsteroidChance;
        public float asteroidSpeedMin;
        public float asteroidSpeedMax;

        [Header("Ракеты")] public float missileInterval; // сек; фаза 1 = 0 («нет»)
        public float missileSpeed;
        public float missileTurnRate; // °/с
        public float maxMissiles;

        [Header("Перки и пикапы (v3, GDD §6/§15)")]
        [Tooltip("Порог перк-левелапа — интро-справка; активные пороги в GameConfig.levelUpScoreThresholds")]
        public int perkThresholdScore;
        public float pickupDropMultiplier; // множитель шанса дропа пикапов
        [Tooltip("Будущая волна (§4.7): 0 = нет")] public float droneWaveInterval;
        [Tooltip("Будущая волна (§4.7)")] public int dronesPerWave;
        [Tooltip("Будущая волна (§4.8)")] public int turretCount;
    }

    /// <summary>Фазы по умолчанию — таблица GDD §6 v3 с более мягкой кривой скорости корабля и астероидов.</summary>
    public void ResetToGddDefaults()
    {
        phases = new[]
        {
            new PhaseParams { time = 0f,   shipSpeed = 3.2f, asteroidSpawnRate = 1.28f, maxAsteroids = 15f, bigAsteroidChance = 0f,    asteroidSpeedMin = 0.45f, asteroidSpeedMax = 1.00f, missileInterval = 15f, missileSpeed = 7.5f, missileTurnRate = 35f, maxMissiles = 1f, perkThresholdScore = 1000,  pickupDropMultiplier = 1.0f,  droneWaveInterval = 0f,  dronesPerWave = 0, turretCount = 0 },
            new PhaseParams { time = 30f,  shipSpeed = 3.6f, asteroidSpawnRate = 1.51f, maxAsteroids = 15f, bigAsteroidChance = 0.15f, asteroidSpeedMin = 0.58f, asteroidSpeedMax = 1.30f, missileInterval = 11f, missileSpeed = 7.7f, missileTurnRate = 40f, maxMissiles = 2f, perkThresholdScore = 2500,  pickupDropMultiplier = 1.0f,  droneWaveInterval = 0f,  dronesPerWave = 0, turretCount = 0 },
            new PhaseParams { time = 60f,  shipSpeed = 4.1f, asteroidSpawnRate = 1.74f, maxAsteroids = 15f, bigAsteroidChance = 0.25f, asteroidSpeedMin = 0.75f, asteroidSpeedMax = 1.70f, missileInterval = 9f,  missileSpeed = 7.9f, missileTurnRate = 45f, maxMissiles = 3f, perkThresholdScore = 5000,  pickupDropMultiplier = 1.25f, droneWaveInterval = 25f, dronesPerWave = 3, turretCount = 0 },
            new PhaseParams { time = 120f, shipSpeed = 4.9f, asteroidSpawnRate = 2.42f, maxAsteroids = 17f, bigAsteroidChance = 0.35f, asteroidSpeedMin = 1.05f, asteroidSpeedMax = 2.40f, missileInterval = 7f,  missileSpeed = 8.2f, missileTurnRate = 52f, maxMissiles = 4.5f, perkThresholdScore = 8000,  pickupDropMultiplier = 1.5f,  droneWaveInterval = 20f, dronesPerWave = 4, turretCount = 1 },
            new PhaseParams { time = 180f, shipSpeed = 5.8f, asteroidSpawnRate = 2.88f, maxAsteroids = 18.5f, bigAsteroidChance = 0.40f, asteroidSpeedMin = 1.35f, asteroidSpeedMax = 3.10f, missileInterval = 4.35f,  missileSpeed = 8.5f, missileTurnRate = 60f, maxMissiles = 6f, perkThresholdScore = 12000, pickupDropMultiplier = 1.75f, droneWaveInterval = 15f, dronesPerWave = 5, turretCount = 2 },
            new PhaseParams { time = 300f, shipSpeed = 7.5f, asteroidSpawnRate = 3.36f, maxAsteroids = 22f, bigAsteroidChance = 0.45f, asteroidSpeedMin = 1.8f, asteroidSpeedMax = 4.2f, missileInterval = 3f,  missileSpeed = 8.8f, missileTurnRate = 65f, maxMissiles = 7f, perkThresholdScore = 17000, pickupDropMultiplier = 2.0f,  droneWaveInterval = 12f, dronesPerWave = 5, turretCount = 2 },
        };
    }
}
