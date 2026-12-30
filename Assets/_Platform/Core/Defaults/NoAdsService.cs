#if STORE_ITCH || STORE_NO_ADS
using System;
using UnityEngine;

/// <summary>
/// Площадка без рекламы: itch.io и любой профиль с define STORE_NO_ADS.
///
/// Показов нет, но награды остаются доступны: кнопка даёт награду сразу.
/// Interstitial и баннер ничего не делают. Подписи и значки рекламы убирает AdsFlow.RewardIsFree.
/// </summary>
public sealed class NoAdsService : IAdsService
{
#if STORE_NO_ADS
    // Новой площадке без рекламы хватает define в профиле. itch.io регистрирует сервис в ItchInstaller.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install() => PlatformServices.Register((IAdsService)new NoAdsService());
#endif

#pragma warning disable CS0067 // interstitial не показывается by design — событие не стреляет никогда
    public event Action InterstitialClosed;
#pragma warning restore CS0067

    public bool IsRewardedReady => true;

    public bool ShowInterstitial() => false;

    public void ShowRewarded(Action<bool> onResult)
    {
        Debug.Log("[Platform] Площадка без рекламы: награда выдана сразу.");
        onResult?.Invoke(true);
    }

    public void ShowBanner() { }

    public void HideBanner() { }
}
#endif
