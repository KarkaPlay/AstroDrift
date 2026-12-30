#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Compilation;
using System.Reflection;
using UnityEngine;
using YG;
using YG.EditorScr;
using YG.Insides;

/// <summary>
/// PluginYG компилирует ровно одну платформу. Её define лежит в самом Build Profile, а выбор
/// платформы в InfoYG, asmdef и настройки проекта переключает этот класс: сам, вскоре после
/// смены профиля в окне Build Profiles. Пункт меню остаётся для ручного повтора.
/// </summary>
[InitializeOnLoad]
public static class PluginYGBuildProfilePreparation
{
    /// <summary>Имя приложения на устройстве: ровно как на странице RuStore (п. 6.4 её правил).
    /// Название для Яндекс Игр задано в WebGLTemplates/YandexGames/index.html.</summary>
    public const string ProductName = "Astro Drift: Космический шутер";

    // Свои define у каждой платформы — в профиле; в глобальных PlayerSettings их быть не должно.
    private static readonly string[] PlatformDefines =
    {
        "YandexGamesPlatform_yg", "YandexMobileAdsPlatform_yg", "EmptyWebGLPlatform_yg"
    };

    // Профиль, для которого подготовка уже запускалась. SessionState переживает перезагрузку скриптов.
    private const string AttemptKey = "AstroDrift.PreparedBuildProfile";
    private const double IdleSeconds = 3d; // даём Unity закончить собственную перекомпиляцию

    private static double _idleSince;

    static PluginYGBuildProfilePreparation()
    {
        if (Application.isBatchMode) return; // там неподготовленную сборку остановят build guard-ы
        _idleSince = EditorApplication.timeSinceStartup;
        EditorApplication.update += WatchActiveProfile;
    }

    private static void WatchActiveProfile()
    {
        double now = EditorApplication.timeSinceStartup;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            _idleSince = now;
            return;
        }
        if (now - _idleSince < IdleSeconds) return;
        _idleSince = now;

        BuildProfile profile = BuildProfile.GetActiveBuildProfile();
        string path = profile != null ? PlatformAssetPath(profile.name) : null;
        if (path == null) return;

        string attempted = SessionState.GetString(AttemptKey, "");
        if (IsPrepared(path))
        {
            if (attempted.Length == 0) return;
            SessionState.EraseString(AttemptKey);
            if (attempted == profile.name && !EditorUtility.scriptCompilationFailed)
                Debug.Log($"[AstroDrift] Профиль {profile.name} готов, можно собирать.");
            return;
        }

        if (attempted == profile.name) return; // одна попытка на переключение, без бесконечной перекомпиляции
        SessionState.SetString(AttemptKey, profile.name);
        PrepareActiveProfile();
    }

    /// <summary>Профиль активен, PluginYG переключён на него и подготовка закончена.
    /// Ошибки компиляции проверяет вызывающий.</summary>
    public static bool IsReady(string profileName)
    {
        BuildProfile profile = BuildProfile.GetActiveBuildProfile();
        string path = PlatformAssetPath(profileName);
        return path != null && profile != null && profile.name == profileName &&
               SessionState.GetString(AttemptKey, "").Length == 0 && IsPrepared(path);
    }

    /// <summary>Разрешает ещё одну автоматическую подготовку, если прошлая не удалась.</summary>
    public static void AllowRetry() => SessionState.EraseString(AttemptKey);

    private static bool IsPrepared(string platformAssetPath)
    {
        // Не InfoYG.Inst(): пока ассет не импортирован, он создал бы новый с диалогом.
        var info = AssetDatabase.LoadAssetAtPath<InfoYG>("Assets/PluginYourGames/Resources/SettingsYG2.asset");
        if (info == null || AssetDatabase.GetAssetPath(info.Basic.platform) != platformAssetPath) return false;

        foreach (string define in PlatformDefines)
            if (DefineSymbols.CheckDefine(define)) return false;
        return true;
    }

    private static string PlatformAssetPath(string profileName) => profileName switch
    {
        "YandexGames" => "Assets/PluginYourGames/Platforms/YandexGames/YandexGames.asset",
        "RuStore" => "Assets/PluginYourGames/Platforms/YandexMobileAds/YandexMobileAds.asset",
        "ItchIO" => "Assets/PluginYourGames/Platforms/EmptyWebGL/EmptyWebGL.asset",
        _ => null,
    };

    [MenuItem("Tools/AstroDrift/Platform/Prepare Active Build Profile")]
    public static void PrepareActiveProfile()
    {
        BuildProfile profile = BuildProfile.GetActiveBuildProfile();
        if (profile == null)
        {
            Debug.LogError("[AstroDrift] Активный Build Profile не выбран.");
            return;
        }

        string platformAssetPath = PlatformAssetPath(profile.name);
        if (platformAssetPath == null)
        {
            Debug.LogError($"[AstroDrift] Нет PluginYG platform mapping для профиля '{profile.name}'.");
            return;
        }

        InfoYG info = InfoYG.Inst();
        PlatformSettings platform = AssetDatabase.LoadAssetAtPath<PlatformSettings>(platformAssetPath);
        if (info == null || platform == null)
        {
            Debug.LogError($"[AstroDrift] Не удалось загрузить InfoYG или платформу {platformAssetPath}.");
            return;
        }

        Undo.RecordObject(info, "Prepare PluginYG Build Profile");
        info.Basic.platform = platform;
        // Keep PluginYG's platform-specific option state and Unity settings in sync
        // with the selected asset, then let its own define manager remove old routes.
        PlatformSettings.SelectPlatform();
        FieldInfo giveReward = info.platformInfo.GetType().GetField("giveReward");
        if (giveReward != null)
            giveReward.SetValue(info.platformInfo, profile.name == "ItchIO");
        else if (profile.name == "ItchIO")
        {
            Debug.LogError("[AstroDrift] EmptyWebGL option giveReward отсутствует; безопасная itch-награда не настроена.");
            return;
        }
        EditorUtility.SetDirty(info);
        AssetDatabase.SaveAssets();

        platform.ApplyProjectSettings();
        EditorUtility.SetDirty(info); // плагин меняет InfoYG в памяти, не помечая ассет: на диске остались бы настройки прошлой платформы
        foreach (string define in PlatformDefines)
            DefineSymbols.RemoveDefine(define);
        // При смене профиля Unity может записать поверх git старую копию PlayerSettings с прежним именем.
        // В памяти имя при этом верное, поэтому меняем его дважды: иначе Unity не увидит изменения и не сохранит файл.
        PlayerSettings.productName = ProductName + " ";
        PlayerSettings.productName = ProductName;
        InfoYG.SetPlatform(platform.nameFull); // asmdef-ы, отключающие SDK остальных платформ
        DefineSymbols.ModulesDefineSymbols();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        CompilationPipeline.RequestScriptCompilation();

        Debug.Log($"[AstroDrift] PluginYG подготовлен для {profile.name}: {platform.nameFull}. " +
                  "Дождитесь завершения компиляции и проверьте отсутствие ошибок перед сборкой.");
    }
}
#endif
