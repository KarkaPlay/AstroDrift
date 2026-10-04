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
/// PluginYG compiles exactly one selected platform implementation and writes its
/// platform define to global PlayerSettings. Prepare these settings for the active
/// Build Profile before compiling/building that profile; profile defines alone do
/// not switch PluginYG source or asmdef selection.
/// </summary>
public static class PluginYGBuildProfilePreparation
{
    [MenuItem("Tools/AstroDrift/Platform/Prepare Active Build Profile")]
    public static void PrepareActiveProfile()
    {
        BuildProfile profile = BuildProfile.GetActiveBuildProfile();
        if (profile == null)
        {
            Debug.LogError("[AstroDrift] Активный Build Profile не выбран.");
            return;
        }

        string platformAssetPath;
        switch (profile.name)
        {
            case "YandexGames":
                platformAssetPath = "Assets/PluginYourGames/Platforms/YandexGames/YandexGames.asset";
                break;
            case "RuStore":
                platformAssetPath = "Assets/PluginYourGames/Platforms/YandexMobileAds/YandexMobileAds.asset";
                break;
            case "ItchIO":
                platformAssetPath = "Assets/PluginYourGames/Platforms/EmptyWebGL/EmptyWebGL.asset";
                break;
            default:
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
        DefineSymbols.PlatformDefineSymbols();
        DefineSymbols.ModulesDefineSymbols();
        AssetDatabase.SaveAssets();
        CompilationPipeline.RequestScriptCompilation();

        Debug.Log($"[AstroDrift] PluginYG подготовлен для {profile.name}: {platform.nameFull}. " +
                  "Дождитесь завершения компиляции и проверьте отсутствие ошибок перед сборкой.");
    }
}
#endif
