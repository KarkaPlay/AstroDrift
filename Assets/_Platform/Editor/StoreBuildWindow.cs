#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Окно «Сборка»: те же кнопки, что в меню, состояние сборки и пароли подписи.</summary>
public class StoreBuildWindow : EditorWindow
{
    private VisualElement _targets;
    private VisualElement _passwords;
    private Label _status;
    private Button _cancel;
    private Button _reveal;

    [MenuItem("Сборка/Открыть окно", priority = 20)]
    public static void Open()
    {
        var window = GetWindow<StoreBuildWindow>("Сборка");
        window.minSize = new Vector2(340, 260);
    }

    private void CreateGUI()
    {
        VisualElement root = rootVisualElement;
        root.style.paddingLeft = root.style.paddingRight = 8;
        root.style.paddingTop = root.style.paddingBottom = 8;

        _targets = new VisualElement();
        _targets.Add(TargetButton("RuStore (APK)", StoreBuild.RuStore));
        _targets.Add(TargetButton("Яндекс Игры (ZIP)", StoreBuild.YandexGames));
        _targets.Add(TargetButton("itch.io (ZIP)", StoreBuild.ItchIO));
        root.Add(_targets);

        _status = new Label { style = { whiteSpace = WhiteSpace.Normal, marginTop = 10, marginBottom = 10 } };
        root.Add(_status);

        _passwords = new VisualElement();
        var storePass = new TextField("Пароль хранилища") { isPasswordField = true };
        var aliasPass = new TextField("Пароль ключа") { isPasswordField = true, tooltip = "Пусто, если такой же" };
        _passwords.Add(storePass);
        _passwords.Add(aliasPass);
        _passwords.Add(new Button(() =>
        {
            string store = storePass.value, alias = aliasPass.value;
            storePass.value = aliasPass.value = "";
            StoreBuild.ContinueWithPasswords(store, alias);
        }) { text = "Продолжить" });
        root.Add(_passwords);

        _cancel = new Button(StoreBuild.Cancel) { text = "Отменить" };
        root.Add(_cancel);
        _reveal = new Button(() => EditorUtility.RevealInFinder(StoreBuild.Artifact)) { text = "Показать файл" };
        root.Add(_reveal);

        Refresh();
        root.schedule.Execute(Refresh).Every(300);
    }

    private static Button TargetButton(string text, string profileName) =>
        new Button(() => StoreBuild.Request(profileName)) { text = text, style = { height = 30 } };

    private void Refresh()
    {
        _status.text = StoreBuild.Status;
        _targets.SetEnabled(!StoreBuild.IsWaiting);
        Show(_passwords, StoreBuild.NeedsPasswords);
        Show(_cancel, StoreBuild.IsWaiting);
        Show(_reveal, StoreBuild.Artifact.Length > 0);
    }

    private static void Show(VisualElement element, bool visible) =>
        element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
}
#endif
