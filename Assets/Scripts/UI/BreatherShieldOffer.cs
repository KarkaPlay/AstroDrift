using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Щит за рекламу в передышке между секторами: не больше одного предложения за забег.
/// Игру не останавливает: кнопка висит под верхней плашкой, вдали от больших пальцев, и уходит
/// вместе с передышкой. Мир замирает только на время ролика, после него короткая неуязвимость.
/// </summary>
public sealed class BreatherShieldOffer : MonoBehaviour
{
    // Единицы канваса
    private const float Width = 620f;
    private const float Height = 132f;
    private const float Top = 370f;             // под строкой этапов
    private const float LandscapeScale = 0.65f; // как HudResponsiveLayout
    private const float TimerHeight = 10f;
    private const float ShowDelay = 1.4f;       // сначала плашка «передышка», потом предложение
    private const float SlideTime = 0.2f;
    private const float ResumeGrace = 1.5f;

    private GameConfig _config;
    private RectTransform _root;
    private RectTransform _plate;
    private CanvasGroup _group;
    private Image _timer;
    private TextMeshProUGUI _title;
    private TextMeshProUGUI _caption;

    private float _lastRunTime;
    private bool _offered;   // в этом забеге уже предлагали
    private bool _open;
    private static bool _adRunning;
    private float _openTime;
    private float _life = 1f;

    /// <summary>Идёт ролик: пауза не должна разморозить мир под рекламой.</summary>
    public static bool AdRunning => _adRunning;

    public static BreatherShieldOffer Create(Transform canvas, GameConfig config)
    {
        if (canvas == null || config == null || !config.breatherShieldAd) return null;
        _adRunning = false; // статика переживает Play Mode без перезагрузки домена
        var rt = NewRect("BreatherShieldOffer", canvas);
        rt.SetAsFirstSibling(); // под паузой, выбором модуля и меню
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var offer = rt.gameObject.AddComponent<BreatherShieldOffer>();
        offer._root = rt;
        offer._config = config;
        offer.Build();
        return offer;
    }

    private void Update()
    {
        if (_adRunning) return;
        var gm = GameManager.Instance;
        if (gm == null) return;
        if (gm.RunTime < _lastRunTime) _offered = false; // начался новый забег
        _lastRunTime = gm.RunTime;

        var sector = SectorDirector.Instance;
        bool breather = gm.State == GameState.Playing && sector != null && sector.CurrentPhase == SectorDirector.Phase.Breather;
        if (!breather) { Close(); return; }

        if (!_open)
        {
            if (!TimeFreeze.Frozen && CanOffer(sector)) Open(sector);
            return;
        }
        // Пауза и выбор модуля поверх: не нажимается, время стоит вместе с миром
        _group.interactable = _group.blocksRaycasts = !TimeFreeze.Frozen;
        _openTime += Time.deltaTime;
        Place();
        float left = Mathf.Clamp01(1f - _openTime / _life);
        _timer.rectTransform.sizeDelta = new Vector2(Mathf.Round((Width - 48f) * left), TimerHeight);
    }

    private bool CanOffer(SectorDirector sector)
    {
        var ads = AdsFlow.Instance;
        var pickups = PickupManager.Instance;
        return !_offered && sector.SectorIndex + 1 >= _config.breatherShieldAdSector && sector.PhaseElapsed >= ShowDelay
            && sector.PhaseLeft > 3f // после «Продолжить» в конце передышки нажать уже не успеть
            && pickups != null && pickups.CanAddShield && ads != null && ads.IsRewardedReady;
    }

    private void Open(SectorDirector sector)
    {
        _offered = true;
        _open = true;
        _openTime = 0f;
        _life = Mathf.Max(0.5f, sector.PhaseLeft);
        _title.text = Text("breather_shield_cta", "+1 SHIELD");
        _caption.text = AdsFlow.RewardIsFree ? Text("breather_shield_free", "FREE") : Text("reroll_caption", "WATCH AD");
        _plate.gameObject.SetActive(true);
        Place();
        Analytics.Log("breather_shield_offered", Data(sector));
    }

    private void Close()
    {
        if (!_open) return;
        _open = false;
        _plate.gameObject.SetActive(false);
    }

    private void OnTapped()
    {
        var gm = GameManager.Instance;
        var ads = AdsFlow.Instance;
        if (!_open || _adRunning || TimeFreeze.Frozen || gm == null || gm.State != GameState.Playing || ads == null) return;

        _adRunning = true;
        Close();
        TimeFreeze.Freeze();
        PlatformServices.Lifecycle.GameplayStop();
        gm.SetPausedBanner(true);
        Analytics.Log("breather_shield_ad_started", Data(SectorDirector.Instance));
        ads.ShowRewarded(ok =>
        {
            _adRunning = false;
            TimeFreeze.Unfreeze();
            PlatformServices.Lifecycle.GameplayStart();
            gm.SetPausedBanner(false);
            if (ShipController.Instance != null) ShipController.Instance.SetInvulnerable(ResumeGrace);
            Analytics.Log(ok ? "breather_shield_ad_completed" : "breather_shield_ad_aborted");
            if (!ok) return;
            PickupManager.Instance?.AddShieldFromAd();
            AudioManager.Instance?.PlayPickup();
        });
    }

    private static Dictionary<string, object> Data(SectorDirector sector) => new Dictionary<string, object>
    {
        { "sector", sector != null ? sector.SectorIndex + 1 : 0 },
        { "shield", PickupManager.Instance != null ? PickupManager.Instance.ShieldCharges : 0 },
    };

    private static string Text(string key, string fallback)
    {
        string text = L10n.Get(key);
        return string.IsNullOrEmpty(text) ? fallback : text;
    }

    // ——— Вид ———

    private void Place()
    {
        Rect r = _root.rect;
        float scale = (r.width > r.height ? LandscapeScale : 1f) * Mathf.Min(1f, r.width / (Width + 60f));
        float safe = Screen.height > 0 ? (1f - Screen.safeArea.yMax / Screen.height) * r.height : 0f;
        float k = 1f - Mathf.Clamp01(_openTime / SlideTime);
        _plate.anchoredPosition = new Vector2(0f, -safe - Top * scale + 60f * k * k);
        _plate.localScale = new Vector3(scale, scale, 1f);
        _group.alpha = 1f - k;
    }

    private void Build()
    {
        _plate = NewRect("Plate", _root);
        _plate.anchorMin = _plate.anchorMax = _plate.pivot = new Vector2(0.5f, 1f);
        _plate.sizeDelta = new Vector2(Width, Height);
        _group = _plate.gameObject.AddComponent<CanvasGroup>();

        var back = _plate.gameObject.AddComponent<Image>();
        back.color = Palette.PickupShield;
        _plate.gameObject.AddComponent<SlantShape>().Set(26f, 26f);
        var button = _plate.gameObject.AddComponent<Button>();
        button.targetGraphic = back;
        button.navigation = new Navigation { mode = Navigation.Mode.None }; // пробел и геймпад не должны запускать рекламу
        button.onClick.AddListener(OnTapped);

        _title = NewText("Title", "title", 56f, 14f, 62f);
        _caption = NewText("Caption", "scoreText", 26f, 74f, 34f);

        var timer = NewRect("Timer", _plate);
        timer.anchorMin = timer.anchorMax = timer.pivot = new Vector2(0.5f, 0f);
        timer.anchoredPosition = new Vector2(0f, 8f);
        _timer = timer.gameObject.AddComponent<Image>();
        _timer.color = Palette.Ink;
        _timer.raycastTarget = false;
        _plate.gameObject.SetActive(false);
    }

    private TextMeshProUGUI NewText(string name, string styleId, float size, float top, float height)
    {
        var rt = NewRect(name, _plate);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -top);
        rt.sizeDelta = new Vector2(Width - 90f, height);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.color = Palette.Ink;
        tmp.alignment = TextAlignmentOptions.Center;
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

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
}
