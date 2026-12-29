#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;

/// <summary>Augments the existing pilot card without replacing its artwork or scene links.</summary>
public static class MenuProgressPresentationSetup
{
    // Отключено: вернёт старый вид. Источник оформления — сами префабы (Docs/Art/PosterUI.md).
    // [MenuItem("AstroDrift/Update Menu XP Presentation")]
    public static void Apply()
    {
        const string path = "Assets/Prefabs/Menu/LevelCard.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var feedback = root.transform.Find("RunFeedback");
            if (feedback == null)
            {
                var go = new GameObject("RunFeedback", typeof(RectTransform), typeof(CanvasGroup));
                go.transform.SetParent(root.transform, false);
                feedback = go.transform;
            }
            var rt = (RectTransform)feedback;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var group = feedback.GetComponent<CanvasGroup>();
            group.alpha = 0f; group.blocksRaycasts = group.interactable = false;
            var gain = Label(feedback, "RunXpGain", true, 36f, 34f);
            gain.text = "+0 XP";
            var level = Label(feedback, "RunLevelMessage", false, -32f, 26f);
            level.text = "";
            var so = new SerializedObject(root.GetComponent<LevelCardUI>());
            so.FindProperty("runFeedback").objectReferenceValue = group;
            so.FindProperty("runXpGain").objectReferenceValue = gain;
            so.FindProperty("runLevelMessage").objectReferenceValue = level;
            so.ApplyModifiedPropertiesWithoutUndo();
            feedback.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        var collection = LocalizationEditorSettings.GetStringTableCollection("GameTexts");
        if (collection != null)
        {
            if (collection.SharedData.GetId("run_level_up") == 0) collection.SharedData.AddKey("run_level_up");
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != "ru" && table.LocaleIdentifier.Code != "en") continue;
                if (table.GetEntry("run_level_up") == null)
                    table.AddEntry("run_level_up", table.LocaleIdentifier.Code == "ru" ? "НОВЫЙ УРОВЕНЬ {0}" : "LEVEL {0} REACHED");
                EditorUtility.SetDirty(table);
            }
            EditorUtility.SetDirty(collection.SharedData);
        }
        AssetDatabase.SaveAssets();
    }

    private static TextMeshProUGUI Label(Transform parent, string name, bool above, float y, float fontSize)
    {
        var child = parent.Find(name);
        if (child == null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(TypeRoleTag));
            go.transform.SetParent(parent, false);
            child = go.transform;
        }
        var text = child.GetComponent<TextMeshProUGUI>();
        var rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, above ? 1f : 0f);
        rt.pivot = Vector2.one * 0.5f;
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(580f, 52f);
        text.font = parent.parent.Find("LevelLabel").GetComponent<TextMeshProUGUI>().font;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = Palette.XpBar;
        text.raycastTarget = false;
        child.GetComponent<TypeRoleTag>().styleId = TypographyStyles.Secondary;
        return text;
    }
}
#endif
