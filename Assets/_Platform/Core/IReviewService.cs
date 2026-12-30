using System;

/// <summary>
/// Системное окно оценки площадки. Когда его показывать, решает ReviewFlow, а не сервис.
/// </summary>
public interface IReviewService
{
    /// <summary>Площадка подтвердила, что окно можно открыть прямо сейчас.</summary>
    bool CanShow { get; }

    /// <summary>Заранее спросить площадку, доступно ли окно. Отказ игроку не показываем.</summary>
    void Prepare();

    /// <summary>
    /// Открыть окно. onClosed — не больше одного раза: true — окно было показано и закрыто,
    /// false — площадка его не открыла. Может не прийти совсем (Яндекс Игры молчат, если передумали).
    /// </summary>
    void Show(Action<bool> onClosed);

    /// <summary>Prepare вызван, а ответа ещё нет.</summary>
    bool IsWaiting { get; }

    /// <summary>Последний ответ площадки словами, для экрана ReviewDiagnostics.</summary>
    string Status { get; }
}
