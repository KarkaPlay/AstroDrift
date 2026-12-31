using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Этапы забега в HUD (Docs/Art/SectorHud.md): строка под верхней плашкой с текущим сектором,
/// прогрессом и следующим сектором, и плашка объявлений, которая выезжает поверх этой строки.
/// Сама читает SectorDirector: смена сектора — большая белая плашка, событие и передышка —
/// плашка в высоту строки, чтобы не закрывать летящую навстречу стену.
/// Время игровое: на паузе и выборе модуля плашка замирает вместе с миром.
/// </summary>
public sealed class SectorHudView : MonoBehaviour
{
    // Единицы канваса; ось X идёт вдоль скошенного края верхней плашки
    private const float Tilt = 3.2f;          // как нижний край ScoreHudPanel (CardFill)
    private const float TopGap = 12f;         // под полосой опыта
    private const float RowHeight = 128f;
    private const float Side = 40f;
    private const float PlateWidth = 100f;
    private const float PlateHeight = 80f;
    private const float PlateTop = 24f;
    private const float PlateLean = 16f;
    private const float PlateIcon = 60f;
    private const float TrackInset = Side + PlateWidth + 16f;
    private const float TrackTop = 80f;
    private const float TrackHeight = 20f;
    private const float SegmentGap = 6f;

    private const float SectorBandHeight = 300f;
    private const float SlideIn = 0.22f;
    private const float SlideOut = 0.24f;
    private const float SectorHold = 2.1f;
    private const float StripHold = 1.3f;
    private const float LateLimit = 3f;       // HUD появился посреди фазы (Continue): не объявляем заново

    private sealed class Segment
    {
        public Image track;
        public Image fill;
        public float width;
        public float shown = -1f;
    }

    private RectTransform _rt;
    private RectTransform _panel;
    private readonly Segment[] _segments = new Segment[3];
    private Image _currentIcon;
    private Image _nextPlate;
    private Image _nextIcon;
    private RectTransform _nextPlateRt;
    private TextMeshProUGUI _currentLabel;
    private TextMeshProUGUI _nextLabel;

    private RectTransform _band;
    private Image _bandFill;
    private GameObject _sectorContent;
    private RectTransform _sectorPlate;
    private Image _sectorIcon;
    private TextMeshProUGUI _sectorNumber;
    private TextMeshProUGUI _sectorName;
    private TextMeshProUGUI _stripText;

    private Vector2 _laidOutFor;
    private int _shownSector = -1;
    private SectorDirector.Phase _shownPhase;
    private bool _textsPending;
    private float _bandTime = -1f;            // меньше нуля — плашки нет
    private float _bandHold;
    private float _bandTravel;

    public static SectorHudView Create(Transform hudPanel)
    {
        if (hudPanel == null) return null;
        var rt = NewRect("SectorHud", hudPanel);
        rt.SetAsFirstSibling(); // плашка объявлений выезжает из-под верхней плашки, счёт и пауза остаются сверху
        var view = rt.gameObject.AddComponent<SectorHudView>();
        view._rt = rt;
        view._panel = (RectTransform)hudPanel;
        view.Build();
        return view;
    }

    private void OnDisable()
    {
        // HUD гаснет на смерти и в меню: следующий показ начинается с чистого листа.
        _shownSector = -1;
        HideBand();
    }

    // ——— Состояние ———

    private void Update()
    {
        var director = SectorDirector.Instance;
        bool running = director != null && director.Current != null;
        if (_rt.localScale.x > 0.5f != running) _rt.localScale = running ? Vector3.one : Vector3.zero;
        if (!running) return;

        Layout(director);
        if (_shownSector != director.SectorIndex || _shownPhase != director.CurrentPhase) OnPhaseChanged(director);
        else if (_textsPending) FillTexts(director); // таблица строк догрузилась позже HUD

        FillTrack(director);
        PulseNext(director);
        TickBand();
    }

    private void OnPhaseChanged(SectorDirector director)
    {
        bool sectorChanged = _shownSector != director.SectorIndex;
        _shownSector = director.SectorIndex;
        _shownPhase = director.CurrentPhase;

        bool breather = _shownPhase == SectorDirector.Phase.Breather;
        SetIcon(_currentIcon, director.Current);
        SetIcon(_nextIcon, director.Next);
        SetIcon(_sectorIcon, director.Current);
        // В передышке следующий сектор загорается: пора готовиться.
        _nextPlate.color = breather ? Color.white : Palette.Slab;
        _nextIcon.color = breather ? Palette.Ink : Palette.SecondaryText;
        _nextLabel.color = breather ? Color.white : Palette.SecondaryText;
        FillTexts(director);

        if (director.PhaseElapsed > LateLimit) return;
        if (sectorChanged && _shownPhase == SectorDirector.Phase.Flight)
        {
            // Первый сектор не объявляем: в эти секунды игрок читает подсказку управления.
            if (_shownSector > 0) ShowBand(true, Color.white, SectorHold);
        }
        else if (_shownPhase == SectorDirector.Phase.Event) ShowBand(false, Palette.PosterRed, StripHold);
        else if (breather) ShowBand(false, director.ShieldRestored ? Palette.PickupShield : Color.white, StripHold);
    }

    private void FillTexts(SectorDirector director)
    {
        int number = director.SectorIndex + 1;
        string current = L10n.Get(director.Current.nameKey);
        string next = L10n.Get(director.Next.nameKey);
        _textsPending = string.IsNullOrEmpty(current);
        current = string.IsNullOrEmpty(current) ? director.Current.id.ToUpperInvariant() : current;
        next = string.IsNullOrEmpty(next) ? director.Next.id.ToUpperInvariant() : next;

        _currentLabel.text = number + ". " + current;
        _nextLabel.text = L10n.GetFormatted("sector_next", next) ?? "NEXT: " + next;
        _sectorNumber.text = L10n.GetFormatted("sector_number", number) ?? "SECTOR " + number;
        _sectorName.text = current;
        _stripText.text = director.CurrentPhase == SectorDirector.Phase.Breather
            ? director.ShieldRestored ? L10n.Get("sector_breather_shield") ?? "SHIELD RESTORED" : L10n.Get("sector_breather") ?? "BREATHER"
            : L10n.Get(director.EventKey) ?? "WARNING!";
    }

    private static void SetIcon(Image image, SectorDef def)
    {
        image.sprite = def.icon;
        image.enabled = def.icon != null;
    }

    private void FillTrack(SectorDirector director)
    {
        float from = 0f;
        for (int i = 0; i < _segments.Length; i++)
        {
            var s = _segments[i];
            float to = SegmentEnd(director, i);
            float k = to > from ? Mathf.Clamp01((director.Progress01 - from) / (to - from)) : 0f;
            // Шаг в целую единицу: канвас не перестраивается каждый кадр
            float width = Mathf.Round(k * s.width);
            if (!Mathf.Approximately(width, s.shown))
            {
                s.shown = width;
                s.fill.enabled = width > 0f;
                s.fill.rectTransform.sizeDelta = new Vector2(width, TrackHeight);
            }
            from = to;
        }
    }

    private static float SegmentEnd(SectorDirector director, int index)
        => index == 0 ? director.EventStart01 : index == 1 ? director.BreatherStart01 : 1f;

    private void PulseNext(SectorDirector director)
    {
        float scale = director.CurrentPhase == SectorDirector.Phase.Breather
            ? 1f + 0.12f * Mathf.Abs(Mathf.Sin(director.PhaseElapsed * Mathf.PI)) : 1f;
        if (!Mathf.Approximately(_nextPlateRt.localScale.x, scale)) _nextPlateRt.localScale = new Vector3(scale, scale, 1f);
    }

    // ——— Плашка объявлений ———

    private void ShowBand(bool sector, Color color, float hold)
    {
        _bandFill.color = color;
        _sectorContent.SetActive(sector);
        _stripText.gameObject.SetActive(!sector);
        _band.sizeDelta = new Vector2(_band.sizeDelta.x, sector ? SectorBandHeight : RowHeight);
        _bandHold = hold;
        _bandTime = 0f;
        PlaceBand(-_bandTravel);
        _band.gameObject.SetActive(true);
        if (sector) AudioManager.Instance?.PlayPerkLevelUp();
    }

    private void TickBand()
    {
        if (_bandTime < 0f) return;
        _bandTime += Time.deltaTime;
        float leaving = _bandTime - SlideIn - _bandHold;
        if (leaving >= SlideOut) { HideBand(); return; }

        // Въезд слева с торможением, выезд вправо с разгоном
        float enter = 1f - Mathf.Clamp01(_bandTime / SlideIn);
        float exit = Mathf.Clamp01(leaving / SlideOut);
        PlaceBand(_bandTravel * (exit * exit - enter * enter * enter));

        // Иконка нового сектора «садится» на плашку
        float punch = 1f - Mathf.Clamp01((_bandTime - SlideIn * 0.5f) / 0.3f);
        float scale = 1f + 0.45f * punch * punch;
        _sectorPlate.localScale = new Vector3(scale, scale, 1f);
    }

    private void PlaceBand(float x) => _band.anchoredPosition = new Vector2(x, 0f);

    private void HideBand()
    {
        _bandTime = -1f;
        if (_band != null) _band.gameObject.SetActive(false);
    }

    // ——— Раскладка ———

    private void Layout(SectorDirector director)
    {
        var screen = (RectTransform)_panel.parent;
        var key = new Vector2(_panel.rect.width, screen.rect.width / Mathf.Max(0.01f, _panel.localScale.x));
        if (key == _laidOutFor) return;
        _laidOutFor = key;

        float length = key.x / Mathf.Cos(Tilt * Mathf.Deg2Rad);
        _rt.sizeDelta = new Vector2(length, RowHeight);
        // Плашка идёт через весь экран, в том числе в ландшафте, где HUD узкий и стоит по центру
        _bandTravel = Mathf.Max(key.x, key.y) + 600f;
        _band.sizeDelta = new Vector2(_bandTravel, _band.sizeDelta.y);
        ((RectTransform)_sectorContent.transform).sizeDelta = new Vector2(length, SectorBandHeight);
        _stripText.rectTransform.sizeDelta = new Vector2(length - 2f * Side, RowHeight);
        _sectorName.rectTransform.sizeDelta = new Vector2(length - 300f - Side, 130f);

        float track = length - 2f * TrackInset;
        float from = 0f;
        for (int i = 0; i < _segments.Length; i++)
        {
            var s = _segments[i];
            float to = SegmentEnd(director, i);
            float left = track * from + (i > 0 ? SegmentGap * 0.5f : 0f);
            float right = track * to - (i < 2 ? SegmentGap * 0.5f : 0f);
            s.width = Mathf.Max(0f, right - left);
            s.shown = -1f;
            Place(s.track.rectTransform, TrackInset + left, TrackTop, s.width, TrackHeight);
            Place(s.fill.rectTransform, TrackInset + left, TrackTop, 0f, TrackHeight);
            from = to;
        }
        // «Далее: …» длиннее, ему больше места
        Place(_currentLabel.rectTransform, TrackInset + 4f, 30f, track * 0.43f, 44f);
        Place(_nextLabel.rectTransform, TrackInset + track * 0.45f, 30f, track * 0.55f, 44f);
    }

    // ——— Сборка ———

    private void Build()
    {
        _rt.anchorMin = _rt.anchorMax = Vector2.zero;
        _rt.pivot = new Vector2(0f, 1f);
        _rt.anchoredPosition = new Vector2(0f, -TopGap);
        _rt.localRotation = Quaternion.Euler(0f, 0f, Tilt);

        // Подложка: подписи читаются поверх камней, но камни под ней видны
        var back = NewSlab("Back", _rt, new Color(0.02f, 0.02f, 0.02f, 0.6f), 0f).rectTransform;
        back.anchorMin = Vector2.zero;
        back.anchorMax = Vector2.one;
        back.offsetMin = new Vector2(-8f, 0f);
        back.offsetMax = new Vector2(8f, 0f);

        BuildSegment(0, Color.white, 0.22f);
        BuildSegment(1, Palette.PosterRed, 0.4f);
        BuildSegment(2, Palette.PickupShield, 0.4f);

        var plate = NewSlab("CurrentPlate", _rt, Color.white, PlateLean).rectTransform;
        Place(plate, Side, PlateTop, PlateWidth, PlateHeight);
        _currentIcon = NewIcon(plate, PlateIcon, Palette.Ink);

        _nextPlate = NewSlab("NextPlate", _rt, Palette.Slab, PlateLean);
        _nextPlateRt = _nextPlate.rectTransform;
        _nextPlateRt.anchorMin = _nextPlateRt.anchorMax = new Vector2(1f, 1f);
        _nextPlateRt.pivot = new Vector2(0.5f, 0.5f);
        _nextPlateRt.sizeDelta = new Vector2(PlateWidth, PlateHeight);
        _nextPlateRt.anchoredPosition = new Vector2(-Side - PlateWidth * 0.5f, -PlateTop - PlateHeight * 0.5f);
        _nextIcon = NewIcon(_nextPlateRt, PlateIcon, Palette.SecondaryText);

        _currentLabel = NewText("CurrentLabel", _rt, "scoreText", 30f, TextAlignmentOptions.Left, Color.white);
        _nextLabel = NewText("NextLabel", _rt, "scoreText", 30f, TextAlignmentOptions.Right, Palette.SecondaryText);

        BuildBand();
    }

    private void BuildSegment(int index, Color color, float trackAlpha)
    {
        var dim = color;
        dim.a = trackAlpha;
        _segments[index] = new Segment
        {
            track = NewSlab("Track" + index, _rt, dim, 0f),
            fill = NewSlab("Fill" + index, _rt, color, 0f),
        };
    }

    private void BuildBand()
    {
        _bandFill = NewSlab("Band", _rt, Color.white, 60f);
        _band = _bandFill.rectTransform;
        _band.anchorMin = _band.anchorMax = new Vector2(0.5f, 1f);
        _band.pivot = new Vector2(0.5f, 1f);

        var content = NewRect("Sector", _band);
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        _sectorContent = content.gameObject;

        _sectorPlate = NewSlab("Plate", content, Palette.Ink, 40f).rectTransform;
        _sectorPlate.anchorMin = _sectorPlate.anchorMax = new Vector2(0f, 1f);
        _sectorPlate.sizeDelta = new Vector2(230f, 200f);
        _sectorPlate.anchoredPosition = new Vector2(Side + 115f, -150f);
        _sectorIcon = NewIcon(_sectorPlate, 140f, Color.white);

        _sectorNumber = NewText("Number", content, "title", 58f, TextAlignmentOptions.Left, Palette.Ink);
        Place(_sectorNumber.rectTransform, 300f, 44f, 600f, 70f);
        _sectorName = NewText("Name", content, "title", 96f, TextAlignmentOptions.Left, Palette.Ink);
        Place(_sectorName.rectTransform, 294f, 118f, 700f, 130f);

        _stripText = NewText("Strip", _band, "title", 60f, TextAlignmentOptions.Center, Palette.Ink);
        var strip = _stripText.rectTransform;
        strip.anchorMin = strip.anchorMax = strip.pivot = new Vector2(0.5f, 0.5f);

        HideBand();
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image NewSlab(string name, Transform parent, Color color, float lean)
    {
        var image = NewRect(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        // И без наклона: SlantShape сглаживает края, иначе у повёрнутой строки они лесенкой
        image.gameObject.AddComponent<SlantShape>().Set(lean, lean);
        return image;
    }

    private static Image NewIcon(RectTransform plate, float size, Color color)
    {
        var rt = NewRect("Icon", plate);
        rt.sizeDelta = new Vector2(size, size);
        var image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, string styleId, float size,
                                           TextAlignmentOptions alignment, Color color)
    {
        var tmp = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        // Длинное название ужимается, а не вылезает за плашку
        tmp.enableAutoSizing = true;
        tmp.fontSizeMax = size;
        tmp.fontSizeMin = size * 0.5f;
        var tag = tmp.gameObject.AddComponent<TypeRoleTag>();
        tag.styleId = styleId;
        tag.Apply();
        return tmp;
    }

    /// <summary>Место от левого верхнего угла родителя.</summary>
    private static void Place(RectTransform rt, float left, float top, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(left, -top);
        rt.sizeDelta = new Vector2(width, height);
    }
}
