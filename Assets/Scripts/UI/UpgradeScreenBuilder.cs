using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Строит содержимое экрана «ПРОКАЧКА» из данных: PilotProgressConfig.unlocks + текущий
/// прогресс PilotProgressManager. Ничего не захардкожено — количество уровней, узлов
/// и карт выводится из конфига (23 записи / уровни 0–20 сегодня, но это данные, не код).
///
/// Раскладка — на layout-группах, а не на пиксельных суммах:
///   Content (VerticalLayoutGroup + ContentSizeFitter)
///     → Row_L{N} (HorizontalLayoutGroup: ровно 2 ребёнка)
///         → ScaleCell  (узел уровня + подписи текущего уровня + коннектор)
///         → CardsContainer (VerticalLayoutGroup: 1..N карт уровня)
/// Карты стоят ДРУГ ПОД ДРУГОМ в правой колонке, шкала — слева.
/// Высота строки = максимум из предпочтённых высот детей, поэтому строка сама растёт
/// под стопку карт, а сегмент-коннектор растягивается на всю высоту строки
/// (flexibleHeight у ScaleCell и у коннектора).
///
/// Показывается КАЖДАЯ запись уровня: ни правила «1–2 карты», ни чипа «+N» нет.
/// Уровень 0 в реальных данных содержит три записи (BulletSpeed, FireRate, RapidFire) —
/// все три рисуются картами, строка просто становится выше.
///
/// Данные карт резолвятся по id ОДИН раз на билд (словари), не на карту:
///   Perk   → PerkConfig.perks по def.id.ToString(): title/desc (LocalizedString) + icon;
///   Pickup → PickupConfig.pickups по def.type.ToString(): name + color (плашка иконки);
///   прочее → L10n.Get("unlock_"<id>"), без описания и иконки.
/// </summary>
public class UpgradeScreenBuilder : MonoBehaviour
{
    [Header("Ссылки (в префабе UpgradePanel)")]
    [Tooltip("Content внутри ScrollView: сюда строится вся шкала и карты")]
    [SerializeField] private RectTransform content;
    [SerializeField] private GameObject cardPrefab;
    [SerializeField] private ScrollRect scrollRect;
    [Header("Закреплённый прогресс")]
    [SerializeField] private TextMeshProUGUI summaryLevel;
    [SerializeField] private TextMeshProUGUI summaryXp;
    [SerializeField] private TextMeshProUGUI summaryRemaining;
    [SerializeField] private TextMeshProUGUI summaryNext;
    [SerializeField] private TextMeshProUGUI summaryHint;
    [SerializeField] private TextMeshProUGUI rewardsLabel;
    [SerializeField] private RectTransform summaryFill;
    [SerializeField] private Sprite pickupIcon;
    [SerializeField] private Sprite rapidFireIcon;
    [SerializeField] private Sprite spreadShotIcon;
    [SerializeField] private Sprite shieldIcon;
    [SerializeField] private Sprite cosmeticIcon;
    [SerializeField] private Sprite otherIcon;

    [Header("Спрайты (ставит AstroDrift → Build Upgrade Prefabs)")]
    [Tooltip("Фон узла уровня (RoundedBar из контейнера спрайтов)")]
    [SerializeField] private Sprite nodeSprite;
    [Tooltip("Фон и заливка сегмента-коннектора")]
    [SerializeField] private Sprite connectorSprite;
    [Tooltip("Значок пройденного узла (✓). Спрайт, не глиф: U+2713 нет ни в одном шрифте проекта")]
    [SerializeField] private Sprite passedSprite;

    [Header("Данные (пусто — берётся из Resources)")]
    [SerializeField] private PilotProgressConfig config;
    [SerializeField] private PilotProgressManager progress;

    [Header("Геометрия (@1080×1920; высоты строк — из префаба карты)")]
    [Tooltip("Ширина левой колонки: номер узла, «ТЕКУЩИЙ» и «X / Y XP» должны уместиться")]
    [SerializeField] private float scaleWidth = 170f;
    [SerializeField] private float nodeSize = 88f;
    [SerializeField] private float lineWidth = 8f;
    [SerializeField] private float rowGap = 24f;
    [SerializeField] private float cardGap = 20f;

    private readonly Dictionary<string, PerkDefinition> _perkById = new Dictionary<string, PerkDefinition>();
    private readonly Dictionary<string, PickupDef> _pickupByType = new Dictionary<string, PickupDef>();
    private bool _lookupsBuilt;

    public int LastBuiltRowCount { get; private set; }
    public int LastBuiltCardCount { get; private set; }

    /// <summary>Заполнить ссылки из кода (редакторный билдер префаба, заглушки).</summary>
    public void Configure(RectTransform contentRoot, GameObject card, ScrollRect scroll,
                          Sprite node, Sprite connector)
    {
        content = contentRoot;
        cardPrefab = card;
        scrollRect = scroll;
        nodeSprite = node;
        connectorSprite = connector;
    }

    /// <summary>
    /// Перестроить шкалу с нуля (зовётся на каждый Show() — прогресс мог измениться).
    /// Порядок: данные → очистка → узлы/сегменты → карты → состояние → раскладка → refresh.
    /// </summary>
    public void Rebuild()
    {
        if (content == null)
        {
            Debug.LogError("UpgradeScreenBuilder: content не назначен — экран «ПРОКАЧКА» не построен.", this);
            return;
        }
        if (cardPrefab == null)
        {
            Debug.LogError("UpgradeScreenBuilder: cardPrefab не назначен — экран «ПРОКАЧКА» не построен (AstroDrift → Build Upgrade Prefabs).", this);
            return;
        }

        if (config == null) config = Resources.Load<PilotProgressConfig>("PilotProgressConfig");
        if (config == null)
        {
            Debug.LogError("UpgradeScreenBuilder: нет Assets/Resources/PilotProgressConfig.asset — шкала пуста.", this);
            return;
        }
        if (progress == null) progress = PilotProgressManager.Instance;
        BuildLookups();

        ClearContent();

        var entries = config.unlocks ?? System.Array.Empty<UnlockEntry>();
        int maxLevel = 0;
        for (int i = 0; i < entries.Length; i++)
            if (entries[i] != null && entries[i].pilotLevel > maxLevel) maxLevel = entries[i].pilotLevel;

        int pilotLevel = progress != null ? progress.PilotLevel : 0;
        float currentProgress = progress != null ? progress.ProgressToNextLevel() : 0f;

        var byLevel = new Dictionary<int, List<UnlockEntry>>();
        for (int i = 0; i < entries.Length; i++)
        {
            var e = entries[i];
            if (e == null) continue;
            if (!byLevel.TryGetValue(e.pilotLevel, out var list))
                byLevel[e.pilotLevel] = list = new List<UnlockEntry>();
            list.Add(e);
        }

        LastBuiltRowCount = 0;
        LastBuiltCardCount = 0;
        RectTransform currentRow = null;
        RefreshSummary(pilotLevel, currentProgress, maxLevel, entries);
        GetComponent<UpgradeResponsiveLayout>()?.ApplyLayout();
        for (int level = 0; level <= maxLevel; level++)
        {
            byLevel.TryGetValue(level, out var list);
            bool isLast = level == maxLevel;
            var row = BuildRow(level, list, pilotLevel, currentProgress, isLast);
            if (level == Mathf.Min(pilotLevel, maxLevel)) currentRow = row;
            LastBuiltRowCount++;
        }

        RefreshLayout(currentRow);
    }

    private void RefreshSummary(int level, float progress01, int maxLevel, UnlockEntry[] entries)
    {
        bool complete = level >= maxLevel;
        if (summaryLevel != null) summaryLevel.text = L10n.GetFormatted("upgrade_pilot_level", level);
        if (summaryXp != null) summaryXp.text = complete ? L10n.Get("upgrade_max")
            : (progress != null ? progress.XpIntoCurrentLevel() : 0) + " / "
            + (progress != null ? progress.XpForNextLevelStep() : 500) + " XP";
        if (summaryRemaining != null) summaryRemaining.text = complete ? L10n.Get("upgrade_more_soon")
            : L10n.GetFormatted("upgrade_remaining", level + 1,
                progress != null ? progress.XpToNextLevel() : 500);
        if (summaryHint != null) summaryHint.text = L10n.Get("upgrade_auto_hint");
        if (rewardsLabel != null) rewardsLabel.text = L10n.Get("upgrade_rewards");
        if (summaryFill != null) UiProgressBar.Set(summaryFill, complete ? 1f : progress01);
        // Готовые награды стоят не на каждом уровне: показываем ближайшую, а не пустой следующий уровень.
        int nextLevel = NextRewardLevel(level, entries);
        var titles = new List<string>();
        foreach (var entry in entries)
        {
            if (entry == null || entry.pilotLevel != nextLevel) continue;
            if (!entry.implementedInWave1 && HasReadyReward(nextLevel, entries)) continue;
            ResolveDisplay(entry, out var title, out var desc, out var icon, out var tint);
            titles.Add(title + (entry.implementedInWave1 ? "" : " · " + L10n.Get("upgrade_soon")));
        }
        if (summaryNext != null) summaryNext.text = complete ? L10n.Get("upgrade_tree_complete")
            : L10n.Get("upgrade_next_reward") + "\n" + string.Join(" · ", titles)
              + (nextLevel > level + 1 ? " · " + L10n.GetFormatted("upgrade_pilot_level", nextLevel) : "");
    }

    /// <summary>Ближайший уровень с готовой и ещё закрытой наградой; готовых нет — ближайший с любой записью.</summary>
    private int NextRewardLevel(int level, UnlockEntry[] entries)
    {
        int ready = int.MaxValue, any = int.MaxValue;
        foreach (var e in entries)
        {
            if (e == null || e.pilotLevel <= level) continue;
            any = Mathf.Min(any, e.pilotLevel);
            if (e.implementedInWave1 && !IsOpen(e, level)) ready = Mathf.Min(ready, e.pilotLevel);
        }
        return ready != int.MaxValue ? ready : any;
    }

    private bool HasReadyReward(int level, UnlockEntry[] entries)
    {
        foreach (var e in entries)
            if (e != null && e.pilotLevel == level && e.implementedInWave1) return true;
        return false;
    }

    /// <summary>Награда открыта уровнем или сохранена за игроком с версии до 1.12.</summary>
    private bool IsOpen(UnlockEntry entry, int pilotLevel)
        => entry.pilotLevel <= pilotLevel || (progress != null && progress.IsUnlocked(entry.id));

    // ————————————— строки и узлы —————————————

    private RectTransform BuildRow(int level, List<UnlockEntry> list, int pilotLevel, float currentProgress, bool isLast)
    {
        bool current = level == pilotLevel;
        bool hasExtras = false; // XP belongs to the fixed summary, not the narrow timeline.


        var rowRt = NewRow("Row_L" + level);
        // «ТЕКУЩИЙ» и «X / Y XP» — только у текущего уровня; у остальных подписей нет.
        BuildScaleCell(rowRt, level, level < pilotLevel, current, isLast, hasExtras,
                       hasExtras ? progress.XpIntoCurrentLevel() + " / " + progress.XpForNextLevelStep() + " XP" : null,
                       null, current ? currentProgress : 0f);

        var cardsRt = NewCardsColumn(rowRt);

        // Показываем ВСЕ записи уровня (1..N карт). Никакого отбора «первые две» и
        // никакого чипа-остатка: пропущенная награда = игрок не видит, что ему дают.
        int cards = 0;
        if (list != null)
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                BuildCard(cardsRt, list[i], IsOpen(list[i], pilotLevel));
                cards++;
            }

        LastBuiltCardCount += cards;
        return rowRt;
    }

    /// <summary>Row_L{N}: ровно ДВА ребёнка — шкала и колонка карт. Высота строки = максимум
    /// из предпочтённых высот детей, поэтому строка сама растёт под все карты.
    /// Отдельный хелпер (а не код внутри BuildRow) нужен превью в префабе: Prefab Mode
    /// обязан видеть те же строки, что строит рантайм.</summary>
    private RectTransform NewRow(string name)
    {
        var rowGo = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
        var rowRt = (RectTransform)rowGo.transform;
        rowRt.SetParent(content, false);
        var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.UpperLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false; // высота строки = максимум из детей (колонка карт её задаёт)
        hlg.spacing = cardGap;
        return rowRt;
    }

    /// <summary>CardsContainer: вертикальная колонка из 1..N карт.
    /// ContentSizeFitter на CardsContainer НЕ вешаем: это layout-групповый ребёнок Content,
    /// и фиттер на групповом ребёнке даёт предупреждение Unity LayoutSystem.
    /// Высоту колонки и так задаёт вертикальная группа по предпочтённым высотам карт.</summary>
    private RectTransform NewCardsColumn(RectTransform row)
    {
        var cardsGo = new GameObject("CardsContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
        var cardsRt = (RectTransform)cardsGo.transform;
        cardsRt.SetParent(row, false);
        var vlg = cardsGo.GetComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;
        vlg.spacing = cardGap;
        return cardsRt;
    }

    /// <summary>
    /// Левая колонка уровня:
    ///   ScaleCell → [Node → Number] + [CurrentLabel/ProgressText/ProgressBar — только текущий] + Connector
    /// Узлы текущего уровня СОЗДАЮТСЯ только для него (не «создать и спрятать»).
    /// Состояние приходит аргументами (passed/current/isLast/подписи/прогресс): тем же кодом
    /// строится и превью в префабе для Prefab Mode, иначе вид в инспекторе разошёлся бы с игрой.
    /// </summary>
    private void BuildScaleCell(RectTransform row, int level, bool passed, bool current, bool isLast,
                                bool hasExtras, string xpLine, string currentLabel, float progress01)
    {
        var cellGo = new GameObject("ScaleCell", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        var cellRt = (RectTransform)cellGo.transform;
        cellRt.SetParent(row, false);
        var vlg = cellGo.GetComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.UpperCenter;
        // childControl* ВКЛЮЧЕНЫ: иначе группа не трогает размеры детей, LayoutElement
        // игнорируется и flexibleHeight коннектора не работает (сегмент не дотягивался
        // до конца строки, оставляя разрыв под узлом и хвост снизу).
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false; // высоту раздаёт flexibleHeight: коннектор забирает остаток
        vlg.spacing = 0f;
        var le = cellGo.GetComponent<LayoutElement>();
        le.preferredWidth = scaleWidth;
        le.minWidth = scaleWidth;
        le.flexibleWidth = 0f;
        // Высоту НЕ фиксируем: у текущего уровня подписей больше (узел + 2 строки + бар),
        // и строка обязана вырасти, иначе коннектор сжимается в ноль и линия рвётся.

        var nodeGo = new GameObject("Node", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var nodeRt = (RectTransform)nodeGo.transform;
        nodeRt.SetParent(cellRt, false);
        var nodeImg = nodeGo.GetComponent<Image>();
        nodeGo.AddComponent<SlantShape>().Set(18f, 18f);
        nodeImg.raycastTarget = false;
        var nodeLe = nodeGo.GetComponent<LayoutElement>();
        nodeLe.preferredWidth = nodeSize;
        nodeLe.preferredHeight = nodeSize;
        nodeLe.minHeight = nodeSize;

        // passed — залитый узел + значок «✓» (картинка, НЕ глиф: U+2713 нет ни в одном шрифте,
        // TMP заменил бы его на «□» и написал предупреждение). current — рамка + зелёное число,
        // future — приглушённый (пустой узел). Цвета только из Palette (§3.1).
        var numGo = new GameObject("Number", typeof(RectTransform), typeof(TextMeshProUGUI));
        var numRt = (RectTransform)numGo.transform;
        numRt.SetParent(nodeRt, false);
        Stretch(numRt);
        var num = numGo.GetComponent<TextMeshProUGUI>();
        num.font = StyleFont(TypographyStyles.Title);
        num.text = level.ToString();
        num.alignment = TextAlignmentOptions.Center;
        num.fontSize = 44f;
        num.raycastTarget = false;
        nodeImg.color = current ? Palette.XpBar : Palette.Track;
        num.color = current ? Palette.Ink : passed ? Palette.XpBar : Palette.SecondaryText;

        // ——— подписи текущего уровня: создаются только здесь и только для него ———
        if (hasExtras)
        {
            var labelGo = new GameObject("CurrentLabel", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            var labelRt = (RectTransform)labelGo.transform;
            labelRt.SetParent(cellRt, false);
            var labelLe = labelGo.GetComponent<LayoutElement>();
            labelLe.preferredHeight = 26f;
            labelLe.minHeight = 26f;
            labelLe.preferredWidth = scaleWidth;
            labelLe.minWidth = scaleWidth;
            var label = labelGo.GetComponent<TextMeshProUGUI>();
            // Шрифт ставим явно: OnEnable тега в редакторе не вызывается, и превью в Prefab Mode
            // взяло бы LiberationSans — в нём нет кириллицы («квадраты» + предупреждения TMP).
            label.font = StyleFont(TypographyStyles.Secondary);
            label.text = string.IsNullOrEmpty(currentLabel) ? L10n.Get("current_label") : currentLabel;
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 20f;
            label.color = Palette.XpBar;
            label.raycastTarget = false;
            label.gameObject.AddComponent<TypeRoleTag>().styleId = TypographyStyles.Secondary;

            var xpGo = new GameObject("ProgressText", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            var xpRt = (RectTransform)xpGo.transform;
            xpRt.SetParent(cellRt, false);
            var xpLe = xpGo.GetComponent<LayoutElement>();
            xpLe.preferredHeight = 26f;
            xpLe.minHeight = 26f;
            xpLe.preferredWidth = scaleWidth;
            xpLe.minWidth = scaleWidth;
            var xpText = xpGo.GetComponent<TextMeshProUGUI>();
            xpText.font = StyleFont(TypographyStyles.Secondary);
            // Значения — из PilotProgressManager, без собственной арифметики по XP.
            xpText.text = xpLine ?? string.Empty;
            xpText.alignment = TextAlignmentOptions.Center;
            xpText.fontSize = 20f;
            xpText.color = Palette.SecondaryText;
            xpText.raycastTarget = false;
            xpText.gameObject.AddComponent<TypeRoleTag>().styleId = TypographyStyles.Secondary;

            var barGo = new GameObject("ProgressBar", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            var barRt = (RectTransform)barGo.transform;
            barRt.SetParent(cellRt, false);
            var barLe = barGo.GetComponent<LayoutElement>();
            barLe.preferredWidth = nodeSize;
            barLe.minWidth = nodeSize;
            barLe.preferredHeight = 14f;
            barLe.minHeight = 14f;
            var barBg = barGo.GetComponent<Image>();
            barBg.sprite = connectorSprite;
            barBg.type = Image.Type.Sliced;
            barBg.color = Palette.UiPanelFrame;
            barBg.raycastTarget = false;

            var barFillRt = NewRect(barRt, "Fill");
            Stretch(barFillRt);
            barFillRt.offsetMin = new Vector2(2f, 2f);
            barFillRt.offsetMax = new Vector2(-2f, -2f);
            var barFill = barFillRt.gameObject.AddComponent<Image>();
            barFill.sprite = connectorSprite;
            barFill.color = Palette.XpBar;
            barFill.raycastTarget = false;
            UiProgressBar.Set(barFillRt, progress01); // сам приводит анкоры/тип и раундит значение
        }

        if (isLast) return; // дальше узлов нет — сегменту некуда тянуться

        var lineGo = new GameObject("Connector", typeof(RectTransform), typeof(LayoutElement));
        var lineRt = (RectTransform)lineGo.transform;
        lineRt.SetParent(cellRt, false);
        var lineLe = lineGo.GetComponent<LayoutElement>();
        lineLe.preferredWidth = lineWidth;
        lineLe.minWidth = lineWidth;
        lineLe.preferredHeight = 0f;
        lineLe.minHeight = lineWidth; // минимум — толщина линии: даже на самой «нагруженной» строке сегмент виден
        lineLe.flexibleHeight = 1f; // сегмент забирает всю высоту строки, оставшуюся от узла и подписей

        var lineBgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
        var lineBgRt = (RectTransform)lineBgGo.transform;
        lineBgRt.SetParent(lineRt, false);
        Stretch(lineBgRt);
        var lineBg = lineBgGo.GetComponent<Image>();
        lineBg.raycastTarget = false;

        // The fixed header is the single XP indicator; timeline segments only show completed levels.
        lineBg.color = passed ? Palette.XpBar : Palette.Track;
    }

    private void BuildCard(RectTransform column, UnlockEntry entry, bool unlocked)
    {
        ResolveDisplay(entry, out string title, out string desc, out Sprite iconSprite, out Color iconTint);
        var card = BuildCardFrom(column, "Card_" + entry.id, unlocked, title, desc, iconSprite, iconTint);
        if (card != null) card.SetData(unlocked, title, desc, iconSprite, iconTint,
                                       entry.implementedInWave1, entry.pilotLevel);
    }

    /// <summary>ЕДИНСТВЕННОЕ место создания карты (инстанс префаба + SetData): и рантайм,
    /// и авторское превью в префабе ходят сюда — вид карты в Prefab Mode = вид в игре.
    /// Вне Play карта ставится как ВЛОЖЕННЫЙ инстанс префаба: правки UpgradeCard.prefab
    /// доезжают до панели без пересборки, в рантайме — обычный Instantiate.</summary>
    private UpgradeCardUI BuildCardFrom(RectTransform column, string nodeName, bool unlocked,
                                        string title, string desc, Sprite iconSprite, Color iconTint)
    {
#if UNITY_EDITOR
        var card = Application.isPlaying
            ? Instantiate(cardPrefab, column)
            : (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab, column);
#else
        var card = Instantiate(cardPrefab, column);
#endif
        card.name = nodeName;
        var cardUi = card.GetComponent<UpgradeCardUI>();
        if (cardUi == null)
        {
            Debug.LogError("UpgradeScreenBuilder: в " + cardPrefab.name + " нет UpgradeCardUI — карта осталась пустой. Пересоберите префаб: AstroDrift → Build Upgrade Prefabs.", card);
            return null;
        }
        cardUi.SetData(unlocked, title, desc, iconSprite, iconTint);
        return cardUi;
    }

#if UNITY_EDITOR
    // ————————————— авторское ПРЕВЬЮ для Prefab Mode —————————————
    // Живёт в этом же классе, чтобы превью строилось ТЕМИ ЖЕ хелперами, что рантайм (NewRow,
    // NewCardsColumn, BuildScaleCell, BuildCardFrom). Рантайм превью не знает: Rebuild()
    // стирает ВСЕХ детей Content и строит строки заново из PilotProgressConfig.
    // Префикс PREVIEW_ — только читаемость проверки «превью не выжило»; маркеров рантайм не читает.

    private const string PreviewXpLine = "400 / 2500 XP";
    private const float PreviewProgress = 0.16f; // 400 / 2500

    /// <summary>Карта превью + её данные: после раскладки SetData зовётся ВТОРОЙ раз —
    /// центрирование имени у закрытой карты считается от уже посчитанной высоты карты.</summary>
    private struct PreviewCard
    {
        public UpgradeCardUI ui;
        public bool unlocked;
        public string title;
        public string desc;
        public Sprite icon;
        public Color tint;
    }

    /// <summary>
    /// Заполнить Content авторским превью (зовёт UpgradePrefabBuilder при пересборке префабов).
    /// Закрывает все три состояния шкалы (пройден / текущий с «ТЕКУЩИЙ»+XP+бар / будущий)
    /// и оба состояния карты (открыта с описанием / закрыта без описания). Текст — ЛИТЕРАЛЫ
    /// без LocalizeStringEvent: превью не должно быть ни локализовано, ни «оживлено».
    /// Строка L0 несёт три реальные карты уровня 0 (BulletSpeed, FireRate, RapidFire),
    /// как и рантайм; L1 показывает одну карту своего уровня.
    /// </summary>
    public void BuildPreviewRows(Sprite iconBulletSpeed, Sprite iconFireRate,
                                 Sprite iconTurnSpeed, Sprite iconL2Locked)
    {
        if (content == null || cardPrefab == null) return;

        ClearContent(); // на чистом префабе детей нет; страховка от повторного прогона

        var replay = new List<PreviewCard>();

        // L0 — ПРОЙДЕН: залитый узел + ✓, все три записи уровня как открытые карты.
        var row0 = NewRow("PREVIEW_Row_L0");
        BuildScaleCell(row0, 0, passed: true, current: false, isLast: false,
                       hasExtras: false, xpLine: null, currentLabel: null, progress01: 0f);
        var col0 = NewCardsColumn(row0);
        PreviewCardAdd(replay, col0, "PREVIEW_Card_L0_BulletSpeed",
                       true, "УСКОРИТЕЛЬ СНАРЯДОВ", "Скорость снаряда +20%", iconBulletSpeed);
        PreviewCardAdd(replay, col0, "PREVIEW_Card_L0_FireRate",
                       true, "ИМПУЛЬСНЫЙ КОНДЕНСАТОР", "Интервал стрельбы -15%", iconFireRate);
        PreviewCardAdd(replay, col0, "PREVIEW_Card_L0_RapidFire",
                       true, "УСКОРЕНИЕ ОГНЯ", null, iconFireRate);

        // L1 — ТЕКУЩИЙ: узел + «ТЕКУЩИЙ» + «400 / 2500 XP» + бар + коннектор с заливкой;
        // Уровень 1 содержит одну запись; закрытый вариант демонстрирует будущая строка L2.
        var row1 = NewRow("PREVIEW_Row_L1");
        BuildScaleCell(row1, 1, passed: false, current: true, isLast: false,
                       hasExtras: false, xpLine: PreviewXpLine, currentLabel: "ТЕКУЩИЙ", progress01: PreviewProgress);
        PreviewCardAdd(replay, NewCardsColumn(row1), "PREVIEW_Card_L1_TurnSpeed",
                       true, "ПОВОРОТНИКИ", "Скорость поворота +25%", iconTurnSpeed);

        // L2 — БУДУЩИЙ: пустой узел без подписей и без коннектора, одна закрытая карта без описания.
        var row2 = NewRow("PREVIEW_Row_L2");
        BuildScaleCell(row2, 2, passed: false, current: false, isLast: true,
                       hasExtras: false, xpLine: null, currentLabel: null, progress01: 0f);
        PreviewCardAdd(replay, NewCardsColumn(row2), "PREVIEW_Card_L2_ComboExtension",
                       false, "КОМБО-БУФЕР", null, iconL2Locked);

        RefreshLayout(null); // превью должно быть разложено сразу, без «схлопнутых» строк

        for (int i = 0; i < replay.Count; i++)
        {
            var c = replay[i];
            if (c.ui != null) c.ui.SetData(c.unlocked, c.title, c.desc, c.icon, c.tint);
        }
    }

    private void PreviewCardAdd(List<PreviewCard> replay, RectTransform column, string nodeName,
                                bool unlocked, string title, string desc, Sprite icon)
    {
        replay.Add(new PreviewCard
        {
            ui = BuildCardFrom(column, nodeName, unlocked, title, desc, icon, Palette.XpBar),
            unlocked = unlocked,
            title = title,
            desc = desc,
            icon = icon,
            tint = Palette.XpBar
        });
    }
#endif

    // ————————————— данные → строки карты —————————————

    private void BuildLookups()
    {
        if (_lookupsBuilt) return;
        _lookupsBuilt = true;

        var perkConfig = Resources.Load<PerkConfig>("PerkConfig");
        if (perkConfig != null && perkConfig.perks != null)
            foreach (var p in perkConfig.perks)
                if (p != null) _perkById[p.id.ToString()] = p;

        var pickupConfig = Resources.Load<PickupConfig>("PickupConfig");
        if (pickupConfig != null && pickupConfig.pickups != null)
            foreach (var p in pickupConfig.pickups)
                if (p != null) _pickupByType[p.type.ToString()] = p;
    }

    /// <summary>
    /// Резолв отображаемых данных по id — теми же читателями, что PerkChoiceUI
    /// (LocalizedString.GetLocalizedString + фолбэк на id/тип), новых читателей не заводим.
    /// </summary>
    private void ResolveDisplay(UnlockEntry entry, out string title, out string desc, out Sprite iconSprite, out Color iconTint)
    {
        desc = null;
        iconSprite = null;
        iconTint = Palette.XpBar; // плашка «открыто» без иконки — зелёный (семантика unlocked)

        if (entry.type == UnlockType.Perk && _perkById.TryGetValue(entry.id, out var perk))
        {
            title = LocalizedOr(perk.title, perk.id.ToString());
            if (perk.desc != null) desc = LocalizedOr(perk.desc, null);
            iconSprite = perk.icon;
            return;
        }

        if (entry.type == UnlockType.Pickup && _pickupByType.TryGetValue(entry.id, out var pickup))
        {
            title = LocalizedOr(pickup.name, pickup.type.ToString());
            iconTint = pickup.color; // иконки у пикапа нет — цвет данных как плашка
            iconSprite = entry.id == "RapidFire" ? rapidFireIcon : entry.id == "SpreadShot" ? spreadShotIcon : shieldIcon;
            if (iconSprite == null) iconSprite = pickupIcon;
            desc = L10n.GetFormatted("upgrade_pickup_" + entry.id, pickup.duration);
            return;
        }

        iconSprite = entry.type == UnlockType.Cosmetic ? cosmeticIcon : otherIcon;
        desc = L10n.Get(entry.type == UnlockType.Cosmetic ? "upgrade_cosmetic_desc" : "upgrade_future_desc");
        string keyed = L10n.Get("unlock_" + entry.id);
        title = string.IsNullOrEmpty(keyed) ? entry.id : keyed;
    }

    /// <summary>Чтение только из готового GameTexts cache; не инициирует синхронную загрузку.</summary>
    private static string LocalizedOr(UnityEngine.Localization.LocalizedString ls, string fallback)
    {
        return L10n.GetLocalizedString(ls, fallback);
    }

    // ————————————— раскладка и refresh —————————————

    /// <summary>
    /// Стереть ВСЁ содержимое Content: «уничтожить всех детей», а не «только свои ноды».
    /// В префабе Content несёт авторское превью (PREVIEW_*) для Prefab Mode — оно обязано
    /// исчезнуть бесследно при любом виде/имени. Маркерного компонента «это превью» НЕТ:
    /// рантайм не должен ничего знать о превью и ничего в нём опознавать.
    /// </summary>
    private void ClearContent()
    {
        // Отвязка перед Destroy: перестройка обязана быть видимой в этом же кадре
        // (Destroy отложен до конца кадра, LayoutRebuilder увидел бы старые карты).
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            var child = content.GetChild(i);
            child.SetParent(null, false);
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }
    }

    /// <summary>Refresh ScrollView: пересчёт layout, возврат скролла к текущему уровню.</summary>
    private void RefreshLayout(RectTransform currentRow)
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        if (scrollRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.transform as RectTransform);
        Canvas.ForceUpdateCanvases();

        if (scrollRect == null) return;
        scrollRect.StopMovement();
        var viewport = scrollRect.viewport != null ? scrollRect.viewport : scrollRect.transform as RectTransform;
        float contentH = content.rect.height;
        float viewportH = viewport != null ? viewport.rect.height : 0f;
        if (contentH <= viewportH || viewportH <= 0f) { scrollRect.verticalNormalizedPosition = 1f; return; }

        float offset = 0f;
        if (currentRow != null)
            offset = Mathf.Max(0f, -currentRow.anchoredPosition.y - currentRow.rect.height * (1f - currentRow.pivot.y) - rowGap);
        scrollRect.verticalNormalizedPosition = Mathf.Clamp01(1f - offset / (contentH - viewportH));
    }

    /// <summary>Шрифт стиля из TypographyConfig (роль та же, что ставит TypeRoleTag). Нужен явно:
    /// в Prefab Mode OnEnable тега не вызывается, и TMP взял бы LiberationSans без кириллицы.</summary>
    private static TMP_FontAsset StyleFont(string styleId)
    {
        var cfg = Typography.Config;
        var font = cfg != null ? cfg.ResolveFont(styleId, null) : null;
        return font != null ? font : TMP_Settings.defaultFontAsset;
    }

    private static RectTransform NewRect(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// Отпечаток сгенерированной иерархии — доказательство формы Row → ScaleCell + CardsContainer → Cards.
    /// Shape-строки идут по уровням, затем полные пути активных нод, затем счётчики.
    /// </summary>
    public void DumpHierarchy()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("UpgradeScreenBuilder: иерархия Content — строк=" + content.childCount);
        for (int i = 0; i < content.childCount; i++)
        {
            var row = content.GetChild(i) as RectTransform;
            if (row == null) continue;
            var scale = row.Find("ScaleCell") as RectTransform;
            var col = row.Find("CardsContainer") as RectTransform;
            int colChildren = col != null ? col.childCount : -1;
            sb.AppendLine("  " + row.name + " → children=" + row.childCount
                          + ", " + (scale != null ? scale.name : "ScaleCell MISSING")
                          + " + " + (col != null ? col.name + "(" + colChildren + ")" : "CardsContainer MISSING"));
        }

        var all = content.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == content) continue;
            sb.AppendLine("    path: " + PathOf(content, all[i]) + " active=" + all[i].gameObject.activeSelf);
        }

        int rowsWithCurrentOnly = 0;
        var labels = content.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < labels.Length; i++)
            if (labels[i].name == "CurrentLabel") rowsWithCurrentOnly++;
        sb.AppendLine("  строк=" + LastBuiltRowCount + " карт=" + LastBuiltCardCount
                      + " current-only строк=" + rowsWithCurrentOnly
                      + " погружений=" + (scrollRect != null ? scrollRect.verticalNormalizedPosition.ToString("F3") : "n/a"));
        Debug.Log(sb.ToString());
    }

    private static string PathOf(RectTransform root, Transform t)
    {
        string path = t.name;
        var p = t.parent;
        while (p != null && p != root)
        {
            path = p.name + "/" + path;
            p = p.parent;
        }
        return path;
    }
}
