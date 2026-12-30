#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Очередь сборки не зависит от открытой сцены: на время работы редактор держит пустую.
///
/// Смена профиля помечала сцену Game несохранённой, хотя её содержимое не менялось: в сцене есть
/// [ExecuteAlways] (HudSafeAreaAnchor, HudResponsiveLayout), которые пересчитывают RectTransform после
/// перезагрузки скриптов и при другом размере экрана. С такой пометкой Addressables и Unity собирать
/// отказываются или показывают модальное окно. В пустой сцене помечать нечего.
/// </summary>
public static class StoreBuildScenes
{
    private const string OpenedKey = "AstroDrift.StoreBuild.OpenedScenes"; // первой идёт активная

    /// <summary>Есть ли в открытых сценах правки, которых нет на диске. Пустая пометка не считается.</summary>
    public static bool HasRealChanges() => OpenScenes().Any(IsReallyChanged);

    /// <summary>Запоминает открытые сцены и закрывает их. Вызывать, когда правки уже сохранены.</summary>
    public static void Close()
    {
        string active = SceneManager.GetActiveScene().path;
        SessionState.SetString(OpenedKey, string.Join("\n", OpenScenes().Where(s => s.isLoaded).Select(s => s.path)
            .Where(path => path.Length > 0).OrderByDescending(path => path == active)));
        OpenEmpty();
    }

    /// <summary>
    /// Перед каждой сборкой: снова пустая сцена. Если человек успел что-то открыть и поправить,
    /// правки сохраняются без вопросов. Возвращает, что было сохранено, или null.
    /// </summary>
    public static string KeepClosed()
    {
        string saved = null;
        PrefabStage prefab = PrefabStageUtility.GetCurrentPrefabStage();
        if (prefab != null)
        {
            if (prefab.scene.isDirty)
            {
                PrefabUtility.SaveAsPrefabAsset(prefab.prefabContentsRoot, prefab.assetPath);
                prefab.ClearDirtiness();
                saved = prefab.assetPath;
            }
            StageUtility.GoToMainStage();
        }

        foreach (Scene scene in OpenScenes().Where(IsReallyChanged).ToArray())
        {
            string path = scene.path.Length > 0 ? scene.path : $"Assets/Scenes/Autosave-{DateTime.Now:yyyyMMdd-HHmmss}.unity";
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new IOException($"Не удалось сохранить изменённую сцену {path}.");
            saved = path;
        }

        if (!IsEmptyAndClean()) OpenEmpty();
        return saved;
    }

    /// <summary>Возвращает сцены, которые были открыты до сборки.</summary>
    public static void Restore()
    {
        string[] paths = SessionState.GetString(OpenedKey, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(File.Exists).ToArray();
        SessionState.EraseString(OpenedKey);
        // Если за это время человек сам открыл другую сцену, её не трогаем.
        if (EditorApplication.isPlayingOrWillChangePlaymode || OpenScenes().Any(s => s.path.Length > 0 || s.rootCount > 0)) return;
        for (int i = 0; i < paths.Length; i++)
            EditorSceneManager.OpenScene(paths[i], i == 0 ? OpenSceneMode.Single : OpenSceneMode.Additive);
    }

    private static Scene[] OpenScenes() =>
        Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();

    private static bool IsEmptyAndClean()
    {
        Scene[] scenes = OpenScenes();
        return scenes.Length == 1 && scenes[0].path.Length == 0 && scenes[0].rootCount == 0 && !scenes[0].isDirty;
    }

    private static void OpenEmpty() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

    private static bool IsReallyChanged(Scene scene)
    {
        if (!scene.isDirty) return false;
        if (scene.path.Length == 0) return scene.rootCount > 0;
        if (!File.Exists(scene.path)) return true;

        const string copy = "Temp/StoreBuildSceneCheck.unity";
        try
        {
            // Копия не меняет ни саму сцену, ни её пометку. Не сохранилась — считаем, что правки есть.
            return !EditorSceneManager.SaveScene(scene, copy, true) ||
                   !File.ReadAllBytes(copy).SequenceEqual(File.ReadAllBytes(scene.path));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[AstroDrift] Не удалось сравнить сцену {scene.path} с диском: {e.Message}");
            return true;
        }
        finally
        {
            if (File.Exists(copy)) File.Delete(copy);
        }
    }
}
#endif
