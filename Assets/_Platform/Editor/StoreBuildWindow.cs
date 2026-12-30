#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Окно «Сборка»: площадки с галочками, очередь сборки и отчёт.</summary>
public class StoreBuildWindow : EditorWindow
{
    private const string SelectedKey = "AstroDrift.StoreBuild.Selected.";
    private static readonly Color Green = new Color(0.25f, 0.75f, 0.42f);
    private static readonly Color Amber = new Color(0.88f, 0.6f, 0.12f);
    private static readonly Color Red = new Color(0.9f, 0.35f, 0.3f);
    private static readonly Color Dim = new Color(0.5f, 0.5f, 0.5f);

    private readonly List<(StorePlatform platform, Label state, string lastText, Color lastColor)> _rows =
        new List<(StorePlatform, Label, string, Color)>();
    private VisualElement _list;
    private VisualElement _passwords;
    private Label _title;
    private Label _status;
    private Toggle _all;
    private Button _build;
    private Button _cancel;
    private Button _report;
    private Button _folder;
    private string _version;

    [MenuItem("Сборка/Окно сборки", priority = 1)]
    public static void Open()
    {
        var window = GetWindow<StoreBuildWindow>("Сборка");
        window.minSize = new Vector2(420, 380);
    }

    /// <summary>Перечитать площадки и отчёт, если окно открыто.</summary>
    public static void Reload()
    {
        foreach (StoreBuildWindow window in Resources.FindObjectsOfTypeAll<StoreBuildWindow>())
            if (window._list != null) window.Rebuild();
    }

    private void OnProjectChange()
    {
        if (_list != null) Rebuild();
    }

    private void CreateGUI()
    {
        VisualElement root = rootVisualElement;
        root.style.paddingLeft = root.style.paddingRight = 14;
        root.style.paddingTop = root.style.paddingBottom = 12;

        _title = new Label { style = { fontSize = 18, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 8 } };
        root.Add(_title);

        _all = new Toggle { text = "Все площадки", style = { marginLeft = 10, marginBottom = 4 } };
        _all.RegisterValueChangedCallback(change =>
        {
            foreach (var row in _rows.Where(r => r.platform.Problem == null)) SetSelected(row.platform, change.newValue);
            Rebuild();
        });
        root.Add(_all);

        var scroll = new ScrollView { style = { flexGrow = 1, flexShrink = 1 } };
        _list = new VisualElement();
        scroll.Add(_list);
        root.Add(scroll);

        _status = new Label { style = { whiteSpace = WhiteSpace.Normal, marginTop = 10, marginBottom = 10 } };
        root.Add(_status);
        root.Add(_passwords = CreatePasswords());

        _build = new Button(() => StoreBuild.Request(Selected().Select(p => p.Name)))
        {
            style = { height = 36, fontSize = 14, unityFontStyleAndWeight = FontStyle.Bold },
        };
        root.Add(_build);
        _cancel = new Button(StoreBuild.Cancel) { text = "Отменить", style = { height = 36 } };
        root.Add(_cancel);

        var links = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 4 } };
        _report = new Button(() => Application.OpenURL(new Uri(StoreBuildReport.HtmlPath(_version)).AbsoluteUri))
            { text = "Открыть отчёт", style = { flexGrow = 1 } };
        _folder = new Button(() => EditorUtility.RevealInFinder(StoreBuildReport.HtmlPath(_version)))
            { text = "Показать файлы", style = { flexGrow = 1 } };
        links.Add(_report);
        links.Add(_folder);
        root.Add(links);

        Rebuild();
        root.schedule.Execute(Refresh).Every(300);
    }

    private static VisualElement CreatePasswords()
    {
        var box = new VisualElement { style = { marginBottom = 8 } };
        var storePass = new TextField("Пароль хранилища") { isPasswordField = true };
        var aliasPass = new TextField("Пароль ключа") { isPasswordField = true, tooltip = "Оставьте пустым, если такой же" };
        box.Add(storePass);
        box.Add(aliasPass);
        box.Add(new Button(() =>
        {
            string store = storePass.value, alias = aliasPass.value;
            storePass.value = aliasPass.value = "";
            StoreBuild.ContinueWithPasswords(store, alias);
        }) { text = "Продолжить" });
        return box;
    }

    private void Rebuild()
    {
        _version = StoreBuild.ProjectVersion() ?? "?";
        _title.text = "Astro Drift " + _version;
        List<StoreBuildRecord> builds = StoreBuildReport.Load(_version);
        BuildProfile active = BuildProfile.GetActiveBuildProfile();

        _rows.Clear();
        _list.Clear();
        foreach (StorePlatform platform in StorePlatform.All())
            _list.Add(CreateRow(platform, builds.FirstOrDefault(b => b.platform == platform.Name),
                active != null && platform.HasProfile && active.name == platform.Name));
        Refresh();
    }

    private VisualElement CreateRow(StorePlatform platform, StoreBuildRecord last, bool isActive)
    {
        var row = new VisualElement
        {
            style =
            {
                flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 6,
                paddingLeft = 10, paddingRight = 10, paddingTop = 8, paddingBottom = 8,
                backgroundColor = new Color(0.5f, 0.5f, 0.5f, 0.14f),
                borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6,
            },
        };

        var toggle = new Toggle { value = IsSelected(platform), style = { marginRight = 10 } };
        toggle.SetEnabled(platform.Problem == null);
        toggle.RegisterValueChangedCallback(change =>
        {
            SetSelected(platform, change.newValue);
            Refresh();
        });
        row.Add(toggle);

        var text = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
        text.Add(new Label(platform.Title) { style = { fontSize = 14, unityFontStyleAndWeight = FontStyle.Bold } });
        string about = platform.Problem ??
                       (platform.IsApk ? "APK" : "ZIP для веба") +
                       (platform.HasAds ? " · с рекламой" : " · без рекламы") +
                       (isActive ? " · текущий профиль" : "");
        text.Add(new Label(about)
        {
            style = { whiteSpace = WhiteSpace.Normal, fontSize = 11, color = platform.Problem != null ? Amber : Dim },
        });
        row.Add(text);

        if (!platform.HasProfile)
        {
            row.Add(new Button(() =>
            {
                platform.CreateProfile();
                Rebuild();
            }) { text = "Создать веб-профиль" });
            return row;
        }

        var state = new Label { style = { marginLeft = 10, unityTextAlign = TextAnchor.MiddleRight } };
        row.Add(state);
        string lastText = last == null ? "" :
            !string.IsNullOrEmpty(last.error) ? "✕ не собрано" :
            (last.State == StoreBuildCheck.Ok ? "✓ " : last.State == StoreBuildCheck.Warning ? "! " : "✕ ") +
            $"{last.megabytes:0.0} МБ\n{last.when}";
        Color lastColor = last == null || last.State == StoreBuildCheck.Ok ? Green :
            last.State == StoreBuildCheck.Warning ? Amber : Red;
        _rows.Add((platform, state, lastText, lastColor));
        return row;
    }

    private void Refresh()
    {
        bool running = StoreBuild.IsRunning;
        foreach (var row in _rows)
        {
            bool current = StoreBuild.Current == row.platform.Name, queued = StoreBuild.IsQueued(row.platform.Name);
            row.state.text = current ? "● сейчас" : queued ? "в очереди" : row.lastText;
            row.state.style.color = current ? Amber : queued ? Dim : row.lastColor;
        }

        int selected = Selected().Count();
        int available = _rows.Count(r => r.platform.Problem == null);
        _all.SetValueWithoutNotify(available > 0 && selected == available);
        _all.SetEnabled(!running);
        _list.SetEnabled(!running);
        _status.text = StoreBuild.Status;
        _build.text = selected == 0 ? "Отметьте площадки" : $"Собрать ({selected})";
        _build.SetEnabled(selected > 0);

        bool passwords = StoreBuild.NeedsPasswords;
        Show(_passwords, passwords);
        Show(_build, !running && !passwords);
        Show(_cancel, running || passwords);
        bool hasReport = File.Exists(StoreBuildReport.HtmlPath(_version));
        _report.SetEnabled(hasReport);
        _folder.SetEnabled(hasReport);
    }

    private IEnumerable<StorePlatform> Selected() =>
        _rows.Select(r => r.platform).Where(p => p.Problem == null && IsSelected(p));

    private static bool IsSelected(StorePlatform platform) =>
        platform.Problem == null && EditorPrefs.GetBool(SelectedKey + platform.Name, true);

    private static void SetSelected(StorePlatform platform, bool value) =>
        EditorPrefs.SetBool(SelectedKey + platform.Name, value);

    private static void Show(VisualElement element, bool visible) =>
        element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
}
#endif
