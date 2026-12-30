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

    private static bool _goodRun;

    /// <summary>Конец забега: если просить уместно, заранее узнаём у площадки, доступно ли окно.</summary>
    public static void OnRunEnded(GameConfig config, bool newBest, float runTime)
    {
        _goodRun = newBest || runTime >= config.reviewGoodRunSeconds;
        if (IsRightMoment(config)) PlatformServices.Review.Prepare();
    }

    /// <summary>
    /// Открыть окно, если время пришло и площадка готова. true — окно открыто, next вызовется после него;
    /// false — ничего не произошло, вызывающий продолжает сам.
    /// </summary>
    public static bool TryShow(GameConfig config, Action next)
    {
        if (!IsRightMoment(config) || !PlatformServices.Review.CanShow) return false;
        _goodRun = false;

        int asks = PlayerPrefs.GetInt(PrefsAskCount, 0) + 1;
        PlayerPrefs.SetInt(PrefsAskCount, asks);
        PlayerPrefs.SetString(PrefsLastAsk, Now().ToString("R", CultureInfo.InvariantCulture));
        PlayerPrefs.Save();
        // Поставил ли игрок оценку, RuStore не сообщает: считаем только показы.
        Analytics.Log("review_requested", new Dictionary<string, object>
        {
            { "finished_runs", PlayerPrefs.GetInt(PrefsFinishedRuns, 0) },
            { "ask_number", asks },
        });

        PlatformServices.Review.Show(next);
        return true;
    }

    private static bool IsRightMoment(GameConfig config)
    {
        if (config == null || !_goodRun) return false;
        if (PlayerPrefs.GetInt(PrefsFinishedRuns, 0) < config.reviewMinFinishedRuns) return false;
        if (PlayerPrefs.GetInt(PrefsAskCount, 0) >= config.reviewMaxAsks) return false;

        double.TryParse(PlayerPrefs.GetString(PrefsLastAsk, "0"), NumberStyles.Float,
            CultureInfo.InvariantCulture, out double last);
        return Now() - last >= config.reviewRepeatDays * 86400.0;
    }

    private static double Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}
