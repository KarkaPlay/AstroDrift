#if UNITY_EDITOR
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>ВРЕМЕННЫЙ диагностический зонд (удаляется после проверки).
/// Гоняет полный цикл открытия/закрытия обоих экранов и печатает alpha корабля.</summary>
public class TempShipFadeProbe : MonoBehaviour
{
    private IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(1.0f);

        var ship = ShipController.Instance;
        if (ship == null) { Debug.LogError("PROBE: no ship"); yield break; }

        var loads = UnityEngine.Object.FindObjectsByType<UpgradeScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var sets = UnityEngine.Object.FindObjectsByType<SettingsScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var sb = new StringBuilder();
        sb.AppendLine("=== SHIP FADE PROBE ===");
        sb.AppendLine("REST alpha=" + A(ship));

        // ——— ПРОКАЧКА ———
        var up = loads[0];
        up.Show();
        sb.AppendLine("UPGRADE_OPEN   immediately a=" + A(ship) + " nodes=" + CountNodes(up.transform, "Overflow"));
        yield return new WaitForSecondsRealtime(0.6f);
        sb.AppendLine("UPGRADE_OPEN   settled   a=" + A(ship) + " IsOpen=" + up.IsOpen);
        up.Close();
        sb.AppendLine("UPGRADE_CLOSE  immediately a=" + A(ship));
        yield return new WaitForSecondsRealtime(0.6f);
        sb.AppendLine("UPGRADE_CLOSE  settled   a=" + A(ship) + " IsOpen=" + up.IsOpen);

        // ——— НАСТРОЙКИ ———
        var st = sets[0];
        st.Show();
        sb.AppendLine("SETTINGS_OPEN  immediately a=" + A(ship));
        yield return new WaitForSecondsRealtime(0.6f);
        sb.AppendLine("SETTINGS_OPEN  settled   a=" + A(ship) + " IsOpen=" + st.IsOpen);
        st.Close();
        sb.AppendLine("SETTINGS_CLOSE immediately a=" + A(ship));
        yield return new WaitForSecondsRealtime(0.6f);
        sb.AppendLine("SETTINGS_CLOSE settled   a=" + A(ship) + " IsOpen=" + st.IsOpen);

        // ——— ЛИК-ТЕСТ 1: забег из открытого экрана ———
        st.Show();
        yield return new WaitForSecondsRealtime(0.5f);
        sb.AppendLine("LEAK1 settings open, a=" + A(ship));
        GameManager.Instance.BeginRun();
        sb.AppendLine("LEAK1 state=" + GameManager.Instance.State + " a=" + A(ship) + " (expect Playing/1.000)");

        // ——— ЛИК-ТЕСТ 2: закрытие экрана в обход Close() через смену Screen ———
        yield return new WaitForSecondsRealtime(0.4f);
        bool aliveBefore = ship.gameObject.activeSelf;
        GameManager.Instance.GoHome();
        yield return new WaitForSecondsRealtime(0.6f);
        sb.AppendLine("LEAK2 GoHome state=" + GameManager.Instance.State + " a=" + A(ship));
        up.Show();
        yield return new WaitForSecondsRealtime(0.5f);
        sb.AppendLine("LEAK2 upgrade reopened a=" + A(ship));
        GameManager.Instance.BeginRun();
        sb.AppendLine("LEAK2 force-closed on run start: state=" + GameManager.Instance.State + " a=" + A(ship)
                      + " upgradeOpen=" + up.IsOpen + " (expect Playing/1.000/False)");

        // ——— ИНВАРИАНТЫ ГЕЙМПЛЕЯ ———
        yield return new WaitForSecondsRealtime(0.5f);
        ship.SetInvulnerable(0.5f);
        yield return new WaitForSecondsRealtime(0.2f);
        var vis = ship.transform.Find("Visual").GetComponent<Renderer>();
        sb.AppendLine("BLINK during invuln: renderer.enabled=" + vis.enabled + " menuAlpha=" + A(ship));
        yield return new WaitForSecondsRealtime(0.5f);
        sb.AppendLine("BLINK after invuln: renderer.enabled=" + vis.enabled + " menuAlpha=" + A(ship));
        ship.Kill();
        sb.AppendLine("KILL: renderer.enabled=" + vis.enabled + " dead=" + ship.IsDead + " menuAlpha=" + A(ship));

        Debug.Log(sb.ToString());
    }

    private static string A(ShipController s) => s.MenuAlpha.ToString("F3");

    private static int CountNodes(Transform root, string name)
    {
        int n = 0;
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) n++;
        return n;
    }
}
#endif
