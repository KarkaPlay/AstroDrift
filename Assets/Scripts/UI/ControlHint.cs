using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Подсказка управления первого забега (v1.11): шевроны у левого и правого края с подписью.
/// Каждая гаснет, когда игрок подержал поворот в эту сторону; после обеих подсказка
/// больше не показывается (ключ AstroDrift.ControlsLearned). Ввод не перехватывает.
/// </summary>
public class ControlHint : MonoBehaviour
{
    private const string LearnedKey = "AstroDrift.ControlsLearned";
    private const float HoldToLearn = 0.25f; // сек удержания, чтобы сторона считалась освоенной
    private const float FadeSpeed = 4f;

    private struct Side
    {
        public CanvasGroup group;
        public TextMeshProUGUI label;
        public string key;
        public string fallback;
        public float held;
        public bool Learned => held >= HoldToLearn;
    }

    private Side _left;
    private Side _right;
    private bool _touch;
    private bool _learned;

    public static ControlHint Create(Transform canvas, TextMeshProUGUI fontSource)
    {
        if (canvas == null || PlatformServices.Save.GetInt(LearnedKey, 0) != 0) return null;
        var go = new GameObject("ControlHint", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        go.transform.SetAsFirstSibling(); // под паузой, выбором модуля и меню
        Stretch((RectTransform)go.transform, 0f, 1f);
        var hint = go.AddComponent<ControlHint>();
        hint.Build(fontSource);
        return hint;
    }

    private void Build(TextMeshProUGUI fontSource)
    {
        _touch = Application.isMobilePlatform;
        _left = BuildSide("Left", 0f, 0.5f, fontSource,
            _touch ? "hint_hold_left" : "hint_key_left", _touch ? "HOLD LEFT" : "A / LEFT ARROW");
        _right = BuildSide("Right", 0.5f, 1f, fontSource,
            _touch ? "hint_hold_right" : "hint_key_right", _touch ? "HOLD RIGHT" : "D / RIGHT ARROW");
    }

    private Side BuildSide(string name, float minX, float maxX, TextMeshProUGUI fontSource,
                           string key, string fallback)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        Stretch((RectTransform)go.transform, minX, maxX);
        var group = go.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        BuildChevron(go.transform, minX > 0f);
        return new Side
        {
            group = group,
            label = BuildText(go.transform, "Label", fontSource, 34f, 0.19f, 120f),
            key = key,
            fallback = fallback,
        };
    }

    private static void BuildChevron(Transform parent, bool pointsRight)
    {
        var go = new GameObject("Chevron", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.25f);
        rt.sizeDelta = new Vector2(120f, 110f);
        var chevron = go.AddComponent<ChevronGraphic>();
        chevron.color = Color.white;
        chevron.raycastTarget = false;
        chevron.SetDirection(pointsRight);
    }

    private static TextMeshProUGUI BuildText(Transform parent, string name, TextMeshProUGUI fontSource,
                                             float size, float anchorY, float height)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, anchorY);
        rt.anchorMax = new Vector2(1f, anchorY);
        rt.sizeDelta = new Vector2(-40f, height);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (fontSource != null) tmp.font = fontSource.font;
        tmp.fontSize = size;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void Stretch(RectTransform rt, float minX, float maxX)
    {
        rt.anchorMin = new Vector2(minX, 0f);
        rt.anchorMax = new Vector2(maxX, 1f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private void Update()
    {
        var gm = GameManager.Instance;
        bool playing = gm != null && gm.State == GameState.Playing && !TimeFreeze.Frozen;
        int turn = playing && ShipController.Instance != null ? ShipController.Instance.TurnInput : 0;

        UpdateSide(ref _left, playing, turn > 0);
        UpdateSide(ref _right, playing, turn < 0);

        if (!_learned && _left.Learned && _right.Learned)
        {
            _learned = true;
            PlatformServices.Save.SetInt(LearnedKey, 1);
            PlatformServices.Save.Flush();
            Analytics.Log("controls_learned", new Dictionary<string, object> { { "run_time", gm != null ? gm.RunTime : 0f } });
        }
        if (_learned && _left.group.alpha <= 0f && _right.group.alpha <= 0f) Destroy(gameObject);
    }

    private static void UpdateSide(ref Side side, bool playing, bool turning)
    {
        if (turning) side.held += Time.deltaTime;
        bool visible = playing && !side.Learned;
        if (visible)
        {
            // Таблица строк может догрузиться после старта, язык — смениться между забегами.
            string text = L10n.Get(side.key);
            text = string.IsNullOrEmpty(text) ? side.fallback : text;
            if (side.label.text != text) side.label.text = text;
        }
        float target = !visible ? 0f : turning ? 1f : 0.65f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
        side.group.alpha = Mathf.MoveTowards(side.group.alpha, target, FadeSpeed * Time.unscaledDeltaTime);
    }
}
