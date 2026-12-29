#if UNITY_EDITOR
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Одноразовый перевод префабов и сцены на плашки. После применения удаляется.</summary>
public static class PosterStyleMigration
{
    private const string Poster = "title";     // Montserrat Black Italic
    private const string Label = "scoreText";  // Montserrat Bold
    private const float Slope = 6.08f, Tilt = 3.2f;
    private static readonly Color Shade = new Color(0f, 0f, 0f, 0.78f);
    private static Sprite[] _icons;

    [MenuItem("AstroDrift/Apply Poster Style")]
    public static void Apply()
    {
        _icons = AssetDatabase.LoadAllAssetsAtPath("Assets/New UI/sheet_white2x.png").OfType<Sprite>().ToArray();
        const string p = "Assets/Prefabs/";
        Edit(p + "Menu/MenuButton.prefab", MenuButton);
        Edit(p + "Menu/MenuButton_Settings.prefab", MenuButton);
        Edit(p + "Menu/MenuButton_Upgrade.prefab", MenuButton);
        Edit(p + "Menu/MenuButton_Shop.prefab", ShopButton);
        Edit(p + "Menu/MenuLogo.prefab", Logo);
        Edit(p + "Menu/LevelCard.prefab", LevelCard);
        Edit(p + "Menu/ResetConfirmation.prefab", ResetWindow);
        Edit(p + "Menu/StartPanel.prefab", StartPanel);
        Edit(p + "Menu/SettingsPanel.prefab", Settings);
        Edit(p + "LevelUp/UpgradeCard.prefab", r => PerkCard(r, false));
        Edit(p + "LevelUp/UpgradeCard_New.prefab", r => PerkCard(r, true));
        Edit(p + "LevelUp/Btn_Reroll.prefab", Reroll);
        Edit(p + "LevelUp/Btn_Reroll_No_Ad Variant.prefab", Reroll);
        Edit(p + "LevelUp/LevelUpPanel.prefab", LevelUp);
        Edit(p + "Death/DeathPanel.prefab", Death);
        Edit(p + "UI/ScoreHudPanel.prefab", Hud);
        Edit(p + "Upgrade/UpgradeCard.prefab", RewardCard);
        Edit(p + "Upgrade/UpgradePanel.prefab", UpgradePanel);
        AssetDatabase.SaveAssets();
        SceneObjects();
        Debug.Log("PosterStyleMigration: готово");
    }

    // ——— Меню ———

    private static void MenuButton(GameObject r)
    {
        Place(r, .5f, .5f, .5f, .5f, 0, 0, 310, 190);
        Plate(r, Palette.Slab, 36);
        Place(Node(r, "Icon"), .5f, 1, .5f, 1, 0, -28, 64, 64);
        var label = Node(r, "Label");
        Stretch(label, 26, 22, 26, 104);
        Text(label, Label, 32, 20, Color.white, TextAlignmentOptions.Center, false);
    }

    private static void ShopButton(GameObject r)
    {
        MenuButton(r);
        Node(r, "Icon").GetComponent<Image>().color = new Color(1f, 1f, 1f, .4f);
        var label = Node(r, "Label");
        Stretch(label, 26, 48, 26, 100);
        label.GetComponent<TextMeshProUGUI>().color = Palette.SecondaryText;
        var overlay = Node(r, "ComingSoonOverlay");
        if (overlay.TryGetComponent<Image>(out var img)) img.color = Color.clear;
        var soon = Node(overlay, "Label");
        Stretch(soon, 26, 14, 40, 140);
        Text(soon, Label, 24, 18, Palette.SecondaryText, TextAlignmentOptions.Center, false);
    }

    private static void Logo(GameObject r)
    {
        Place(r, .5f, 1, .5f, 1, 0, -100, 710, 282);
        r.GetComponent<Image>().color = Palette.Ink;
    }

    private static void LevelCard(GameObject r)
    {
        Place(r, .5f, .5f, .5f, .5f, 0, 0, 800, 140);
        Plate(r, Palette.Slab, 28);
        var label = Node(r, "LevelLabel");
        Place(label, 0, 1, 0, 1, 56, -20, 520, 46);
        Text(label, Label, 36, 22, Color.white, TextAlignmentOptions.Left, false);
        var plate = Child(r, "LevelPlate");
        Place(plate, 1, .5f, 1, .5f, 0, 0, 180, 140);
        Plate(plate, Palette.XpBar, 28);
        plate.transform.SetSiblingIndex(0);
        var value = Node(r, "LevelValue");
        Place(value, 1, .5f, 1, .5f, -14, 0, 152, 120);
        Text(value, Poster, 84, 40, Palette.Ink, TextAlignmentOptions.Center, false);
        var bottom = Node(r, "Bottom");
        Stretch(bottom, 0, 0, 0, 0);
        var bar = Node(bottom, "ProgressRoot");
        Place(bar, 0, 0, 0, 0, 46, 30, 540, 24);
        foreach (var mask in bar.GetComponents<Mask>()) Object.DestroyImmediate(mask);
        Plate(bar, Palette.Track, 5);
        Fill(Node(bar, "Fill"), Palette.XpBar, 5);
        var fb = Node(r, "RunFeedback");
        // Над карточкой стоит рекорд: прирост XP показываем внутри, справа от подписи нет места — под карточкой.
        var gain = Node(fb, "RunXpGain");
        Place(gain, 0, 0, 0, 1, 56, -10, 330, 50);
        Text(gain, Poster, 40, 24, Palette.XpBar, TextAlignmentOptions.Left, false);
        var msg = Node(fb, "RunLevelMessage");
        Place(msg, 1, 0, 1, 1, -28, -10, 400, 50);
        Text(msg, Label, 32, 20, Palette.XpBar, TextAlignmentOptions.Right, false);
    }

    private static void StartPanel(GameObject r)
    {
        Fit(r, 1920);
        Stretch(Node(r, "Btn_TapToPlay"), 0, 0, 0, 0);
        var band = Band(r, Palette.Gold, 500);
        band.transform.SetSiblingIndex(1); // над зоной тапа, под логотипом
        Logo(Node(r, "MenuLogo"));
        var best = Node(r, "StartBest");
        Place(best, .5f, 1, .5f, 1, 0, -516, 600, 42);
        Text(best, Label, 32, 20, Palette.SecondaryText, TextAlignmentOptions.Center, false);
        var value = Node(r, "StartBestValue");
        Place(value, .5f, 1, .5f, 1, 0, -554, 800, 108);
        Text(value, Poster, 96, 48, Color.white, TextAlignmentOptions.Center, false);
        Place(Node(r, "LevelCard"), .5f, .5f, .5f, .5f, 0, 200, 800, 140);

        var row = Node(r, "Menu Buttons");
        Place(row, .5f, 0, .5f, 0, 0, 140, 980, 190);
        row.GetComponent<HorizontalLayoutGroup>().spacing = 20f;
        foreach (var n in new[] { "MenuButton_Settings", "MenuButton_Upgrade", "MenuButton_Shop" })
            ((RectTransform)Node(row, n).transform).sizeDelta = new Vector2(310, 190);

        var shield = Node(r, "Btn_StartShield");
        Place(shield, .5f, .5f, .5f, .5f, 0, -215, 620, 116);
        Plate(shield, Palette.PickupShield, 23);
        var st = Node(shield, "ShieldText");
        Stretch(st, 40, 50, 40, 12);
        Text(st, Poster, 42, 24, Palette.Ink, TextAlignmentOptions.Center, false);
        var sc = Node(shield, "ShieldCaption");
        Stretch(sc, 40, 14, 40, 66);
        Text(sc, Label, 24, 16, Palette.Ink, TextAlignmentOptions.Center, false);

        var plate = Child(r, "CtaPlate");
        Place(plate, .5f, 0, .5f, 0, 0, 510, 760, 150);
        Plate(plate, Palette.Gold, 30);
        plate.transform.SetSiblingIndex(band.transform.GetSiblingIndex() + 1);
        var cta = Find(r, "CtaText");
        cta.transform.SetParent(plate.transform, false);
        Stretch(cta, 40, 0, 40, 0);
        Text(cta, Poster, 72, 40, Palette.Ink, TextAlignmentOptions.Center, false);
    }

    // ——— Настройки ———

    private static void Settings(GameObject r)
    {
        Fit(r, 1640);
        var band = Band(r, Color.white, 500);
        var title = Find(r, "SettingsTitle");
        title.transform.SetParent(band.transform, false);
        Title(title, 150, 952);
        var box = Node(r, "SettingsBox");
        Place(box, .5f, .5f, .5f, .5f, 0, -130, 900, 720);
        Clear(box);
        Row(Node(box, "SfxRow"), "SfxValue", "SfxSlider", 25);
        Row(Node(box, "MusicRow"), "MusicValue", "MusicSlider", 245);
        var reset = Node(box, "Btn_Reset");
        Place(reset, .5f, 1, .5f, 1, 0, -540, 900, 170);
        Plate(reset, Palette.Slab, 34);
        Icon(reset, 147, Color.white, 34);
        Pair(Node(reset, "ResetText"), Node(reset, "ResetSubText"), 34, 46, 28, Palette.PosterRed, Palette.CardDescText);
        Back(Node(r, "Btn_Back"), "BackText");
        var so = new SerializedObject(r.GetComponent<SettingsScreen>());
        so.FindProperty("cascadeTitle").objectReferenceValue = band.transform;
        so.FindProperty("cascadeIcon").objectReferenceValue = null;
        so.FindProperty("keepVisibleName").stringValue = "";
        so.ApplyModifiedPropertiesWithoutUndo();
        var confirm = r.GetComponentInChildren<ResetConfirmation>(true).transform;
        confirm.SetAsLastSibling();
    }

    private static void Row(GameObject row, string valueName, string sliderName, float y)
    {
        Place(row, .5f, 1, .5f, 1, 0, -y, 880, 150);
        Place(Node(row, "Icon"), 0, 1, 0, 1, 0, 0, 64, 64);
        var label = Node(row, "Label");
        Place(label, 0, 1, 0, 1, 90, 0, 560, 64);
        Text(label, Poster, 44, 26, Color.white, TextAlignmentOptions.Left, false);
        var value = Node(row, valueName);
        Place(value, 1, 1, 1, 1, 0, 0, 200, 64);
        Text(value, Poster, 44, 26, Palette.Gold, TextAlignmentOptions.Right, false);
        var slider = Node(row, sliderName);
        Place(slider, .5f, 0, .5f, 0, 0, 0, 880, 84);
        var bg = Node(slider, "Background");
        Stretch(bg, 0, 24, 0, 24);
        Plate(bg, Palette.Track, 7);
        var area = Node(slider, "Fill Area");
        Stretch(area, 0, 24, 0, 24);
        var fill = Node(area, "Fill");
        ((RectTransform)fill.transform).sizeDelta = Vector2.zero;
        Plate(fill, Palette.Gold, 7);
        var handles = Node(slider, "Handle Slide Area");
        Stretch(handles, 26, 8, 26, 8);
        var handle = Node(handles, "Handle");
        ((RectTransform)handle.transform).sizeDelta = new Vector2(52, 0);
        Plate(handle, Color.white, 14);
    }

    private static void ResetWindow(GameObject r)
    {
        r.GetComponent<Image>().color = new Color(0f, 0f, 0f, .85f);
        var w = Node(r, "Window");
        Place(w, .5f, .5f, .5f, .5f, 0, 0, 900, 600);
        Plate(w, Palette.Slab, 0);
        var head = Child(w, "Head");
        Anchor(head, 0, 1, 1, 1, .5f, 1);
        ((RectTransform)head.transform).anchoredPosition = Vector2.zero;
        ((RectTransform)head.transform).sizeDelta = new Vector2(0, 250);
        Plate(head, Palette.PosterRed, 0, 0, Slope);
        head.transform.SetSiblingIndex(0);
        var title = Node(w, "Title");
        Place(title, 0, 1, 0, .5f, 50, -90, 800, 130);
        Text(title, Poster, 84, 44, Palette.Ink, TextAlignmentOptions.Left, false);
        title.transform.localRotation = Quaternion.Euler(0, 0, Tilt);
        var msg = Node(w, "Message");
        Place(msg, .5f, 1, .5f, 1, 0, -250, 800, 140);
        Text(msg, Label, 36, 24, Palette.CardDescText, TextAlignmentOptions.Center, true);
        Choice(Node(w, "Btn_Yes"), -210, Palette.PosterRed);
        Choice(Node(w, "Btn_No"), 210, Color.white);
    }

    private static void Choice(GameObject b, float x, Color c)
    {
        Place(b, .5f, 0, .5f, 0, x, 40, 400, 130);
        Plate(b, c, 26);
        var label = Node(b, "Label");
        Stretch(label, 26, 0, 26, 0);
        Text(label, Poster, 56, 30, Palette.Ink, TextAlignmentOptions.Center, false);
    }

    // ——— Выбор модуля ———

    private static void PerkCard(GameObject r, bool isNew)
    {
        Place(r, .5f, .5f, .5f, .5f, 0, 0, 960, 250);
        Plate(r, Palette.Slab, 0);
        var plate = Child(r, "IconPlate");
        Anchor(plate, 0, 0, 0, 1, 0, .5f);
        ((RectTransform)plate.transform).anchoredPosition = Vector2.zero;
        ((RectTransform)plate.transform).sizeDelta = new Vector2(290, 0);
        Plate(plate, isNew ? Palette.XpBar : Palette.SlabMuted, 0, 50);
        plate.transform.SetSiblingIndex(0);
        Place(Node(r, "Icon"), 0, .5f, .5f, .5f, 126, 0, 200, 200);
        var title = Node(r, "Title");
        Stretch(title, 316, 112, 28, isNew ? 44 : 28);
        Text(title, Poster, 46, 28, Color.white, TextAlignmentOptions.BottomLeft, true);
        var desc = Node(r, "Description");
        Stretch(desc, 316, 26, 28, 146);
        Text(desc, Label, 34, 24, Palette.CardDescText, TextAlignmentOptions.TopLeft, true);
        if (!isNew) return;
        var badge = Node(r, "NewBadge");
        // Плашка лежит под надписью: сам бейдж остаётся текстом с прежней локализацией.
        var bp = Child(r, "NewBadgePlate");
        Place(bp, 1, 1, 1, .5f, -20, -2, 190, 50);
        Plate(bp, Palette.XpBar, 10);
        badge.transform.SetAsLastSibling();
        Place(badge, 1, 1, 1, .5f, -30, -2, 170, 50);
        Text(badge, Label, 28, 18, Palette.Ink, TextAlignmentOptions.Center, false);
    }

    private static void Reroll(GameObject r)
    {
        Place(r, .5f, .5f, .5f, .5f, 0, -690, 760, 150);
        Plate(r, Palette.Slab, 30);
        Icon(r, 54, Color.white, 30);
        Pair(Node(r, "RerollText"), Node(r, "RerollCaption"), 30, 44, 28, Color.white, Palette.CardDescText);
    }

    private static void LevelUp(GameObject r)
    {
        Fit(r, 1640);
        r.GetComponent<Image>().color = Shade;
        Remove(r, "Star");
        Band(r, Palette.XpBar, 500).transform.SetSiblingIndex(0);
        var title = Node(r, "LevelUpTitle");
        Title(title, 140, 952);
        Subtitle(Node(r, "LevelUpChoose"));
        Place(Node(r, "CardsRoot"), .5f, .5f, .5f, .5f, 0, -140, 960, 810);
        Place(Node(r, "Btn_Reroll"), .5f, .5f, .5f, .5f, 0, -690, 760, 150);
    }

    // ——— Смерть ———

    private static void Death(GameObject r)
    {
        Fit(r, 1640);
        var scrim = Node(r, "DeathScrim");
        Stretch(scrim, 0, 0, 0, 0);
        scrim.GetComponent<Image>().color = Shade;
        Band(r, Palette.PosterRed, 500).transform.SetSiblingIndex(1);
        var skull = Node(r, "DeathSkull");
        Place(skull, 1, 1, 1, 1, -50, -80, 210, 210);
        skull.GetComponent<Image>().color = Palette.Ink;
        Title(Node(r, "DeathTitle"), 170, 720);
        Subtitle(Node(r, "DeathSubtitle"));

        var panel = Node(r, "DeathScorePanel");
        Place(panel, .5f, .5f, .5f, .5f, 0, 67, 960, 396);
        Clear(panel);
        Line(Node(panel, "DeathRunLabel"), Label, 0, 50, 38, Palette.SecondaryText);
        Line(Node(panel, "DeathScore"), Poster, 48, 216, 210, Color.white);
        Line(Node(panel, "DeathBestLabel"), Label, 276, 40, 34, Palette.SecondaryText);
        Line(Node(panel, "DeathBest"), Poster, 314, 82, 72, Color.white);

        var cont = Node(r, "Btn_Continue");
        Place(cont, .5f, .5f, .5f, .5f, 0, -315, 900, 200);
        Plate(cont, Palette.Gold, 40);
        Icon(cont, 143, Palette.Ink, 40);
        Pair(Node(cont, "ContinueText"), Node(cont, "ContinueCaption"), 40, 46, 28, Palette.Ink, Palette.Ink, 14);
        var bar = Node(cont, "ContinueTimerBg");
        Place(bar, .5f, 0, .5f, 0, -8, 18, 800, 14);
        Plate(bar, new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, .25f), 3);
        Fill(Node(bar, "ContinueTimerFill"), Palette.Ink, 3);
        Wide(Node(r, "Btn_Retry"), "RetryText", -525, 160, Color.white, 37, 64);
        Wide(Node(r, "Btn_Home"), "HomeText", -700, 130, Palette.Slab, 136, 48);
    }

    private static void Line(GameObject go, string style, float y, float h, float size, Color c)
    {
        Place(go, .5f, 1, .5f, 1, 0, -y, 960, h);
        Text(go, style, size, size * .4f, c, TextAlignmentOptions.Center, false);
    }

    // ——— HUD ———

    private static void Hud(GameObject r)
    {
        foreach (var c in r.GetComponents<Image>()) Object.DestroyImmediate(c);
        ((RectTransform)r.transform).sizeDelta = new Vector2(1080, 200);
        ((RectTransform)r.transform).anchoredPosition = Vector2.zero;
        var fill = Node(r, "CardFill");
        Stretch(fill, 0, 0, 0, -300); // заход под вырез экрана
        Plate(fill, new Color(.02f, .02f, .02f, .86f), 0, 0, Tilt);
        var score = Node(r, "Score");
        Stretch(score, 220, 50, 190, 24);
        Text(score, Poster, 104, 40, Color.white, TextAlignmentOptions.Center, false);

        var mult = Node(r, "Multiplier");
        foreach (var c in mult.GetComponents<MonoBehaviour>()) Object.DestroyImmediate(c);
        Place(mult, 0, 1, 0, 1, 40, -40, 150, 102);
        var slab = Child(mult, "Slab");
        Place(slab, 0, 1, 0, 1, 0, 0, 150, 84);
        Plate(slab, Palette.Slab, 17);
        slab.transform.SetSiblingIndex(0);
        var mt = Node(mult, "MultiplierText");
        Place(mt, 0, 1, 0, 1, 0, 0, 150, 84);
        Text(mt, Poster, 58, 30, Color.white, TextAlignmentOptions.Center, false);
        var track = Child(mult, "ComboTrack");
        Place(track, 0, 0, 0, 0, 0, 0, 150, 10);
        Plate(track, Palette.Track, 2);
        var timer = Child(track, "ComboFill");
        Stretch(timer, 0, 0, 0, 0);
        Plate(timer, Color.white, 2);

        // Прогресс до модуля идёт по нижнему краю панели, под тем же углом.
        var bar = Node(r, "PerkProgress");
        Anchor(bar, 0, 0, 1, 0, .5f, 1);
        ((RectTransform)bar.transform).anchoredPosition = Vector2.zero;
        ((RectTransform)bar.transform).sizeDelta = new Vector2(0, 12);
        Remove(bar, "ProgressGlow");
        var pt = Node(bar, "ProgressTrack");
        Stretch(pt, 0, 0, 0, 0);
        Plate(pt, Palette.Track, 0, 0, Tilt, Tilt);
        var pf = Node(bar, "ProgressFill");
        Plate(pf, Palette.XpBar, 0, 0, Tilt, Tilt);
        ((RectTransform)pf.transform).offsetMin = ((RectTransform)pf.transform).offsetMax = Vector2.zero;
        Remove(r, "RewardStar");

        var pause = Node(r, "Btn_Pause");
        Place(pause, 1, 1, 1, 1, -40, -40, 130, 84);
        Plate(pause, Palette.Slab, 17);
        pause.GetComponent<Image>().raycastPadding = new Vector4(-30, -30, -40, -40);
        Remove(pause, "Text");
        for (int i = 0; i < 2; i++)
        {
            var bit = Child(pause, "Bar" + i);
            Place(bit, .5f, .5f, .5f, .5f, i == 0 ? -15 : 15, 0, 24, 44);
            Plate(bit, Color.white, 8);
        }

        var so = new SerializedObject(r.GetComponent<ScoreHudPanelView>());
        so.FindProperty("multiplierSlab").objectReferenceValue = slab.GetComponent<Image>();
        so.FindProperty("comboTimerFill").objectReferenceValue = timer.GetComponent<Image>();
        so.FindProperty("multiplierRoot").objectReferenceValue = mult.transform;
        so.FindProperty("tierColors").GetArrayElementAtIndex(1).colorValue = Palette.XpBar;
        so.ApplyModifiedPropertiesWithoutUndo();
        var layout = new SerializedObject(r.GetComponent<HudResponsiveLayout>());
        layout.FindProperty("maxWidth").floatValue = 1200f;
        layout.ApplyModifiedPropertiesWithoutUndo();
    }

    // ——— Прокачка ———

    private static void RewardCard(GameObject r)
    {
        ((RectTransform)r.transform).sizeDelta = new Vector2(788, 220);
        Plate(r, Palette.Slab, 0);
        var le = r.GetComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 220f;
        var so = new SerializedObject(r.GetComponent<UpgradeCardUI>());
        so.FindProperty("minimumHeight").floatValue = 220f;
        so.ApplyModifiedPropertiesWithoutUndo();
        var bg = Node(r, "IconBg");
        Anchor(bg, 0, 0, 0, 1, 0, .5f);
        ((RectTransform)bg.transform).anchoredPosition = Vector2.zero;
        ((RectTransform)bg.transform).sizeDelta = new Vector2(180, 0);
        Plate(bg, Palette.XpBar, 0, 44);
        Place(Node(bg, "Icon"), 0, .5f, .5f, .5f, 76, 0, 128, 128);
        Margins(Node(r, "Name"), 204, 24);
        Text(Node(r, "Name"), Poster, 36, 36, Color.white, TextAlignmentOptions.TopLeft, true);
        Margins(Node(r, "Description"), 204, 24);
        Text(Node(r, "Description"), Label, 28, 28, Palette.CardDescText, TextAlignmentOptions.TopLeft, true);
        var status = Node(r, "Status");
        Margins(status, 204, 24);
        var st = Node(status, "StatusText");
        Text(st, Label, 24, 24, Palette.XpBar, TextAlignmentOptions.BottomRight, true);
    }

    private static void UpgradePanel(GameObject r)
    {
        r.GetComponent<Image>().color = new Color(.02f, .02f, .02f, 1f);
        var band = Child(r, "PosterBand");
        Plate(band, Palette.XpBar, 0, 0, Slope, 0, 110);
        band.transform.SetSiblingIndex(0);
        var f = Node(r, "ResponsiveLayout");
        var h = Node(f, "Header");
        Text(h, Poster, 140, 60, Palette.Ink, TextAlignmentOptions.Left, false);
        h.transform.localRotation = Quaternion.Euler(0, 0, Tilt);
        var s = Node(f, "ProgressSummary");
        s.GetComponent<Image>().color = Palette.Slab;
        Remove(s, "Accent");
        Restyle(s, "PilotLevel", Poster, 44, Color.white);
        Restyle(s, "Xp", Label, 30, Palette.XpBar);
        Restyle(s, "Remaining", Label, 30, Palette.SecondaryText);
        Restyle(s, "NextReward", Label, 32, Color.white);
        Restyle(s, "Hint", Label, 26, Palette.SecondaryText);
        var bar = Node(s, "ProgressBar");
        Plate(bar, Palette.Track, 4);
        Fill(Node(bar, "Fill"), Palette.XpBar, 4);
        Restyle(f, "RewardsLabel", Label, 30, Palette.SecondaryText);
        var back = Node(f, "Btn_Back");
        Plate(back, Color.white, 26);
        Icon(back, 96, Palette.Ink, 26);
        var bt = Node(back, "Text");
        Stretch(bt, 130, 0, 40, 0);
        Text(bt, Poster, 48, 28, Palette.Ink, TextAlignmentOptions.Left, false);
        var so = new SerializedObject(r.GetComponent<UpgradeResponsiveLayout>());
        so.FindProperty("band").objectReferenceValue = band.transform;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Restyle(GameObject parent, string name, string style, float size, Color c)
    {
        var tmp = Node(parent, name).GetComponent<TextMeshProUGUI>();
        Text(tmp.gameObject, style, size, size, c, tmp.alignment, true);
    }

    // ——— Сцена ———

    private static void SceneObjects()
    {
        var ui = Object.FindFirstObjectByType<GameUI>(FindObjectsInactive.Include);
        if (ui == null) { Debug.LogError("PosterStyleMigration: откройте Assets/Scenes/Game.unity"); return; }
        var so = new SerializedObject(ui);
        var start = (GameObject)so.FindProperty("startPanel").objectReferenceValue;
        so.FindProperty("startBand").objectReferenceValue = Node(start, "PosterBand").transform;
        so.FindProperty("ctaRoot").objectReferenceValue = Node(start, "CtaPlate").transform;
        so.ApplyModifiedPropertiesWithoutUndo();

        var pause = (GameObject)so.FindProperty("pausePanel").objectReferenceValue;
        Fit(pause, 1640);
        Stretch(pause, 0, 0, 0, 0);
        pause.GetComponent<Image>().color = Shade;
        Remove(pause, "SepLine");
        Band(pause, Color.white, 500).transform.SetSiblingIndex(0);
        Title(Node(pause, "PauseTitle"), 190, 952);
        Wide(Node(pause, "Btn_Resume"), "Text", -120, 170, Palette.Gold, 37, 64);
        Wide(Node(pause, "Btn_Home"), "Text", -305, 140, Palette.Slab, 136, 48);
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        EditorSceneManager.SaveScene(ui.gameObject.scene);
    }

    // ——— Кирпичики ———

    private static void Edit(string path, Action<GameObject> style)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try { style(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
        catch (Exception e) { Debug.LogError("PosterStyleMigration: " + path + "\n" + e); throw; }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static GameObject Find(GameObject root, string name)
    {
        var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
        if (t == null) throw new Exception("нет ноды " + name + " в " + root.name);
        return t.gameObject;
    }

    private static GameObject Node(GameObject parent, string name)
    {
        var t = parent.transform.Find(name);
        if (t == null) throw new Exception("нет ноды " + name + " в " + parent.name);
        return t.gameObject;
    }

    private static GameObject Child(GameObject parent, string name)
    {
        var t = parent.transform.Find(name);
        if (t != null) return t.gameObject;
        var go = new GameObject(name, typeof(RectTransform)) { layer = parent.layer };
        go.transform.SetParent(parent.transform, false);
        return go;
    }

    private static void Remove(GameObject parent, string name)
    {
        var t = parent.transform.Find(name);
        if (t != null) Object.DestroyImmediate(t.gameObject);
    }

    private static void Anchor(GameObject go, float x0, float y0, float x1, float y1, float px, float py)
    {
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1); rt.pivot = new Vector2(px, py);
    }

    private static void Place(GameObject go, float ax, float ay, float px, float py, float x, float y, float w, float h)
    {
        Anchor(go, ax, ay, ax, ay, px, py);
        var rt = (RectTransform)go.transform;
        rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
    }

    private static void Stretch(GameObject go, float l, float b, float r, float t)
    {
        Anchor(go, 0, 0, 1, 1, .5f, .5f);
        var rt = (RectTransform)go.transform;
        rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
    }

    private static void Margins(GameObject go, float l, float r)
    {
        var rt = (RectTransform)go.transform;
        rt.offsetMin = new Vector2(l, rt.offsetMin.y); rt.offsetMax = new Vector2(-r, rt.offsetMax.y);
    }

    private static void Fit(GameObject go, float height)
    {
        if (!go.TryGetComponent<PosterFit>(out var fit)) fit = go.AddComponent<PosterFit>();
        var so = new SerializedObject(fit);
        so.FindProperty("minHeight").floatValue = height;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Image Flat(GameObject go, Color c)
    {
        bool added = !go.TryGetComponent<Image>(out var img);
        if (added) { img = go.AddComponent<Image>(); img.raycastTarget = false; }
        img.sprite = null; img.type = Image.Type.Simple; img.color = c; img.preserveAspect = false;
        return img;
    }

    private static void Clear(GameObject go) => Flat(go, Color.clear);

    private static void Plate(GameObject go, Color c, float lean) => Plate(go, c, lean, lean);

    private static void Plate(GameObject go, Color c, float left, float right, float bottom = 0, float top = 0, float limit = 0)
    {
        Flat(go, c);
        if (!go.TryGetComponent<SlantShape>(out var s)) s = go.AddComponent<SlantShape>();
        s.Set(left, right, bottom, top, limit);
        EditorUtility.SetDirty(s);
    }

    /// <summary>Заливка UiProgressBar: Filled работает только со спрайтом, поэтому он остаётся.</summary>
    private static void Fill(GameObject go, Color c, float lean)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/New UI/Generated/RoundedBar.png");
        Plate(go, c, lean);
        var img = go.GetComponent<Image>();
        img.sprite = sprite; img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal; img.fillOrigin = 0; img.fillAmount = .4f;
    }

    private static GameObject Band(GameObject parent, Color c, float height)
    {
        var band = Child(parent, "PosterBand");
        Anchor(band, 0, 1, 1, 1, .5f, 1);
        var rt = (RectTransform)band.transform;
        rt.offsetMin = new Vector2(0, -height); rt.offsetMax = new Vector2(0, 200); // запас на выезд сверху
        Plate(band, c, 0, 0, Slope, 0, 240);
        return band;
    }

    private static void Text(GameObject go, string style, float size, float min, Color c, TextAlignmentOptions align, bool wrap)
    {
        var t = go.GetComponent<TextMeshProUGUI>();
        if (!go.TryGetComponent<TypeRoleTag>(out var tag)) tag = go.AddComponent<TypeRoleTag>();
        tag.styleId = style;
        t.font = Typography.Config.ResolveFont(style, null);
        t.fontStyle = FontStyles.Normal;
        t.fontSize = size; t.fontSizeMax = size; t.fontSizeMin = min; t.enableAutoSizing = min < size;
        t.characterSpacing = style == Poster ? -3.5f : 0f;
        t.lineSpacing = style == Poster ? -26f : 0f;
        t.color = c; t.alignment = align; t.margin = Vector4.zero; t.raycastTarget = false;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        EditorUtility.SetDirty(t); EditorUtility.SetDirty(tag);
    }

    private static void Title(GameObject go, float size, float width)
    {
        Place(go, 0, 1, 0, .5f, 64, -220, width, 280);
        Text(go, Poster, size, 60, Palette.Ink, TextAlignmentOptions.Left, true);
        go.transform.localRotation = Quaternion.Euler(0, 0, Tilt);
    }

    private static void Subtitle(GameObject go)
    {
        Place(go, 0, 1, 0, .5f, 64, -390, 640, 50);
        Text(go, Label, 38, 24, Palette.Ink, TextAlignmentOptions.Left, false);
        go.transform.localRotation = Quaternion.Euler(0, 0, Tilt);
    }

    private static void Icon(GameObject button, int index, Color c, float lean)
    {
        var icon = Child(button, "Icon");
        Place(icon, 0, .5f, 0, .5f, lean + 36, 0, 64, 64);
        var img = Flat(icon, c);
        img.sprite = _icons.First(s => s.name == "sheet_white2x_" + index);
        img.preserveAspect = true;
    }

    /// <summary>Заголовок и подпись кнопки справа от иконки.</summary>
    private static void Pair(GameObject main, GameObject caption, float lean, float size, float small, Color c, Color cc, float lift = 0)
    {
        Anchor(main, 0, .5f, 1, .5f, .5f, 0);
        var a = (RectTransform)main.transform;
        a.offsetMin = new Vector2(lean + 130, lift - 4); a.offsetMax = new Vector2(-lean - 20, lift + 56);
        Text(main, Poster, size, 24, c, TextAlignmentOptions.Left, false);
        Anchor(caption, 0, .5f, 1, .5f, .5f, 1);
        var b = (RectTransform)caption.transform;
        b.offsetMin = new Vector2(lean + 130, lift - 46); b.offsetMax = new Vector2(-lean - 20, lift - 6);
        Text(caption, Label, small, 18, cc, TextAlignmentOptions.Left, false);
    }

    private static void Wide(GameObject b, string label, float y, float h, Color c, int icon, float size)
    {
        float lean = h * .2f;
        Color text = c == Palette.Slab ? Color.white : Palette.Ink;
        Place(b, .5f, .5f, .5f, .5f, 0, y, 900, h);
        Plate(b, c, lean);
        Icon(b, icon, text, lean);
        var t = Node(b, label);
        Stretch(t, lean + 130, 0, lean + 20, 0);
        Text(t, Poster, size, 30, text, TextAlignmentOptions.Left, false);
    }

    private static void Back(GameObject b, string label)
    {
        Place(b, 0, 0, 0, 0, 64, 100, 420, 130);
        Plate(b, Color.white, 26);
        Icon(b, 96, Palette.Ink, 26);
        var t = Node(b, label);
        Stretch(t, 130, 0, 40, 0);
        Text(t, Poster, 48, 28, Palette.Ink, TextAlignmentOptions.Left, false);
    }
}
#endif
