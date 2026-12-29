#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Updates the existing assets in place; preserves their identities and scene links.</summary>
public static class UpgradeUxMigration
{
    private const string CardPath = "Assets/Prefabs/Upgrade/UpgradeCard.prefab";
    private const string PanelPath = "Assets/Prefabs/Upgrade/UpgradePanel.prefab";

    // Отключено: вернёт старый вид. Источник оформления — сами префабы (Docs/Art/PosterUI.md).
    // [MenuItem("AstroDrift/Update Upgrade Layout")]
    public static void Apply()
    {
        SeedStrings();
        EnsureRewardIcons();
        var card = PrefabUtility.LoadPrefabContents(CardPath);
        try
        {
            UpdateCard(card);
            PrefabUtility.SaveAsPrefabAsset(card, CardPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(card); }
        var panel = PrefabUtility.LoadPrefabContents(PanelPath);
        try
        {
            UpdatePanel(panel);
            PrefabUtility.SaveAsPrefabAsset(panel, PanelPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(panel); }
        AssetDatabase.SaveAssets();
        Debug.Log("Upgrade layout updated in existing card and panel prefabs.");
    }

    private static void UpdateCard(GameObject card)
    {
        var root = (RectTransform)card.transform;
        root.sizeDelta = new Vector2(788f, 196f);
        var layout = card.GetComponent<LayoutElement>();
        layout.minWidth = 0f; layout.preferredWidth = 788f; layout.flexibleWidth = 1f;
        layout.minHeight = layout.preferredHeight = 196f;
        var background = card.GetComponent<Image>();
        background.color = new Color(0.17f, 0.21f, 0.25f, 1f);
        var iconBg = (RectTransform)root.Find("IconBg");
        Place(iconBg, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(65f, 0f), new Vector2(86f, 86f));
        iconBg.GetComponent<Image>().color = new Color(0.1f, 0.22f, 0.19f, 1f);
        var name = root.Find("Name").GetComponent<TextMeshProUGUI>();
        TextArea(name, 132f, 22f, 76f, 22f, 32f);
        name.alignment = TextAlignmentOptions.TopLeft;
        name.text = "ПОВОРОТНИКИ";
        var desc = root.Find("Description").GetComponent<TextMeshProUGUI>();
        TextArea(desc, 132f, 22f, 36f, 72f, 26f);
        desc.alignment = TextAlignmentOptions.TopLeft;
        desc.text = "Скорость поворота +25%";
        var status = (RectTransform)root.Find("Status");
        Place(status, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 16f), new Vector2(620f, 28f));
        status.anchorMin = Vector2.zero; status.anchorMax = new Vector2(1f, 0f);
        status.offsetMin = new Vector2(132f, 16f); status.offsetMax = new Vector2(-22f, 44f);
        var mark = (RectTransform)status.Find("StatusIcon");
        Place(mark, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(24f, 24f));
        var label = Text(status, "StatusText", "ДОСТУПНО", 22f, Palette.XpBar);
        label.alignment = TextAlignmentOptions.MidlineRight;
        Stretch(label.rectTransform, new Vector2(0f, 0f), new Vector2(-34f, 0f));
        var so = new SerializedObject(card.GetComponent<UpgradeCardUI>());
        Ref(so, "statusText", label); Ref(so, "cardBackground", background);
        so.FindProperty("minimumHeight").floatValue = 196f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void UpdatePanel(GameObject panel)
    {
        var root = (RectTransform)panel.transform;
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(0.006f, 0.009f, 0.014f, 1f);
        var layoutRoot = root.Find("ResponsiveLayout") ?? root;
        var header = (RectTransform)layoutRoot.Find("Header");
        TopArea(header, 80f, 80f, 82f, 50f);
        header.GetComponent<TextMeshProUGUI>().fontSize = 56f;

        var summary = Rect(layoutRoot, "ProgressSummary");
        TopArea(summary, 80f, 80f, 360f, 158f);
        var bg = summary.GetComponent<Image>();
        if (bg == null) bg = summary.gameObject.AddComponent<Image>();
        bg.color = new Color(0.012f, 0.022f, 0.032f, 1f); bg.raycastTarget = false;
        var accent = Rect(summary, "Accent");
        Stretch(accent, Vector2.zero, Vector2.zero);
        accent.anchorMax = new Vector2(0f, 1f); accent.sizeDelta = new Vector2(4f, 0f);
        var accentImage = accent.GetComponent<Image>();
        if (accentImage == null) accentImage = accent.gameObject.AddComponent<Image>();
        accentImage.color = Palette.XpBar; accentImage.raycastTarget = false;
        var level = Text(summary, "PilotLevel", "УРОВЕНЬ ПИЛОТА 0", 34f, Palette.ScoreText);
        TextArea(level, 30f, 30f, 44f, 24f, 34f);
        var xp = Text(summary, "Xp", "120 / 500 XP", 28f, Palette.XpBar);
        TextArea(xp, 30f, 30f, 38f, 76f, 28f);
        xp.alignment = TextAlignmentOptions.TopRight;
        var remaining = Text(summary, "Remaining", "До уровня 1 — 380 XP", 28f, Palette.SecondaryText);
        TextArea(remaining, 30f, 260f, 38f, 76f, 28f);
        var bar = Rect(summary, "ProgressBar");
        TopArea(bar, 30f, 30f, 16f, 126f);
        var barImage = bar.GetComponent<Image>();
        if (barImage == null) barImage = bar.gameObject.AddComponent<Image>();
        barImage.color = new Color(0.16f, 0.23f, 0.26f, 1f); barImage.raycastTarget = false;
        var fill = Rect(bar, "Fill"); Stretch(fill, Vector2.zero, Vector2.zero);
        var fillImage = fill.GetComponent<Image>();
        if (fillImage == null) fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = Palette.XpBar; fillImage.raycastTarget = false;
        var barSprite = AssetDatabase.LoadAssetAtPath<PrefabBuilderSprites>(PrefabBuilderAssets.SpritesContainerPath).barSprite;
        barImage.sprite = barSprite; barImage.type = Image.Type.Sliced;
        fillImage.sprite = barSprite;
        UiProgressBar.Set(fill, 0.24f);
        var next = Text(summary, "NextReward", "СЛЕДУЮЩАЯ НАГРАДА\nПОВОРОТНИКИ", 30f, Palette.ScoreText);
        TextArea(next, 30f, 30f, 104f, 166f, 30f);
        var hint = Text(summary, "Hint", "Награды открываются автоматически с ростом уровня пилота.", 25f, Palette.SecondaryText);
        TextArea(hint, 30f, 30f, 70f, 284f, 25f);

        var scroll = panel.GetComponentInChildren<ScrollRect>(true);
        Stretch((RectTransform)scroll.transform, new Vector2(80f, 184f), new Vector2(-80f, -594f));
        var mask = scroll.viewport.GetComponent<Mask>();
        if (mask != null) mask.enabled = false;
        scroll.viewport.GetComponent<Image>().color = Color.clear;
        if (scroll.viewport.GetComponent<RectMask2D>() == null) scroll.viewport.gameObject.AddComponent<RectMask2D>();
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 55f;
        var vlg = scroll.content.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 20f; vlg.padding = new RectOffset(0, 0, 12, 32);
        var rewards = Text(layoutRoot, "RewardsLabel", "НАГРАДЫ ЗА УРОВНИ", 25f, Palette.SecondaryText);
        TopArea(rewards.rectTransform, 80f, 80f, 38f, 548f);
        var back = (RectTransform)layoutRoot.Find("Btn_Back");
        back.anchorMin = Vector2.zero; back.anchorMax = new Vector2(1f, 0f);
        back.offsetMin = new Vector2(80f, 52f); back.offsetMax = new Vector2(-80f, 144f);
        back.GetComponent<Image>().color = new Color(0.018f, 0.035f, 0.046f, 1f);
        back.Find("Text").GetComponent<TextMeshProUGUI>().color = Palette.ScoreText;

        var builder = panel.GetComponent<UpgradeScreenBuilder>();
        var so = new SerializedObject(builder);
        Ref(so, "summaryLevel", level); Ref(so, "summaryXp", xp); Ref(so, "summaryRemaining", remaining);
        Ref(so, "summaryNext", next); Ref(so, "summaryHint", hint); Ref(so, "summaryFill", fill);
        Ref(so, "rewardsLabel", rewards);
        var sprites = AssetDatabase.LoadAssetAtPath<PrefabBuilderSprites>(PrefabBuilderAssets.SpritesContainerPath);
        Ref(so, "pickupIcon", RewardIcon("Pickup"));
        Ref(so, "cosmeticIcon", RewardIcon("Cosmetic"));
        Ref(so, "otherIcon", sprites.levelIcon);
        Ref(so, "rapidFireIcon", RewardIcon("RapidFire"));
        Ref(so, "spreadShotIcon", RewardIcon("SpreadShot"));
        Ref(so, "shieldIcon", RewardIcon("Shield"));
        so.FindProperty("scaleWidth").floatValue = 104f;
        so.FindProperty("nodeSize").floatValue = 72f;
        so.FindProperty("lineWidth").floatValue = 4f;
        so.FindProperty("cardGap").floatValue = 24f;
        so.ApplyModifiedPropertiesWithoutUndo();
        var screenSo = new SerializedObject(panel.GetComponent<UpgradeScreen>());
        Ref(screenSo, "progressSummary", summary);
        Ref(screenSo, "rewardsLabel", rewards.rectTransform);
        screenSo.ApplyModifiedPropertiesWithoutUndo();

        var frame = Rect(root, "ResponsiveLayout");
        if (root.rect.width < 1f || root.rect.height < 1f)
            Place(frame, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, new Vector2(1080f, 1920f));
        foreach (var child in new RectTransform[] { header, summary, rewards.rectTransform, (RectTransform)scroll.transform, back })
            if (child.parent != frame) child.SetParent(frame, false);
        var responsive = panel.GetComponent<UpgradeResponsiveLayout>();
        if (responsive == null) responsive = panel.AddComponent<UpgradeResponsiveLayout>();
        var responsiveSo = new SerializedObject(responsive);
        Ref(responsiveSo, "frame", frame); Ref(responsiveSo, "header", header);
        Ref(responsiveSo, "summary", summary); Ref(responsiveSo, "rewards", rewards.rectTransform);
        Ref(responsiveSo, "scroll", scroll); Ref(responsiveSo, "back", back);
        responsiveSo.ApplyModifiedPropertiesWithoutUndo();
        responsive.ApplyLayout();

        // Refresh existing nested preview overrides with the same card view used at runtime.
        foreach (var card in panel.GetComponentsInChildren<UpgradeCardUI>(true))
        {
            bool unlocked = !card.name.Contains("L2");
            var title = card.transform.Find("Name").GetComponent<TextMeshProUGUI>().text;
            var description = card.transform.Find("Description").GetComponent<TextMeshProUGUI>().text;
            card.SetData(unlocked, title, description, card.transform.Find("IconBg/Icon").GetComponent<Image>().sprite, Palette.XpBar, true, 2);
        }
    }

    private static Sprite RewardIcon(string name)
        => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/New UI/Generated/Reward_" + name + ".png");

    // Small monochrome UI symbols, authored procedurally to match existing perk icons.
    private static void EnsureRewardIcons()
    {
        foreach (string name in new[] { "RapidFire", "SpreadShot", "Shield", "Cosmetic", "Pickup" })
        {
            string path = "Assets/New UI/Generated/Reward_" + name + ".png";
            if (System.IO.File.Exists(path)) continue;
            var texture = new Texture2D(96, 96, TextureFormat.RGBA32, false);
            var pixels = new Color[96 * 96];
            for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++)
            {
                float px = (x - 47.5f) / 40f, py = (y - 47.5f) / 40f;
                bool on = false;
                if (name == "RapidFire")
                    on = py > -0.8f && py < 0.8f && Mathf.Abs(px + py * 0.45f) < 0.17f
                        || py > -0.1f && py < 0.2f && Mathf.Abs(px) < 0.45f;
                else if (name == "SpreadShot")
                    on = py > -0.65f && py < 0.7f && (Mathf.Abs(px) < 0.08f
                        || Mathf.Abs(px - (py + 0.65f) * 0.45f) < 0.08f
                        || Mathf.Abs(px + (py + 0.65f) * 0.45f) < 0.08f);
                else if (name == "Shield")
                {
                    float edge = py > 0f ? 0.65f : 0.65f * (py + 0.85f) / 0.85f;
                    on = py > -0.85f && py < 0.75f && edge > 0f && Mathf.Abs(px) < edge
                        && (Mathf.Abs(px) > edge - 0.14f || py > 0.59f || py < -0.6f);
                }
                else if (name == "Cosmetic")
                    on = Mathf.Abs(px) + Mathf.Abs(py) < 0.85f && Mathf.Abs(px) + Mathf.Abs(py) > 0.6f;
                else on = (Mathf.Abs(px) < 0.17f && Mathf.Abs(py) < 0.7f)
                    || (Mathf.Abs(py) < 0.17f && Mathf.Abs(px) < 0.7f);
                pixels[y * 96 + x] = on ? Color.white : Color.clear;
            }
            texture.SetPixels(pixels); texture.Apply();
            System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
    }

    private static void SeedStrings()
    {
        var collection = AssetDatabase.LoadAssetAtPath<StringTableCollection>("Assets/Localizations/GameTexts.asset");
        var entries = new (string key, string ru, string en)[]
        {
            ("upgrade_soon", "СКОРО", "COMING SOON"),
            ("upgrade_available", "ДОСТУПНО", "AVAILABLE"),
            ("upgrade_at_level", "ОТКРОЕТСЯ НА УРОВНЕ {0}", "UNLOCKS AT LEVEL {0}"),
            ("upgrade_pilot_level", "УРОВЕНЬ ПИЛОТА {0}", "PILOT LEVEL {0}"),
            ("upgrade_remaining", "До уровня {0} — {1} XP", "Level {0} in {1} XP"),
            ("upgrade_auto_hint", "Награды открываются автоматически с ростом уровня пилота.", "Rewards unlock automatically as your pilot level grows."),
            ("upgrade_rewards", "НАГРАДЫ ЗА УРОВНИ", "LEVEL REWARDS"),
            ("upgrade_next_reward", "СЛЕДУЮЩАЯ НАГРАДА", "NEXT REWARD"),
            ("upgrade_all_levels", "Все уровни наград достигнуты", "All reward levels reached"),
            ("upgrade_max", "МАКС.", "MAX"),
            ("upgrade_more_soon", "Новые награды появятся позже", "More rewards coming later"),
            ("upgrade_tree_complete", "Вы достигли последнего уровня наград", "You've reached the final reward level"),
            ("upgrade_cosmetic_desc", "Косметическая награда · меняет внешний вид", "Cosmetic reward · changes your appearance"),
            ("upgrade_future_desc", "Новая возможность · появится в будущем обновлении", "New feature · coming in a future update"),
            ("upgrade_pickup_RapidFire", "Временное ускорение стрельбы · {0} сек.", "Temporary rapid fire · {0} sec."),
            ("upgrade_pickup_SpreadShot", "Временная стрельба веером · {0} сек.", "Temporary spread shot · {0} sec."),
            ("upgrade_pickup_Shield", "Щит защищает от одного попадания", "Shield absorbs one hit")
        };
        foreach (var e in entries)
        {
            if (collection.SharedData.GetId(e.key) == 0) collection.SharedData.AddKey(e.key);
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != "ru" && table.LocaleIdentifier.Code != "en") continue;
                if (table.GetEntry(e.key) == null)
                    table.AddEntry(e.key, table.LocaleIdentifier.Code == "ru" ? e.ru : e.en);
                EditorUtility.SetDirty(table);
            }
        }
        EditorUtility.SetDirty(collection.SharedData);
    }

    private static RectTransform Rect(Transform parent, string name)
    {
        var found = parent.Find(name) as RectTransform;
        if (found != null) return found;
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static TextMeshProUGUI Text(Transform parent, string name, string value, float size, Color color)
    {
        var rt = Rect(parent, name);
        var text = rt.GetComponent<TextMeshProUGUI>();
        if (text == null) text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = Typography.Config.ResolveFont(TypographyStyles.Body, null);
        text.text = value; text.fontSize = size; text.color = color;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal; text.raycastTarget = false;
        var tag = rt.GetComponent<TypeRoleTag>();
        if (tag == null) tag = rt.gameObject.AddComponent<TypeRoleTag>();
        tag.styleId = TypographyStyles.Body;
        return text;
    }

    private static void TextArea(TextMeshProUGUI text, float left, float right, float height, float top, float size)
    {
        TopArea(text.rectTransform, left, right, height, top);
        text.fontSize = size; text.textWrappingMode = TextWrappingModes.Normal;
    }

    private static void TopArea(RectTransform rt, float left, float right, float height, float top)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(left, -top - height); rt.offsetMax = new Vector2(-right, -top);
    }

    private static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = min; rt.offsetMax = max;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot; rt.anchoredPosition = position; rt.sizeDelta = size;
    }

    private static void Ref(SerializedObject so, string field, Object value)
        => so.FindProperty(field).objectReferenceValue = value;
}
#endif
