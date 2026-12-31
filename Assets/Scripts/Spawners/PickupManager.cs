using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Пикапы (GDD §4.6/§6): дроп из убитых врагов (один ролл на таблицу дропа × pickupDropMultiplier
/// фазы), гейт PilotProgressManager.IsUnlocked (двойной гейт §15.4), максимум 4 на земле,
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

    public int ShieldCharges { get; private set; }
    /// <summary>Сколько секунд форсажа осталось (v1.11): для ауры корабля.</summary>
    public float OverdriveTimeLeft { get; private set; }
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
    }

    /// <summary>Rewarded-стартовый щит (§4.2): тот же механический щит, что пикап Shield.</summary>
    public void GrantStartShield() => AddShieldCharge();

    // ——— Дроп: один ролл на таблицу дропа убитого врага (GDD §4.6) ———

    private void OnAsteroidDestroyed(Vector3 pos, AsteroidSize size, int chain)
    {
        if (size == AsteroidSize.Small) return; // только средний/крупный
        foreach (var def in config.pickups)
        {
            float chance = def.dropChanceAsteroid * DropMultiplier();
            if (def.type == PickupType.Shield) continue; // Shield только из ракет
            if (TryRoll(def, chance, pos)) return;       // один ролл на врага
        }
    }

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
        // Гейт доступности (§15.4.3): PickupManager проверяет через PilotProgressManager
        var pilot = PilotProgressManager.Instance;
        bool unlocked = def.unlockedByDefault || (pilot != null && pilot.IsUnlocked(def.type.ToString()));
#if UNITY_EDITOR
        if (!unlocked)
            Debug.Log($"[PickupDebug] {def.type}: заблокирован гейтом (pilotLevel={pilot?.PilotLevel ?? -1}, unlockedByDefault={def.unlockedByDefault})");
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

        if (OverdriveTimeLeft > 0f) OverdriveTimeLeft = Mathf.Max(0f, OverdriveTimeLeft - Time.deltaTime);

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

    /// <summary>Форсаж (v1.11): ускоренный веерный огонь на duration секунд.
    /// Использует те же стаки и лимиты, что пикапы, поэтому не ломает их потолок.</summary>
    public void StartOverdrive(float duration)
    {
        if (duration <= 0f) return;
        AddTimedEffect(PickupType.RapidFire, duration);
        AddTimedEffect(PickupType.SpreadShot, duration);
        OverdriveTimeLeft = Mathf.Max(OverdriveTimeLeft, duration);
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
