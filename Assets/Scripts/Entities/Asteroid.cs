using UnityEngine;

/// <summary>Взрывной: попадание поджигает фитиль, взрыв задевает камни, ракеты и корабль.
/// Бронированный: держит намного больше попаданий.</summary>
public enum AsteroidKind { Normal, Explosive, Armored }

/// <summary>
/// Астероид (GDD §4.3): движение, вращение, HP, раскалывание, деспавн.
/// Пул на каждый размер. PolygonCollider2D по сгенерированным вершинам.
/// </summary>
public class Asteroid : Poolable
{
    [SerializeField] private GameConfig config;

    private AsteroidSize _size;
    private AsteroidSize _childSize;
    private int _childCount;
    private int _hp;
    private float _speed;
    private Vector2 _dir;
    private float _angularSpeed;
    private Color _restingColor = new Color(0.5f, 0.5f, 0.5f);
    private PolygonCollider2D _collider;
    private MeshFilter _mf;
    private MeshRenderer _mr;
    private float _flashTimer;
    private float _shakeTimer;
    private bool _active;
    private float _age;        // время с появления (впритирку не засчитывает свежие осколки)
    private bool _shipNear;    // корабль сейчас в зоне «впритирку»
    private bool _nearMissUsed; // один астероид даёт награду один раз
    private AsteroidKind _kind;
    private float _fuse;       // > 0: взрывной камень подожжён и сейчас взорвётся
    private int _fuseChain;
    private MeshRenderer _core; // красное ядро взрывного камня
    private MeshRenderer _zone; // бледная зона, которую накроет взрыв

    public AsteroidSize Size => _size;
    public float Age => _age;
    /// <summary>Радиус взрыва взрывного камня; 0 = камень не взрывается.</summary>
    public float BlastRadius => _kind == AsteroidKind.Explosive ? config.explosiveRadius : 0f;
    public bool Ignited => _fuse > 0f;
    public Vector2 Velocity => _dir * _speed;
    public event System.Action<Asteroid> Returned;

    public override void Release()
    {
        bool wasActive = gameObject.activeSelf;
        _active = false;
        base.Release();
        if (wasActive) Returned?.Invoke(this);
    }

    public override void OnPoolReleaseAll() => _active = false;

    public void Init(GameConfig cfg)
    {
        config = cfg;
        _collider = GetComponent<PolygonCollider2D>();
        _mf = GetComponent<MeshFilter>();
        _mr = GetComponent<MeshRenderer>();
    }

    /// <summary>Запуск астероида в пуле: генерация формы, физика, направление.</summary>
    /// <param name="bonusHp">Прибавка к прочности по времени забега; мелкие её не получают.</param>
    public void Spawn(AsteroidSize size, Vector2 pos, Vector2 dir, float speed, float angularSpeed, int bonusHp = 0,
                      AsteroidKind kind = AsteroidKind.Normal)
    {
        if (size == AsteroidSize.Small) bonusHp = 0;
        _size = size;
        _kind = kind;
        _fuse = 0f;
        _active = true;
        transform.position = pos;
        transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        // Генерация процедурного полигона (VisualStyle §5)
        GameConfig.AsteroidSizeDef def = GetDef(size);
        int verts = Random.Range(def.minVerts, def.maxVerts + 1);
        var data = GeometryFactory.IrregularPolygon(def.radius, verts);
        _mf.sharedMesh = data.Mesh;
        _collider.points = data.Outline;
        _mr.sharedMaterial = MaterialProvider.Shared;
        _restingColor = kind == AsteroidKind.Armored ? Palette.Armor : Palette.AsteroidShade(Random.value, bonusHp);
        MaterialProvider.SetColor(_mr, _restingColor);

        // Контур (LineRenderer) — тёмный #1F1F1F, толщина 0.02 (VisualStyle §5)
        var lr = GetComponent<LineRenderer>();
        if (lr == null) lr = GeometryFactory.CreateOutline(gameObject, data.Outline, Palette.AsteroidOutline, 0.02f);
        else
        {
            lr.positionCount = data.Outline.Length;
            for (int i = 0; i < data.Outline.Length; i++)
                lr.SetPosition(i, new Vector3(data.Outline[i].x, data.Outline[i].y, 0f));
        }

        // Броня видна по светлому толстому контуру, у обычных камней он тонкий и тёмный.
        lr.startColor = lr.endColor = kind == AsteroidKind.Armored ? Palette.ArmorEdge : Palette.AsteroidOutline;
        lr.startWidth = lr.endWidth = kind == AsteroidKind.Armored ? 0.09f : 0.02f;
        ShowExplosiveParts(kind == AsteroidKind.Explosive, def.radius);

        _hp = kind == AsteroidKind.Explosive ? 1 : def.hp + bonusHp + (kind == AsteroidKind.Armored ? config.armorBonusHp : 0);
        _childSize = def.childSize;
        _childCount = def.childCount;
        _dir = dir.normalized;
        _speed = speed;
        _angularSpeed = angularSpeed;
        _flashTimer = 0f;
        _shakeTimer = 0f;
        _age = 0f;
        _shipNear = false;
        _nearMissUsed = false;
    }

    private void ShowExplosiveParts(bool on, float radius)
    {
        if (on && _core == null)
        {
            // Рваные многоугольники, а не кольца (Docs/Art/RunEffects.md)
            _core = CreatePart("Core", 7, 0.2f, 1);
            _zone = CreatePart("BlastZone", 14, 0.06f, -2);
        }
        if (_core == null) return;
        _core.gameObject.SetActive(on);
        _zone.gameObject.SetActive(on);
        if (!on) return;
        _core.transform.localScale = Vector3.one * (radius * 0.5f);
        _zone.transform.localScale = Vector3.one * config.explosiveRadius;
        SetExplosiveColors(1f, ZoneAlpha);
    }

    private const float ZoneAlpha = 0.10f;

    private MeshRenderer CreatePart(string partName, int verts, float irregularity, int order)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = GeometryFactory.IrregularPolygon(1f, verts, irregularity).Mesh;
        var part = go.AddComponent<MeshRenderer>();
        part.sharedMaterial = MaterialProvider.Shared;
        part.sortingOrder = _mr.sortingOrder + order;
        return part;
    }

    private void SetExplosiveColors(float core, float zone)
    {
        Color c = Palette.Missile;
        c.a = zone;
        MaterialProvider.SetColor(_zone, c);
        MaterialProvider.SetColor(_core, Color.Lerp(Color.white, Palette.Missile, core));
    }

    private GameConfig.AsteroidSizeDef GetDef(AsteroidSize size)
    {
        switch (size)
        {
            case AsteroidSize.Large: return config.asteroidSizes[0];
            case AsteroidSize.Medium: return config.asteroidSizes[1];
            default: return config.asteroidSizes[2];
        }
    }

    /// <summary>Попадание снаряда или взрыва. Возвращает true, если астероид уничтожен.</summary>
    /// <param name="chain">Звено цепочки взрывов: 0 = пуля.</param>
    public bool Hit(int damage, Vector3 hitPoint, int chain = 0)
    {
        if (!_active || Ignited) return false;
        _hp -= damage;
        if (_hp <= 0)
        {
            if (_kind == AsteroidKind.Explosive)
            {
                _fuse = Mathf.Max(0.01f, config.explosiveFuse);
                _fuseChain = chain;
                AudioManager.Instance?.PlayHit();
            }
            else Break(chain);
            return true;
        }
        // Вспышка белым на 1 кадр + тряска позиции (GDD §4.3)
        _flashTimer = config.hitFlashTime;
        _shakeTimer = config.hitShakeDuration;
        AudioManager.Instance?.PlayHit();
        GameEvents.RaiseAsteroidHit(hitPoint);
        return false;
    }

    /// <summary>Разнести целиком, без осколков и независимо от прочности: таран и взрыв форсажа.
    /// Осколки рождались бы вплотную к кораблю. Взрывной камень при этом не взрывается.</summary>
    public void Shatter(int chain = 0)
    {
        if (_active) Break(chain, false);
    }

    private void Explode()
    {
        Vector2 center = transform.position;
        Break(_fuseChain, false);
        BlastField.Instance?.ExplodeHazard(center, config.explosiveRadius, config.explosiveDamage);
    }

    private void Break(int chain, bool split = true)
    {
        _active = false;
        Vector2 center = transform.position;
        AsteroidSize size = _size;
        AsteroidSize childSize = _childSize;
        int childCount = _childCount;

        // Освободить родителя и его место в счётчике ДО выдачи дочерних объектов.
        Release();
        GameEvents.RaiseAsteroidDestroyed(center, size, chain);
        if (!split) return;

        // Осколки разлетаются из центра со скоростью 2–3 ю/с в противоположных направлениях (GDD §4.3)
        GameConfig.AsteroidSizeDef childDef = GetDef(childSize);
        Vector2 splitDir = Random.insideUnitCircle.normalized;
        float splitSpeed = Random.Range(2f, 3f);
        for (int i = 0; i < childCount; i++)
        {
            Vector2 d = Quaternion.Euler(0f, 0f, i * 180f + Random.Range(-25f, 25f)) * splitDir;
            Vector3 childPos = new Vector3(center.x, center.y, 0f) + (Vector3)(d * (childDef.radius + 0.25f));
            GameEvents.RaiseSpawnAsteroid(childSize, childPos, d, splitSpeed, Random.Range(20f, 90f));
        }
    }

    /// <summary>Астероид ударил корабль (щит поглотил): уход от него — уже не риск, награды нет.</summary>
    public void ForfeitNearMiss() => _nearMissUsed = true;

    /// <summary>
    /// «Впритирку» (v1.11): корабль вошёл в зазор nearMissDistance и вышел из него живым.
    /// Награда — на выходе, поэтому столкновение и поглощённый щитом удар её не дают.
    /// </summary>
    private void TrackNearMiss()
    {
        if (_nearMissUsed || config.nearMissDistance <= 0f || _collider == null) return;
        var ship = ShipController.Instance;
        if (ship == null || ship.IsDead || ship.IsInvulnerable
            || GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
        {
            _shipNear = false;
            return;
        }

        Vector2 shipPos = ship.transform.position;
        float reach = config.shipRadius + config.nearMissDistance;
        // Дешёвый отсев по центрам: точный край считаем только у ближайших астероидов.
        float coarse = GetDef(_size).radius + reach + 0.5f;
        bool near = false;
        if (((Vector2)transform.position - shipPos).sqrMagnitude <= coarse * coarse)
            near = (_collider.ClosestPoint(shipPos) - shipPos).sqrMagnitude <= reach * reach;

        if (near)
        {
            if (_age >= config.nearMissMinAge) _shipNear = true;
            return;
        }
        if (!_shipNear) return;
        _shipNear = false;
        _nearMissUsed = true;
        GameEvents.RaiseNearMiss(_collider.ClosestPoint(shipPos));
    }

    private void Update()
    {
        if (!_active) return;

        // Деспавн (GDD §4.3, адаптив на любой аспект): астероид ушел за видимой
        // рамкой с запасом margin (по любой из осей), а не дальше радиуса ortho + 8:
        // круговой деспавн по радиусу на широких экранах откладывал исчезновение
        // «летящих мимо» астероидов, пока они не улетят на 20+ юнитов вбок.
        var cam = CameraFollow.Instance;
        if (cam != null && ScreenBounds.IsOutsideFrame(
                cam.GetComponent<Camera>(), transform.position, config.asteroidDespawnMargin))
        {
            GameEvents.RaiseAsteroidDespawned(transform.position);
            Release();
            return;
        }

        // Движение + вращение
        transform.position += (Vector3)(_dir * _speed * Time.deltaTime);
        transform.Rotate(0f, 0f, _angularSpeed * Time.deltaTime);
        _age += Time.deltaTime;
        TrackNearMiss();

        if (Ignited)
        {
            _fuse -= Time.deltaTime;
            if (_fuse <= 0f) { Explode(); return; }
            float blink = Mathf.Repeat(_fuse * 12f, 1f) < 0.5f ? 0f : 1f;
            SetExplosiveColors(blink, ZoneAlpha * 3f);
        }

        // Вспышка белым (1 кадр) и тряска позиции (±0.05 на ~2 кадра)
        if (_flashTimer > 0f)
        {
            _flashTimer -= Time.deltaTime;
            MaterialProvider.SetColor(_mr, Color.white);
        }
        else if (_shakeTimer > 0f)
        {
            _shakeTimer -= Time.deltaTime;
            Vector2 jitter = Random.insideUnitCircle * config.hitShakeAmplitude;
            transform.position += new Vector3(jitter.x, jitter.y, 0f);
            MaterialProvider.SetColor(_mr, Color.white);
        }
        else
        {
            MaterialProvider.SetColor(_mr, _restingColor);
        }
    }
}
