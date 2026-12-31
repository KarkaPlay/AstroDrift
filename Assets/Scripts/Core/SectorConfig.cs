using System;
using UnityEngine;

/// <summary>
/// Ритм забега: сектор = полёт → событие → передышка. Ассет: Assets/Resources/SectorConfig.asset
/// Множители сектора накладываются поверх DifficultyConfig, сама сложность растёт там.
/// </summary>
[CreateAssetMenu(fileName = "SectorConfig", menuName = "AstroDrift/SectorConfig")]
public class SectorConfig : ScriptableObject
{
    [Header("Ритм, сек")]
    [Tooltip("Длина сектора целиком. 0 = секторы выключены")]
    public float sectorDuration = 60f;
    [Tooltip("Событие идёт перед передышкой")]
    public float eventDuration = 10f;
    [Tooltip("Передышка в конце сектора: ракет нет, астероидов мало")]
    public float breatherDuration = 10f;
    [Tooltip("Доля обычного потока астероидов в передышке")]
    [Range(0f, 1f)] public float breatherAsteroidFlow = 0.35f;
    [Tooltip("До скольких ударов восстанавливается щит в начале передышки (не копится). 0 = не восстанавливается")]
    public int breatherShield = 1;

    [Header("Секторы")]
    [Tooltip("Сколько первых секторов идут строго по списку; дальше порядок случайный: сначала по разу все остальные, потом все вперемешку")]
    public int fixedOpeningSectors = 2;
    [Tooltip("С какого сектора (счёт с 0) взрывные и бронированные камни попадаются везде. 0 = никогда")]
    public int mixSpecialsFrom = 6;
    [Tooltip("Доля каждого из двух видов в таком секторе")] [Range(0f, 0.5f)] public float mixSpecialsShare = 0.1f;
    [Tooltip("Каждый N-й сектор заканчивается двумя событиями сразу. 0 = никогда")]
    public int doubleEventEvery = 5;
    public SectorDef[] sectors = Array.Empty<SectorDef>();

    [Header("Стена астероидов")]
    public int wallWaves = 2;
    public float wallInterval = 4.5f;
    public float wallHalfWidth = 7.5f;
    public float wallSpacing = 1.7f;
    [Tooltip("Просвет в стене, ю")] public float wallGap = 3.8f;
    public float wallSpeed = 1.6f;

    [Header("Гиганты: редкая стена из крупных астероидов")]
    public int giantWaves = 2;
    public float giantInterval = 4.5f;
    public float giantSpacing = 3.8f;
    public float giantGap = 5.5f;
    public float giantSpeed = 1.2f;

    [Header("Минная стена: каждый N-й камень взрывной")]
    public int mineEvery = 3;

    [Header("Броневая стена")]
    public int armorWaves = 2;
    public float armorInterval = 4.5f;
    public float armorSpacing = 2.1f;
    public float armorGap = 4.6f;
    public float armorSpeed = 1.3f;

    [Header("Залп ракет")]
    public int salvoMissiles = 3;
    [Tooltip("Ещё одна ракета в залпе каждые N секторов")] public int salvoGrowthEvery = 2;
    public int salvoMax = 6;
    public float salvoInterval = 0.8f;
    [Tooltip("Разброс направлений от «за спиной», градусов в каждую сторону")] public float salvoHalfAngle = 110f;

    [Header("Поток сбоку")]
    public float streamFlow = 1.8f;
    public float streamSpeed = 1.5f;
    [Tooltip("Насколько широко рассыпан поток, градусов в каждую сторону")] public float streamHalfAngle = 45f;
}

public enum SectorEvent { Wall, Salvo, SideStream, Giants, Mines, Armor }

[Serializable]
public class SectorDef
{
    public string id;                       // уходит в аналитику
    [Tooltip("Ключ GameTexts: название сектора")] public string nameKey;
    [Tooltip("Белый силуэт на прозрачном: Assets/New UI/SectorIcons")] public Sprite icon;
    public SectorEvent sectorEvent;
    [Tooltip("Множитель потока и лимита астероидов")] public float asteroidFlow = 1f;
    [Tooltip("Прибавка к доле крупных астероидов")] public float bigChanceBonus;
    [Tooltip("Особые камни сектора и их доля среди средних и крупных")] public AsteroidKind specialKind;
    [Range(0f, 1f)] public float specialShare;
    [Tooltip("Множитель паузы между ракетами: меньше 1 = ракеты чаще")] public float missileInterval = 1f;
}
