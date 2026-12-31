using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Форсаж в интерфейсе (Docs/Art/OverdriveHud.md): шкала внизу экрана и полноэкранная рамка.
/// Одна клетка шкалы = одно действие серии, поэтому игрок видит, чем форсаж копится и сколько осталось.
/// Сама читает ScoreManager и PickupManager; время игровое, на паузе и выборе модуля всё замирает.
/// </summary>
public sealed class OverdriveHudView : MonoBehaviour
{
    // Единицы канваса
    private const float Width = 760f;
    private const float Height = 92f;
    private const float Side = 24f;
    private const float Bottom = 210f;        // над баннером, под подсказкой управления
    private const float LabelHeight = 44f;
    private const float CellHeight = 26f;
    private const float CellGap = 6f;
    private const float CellLean = 5f;
    private const float LandscapeScale = 0.65f; // как HudResponsiveLayout
    private const float FrameWidth = 26f;
    private const float FlashLife = 0.3f;
    private const float FlashAlpha = 0.4f;
    private const float LostLife = 0.4f;
    private const int AlmostReady = 3;        // столько клеток до старта шкала пульсирует

    private enum Mode { Charging, Cooldown, Active }

    private RectTransform _root;
    private RectTransform _bar;
    private Image _back;
    private Image[] _cells;
    private Image _fill;
    private TextMeshProUGUI _name;
    private TextMeshProUGUI _hint;
    private Image _flash;
    private readonly Image[] _frame = new Image[4]; // низ, верх, лево, право

    private Mode _mode;
    private int _shownCount = -1;
    private int _shownCooldown = -1;
    private bool _textsPending = true;
    private float _activeFull = 1f;
    private float _popAge = 1f;
    private float _lostAge = LostLife;
    private int _lostCount;
    private float _flashAge = FlashLife;
    private float _innerWidth;

    /// <param name="canvas">Корневой канвас HUD: рамка обязана дойти до краёв экрана.</param>
    public static OverdriveHudView Create(Transform canvas, int cells)
    {
        if (canvas == null || cells <= 0) return null;
        var rt = NewRect("OverdriveHud", canvas);
        rt.SetAsFirstSibling(); // под паузой, выбором модуля и меню
        Stretch(rt);
        var view = rt.gameObject.AddComponent<OverdriveHudView>();
        view._root = rt;
        view.Build(cells);
        return view;
    }

    private void Update()
    {
        var gm = GameManager.Instance;
        var score = ScoreManager.Instance;
        var pickups = PickupManager.Instance;
        bool running = gm != null && gm.State == GameState.Playing && gm.WeaponEnabled && score != null && pickups != null;
        if (_bar.gameObject.activeSelf != running) _bar.gameObject.SetActive(running);
        if (!running)
        {
            _mode = Mode.Charging;
            _shownCount = _shownCooldown = -1;
            _lostAge = LostLife;
            _flashAge = FlashLife;
            _textsPending = true;
            ShowFrame(0f);
            _flash.enabled = false;
            return;
        }

        PlaceBar();
        Mode mode = pickups.OverdriveTimeLeft > 0f ? Mode.Active
            : pickups.OverdriveCooldownLeft > 0f ? Mode.Cooldown : Mode.Charging;
        if (mode != _mode)
        {
            // Вспышка — вход и выход форсажа
            if (mode == Mode.Active || _mode == Mode.Active) _flashAge = 0f;
            if (mode == Mode.Active) _activeFull = Mathf.Max(0.1f, pickups.OverdriveTimeLeft);
            _mode = mode;
            _shownCount = _shownCooldown = -1;
            _lostAge = LostLife;
            _textsPending = true;
        }
        if (_textsPending) FillTexts();

        switch (mode)
        {
            case Mode.Active: ShowActive(pickups.OverdriveTimeLeft); break;
            case Mode.Cooldown: ShowCooldown(pickups.OverdriveCooldown01); break;
            default: ShowCharge(score.OverdriveCharge, score.ComboWindowRemaining01); break;
        }
        if (mode != Mode.Active) ShowFrame(0f);
        TickFlash();
    }

    // ——— Состояния ———

    private void ShowCharge(int count, float window01)
    {
        if (count != _shownCount)
        {
            if (_shownCount > 0 && count == 0) { _lostAge = 0f; _lostCount = _shownCount; } // серия оборвалась
            else if (count > 0) _popAge = 0f;
            _shownCount = count;
            _hint.text = Text("overdrive_how", "CHAIN YOUR HITS") + "  " + count + "/" + _cells.Length;
        }

        _lostAge += Time.deltaTime;
        _popAge += Time.deltaTime;
        bool lost = _lostAge < LostLife;
        // Серия вот-вот оборвётся: набранные клетки мигают
        bool risk = count > 0 && window01 < 0.35f && Mathf.Repeat(Time.time * 6f, 1f) < 0.4f;
        for (int i = 0; i < _cells.Length; i++)
        {
            Color c = i < count ? (risk ? Palette.SlabMuted : Palette.Gold)
                : lost && i < _lostCount ? Color.Lerp(Palette.PosterRed, Palette.Track, _lostAge / LostLife) : Palette.Track;
            SetColor(_cells[i], c);
            float pop = i == count - 1 ? 1f + 0.5f * Mathf.Clamp01(1f - _popAge / 0.18f) : 1f;
            if (!Mathf.Approximately(_cells[i].rectTransform.localScale.y, pop))
                _cells[i].rectTransform.localScale = new Vector3(1f, pop, 1f);
        }
        bool almost = count >= _cells.Length - AlmostReady;
        float beat = almost ? 1f + 0.03f * Mathf.Abs(Mathf.Sin(Time.time * 9f)) : 1f;
        SetBarBeat(beat);
        SetColor(_name, almost ? Palette.Gold : Color.white);
    }

    private void ShowCooldown(float left01)
    {
        int ready = Mathf.FloorToInt((1f - left01) * _cells.Length);
        SetBarBeat(1f);
        if (ready == _shownCooldown) return;
        _shownCooldown = ready;
        for (int i = 0; i < _cells.Length; i++)
        {
            SetColor(_cells[i], i < ready ? Palette.SecondaryText : Palette.Track);
            _cells[i].rectTransform.localScale = Vector3.one;
        }
    }

    private void ShowActive(float left)
    {
        float k = Mathf.Clamp01(left / _activeFull);
        // Последняя секунда мигает: пора смотреть, куда вынесет
        bool gap = left < 1f && Mathf.Repeat(left * 7f, 1f) < 0.4f;
        _fill.rectTransform.sizeDelta = new Vector2(Mathf.Round(_innerWidth * k), CellHeight);
        SetBarBeat(1f);
        ShowFrame(gap ? 0.35f : 0.75f + 0.25f * Mathf.Abs(Mathf.Sin(left * 8f)));
    }

    private void FillTexts()
    {
        bool active = _mode == Mode.Active;
        string title = L10n.Get("overdrive_label");
        _textsPending = string.IsNullOrEmpty(title); // таблица строк догружается позже HUD
        _name.text = _textsPending ? "OVERDRIVE" : title;
        _shownCount = -1; // подпись заряда соберётся заново
        if (active) _hint.text = Text("overdrive_ram", "RAM EVERYTHING!");
        else if (_mode == Mode.Cooldown) _hint.text = Text("overdrive_cooldown", "COOLING DOWN");

        SetColor(_back, active ? Palette.Gold : new Color(0.02f, 0.02f, 0.02f, 0.6f));
        SetColor(_name, active ? Palette.Ink : _mode == Mode.Cooldown ? Palette.SecondaryText : Color.white);
        SetColor(_hint, active ? Palette.Ink : _mode == Mode.Cooldown ? Palette.SecondaryText : Color.white);
        _fill.enabled = active;
        for (int i = 0; i < _cells.Length; i++) _cells[i].enabled = !active;
    }

    private static string Text(string key, string fallback)
    {
        string text = L10n.Get(key);
        return string.IsNullOrEmpty(text) ? fallback : text;
    }

    /// <summary>Рамка по краям экрана: толщина 0…1.</summary>
    private void ShowFrame(float k)
    {
        float w = Mathf.Round(FrameWidth * k);
        for (int i = 0; i < _frame.Length; i++)
        {
            bool on = w > 0f;
            if (_frame[i].enabled != on) _frame[i].enabled = on;
            if (on) _frame[i].rectTransform.sizeDelta = i < 2 ? new Vector2(0f, w) : new Vector2(w, 0f);
        }
    }

    private void TickFlash()
    {
        _flashAge += Time.deltaTime;
        float k = 1f - Mathf.Clamp01(_flashAge / FlashLife);
        if (_flash.enabled != k > 0f) _flash.enabled = k > 0f;
        if (k <= 0f) return;
        Color c = Palette.Gold;
        c.a = FlashAlpha * k * k;
        _flash.color = c;
    }

    // ——— Раскладка ———

    private float _barScale = 1f;

    private void PlaceBar()
    {
        Rect r = _root.rect;
        bool landscape = r.width > r.height;
        _barScale = (landscape ? LandscapeScale : 1f) * Mathf.Min(1f, r.width / (Width + 60f));
        float safe = Screen.height > 0 ? Screen.safeArea.yMin / Screen.height * r.height : 0f;
        var at = new Vector2(0f, safe + Bottom * (landscape ? LandscapeScale : 1f));
        if (_bar.anchoredPosition != at) _bar.anchoredPosition = at;
    }

    private void SetBarBeat(float beat)
    {
        float s = _barScale * beat;
        if (!Mathf.Approximately(_bar.localScale.x, s)) _bar.localScale = new Vector3(s, s, 1f);
    }

    private static void SetColor(Graphic g, Color c) { if (g.color != c) g.color = c; }

    // ——— Сборка ———

    private void Build(int cells)
    {
        _flash = NewSlab("Flash", _root, Palette.Gold, -1f);
        Stretch(_flash.rectTransform);
        _flash.enabled = false;

        for (int i = 0; i < 4; i++)
        {
            _frame[i] = NewSlab("Frame" + i, _root, Palette.Gold, -1f);
            var rt = _frame[i].rectTransform;
            bool horizontal = i < 2;
            float edge = i == 1 || i == 3 ? 1f : 0f;
            rt.anchorMin = horizontal ? new Vector2(0f, edge) : new Vector2(edge, 0f);
            rt.anchorMax = horizontal ? new Vector2(1f, edge) : new Vector2(edge, 1f);
            rt.pivot = horizontal ? new Vector2(0.5f, edge) : new Vector2(edge, 0.5f);
        }
        ShowFrame(0f);

        _bar = NewRect("Bar", _root);
        _bar.anchorMin = _bar.anchorMax = _bar.pivot = new Vector2(0.5f, 0f);
        _bar.sizeDelta = new Vector2(Width, Height);
        _back = NewSlab("Back", _bar, Palette.Slab, 14f);
        Stretch(_back.rectTransform);

        _innerWidth = Width - 2f * Side;
        _name = NewText("Name", "title", 34f, TextAlignmentOptions.Left);
        Place(_name.rectTransform, Side, 6f, _innerWidth * 0.36f, LabelHeight);
        _hint = NewText("Hint", "scoreText", 28f, TextAlignmentOptions.Right);
        Place(_hint.rectTransform, Side + _innerWidth * 0.38f, 6f, _innerWidth * 0.62f, LabelHeight);

        _cells = new Image[cells];
        float step = (_innerWidth + CellGap) / cells;
        for (int i = 0; i < cells; i++)
        {
            _cells[i] = NewSlab("Cell" + i, _bar, Palette.Track, CellLean);
            Place(_cells[i].rectTransform, Side + step * i, Height - CellHeight - 12f, step - CellGap, CellHeight);
            // Растёт из центра клетки
            _cells[i].rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _cells[i].rectTransform.anchoredPosition += new Vector2((step - CellGap) * 0.5f, -CellHeight * 0.5f);
        }
        _fill = NewSlab("Fill", _bar, Palette.Ink, CellLean);
        Place(_fill.rectTransform, Side, Height - CellHeight - 12f, _innerWidth, CellHeight);
        _fill.enabled = false;
        _bar.gameObject.SetActive(false);
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    /// <param name="lean">Меньше нуля — ровный прямоугольник без скоса.</param>
    private static Image NewSlab(string name, Transform parent, Color color, float lean)
    {
        var image = NewRect(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        if (lean >= 0f) image.gameObject.AddComponent<SlantShape>().Set(lean, lean);
        return image;
    }

    private TextMeshProUGUI NewText(string name, string styleId, float size, TextAlignmentOptions alignment)
    {
        var tmp = NewRect(name, _bar).gameObject.AddComponent<TextMeshProUGUI>();
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMax = size;
        tmp.fontSizeMin = size * 0.5f;
        var tag = tmp.gameObject.AddComponent<TypeRoleTag>();
        tag.styleId = styleId;
        tag.Apply();
        return tmp;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    /// <summary>Место от левого верхнего угла родителя.</summary>
    private static void Place(RectTransform rt, float left, float top, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(left, -top);
        rt.sizeDelta = new Vector2(width, height);
    }
}
