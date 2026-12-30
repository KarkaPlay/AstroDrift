#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using YG;

[Serializable]
public class StoreBuildCheck
{
    public const string Ok = "ok", Warning = "warning", Failed = "failed";
    public string state;
    public string name;
    public string detail;
}

[Serializable]
public class StoreBuildRecord
{
    public string platform;
    public string title;
    public string version;
    public string when;
    public string code;      // ветка и коммит
    public string file;      // путь от папки версии; пусто, если сборка не удалась
    public string error;
    public float megabytes;
    public float minutes;
    public int warnings;
    public List<StoreBuildCheck> checks = new List<StoreBuildCheck>();

    public string State =>
        !string.IsNullOrEmpty(error) || checks.Any(c => c.state == StoreBuildCheck.Failed) ? StoreBuildCheck.Failed :
        checks.Any(c => c.state == StoreBuildCheck.Warning) ? StoreBuildCheck.Warning : StoreBuildCheck.Ok;
}

/// <summary>Отчёт о сборках версии: Builds/v{версия}/report.html, данные для него рядом в report.json.</summary>
public static class StoreBuildReport
{
    [Serializable]
    private class Storage { public List<StoreBuildRecord> builds = new List<StoreBuildRecord>(); }

    public static string Folder(string version) => Path.GetFullPath(Path.Combine("Builds", "v" + version));
    public static string HtmlPath(string version) => Path.Combine(Folder(version), "report.html");
    private static string DataPath(string version) => Path.Combine(Folder(version), "report.json");

    /// <summary>Новые сборки первыми.</summary>
    public static List<StoreBuildRecord> Load(string version)
    {
        string path = DataPath(version);
        if (!File.Exists(path)) return new List<StoreBuildRecord>();
        return JsonUtility.FromJson<Storage>(File.ReadAllText(path))?.builds ?? new List<StoreBuildRecord>();
    }

    public static void Add(StoreBuildRecord record)
    {
        string folder = Folder(record.version);
        Directory.CreateDirectory(folder);
        List<StoreBuildRecord> builds = Load(record.version);
        // Файлы, которые владелец удалил, и прошлые неудачи этой площадки в отчёте уже не нужны.
        builds.RemoveAll(b => string.IsNullOrEmpty(b.file)
            ? b.platform == record.platform
            : !File.Exists(Path.Combine(folder, b.file)));
        builds.Insert(0, record);
        File.WriteAllText(DataPath(record.version), JsonUtility.ToJson(new Storage { builds = builds }, true));
        File.WriteAllText(HtmlPath(record.version), Html(record.version, builds));
    }

    /// <summary>Проверяет готовый файл и настройки, с которыми он собран.</summary>
    public static List<StoreBuildCheck> Check(StorePlatform platform, BuildReport report, string artifact)
    {
        var checks = new List<StoreBuildCheck>();
        void Add(bool ok, string name, string good, string bad, bool onlyWarn = false) => checks.Add(new StoreBuildCheck
        {
            state = ok ? StoreBuildCheck.Ok : onlyWarn ? StoreBuildCheck.Warning : StoreBuildCheck.Failed,
            name = name,
            detail = ok ? good : bad,
        });

        var info = new SerializedObject(InfoYG.Inst());
        using ZipArchive zip = ZipFile.OpenRead(artifact);
        string[] files = zip.Entries.Select(e => e.FullName).ToArray();
        bool Has(string pattern) => files.Any(f => Regex.IsMatch(f, pattern, RegexOptions.IgnoreCase));

        Add((report.summary.options & BuildOptions.Development) == 0,
            "Тип", "Release", "Development: для магазина не подходит");
        if (platform.IsApk)
        {
            int code = PlayerSettings.Android.bundleVersionCode, uploaded = StoreVersion.LastUpload.code;
            Add(code > uploaded, "Версия", $"{PlayerSettings.bundleVersion}, номер сборки {code}",
                $"{PlayerSettings.bundleVersion}, номер сборки {code}. В RuStore уже загружен {uploaded}, для новой загрузки нужен {uploaded + 1}", true);
        }
        else
            Add(true, "Версия", PlayerSettings.bundleVersion, "");

        string plugin = InfoYG.Inst().Basic.platform != null ? InfoYG.Inst().Basic.platform.NameBase() : "нет";
        Add(plugin == platform.PluginName.Replace("Integration", ""), "Платформа PluginYG", plugin, $"{plugin}, а нужна {platform.PluginName}");

        if (!platform.HasAds)
            Add(true, "Реклама", "Нет. Награды бесплатные, подписей и значков рекламы нет", "");
        else if (platform.PluginName == "YandexMobileAds")
        {
            bool test = info.FindProperty("common.yandexMobAdsTestingMode")?.boolValue ?? true;
            string[] ids = new[] { "yandexMobInterAdID", "yandexMobRewardAdID", "yandexMobBannerAdID" }
                .Select(f => info.FindProperty("common." + f)?.stringValue ?? "").ToArray();
            Add(!test && ids.All(id => id.StartsWith("R-M-")), "Реклама",
                "Есть, настоящие блоки: " + string.Join(", ", ids),
                test ? "Включён тестовый режим" : "Не заданы рекламные блоки R-M-…");
        }
        else
            Add(true, "Реклама", "Есть, показывает SDK площадки", "");

        if (platform.IsApk)
        {
            Add(PlayerSettings.productName == PluginYGBuildProfilePreparation.ProductName, "Название",
                PlayerSettings.productName, $"{PlayerSettings.productName}, а в магазине {PluginYGBuildProfilePreparation.ProductName}");
            Add(PlayerSettings.Android.useCustomKeystore, "Подпись",
                "Свой ключ " + Path.GetFileName(PlayerSettings.Android.keystoreName), "Отладочный ключ: магазин не примет");
            Add(Has(@"^lib/arm64-v8a/libil2cpp\.so$"), "Файлы", "Код игры для arm64 на месте", "Нет кода игры для arm64");
        }
        else
        {
            string index = ReadText(zip, "index.html");
            string name = Regex.Match(index, "productName: \"([^\"]*)\"").Groups[1].Value;
            Add(name.StartsWith("Astro Drift"), "Название", name, $"В index.html указано «{name}»", true);
            Add(index.Length > 0 && Has(@"^Build/.*\.data") && Has(@"^Build/.*\.wasm"), "Файлы",
                "index.html в корне архива, данные и код игры на месте", "Нет index.html в корне, данных или кода игры");
            bool yandexSdk = index.Contains("YaGames.init");
            if (platform.PluginName == "YandexGames")
                Add(yandexSdk, "SDK", "Подключён SDK Яндекс Игр", "Не найден SDK Яндекс Игр");
            else
                Add(!yandexSdk, "SDK", "Чужого SDK Яндекс Игр нет", "Остался SDK Яндекс Игр");
            int counter = info.FindProperty("Metrica.metricaCounterID")?.intValue ?? 0;
            Add(counter > 0, "Метрика", "Счётчик " + counter, "Не задан счётчик", true);
        }

        bool ru = Has("string-tables-russian"), en = Has("string-tables-english");
        Add(ru && en, "Языки", "Русский и английский",
            "В архиве не найдены тексты: " + (ru ? "" : "русский ") + (en ? "" : "английский") + ". Проверьте при запуске", true);
        return checks;
    }

    private static string ReadText(ZipArchive zip, string name)
    {
        ZipArchiveEntry entry = zip.GetEntry(name);
        if (entry == null) return "";
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    public static string Html(string version, List<StoreBuildRecord> builds)
    {
        string E(string text) => WebUtility.HtmlEncode(text ?? "");
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html lang=\"ru\"><head><meta charset=\"utf-8\"><title>Сборки ").Append(E(version))
            .Append("</title><style>").Append(Css).Append("</style></head><body><h1>Astro Drift ").Append(E(version))
            .Append("</h1>");

        foreach (var group in builds.GroupBy(b => b.platform))
        {
            StoreBuildRecord last = group.First();
            string verdict = !string.IsNullOrEmpty(last.error) ? "Не собрано" :
                last.State == StoreBuildCheck.Failed ? "Есть ошибки" :
                last.State == StoreBuildCheck.Warning ? "Проверьте" : "Проверки пройдены";
            html.Append($"<section><header><h2>{E(last.title)}</h2><b class=\"{last.State}\">{verdict}</b></header>");
            if (!string.IsNullOrEmpty(last.error))
                html.Append($"<p>{E(last.when)}</p><pre>{E(last.error)}</pre>");
            else
                html.Append($"<p><a href=\"{E(Uri.EscapeUriString(last.file.Replace('\\', '/')))}\">{E(Path.GetFileName(last.file))}</a>, " +
                            $"{last.megabytes:0.0} МБ</p><p class=\"dim\">{E(last.when)}, сборка {last.minutes:0.0} мин, " +
                            $"предупреждений Unity: {last.warnings}. Код: {E(last.code)}</p>");

            if (last.checks.Count > 0)
            {
                html.Append("<table>");
                foreach (StoreBuildCheck c in last.checks)
                {
                    string mark = c.state == StoreBuildCheck.Ok ? "✓" : c.state == StoreBuildCheck.Warning ? "!" : "✕";
                    html.Append($"<tr><td class=\"{c.state}\">{mark}</td><th>{E(c.name)}</th><td>{E(c.detail)}</td></tr>");
                }
                html.Append("</table>");
            }

            foreach (StoreBuildRecord old in group.Skip(1))
                html.Append($"<p class=\"dim\">Раньше: {E(Path.GetFileName(old.file))}, {E(old.when)}</p>");
            html.Append("</section>");
        }
        return html.Append("</body></html>").ToString();
    }

    private const string Css =
        ":root{color-scheme:light dark}body{font:15px/1.5 -apple-system,'Segoe UI',sans-serif;max-width:760px;margin:32px auto;padding:0 20px}" +
        "h1{font-size:26px}h2{font-size:19px;margin:0}section{border:1px solid #8885;border-radius:10px;padding:16px 20px;margin:16px 0}" +
        "header{display:flex;justify-content:space-between;align-items:center}p{margin:6px 0}.dim{opacity:.65;font-size:13px}" +
        "table{border-collapse:collapse;margin-top:10px;width:100%}td,th{text-align:left;vertical-align:top;padding:5px 12px 5px 0;border-top:1px solid #8883}" +
        "th{font-weight:600;white-space:nowrap}td:first-child{width:16px;font-weight:700}td{overflow-wrap:anywhere}" +
        ".ok{color:#1a9a50}.warning{color:#c98200}.failed{color:#e0453a}pre{white-space:pre-wrap;font-size:13px}";
}
#endif
