#if STORE_YANDEX || (UNITY_EDITOR && YandexGamesPlatform_yg)
using System;
using UnityEngine;
using YG;

/// <summary>
/// IAdsService поверх PluginYG2 — зеркало YandexMobileAdsService (RuStore).
/// Контракт AdsFlow сохранён:
/// • ShowInterstitial(): false = не показываем (AdsFlow идёт домой мгновенно); true = показ,
///   InterstitialClosed придёт РОВНО один раз (закрытие / ошибка / watchdog).
/// • ShowRewarded(cb): cb ровно один раз; true — только при выданной награде.
///   Награда (onRewardAdv) приходит ДО закрытия — копим флаг, отдаём результат по закрытию.
/// • У Яндекса нет «загружен ли rewarded» — показ всегда пробуется, отказ придёт ошибкой.
/// • Sticky площадка всегда активна, включая меню и паузу. GameManager Show/Hide-вызовы
///   не выключают рекламу.
/// Мьют/пауза игры — НЕ здесь (AdsFlow), автопауза плагина в InfoYG выключена.
/// </summary>
public sealed class YandexGamesAdsService : IAdsService, IDisposable
{
    private const float InterstitialOpenWatchdog = 4f; // плагин молча не открыл рекламу → не вешаем «Домой»
    private const float RewardedOpenWatchdog = 30f; // даём медленному SDK открыть показ; без open завершаем без награды
    private const float RewardedRetryCooldown = 15f;

    public event Action InterstitialClosed;
    public bool IsRewardedReady => YG2.isSDKEnabled && !YG2.nowAdsShow && !_rewarded.IsPending &&
                                   !_rewarded.IsQuarantined(Time.realtimeSinceStartupAsDouble);

    private bool _interShowing, _interOpened;
    private bool _rewardedOpened;
    private int _rewardAttempt;
    private readonly RewardedAdCompletion _rewarded = new RewardedAdCompletion();
    private Coroutine _watchdog, _rewardWatchdog;

    private bool _stickyActiveRequested;

    public YandexGamesAdsService()
    {
        SubscribeToAdEvents();
        if (YG2.isSDKEnabled) KeepStickyActive();
        else YG2.onGetSDKData += OnSdkReady;

        string platformName = YG2.infoYG?.Basic?.platform?.NameBase() ?? "unknown";
        Debug.Log($"[YandexGames] Ads service installed; PluginYG platform={platformName}, SDK ready={YG2.isSDKEnabled}, " +
                  "reward source=opened SDK callback + matching reward ID, sticky=always active.");
    }

    public void Dispose()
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
        YG2.onErrorRewardedAdv += OnRewardedError;
    }

    private void UnsubscribeFromAdEvents()
    {
        YG2.onOpenInterAdv -= OnInterOpened;
        YG2.onCloseInterAdv -= OnInterClosed;
        YG2.onErrorInterAdv -= OnInterClosed;
        YG2.onOpenRewardedAdv -= OnRewardedOpened;
        YG2.onRewardAdv -= OnReward;
        YG2.onCloseRewardedAdv -= OnRewardedClosed;
        YG2.onErrorRewardedAdv -= OnRewardedError;
    }

    private void OnSdkReady()
    {
        YG2.onGetSDKData -= OnSdkReady;
        KeepStickyActive();
    }

    // ——— Interstitial (raw-показ; частотная формула — в AdsFlow) ———

    public bool ShowInterstitial()
    {
        if (!YG2.isSDKEnabled || YG2.nowAdsShow || _interShowing) return false;
        if (!YG2.isTimerAdvCompleted)
        {
            // Таймер плагина/Яндекса не вышел: InterstitialAdvShow() молча ничего не покажет
            // и события не пришлёт → без этой проверки GameUI ждал бы InterstitialClosed вечно.
            Debug.Log("[YandexGames] Interstitial: таймер плагина не вышел — домой без рекламы.");
            return false;
        }

        _interShowing = true;
        _interOpened = false;
        Debug.Log("[YandexGames] Показ interstitial…");
        SubscribeToAdEvents();
        YG2.InterstitialAdvShow();

        _watchdog = YandexGamesRuntime.Ensure().RunAfter(InterstitialOpenWatchdog, () =>
        {
            if (_interShowing && !_interOpened)
            {
                Debug.LogWarning("[YandexGames] Interstitial не открылся за 4 с — считаем закрытым.");
                OnInterClosed();
            }
        });
        return true;
    }

    private void OnInterOpened() => _interOpened = true;

    private void OnInterClosed()
    {
        if (!_interShowing) return; // событие уже обработано (дедуп close/error/watchdog)
        _interShowing = false;
        if (_watchdog != null && YandexGamesRuntime.Instance != null)
            YandexGamesRuntime.Instance.StopCoroutine(_watchdog);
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
            Debug.Log("[YandexGames] Rewarded: SDK не готов / реклама уже идёт — onResult(false).");
            onResult(false);
            return;
        }
        string rewardId = "continue-" + (++_rewardAttempt);
        _rewarded.Begin(rewardId, onResult);
        _rewardedOpened = false;
        Debug.Log("[YandexGames] Показ rewarded…");
        _rewardWatchdog = YandexGamesRuntime.Ensure().RunAfter(RewardedOpenWatchdog, () =>
        {
            if (_rewarded.IsPending && !_rewardedOpened)
            {
                Debug.LogWarning("[YandexGames] Rewarded SDK did not open within 30 s; denying reward and quarantining late callbacks.");
                _rewarded.QuarantineFor(Time.realtimeSinceStartupAsDouble, RewardedRetryCooldown);
                CompleteRewardedFailure();
            }
        });

        try
        {
            SubscribeToAdEvents();
            YG2.RewardedAdvShow(rewardId);
        }
        catch (Exception ex)
        {
            Debug.LogError("[YandexGames] Не удалось вызвать rewarded: " + ex.Message);
            OnRewardedError();
        }
    }

    private void OnRewardedOpened()
    {
        if (_rewarded.IsPending && !_rewarded.IsQuarantined(Time.realtimeSinceStartupAsDouble))
        {
            _rewardedOpened = true;
            Debug.Log("[YandexGames] Rewarded SDK open received for active request.");
        }
    }

    private void OnReward(string id)
    {
        if (!_rewardedOpened)
        {
            Debug.LogWarning("[YandexGames] Ignored reward callback before SDK open.");
            return;
        }

        if (!_rewarded.RegisterReward(id))
            Debug.LogWarning("[YandexGames] Ignored reward callback with no matching active request ID.");
        else
            Debug.Log("[YandexGames] Matching SDK reward callback received after open.");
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

    private void OnRewardedError()
    {
        if (_rewarded.IsQuarantined(Time.realtimeSinceStartupAsDouble))
        {
            _rewarded.ReleaseQuarantine();
            return;
        }

        CompleteRewardedFailure();
    }

    private void CompleteRewardedRequest()
    {
        if (!_rewarded.IsPending) return; // колбэк строго один раз
        if (_rewardWatchdog != null && YandexGamesRuntime.Instance != null)
            YandexGamesRuntime.Instance.StopCoroutine(_rewardWatchdog);
        _rewardWatchdog = null;
        bool rewarded = _rewarded.Complete();
        _rewardedOpened = false;
        Debug.Log($"[YandexGames] Rewarded результат: {(rewarded ? "НАГРАДА выдана" : "без награды/ошибка")}.");
    }

    private void CompleteRewardedFailure()
    {
        if (!_rewarded.IsPending) return;
        if (_rewardWatchdog != null && YandexGamesRuntime.Instance != null)
            YandexGamesRuntime.Instance.StopCoroutine(_rewardWatchdog);
        _rewardWatchdog = null;
        _rewardedOpened = false;
        _rewarded.Fail();
        Debug.Log("[YandexGames] Rewarded terminal error/no-open: reward denied.");
    }

    // ——— Sticky-баннер: always-on ———

    public void ShowBanner() => KeepStickyActive();

    public void HideBanner() => KeepStickyActive();

    private void KeepStickyActive()
    {
        if (!YG2.isSDKEnabled || _stickyActiveRequested) return;
        _stickyActiveRequested = true;
        YG2.StickyAdActivity(true);
        Debug.Log("[YandexGames] Sticky requested active; GameManager ShowBanner/HideBanner visibility is ignored.");
    }
}
#endif
