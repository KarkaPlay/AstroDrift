#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

/// <summary>
/// Редакторная утилита: собирает префабы экрана «ПРОКАЧКА» (GDD §5bis), чтобы владелец
/// правил вид в инспекторе без кода. Содержимое (шкала уровней + карты) строит
/// UpgradeScreenBuilder в рантайме из PilotProgressConfig.
///
///   Assets/Prefabs/Upgrade/UpgradeCard.prefab   — карта награды (иконка/фон/имя/описание/статус)
///   Assets/Prefabs/Upgrade/UpgradePanel.prefab  — экран целиком (заголовок + ScrollView + НАЗАД + билдер)
///
/// ПРЕВЬЮ ДЛЯ PREFAB MODE: в оба префаба кладутся авторские значения-ЛИТЕРАЛЫ
/// (карта: иконка перка + имя + описание + состояние «открыто»; панель: три строки шкалы —
/// пройден / текущий с «ТЕКУЩИЙ»+XP+бар / будущий — и обе карты: открытая с описанием и
/// закрытая без). Строки строятся ТЕМИ ЖЕ хелперами UpgradeScreenBuilder, что рантайм.
/// LSE на превью-тексте НЕТ: локализация затирала бы рантайм-значения после SetData.
/// Рантайм превью не знает — Rebuild() уничтожает ВСЕХ детей Content (маркеров «это превью» нет).
///
/// Внешние спрайты — контейнер Assets/Scripts/Editor/PrefabBuilderSprites.asset
/// (поля upgradeNodeSprite/upgradeConnectorSprite/upgradeCardBg; пустые падают на barSprite/cardBg)
/// и иконки перков Assets/New UI/PerkIcons (только для превью). Повторный прогон даёт тот же результат.
/// Меню: AstroDrift → Build Upgrade Prefabs.
/// </summary>
public static class UpgradePrefabBuilder
{
    private const string Folder = "Assets/Prefabs/Upgrade";
    private const string CardPath = Folder + "/UpgradeCard.prefab";
    private const string PanelPath = Folder + "/UpgradePanel.prefab";

    // ——— авторское превью (только для Prefab Mode; рантайм его не читает и стирает) ———
    private const string PerkIconFolder = "Assets/New UI/PerkIcons/";
    private const string PerkIconBulletSpeed = "Perk_BulletSpeed";
    private const string PerkIconFireRate = "Perk_FireRate";
    private const string PerkIconTurnSpeed = "Perk_TurnSpeed";
    private const string PerkIconComboExtension = "Perk_ComboExtension";

    private const string PreviewCardName = "ПОВОРОТНИКИ";
    private const string PreviewCardDesc = "Скорость поворота +25%";

    // Раскладка (@1080×1920). Высота карты — источник истины для высоты строки шкалы.
    // Карта широкая и низкая: иконка слева, имя+описание справа от неё, статус у правого края.
    private const float CardW = 560f, CardH = 150f;
    private const float PanelW = 1080f, PanelH = 1920f;

    // Внутренние отступы карты.
    private const float CardPad = 16f;
    private const float IconBox = 100f;
    private const float IconGap = 16f;   // иконка → текстовый блок
    private const float StatusW = 150f;  // правый узел состояния («✓» / замок)

    // Отключено: вернёт старый вид. Источник оформления — сами префабы (Docs/Art/PosterUI.md).
    // [MenuItem("AstroDrift/Build Upgrade Prefabs")]
    public static void BuildAll()
    {
        var log = new System.Text.StringBuilder();

        // Шрифты не печём вручную: стиль ноды задаёт TypeRoleTag (TypographyConfig.Styles),
        // а шрифт резолвим из Typography — иначе ноды с ролью и без неё разойдутся.
        var cfg = PrefabBuilderAssets.LoadContainer<TypographyConfig>("Assets/Resources/TypographyConfig.asset", "UpgradePrefabBuilder");
        if (cfg == null) return;
        if (cfg.GetStyle(TypographyStyles.Body) == null) log.Append("ВНИМАНИЕ: в TypographyConfig нет стиля 'body' (шрифт — fallback); ");

        var src = PrefabBuilderAssets.LoadContainer<PrefabBuilderSprites>(PrefabBuilderAssets.SpritesContainerPath, "UpgradePrefabBuilder",
            "Создайте: ПКМ в Project → Create → AstroDrift → Prefab Builder Sprites (см. поля контейнера).");
        if (src == null) return;

        // Обязательных новых полей нет: узлы/коннектор падают на barSprite, фон карты — на cardBg.
        // Проверяем только то, без чего билдер бессмыслен.
        if (!PrefabBuilderAssets.RequireAll(src, "UpgradePrefabBuilder",
                PrefabBuilderAssets.Field(src.barSprite, nameof(src.barSprite)),
                PrefabBuilderAssets.Field(src.cardBg, nameof(src.cardBg)))) return;

        Sprite nodeSprite = src.upgradeNodeSprite != null ? src.upgradeNodeSprite : src.barSprite;
        Sprite connectorSprite = src.upgradeConnectorSprite != null ? src.upgradeConnectorSprite : src.barSprite;
        Sprite cardBg = src.upgradeCardBg != null ? src.upgradeCardBg : src.cardBg;
        if (src.upgradeNodeSprite == null || src.upgradeConnectorSprite == null || src.upgradeCardBg == null)
            log.Append("часть спрайтов прокачки пуста → взяты barSprite/cardBg; ");

        EnsureFolders();
        // Значки «✓» / замок: плейсхолдеры создаются здесь (0 предупреждений TMP вместо «□»).
        UpgradeIconGenerator.EnsureIcons();
        Sprite checkSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UpgradeIconGenerator.CheckPath);
        Sprite lockSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UpgradeIconGenerator.LockPath);
        if (checkSprite == null || lockSprite == null)
            log.Append("значки ✓/замок не созданы (см. UpgradeIconGenerator); ");

        BuildCard(cfg, cardBg, checkSprite, lockSprite);
        log.Append("UpgradeCard OK; ");
        BuildPanel(cfg, nodeSprite, connectorSprite, checkSprite);
        log.Append("UpgradePanel OK");

        UpgradeUxMigration.Apply();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("AstroDrift UpgradePrefabs: " + log);
    }

    // ————————————— Карта награды (560×150) —————————————

    private static void BuildCard(TypographyConfig cfg, Sprite bg, Sprite checkSprite, Sprite lockSprite)
    {
        var root = new GameObject("UpgradeCard", typeof(RectTransform), typeof(Image), typeof(LayoutElement), typeof(UpgradeCardUI));
        var rt = root.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(CardW, CardH);

        var img = root.GetComponent<Image>();
        img.sprite = bg;
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        img.raycastTarget = false;

        // Карты не кликабельны (экран только читает прогресс), но высота строки берётся отсюда.
        var le = root.GetComponent<LayoutElement>();
        le.preferredWidth = CardW;
        le.minWidth = CardW;
        le.preferredHeight = CardH;
        le.minHeight = CardH;

        // —— Иконка слева, вертикально по центру карты ——
        // Иконка награды: белая — открыто, SecondaryText — закрыто (ставит UpgradeCardUI).
        // Превью — состояние «ОТКРЫТО» (зелёная плашка); закрытая плашка видна на картах панели,
        // так что оба состояния остаются осматриваемыми.
        var iconBgRt = NewRect(root.transform, "IconBg");
        SetRect(iconBgRt, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(CardPad + IconBox * 0.5f, 0f), new Vector2(IconBox, IconBox));
        var iconBg = iconBgRt.gameObject.AddComponent<Image>();
        iconBg.sprite = bg;
        iconBg.type = Image.Type.Sliced;
        iconBg.color = Palette.XpBar;
        iconBg.raycastTarget = false;

        var iconRt = NewRect(iconBgRt, "Icon");
        Stretch(iconRt);
        iconRt.offsetMin = new Vector2(10f, 10f);
        iconRt.offsetMax = new Vector2(-10f, -10f);
        var icon = iconRt.gameObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        // Реальный спрайт перка — чтобы карта читалась как карта без Play.
        // В рантайме SetData перезапишет иконку данными из PerkConfig.
        icon.sprite = LoadPerkIcon(PerkIconTurnSpeed);
        icon.enabled = icon.sprite != null;

        // Текста нод — РАНТАЙМ-значения (UpgradeCardUI.SetData): LSE на них НЕ вешаем.
        // Пустой LSE с persistent-listener'ом записал бы в TMP пустую строку уже после SetData
        // и затёр бы имя/описание (проверено в Play Mode).
        // Текстовый блок — правее иконки, левый край фиксирован (pivot.x = 0).
        float textX = CardPad + IconBox + IconGap;
        float textW = CardW - textX - StatusW - CardPad;

        // Имя: при наличии описания — верхняя половина блока, без описания SetData центрирует его.
        // Высота 54 = 2 строки по 27: длинные имена («УСКОРЕНИЕ ОГНЯ») переносятся, а не обрезаются.
        // Текст здесь — АВТОРСКОЕ ПРЕВЬЮ (литерал, без LSE): в рантайме его перезапишет SetData.
        var name = NewTmp(root.transform, "Name", PreviewCardName, TitleFont(), 30f, Palette.ScoreText, TextAlignmentOptions.Left);
        SetRect(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(textX, 24f), new Vector2(textW, 54f));
        name.textWrappingMode = TextWrappingModes.Normal;
        AddRole(name, TypographyStyles.Cta);

        // Описание: нижняя половина блока. У закрытой карты узел ВЫКЛЮЧАЕТСЯ целиком
        // (SetData) — места под него в раскладке не остаётся. Текст — превью (см. Name).
        var desc = NewTmp(root.transform, "Description", PreviewCardDesc, BodyFont(), 22f, Palette.CardDescText, TextAlignmentOptions.Left);
        SetRect(desc.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(textX, -28f), new Vector2(textW, 48f));
        desc.textWrappingMode = TextWrappingModes.Normal;
        AddRole(desc, TypographyStyles.Body);

        // —— Правый узел состояния: один значок на два состояния (замок / «✓») ——
        // Подписи «скоро» больше нет: статус карты — только замок или галочка.
        var statusRt = NewRect(root.transform, "Status");
        SetRect(statusRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-CardPad, 0f), new Vector2(StatusW, 44f));

        // Значок рисуется белым — цвет задаёт UpgradeCardUI (XpBar «открыто» / SecondaryText «закрыто»).
        var markRt = NewRect(statusRt, "StatusIcon");
        Stretch(markRt);
        var statusIcon = markRt.gameObject.AddComponent<Image>();
        statusIcon.sprite = checkSprite;
        statusIcon.preserveAspect = true;
        statusIcon.color = Palette.XpBar;
        statusIcon.raycastTarget = false;

        // Ссылки view-компонента: без них SetData молча ничего не сделает (иконка/имя/описание
        // останутся префабными). Дефолты иконки — как в UpgradeCardUI для закрытой карты.
        var cardUi = root.GetComponent<UpgradeCardUI>();
        var uiSo = new SerializedObject(cardUi);
        AssignRef(uiSo, "icon", icon);
        AssignRef(uiSo, "iconBg", iconBg);
        AssignRef(uiSo, "nameText", name);
        AssignRef(uiSo, "descText", desc);
        AssignRef(uiSo, "statusIcon", statusIcon);
        AssignRef(uiSo, "checkSprite", checkSprite);
        AssignRef(uiSo, "lockSprite", lockSprite);
        uiSo.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, CardPath);
        Object.DestroyImmediate(root);
    }

    // ————————————— Экран целиком (1080×1920) —————————————

    private static void BuildPanel(TypographyConfig cfg, Sprite nodeSprite, Sprite connectorSprite, Sprite checkSprite)
    {
        var root = new GameObject("UpgradePanel",
            typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(UpgradeScreen));
        var rt = root.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(PanelW, PanelH);

        // Затемнение 50% чёрного — как у оверлея левел-апа (вид живёт в префабе).
        var img = root.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.5f);
        img.raycastTarget = true;

        // ПРЕФАБ — «авторское» состояние: активен и alpha 1, иначе Prefab Mode не показал бы
        // ни превью, ни вообще содержимое (Overlay-канвас рисует только живую иерархию).
        // Тапы в превью не ловим: raycasts/interactable выключены.
        // §8 (скрытый экран = неактивен + alpha 0 + raycasts off) несёт ИНСТАНС в Game.unity —
        // его перекрытия ставит AstroDriftSceneSetup.EnsureCanvasGroup/refresh инстанса.
        var cg = root.GetComponent<CanvasGroup>();
        cg.alpha = 1f; cg.blocksRaycasts = false; cg.interactable = false;

        // ——— Заголовок: неподвижен, ВНЕ ScrollView. Ключ menu_upgrade (уже засеян) — не новый.
        var headerRt = NewRect(root.transform, "Header");
        SetRect(headerRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(PanelW - 160f, 110f));
        var title = headerRt.gameObject.AddComponent<TextMeshProUGUI>();
        title.text = "ПРОКАЧКА";
        var headerFont = TitleFont();
        if (headerFont != null) title.font = headerFont;
        title.fontSize = 72f;
        title.color = Palette.ScoreText;
        title.alignment = TextAlignmentOptions.Center;
        title.raycastTarget = false;
        AddLocalized(title, "menu_upgrade", TypographyStyles.LevelUpTitle);

        // ——— ScrollView: шкала уровней И карты в одном скролле ———
        var scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        var scrollRt = (RectTransform)scrollGo.transform;
        scrollRt.SetParent(root.transform, false);
        scrollRt.anchorMin = new Vector2(0f, 0f);
        scrollRt.anchorMax = new Vector2(1f, 1f);
        scrollRt.pivot = new Vector2(0.5f, 0.5f);
        scrollRt.offsetMin = new Vector2(80f, 220f);
        scrollRt.offsetMax = new Vector2(-80f, -170f);
        var scrollBg = scrollGo.GetComponent<Image>();
        scrollBg.color = new Color(0f, 0f, 0f, 0f);
        scrollBg.raycastTarget = true;

        var viewportRt = NewRect(scrollRt, "Viewport");
        Stretch(viewportRt);
        // ВАЖНО: Mask убирает пиксели по АЛЬФЕ маскирующей графики. Полностью прозрачная
        // графика вырезает ВЕСЬ контент (карты «невидимы» в ScrollView). Поэтому здесь
        // alpha = 1, а сама плашка не рисуется — showMaskGraphic = false.
        var viewportImg = viewportRt.gameObject.AddComponent<Image>();
        viewportImg.color = Color.white;
        viewportImg.raycastTarget = true;
        viewportRt.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        var contentRt = (RectTransform)contentGo.transform;
        contentRt.SetParent(viewportRt, false);
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = Vector2.zero;
        var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.spacing = 24f;
        vlg.padding = new RectOffset(0, 0, 16, 16);
        var fitter = contentGo.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.viewport = viewportRt;
        scroll.content = contentRt;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 30f;

        // ——— НАЗАД: нижний левый угол, вне скролла ———
        var backRt = NewRect(root.transform, "Btn_Back");
        SetRect(backRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(60f, 60f), new Vector2(220f, 88f));
        var backImg = backRt.gameObject.AddComponent<Image>();
        backImg.color = new Color(0f, 0f, 0f, 0f);
        backImg.raycastTarget = true;
        var backBtn = backRt.gameObject.AddComponent<Button>();
        backBtn.targetGraphic = backImg;

        var backText = NewTmp(backRt, "Text", "НАЗАД", TitleFont(), 34f, Palette.SecondaryText, TextAlignmentOptions.Center);
        Stretch(backText.rectTransform);
        AddLocalized(backText, "settings_back", TypographyStyles.Cta);

        // ——— Билдер: ссылки на контент/карту/скролл + спрайты из контейнера ———
        var cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CardPath);
        if (cardPrefab == null) Debug.LogError("UpgradePrefabBuilder: нет " + CardPath + " — билдер экрана останется без карты.");
        var builder = root.GetComponent<UpgradeScreenBuilder>();
        if (builder == null) builder = root.AddComponent<UpgradeScreenBuilder>();
        builder.Configure(contentRt, cardPrefab, scroll, nodeSprite, connectorSprite);
        // Значок «пройденного» узла на шкале (спрайт, не глиф: U+2713 нет ни в одном шрифте).
        var builderSo = new SerializedObject(builder);
        AssignRef(builderSo, "passedSprite", checkSprite);
        builderSo.ApplyModifiedPropertiesWithoutUndo();

        // ——— Превью содержимого для Prefab Mode ———
        // Строится тем же билдером (NewRow/NewCardsColumn/BuildScaleCell/BuildCardFrom), что
        // рантайм, поэтому вид в инспекторе = вид в игре. Рантайм стирает его целиком.
        builder.BuildPreviewRows(LoadPerkIcon(PerkIconBulletSpeed), LoadPerkIcon(PerkIconFireRate),
                                 LoadPerkIcon(PerkIconTurnSpeed), LoadPerkIcon(PerkIconComboExtension));

        // ——— Экран: ссылки (menuRoot — сценовая, её ставит AstroDriftSceneSetup) ———
        var screen = root.GetComponent<UpgradeScreen>();
        screen.Configure(cg, headerRt, scroll, backBtn, builder, null);

        PrefabUtility.SaveAsPrefabAsset(root, PanelPath);
        Object.DestroyImmediate(root);
    }

    // ————————————— шрифты по стилям —————————————
    // Роль на ноде (TypeRoleTag) всё равно применит шрифт в OnEnable; здесь он нужен,
    // чтобы префаб в инспекторе выглядел правильно ДО первого применения (нулевой дифф).

    private static TMP_FontAsset TitleFont()
        => FontFor(TypographyStyles.Cta) ?? FontFor(TypographyStyles.Title);

    private static TMP_FontAsset BodyFont() => FontFor(TypographyStyles.Body);

    /// <summary>Базовый шрифт стиля из TypographyConfig (без locale-переопределений:
    /// на ноде всё равно есть TypeRoleTag, он применит нужный шрифт под язык).</summary>
    private static TMP_FontAsset FontFor(string styleId)
    {
        var cfg = Typography.Config;
        var font = cfg != null ? cfg.ResolveFont(styleId, null) : null;
        return font != null ? font : TMP_Settings.defaultFontAsset;
    }

    /// <summary>Ссылка сериализованного поля по имени (поля private [SerializeField] — только так).</summary>
    private static void AssignRef(SerializedObject so, string field, Object value)
    {
        var prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogError("UpgradePrefabBuilder: нет поля '" + field + "' в " + so.targetObject.GetType().Name + " — ссылка не записана.");
            return;
        }
        prop.objectReferenceValue = value;
    }

    // ————————————— локализация (§8.1): LSE + роль —————————————

    private static void AddLocalized(TextMeshProUGUI tmp, string key, string styleId)
    {
        AddLocalize(tmp, key);
        AddRole(tmp, styleId);
    }

    private static LocalizeStringEvent AddLocalize(TextMeshProUGUI tmp, string key)
    {
        var lse = tmp.gameObject.AddComponent<LocalizeStringEvent>();
        lse.StringReference.TableReference = "GameTexts";
        lse.StringReference.TableEntryReference = key;
        BindTmpText(lse, tmp);
        return lse;
    }

    /// <summary>Пустой LSE: ссылку присваивает UpgradeScreenBuilder (вариант запечённых ключей нет).</summary>
    private static LocalizeStringEvent AddLocalizeEmpty(TextMeshProUGUI tmp)
    {
        var lse = tmp.gameObject.AddComponent<LocalizeStringEvent>();
        BindTmpText(lse, tmp);
        return lse;
    }

    private static void BindTmpText(LocalizeStringEvent lse, TextMeshProUGUI tmp)
    {
        var setter = tmp.GetType().GetProperty("text").GetSetMethod();
        var handler = System.Delegate.CreateDelegate(typeof(UnityEngine.Events.UnityAction<string>), tmp, setter)
            as UnityEngine.Events.UnityAction<string>;
        UnityEditor.Events.UnityEventTools.AddPersistentListener(lse.OnUpdateString, handler);
        lse.OnUpdateString.SetPersistentListenerState(0, UnityEngine.Events.UnityEventCallState.EditorAndRuntime);
    }

    private static void AddRole(TextMeshProUGUI tmp, string styleId)
    {
        var tag = tmp.gameObject.AddComponent<TypeRoleTag>();
        var so = new SerializedObject(tag);
        so.FindProperty("styleId").stringValue = styleId;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Спрайт перка для превью (Assets/New UI/PerkIcons). Не найден — иконка превью
    /// пустая: в рантайме SetData всё равно подставит данные из PerkConfig.</summary>
    private static Sprite LoadPerkIcon(string name)
        => AssetDatabase.LoadAssetAtPath<Sprite>(PerkIconFolder + name + ".png");

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Prefabs", "Upgrade");
    }

    private static RectTransform NewRect(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static void SetRect(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static TextMeshProUGUI NewTmp(Transform parent, string name, string text, TMP_FontAsset font,
                                          float size, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        if (font != null) tmp.font = font;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }
}
#endif
