using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Карточка уровня пилота (ТЗ v1.10): число уровня справа + заливка прогресс-бара.
/// Подпись «УРОВЕНЬ ПИЛОТА» живёт отдельным нодом с LocalizeStringEvent (ключ pilot_level_label).
/// Поля необязательные: отсутствующий нод просто не обновляется.
/// </summary>
public class LevelCardUI : MonoBehaviour
{
    [Tooltip("Крупное число уровня пилота (выравнивание по правому краю)")]
    [SerializeField] private TextMeshProUGUI levelValue;

    [Tooltip("Заливка прогресс-бара внутри Mask (UiProgressBar, анкоры)")]
    [SerializeField] private RectTransform barFill;

    [SerializeField] private CanvasGroup runFeedback;
    [SerializeField] private TextMeshProUGUI runXpGain;
    [SerializeField] private TextMeshProUGUI runLevelMessage;

    public int DisplayedLevel { get; private set; }
    public CanvasGroup RunFeedback => runFeedback;
    private void OnEnable() => Refresh();
    private void OnDisable() => EndRunFeedback(false);

    public void ShowProgress(int level, float progress, int earnedXp)
    {
        DisplayedLevel = level;
        if (levelValue != null) levelValue.text = level.ToString();
        UiProgressBar.Set(barFill, progress);
        if (runXpGain != null) runXpGain.text = L10n.GetFormatted("xp_gain", earnedXp);
    }

    public void BeginRunFeedback()
    {
        if (runFeedback != null)
        {
            runFeedback.gameObject.SetActive(true);
            runFeedback.alpha = 0f;
            runFeedback.blocksRaycasts = false;
            runFeedback.interactable = false;
        }
        if (runLevelMessage != null) runLevelMessage.gameObject.SetActive(false);
    }

    public void ShowLevelMessage(string key, params object[] args)
    {
        if (runLevelMessage == null) return;
        runLevelMessage.text = L10n.GetFormatted(key, args);
        runLevelMessage.gameObject.SetActive(true);
    }

    public void EndRunFeedback(bool refresh = true)
    {
        if (_levelPulse != null) { StopCoroutine(_levelPulse); _levelPulse = null; }
        if (levelValue != null) levelValue.rectTransform.localScale = Vector3.one;
        if (runFeedback != null) { runFeedback.alpha = 0f; runFeedback.gameObject.SetActive(false); }
        if (refresh) Refresh();
    }

    /// <summary>Заливка бара карточки — точка доступа для твина «old → new» (GDD_v3 §8a).</summary>
    public RectTransform BarFill => barFill;

    private Coroutine _levelPulse;

    /// <summary>Перечитывает уровень и прогресс (после забега меню показывает актуальное).</summary>
    public void Refresh()
    {
        var pilot = PilotProgressManager.Instance;
        if (pilot == null) return;
        ShowProgress(pilot.PilotLevel, pilot.ProgressToNextLevel(), 0);
    }

    /// <summary>Пульс числа уровня 1 → 1.15 → 1 (GDD_v3 §8b). Повторный вызов перезапускает пульс.</summary>
    public void PulseLevelNumber(float dur = 0.45f)
    {
        if (levelValue == null) return;
        if (_levelPulse != null) StopCoroutine(_levelPulse);
        levelValue.rectTransform.localScale = Vector3.one;
        _levelPulse = StartCoroutine(UiAnim.Pulse(levelValue.rectTransform, 1.15f, dur));
    }
}
