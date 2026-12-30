#if Review_yg
using System;
using UnityEngine;
using YG;

namespace YG
{
    public partial interface IPlatformsYG2
    {
        /// <summary>Наше дополнение к модулю Review: площадки, где разрешение на окно живёт недолго
        /// (RuStore — около 5 минут), получают его здесь. Остальным хватает проверки при запуске.</summary>
        void LoadReview() { }
    }
}

/// <summary>
/// Окно оценки через модуль Review из PluginYG2, один код для всех площадок. Яндекс Игры модуль
/// поддерживает сам, RuStore подключён в _Platform/RuStore/RuStoreReviewPlatform.cs.
/// Если у площадки реализации нет, YG2.reviewCanShow остаётся false и окна просто не будет.
/// </summary>
public sealed class PluginYGReviewService : IReviewService
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install() => PlatformServices.Register((IReviewService)new PluginYGReviewService());

    /// <summary>Почему площадка не открыла окно. Пишет реализация площадки; null — отказа не было.</summary>
    public static string Refusal;
    private static bool _asked;

    private Action<bool> _onSent;

    public bool IsWaiting => _asked && Refusal == null && !CanShow;

    public string Status =>
        Refusal != null ? "отказ: " + Refusal
        : !YG2.isSDKEnabled ? "PluginYG ещё не запустился"
        : CanShow ? "окно готово к показу"
        : IsWaiting ? "ответа пока нет"
        : "ещё не спрашивали";

    public bool CanShow => YG2.isSDKEnabled && YG2.reviewCanShow;

    public void Prepare()
    {
        Refusal = null;
        _asked = true;
        YG2.iPlatform.LoadReview();
    }

    public void Show(Action<bool> onClosed)
    {
        Refusal = null;
        _asked = false;
        if (_onSent != null) YG2.onReviewSent -= _onSent; // прошлый показ так и не ответил
        _onSent = _ =>
        {
            YG2.onReviewSent -= _onSent;
            _onSent = null;
            onClosed?.Invoke(Refusal == null);
        };
        YG2.onReviewSent += _onSent;
        YG2.reviewCanShow = false; // одно разрешение — один показ
        YG2.ReviewShow();
    }
}
#endif
