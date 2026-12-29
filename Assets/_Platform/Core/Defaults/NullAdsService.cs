using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Безопасная заглушка для Editor и платформ без рекламы. Симуляция доступна только в Editor;
/// в production отсутствие установленного сервиса заканчивается отказом без награды.
/// Mute звука здесь НЕ трогается — это игровая логика AdsFlow.
/// </summary>
public class NullAdsService : MonoBehaviour, IAdsService
{
    private static NullAdsService _instance;

    /// <summary>
    /// Ленивое создание единственного экземпляра: скрытый DontDestroyOnLoad-объект
    /// (классу нужна корутина для fake-показов). Вызывается из PlatformServices.
    /// </summary>
    public static NullAdsService Create()
    {
        if (_instance != null) return _instance;

        var go = new GameObject("[Platform] AdsStub");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideAndDontSave;
        _instance = go.AddComponent<NullAdsService>();
        return _instance;
    }

    public event Action InterstitialClosed;

    public bool IsRewardedReady
    {
        get
        {
#if UNITY_EDITOR
            return true;
#else
            return false;
#endif
        }
    }

    public bool ShowInterstitial()
    {
#if UNITY_EDITOR
        Debug.Log("[Platform] EDITOR fake-показ interstitial — InterstitialClosed выстрелит в следующем кадре.");
        StartCoroutine(FireInterstitialClosedNextFrame());
        return true;
#else
        Debug.LogWarning("[Platform] Ads service is not installed; interstitial skipped.");
        return false;
#endif
    }

    public void ShowRewarded(Action<bool> onResult)
    {
        if (onResult == null) return;
#if UNITY_EDITOR
        Debug.Log("[Platform] EDITOR fake-показ rewarded: 2.0 с ожидания → onResult(true).");
        StartCoroutine(FakeRewardedRoutine(onResult));
#else
        Debug.LogError("[Platform] Ads service is not installed; rewarded denied without SDK confirmation.");
        onResult(false);
#endif
    }

#if UNITY_EDITOR
    public void ShowBanner() => Debug.Log("[Platform] Editor-заглушка: ShowBanner()");

    public void HideBanner() => Debug.Log("[Platform] Editor-заглушка: HideBanner()");

    private IEnumerator FireInterstitialClosedNextFrame()
    {
        yield return null;
        InterstitialClosed?.Invoke();
    }

    private IEnumerator FakeRewardedRoutine(Action<bool> onResult)
    {
        yield return new WaitForSecondsRealtime(2.0f);
        // Mute/unmute и запись метки тихого окна — в AdsFlow (игровая логика).
        Debug.Log("[Platform] EDITOR fake-rewarded завершён → onResult(true) (перезагрузка симулируется).");
        onResult(true);
    }
#else
    public void ShowBanner() => Debug.Log("[Platform] Ads service is not installed; banner skipped.");

    public void HideBanner() { }
#endif
}
