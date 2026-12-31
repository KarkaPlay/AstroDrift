using UnityEngine.Localization;
using UnityEngine.Localization.Pseudo;

/// <summary>
/// Ридер таблицы GameTexts для рантайм-компонуемых строк (§3.3 ТЗ): там, где ноды нет
/// или строка собирается из многих ключей.
/// • L10n.Get(key) — чтение только из предварительно загруженного кэша; неготовность = null.
/// • L10n.GetFormatted(key, args) — то же + string.Format уже готовыми аргументами.
/// Единый контракт проверки у вызывающих — string.IsNullOrEmpty (N3).
/// Переводы правятся владельцем в Assets/Localizations/GameTexts_en/ru.asset.
/// </summary>
public static class L10n
{
    private const string TableName = "GameTexts";

    /// <summary>Читает только предварительно загруженную таблицу. Не вызывает
    /// StringDatabase.GetTable и не инициирует синхронную Addressables загрузку.</summary>
    public static string Get(string key)
    {
        try
        {
            var table = LanguageService.LoadedGameTexts;
            if (table == null) return null;
            var entry = table.GetEntry(key);
            if (entry == null) return null;
            string s = entry.GetLocalizedString();
            return string.IsNullOrEmpty(s) ? null : s;
        }
        catch (System.Exception)
        {
            return null; // локаль/таблица ещё не готова
        }
    }

    /// <summary>Безопасное чтение LocalizedString только после загрузки GameTexts
    /// для текущей локали. Явный LocaleOverride на другую локаль возвращает fallback.</summary>
    public static string GetLocalizedString(LocalizedString localizedString, string fallback = null)
    {
        if (localizedString == null || !LanguageService.GameTextsReady)
            return fallback;

        try
        {
            var locale = LanguageService.CurrentLocale;
            if (locale == null || (localizedString.LocaleOverride != null && localizedString.LocaleOverride != locale))
                return fallback;

            if (localizedString.TableReference.TableCollectionName != TableName)
                return fallback;

            // Do not call LocalizedString.GetLocalizedString here: its implementation
            // starts a table-entry Addressables operation and immediately WaitForCompletion,
            // even when the parent table was preloaded. Read the entry straight from the
            // cached table instead; these UI title/name references carry plain strings.
            var table = LanguageService.LoadedGameTexts;
            var entryReference = localizedString.TableEntryReference;
            var entry = table == null ? null : entryReference.ReferenceType == UnityEngine.Localization.Tables.TableEntryReference.Type.Id
                ? table.GetEntry(entryReference.KeyId)
                : entryReference.ReferenceType == UnityEngine.Localization.Tables.TableEntryReference.Type.Name
                    ? table.GetEntry(entryReference.Key)
                    : null;
            if (entry == null) return fallback;

            string value = entry.GetLocalizedString(null, localizedString.Arguments, locale as PseudoLocale);
            return string.IsNullOrEmpty(value) ? fallback : value;
        }
        catch (System.Exception)
        {
            return fallback;
        }
    }

    public static string GetFormatted(string key, params object[] args)
    {
        string s = Get(key);
        if (s == null) return null;
        if (args == null || args.Length == 0) return s;
        try
        {
            return string.Format(s, args);
        }
        catch (System.FormatException)
        {
            // Перевод просит больше подстановок, чем даёт код: текст возьмёт запасной вариант,
            // а вызывающий код (например, показ плашки) не оборвётся на полпути.
            UnityEngine.Debug.LogWarning($"[L10n] {key}: подстановки не совпали с переводом «{s}».");
            return null;
        }
    }
}
