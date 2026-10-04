#if STORE_ITCH
using System;
using UnityEngine;

/// <summary>
/// Реклама на itch.io: политика «рекламы нет».
///
/// Показов нет, но продуктовые награды остаются доступны на itch: кнопка даёт награду
/// напрямую через этот store-specific policy без SDK. Interstitial/banner всегда no-op.
/// </summary>
public sealed class ItchAdsService : IAdsService
{
#pragma warning disable CS0067 // interstitial не показывается by design — событие не стреляет никогда
    public event Action InterstitialClosed;
#pragma warning restore CS0067

    public bool IsRewardedReady => true;

    public bool ShowInterstitial()
    {
        Debug.Log("[Platform] itch.io: interstitial отключён — показ не выполняется.");
        return false;
    }

    public void ShowRewarded(Action<bool> onResult)
    {
        Debug.Log("[Platform] itch.io: рекламы нет, rewarded-награда выдана по store policy.");
        onResult?.Invoke(true);
    }

    public void ShowBanner() => Debug.Log("[Platform] itch.io: баннеры отключены (ShowBanner).");

    public void HideBanner() => Debug.Log("[Platform] itch.io: баннеры отключены (HideBanner).");
}
#endif
