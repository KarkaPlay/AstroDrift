#if STORE_RUSTORE
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Служебный экран владельца: почему не открывается окно оценки и проверка его прямо сейчас.
/// Семь быстрых нажатий на заголовок «Настройки». Игрокам о нём нигде не говорится: правила RuStore
/// не разрешают кнопки «Оценить», поэтому и строки только на русском.
/// </summary>
public sealed class ReviewDiagnostics : MonoBehaviour
{
    private const int TapsToOpen = 7;
    private const float TapGapSeconds = 0.7f;
    private const float AnswerSeconds = 10f;

    private TextMeshProUGUI _text;
    private string _result = "";
    private bool _busy;

    public static void AttachTo(RectTransform title, TMP_FontAsset font)
    {
        if (title == null) return;
        var graphic = title.GetComponentInChildren<Graphic>(true);
        if (graphic == null) return;
        graphic.raycastTarget = true;
        if (!title.TryGetComponent<Button>(out var button)) button = title.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;

        int taps = 0;
        float lastTap = 0f;
        button.onClick.AddListener(() =>
        {
            taps = Time.unscaledTime - lastTap <= TapGapSeconds ? taps + 1 : 1;
            lastTap = Time.unscaledTime;
            if (taps < TapsToOpen) return;
            taps = 0;
            new GameObject("ReviewDiagnostics").AddComponent<ReviewDiagnostics>().Build(font);
        });
    }

    private void Build(TMP_FontAsset font)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        gameObject.AddComponent<GraphicRaycaster>();

        // Непрозрачный фон на весь экран: нажатия не проходят к настройкам под ним.
        AddImage(transform, "Background", new Color(0.04f, 0.05f, 0.12f, 1f), Vector2.zero, Vector2.one);
        _text = AddText(transform, font, 38f, TextAlignmentOptions.TopLeft, new Vector2(0.07f, 0.40f), new Vector2(0.93f, 0.92f));
        AddButton(font, "Открыть окно сейчас", 0.29f, () => { if (!_busy) StartCoroutine(OpenNow()); });
        AddButton(font, "Забыть прошлые показы", 0.19f, () => { ReviewFlow.ForgetAsks(); _result = "Прошлые показы забыты."; });
        AddButton(font, "Закрыть", 0.09f, () => Destroy(gameObject));
    }

    private void Update()
    {
        var config = GameManager.Instance != null ? GameManager.Instance.Config : null;
        _text.text = $"Проверка окна оценки, версия {Application.version}\n\n" +
                     (config != null ? ReviewFlow.Describe(config) + "\n\n" : "") +
                     $"Ответ RuStore: {PlatformServices.Review.Status}\n\n{_result}";
    }

    /// <summary>Мимо условий игры: ограничивает только сам RuStore. Счётчик показов не меняется.</summary>
    private IEnumerator OpenNow()
    {
        _busy = true;
        _result = "Спрашиваем RuStore...";
        var review = PlatformServices.Review;
        review.Prepare();
        for (float t = 0f; t < AnswerSeconds && review.IsWaiting; t += Time.unscaledDeltaTime)
            yield return null;

        if (review.CanShow)
        {
            _result = "Окно запрошено.";
            review.Show(shown => _result = shown ? "Окно открылось и закрылось: всё работает." : "Окно не открылось, причина выше.");
        }
        else _result = "Окно не открыть, причина выше.";
        _busy = false;
    }

    private void AddButton(TMP_FontAsset font, string label, float bottom, UnityEngine.Events.UnityAction action)
    {
        var image = AddImage(transform, label, new Color(0.18f, 0.35f, 0.75f, 1f), new Vector2(0.1f, bottom), new Vector2(0.9f, bottom + 0.075f));
        image.gameObject.AddComponent<Button>().onClick.AddListener(action);
        AddText(image.transform, font, 40f, TextAlignmentOptions.Center, Vector2.zero, Vector2.one).text = label;
    }

    private static Image AddImage(Transform parent, string name, Color color, Vector2 min, Vector2 max)
    {
        var image = new GameObject(name).AddComponent<Image>();
        image.color = color;
        Place(image.rectTransform, parent, min, max);
        return image;
    }

    private static TextMeshProUGUI AddText(Transform parent, TMP_FontAsset font, float size, TextAlignmentOptions align, Vector2 min, Vector2 max)
    {
        var text = new GameObject("Text").AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.richText = false;
        text.enableAutoSizing = true;
        text.fontSizeMin = 18f;
        text.fontSizeMax = size;
        text.alignment = align;
        text.raycastTarget = false;
        Place(text.rectTransform, parent, min, max);
        return text;
    }

    private static void Place(RectTransform rect, Transform parent, Vector2 min, Vector2 max)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
#endif
