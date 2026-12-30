#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Profile;
using YG.Insides;

/// <summary>
/// Площадка для окна «Сборка». Отдельного списка нет: площадки берутся из Build Profiles и папок
/// PluginYourGames/Platforms, а всё о площадке написано в define её профиля:
///   STORE_…           код площадки в Assets/_Platform;
///   …Platform_yg      платформа PluginYG;
///   STORE_NO_ADS      рекламы нет, награды бесплатные (у itch.io это следует из STORE_ITCH).
/// </summary>
public sealed class StorePlatform
{
    public const string ProfilesFolder = "Assets/Settings/Build Profiles";
    private const string PluginFolder = "Assets/PluginYourGames/Platforms";
    private const string PlatformCodeFolder = "Assets/_Platform";
    private const string NoAdsDefine = "STORE_NO_ADS";
    private const string ItchDefine = "STORE_ITCH";

    public string Name;         // имя профиля, а если профиля нет — папки PluginYG
    public string Title;
    public string PluginName;   // YandexGames, EmptyWebGL…
    public BuildTarget Target;
    public bool HasProfile;
    public bool HasAds;
    /// <summary>Почему собирать нельзя. null — можно.</summary>
    public string Problem;

    public bool IsApk => Target == BuildTarget.Android;
    public string ProfilePath => $"{ProfilesFolder}/{Name}.asset";
    public BuildProfile LoadProfile() => AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);

    /// <summary>Все профили, затем установленные платформы PluginYG, для которых профиля ещё нет.</summary>
    public static List<StorePlatform> All()
    {
        var result = new List<StorePlatform>();
        foreach (string file in Directory.GetFiles(ProfilesFolder, "*.asset").OrderBy(f => f, StringComparer.Ordinal))
        {
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(file.Replace('\\', '/'));
            if (profile != null) result.Add(FromProfile(profile));
        }

        foreach (string folder in Directory.GetDirectories(PluginFolder).OrderBy(f => f, StringComparer.Ordinal))
        {
            string plugin = Path.GetFileName(folder);
            if (result.Any(p => p.PluginName == plugin)) continue;
            result.Add(new StorePlatform
            {
                Name = plugin, Title = plugin, PluginName = plugin, Target = BuildTarget.WebGL,
                Problem = "Установлена в PluginYG, но профиля сборки ещё нет.",
            });
        }
        return result;
    }

    private static StorePlatform FromProfile(BuildProfile profile)
    {
        string[] defines = profile.scriptingDefines ?? new string[0];
        string pluginAsset = PluginAssetPath(profile);
        var target = (BuildTarget)new SerializedObject(profile).FindProperty("m_BuildTarget").intValue;
        var platform = new StorePlatform
        {
            Name = profile.name,
            Title = profile.name switch { "YandexGames" => "Яндекс Игры", "ItchIO" => "itch.io", _ => profile.name },
            PluginName = pluginAsset != null ? Path.GetFileName(Path.GetDirectoryName(pluginAsset)) : null,
            Target = target,
            HasProfile = true,
            HasAds = HasAdsIn(profile),
        };
        platform.Problem = FindProblem(platform, defines);
        return platform;
    }

    private static string FindProblem(StorePlatform platform, string[] defines)
    {
        if (platform.Target != BuildTarget.Android && platform.Target != BuildTarget.WebGL)
            return $"Окно собирает только Android и WebGL, а в профиле {platform.Target}.";
        BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(platform.Target);
        if (!BuildPipeline.IsBuildTargetSupported(group, platform.Target))
            return $"В Unity не установлен модуль {platform.Target}. Добавьте его в Unity Hub.";
        if (platform.PluginName == null)
            return "В профиле нет define платформы PluginYG или она не установлена.";

        string store = defines.FirstOrDefault(d => d.StartsWith("STORE_") && d != NoAdsDefine);
        if (store == null) return "В профиле нет define площадки вида STORE_….";
        // Без своего сервиса игра взяла бы NullAdsService: заглушку, которая выдаёт награду без рекламы.
        if (platform.HasAds && !HasAdsAdapter(store))
            return $"Реклама ещё не подключена: в {PlatformCodeFolder} нет кода для {store}. " +
                   $"Если рекламы на площадке не будет, добавьте в профиль define {NoAdsDefine}.";
        return null;
    }

    private static bool HasAdsAdapter(string storeDefine)
    {
        foreach (string file in Directory.GetFiles(PlatformCodeFolder, "*.cs", SearchOption.AllDirectories))
        {
            string code = File.ReadAllText(file);
            if (Regex.IsMatch(code, $@"^\s*#if .*\b{storeDefine}\b", RegexOptions.Multiline) &&
                Regex.IsMatch(code, @"PlatformServices\.Register\(.*Ads")) return true;
        }
        return false;
    }

    public static bool HasAdsIn(BuildProfile profile) =>
        profile.scriptingDefines == null ||
        !profile.scriptingDefines.Any(d => d == NoAdsDefine || d == ItchDefine);

    /// <summary>Ассет платформы PluginYG, define которой указан в профиле, или null.</summary>
    public static string PluginAssetPath(BuildProfile profile)
    {
        if (profile == null || profile.scriptingDefines == null) return null;
        foreach (var pair in PluginAssets())
            if (profile.scriptingDefines.Contains(pair.Key)) return pair.Value;
        return null;
    }

    /// <summary>Define всех установленных платформ PluginYG. В глобальных PlayerSettings их быть не должно.</summary>
    public static IEnumerable<string> PluginDefines() => PluginAssets().Keys.ToArray();

    private static Dictionary<string, string> PluginAssets()
    {
        var result = new Dictionary<string, string>();
        foreach (string folder in Directory.GetDirectories(PluginFolder))
        {
            string name = Path.GetFileName(folder);
            string path = $"{PluginFolder}/{name}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<PlatformSettings>(path);
            if (asset != null) result[asset.nameFull.Replace("Integration", "") + "_yg"] = path;
        }
        return result;
    }

    /// <summary>Веб-профиль для новой платформы PluginYG: копия профиля Яндекс Игр со своими define.</summary>
    public void CreateProfile()
    {
        // PluginYG кладёт настройки платформы как .txt и превращает их в .asset, только когда сам управляет
        // define, а у нас это выключено.
        string asset = $"{PluginFolder}/{PluginName}/{PluginName}.asset";
        if (!File.Exists(asset)) AssetDatabase.MoveAsset(Path.ChangeExtension(asset, ".txt"), asset);
        var settings = AssetDatabase.LoadAssetAtPath<PlatformSettings>(asset);
        if (settings == null || !AssetDatabase.CopyAsset($"{ProfilesFolder}/YandexGames.asset", ProfilePath))
        {
            UnityEngine.Debug.LogError($"[AstroDrift] Не удалось создать профиль {Name}: нет {asset} или профиля YandexGames.");
            return;
        }

        BuildProfile profile = LoadProfile();
        profile.scriptingDefines = new[]
        {
            "STORE_" + Regex.Replace(PluginName, @"\W", "").ToUpperInvariant(),
            settings.nameFull.Replace("Integration", "") + "_yg",
        };
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
    }
}
#endif
