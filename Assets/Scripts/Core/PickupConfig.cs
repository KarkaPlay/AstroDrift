using System;
using UnityEngine;
using UnityEngine.Localization;

/// <summary>
/// Пикапы (GDD §4.6): Rapid Fire, Spread Shot, Shield.
/// Ассет: Assets/Resources/PickupConfig.asset
/// </summary>
[CreateAssetMenu(fileName = "PickupConfig", menuName = "AstroDrift/PickupConfig")]
public class PickupConfig : ScriptableObject
{
    public float pickupLifetime = 8f;          // сек на земле до исчезновения
    public float pickupBlinkLastSeconds = 2f;  // мигать последние N сек
    public float pickupRadius = 0.35f;         // коллайдер
    public int maxActiveEffects = 1;           // уникальных типов временных эффектов: новый заменяет старый
    [Min(1)] public int maxRapidFireStacks = 1;
    [Min(1)] public int maxSpreadShotStacks = 1;
    [Min(1)] public int maxShieldCharges = 3;
    [Min(0.01f)] public float rapidFireIntervalMultiplier = 0.6f;
    [Min(0.01f)] public float minimumFireInterval = 0.08f;
    [Min(0f)] public float spreadHalfAnglePerAdditionalStack = 7.5f;
    [Tooltip("Усиления из астероидов: в среднем раз в столько секунд (±20%), сколько бы камней ни разбил игрок")]
    [Min(1f)] public float asteroidDropInterval = 22f;
    [Tooltip("Лимит пикапов на земле одновременно (GDD §6). Спавнер ждёт деспавна.")]
    public int maxPickupsOnGround = 4;
    public PickupDef[] pickups = Array.Empty<PickupDef>();
}

[Serializable]
public class PickupDef
{
    public PickupType type;               // RapidFire, SpreadShot, Shield (+ будущие)
    public LocalizedString name;          // Table: GameTexts, Entry: pickup_* (§9.3)
    public float duration = 5f;           // для Shield игнорируется (до использования)
    public float dropChanceAsteroid = 0f; // вес при выборе усиления из среднего/крупного; частоту задаёт asteroidDropInterval
    public float dropChanceMissile = 0f;  // из ракеты (0..1)
    public Color color = Color.white;     // §9 палитра
    public bool unlockedByDefault;        // контракт §15.4: доступен ли тип ВООБЩЕ
    public int unlockPilotLevel;          // уровень пилота, с которого доступен (§15.4)
}

public enum PickupType { RapidFire, SpreadShot, Shield }
