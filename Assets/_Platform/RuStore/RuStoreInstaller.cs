#if STORE_RUSTORE
using UnityEngine;
using YG;

/// <summary>
/// Регистрация платформенных сервисов RuStore (Yandex Mobile Ads + AppMetrica).
/// BeforeSceneLoad — раньше любого Awake() сцены: к первому вызову PlatformServices.*
/// всё зарегистрировано. Save не регистрируем: PlayerPrefsSaveService уже стоит по умолчанию.
/// </summary>
public static class RuStoreInstaller
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        var go = new GameObject("[Platform] YandexMobileAds");
        UnityEngine.Object.DontDestroyOnLoad(go);
        PlatformServices.Register(go.AddComponent<YandexMobileAdsService>());
        PlatformServices.Register(new AppMetricaAnalyticsService());
    }

#if !UNITY_EDITOR
    /// <summary>
    /// Development Build (Patch And Run на своём телефоне) всегда показывает тестовую рекламу:
    /// клики по своим настоящим блокам РСЯ считает накруткой. Раньше BeforeSceneLoad, где плагин
    /// начинает загрузку рекламы. В редакторе не вызываем: InfoYG там — сам ассет настроек.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    private static void UseDemoAdsInDevelopmentBuild()
    {
        if (!Debug.isDebugBuild) return;
        YG2.infoYG.common.yandexMobAdsTestingMode = true;
        Debug.Log("[RuStoreInstaller] Development Build: реклама Яндекса в тестовом режиме.");
    }
#endif
}
#endif
