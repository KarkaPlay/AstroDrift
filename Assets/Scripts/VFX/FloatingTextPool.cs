using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Всплывающий текст (COMBO! +200, +50, NEW BEST!) — пулируемые TMP-объекты.
/// Поднимается вверх и fade out (VisualStyle §4.2).
/// </summary>
public class FloatingTextPool : MonoBehaviour
{
    public static FloatingTextPool Instance { get; private set; }

    [SerializeField] private int prewarm = 8;

    private void Awake()
    {
        Instance = this;
        // Прогрев пула
        for (int i = 0; i < prewarm; i++)
        {
            var tmp = Create();
            tmp.gameObject.SetActive(false);
            _free.Push(tmp);
        }
    }

    private readonly Stack<TextMeshPro> _free = new Stack<TextMeshPro>();
    private readonly List<TextMeshPro> _active = new List<TextMeshPro>();

    private bool _hidden;

    /// <summary>На паузе и выборе модуля текст мира застывал бы под кнопками — прячем его.</summary>
    private void LateUpdate()
    {
        if (_hidden == TimeFreeze.Frozen) return;
        _hidden = TimeFreeze.Frozen;
        for (int i = 0; i < _active.Count; i++) _active[i].renderer.enabled = !_hidden;
    }

    /// <param name="follow">Если задан, worldPos — точка старта, а текст едет вместе с объектом:
    /// иначе летящий вперёд корабль сразу накрывает свою же надпись.</param>
    public void Spawn(Vector3 worldPos, string text, Color color, float fontSize = 3.2f, float life = 0.8f,
                      Transform follow = null)
    {
        TextMeshPro tmp = _free.Count > 0 ? _free.Pop() : Create();
        tmp.gameObject.SetActive(true);
        ApplyUiFont(tmp);
        tmp.text = text;
        tmp.color = color;
        tmp.fontSize = fontSize;
        tmp.transform.position = worldPos;
        tmp.renderer.enabled = !_hidden;
        _active.Add(tmp);
        StartCoroutine(Animate(tmp, life, follow));
    }

    private TextMeshPro Create()
    {
        var go = new GameObject("FloatingText");
        go.transform.SetParent(transform);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 3.2f;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.sortingOrder = 20;
        return tmp;
    }

    /// <summary>Шрифт заголовков интерфейса под текущий язык: иначе TMP берёт LiberationSans.</summary>
    private static void ApplyUiFont(TextMeshPro tmp)
    {
        var locale = LanguageService.CurrentLocale;
        TMP_FontAsset uiFont = Typography.Config != null
            ? Typography.Config.ResolveFont(TypographyStyles.LevelUpTitle, locale != null ? locale.Identifier.Code : null)
            : null;
        if (uiFont != null && tmp.font != uiFont) tmp.font = uiFont;
    }

    private System.Collections.IEnumerator Animate(TextMeshPro tmp, float life, Transform follow)
    {
        float t = 0f;
        Vector3 start = tmp.transform.position;
        Vector3 offset = follow != null ? start - follow.position : Vector3.zero;
        while (t < life)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);
            if (follow != null) start = follow.position + offset;
            tmp.transform.position = start + Vector3.up * (k * 1.2f);
            Color c = tmp.color;
            c.a = 1f - k * k;
            tmp.color = c;
            float s = 1f + Mathf.Sin(Mathf.Min(k * 4f, 1f) * Mathf.PI) * 0.25f;
            tmp.transform.localScale = Vector3.one * s;
            yield return null;
        }
        tmp.gameObject.SetActive(false);
        _active.Remove(tmp);
        _free.Push(tmp);
    }
}
