#if STORE_YANDEX
using System;
using YG;

/// <summary>
/// GameReady / GameplayAPI Яндекса. Дедуп: GameReady — один раз; Start/Stop — только при смене
/// состояния (площадка просит не слать одинаковые вызовы подряд; GoHome из Death иначе задвоил бы Stop).
/// </summary>
public sealed class YandexGamesLifecycle : IPlatformLifecycle
{
    public event Action PauseRequested;

    private bool _ready, _playing;

    public YandexGamesLifecycle() => YG2.onPauseGame += OnPlatformPause;

    /// <summary>
    /// game_api_pause / game_api_resume (реклама, смена вкладки, сворачивание). Плагин сам шлёт
    /// GameplayStop на паузе и GameplayStart на возврате, но не знает, что игра осталась в меню
    /// паузы: без сверки площадка считала бы паузу геймплеем (п. 1.19.3 и 1.19.4 требований).
    /// </summary>
    private void OnPlatformPause(bool paused)
    {
        if (paused)
        {
            PauseRequested?.Invoke();
            return;
        }

        if (_playing && !YG2.isGameplaying) YG2.GameplayStart();
        else if (!_playing && YG2.isGameplaying) YG2.GameplayStop();
    }

    public void GameReady()
    {
        if (_ready) return;
        _ready = true;
        YG2.GameReadyAPI();
    }

    public void GameplayStart()
    {
        if (_playing) return;
        _playing = true;
        YG2.GameplayStart();
    }

    public void GameplayStop()
    {
        if (!_playing) return;
        _playing = false;
        YG2.GameplayStop();
    }
}
#endif
