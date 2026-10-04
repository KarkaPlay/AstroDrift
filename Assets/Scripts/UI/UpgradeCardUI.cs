using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Reward card view. Text remains visible before unlocking; availability is independent
/// of the pilot level. Geometry and references are authored in UpgradeCard.prefab.
/// </summary>
public class UpgradeCardUI : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private Image iconBg;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI descText;

    [Tooltip("Значок правого узла состояния: ✓ (открыто) / замок (закрыто). Цвет — состояние")]
    [SerializeField] private Image statusIcon;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private Image cardBackground;
    [SerializeField] private float minimumHeight = 196f;

    [Tooltip("Спрайты значков (AstroDrift → Build Upgrade Prefabs создаёт плейсхолдеры)")]
    [SerializeField] private Sprite checkSprite;
    [SerializeField] private Sprite lockSprite;

    private RectTransform _rt;
    private float _lastTextWidth = -1f;

    /// <summary>
    /// Заполнить карту. title/desc — уже локализованные строки (desc может быть null —
    /// у пикапов и наград без описания). iconSprite может быть null.
    /// Unimplemented rewards use a separate "coming soon" status, even after their level is reached.
    /// </summary>
    public void SetData(bool unlocked, string title, string desc, Sprite iconSprite, Color iconTint, bool available = true, int unlockLevel = 0)
    {
        if (_rt == null) _rt = GetComponent<RectTransform>();

        if (nameText != null)
        {
            nameText.text = title;
            nameText.color = Palette.ScoreText;
        }

        bool hasDesc = !string.IsNullOrEmpty(desc);
        if (descText != null)
        {
            descText.text = hasDesc ? desc : string.Empty;
            if (descText.gameObject.activeSelf != hasDesc) descText.gameObject.SetActive(hasDesc);
            if (hasDesc) descText.color = Palette.CardDescText;
        }

        // Описания нет → имя встаёт по центру карты (иначе под именем зияла бы пустота).
        if (statusText != null)
        {
            statusText.text = !available ? L10n.Get("upgrade_soon")
                : unlocked ? L10n.Get("upgrade_available")
                : L10n.GetFormatted("upgrade_at_level", unlockLevel);
            statusText.color = available && unlocked ? Palette.XpBar : Palette.SecondaryText;
        }
        LayoutText(hasDesc);
        if (cardBackground != null)
            cardBackground.color = unlocked && available
                ? new Color(0.18f, 0.27f, 0.25f, 1f) : new Color(0.17f, 0.21f, 0.25f, 1f);

        // —— Правый узел состояния: один значок (замок / ✓) ——
        // Значки — спрайты, а не глифы: ни один шрифт проекта не содержит U+2713/U+1F512,
        // TMP подменял их на «□» и писал предупреждение в консоль.
        Sprite mark = unlocked ? checkSprite : lockSprite;
        Color markColor = unlocked ? Palette.XpBar : Palette.SecondaryText;

        if (statusIcon != null)
        {
            bool hasMark = available && mark != null;
            if (statusIcon.enabled != hasMark) statusIcon.enabled = hasMark;
            if (hasMark) { statusIcon.sprite = mark; statusIcon.color = markColor; }
        }

        bool hasSprite = iconSprite != null;
        if (icon != null)
        {
            icon.sprite = iconSprite;
            icon.enabled = hasSprite;
            icon.color = unlocked ? Color.white : Palette.SecondaryText;
        }
        if (iconBg != null)
            // Иконка есть → фон несёт только состояние; иконки нет → фон работает плашкой-заглушкой
            // и берёт цвет из данных (пикап = его color).
            iconBg.color = unlocked
                ? (hasSprite ? Palette.XpBar : iconTint)
                : Palette.UiPanelFrame;
    }

    private void OnRectTransformDimensionsChange()
    {
        if (nameText == null || descText == null) return;
        if (_rt == null) _rt = GetComponent<RectTransform>();
        float width = nameText.rectTransform.rect.width;
        if (width > 1f && Mathf.Abs(width - _lastTextWidth) > 0.1f)
            LayoutText(descText.gameObject.activeSelf && !string.IsNullOrEmpty(descText.text));
    }

    // Text height is measured at the authored prefab width. The parent layout
    // consumes the resulting preferred height; descriptions never overlap titles.
    private void LayoutText(bool hasDescription)
    {
        if (nameText == null || _rt == null) return;
        _lastTextWidth = nameText.rectTransform.rect.width;
        const float padding = 22f;
        float titleHeight = nameText.GetPreferredValues(nameText.text, nameText.rectTransform.rect.width, 0f).y;
        float descriptionHeight = hasDescription && descText != null
            ? descText.GetPreferredValues(descText.text, descText.rectTransform.rect.width, 0f).y : 0f;
        float statusHeight = statusText != null
            ? Mathf.Max(28f, statusText.GetPreferredValues(statusText.text, Mathf.Max(1f, statusText.rectTransform.rect.width), 0f).y + 2f) : 28f;
        float statusReserve = statusHeight + 8f;
        if (statusText != null)
        {
            var status = statusText.transform.parent as RectTransform;
            var statusMax = status.offsetMax;
            status.offsetMax = new Vector2(statusMax.x, 16f + statusHeight);
        }
        float height = Mathf.Max(minimumHeight, padding * 2f + titleHeight
            + (hasDescription ? 10f + descriptionHeight : 0f) + statusReserve);
        var le = GetComponent<LayoutElement>();
        if (le != null) { le.minHeight = minimumHeight; le.preferredHeight = height; }
        float top = hasDescription ? padding : (height - statusReserve - titleHeight) * 0.5f;
        SetTextRect(nameText.rectTransform, top, titleHeight);
        if (hasDescription && descText != null)
            SetTextRect(descText.rectTransform, top + titleHeight + 10f, descriptionHeight);
    }

    private static void SetTextRect(RectTransform rt, float top, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        // Horizontal margins are authored on the existing prefab.
        var min = rt.offsetMin; var max = rt.offsetMax;
        rt.offsetMin = new Vector2(min.x, -top - height);
        rt.offsetMax = new Vector2(max.x, -top);
    }
}
