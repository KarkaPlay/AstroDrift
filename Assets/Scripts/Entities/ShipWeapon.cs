using UnityEngine;

/// <summary>
/// Автострельба (GDD §4.2): снаряд летит по направлению носа в момент выстрела,
/// траекторию не корректирует. Пул обязателен (макс. 15). Микро-откат корабля.
/// </summary>
public class ShipWeapon : MonoBehaviour
{
    [SerializeField] private GameConfig config;
    [SerializeField] private GameObject bulletPrefab; // Assets/Resources/Prefabs/Bullet.prefab

    private ObjectPool _pool;
    private float _cooldown;
    private ShipController _ship;
    private Transform _poolParent;
    private int _spreadStacks; // число активных стак-таймеров Spread Shot
    private float _spreadHalfAnglePerAdditionalStack = 7.5f;
    private int _rapidFireStacks; // число активных стак-таймеров Rapid Fire
    private float _rapidFireIntervalMultiplier = 0.5f;
    private float _minimumFireInterval = 0.08f;

    private int _chargedSalvos; // «Реактор риска»: сколько залпов ещё усилено

    private void OnEnable() => GameEvents.NearMiss += OnNearMiss;
    private void OnDisable() => GameEvents.NearMiss -= OnNearMiss;

    private void OnNearMiss(Vector3 contact)
    {
        var perks = PerkManager.Instance;
        if (perks != null) _chargedSalvos = Mathf.Max(_chargedSalvos, perks.ReactorSalvos);
    }

    public void Init(GameConfig cfg, ShipController ship, Transform poolParent)
    {
        config = cfg;
        _ship = ship;
        _poolParent = poolParent;

        // Префаб — источник структуры; радиус пули для коллайдера переустанавливаем
        // из конфига (числа — из GameConfig, а не из префаба).
        if (bulletPrefab == null)
            bulletPrefab = Resources.Load<GameObject>("Prefabs/Bullet");

        _pool = new ObjectPool(Create, poolParent, 15);
    }

    private Poolable Create()
    {
        var go = Instantiate(bulletPrefab, _poolParent);
        go.name = "Bullet";
        return go.GetComponent<Bullet>();
    }

    private void Update()
    {
        if (_ship == null || _pool == null || _ship.IsDead) return;
        var gm = GameManager.Instance;
        // WeaponEnabled (старт §5): стрельба — на t = startSystemsTime, когда включаются
        // все системы (спавн угроз, HUD). Управление при этом уже с t = 0.
        if (gm == null || gm.State != GameState.Playing || !gm.WeaponEnabled) return;
        if (ShipController.Ramming) return; // форсаж: таран вместо стрельбы

        _cooldown -= Time.deltaTime;
        if (_cooldown <= 0f)
        {
            Fire();
            var pk = PerkManager.Instance;
            _cooldown = EffectiveFireInterval(pk);
        }
    }

    /// <summary>Снаряд с учётом всех модулей; у корабля и дронов он один.</summary>
    public Bullet.Shot BuildShot()
    {
        var perks = PerkManager.Instance;
        float baseRadius = Mathf.Max(0.01f, config.bulletRadius);
        var shot = new Bullet.Shot
        {
            speed = perks != null ? perks.BulletSpeed : config.bulletSpeed,
            life = config.bulletLife,
            baseRadius = baseRadius,
            scale = perks != null ? perks.BulletRadius / baseRadius : 1f,
            damage = perks != null ? perks.BulletDamage : 1,
            pierce = perks != null ? perks.PierceCount : 0,
            blastRadius = perks != null ? perks.ImpactBlastRadius : 0f,
            bounces = perks != null ? perks.RicochetCount : 0,
            bounceRange = perks != null ? perks.Tuning.ricochetRange : 0f,
            bounceAfterPierced = perks != null ? perks.Tuning.ricochetAfterPierced : 0,
        };
        if (perks != null && _chargedSalvos > 0)
        {
            shot.damage += perks.Tuning.reactorBonusDamage;
            shot.pierce += perks.Tuning.reactorPierce;
            shot.scale *= perks.Tuning.reactorScale;
        }
        return shot;
    }

    private void Fire()
    {
        var perks = PerkManager.Instance;
        var shot = BuildShot();
        if (_chargedSalvos > 0) _chargedSalvos--;

        // Spread Shot (пикап §4.6): 3 снаряда веером ±15°; иначе одиночный
        int bulletCount = _spreadStacks > 0 ? 1 + _spreadStacks * 2 : 1;
        float halfAngle = _spreadStacks > 0
            ? 15f + (_spreadStacks - 1) * _spreadHalfAnglePerAdditionalStack
            : 0f;
        Vector2 baseDir = _ship.transform.up;
        for (int i = 0; i < bulletCount; i++)
        {
            float angle = bulletCount > 1
                ? Mathf.Lerp(-halfAngle, halfAngle, i / (float)(bulletCount - 1))
                : 0f;
            Launch(baseDir, Rotate(baseDir, angle), shot);
        }

        // Боковые пушки стреляют тем же снарядом: калибр, пробивание и взрывы работают и на них.
        int sideGuns = perks != null ? perks.SideGunLevel : 0;
        if (sideGuns > 0)
        {
            Vector2 right = _ship.transform.right;
            Launch(right, right, shot);
            Launch(-right, -right, shot);
            if (sideGuns > 1) Launch(-baseDir, -baseDir, shot);
            if (sideGuns > 2)
            {
                Vector2 left45 = Rotate(baseDir, 45f), right45 = Rotate(baseDir, -45f);
                Launch(left45, left45, shot);
                Launch(right45, right45, shot);
            }
        }
        AudioManager.Instance?.PlayShot();

        // Микро-откат корабля назад (GDD §8)
        _ship.transform.position -= (Vector3)(baseDir * config.bulletKickback);
    }

    private void Launch(Vector2 muzzle, Vector2 dir, in Bullet.Shot shot)
        => LaunchFrom(_ship.transform.position + (Vector3)(muzzle * 0.35f), dir, shot);

    public void LaunchFrom(Vector3 pos, Vector2 dir, in Bullet.Shot shot)
        => (_pool.Get() as Bullet).Spawn(pos, dir, shot);

    /// <summary>Пауза между залпами сейчас, со всеми модулями и усилениями.</summary>
    public float FireInterval => EffectiveFireInterval(PerkManager.Instance);

    private static Vector2 Rotate(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    /// <summary>Обновляет активные стаки веера. 1/2/3 стака = 3/5/7 пуль.</summary>
    public void SetSpreadStacks(int stacks, float halfAnglePerAdditionalStack)
    {
        _spreadStacks = Mathf.Max(0, stacks);
        _spreadHalfAnglePerAdditionalStack = Mathf.Max(0f, halfAnglePerAdditionalStack);
    }

    /// <summary>Пикап Rapid Fire стакуется поверх уже рассчитанного интервала перков.</summary>
    public void SetRapidFireStacks(int stacks, float intervalMultiplier, float minimumInterval)
    {
        _rapidFireStacks = Mathf.Max(0, stacks);
        _rapidFireIntervalMultiplier = Mathf.Clamp(intervalMultiplier, 0.01f, 1f);
        _minimumFireInterval = Mathf.Max(0.01f, minimumInterval);
        if (_cooldown > 0f)
            _cooldown = Mathf.Min(_cooldown, EffectiveFireInterval(PerkManager.Instance));
    }

    private float EffectiveFireInterval(PerkManager perks)
    {
        float interval = perks != null ? perks.FireInterval : config.fireInterval;
        if (_rapidFireStacks > 0)
            interval *= Mathf.Pow(_rapidFireIntervalMultiplier, _rapidFireStacks);
        return Mathf.Max(_minimumFireInterval, interval);
    }

    /// <summary>Перезапуск забега: гасим активные пули (иначе улетают в бесконечность), сброс кулдауна.</summary>
    public void ResetWeapon()
    {
        _pool.ReleaseAll();
        _cooldown = 0f;
        _chargedSalvos = 0;
    }
}
