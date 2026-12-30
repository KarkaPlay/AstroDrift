using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Когда просить оценку. Одинаково для всех площадок, само окно открывает PlatformServices.Review.
///
/// Момент: игрок уходит с экрана смерти («Ещё раз» или «Домой») после удачного забега — это пауза,
/// в которой обычно стоит полноэкранная реклама; вместо окна оценки реклама в этот раз не показывается.
/// Своих вопросов и кнопок «Оцените игру» нет: правила RuStore их запрещают.
/// </summary>
public static class ReviewFlow
{
    private const string PrefsFinishedRuns = "totalSessionCount"; // пишет AdsFlow
    private const string PrefsLastAsk = "reviewLastAskTimestamp";
    private const string PrefsAskCount = "reviewAskCount";

    private const double PermitSeconds = 240.0; // разрешение RuStore живёт около 5 минут

    private static bool _goodRun;
    private static double _preparedAt = double.NegativeInfinity;

    /// <summary>Начало забега: спрашиваем площадку заранее. Ответ идёт до нескольких секунд, и после
    /// смерти игрок успевал нажать «Ещё раз» раньше него.</summary>
    public static void OnRunStarted(GameConfig config)
    {
        _goodRun = false;
        if (MayAsk(config, FinishedRuns + 1)) Prepare();
    }

    /// <summary>Конец забега: запоминаем, удачный ли он. Устаревшее разрешение запрашиваем заново.</summary>
    public static void OnRunEnded(GameConfig config, bool newBest, float runTime)
    {
        _goodRun = newBest || runTime >= config.reviewGoodRunSeconds;
        if (IsRightMoment(config) && Now() - _preparedAt > PermitSeconds) Prepare();
    }

    private static void Prepare()
    {
        _preparedAt = Now();
        PlatformServices.Review.Prepare();
    }

    /// <summary>
    /// Открыть окно, если время пришло и площадка готова. true — окно запрошено, next(показано ли оно)
    /// вызовется после него; false — ничего не произошло, вызывающий продолжает сам.
    /// </summary>
    public static bool TryShow(GameConfig config, Action<bool> next)
    {
        if (!IsRightMoment(config) || !PlatformServices.Review.CanShow) return false;
        _goodRun = false;

        int previousAsks = PlayerPrefs.GetInt(PrefsAskCount, 0);
        string previousAsk = PlayerPrefs.GetString(PrefsLastAsk, "0");
        int asks = previousAsks + 1;
        PlayerPrefs.SetInt(PrefsAskCount, asks);
        PlayerPrefs.SetString(PrefsLastAsk, Now().ToString("R", CultureInfo.InvariantCulture));
        PlayerPrefs.Save();
        // Поставил ли игрок оценку, RuStore не сообщает: считаем только показы.
        Analytics.Log("review_requested", new Dictionary<string, object>
        {
            { "finished_runs", FinishedRuns },
            { "ask_number", asks },
        });

        PlatformServices.Review.Show(shown =>
        {
            if (!shown) // игрок окна не видел — попытку не тратим
            {
                PlayerPrefs.SetInt(PrefsAskCount, previousAsks);
                PlayerPrefs.SetString(PrefsLastAsk, previousAsk);
                PlayerPrefs.Save();
            }
            next(shown);
        });
        return true;
    }

    /// <summary>Для ReviewDiagnostics: забыть прошлые показы. Ограничения самой площадки остаются.</summary>
    public static void ForgetAsks()
    {
        PlayerPrefs.DeleteKey(PrefsAskCount);
        PlayerPrefs.DeleteKey(PrefsLastAsk);
        PlayerPrefs.Save();
    }

    /// <summary>Для ReviewDiagnostics: что мешает показу со стороны самой игры.</summary>
    public static string Describe(GameConfig config)
    {
        double days = (Now() - LastAsk) / 86400.0;
        return $"Закончено забегов: {FinishedRuns} (нужно {config.reviewMinFinishedRuns})\n" +
               $"Окно показано раз: {PlayerPrefs.GetInt(PrefsAskCount, 0)} (не больше {config.reviewMaxAsks})\n" +
               (LastAsk > 0 ? $"Прошлый показ: {Math.Floor(days)} дн. назад (нужно {config.reviewRepeatDays})\n" : "") +
               (MayAsk(config, FinishedRuns)
                   ? $"Игра готова показать окно после забега с рекордом или от {config.reviewGoodRunSeconds} секунд"
                   : "Игра сейчас не станет показывать окно сама");
    }

    private static int FinishedRuns => PlayerPrefs.GetInt(PrefsFinishedRuns, 0);

    private static double LastAsk =>
        double.TryParse(PlayerPrefs.GetString(PrefsLastAsk, "0"), NumberStyles.Float,
            CultureInfo.InvariantCulture, out double last) ? last : 0.0;

    private static bool IsRightMoment(GameConfig config) => _goodRun && MayAsk(config, FinishedRuns);

    private static bool MayAsk(GameConfig config, int finishedRuns) =>
        config != null &&
        finishedRuns >= config.reviewMinFinishedRuns &&
        PlayerPrefs.GetInt(PrefsAskCount, 0) < config.reviewMaxAsks &&
        Now() - LastAsk >= config.reviewRepeatDays * 86400.0;

    private static double Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}
