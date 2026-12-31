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
    public int maxActiveEffects = 2;           // уникальных типов временных эффектов
    [Min(1)] public int maxRapidFireStacks = 1;
    [Min(1)] public int maxSpreadShotStacks = 2;
    [Min(1)] public int maxShieldCharges = 3;
    [Min(0.01f)] public float rapidFireIntervalMultiplier = 0.5f;
    [Min(0.01f)] public float minimumFireInterval = 0.08f;
    [Min(0f)] public float spreadHalfAnglePerAdditionalStack = 7.5f;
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
    public float dropChanceAsteroid = 0f; // из среднего/крупного (0..1)
    public float dropChanceMissile = 0f;  // из ракеты (0..1)
    public Color color = Color.white;     // §9 палитра
    public bool unlockedByDefault;        // контракт §15.4: доступен ли тип ВООБЩЕ
    public int unlockPilotLevel;          // уровень пилота, с которого доступен (§15.4)
}

public enum PickupType { RapidFire, SpreadShot, Shield }
