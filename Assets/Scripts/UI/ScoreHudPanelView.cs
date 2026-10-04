using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Runtime data boundary for the editable score HUD prefab.</summary>
public sealed class ScoreHudPanelView : MonoBehaviour
{
    private static readonly string[] MultiplierLabels = { "×1", "×2", "×3", "×4", "×5" };

    [Header("Prefab references")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI multiplierText;
    [SerializeField] private RectTransform multiplierRoot;
    [SerializeField] private HudRingGraphic comboTimerRing;
    [SerializeField] private Image perkProgressFill;
    [SerializeField] private Image perkProgressGlow;
    [SerializeField] private GameObject perkProgressRoot;
    [SerializeField] private Button pauseButton;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Multiplier tier colors")]
    [SerializeField] private Color[] tierColors =
    {
        Color.white,
        new Color(0.40f, 1f, 0.40f, 1f),
        new Color(0.40f, 0.80f, 1f, 1f),
        new Color(1f, 0.40f, 1f, 1f),
        new Color(1f, 0.84f, 0f, 1f)
    };

    private Coroutine _progressTween;
    private float _lastRequestedProgress = -1f;
    private int _lastMultiplier = -1;

    public TextMeshProUGUI ScoreText => scoreText;
    public TextMeshProUGUI MultiplierText => multiplierText;
    public Image ProgressFill => perkProgressFill;
    public CanvasGroup CanvasGroup => canvasGroup;
    public RectTransform MultiplierRoot => multiplierRoot;
    public Button PauseButton => pauseButton;

    private void OnDisable()
    {
        if (_progressTween != null)
            StopCoroutine(_progressTween);
        _progressTween = null;
        _lastRequestedProgress = -1f;
    }

    public void SetScore(string value)
    {
        if (scoreText != null && scoreText.text != value) scoreText.text = value;
    }

    public void SetCombo(int multiplier, float remaining01)
    {
        multiplier = Mathf.Clamp(multiplier, 1, 5);
        if (_lastMultiplier != multiplier)
        {
            _lastMultiplier = multiplier;
            Color tier = TierColor(multiplier);
            if (multiplierText != null)
            {
                string label = MultiplierLabels[multiplier - 1];
                if (multiplierText.text != label) multiplierText.text = label;
                multiplierText.color = tier;
            }
            if (comboTimerRing != null)
            {
                comboTimerRing.startColor = tier;
                comboTimerRing.endColor = tier;
                comboTimerRing.SetVerticesDirty();
                comboTimerRing.SetProgress(remaining01);
            }
        }
        if (comboTimerRing != null) comboTimerRing.SetProgress(remaining01);
    }

    public void SetPerkProgress(bool available, float progress01, bool animate)
    {
        if (perkProgressRoot != null && perkProgressRoot.activeSelf != available)
            perkProgressRoot.SetActive(available);
        if (!available)
        {
            if (_progressTween != null) StopCoroutine(_progressTween);
            _progressTween = null;
            _lastRequestedProgress = -1f;
            return;
        }
        if (perkProgressFill == null) return;

        progress01 = Mathf.Clamp01(progress01);
        if (Mathf.Approximately(progress01, _lastRequestedProgress)) return;
        _lastRequestedProgress = progress01;
        if (_progressTween != null)
        {
            StopCoroutine(_progressTween);
            _progressTween = null;
        }

        float current = perkProgressFill.rectTransform.anchorMax.x;
        // GameUI remains alive while the HUD subtree is hidden. Avoid starting a
        // coroutine on this inactive view; retain the latest value for its next show.
        if (!animate || !isActiveAndEnabled || !gameObject.activeInHierarchy || Mathf.Approximately(current, progress01))
        {
            SetProgress(progress01);
            return;
        }
        _progressTween = StartCoroutine(AnimateProgress(current, progress01));
    }

    public void SetVisible(bool visible)
    {
        if (visible && !gameObject.activeSelf)
            gameObject.SetActive(true);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }

        if (!visible && gameObject.activeSelf)
            gameObject.SetActive(false);
    }

    private System.Collections.IEnumerator AnimateProgress(float from, float to)
    {
        const float duration = 0.22f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            SetProgress(Mathf.Lerp(from, to, 1f - Mathf.Pow(1f - t, 3f)));
            yield return null;
        }
        SetProgress(to);
        _progressTween = null;
    }

    private void SetProgress(float amount)
    {
        amount = Mathf.Clamp01(amount);
        SetFillWidth(perkProgressFill, amount);
        SetFillWidth(perkProgressGlow, amount);
    }

    private static void SetFillWidth(Image image, float amount)
    {
        if (image == null) return;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(0f, rect.anchorMin.y);
        rect.anchorMax = new Vector2(amount, rect.anchorMax.y);
        rect.offsetMin = new Vector2(0f, rect.offsetMin.y);
        rect.offsetMax = new Vector2(0f, rect.offsetMax.y);
        image.enabled = amount > 0f;
    }

    private Color TierColor(int multiplier)
    {
        int index = multiplier - 1;
        return tierColors != null && index < tierColors.Length ? tierColors[index] : Color.white;
    }
}
