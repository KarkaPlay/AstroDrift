#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Builds the reusable score HUD once, then only reconnects the scene instance.</summary>
public static class ScoreHudPanelBuilder
{
    private const string PrefabPath = "Assets/Prefabs/UI/ScoreHudPanel.prefab";
    private const string CardSpritePath = "Assets/New UI/Generated/ScoreHudCard9Slice.png";
    private const string BarSpritePath = "Assets/New UI/Generated/ScoreHudCapsule9Slice.png";
    private const string ButtonSpritePath = "Assets/New UI/Generated/ScoreHudCircle9Slice.png";

    [MenuItem("AstroDrift/Build Score HUD Prefab")]
    public static void BuildAndConnect()
    {
        EnsureFolder("Assets/Prefabs", "UI");
        EnsureFolder("Assets/New UI/Generated", null);
        EnsureSprite(CardSpritePath, 128, 128, 30f, new Vector4(30f, 30f, 30f, 30f));
        EnsureSprite(BarSpritePath, 128, 32, 16f, new Vector4(16f, 16f, 16f, 16f));
        EnsureSprite(ButtonSpritePath, 64, 64, 32f, new Vector4(32f, 32f, 32f, 32f));

        GameUI gameUI = Object.FindFirstObjectByType<GameUI>(FindObjectsInactive.Include);
        if (gameUI == null)
        {
            Debug.LogError("ScoreHudPanelBuilder: GameUI not found in the open scene.");
            return;
        }

        SerializedObject gameUiSerialized = new SerializedObject(gameUI);
        TextMeshProUGUI sourceScore = gameUiSerialized.FindProperty("scoreText")?.objectReferenceValue as TextMeshProUGUI;
        TMP_FontAsset font = sourceScore != null ? sourceScore.font : TMP_Settings.defaultFontAsset;
        Sprite cardSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardSpritePath);
        Sprite barSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BarSpritePath);
        Sprite buttonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ButtonSpritePath);
        if (cardSprite == null || barSprite == null || buttonSprite == null)
        {
            Debug.LogError("ScoreHudPanelBuilder: generated 9-slice sprites were not imported.");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            GameObject created = CreatePrefabHierarchy(font, cardSprite, barSprite, buttonSprite);
            prefab = PrefabUtility.SaveAsPrefabAsset(created, PrefabPath);
            Object.DestroyImmediate(created);
        }
        else if (IsHud004(prefab))
        {
            // The prefab is the user's editable source of truth. A normal rebuild only reconnects it.
        }
        else
        {
            prefab = MigrateExistingPrefab(cardSprite, barSprite, buttonSprite, font);
        }
        if (prefab == null)
        {
            Debug.LogError("ScoreHudPanelBuilder: failed to save " + PrefabPath);
            return;
        }

        ConnectToScene(gameUI, prefab);
    }

    private static void ConnectToScene(GameUI gameUI, GameObject prefab)
    {
        SerializedObject gameUi = new SerializedObject(gameUI);
        GameObject hudObject = gameUi.FindProperty("hudRoot")?.objectReferenceValue as GameObject;
        Transform hud = hudObject != null ? hudObject.transform : gameUI.transform.Find("Hud");
        if (hud == null)
        {
            Debug.LogError("ScoreHudPanelBuilder: could not find the existing Hud root.");
            return;
        }

        Transform safeArea = hud.Find("HudSafeArea");
        if (safeArea == null)
        {
            GameObject safeAreaObject = new GameObject("HudSafeArea", typeof(RectTransform), typeof(HudSafeAreaAnchor));
            RectTransform safeRect = safeAreaObject.GetComponent<RectTransform>();
            safeRect.SetParent(hud, false);
            safeRect.anchorMin = Vector2.zero;
            safeRect.anchorMax = Vector2.one;
            safeRect.offsetMin = safeRect.offsetMax = Vector2.zero;
            safeArea = safeRect;
        }

        Undo.RecordObject(gameUI, "Connect Score HUD Prefab");
        // Reconcile only ScoreHudPanel prefab instances inside this HUD container.
        ScoreHudPanelView[] existingViews = safeArea.GetComponentsInChildren<ScoreHudPanelView>(true);
        GameObject instance = null;
        foreach (ScoreHudPanelView existingView in existingViews)
        {
            if (existingView == null) continue;
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(existingView.gameObject);
            if (instance == null && source == prefab)
                instance = existingView.gameObject;
        }
        if (instance == null)
        {
            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, safeArea);
            instance.name = "ScoreHudPanel";
        }
        else if (instance.transform.parent != safeArea)
        {
            instance.transform.SetParent(safeArea, false);
        }
        // Keep the scene instance's own active flag on. The containing Hud starts
        // hidden, while GameUI toggles the panel itself during the real HUD transition.
        if (!instance.activeSelf) instance.SetActive(true);

        foreach (ScoreHudPanelView existingView in existingViews)
        {
            if (existingView == null || existingView.gameObject == instance) continue;
            if (PrefabUtility.GetCorrespondingObjectFromSource(existingView.gameObject) == prefab)
                Object.DestroyImmediate(existingView.gameObject);
        }

        ScoreHudPanelView view = instance.GetComponent<ScoreHudPanelView>();
        if (view == null)
        {
            Debug.LogError("ScoreHudPanelBuilder: saved prefab has no ScoreHudPanelView.");
            return;
        }

        // Remove only the legacy standalone button; the prefab owns the live button now.
        foreach (Transform child in safeArea)
        {
            if (child != instance.transform && child.name == "Btn_Pause")
                Object.DestroyImmediate(child.gameObject);
        }
        foreach (Transform child in hud)
        {
            if (child != safeArea && child.name == "Btn_Pause")
                Object.DestroyImmediate(child.gameObject);
        }

        // hudRoot is the canonical parent; GameUI may be attached elsewhere in the scene.
        Transform legacyScore = hud.Find("Score");
        if (legacyScore == null)
        {
            TextMeshProUGUI oldScore = gameUi.FindProperty("scoreText")?.objectReferenceValue as TextMeshProUGUI;
            if (oldScore != null && !oldScore.transform.IsChildOf(instance.transform))
                legacyScore = oldScore.transform.parent;
        }
        if (legacyScore != null && legacyScore != instance.transform && !legacyScore.IsChildOf(instance.transform))
        {
            Object.DestroyImmediate(legacyScore.gameObject);
            Debug.Log("ScoreHudPanelBuilder: removed the obsolete Hud/Score panel.");
        }

        // The old multiplier was a direct Hud child. The live multiplier is nested
        // in ScoreHudPanel; remove only that direct legacy node.
        Transform legacyCombo = hud.Find("ComboChip");
        if (legacyCombo != null && !legacyCombo.IsChildOf(instance.transform))
        {
            Object.DestroyImmediate(legacyCombo.gameObject);
            Debug.Log("ScoreHudPanelBuilder: removed the obsolete Hud/ComboChip text.");
        }

        gameUi = new SerializedObject(gameUI);
        gameUi.FindProperty("scoreHudPanel").objectReferenceValue = view;
        gameUi.FindProperty("scoreText").objectReferenceValue = view.ScoreText;
        gameUi.FindProperty("comboChip").objectReferenceValue = view.MultiplierText;
        gameUi.FindProperty("perkProgressBarFill").objectReferenceValue = view.ProgressFill;
        if (view.PauseButton != null)
        {
            gameUi.FindProperty("pauseBtn").objectReferenceValue = view.PauseButton.gameObject;
            gameUi.FindProperty("pauseToggleBtn").objectReferenceValue = view.PauseButton;
        }
        gameUi.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("Score HUD prefab built and connected: " + PrefabPath);
    }

    private static GameObject MigrateExistingPrefab(Sprite cardSprite, Sprite barSprite, Sprite buttonSprite, TMP_FontAsset font)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            RectTransform rootRect = contents.transform as RectTransform;
            HudResponsiveLayout responsive = contents.GetComponent<HudResponsiveLayout>();
            bool newResponsive = responsive == null;
            if (newResponsive) responsive = contents.AddComponent<HudResponsiveLayout>();
            if (newResponsive)
            {
                SerializedObject layout = new SerializedObject(responsive);
                layout.FindProperty("maxWidth").floatValue = 960f;
                layout.FindProperty("portraitHeight").floatValue = 170f;
                layout.FindProperty("landscapeHeight").floatValue = 128f;
                layout.FindProperty("sideMargin").floatValue = 18f;
                layout.FindProperty("topOffset").floatValue = 20f;
                layout.ApplyModifiedPropertiesWithoutUndo();
            }
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 1f);
            rootRect.pivot = new Vector2(0.5f, 1f);
            rootRect.anchoredPosition = new Vector2(0f, -20f);
            rootRect.sizeDelta = new Vector2(960f, 170f);

            HudRoundedPanelGraphic oldPanel = contents.GetComponent<HudRoundedPanelGraphic>();
            Color fillColor = oldPanel != null ? oldPanel.fillColor : new Color(0.012f, 0.026f, 0.037f, 0.88f);
            Color borderColor = oldPanel != null ? oldPanel.borderColor : new Color(0.24f, 0.34f, 0.39f, 0.62f);
            if (oldPanel != null) Object.DestroyImmediate(oldPanel, true);
            Image cardBorder = contents.GetComponent<Image>();
            if (cardBorder == null) cardBorder = contents.AddComponent<Image>();
            cardBorder.sprite = cardSprite;
            cardBorder.type = Image.Type.Sliced;
            cardBorder.color = borderColor;
            cardBorder.raycastTarget = false;
            Transform fillNode = contents.transform.Find("CardFill");
            if (fillNode == null)
            {
                RectTransform fillRect = CreateRect("CardFill", contents.transform, Vector2.zero, Vector2.one);
                fillRect.SetAsFirstSibling();
                fillNode = fillRect;
            }
            Image cardFill = fillNode.GetComponent<Image>();
            if (cardFill == null) cardFill = fillNode.gameObject.AddComponent<Image>();
            cardFill.sprite = cardSprite;
            cardFill.type = Image.Type.Sliced;
            cardFill.color = fillColor;
            cardFill.raycastTarget = false;
            RectTransform cardFillRect = fillNode as RectTransform;
            cardFillRect.anchorMin = Vector2.zero;
            cardFillRect.anchorMax = Vector2.one;
            cardFillRect.offsetMin = new Vector2(1.5f, 1.5f);
            cardFillRect.offsetMax = new Vector2(-1.5f, -1.5f);

            TextMeshProUGUI score = contents.transform.Find("Score")?.GetComponent<TextMeshProUGUI>();
            if (score != null)
            {
                SetAnchors(score.rectTransform, new Vector2(0.25f, 0.34f), new Vector2(0.75f, 0.90f));
                score.alignment = TextAlignmentOptions.Center;
                score.enableAutoSizing = true;
                score.fontSizeMin = 36f;
                score.fontSizeMax = 96f;
            }

            Transform multiplierNode = contents.transform.Find("Multiplier");
            RectTransform multiplierRect = multiplierNode as RectTransform;
            if (multiplierRect != null)
            {
                SetAnchors(multiplierRect, new Vector2(0.045f, 0.39f), new Vector2(0.235f, 0.88f));
                HudRingGraphic ring = multiplierNode.GetComponent<HudRingGraphic>();
                if (ring != null)
                {
                    ring.thickness = 6.5f;
                    ring.raycastTarget = false;
                }
                TextMeshProUGUI multiplier = multiplierNode.Find("MultiplierText")?.GetComponent<TextMeshProUGUI>();
                if (multiplier != null)
                {
                    SetAnchors(multiplier.rectTransform, Vector2.zero, Vector2.one);
                    multiplier.alignment = TextAlignmentOptions.Center;
                    multiplier.enableAutoSizing = true;
                    multiplier.fontSizeMin = 22f;
                    multiplier.fontSizeMax = 36f;
                    multiplier.color = Palette.ComboColor(4);
                    if (multiplier.text != "×4") multiplier.text = "×4";
                }
                if (ring != null)
                {
                    Color comboColor = Palette.ComboColor(4);
                    ring.startColor = comboColor;
                    ring.endColor = comboColor;
                }
            }

            Transform progressNode = contents.transform.Find("PerkProgress");
            if (progressNode != null)
            {
                RectTransform progressRoot = progressNode as RectTransform;
                SetAnchors(progressRoot, new Vector2(0.052f, 0.085f), new Vector2(0.89f, 0.19f));
                progressRoot.offsetMin = progressRoot.offsetMax = Vector2.zero;
                Image track = progressNode.Find("ProgressTrack")?.GetComponent<Image>();
                ConfigureSlicedImage(track, barSprite, track != null ? track.color : new Color(0.20f, 0.27f, 0.31f, 0.78f));
                Image glow = progressNode.Find("ProgressGlow")?.GetComponent<Image>();
                ConfigureSlicedImage(glow, barSprite, glow != null ? glow.color : new Color(0.31f, 0.91f, 0.68f, 0.14f));
                Image fill = progressNode.Find("ProgressFill")?.GetComponent<Image>();
                ConfigureSlicedImage(fill, barSprite, fill != null ? fill.color : new Color(0.29f, 0.83f, 0.63f, 1f));
                ConfigureFillRect(glow != null ? glow.rectTransform : null, 0.7f);
                ConfigureFillRect(fill != null ? fill.rectTransform : null, 0.7f);
                Transform cap = progressNode.Find("ProgressCap");
                if (cap != null) Object.DestroyImmediate(cap.gameObject, true);
            }

            HudStarGraphic star = contents.transform.Find("RewardStar")?.GetComponent<HudStarGraphic>();
            if (star != null)
            {
                RectTransform starRect = star.rectTransform;
                starRect.anchorMin = starRect.anchorMax = new Vector2(0.945f, 0.135f);
                starRect.pivot = new Vector2(0.5f, 0.5f);
                starRect.anchoredPosition = Vector2.zero;
                starRect.sizeDelta = new Vector2(22f, 22f);
            }
            SetupPauseButton(contents.transform, buttonSprite, font);
            WireView(contents.GetComponent<ScoreHudPanelView>(), contents, score, multiplierNode, progressNode);
            PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
        return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }

    private static GameObject CreatePrefabHierarchy(TMP_FontAsset font, Sprite cardSprite, Sprite barSprite, Sprite buttonSprite)
    {
        GameObject root = new GameObject("ScoreHudPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(CanvasGroup), typeof(HudResponsiveLayout), typeof(ScoreHudPanelView));
        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 1f);
        rootRect.pivot = new Vector2(0.5f, 1f);
        rootRect.anchoredPosition = new Vector2(0f, -20f);
        rootRect.sizeDelta = new Vector2(960f, 170f);
        HudResponsiveLayout layout = root.GetComponent<HudResponsiveLayout>();
        SerializedObject lo = new SerializedObject(layout);
        lo.FindProperty("maxWidth").floatValue = 960f;
        lo.FindProperty("portraitHeight").floatValue = 170f;
        lo.FindProperty("landscapeHeight").floatValue = 128f;
        lo.FindProperty("sideMargin").floatValue = 18f;
        lo.FindProperty("topOffset").floatValue = 20f;
        lo.ApplyModifiedPropertiesWithoutUndo();

        Image border = root.GetComponent<Image>();
        border.sprite = cardSprite;
        border.type = Image.Type.Sliced;
        border.color = new Color(0.24f, 0.34f, 0.39f, 0.62f);
        border.raycastTarget = false;
        RectTransform innerRect = CreateRect("CardFill", root.transform, Vector2.zero, Vector2.one);
        innerRect.SetAsFirstSibling();
        innerRect.offsetMin = new Vector2(1.5f, 1.5f);
        innerRect.offsetMax = new Vector2(-1.5f, -1.5f);
        Image inner = innerRect.gameObject.AddComponent<Image>();
        inner.sprite = cardSprite;
        inner.type = Image.Type.Sliced;
        inner.color = new Color(0.012f, 0.026f, 0.037f, 0.88f);
        inner.raycastTarget = false;

        TextMeshProUGUI score = CreateText(root.transform, "Score", "12 480", font,
            new Vector2(0.25f, 0.34f), new Vector2(0.75f, 0.90f), 76f,
            new Color(0.96f, 0.98f, 1f, 1f), TextAlignmentOptions.Center);
        score.fontStyle = FontStyles.Bold;
        score.enableAutoSizing = true;
        score.fontSizeMin = 36f;
        score.fontSizeMax = 96f;

        RectTransform multiplierRoot = CreateRect("Multiplier", root.transform,
            new Vector2(0.045f, 0.39f), new Vector2(0.235f, 0.88f));
        multiplierRoot.gameObject.AddComponent<CanvasRenderer>();
        HudRingGraphic ring = multiplierRoot.gameObject.AddComponent<HudRingGraphic>();
        ring.thickness = 6.5f;
        ring.trackColor = new Color(0.28f, 0.36f, 0.40f, 0.56f);
        ring.startColor = Palette.ComboColor(4);
        ring.endColor = Palette.ComboColor(4);
        ring.progress01 = 0.7f;
        ring.raycastTarget = false;
        TextMeshProUGUI multiplier = CreateText(multiplierRoot, "MultiplierText", "×4", font,
            Vector2.zero, Vector2.one, 32f, Palette.ComboColor(4), TextAlignmentOptions.Center);
        multiplier.fontStyle = FontStyles.Bold;
        multiplier.enableAutoSizing = true;
        multiplier.fontSizeMin = 22f;
        multiplier.fontSizeMax = 36f;

        RectTransform progressRoot = CreateRect("PerkProgress", root.transform,
            new Vector2(0.052f, 0.085f), new Vector2(0.89f, 0.19f));
        progressRoot.offsetMin = progressRoot.offsetMax = Vector2.zero;
        RectTransform trackRect = CreateRect("ProgressTrack", progressRoot, Vector2.zero, Vector2.one);
        trackRect.gameObject.AddComponent<CanvasRenderer>();
        Image track = trackRect.gameObject.AddComponent<Image>();
        ConfigureSlicedImage(track, barSprite, new Color(0.20f, 0.27f, 0.31f, 0.78f));
        RectTransform glowRect = CreateRect("ProgressGlow", progressRoot, Vector2.zero, new Vector2(0.7f, 1f));
        glowRect.gameObject.AddComponent<CanvasRenderer>();
        Image glow = glowRect.gameObject.AddComponent<Image>();
        ConfigureSlicedImage(glow, barSprite, new Color(0.31f, 0.91f, 0.68f, 0.14f));
        glowRect.localScale = new Vector3(1.015f, 1.45f, 1f);
        RectTransform fillRect = CreateRect("ProgressFill", progressRoot, Vector2.zero, new Vector2(0.7f, 1f));
        fillRect.gameObject.AddComponent<CanvasRenderer>();
        Image fill = fillRect.gameObject.AddComponent<Image>();
        ConfigureSlicedImage(fill, barSprite, new Color(0.29f, 0.83f, 0.63f, 1f));

        HudStarGraphic star = CreateGraphic<HudStarGraphic>("RewardStar", root.transform,
            new Vector2(0.945f, 0.135f), new Vector2(0.945f, 0.135f), Color.white);
        star.rectTransform.sizeDelta = new Vector2(22f, 22f);
        SetupPauseButton(root.transform, buttonSprite, font);
        WireView(root.GetComponent<ScoreHudPanelView>(), root, score, multiplierRoot, progressRoot);
        return root;
    }

    private static void WireView(ScoreHudPanelView view, GameObject root, TextMeshProUGUI score,
        Transform multiplierNode, Transform progressNode)
    {
        if (view == null) return;
        SerializedObject serialized = new SerializedObject(view);
        serialized.FindProperty("scoreText").objectReferenceValue = score;
        serialized.FindProperty("multiplierText").objectReferenceValue = multiplierNode.Find("MultiplierText")?.GetComponent<TextMeshProUGUI>();
        serialized.FindProperty("multiplierRoot").objectReferenceValue = multiplierNode as RectTransform;
        serialized.FindProperty("comboTimerRing").objectReferenceValue = multiplierNode.GetComponent<HudRingGraphic>();
        serialized.FindProperty("perkProgressFill").objectReferenceValue = progressNode.Find("ProgressFill")?.GetComponent<Image>();
        serialized.FindProperty("perkProgressGlow").objectReferenceValue = progressNode.Find("ProgressGlow")?.GetComponent<Image>();
        serialized.FindProperty("perkProgressRoot").objectReferenceValue = progressNode.gameObject;
        serialized.FindProperty("pauseButton").objectReferenceValue = root.transform.Find("Btn_Pause")?.GetComponent<Button>();
        serialized.FindProperty("canvasGroup").objectReferenceValue = root.GetComponent<CanvasGroup>();
        SerializedProperty tiers = serialized.FindProperty("tierColors");
        tiers.arraySize = 5;
        for (int i = 0; i < 5; i++) tiers.GetArrayElementAtIndex(i).colorValue = Palette.ComboColor(i + 1);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetupPauseButton(Transform root, Sprite sprite, TMP_FontAsset font)
    {
        Transform existing = root.Find("Btn_Pause");
        GameObject go = existing != null ? existing.gameObject : new GameObject("Btn_Pause", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        RectTransform rect = go.transform as RectTransform;
        rect.SetParent(root, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.94f, 0.62f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(56f, 56f);
        Image image = go.GetComponent<Image>();
        if (image == null) image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = new Color(0.20f, 0.30f, 0.34f, 0.8f);
        image.raycastTarget = true;
        Button button = go.GetComponent<Button>();
        if (button == null) button = go.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        Transform labelTransform = go.transform.Find("Text");
        TextMeshProUGUI label = labelTransform != null ? labelTransform.GetComponent<TextMeshProUGUI>() : null;
        if (label == null) label = CreateText(go.transform, "Text", "II", font, Vector2.zero, Vector2.one, 25f, Color.white, TextAlignmentOptions.Center);
        label.text = "II";
        label.fontStyle = FontStyles.Bold;
        label.fontSize = 25f;
        label.raycastTarget = false;
        label.margin = Vector4.zero;
    }

    private static void EnsureSprite(string path, int width, int height, float radius, Vector4 border)
    {
        bool created = false;
        if (!File.Exists(path))
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            Color32[] pixels = new Color32[width * height];
            const int samples = 4;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float coverage = 0f;
                for (int sy = 0; sy < samples; sy++)
                for (int sx = 0; sx < samples; sx++)
                {
                    float px = x + (sx + 0.5f) / samples;
                    float py = y + (sy + 0.5f) / samples;
                    float dx = Mathf.Abs(px - width * 0.5f) - (width * 0.5f - radius);
                    float dy = Mathf.Abs(py - height * 0.5f) - (height * 0.5f - radius);
                    float outside = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
                    if (outside <= 0f) coverage += 1f;
                }
                byte a = (byte)Mathf.RoundToInt(coverage / (samples * samples) * 255f);
                pixels[y * width + x] = new Color32(255, 255, 255, a);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            created = true;
        }
        if (created) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            bool missingSpriteOrBorder = existing == null || existing.border == Vector4.zero;
            bool changed = importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single;
            if (changed)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
            }
            // Repair partial imports while leaving established, user-adjusted border values alone.
            if (missingSpriteOrBorder && importer.spriteBorder != border)
            {
                importer.spriteBorder = border;
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }
    }

    private static bool IsHud004(GameObject prefab)
    {
        if (prefab.GetComponent<HudResponsiveLayout>() == null) return false;
        ScoreHudPanelView view = prefab.GetComponent<ScoreHudPanelView>();
        if (view == null || view.PauseButton == null) return false;
        Image background = prefab.GetComponent<Image>();
        Transform progress = prefab.transform.Find("PerkProgress");
        return background != null && background.type == Image.Type.Sliced && progress != null &&
               progress.Find("ProgressTrack")?.GetComponent<Image>()?.type == Image.Type.Sliced &&
               progress.Find("ProgressFill")?.GetComponent<Image>()?.type == Image.Type.Sliced &&
               progress.Find("ProgressGlow")?.GetComponent<Image>()?.type == Image.Type.Sliced;
    }

    private static void ConfigureSlicedImage(Image image, Sprite sprite, Color color)
    {
        if (image == null) return;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.fillCenter = true;
        image.color = color;
        image.raycastTarget = false;
    }

    private static void ConfigureFillRect(RectTransform rect, float amount)
    {
        if (rect == null) return;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(amount, 1f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, string value, TMP_FontAsset font,
        Vector2 anchorMin, Vector2 anchorMax, float size, Color color, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private static T CreateGraphic<T>(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color) where T : Graphic
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        T graphic = go.GetComponent<T>();
        graphic.color = color;
        graphic.raycastTarget = false;
        return graphic;
    }

    private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        if (rect == null) return;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void EnsureFolder(string parent, string child)
    {
        if (string.IsNullOrEmpty(child)) return;
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, child);
    }
}
#endif
