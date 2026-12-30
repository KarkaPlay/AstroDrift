#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Версия игры и номер сборки Android для окна «Сборка»: что стоит сейчас, что загружено в RuStore
/// и что писать дальше. Текущие значения живут в Player Settings, последняя загрузка записана в
/// ProjectSettings/StoreUploads.json: узнать её у магазина Unity не может, её отмечает владелец.
/// </summary>
public static class StoreVersion
{
    [Serializable]
    public class Upload
    {
        public string version = "";
        public int code;
    }

    private const string SettingsPath = "ProjectSettings/ProjectSettings.asset";
    private const string UploadPath = "ProjectSettings/StoreUploads.json";

    /// <summary>Версия из общих Player Settings: профиль ItchIO хранит собственную копию, она не в счёт.</summary>
    public static string Current => Read("bundleVersion");
    public static int Code => int.TryParse(Read("AndroidBundleVersionCode"), out int code) ? code : 0;

    public static Upload LastUpload =>
        File.Exists(UploadPath) ? JsonUtility.FromJson<Upload>(File.ReadAllText(UploadPath)) : new Upload();

    public static void MarkUploaded() =>
        File.WriteAllText(UploadPath, JsonUtility.ToJson(new Upload { version = Current, code = Code }, true) + "\n");

    public static bool IsValid(string version) => Regex.IsMatch(version ?? "", @"^\d+(\.\d+){1,2}[a-z]?$");

    /// <summary>1.11 → 1.11.1, 1.11.1 → 1.11.2.</summary>
    public static string NextFix(string version)
    {
        int[] n = Numbers(version);
        return $"{n[0]}.{n[1]}.{n[2] + 1}";
    }

    /// <summary>1.11 → 1.12, 1.11.1 → 1.12.</summary>
    public static string NextFeature(string version)
    {
        int[] n = Numbers(version);
        return $"{n[0]}.{n[1] + 1}";
    }

    private static int[] Numbers(string version) =>
        Regex.Matches(version ?? "", @"\d+").Cast<Match>().Select(m => int.Parse(m.Value))
            .Concat(new[] { 0, 0, 0 }).Take(3).ToArray();

    /// <summary>Записывает версию в общие Player Settings. Возвращает текст ошибки или null.</summary>
    public static string Set(string version, int code)
    {
        if (!IsValid(version)) return "Версия пишется числами через точку, например 1.12 или 1.12.1.";
        if (code < 1) return "Номер сборки: целое число от 1.";

        // Не PlayerSettings.bundleVersion: при активном профиле ItchIO оно изменило бы только его копию.
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(SettingsPath)[0]);
        settings.FindProperty("bundleVersion").stringValue = version;
        settings.FindProperty("AndroidBundleVersionCode").intValue = code;
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        return Current == version && Code == code
            ? null
            : "Unity не сохранила версию. Включите профиль RuStore в Build Profiles и введите её ещё раз.";
    }

    private static string Read(string field)
    {
        Match match = Regex.Match(File.ReadAllText(SettingsPath), $@"^  {field}: ([^\s']+)", RegexOptions.Multiline);
        return match.Success ? match.Groups[1].Value : null;
    }
}
#endif
