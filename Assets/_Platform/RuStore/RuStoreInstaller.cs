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
    /// Страница RuStore имеет возраст 0+, а в играх 0+ и 6+ магазин разрешает только рекламу без
    /// персонализации (Требования к приложениям, п. 9.7). Сообщаем SDK Яндекса, что игрок может быть
    /// ребёнком: личные данные для рекламы не собираются. SDK просит передавать это при каждом
    /// запуске. Раньше BeforeSceneLoad, чтобы флаг стоял до первого запроса рекламы.
    /// При возрасте страницы 12+ и выше этот вызов не нужен.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    private static void RestrictAdsForChildren()
    {
        YG2.optionalPlatform.SetAgeRestricted(true);
        Debug.Log("[RuStoreInstaller] Реклама Яндекса без персонализации (страница 0+).");
    }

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
