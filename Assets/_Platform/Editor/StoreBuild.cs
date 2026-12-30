#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Release-сборки выбранных площадок по очереди: окно «Сборка».
///
/// Смена профиля перекомпилирует скрипты и перезагружает домен, поэтому всё, что должно пережить
/// перезагрузку, лежит в SessionState (память редактора, на диск не пишется). Очередь ведёт Tick:
/// переключает профиль, ждёт PluginYGBuildProfilePreparation, собирает и берёт следующую площадку.
///
/// Вопросы задаются только сразу после нажатия. Позже человек мог отойти, и модальное окно
/// остановило бы редактор, поэтому поздние проблемы идут в отчёт, Console и окно «Сборка».
/// </summary>
[InitializeOnLoad]
public static class StoreBuild
{
    private const string Key = "AstroDrift.StoreBuild.";
    private const string QueueKey = Key + "Queue";       // ещё не начатые, через ;
    private const string CurrentKey = Key + "Current";
    private const string TotalKey = Key + "Total";
    private const string DoneKey = Key + "Done";
    private const string SucceededKey = Key + "Succeeded";
    private const string VersionKey = Key + "Version";
    private const string CodeKey = Key + "Code";
    private const string StatusKey = Key + "Status";
    private const string RetriedKey = Key + "Retried";   // вторая попытка подготовить текущий профиль
    private const string AskedKey = Key + "Asked";       // что собирали, когда понадобились пароли
    private const string StorePassKey = Key + "KeystorePass";
    private const string AliasPassKey = Key + "KeyaliasPass";

    private const double IdleSeconds = 5d;     // дольше, чем ждёт сама подготовка PluginYG
    private const double TimeoutSeconds = 60d; // столько редактор простаивает, а профиль всё не готов

    private static double _idleSince;

    public static string Status => SessionState.GetString(StatusKey, "Отметьте площадки и нажмите «Собрать».");
    public static bool NeedsPasswords => SessionState.GetString(AskedKey, "").Length > 0;
    public static bool IsRunning => Current.Length > 0 || Queue.Length > 0;
    public static string Current => SessionState.GetString(CurrentKey, "");
    private static string[] Queue => Split(SessionState.GetString(QueueKey, ""));

    static StoreBuild()
    {
        _idleSince = EditorApplication.timeSinceStartup;
        if (IsRunning) EditorApplication.update += Tick;
    }

    public static bool IsQueued(string name) => Queue.Contains(name);

    public static void Request(IEnumerable<string> names)
    {
        if (IsRunning) return;
        SessionState.EraseString(AskedKey);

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

        // Android последним: коммитить в проекте принято с активным профилем RuStore.
        StorePlatform[] platforms = StorePlatform.All().Where(p => names.Contains(p.Name))
            .OrderBy(p => p.IsApk).ToArray();
        if (platforms.Length == 0) return;
        StorePlatform broken = platforms.FirstOrDefault(p => p.Problem != null);
        if (broken != null)
        {
            Fail($"{broken.Title}: {broken.Problem}");
            return;
        }

        if (platforms.Any(p => p.IsApk) && !StashPasswords())
        {
            SessionState.SetString(AskedKey, string.Join(";", platforms.Select(p => p.Name)));
            SetStatus("Введите пароли подписи APK и нажмите «Продолжить». Их помнит только открытая Unity.");
            return;
        }

        if (!SaveOpenWork()) return;
        AssetDatabase.SaveAssets();
        string version = StoreVersion.Current;
        if (!StoreVersion.IsValid(version))
        {
            Fail("Сначала задайте версию игры в окне «Сборка».");
            return;
        }

        SessionState.SetString(VersionKey, version);
        SessionState.SetInt(CodeKey, StoreVersion.Code);
        SessionState.SetInt(TotalKey, platforms.Length);
        SessionState.SetInt(DoneKey, 0);
        SessionState.SetInt(SucceededKey, 0);
        SessionState.SetString(QueueKey, string.Join(";", platforms.Select(p => p.Name)));
        SetStatus("Начинаю.");
        StoreBuildScenes.Close();

        _idleSince = EditorApplication.timeSinceStartup - IdleSeconds;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    public static void ContinueWithPasswords(string storePass, string aliasPass)
    {
        if (string.IsNullOrEmpty(storePass)) return;
        PlayerSettings.Android.keystorePass = storePass;
        PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(aliasPass) ? storePass : aliasPass;
        Request(Split(SessionState.GetString(AskedKey, "")));
    }

    public static void Cancel()
    {
        Stop();
        SessionState.EraseString(AskedKey);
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

        if (Current.Length == 0)
        {
            if (Queue.Length == 0) Finish();
            else StartNext();
            return;
        }

        if (!PluginYGBuildProfilePreparation.IsReady(Current))
        {
            if (now - _idleSince < TimeoutSeconds || Retry()) return;
            Complete(new StoreBuildRecord
            {
                error = "Профиль не подготовился. Посмотрите ошибки в Console и соберите ещё раз.",
            });
            return;
        }

        if (EditorUtility.scriptCompilationFailed && Retry()) return;

        StoreBuildRecord record;
        try
        {
            record = Build(StorePlatform.All().First(p => p.Name == Current), SessionState.GetString(VersionKey, ""));
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            record = new StoreBuildRecord { error = "Сборка прервана. " + e.Message };
        }
        Complete(record);
    }

    private static void StartNext()
    {
        string[] queue = Queue;
        string name = queue[0];
        // Состояние записываем до переключения: оно может сразу перезагрузить домен.
        SessionState.SetString(QueueKey, string.Join(";", queue.Skip(1)));
        SessionState.SetString(CurrentKey, name);
        SessionState.EraseBool(RetriedKey);
        SetStatus($"{Progress()}: готовлю профиль {name}. Не закрывайте Unity. Ваша сцена откроется снова в конце.");
        ActivateProfile(name);
    }

    private static void ActivateProfile(string name)
    {
        _idleSince = EditorApplication.timeSinceStartup;
        PluginYGBuildProfilePreparation.AllowRetry();
        BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>($"{StorePlatform.ProfilesFolder}/{name}.asset");
        if (BuildProfile.GetActiveBuildProfile() != profile)
            BuildProfile.SetActiveBuildProfile(profile);
    }

    /// <summary>Один раз на площадку готовит профиль заново: разовый сбой не должен ронять сборку.</summary>
    private static bool Retry()
    {
        if (SessionState.GetBool(RetriedKey, false)) return false;
        SessionState.SetBool(RetriedKey, true);
        string name = Current;
        Debug.LogWarning($"[AstroDrift] Профиль {name} не подготовился, пробую ещё раз.");
        ActivateProfile(name);
        if (BuildProfile.GetActiveBuildProfile()?.name == name) PluginYGBuildProfilePreparation.PrepareActiveProfile();
        return true;
    }

    private static string Progress() =>
        $"{SessionState.GetInt(DoneKey, 0) + 1} из {SessionState.GetInt(TotalKey, 0)}";

    /// <summary>Записывает результат текущей площадки в отчёт. Ошибка одной не мешает собрать остальные.</summary>
    private static void Complete(StoreBuildRecord record)
    {
        string name = Current;
        SessionState.EraseString(CurrentKey);
        _idleSince = EditorApplication.timeSinceStartup;

        record.platform = name;
        record.title = StorePlatform.All().FirstOrDefault(p => p.Name == name)?.Title ?? name;
        record.version = SessionState.GetString(VersionKey, "");
        record.when = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
        record.code = GitCommit();

        SessionState.SetInt(DoneKey, SessionState.GetInt(DoneKey, 0) + 1);
        if (string.IsNullOrEmpty(record.error))
        {
            SessionState.SetInt(SucceededKey, SessionState.GetInt(SucceededKey, 0) + 1);
            Debug.Log($"[AstroDrift] {record.title}: собрано, {record.file}");
        }
        else
            Debug.LogError($"[AstroDrift] {record.title}: {record.error}");

        try
        {
            StoreBuildReport.Add(record);
        }
        catch (Exception e)
        {
            Debug.LogException(e); // отчёт не важнее очереди
        }
        StoreBuildWindow.Reload();
    }

    private static void Finish()
    {
        Stop();
        int total = SessionState.GetInt(TotalKey, 0), succeeded = SessionState.GetInt(SucceededKey, 0);
        SetStatus(succeeded == total
            ? $"Готово, собрано: {succeeded}. Проверки в отчёте."
            : $"Собрано {succeeded} из {total}. Причины в отчёте.");
        StoreBuildWindow.Open();
    }

    private static StoreBuildRecord Build(StorePlatform platform, string version)
    {
        if (EditorUtility.scriptCompilationFailed)
            return new StoreBuildRecord { error = "В скриптах ошибки компиляции. Они в Console." };
        string savedMeanwhile = StoreBuildScenes.KeepClosed();
        // Имя RuStore проверяет и без нас, но исправляет его только ценой упавшей сборки.
        if (PlayerSettings.productName != PluginYGBuildProfilePreparation.ProductName)
            PlayerSettings.productName = PluginYGBuildProfilePreparation.ProductName;
        // У профиля ItchIO своя копия версии, а смена профиля может вернуть старые Player Settings.
        if (PlayerSettings.bundleVersion != version) PlayerSettings.bundleVersion = version;
        int code = SessionState.GetInt(CodeKey, 0);
        if (platform.IsApk && PlayerSettings.Android.bundleVersionCode != code)
            PlayerSettings.Android.bundleVersionCode = code;
        if (platform.IsApk)
        {
            string signingError = PrepareSigning();
            if (signingError != null) return new StoreBuildRecord { error = signingError };
        }

        string output = NewOutputPath(platform, version);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        SetStatus($"{Progress()}: собираю {platform.Title}.");

        bool wasDevelopment = SetDevelopment(platform, false);
        BuildReport report;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
            {
                buildProfile = platform.LoadProfile(),
                locationPathName = output,
                options = BuildOptions.None,
            });
        }
        finally
        {
            if (wasDevelopment) SetDevelopment(platform, true);
        }

        if (report.summary.result != BuildResult.Succeeded)
        {
            DeleteUnfinished(output);
            if (report.summary.result == BuildResult.Cancelled)
            {
                SessionState.EraseString(QueueKey);
                return new StoreBuildRecord { error = "Сборку отменили." };
            }
            string errors = report.SummarizeErrors();
            if (platform.IsApk && Regex.IsMatch(errors, "keystore|password|passphrase", RegexOptions.IgnoreCase))
                ForgetPasswords();
            return new StoreBuildRecord { error = string.IsNullOrEmpty(errors) ? "Сборка не удалась. Ошибки в Console." : errors };
        }

        string artifact = platform.IsApk ? output : Archive(output);
        List<StoreBuildCheck> checks = StoreBuildReport.Check(platform, report, artifact);
        if (savedMeanwhile != null)
            checks.Add(new StoreBuildCheck
            {
                state = StoreBuildCheck.Warning,
                name = "Правки",
                detail = $"{savedMeanwhile} изменили во время сборки. Правки сохранены, но в других площадках их может не быть",
            });
        return new StoreBuildRecord
        {
            file = Path.GetRelativePath(StoreBuildReport.Folder(version), artifact),
            megabytes = new FileInfo(artifact).Length / (1024f * 1024f),
            minutes = (float)report.summary.totalTime.TotalMinutes,
            warnings = report.summary.totalWarnings,
            checks = checks,
        };
    }

    /// <summary>Свободное имя в Builds/v{версия}/{профиль}: готовые сборки не перезаписываются.</summary>
    private static string NewOutputPath(StorePlatform platform, string version)
    {
        string folder = Path.Combine(StoreBuildReport.Folder(version), platform.Name);
        for (int n = 1; ; n++)
        {
            string path = Path.Combine(folder, $"AstroDrift-{version}-{platform.Name}{(n > 1 ? "-" + n : "")}");
            if (Directory.Exists(path) || File.Exists(path + ".zip") || File.Exists(path + ".apk")) continue;
            return platform.IsApk ? path + ".apk" : path;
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
    private static bool SetDevelopment(StorePlatform platform, bool value)
    {
        var profile = new SerializedObject(platform.LoadProfile());
        SerializedProperty property = profile.FindProperty("m_PlatformBuildProfile.m_Development");
        if (property == null) return false; // тогда тестовую сборку покажет проверка в отчёте
        bool previous = property.boolValue;
        if (previous == value) return previous;
        property.boolValue = value;
        profile.ApplyModifiedPropertiesWithoutUndo();
        return previous;
    }

    private static bool SaveOpenWork()
    {
        PrefabStage prefab = PrefabStageUtility.GetCurrentPrefabStage();
        if (prefab != null && prefab.scene.isDirty)
        {
            Fail("Открыт несохранённый префаб. Сохраните его или закройте и нажмите снова.");
            return false;
        }
        if (!StoreBuildScenes.HasRealChanges()) return true;

        bool save = EditorUtility.DisplayDialog("Сборка",
            "В открытой сцене есть несохранённые изменения. В сборку они попадут, только если их сохранить.",
            "Сохранить и собрать", "Отмена");
        if (save && EditorSceneManager.SaveOpenScenes()) return true;
        SetStatus("Сборка отменена: сцена не сохранена.");
        return false;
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

    /// <summary>Возвращает текст ошибки или null.</summary>
    private static string PrepareSigning()
    {
        if (!PlayerSettings.Android.useCustomKeystore)
            return "В Player Settings выключен Custom Keystore: магазин не примет APK с другой подписью.";
        if (!File.Exists(PlayerSettings.Android.keystoreName))
            return $"Не найден файл подписи {PlayerSettings.Android.keystoreName}.";
        PlayerSettings.Android.keystorePass = SessionState.GetString(StorePassKey, "");
        PlayerSettings.Android.keyaliasPass = SessionState.GetString(AliasPassKey, "");
        return null;
    }

    private static void ForgetPasswords()
    {
        SessionState.EraseString(StorePassKey);
        SessionState.EraseString(AliasPassKey);
        PlayerSettings.Android.keystorePass = "";
        PlayerSettings.Android.keyaliasPass = "";
    }

    private static string GitCommit()
    {
        try
        {
            using var git = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("git", "log -1 --format=%h,%D")
            {
                RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true,
            });
            string[] parts = git.StandardOutput.ReadToEnd().Trim().Split(new[] { ',' }, 3);
            return parts[0] + (parts.Length > 1 ? " " + parts[1].Replace("HEAD -> ", "") : "");
        }
        catch (Exception)
        {
            return "неизвестно"; // git не обязателен для сборки
        }
    }

    private static string[] Split(string list) => list.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

    private static void Stop()
    {
        EditorApplication.update -= Tick;
        SessionState.EraseString(QueueKey);
        SessionState.EraseString(CurrentKey);
        StoreBuildScenes.Restore();
    }

    private static void SetStatus(string text) => SessionState.SetString(StatusKey, text);

    private static void Fail(string text)
    {
        SetStatus(text);
        Debug.LogError("[AstroDrift] " + text);
    }
}
#endif
