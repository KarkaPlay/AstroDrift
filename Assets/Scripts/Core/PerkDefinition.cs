using UnityEngine;
using UnityEngine.Localization;

/// <summary>
/// Перк как ассет (GDD §15.2): данные живут в Assets/Resources/Perks/, владелец правит
/// их в инспекторе и добавляет новые перки без правки кода. Ключи локализации —
/// в таблице GameTexts (RU+EN), значения — в PerkConfig.asset (ссылки на эти ассеты).
/// Развилка: перк с requires — это второй уровень другого модуля. Он не занимает места,
/// предлагается только после requires, и из одной развилки берётся один вариант.
/// </summary>
[CreateAssetMenu(fileName = "PerkDefinition", menuName = "AstroDrift/Perk Definition")]
public class PerkDefinition : ScriptableObject
{
    public PerkId id;
    public LocalizedString title;       // Table: GameTexts, Entry: perk_*_title
    public LocalizedString desc;        // Table: GameTexts, Entry: perk_*_desc
    public Sprite icon;                 // иконка карты; пусто → плашка-заглушка
    public Rarity rarity = Rarity.Common;
    public int maxStacks = 3;
    public bool unlockedByDefault;      // Bullet Speed+, Fire Rate+ = true (уровень 0)
    public int unlockPilotLevel;        // контракт §15.4
    [Tooltip("Развилка: модуль, чьим вторым уровнем служит этот перк. Пусто = самостоятельный модуль")]
    public PerkDefinition requires;
    [Tooltip("Первый выбор забега: хотя бы один такой модуль обязательно среди карт")]
    public bool featuredFirst;
    [Tooltip("Описание для второго и следующих уровней. Пусто = то же, что desc")]
    public LocalizedString descNextLevel;
    [Tooltip("Описание сверхуровня. Пусто = то же, что для следующего уровня")]
    public LocalizedString descOvercharge;
    public float valuePerStack;         // +0.20 / −0.15 / +0.25 / +0.50 / +2.0с / +0.25 / −0.40 / +1
}
