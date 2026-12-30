#if UNITY_EDITOR
using System;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Release-сборка для площадки одной кнопкой: меню «Сборка».
///
/// Смена профиля перекомпилирует скрипты и перезагружает домен, поэтому всё, что должно пережить
/// перезагрузку, лежит в SessionState (память редактора, на диск не пишется), а сборку запускает
/// Tick, когда PluginYGBuildProfilePreparation закончил подготовку.
///
/// Вопросы задаются только сразу после нажатия. Позже человек мог отойти, и модальное окно
/// остановило бы редактор, поэтому поздние проблемы идут в Console и окно «Сборка».
/// </summary>
[InitializeOnLoad]
public static class StoreBuild
{
    public const string RuStore = "RuStore";
    public const string YandexGames = "YandexGames";
    public const string ItchIO = "ItchIO";

    private const string Key = "AstroDrift.StoreBuild.";
    private const string ProfileKey = Key + "Profile";
    private const string VersionKey = Key + "Version";
    private const string StatusKey = Key + "Status";
    private const string ArtifactKey = Key + "Artifact";
    private const string AskPasswordsKey = Key + "AskPasswords";
    private const string StorePassKey = Key + "KeystorePass";
    private const string AliasPassKey = Key + "KeyaliasPass";

    private const double IdleSeconds = 5d;     // дольше, чем ждёт сама подготовка PluginYG
    private const double TimeoutSeconds = 60d; // столько редактор простаивает, а профиль всё не готов

    private static double _idleSince;

    public static string Status => SessionState.GetString(StatusKey, "Выберите площадку.");
    public static string Artifact => SessionState.GetString(ArtifactKey, "");
    public static bool NeedsPasswords => SessionState.GetBool(AskPasswordsKey, false);
    public static bool IsWaiting => PendingProfile.Length > 0;
    private static string PendingProfile => SessionState.GetString(ProfileKey, "");

    static StoreBuild()
    {
        _idleSince = EditorApplication.timeSinceStartup;
        if (IsWaiting) EditorApplication.update += Tick;
    }

    [MenuItem("Сборка/RuStore (APK)", priority = 1)]
    private static void BuildRuStore() => Request(RuStore);

    [MenuItem("Сборка/Яндекс Игры (ZIP)", priority = 2)]
    private static void BuildYandexGames() => Request(YandexGames);

    [MenuItem("Сборка/itch.io (ZIP)", priority = 3)]
    private static void BuildItchIO() => Request(ItchIO);

    public static void Request(string profileName)
    {
        StoreBuildWindow.Open();
        if (IsWaiting)
        {
            Debug.LogWarning($"[AstroDrift] Уже готовится сборка {PendingProfile}. Её можно отменить в окне «Сборка».");
            return;
        }

        SessionState.EraseString(ArtifactKey);
        SessionState.EraseBool(AskPasswordsKey);

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Fail("Сначала остановите игру в редакторе (Play Mode).");
            return;
        }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer)
        {
            Fail("Unity ещё занята. Дождитесь, пока она закончит, и нажмите снова.");
            return;
        }

        BuildProfile profile = LoadProfile(profileName);
        if (profile == null)
        {
            Fail($"Не найден профиль {ProfilePath(profileName)}.");
            return;
        }
        BuildTargetGroup group = profileName == RuStore ? BuildTargetGroup.Android : BuildTargetGroup.WebGL;
        BuildTarget target = profileName == RuStore ? BuildTarget.Android : BuildTarget.WebGL;
        if (!BuildPipeline.IsBuildTargetSupported(group, target))
        {
            Fail($"В Unity не установлен модуль {target}. Добавьте его в Unity Hub.");
            return;
        }

        if (profileName == RuStore && !StashPasswords())
        {
            SessionState.SetBool(AskPasswordsKey, true);
            SetStatus("Введите пароли подписи APK и нажмите «Продолжить». Их помнит только открытая Unity.");
            return;
        }

        if (!SaveOpenWork()) return;
        AssetDatabase.SaveAssets();
        if (!ChooseVersion(profileName, out string version)) return;

        SessionState.SetString(VersionKey, version);
        SessionState.SetString(ProfileKey, profileName);
        SetStatus($"{profileName} {version}: переключаю профиль и жду готовности. Не закрывайте Unity.");

        PluginYGBuildProfilePreparation.AllowRetry();
        _idleSince = EditorApplication.timeSinceStartup;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;

        if (BuildProfile.GetActiveBuildProfile() != profile)
            BuildProfile.SetActiveBuildProfile(profile);
    }

    public static void ContinueWithPasswords(string storePass, string aliasPass)
    {
        if (string.IsNullOrEmpty(storePass)) return;
        PlayerSettings.Android.keystorePass = storePass;
        PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(aliasPass) ? storePass : aliasPass;
        Request(RuStore);
    }

    public static void Cancel()
    {
        StopWaiting();
        SetStatus("Сборка отменена.");
    }

    private static void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            _idleSince = now;
            return;
        }
        if (now - _idleSince < IdleSeconds) return;

        string profileName = PendingProfile;
        if (!PluginYGBuildProfilePreparation.IsReady(profileName))
        {
            if (now - _idleSince < TimeoutSeconds) return;
            StopWaiting();
            Fail($"Профиль {profileName} не подготовился. Посмотрите ошибки в Console и нажмите кнопку ещё раз.");
            return;
        }

        StopWaiting(); // до сборки: что бы ни случилось, сама она не повторится
        if (EditorUtility.scriptCompilationFailed)
        {
            Fail($"{profileName}: в скриптах ошибки компиляции, сборка не запущена. Они в Console.");
            return;
        }

        try
        {
            Build(profileName, SessionState.GetString(VersionKey, ""));
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Fail($"{profileName}: сборка прервана. {e.Message}");
        }
    }

    private static void Build(string profileName, string version)
    {
        if (HasUnsavedScenes())
        {
            Fail("Пока профиль готовился, сцена изменилась. Нажмите кнопку ещё раз, Unity предложит её сохранить.");
            return;
        }
        // Меняется только у профиля с собственными Player Settings (ItchIO), и только после согласия в ChooseVersion.
        if (PlayerSettings.bundleVersion != version) PlayerSettings.bundleVersion = version;

        bool isApk = profileName == RuStore;
        if (isApk && !PrepareSigning()) return;

        string output = NewOutputPath(profileName, version, isApk);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        SetStatus($"{profileName} {version}: идёт сборка.");

        bool wasDevelopment = SetDevelopment(profileName, false);
        BuildReport report;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
            {
                buildProfile = LoadProfile(profileName),
                locationPathName = output,
                options = BuildOptions.None,
            });
        }
        finally
        {
            if (wasDevelopment) SetDevelopment(profileName, true);
        }

        if (report.summary.result != BuildResult.Succeeded)
        {
            DeleteUnfinished(output);
            string errors = report.SummarizeErrors();
            if (isApk && Regex.IsMatch(errors, "keystore|password|passphrase", RegexOptions.IgnoreCase))
                ForgetPasswords();
            Fail($"{profileName}: сборка не удалась ({report.summary.result}). {errors}");
            return;
        }
        if ((report.summary.options & BuildOptions.Development) != 0)
        {
            DeleteUnfinished(output);
            Fail($"{profileName}: получилась тестовая сборка. Снимите Development Build в профиле и повторите.");
            return;
        }

        string artifact = isApk ? output : Archive(output);
        string code = isApk ? $", код {PlayerSettings.Android.bundleVersionCode}" : "";
        long megabytes = new FileInfo(artifact).Length / (1024 * 1024);
        SessionState.SetString(ArtifactKey, artifact);
        SetStatus($"Готово: {profileName} {version}{code}, {megabytes} МБ.\n{artifact}");
        Debug.Log($"[AstroDrift] {Status}");
        StoreBuildWindow.Open();
        EditorUtility.RevealInFinder(artifact);
    }

    /// <summary>Свободное имя в Builds/v{версия}/{профиль}: готовые сборки не перезаписываются.</summary>
    private static string NewOutputPath(string profileName, string version, bool isApk)
    {
        string folder = Path.GetFullPath(Path.Combine("Builds", "v" + version, profileName));
        for (int n = 1; ; n++)
        {
            string path = Path.Combine(folder, $"AstroDrift-{version}-{profileName}{(n > 1 ? "-" + n : "")}");
            if (Directory.Exists(path) || File.Exists(path + ".zip") || File.Exists(path + ".apk")) continue;
            return isApk ? path + ".apk" : path;
        }
    }

    /// <summary>ZIP рядом с папкой сборки. PluginYG для Яндекс Игр архивирует сам: тогда берём его архив.</summary>
    private static string Archive(string folder)
    {
        if (!File.Exists(Path.Combine(folder, "index.html")))
            throw new FileNotFoundException("В сборке нет index.html, архив не создан.");

        string zip = folder + ".zip";
        string[] fromPlugin = Directory.GetFiles(Path.GetDirectoryName(folder), Path.GetFileName(folder) + "_*.zip");
        if (fromPlugin.Length == 1)
            File.Move(fromPlugin[0], zip);
        else
            ZipFile.CreateFromDirectory(folder, zip, System.IO.Compression.CompressionLevel.Optimal, false);
        return zip;
    }

    /// <summary>Удаляет только то, что начала писать эта сборка: до неё пути не существовало.</summary>
    private static void DeleteUnfinished(string output)
    {
        if (File.Exists(output)) File.Delete(output);
        if (Directory.Exists(output)) Directory.Delete(output, true);
    }

    /// <summary>Галочка Development Build остаётся в профиле после проверок на телефоне,
    /// а с ней в APK попала бы тестовая реклама. Возвращает прежнее значение.</summary>
    private static bool SetDevelopment(string profileName, bool value)
    {
        var profile = new SerializedObject(LoadProfile(profileName));
        SerializedProperty property = profile.FindProperty("m_PlatformBuildProfile.m_Development");
        if (property == null) return false; // тогда тестовую сборку отсеет проверка отчёта
        bool previous = property.boolValue;
        if (previous == value) return previous;
        property.boolValue = value;
        profile.ApplyModifiedPropertiesWithoutUndo();
        return previous;
    }

    private static bool HasUnsavedScenes()
    {
        PrefabStage prefab = PrefabStageUtility.GetCurrentPrefabStage();
        if (prefab != null && prefab.scene.isDirty) return true;
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) return true;
        return false;
    }

    private static bool SaveOpenWork()
    {
        PrefabStage prefab = PrefabStageUtility.GetCurrentPrefabStage();
        if (prefab != null && prefab.scene.isDirty)
        {
            Fail("Открыт несохранённый префаб. Сохраните его или закройте и нажмите снова.");
            return false;
        }
        if (!HasUnsavedScenes()) return true;

        bool save = EditorUtility.DisplayDialog("Сборка",
            "В открытой сцене есть несохранённые изменения. В сборку они попадут, только если их сохранить.",
            "Сохранить и собрать", "Отмена");
        if (save && EditorSceneManager.SaveOpenScenes()) return true;
        SetStatus("Сборка отменена: сцена не сохранена.");
        return false;
    }

    /// <summary>У ItchIO собственная копия Player Settings, и номер версии в ней легко забыть поднять.</summary>
    private static bool ChooseVersion(string profileName, out string version)
    {
        version = ReadVersion("ProjectSettings/ProjectSettings.asset");
        if (version == null)
        {
            Fail("Не удалось прочитать версию игры из ProjectSettings.");
            return false;
        }

        string own = ReadVersion(ProfilePath(profileName));
        if (own == null || own == version) return true;

        if (EditorUtility.DisplayDialog("Сборка",
                $"В профиле {profileName} указана версия {own}, а в общих настройках игры {version}.",
                $"Собрать как {version}", "Отмена")) return true;
        SetStatus("Сборка отменена: версии не совпадают.");
        return false;
    }

    private static string ReadVersion(string path)
    {
        Match match = Regex.Match(File.ReadAllText(path), @"\bbundleVersion: ([^\s']+)");
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>Запоминает пароли на время переключения профиля: оно может перечитать Player Settings.</summary>
    private static bool StashPasswords()
    {
        if (!string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) &&
            !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
        {
            SessionState.SetString(StorePassKey, PlayerSettings.Android.keystorePass);
            SessionState.SetString(AliasPassKey, PlayerSettings.Android.keyaliasPass);
        }
        return SessionState.GetString(StorePassKey, "").Length > 0;
    }

    private static bool PrepareSigning()
    {
        if (!PlayerSettings.Android.useCustomKeystore)
        {
            Fail("В Player Settings выключен Custom Keystore: RuStore не примет APK с чужой подписью.");
            return false;
        }
        if (!File.Exists(PlayerSettings.Android.keystoreName))
        {
            Fail($"Не найден файл подписи {PlayerSettings.Android.keystoreName}.");
            return false;
        }
        PlayerSettings.Android.keystorePass = SessionState.GetString(StorePassKey, "");
        PlayerSettings.Android.keyaliasPass = SessionState.GetString(AliasPassKey, "");
        return true;
    }

    private static void ForgetPasswords()
    {
        SessionState.EraseString(StorePassKey);
        SessionState.EraseString(AliasPassKey);
        PlayerSettings.Android.keystorePass = "";
        PlayerSettings.Android.keyaliasPass = "";
    }

    private static string ProfilePath(string profileName) => $"Assets/Settings/Build Profiles/{profileName}.asset";

    private static BuildProfile LoadProfile(string profileName) =>
        AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath(profileName));

    private static void StopWaiting()
    {
        EditorApplication.update -= Tick;
        SessionState.EraseString(ProfileKey);
    }

    private static void SetStatus(string text) => SessionState.SetString(StatusKey, text);

    private static void Fail(string text)
    {
        SetStatus(text);
        Debug.LogError("[AstroDrift] " + text);
        StoreBuildWindow.Open();
    }
}
#endif
