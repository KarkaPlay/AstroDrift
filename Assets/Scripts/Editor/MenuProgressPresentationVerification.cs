#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Play-mode smoke check with an isolated save service; never writes player progress.</summary>
public static class MenuProgressPresentationVerification
{
    private sealed class MemorySave : ISaveService
    {
        private readonly Dictionary<string, object> values = new Dictionary<string, object>();
        public void SetInt(string key, int value) => values[key] = value;
        public int GetInt(string key, int defaultValue = 0) => values.TryGetValue(key, out var v) ? (int)v : defaultValue;
        public void SetString(string key, string value) => values[key] = value;
        public string GetString(string key, string defaultValue = "") => values.TryGetValue(key, out var v) ? (string)v : defaultValue;
        public void SetFloat(string key, float value) => values[key] = value;
        public float GetFloat(string key, float defaultValue = 0) => values.TryGetValue(key, out var v) ? (float)v : defaultValue;
        public bool HasKey(string key) => values.ContainsKey(key);
        public void Flush() { }
    }

    public static void Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Run this check in Play Mode.");
        var pilot = PilotProgressManager.Instance;
        var ui = UnityEngine.Object.FindFirstObjectByType<GameUI>();
        var card = UnityEngine.Object.FindObjectsByType<LevelCardUI>(FindObjectsInactive.Include, FindObjectsSortMode.None)[0];
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var fields = typeof(PilotProgressManager).GetFields(flags).Where(f => f.FieldType == typeof(int)).ToArray();
        var original = fields.ToDictionary(f => f, f => f.GetValue(pilot));
        var originalSave = PlatformServices.Save;
        var xpField = typeof(PilotProgressManager).GetField("<Xp>k__BackingField", flags);
        var levelField = typeof(PilotProgressManager).GetField("<PilotLevel>k__BackingField", flags);
        var pendingFields = new[] { "_pendingXpGain", "_pendingXpStart", "_hasPendingRunResult" }
            .Select(n => typeof(GameUI).GetField(n, flags)).ToArray();
        var pending = pendingFields.ToDictionary(f => f, f => f.GetValue(ui));
        float perSqrt = ((PilotProgressConfig)typeof(PilotProgressManager).GetField("config", flags).GetValue(pilot)).xpPerSqrtScore;
        Func<int, int> scoreFor = xp => Mathf.RoundToInt(xp / perSqrt * (xp / perSqrt)); // обратная к PilotProgressConfig.RunXp
        var report = new List<string>();
        bool restored = false;
        Action restore = () =>
        {
            if (restored) return;
            restored = true;
            PlatformServices.Register(originalSave);
            foreach (var entry in original) entry.Key.SetValue(pilot, entry.Value);
            ui.ShowStartImmediate();
            foreach (var entry in pending) entry.Key.SetValue(ui, entry.Value);
        };
        Action<int> begin = xp =>
        {
            xpField.SetValue(pilot, xp);
            levelField.SetValue(pilot, PilotProgressManager.LevelFromXp(xp));
            pilot.ResetRunGrant();
        };
        PlatformServices.Register(new MemorySave());
        try
        {
            foreach (int gain in new[] { 0, 50, 200, 1100, 3000 })
            {
                begin(400);
                pilot.GrantRunXp(scoreFor(gain));
                pilot.GrantRunXp(scoreFor(gain)); // Home repeats the death grant.
                Assert(pilot.Xp == 400 + gain, "Duplicate XP grant");
                Assert(pilot.RunXpEarned == gain, "Run total was lost");
                Assert((int)pendingFields[0].GetValue(ui) == gain, "UI lost the complete run result");
                Assert((bool)pendingFields[2].GetValue(ui), "Result was not queued");
                report.Add("PASS gain=" + gain + " level=" + pilot.PilotLevel + " repeated Home preserved total");
            }
            begin(400);
            pilot.GrantRunXp(scoreFor(200));
            pilot.GrantRunXp(scoreFor(3000)); // Continue: cumulative score, only delta is saved.
            pilot.GrantRunXp(scoreFor(3000));
            Assert(pilot.Xp == 3400 && pilot.RunXpEarned == 3000, "Continue result is incorrect");
            report.Add("PASS Continue earned 3000, saved total 3400");
            ui.ShowStartCascade();
            var levels = new List<int> { card.DisplayedLevel };
            float start = Time.realtimeSinceStartup;
            EditorApplication.CallbackFunction tick = null;
            tick = () =>
            {
                try
                {
                    if (card.DisplayedLevel != levels[levels.Count - 1]) levels.Add(card.DisplayedLevel);
                    float elapsed = Time.realtimeSinceStartup - start;
                    if (elapsed < 12f && typeof(GameUI).GetField("_menuProgressAnim", flags).GetValue(ui) != null) return;
                    Assert(levels.SequenceEqual(new[] { 0, 1, 2, 3 }), "Level sequence: " + string.Join(",", levels));
                    Assert(!card.RunFeedback.gameObject.activeSelf, "Feedback did not disappear");
                    Assert(pilot.Xp == 3400, "Animation changed the saved progress");
                    report.Add("PASS animated levels 0,1,2,3; feedback hidden; XP unchanged");
                    ui.ShowStartCascade();
                    Assert(typeof(GameUI).GetField("_menuProgressAnim", flags).GetValue(ui) == null, "Result replayed");
                    report.Add("PASS result does not replay on a second menu show");
                    begin(400); pilot.GrantRunXp(scoreFor(3000)); ui.ShowStartCascade(); ui.ShowStartImmediate();
                    Assert(card.DisplayedLevel == 3 && !card.RunFeedback.gameObject.activeSelf, "Interrupted feedback was not cleaned up");
                    report.Add("PASS interrupted animation restores final level and hides feedback");
                    EditorApplication.update -= tick;
                    restore();
                    System.IO.File.WriteAllLines("/tmp/astro-menu-xp-verification.txt", report);
                    Debug.Log(string.Join("\n", report));
                }
                catch (Exception e)
                {
                    EditorApplication.update -= tick;
                    restore();
                    System.IO.File.WriteAllText("/tmp/astro-menu-xp-verification.txt", e.ToString());
                    Debug.LogException(e);
                }
            };
            EditorApplication.update += tick;
        }
        catch { restore(); throw; }
    }

    private static void Assert(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }
}
#endif
