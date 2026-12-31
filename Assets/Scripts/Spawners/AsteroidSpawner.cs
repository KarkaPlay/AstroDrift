using UnityEngine;

/// <summary>
/// Спавнер астероидов (GDD §4.3): таймер спавна, выбор размера (доля крупных),
/// расположение за экраном (конус по курсу из GameConfig), проверка OverlapCircle,
/// общий лимит для родителей и осколков, безопасный первый астероид по курсу.
/// </summary>
public class AsteroidSpawner : MonoBehaviour
{
    [SerializeField] private GameConfig config;
    [SerializeField] private DifficultyConfig difficulty;
    [SerializeField] private Camera cam;
    [SerializeField] private GameObject asteroidPrefab; // Assets/Resources/Prefabs/Asteroid.prefab

    private ObjectPool _largePool;
    private ObjectPool _mediumPool;
    private ObjectPool _smallPool;
    private float _spawnTimer;
    private float _elapsed;
    private bool _firstSpawned;
    private int _activeCount;
    private float _safeZone; // ArtDirection §5/§6: спавн угроз не раньше конца безопасной зоны

    /// <summary>Безопасная зона забега: 1.6 s (первый старт) / 0.6 s (рестарт). ArtDirection §5–§6.</summary>
    public void SetSafeZone(float seconds) => _safeZone = _elapsed + Mathf.Max(0f, seconds); // от текущего момента: после Continue _elapsed не обнуляется

    public bool InSafeZone => _elapsed < _safeZone;

    public void Init(GameConfig cfg, DifficultyConfig diff, Camera camera, Transform poolParent)
    {
        config = cfg;
        difficulty = diff;
        cam = camera;

        if (asteroidPrefab == null)
            asteroidPrefab = Resources.Load<GameObject>("Prefabs/Asteroid");

        _largePool = CreatePool(AsteroidSize.Large, poolParent);
        _mediumPool = CreatePool(AsteroidSize.Medium, poolParent);
        _smallPool = CreatePool(AsteroidSize.Small, poolParent);

        GameEvents.SpawnAsteroid += OnSpawnAsteroid;
    }

    private void OnDestroy()
    {
        GameEvents.SpawnAsteroid -= OnSpawnAsteroid;
    }

    // Дети используют тот же лимит, что обычный спавн. Родитель уже освобождён.
    // При заполненном поле создаём только детей, для которых есть место.
    private void OnSpawnAsteroid(AsteroidSize size, Vector2 pos, Vector2 dir, float speed, float angular)
    {
        if (IsFieldFull) return;
        SpawnAt(size, pos, dir, speed, angular);
    }

    private ObjectPool CreatePool(AsteroidSize size, Transform parent)
    {
        GameConfig.AsteroidSizeDef def = Def(size);
        int prewarm = size == AsteroidSize.Large ? 4 : (size == AsteroidSize.Medium ? 8 : 12);
        return new ObjectPool(() =>
        {
            // Базовый префаб — источник структуры; меш/коллайдер по размеру
            // генерирует Asteroid.Spawn (вариация остаётся код-драйв).
            var go = Instantiate(asteroidPrefab, parent);
            go.name = "Asteroid_" + size;
            var ast = go.GetComponent<Asteroid>();
            ast.Init(config);
            ast.Returned += OnAsteroidReturned;
            return ast;
        }, parent, prewarm);
    }

    private GameConfig.AsteroidSizeDef Def(AsteroidSize s)
    {
        switch (s)
        {
            case AsteroidSize.Large: return config.asteroidSizes[0];
            case AsteroidSize.Medium: return config.asteroidSizes[1];
            default: return config.asteroidSizes[2];
        }
    }

    private void OnAsteroidReturned(Asteroid asteroid) => _activeCount = Mathf.Max(0, _activeCount - 1);

    /// <summary>
    /// Continue-чистка зоны (GDD_DeathScreen_Continue §5.2/§10.5): гасим астероиды
    /// в радиусе radius от center через пул, БЕЗ GameEvents (без очков/juice).
    /// Корректирует _activeCount на фактически погашенные.
    /// </summary>
    public int ClearNear(Vector3 center, float radius)
    {
        float r2 = radius * radius;
        int cleared = _largePool.ReleaseWhere(p => ((Vector2)p.transform.position - (Vector2)center).sqrMagnitude <= r2)
                    + _mediumPool.ReleaseWhere(p => ((Vector2)p.transform.position - (Vector2)center).sqrMagnitude <= r2)
                    + _smallPool.ReleaseWhere(p => ((Vector2)p.transform.position - (Vector2)center).sqrMagnitude <= r2);
        _activeCount = Mathf.Max(0, _activeCount - cleared);
        return cleared;
    }

    /// <summary>Перезапуск забега: гасим все активные астероиды (3 пула), сброс таймеров и счётчика.
    /// ReleaseAll не спамит GameEvents — очки/juice при рестарте не нужны.</summary>
    public void ResetSpawner()
    {
        _largePool.ReleaseAll();
        _mediumPool.ReleaseAll();
        _smallPool.ReleaseAll();
        _activeCount = 0;
        _elapsed = 0f;
        _spawnTimer = 0f;
        _firstSpawned = false;
    }

    private void Update()
    {
        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing) return;
        _elapsed += Time.deltaTime;

        // Безопасная зона (ArtDirection §5/§6): первые 1.6 s старта / 0.6 s рестарта — пустота.
        if (InSafeZone) return;

        // Первый астероид по курсу, после задержки и окончания безопасной зоны.
        if (!_firstSpawned && _elapsed >= config.firstAsteroidDelay)
        {
            _firstSpawned = true;
            SpawnFirstOnCourse();
            return;
        }

        var sector = SectorDirector.Instance;
        float rate = difficulty.AsteroidSpawnRateAt(_elapsed) * (sector != null ? sector.AsteroidRate : 1f);
        _spawnTimer -= Time.deltaTime;
        if (_spawnTimer <= 0f)
        {
            _spawnTimer = 1f / Mathf.Max(rate, 0.01f);
            TrySpawn();
        }
    }

    private bool IsFieldFull => _activeCount >= Mathf.RoundToInt(difficulty.MaxAsteroidsAt(_elapsed)
        * (SectorDirector.Instance != null ? SectorDirector.Instance.AsteroidCap : 1f));

    /// <summary>Стена поперёк курса с одним просветом (событие сектора). Лимит поля не учитывает:
    /// обычный поток сам остановится, пока стена не разойдётся.</summary>
    /// <param name="kindEvery">Особый каждый N-й камень стены, остальные обычные.</param>
    public void SpawnWall(AsteroidSize size, float halfWidth, float spacing, float gap, float speed,
                          AsteroidKind kind = AsteroidKind.Normal, int kindEvery = 1)
    {
        Vector2 forward = ShipController.Instance != null ? (Vector2)ShipController.Instance.transform.up : Vector2.up;
        Vector2 across = new Vector2(-forward.y, forward.x);
        // Опорная прямая кадра: вся стена за рамкой при любом курсе, а не только её середина.
        float edge = ScreenBounds.HalfWidth(cam) * Mathf.Abs(forward.x) + ScreenBounds.HalfHeight(cam) * Mathf.Abs(forward.y);
        Vector2 centre = (Vector2)cam.transform.position + forward * (edge + Def(size).radius * 1.4f);
        float gapAt = Random.Range(-0.5f, 0.5f) * halfWidth;
        int n = 0;
        for (float x = -halfWidth; x <= halfWidth; x += Mathf.Max(0.5f, spacing))
        {
            if (Mathf.Abs(x - gapAt) < gap * 0.5f) continue;
            bool special = n++ % Mathf.Max(1, kindEvery) == 0;
            SpawnAt(size, centre + across * x, -forward, speed, 0f, special ? kind : AsteroidKind.Normal);
        }
    }

    private void SpawnFirstOnCourse()
    {
        if (IsFieldFull) return;
        Vector2 forward = ShipController.Instance != null ? (Vector2)ShipController.Instance.transform.up : Vector2.up;
        // ТЗ v3 (Доработка 1) + адаптив (любой аспект): точка считается от КАМЕРЫ и
        // гарантированно за видимой рамкой — полуширина кадра = ortho·aspect, поэтому
        // фиксированная дистанция ortho + margin на широких экранах попадала В кадр.
        Vector2 camPos = cam.transform.position;
        Vector2 spawnPos = ScreenBounds.PointOutside(cam, camPos, forward, config.asteroidSpawnMargin);
        if (Physics2D.OverlapCircle(spawnPos, config.minSpawnDistance) != null) return;
        float speed = Random.Range(difficulty.AsteroidSpeedMinAt(_elapsed), difficulty.AsteroidSpeedMaxAt(_elapsed));
        SpawnAt(AsteroidSize.Medium, spawnPos, DirectionFrom(spawnPos, shipPos), speed);
    }

    private void TrySpawn()
    {
        if (IsFieldFull) return;

        // Выбор размера: крупный с вероятностью difficulty.bigAsteroidChance, иначе средний/мелкий
        AsteroidSize size;
        var sector = SectorDirector.Instance;
        float bigChance = difficulty.BigAsteroidChanceAt(_elapsed) + (sector != null ? sector.BigChanceBonus : 0f);
        if (Random.value < bigChance) size = AsteroidSize.Large;
        else size = Random.value < 0.6f ? AsteroidSize.Medium : AsteroidSize.Small;

        // Скорость в диапазоне фазы
        float speed = Random.Range(difficulty.AsteroidSpeedMinAt(_elapsed), difficulty.AsteroidSpeedMaxAt(_elapsed));

        if (sector != null && sector.StreamFrom.HasValue)
        {
            SpawnInStream(size, speed, sector);
            return;
        }

        Vector2 spawnPos = PickSpawnPosition();
        if (spawnPos == Vector2.zero) return; // не нашли свободную точку
        Vector2 dir = DirectionFrom(spawnPos, shipPos);

        // Взрывной камень всегда средний: зона взрыва одна, и её проще запомнить.
        AsteroidKind kind = sector != null ? sector.RollKind(size) : AsteroidKind.Normal;
        SpawnAt(kind == AsteroidKind.Explosive ? AsteroidSize.Medium : size, spawnPos, dir.normalized, speed, 0f, kind);
    }

    /// <summary>Поток сбоку: камни летят параллельно, а не в корабль, поэтому сквозь него можно пройти.</summary>
    private void SpawnInStream(AsteroidSize size, float speed, SectorDirector sector)
    {
        Vector2 from = sector.StreamFrom.Value;
        float angle = Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg + Random.Range(-sector.StreamHalfAngle, sector.StreamHalfAngle);
        Vector2 pos = ScreenBounds.PointOutside(cam, cam.transform.position, AngleToVector(angle), Def(size).radius * 1.4f);
        if (Physics2D.OverlapCircle(pos, Def(size).radius) != null) return;
        SpawnAt(size, pos, -from, speed * sector.StreamSpeed);
    }

    private Vector2 shipPos => ShipController.Instance != null ? (Vector2)ShipController.Instance.transform.position : Vector2.zero;

    private Vector2 PickSpawnPosition()
    {
        // ТЗ v3 (Доработка 1): точка отсчёта — КАМЕРА, не корабль.
        // Адаптив (любой аспект): PointOutside гарантирует «за рамкой» и по узкой,
        // и по широкой оси (полуширина = ortho·aspect), включая диагонали.
        Vector2 camPos = cam.transform.position;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            // Концентрация потока перед носом; остальной поток — полный случайный круг.
            bool front = Random.value < config.asteroidFrontBias;
            Vector2 dir;
            if (front)
            {
                Vector2 forward = ShipController.Instance != null
                    ? (Vector2)ShipController.Instance.transform.up : Vector2.up;
                float baseAngle = Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg;
                float spread = config.asteroidFrontHalfAngle;
                dir = AngleToVector(baseAngle + Random.Range(-spread, spread));
            }
            else
            {
                dir = Random.insideUnitCircle.normalized;
            }
            Vector2 candidate = ScreenBounds.PointOutside(cam, camPos, dir, config.asteroidSpawnMargin);
            if (Physics2D.OverlapCircle(candidate, config.minSpawnDistance) == null)
                return candidate;
        }
        return Vector2.zero;
    }

    private Vector2 DirectionFrom(Vector2 from, Vector2 to) => (to - from).normalized;

    private Vector2 AngleToVector(float deg)
    {
        float rad = deg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
    }

    private void SpawnAt(AsteroidSize size, Vector2 pos, Vector2 dir, float speed = 0f, float angular = 0f,
                         AsteroidKind kind = AsteroidKind.Normal)
    {
        if (speed <= 0f) speed = Random.Range(0.5f, 2f);
        if (angular <= 0f) angular = Random.Range(20f, 90f);
        var pool = PoolFor(size);
        var asteroid = pool.Get() as Asteroid;
        asteroid.Spawn(size, pos, dir, speed, angular, difficulty.BonusHpAt(_elapsed), kind);
        _activeCount++;
    }

    private ObjectPool PoolFor(AsteroidSize s)
    {
        switch (s)
        {
            case AsteroidSize.Large: return _largePool;
            case AsteroidSize.Medium: return _mediumPool;
            default: return _smallPool;
        }
    }
}
