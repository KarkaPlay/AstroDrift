using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Preserves the single-column composition within the available safe area.</summary>
public class UpgradeResponsiveLayout : MonoBehaviour
{
    [SerializeField] private RectTransform frame;
    [SerializeField] private RectTransform header;
    [Tooltip("Цветная плашка под заголовком: во всю ширину экрана, с заходом под вырез")]
    [SerializeField] private RectTransform band;
    [SerializeField] private RectTransform summary;
    [SerializeField] private RectTransform rewards;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private RectTransform back;
    [SerializeField] private float maximumWidth = 1280f;
    [SerializeField] private float minimumLogicalHeight = 1080f;
    private Vector2 lastSize;
    private Rect lastSafeArea;
    private int lastTextHash;
    private bool applying;
    private TextMeshProUGUI[] summaryTexts;

    private void OnEnable() => ApplyLayout();
    private void LateUpdate()
    {
        var root = transform as RectTransform;
        if (root != null && (root.rect.size != lastSize || Screen.safeArea != lastSafeArea || TextHash() != lastTextHash))
            ApplyLayout();
    }

    private int TextHash()
    {
        if (summary == null) return 0;
        unchecked
        {
            int hash = 17;
            if (summaryTexts == null) summaryTexts = summary.GetComponentsInChildren<TextMeshProUGUI>();
            foreach (var text in summaryTexts)
                hash = hash * 31 + text.text.GetHashCode();
            return hash;
        }
    }

    public void ApplyLayout()
    {
        var root = transform as RectTransform;
        if (applying || root == null || frame == null || root.rect.height < 1f || root.rect.width < 1f) return;
        applying = true;
        var screen = GetComponent<UpgradeScreen>();
        screen?.BeforeLayoutChanged();
        try
        {
            lastSize = root.rect.size; lastSafeArea = Screen.safeArea; lastTextHash = TextHash();
            Rect area = root.rect;
            var canvas = GetComponentInParent<Canvas>();
            if (Application.isPlaying && !Application.isEditor && canvas != null && Screen.width > 0 && Screen.height > 0)
            {
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, Screen.safeArea.min, camera, out var min);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, Screen.safeArea.max, camera, out var max);
                area = Rect.MinMaxRect(Mathf.Max(area.xMin, min.x), Mathf.Max(area.yMin, min.y),
                    Mathf.Min(area.xMax, max.x), Mathf.Min(area.yMax, max.y));
            }
            if (area.width < 1f || area.height < 1f) return;
            // Wide displays keep readable type and a useful amount of the reward list.
            // Blend continuously into the original portrait density instead of switching layouts.
            float portrait = Mathf.InverseLerp(1f, 1920f / 1080f, area.height / area.width);
            float logicalHeight = Mathf.Lerp(minimumLogicalHeight, 1920f, portrait);
            float scale = area.height / logicalHeight;
            float width = Mathf.Min(maximumWidth, area.width / scale);
            float height = area.height / scale;
            frame.anchorMin = frame.anchorMax = root.pivot;
            frame.pivot = Vector2.one * 0.5f;
            frame.anchoredPosition = area.center;
            frame.localScale = new Vector3(scale, scale, 1f);
            frame.sizeDelta = new Vector2(width, height);
            float compact = Mathf.InverseLerp(1080f, 1920f, height);
            float margin = Mathf.Clamp(width * 0.074f, 28f, 80f);
            float top = Mathf.Lerp(16f, 70f, compact);
            float headerHeight = Mathf.Lerp(110f, 170f, compact); // размер шрифта подбирает Auto Size
            Top(header, margin, margin, top, headerHeight);
            // Нижний край плашки скошен: слева он ниже, поэтому запас считаем от левого края.
            top += headerHeight + Mathf.Lerp(50f, 130f, compact);
            if (band != null)
            {
                band.anchorMin = new Vector2(0f, 1f); band.anchorMax = Vector2.one; band.pivot = new Vector2(0.5f, 1f);
                float bandBottom = area.yMax - top * scale;
                band.offsetMin = new Vector2(0f, bandBottom - root.rect.yMax);
                band.offsetMax = Vector2.zero;
            }
            top += Mathf.Lerp(16f, 36f, compact);
            float summaryWidth = width - margin * 2f;
            float inner = summaryWidth - 60f;
            float y = 20f;
            y = TextRow("PilotLevel", 30f, 30f, y, inner) + 8f;
            var xp = summary.Find("Xp").GetComponent<TextMeshProUGUI>();
            var remaining = summary.Find("Remaining").GetComponent<TextMeshProUGUI>();
            float xpWidth = xp.GetPreferredValues(xp.text).x + 8f;
            float remainingWidth = remaining.GetPreferredValues(remaining.text).x + 8f;
            if (xpWidth + remainingWidth + 20f <= inner)
            {
                float rowHeight = Mathf.Max(Measure(xp, xpWidth), Measure(remaining, inner - xpWidth - 20f));
                Top(xp.rectTransform, summaryWidth - 30f - xpWidth, 30f, y, rowHeight);
                Top(remaining.rectTransform, 30f, 30f + xpWidth + 20f, y, rowHeight);
                y += rowHeight;
            }
            else
            {
                y = TextRow("Remaining", 30f, 30f, y, inner) + 4f;
                y = TextRow("Xp", 30f, 30f, y, inner);
            }
            y += 16f;
            Top((RectTransform)summary.Find("ProgressBar"), 30f, 30f, y, 16f);
            y += 32f;
            y = TextRow("NextReward", 30f, 30f, y, inner) + 12f;
            y = TextRow("Hint", 30f, 30f, y, inner) + 20f;
            Top(summary, margin, margin, top, y);
            top += y + Mathf.Lerp(16f, 30f, compact);
            Top(rewards, margin, margin, top, 38f);
            top += 46f;
            float bottom = Mathf.Lerp(24f, 52f, compact);
            float buttonHeight = Mathf.Lerp(90f, 130f, compact);
            back.anchorMin = back.anchorMax = Vector2.zero;
            back.offsetMin = new Vector2(margin, bottom);
            back.offsetMax = new Vector2(margin + 420f, bottom + buttonHeight);
            var scrollRt = (RectTransform)scroll.transform;
            scrollRt.anchorMin = Vector2.zero; scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(margin, bottom + buttonHeight + Mathf.Lerp(20f, 40f, compact));
            scrollRt.offsetMax = new Vector2(-margin, -top);
            float position = scroll.verticalNormalizedPosition;
            // A second pass lets card heights settle after their wrapping width changes.
            for (int i = 0; i < 2; i++) LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = position;
            screen?.NotifyLayoutChanged();
        }
        finally { applying = false; }
    }

    private float TextRow(string name, float left, float right, float top, float width)
    {
        var text = summary.Find(name).GetComponent<TextMeshProUGUI>();
        float h = Measure(text, width);
        Top(text.rectTransform, left, right, top, h);
        return top + h;
    }
    private static float Measure(TextMeshProUGUI text, float width)
        => Mathf.Ceil(text.GetPreferredValues(text.text, Mathf.Max(1f, width), 0f).y) + 2f;
    private static void Top(RectTransform rt, float left, float right, float top, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(left, -top - height); rt.offsetMax = new Vector2(-right, -top);
    }
}
