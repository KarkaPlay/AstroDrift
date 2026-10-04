using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Нижняя кнопка меню (ТЗ v1.10: Настройки / Прокачка / Магазин).
/// Клик логирует событие и НЕ стартует игру (кнопка перехватывает тап раньше
/// полноэкранной зоны Btn_TapToPlay). Экраны есть у «Настройки» и «Прокачка»;
/// «Магазин» по-прежнему только логирует.
/// </summary>
[RequireComponent(typeof(Button))]
public class MenuButtonUI : MonoBehaviour
{
    [Tooltip("Идентификатор для аналитики: settings / upgrade / shop")]
    [SerializeField] private string id = "settings";

    /// <summary>Экран, который открывает кнопка. Ничего = только аналитика (шоп).</summary>
    public enum MenuAction { None, OpenSettings, OpenUpgrade }

    [Tooltip("Что делать по клику. Настройки → OpenSettings, Прокачка → OpenUpgrade; магазин оставить None")]
    [SerializeField] private MenuAction action = MenuAction.None;

    [Tooltip("Корень экрана настроек (SettingsScreen). Обязателен при action = OpenSettings")]
    [SerializeField] private SettingsScreen targetScreen;

    [Tooltip("Корень экрана прокачки (UpgradeScreen). Обязателен при action = OpenUpgrade")]
    [SerializeField] private UpgradeScreen targetUpgradeScreen;

    private void OnEnable()
    {
        var btn = GetComponent<Button>();
        btn.onClick.RemoveListener(OnClick);
        btn.onClick.AddListener(OnClick);
        ValidateTarget();
    }

    private void OnDisable()
    {
        var btn = GetComponent<Button>();
        if (btn != null) btn.onClick.RemoveListener(OnClick);
    }

    private void OnClick()
    {
        Analytics.Log("menu_button", new Dictionary<string, object> { { "id", id } });
        switch (action)
        {
            case MenuAction.OpenSettings:
                if (targetScreen != null) targetScreen.Show();
                else Debug.LogError("MenuButtonUI «" + id + "»: action = OpenSettings, но targetScreen пуст — экран «НАСТРОЙКИ» не откроется.", this);
                break;
            case MenuAction.OpenUpgrade:
                if (targetUpgradeScreen != null) targetUpgradeScreen.Show();
                else Debug.LogError("MenuButtonUI «" + id + "»: action = OpenUpgrade, но targetUpgradeScreen пуст — экран «ПРОКАЧКА» не откроется. Ссылка на префаб-инстансе задаётся override'ом в сцене Game.", this);
                break;
        }
    }

    /// <summary>Проверка цели при загрузке сцены: action без ссылки — немой no-op (инцидент:
    /// targetUpgradeScreen на инстансе StartPanel.prefab так и не был проставлен в Game.unity).
    /// Ошибка вместо тишины — как в GameUI.ValidateMandatoryRefs.</summary>
    private void ValidateTarget()
    {
        if (action == MenuAction.None) return;
        bool missing = action == MenuAction.OpenSettings ? targetScreen == null : targetUpgradeScreen == null;
        if (!missing) return;
        string field = action == MenuAction.OpenSettings ? "targetScreen" : "targetUpgradeScreen";
        Debug.LogError("MenuButtonUI «" + id + "»: action = " + action + ", но " + field
            + " пуст — клик ничего не откроет. Ссылка на инстансе префаба задаётся override'ом в сцене Game.", this);
    }
}
