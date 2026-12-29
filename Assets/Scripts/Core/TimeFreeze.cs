using UnityEngine;

/// <summary>
/// Единый владелец фриза времени (ТЗ §0.5, GDD §15.3): пауза и перк-выбор
/// идут через этот контроллер. Вход/выход резкий (1 кадр), без slow-mo компромиссов.
/// Во время фриза запрещён повторный вход (вложенные фризы) и пауза поверх перка.
/// </summary>
public static class TimeFreeze
{
    /// <summary>
    /// Не ровно 0: при нуле Time.time может отскочить назад на ~1e-8 с, и корутины, ждущие
    /// следующего кадра, не просыпаются — пауза, выбор модуля и экран смерти зависали.
    /// Мир при таком масштабе за минуту проходит 6 мс. Проверять фриз — только через Frozen.
    /// </summary>
    private const float FrozenScale = 0.0001f;

    public static bool Frozen { get; private set; }

    public static void Freeze()
    {
        // Повторный вход безвреден: пишем timeScale каждый раз, чтобы slow-mo смерти
        // (OnShipHit) не «залип» поверх фриза, если смерть случилась при активном фризе.
        Frozen = true;
        Time.timeScale = FrozenScale;
    }

    public static void Unfreeze()
    {
        if (!Frozen) return;
        Frozen = false;
        Time.timeScale = 1f;
    }

    /// <summary>
    /// Новый забег всегда стартует с нормальным временем. В отличие от Unfreeze,
    /// этот сброс также снимает внешний/устаревший timeScale=0, выставленный без
    /// синхронного обновления флага Frozen (например, платформенным SDK).
    /// </summary>
    public static void ResetForRun()
    {
        Frozen = false;
        Time.timeScale = 1f;
    }
}
