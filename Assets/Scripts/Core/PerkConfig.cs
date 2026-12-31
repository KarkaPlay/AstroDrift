using System;
using UnityEngine;

/// <summary>
/// Перки и левелап-выбор (GDD §15). Ассет: Assets/Resources/PerkConfig.asset
/// Применение — модификаторы поверх GameConfig в рантайме (PerkManager); ассет GameConfig не мутируется (GDD §12).
/// Сами перки — ассеты PerkDefinition (Assets/Resources/Perks/), добавление перка не требует правки кода.
/// </summary>
[CreateAssetMenu(fileName = "PerkConfig", menuName = "AstroDrift/PerkConfig")]
public class PerkConfig : ScriptableObject
{
    public int offerCount = 3;          // карт в окне выбора
    [Tooltip("Сколько РАЗНЫХ модулей помещается на корабль за забег; дальше предлагаются только улучшения установленных. 0 = без лимита")]
    public int maxModulesPerRun = 5;
    [Tooltip("Среди карт всегда есть улучшение уже установленного модуля, пока его можно улучшать: модуль реально довести до максимума за забег")]
    public bool guaranteeUpgradeOffer = true;
    [Tooltip("Сверхуровни: когда все места заняты и модули собраны, каждый можно усилить ещё на столько уровней. У развилки это второй её вариант. 0 = выключено")]
    public int overchargeLevels = 1;
    public int stubScoreBonus = 5000;   // пустой пул: очки, если щит уже есть (без оверлея, без фриза)
    [Tooltip("Пустой пул (сборка готова): до скольких ударов восстанавливается щит. 0 = всегда очки")]
    public int fullBuildShield = 0;
    public int rerollPerRun = 1;        // rewarded-рероллов за ЗАБЕГ (не за левелап), GDD §10.1/§15.3
    public int freeRerollsPerRun = 1;   // бесплатных рероллов за ЗАБЕГ (первый — без рекламы), GDD §15.3
    public ModuleTuning modules = new ModuleTuning();
    public PerkDefinition[] perks = Array.Empty<PerkDefinition>();
}

/// <summary>Числа модулей, которым мало одного valuePerStack.</summary>
[Serializable]
public class ModuleTuning
{
    [Header("Калибратор ствола")]
    public int calibratorDamage = 2;
    [Tooltip("Цена: во сколько раз реже стрельба")] public float calibratorInterval = 1.3f;
    [Tooltip("Развилка «Разрывной калибр»: радиус взрыва в точке попадания")] public float impactBlastRadius = 1.5f;
    public int impactBlastDamage = 1;
    [Tooltip("Развилка «Сквозной калибр»: сколько целей проходит снаряд")] public int lancePierce = 20;

    [Header("Боковые пушки")]
    [Tooltip("Цена: во сколько раз реже стрельба")] public float sideGunsInterval = 1.25f;

    [Header("Взрывной заряд")]
    public float killBlastRadius = 1.7f;
    [Tooltip("Второй уровень: взрыв шире и сбивает ракеты")] public float killBlastRadiusLevel2 = 2.4f;
    public int killBlastDamage = 1;
    public float killBlastDelay = 0.08f;

    [Tooltip("Сверхуровень: сколько звеньев добавляется к цепочке взрывов")] public int killBlastExtraChain = 1;

    [Header("Рикошет: уровень = число отскоков")]
    [Tooltip("Как далеко снаряд ищет следующую цель")] public float ricochetRange = 6f;
    [Tooltip("Пробивающий снаряд отскакивает не позже чем после стольких целей, иначе «Сквозной калибр» не отскочил бы никогда")]
    public int ricochetAfterPierced = 2;

    [Header("Реактор риска")]
    [Tooltip("Сколько усиленных залпов даёт пролёт за каждый уровень модуля. Запас не копится")] public int reactorSalvosPerLevel = 3;
    [Tooltip("Прибавка к урону усиленного снаряда")] public int reactorBonusDamage = 2;
    public int reactorPierce = 2;
    [Tooltip("Во сколько раз усиленный снаряд крупнее")] public float reactorScale = 1.7f;

    [Header("Дрон-ведомый: уровень = число дронов")]
    [Tooltip("Во сколько раз реже корабля стреляет каждый дрон")] public float droneInterval = 3f;
    public float droneRange = 6.5f;
    public float droneOrbitRadius = 1.05f;
    [Tooltip("Градусов в секунду")] public float droneOrbitSpeed = 110f;

    [Header("Взрывы: общие ограничения")]
    [Tooltip("Сколько звеньев в цепочке взрывов. Взрыв последнего звена новых взрывов не вызывает")] public int maxBlastChain = 2;
    [Tooltip("Камни моложе этого возраста взрыв не задевает (свежие осколки), сек")] public float blastMinTargetAge = 0.25f;
    public int maxQueuedBlasts = 16;
}

public enum PerkId
{
    BulletSpeed, FireRate, TurnSpeed, BiggerBullets,
    ComboExtension, ScoreMultiplier, MissileJammer, Piercing,
    // Новые — только в конец: номера записаны в ассетах. Имена совпадают с id в PilotProgressConfig.
    SideGuns, ExplosionOnKill, CalibratorBlast, CalibratorLance,
    Ricochet, NearMissReactor, WingDrone
}

public enum Rarity { Common, Rare }
