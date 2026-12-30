using System;

/// <summary>Площадка без окна оценки (itch.io, редактор без профиля): игра его не предлагает.</summary>
public sealed class NullReviewService : IReviewService
{
    public bool CanShow => false;
    public void Prepare() { }
    public void Show(Action onClosed) => onClosed?.Invoke();
}
