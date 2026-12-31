#if STORE_RUSTORE
using System;
using System.Collections;
using UnityEngine;
using YG;

/// <summary>
/// IAdsService поверх PluginYG2 (интеграция Yandex Mobile Ads, РСЯ) — платформенный слой RuStore.
/// Собственного доступа к Yandex Mobile Ads SDK здесь НЕТ: только публичное API YG2 и его события.
/// Контракт AdsFlow сохранён:
/// • ShowInterstitial(): false = рекламу не показываем (AdsFlow идёт домой мгновенно, без ожидания);
///   true = показ, InterstitialClosed придёт РОВНО один раз (закрытие / ошибка / watchdog).
/// • ShowRewarded(cb): cb ровно один раз; true — только при реально выданной награде.
///   Награда (onRewardAdv) приходит ДО закрытия — копим флаг, результат отдаём по закрытию/ошибке.
/// • Баннер = модуль BannerAdv плагина (bottom). Показ НЕ автоматический (§4.5/§5): видимостью
///   владеет GameManager, сервис лишь применяет запрошенное состояние (wanted-флаг переживает
///   неготовность SDK и применяется в onGetSDKData).
/// Мьют/пауза игры — НЕ здесь (AdsFlow), автопауза плагина в InfoYG выключена (autoPauseGame: 0).
/// Живёт на DontDestroyOnLoad-объекте, регистрируется RuStoreInstaller (BeforeSceneLoad).
/// </summary>
public class YandexMobileAdsService : MonoBehaviour, IAdsService
{
    private const float InterstitialOpenWatchdog = 4f; // плагин молча не открыл рекламу → не вешаем «Домой»
    private const float RewardedShowWatchdog = 30f;    // даём YMA время открыть показ; молчаливый отказ завершится без награды
    private const float RewardedRetryCooldown = 15f;

    public event Action InterstitialClosed;

    // В Яндексе нет честного «загружен ли rewarded»: оцениваем готовность по SDK/занятости показа.
    // Если реклама не загрузится — YG2 пришлёт onErrorRewardedAdv и onResult(false).
    public bool IsRewardedReady => YG2.isSDKEnabled && !YG2.nowAdsShow && !_rewarded.IsPending &&
                                   !_rewarded.IsQuarantined(Time.realtimeSinceStartupAsDouble);

    private bool _interShowing, _interOpened;
    private bool _rewardedOpened;
    private int _rewardAttempt;
    private readonly RewardedAdCompletion _rewarded = new RewardedAdCompletion();
    private Coroutine _watchdog, _rewardWatchdog;

    // Баннер: запрошенная играем видимость хранится отдельно от применённой к SDK —
    // запрос, пришедший до готовности SDK, не теряется (применяется в OnSdkReady).
    private bool _wantVisible;
    private bool _bannerApplied, _bannerShown;

    private void Awake()
    {
        SubscribeToAdEvents();
        // §4.5/§5: никакого автопоказа — по умолчанию баннер скрыт (меню первым),
        // показ запрашивает GameManager при входе в геймплей. SDK не готов → запрос подождёт OnSdkReady.
        if (YG2.isSDKEnabled) ApplyBanner();
        else YG2.onGetSDKData += OnSdkReady;
    }

    private void OnDestroy()
    {
        UnsubscribeFromAdEvents();
        YG2.onGetSDKData -= OnSdkReady;
    }

    /// <summary>
    /// Подписка без дублей, повторяется перед каждым показом. В редакторе YG2.Initialize обнуляет
    /// события плагина и стоит на том же BeforeSceneLoad, что и установщик сервиса, а порядок между
    /// ними Unity не гарантирует: подписка из Awake/конструктора могла пропасть, и награда не доходила.
    /// </summary>
    private void SubscribeToAdEvents()
    {
        UnsubscribeFromAdEvents();
        YG2.onOpenInterAdv += OnInterOpened;
        YG2.onCloseInterAdv += OnInterClosed;
        YG2.onErrorInterAdv += OnInterClosed;
        YG2.onOpenRewardedAdv += OnRewardedOpened;
        YG2.onRewardAdv += OnReward;
        YG2.onCloseRewardedAdv += OnRewardedClosed;
        YG2.onErrorRewardedAdv += OnRewardedClosed;
    }

    private void UnsubscribeFromAdEvents()
    {
        YG2.onOpenInterAdv -= OnInterOpened;
        YG2.onCloseInterAdv -= OnInterClosed;
        YG2.onErrorInterAdv -= OnInterClosed;
        YG2.onOpenRewardedAdv -= OnRewardedOpened;
        YG2.onRewardAdv -= OnReward;
        YG2.onCloseRewardedAdv -= OnRewardedClosed;
        YG2.onErrorRewardedAdv -= OnRewardedClosed;
    }

    private void OnSdkReady()
    {
        YG2.onGetSDKData -= OnSdkReady;
        ApplyBanner(); // применит ровно то состояние, что успел запросить GameManager
    }

    // ——— Interstitial (raw-показ; частотная формула — в AdsFlow) ———

    public bool ShowInterstitial()
    {
        if (!YG2.isSDKEnabled || YG2.nowAdsShow || _interShowing) return false;
        if (!YG2.isTimerAdvCompleted)
        {
            // InterstitialAdvShow() при не вышедшем таймере плагина молча ничего не покажет
            // и события не пришлёт → без этой проверки GameUI ждал бы InterstitialClosed вечно.
            Debug.Log("[YandexAds] Interstitial: таймер плагина не вышел — домой без рекламы.");
            return false;
        }

        _interShowing = true;
        _interOpened = false;
        Debug.Log("[YandexAds] Показ interstitial…");
        SubscribeToAdEvents();
        YG2.InterstitialAdvShow();

        // Реклама могла не открыться и промолчать (нет загрузки / ошибка без колбэка).
        _watchdog = StartCoroutine(WatchdogRoutine());
        return true;
    }

    private IEnumerator WatchdogRoutine()
    {
        yield return new WaitForSecondsRealtime(InterstitialOpenWatchdog);
        if (_interShowing && !_interOpened)
        {
            Debug.LogWarning("[YandexAds] Interstitial не открылся за 4 с — считаем закрытым (игра не подвиснет).");
            OnInterClosed();
        }
    }

    private void OnInterOpened() => _interOpened = true;

    private void OnInterClosed()
    {
        if (!_interShowing) return; // дедуп: закрытие / ошибка / watchdog дают событие строго один раз
        _interShowing = false;
        if (_watchdog != null) StopCoroutine(_watchdog);
        _watchdog = null;
        InterstitialClosed?.Invoke();
    }

    // ——— Rewarded ———

    public void ShowRewarded(Action<bool> onResult)
    {
        if (onResult == null) return;
        if (!YG2.isSDKEnabled || YG2.nowAdsShow || _rewarded.IsPending ||
            _rewarded.IsQuarantined(Time.realtimeSinceStartupAsDouble))
        {
            Debug.Log("[YandexAds] Rewarded: SDK не готов / реклама уже идёт — onResult(false).");
            onResult(false);
            return;
        }

        string rewardId = "continue-" + (++_rewardAttempt);
        _rewarded.Begin(rewardId, onResult);
        _rewardedOpened = false;
        Debug.Log("[YandexAds] Показ rewarded…");
        _rewardWatchdog = StartCoroutine(RewardedWatchdogRoutine());
        try
        {
            SubscribeToAdEvents();
            YG2.RewardedAdvShow(rewardId);
        }
        catch (Exception ex)
        {
            Debug.LogError("[YandexAds] Не удалось вызвать rewarded: " + ex.Message);
            OnRewardedClosed();
        }
    }

    private IEnumerator RewardedWatchdogRoutine()
    {
        yield return new WaitForSecondsRealtime(RewardedShowWatchdog);
        if (_rewarded.IsPending && !_rewardedOpened)
        {
            Debug.LogWarning("[YandexAds] Rewarded не открылся за 30 с — считаем неудачей (без награды).");
            _rewarded.QuarantineFor(Time.realtimeSinceStartupAsDouble, RewardedRetryCooldown);
            CompleteRewardedRequest();
        }
    }

    private void OnRewardedOpened()
    {
        if (!_rewarded.IsQuarantined(Time.realtimeSinceStartupAsDouble))
            _rewardedOpened = true;
    }

    private void OnReward(string id)
    {
        // Награда приходит ДО закрытия — только копим флаг.
        if (_rewarded.RegisterReward(id))
        {
            Debug.Log("[YandexAds] Rewarded: награда получена.");
        }
    }

    private void OnRewardedClosed()
    {
        if (_rewarded.IsQuarantined(Time.realtimeSinceStartupAsDouble))
        {
            _rewarded.ReleaseQuarantine(); // поздний close/error завершил предыдущий PluginYG request
            return;
        }
        CompleteRewardedRequest();
    }

    private void CompleteRewardedRequest()
    {
        if (!_rewarded.IsPending) return; // колбэк строго один раз
        if (_rewardWatchdog != null) StopCoroutine(_rewardWatchdog);
        _rewardWatchdog = null;
        bool rewarded = _rewarded.Complete();
        Debug.Log($"[YandexAds] Rewarded результат: {(rewarded ? "НАГРАДА выдана" : "без награды/ошибка")}.");
    }

    // ——— Баннер (модуль BannerAdv плагина; на мобильной интеграции YMA — sticky) ———
    // Видимость — только по запросу GameManager (§4.5: баннер виден ровно в геймплее).

    public void ShowBanner()
    {
        _wantVisible = true;
        ApplyBanner();
    }

    public void HideBanner()
    {
        _wantVisible = false;
        ApplyBanner();
    }

    /// <summary>
    /// Применяет запрошенную видимость к SDK. Идемпотентно: на YMA HideBanner = DestroyBanner,
    /// поэтому повторный вызов без смены состояния баннер не пересоздаёт.
    /// </summary>
    private void ApplyBanner()
    {
#if BannerAdv_yg
        if (!YG2.isSDKEnabled) return; // SDK не готов: _wantVisible применится в OnSdkReady
        if (_bannerApplied && _bannerShown == _wantVisible) return; // видимость не менялась — SDK не трогаем
        _bannerApplied = true;
        _bannerShown = _wantVisible;

        if (_wantVisible)
        {
            YG2.SetBannerPosition(YG2.BannerPosition.Bottom);
            YG2.ShowBanner();
            Debug.Log("[YandexAds] Баннер: показ (bottom).");
        }
        else
        {
            YG2.HideBanner();
            Debug.Log("[YandexAds] Баннер: скрыт.");
        }
#else
        _bannerApplied = true;
        _bannerShown = _wantVisible;
        Debug.Log("[YandexAds] Баннер: модуль BannerAdv не установлен — вызов no-op.");
#endif
    }
}
#endif
