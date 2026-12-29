/// <summary>
/// Жизненный цикл, который требует площадка. Яндекс Игры: GameReady (лоадер площадки
/// скрывается, игра интерактивна), GameplayStart/Stop (границы реального геймплея —
/// обязательны для модерации). На RuStore — no-op.
/// </summary>
public interface IPlatformLifecycle
{
    /// <summary>Площадка просит поставить забег на паузу (Яндекс: событие game_api_pause).
    /// Снимает паузу всегда игрок.</summary>
    event System.Action PauseRequested;

    void GameReady();
    void GameplayStart();
    void GameplayStop();
}
