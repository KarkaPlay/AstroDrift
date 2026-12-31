using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Пикапы (GDD §4.6/§6): усиления падают из астероидов по времени (asteroidDropInterval), а не с каждого
/// убийства; щит — роллом из ракет × pickupDropMultiplier фазы. Гейт PilotProgressManager.IsUnlocked (двойной гейт §15.4), максимум 4 на земле,
/// максимум maxActiveEffects уникальных типов временных эффектов; все эффекты стакуются отдельно.
/// </summary>
public class PickupManager : MonoBehaviour
{
    private sealed class TimedEffectStack
    {
        public PickupType type;
        public float timeLeft;
        public long order;
    }

    public static PickupManager Instance { get; private set; }

    [SerializeField] private PickupConfig config;
    [SerializeField] private DifficultyConfig difficulty;

    private ObjectPool _pool;
    private readonly List<Pickup> _onGround = new List<Pickup>();
    private readonly List<TimedEffectStack> _effects = new List<TimedEffectStack>();
    private long _nextEffectOrder;
    private float _dropTimer; // до следующего усиления из астероида

    public int ShieldCharges { get; private set; }
    /// <summary>Сколько секунд форсажа осталось (v1.11): для ауры корабля.</summary>
    public float OverdriveTimeLeft { get; private set; }
    /// <summary>Сколько секунд после форсажа заряд ещё не копится.</summary>
    public float OverdriveCooldownLeft { get; private set; }
    public float OverdriveCooldown01 => _overdriveCooldown > 0f ? Mathf.Clamp01(OverdriveCooldownLeft / _overdriveCooldown) : 0f;
    private float _overdriveCooldown;
    public bool HasShield => ShieldCharges > 0; // механический щит (пикап или rewarded-стартовый, §4.6)

    public void Init(PickupConfig cfg, DifficultyConfig diff, Transform poolParent)
    {
        config = cfg;
        difficulty = diff;
        _pool = new ObjectPool(CreatePickup, poolParent, 6); // лимит 4 на земле + запас
        GameEvents.AsteroidDestroyed += OnAsteroidDestroyed;
        GameEvents.MissileDestroyed += OnMissileDestroyed;
        ResetRun();
    }

    private void Awake() => Instance = this;
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        GameEvents.AsteroidDestroyed -= OnAsteroidDestroyed;
        GameEvents.MissileDestroyed -= OnMissileDestroyed;
    }

    private Poolable CreatePickup()
    {
        var go = new GameObject("Pickup");
        go.transform.SetParent(transform);
        var pickup = go.AddComponent<Pickup>();
        pickup.Init(config);
        return pickup;
    }

    public void ResetRun()
    {
        _pool.ReleaseAll();
        _onGround.Clear();
        // Новый забег гасит временные модификаторы. Очистку делаем первой, чтобы
        // пересчёт оружия увидел ноль оставшихся стаков. Оба вызова безусловны:
        // это также лечит возможный рассинхрон weapon state и списка таймеров.
        _effects.Clear();
        ApplyEffectState(PickupType.RapidFire);
        ApplyEffectState(PickupType.SpreadShot);
        _nextEffectOrder = 0;
        ShieldCharges = 0;
        OverdriveTimeLeft = 0f;
        OverdriveCooldownLeft = 0f;
        _dropTimer = config.asteroidDropInterval * 0.5f;
    }

    /// <summary>Rewarded-стартовый щит (§4.2): тот же механический щит, что пикап Shield.</summary>
    public void GrantStartShield() => AddShieldCharge();

    // ——— Дроп: один ролл на таблицу дропа убитого врага (GDD §4.6) ———

    private void OnAsteroidDestroyed(Vector3 pos, AsteroidSize size, int chain)
    {
        if (size == AsteroidSize.Small) return; // только средний/крупный
        // Частота не зависит от числа убитых: шанс с каждого камня в плотном поле засыпал игрока усилениями.
        // В форсаже не роняем: корабль таранит камни и подобрал бы усиление вслепую.
        if (_dropTimer > 0f || OverdriveTimeLeft > 0f || _onGround.Count >= config.maxPickupsOnGround) return;
        var def = PickAsteroidDrop();
        if (def == null) return;
        TrySpawnPickup(def, pos);
        _dropTimer = config.asteroidDropInterval * Random.Range(0.8f, 1.2f);
    }

    /// <summary>Случайное открытое усиление по весам dropChanceAsteroid.</summary>
    private PickupDef PickAsteroidDrop()
    {
        float total = 0f;
        foreach (var def in config.pickups)
            if (DropsFromAsteroid(def)) total += def.dropChanceAsteroid;
        float roll = Random.value * total;
        PickupDef last = null;
        foreach (var def in config.pickups)
        {
            if (!DropsFromAsteroid(def)) continue;
            last = def;
            roll -= def.dropChanceAsteroid;
            if (roll <= 0f) break;
        }
        return last;
    }

    private static bool DropsFromAsteroid(PickupDef def)
        => def.type != PickupType.Shield && def.dropChanceAsteroid > 0f && IsUnlocked(def);

    /// <summary>Гейт доступности (§15.4.3).</summary>
    private static bool IsUnlocked(PickupDef def)
        => def.unlockedByDefault
           || (PilotProgressManager.Instance != null && PilotProgressManager.Instance.IsUnlocked(def.type.ToString()));

    private void OnMissileDestroyed(Vector3 pos, int chain)
    {
        foreach (var def in config.pickups)
        {
            if (def.type != PickupType.Shield) continue;
            if (TryRoll(def, def.dropChanceMissile * DropMultiplier(), pos)) return;
        }
    }

    /// <summary>Множитель дропа по фазе (DifficultyConfig.pickupDropMultiplier, GDD §6).</summary>
    private float DropMultiplier()
        => difficulty != null && DifficultyManager.Instance != null
            ? difficulty.PickupDropMultiplierAt(DifficultyManager.Instance.Elapsed)
            : 1f;

    private bool TryRoll(PickupDef def, float chance, Vector3 pos)
    {
        bool hit = Random.value < chance;
#if UNITY_EDITOR
        // Инструментация плейтеста Волны 1 (баг 3): шанс vs результат на каждом ролле.
        Debug.Log($"[PickupDebug] roll {def.type}: chance={chance:0.###} → {(hit ? "DROP" : "miss")}");
#endif
        if (!hit) return false;
        bool unlocked = IsUnlocked(def);
#if UNITY_EDITOR
        if (!unlocked)
            Debug.Log($"[PickupDebug] {def.type}: заблокирован гейтом (unlockedByDefault={def.unlockedByDefault})");
#endif
        if (!unlocked) return false;
        // Щит может выпадать, пока не набран настроенный предел зарядов.
        if (def.type == PickupType.Shield && ShieldCharges >= MaxShieldCharges) return false;
        TrySpawnPickup(def, pos);
        return true;
    }

    /// <summary>Лимит 4 на земле: спавнер ждёт деспавна (GDD §6).</summary>
    private void TrySpawnPickup(PickupDef def, Vector3 pos)
    {
        if (_onGround.Count >= config.maxPickupsOnGround)
        {
#if UNITY_EDITOR
            Debug.Log($"[PickupDebug] {def.type}: лимит на земле {_onGround.Count}/{config.maxPickupsOnGround} — спавн пропущен");
#endif
            return;
        }
        var pickup = _pool.Get() as Pickup;
        if (pickup == null) return;
        pickup.SpawnAt(def, pos);
        _onGround.Add(pickup);
#if UNITY_EDITOR
        Debug.Log($"[PickupDebug] spawn {def.type} at {pos} (onGround={_onGround.Count})");
#endif
    }

    private void LateUpdate()
    {
        // Чистим список от вернувшихся в пул (истёкшие/подобранные)
        for (int i = _onGround.Count - 1; i >= 0; i--)
            if (_onGround[i] == null || !_onGround[i].gameObject.activeInHierarchy)
                _onGround.RemoveAt(i);

        // На экране смерти эффекты заморожены; Continue возобновит их с остатка.
        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing) return;

        _dropTimer -= Time.deltaTime;
        if (OverdriveTimeLeft > 0f)
        {
            OverdriveTimeLeft = Mathf.Max(0f, OverdriveTimeLeft - Time.deltaTime);
            if (OverdriveTimeLeft > 0f) return; // стрельба молчит, поэтому и время усилений стоит
            OverdriveCooldownLeft = _overdriveCooldown;
            GameEvents.RaiseOverdriveEnded();
        }
        else if (OverdriveCooldownLeft > 0f) OverdriveCooldownLeft -= Time.deltaTime;

        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            _effects[i].timeLeft -= Time.deltaTime;
            if (_effects[i].timeLeft <= 0f)
            {
                PickupType expiredType = _effects[i].type;
                _effects.RemoveAt(i);
                ApplyEffectState(expiredType);
            }
        }
    }

    // ——— Подбор (§4.6): эффект + juice ———

    public void OnPickedUp(Pickup pickup)
    {
        var def = pickup.Def;
        if (def == null) return;

        // Juice: вспышка цвета пикапа кольцом вокруг корабля + floating text + звук 7
        var ship = ShipController.Instance;
        Vector3 pos = ship != null ? ship.transform.position : pickup.transform.position;
        if (ParticlePool.Instance != null)
            ParticlePool.Instance.Burst(pos, def.color, 8, 1.2f, 2.5f, 0.5f, 0.15f, 0.3f);
        if (FloatingTextPool.Instance != null)
        {
            string name = L10n.GetLocalizedString(def.name); // no sync Addressables load; empty → pickup type fallback
            FloatingTextPool.Instance.Spawn(pos + Vector3.up * 1.6f,
                string.IsNullOrEmpty(name) ? def.type.ToString() : name, def.color, 3.8f, 0.9f,
                ship != null ? ship.transform : null);
        }
        AudioManager.Instance?.PlayPickup();

        if (def.type == PickupType.Shield)
        {
            AddShieldCharge();
            return;
        }

        AddTimedEffect(def.type, def.duration);
    }

    /// <summary>Форсаж: duration секунд корабль неуязвим, быстрее и таранит всё (ShipController.Ramming),
    /// пушки молчат. Конец — GameEvents.OverdriveEnded, после него заряд cooldown секунд не копится.</summary>
    public void StartOverdrive(float duration, float cooldown)
    {
        if (duration <= 0f) return;
        OverdriveTimeLeft = Mathf.Max(OverdriveTimeLeft, duration);
        _overdriveCooldown = Mathf.Max(0f, cooldown);
    }

    private void AddTimedEffect(PickupType type, float duration)
    {
        // Лимит относится к уникальным типам. Повтор эффекта добавляет независимый таймер.
        int activeStacks = CountStacks(type);
        if (activeStacks >= StackCap(type))
        {
            // На cap повтор обновляет стак, который истёк бы первым. Время не складывается:
            // иначе частые форсажи и пикапы копили усиление без конца.
            int nearestExpiry = FindNearestExpiryStack(type);
            if (nearestExpiry >= 0) _effects[nearestExpiry].timeLeft = Mathf.Max(_effects[nearestExpiry].timeLeft, duration);
            ApplyEffectState(type);
            return;
        }

        bool newType = activeStacks == 0;
        int uniqueTypeLimit = config != null ? Mathf.Max(1, config.maxActiveEffects) : 2;
        if (newType && CountActiveTypes() >= uniqueTypeLimit)
        {
            PickupType oldestType = FindOldestType();
            _effects.RemoveAll(e => e.type == oldestType);
            ApplyEffectState(oldestType);
        }

        _effects.Add(new TimedEffectStack
        {
            type = type,
            timeLeft = Mathf.Max(0f, duration),
            order = _nextEffectOrder++
        });
        ApplyEffectState(type);
    }

    public bool CanAddShield => ShieldCharges < MaxShieldCharges;

    /// <summary>Щит за рекламу в передышке: ещё один удар сверх имеющихся.</summary>
    public void AddShieldFromAd() => AddShieldCharge();

    /// <summary>Поглощение удара щитом: true — удар поглощён (корабль не умирает).</summary>
    public bool TryAbsorbHitWithShield()
    {
        if (!HasShield) return false;
        ShieldCharges = Mathf.Max(0, ShieldCharges - 1);
        ShipAura.Instance?.PlayShieldBreak(ShieldCharges); // после списания это номер потерянного слоя
        return true;
    }

    /// <summary>Восстановить щит до charges ударов; имеющийся больший запас не трогает. true — щит добавлен.</summary>
    public bool RestoreShield(int charges)
    {
        int target = Mathf.Min(charges, MaxShieldCharges);
        if (ShieldCharges >= target) return false;
        ShieldCharges = target;
        return true;
    }

    private int MaxShieldCharges => config != null ? Mathf.Max(1, config.maxShieldCharges) : 3;

    private void AddShieldCharge() => ShieldCharges = Mathf.Min(MaxShieldCharges, ShieldCharges + 1);

    private int StackCap(PickupType type)
    {
        if (config == null) return type == PickupType.RapidFire ? 2 : 3;
        return type == PickupType.RapidFire
            ? Mathf.Max(1, config.maxRapidFireStacks)
            : Mathf.Max(1, config.maxSpreadShotStacks);
    }

    private int CountStacks(PickupType type)
    {
        int count = 0;
        for (int i = 0; i < _effects.Count; i++)
            if (_effects[i].type == type) count++;
        return count;
    }

    private int CountActiveTypes()
    {
        bool rapid = false, spread = false;
        for (int i = 0; i < _effects.Count; i++)
        {
            rapid |= _effects[i].type == PickupType.RapidFire;
            spread |= _effects[i].type == PickupType.SpreadShot;
        }
        return (rapid ? 1 : 0) + (spread ? 1 : 0);
    }

    private int FindNearestExpiryStack(PickupType type)
    {
        int nearest = -1;
        for (int i = 0; i < _effects.Count; i++)
            if (_effects[i].type == type && (nearest < 0 || _effects[i].timeLeft < _effects[nearest].timeLeft))
                nearest = i;
        return nearest;
    }

    private PickupType FindOldestType()
    {
        long oldestOrder = long.MaxValue;
        PickupType oldestType = PickupType.RapidFire;
        for (int i = 0; i < _effects.Count; i++)
        {
            if (_effects[i].order >= oldestOrder) continue;
            oldestOrder = _effects[i].order;
            oldestType = _effects[i].type;
        }
        return oldestType;
    }

    private void ApplyEffectState(PickupType type)
    {
        var weapon = ShipController.Instance != null ? ShipController.Instance.GetComponent<ShipWeapon>() : null;
        if (weapon == null) return;
        switch (type)
        {
            case PickupType.RapidFire:
                weapon.SetRapidFireStacks(CountStacks(type),
                    config != null ? config.rapidFireIntervalMultiplier : 0.5f,
                    config != null ? config.minimumFireInterval : 0.08f);
                break;
            case PickupType.SpreadShot:
                weapon.SetSpreadStacks(CountStacks(type),
                    config != null ? config.spreadHalfAnglePerAdditionalStack : 7.5f);
                break;
        }
    }
}
