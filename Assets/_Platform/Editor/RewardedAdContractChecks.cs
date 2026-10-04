#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Small deterministic checks for the shared callback latch used by Yandex/RuStore.</summary>
public static class RewardedAdContractChecks
{
    [MenuItem("Tools/AstroDrift/Ads/Run Rewarded Contract Checks")]
    public static void Run()
    {
        SuccessIsGrantedOnce();
        CloseErrorAndNoOpenFailClosed();
        LateAndMismatchedCallbacksCannotRewardAnotherRequest();
        QuarantineAllowsRetryAfterCooldown();
#if STORE_RUSTORE
        RuStoreServiceCallbacksAreOneShot();
#endif
        Debug.Log("[AdsContractChecks] PASS: reward/close/error/no-open/duplicate/late callback/cooldown cases.");
    }

    private static void SuccessIsGrantedOnce()
    {
        var latch = new RewardedAdCompletion();
        int callbackCount = 0;
        bool result = false;
        Require(latch.Begin("continue-1", value => { callbackCount++; result = value; }), "begin success");
        Require(latch.RegisterReward("continue-1"), "matching SDK reward accepted");
        Require(latch.Complete(), "success completes rewarded");
        Require(callbackCount == 1 && result, "success callback is true exactly once");
        Require(!latch.Complete() && callbackCount == 1, "duplicate close/error ignored");
    }

    private static void CloseErrorAndNoOpenFailClosed()
    {
        foreach (string requestId in new[] { "closed", "errored", "no-open" })
        {
            var latch = new RewardedAdCompletion();
            int callbackCount = 0;
            bool result = true;
            Require(latch.Begin(requestId, value => { callbackCount++; result = value; }), "begin " + requestId);
            Require(!latch.Complete(), requestId + " completes without reward");
            Require(callbackCount == 1 && !result, requestId + " callback is false once");
        }
    }

    private static void LateAndMismatchedCallbacksCannotRewardAnotherRequest()
    {
        var latch = new RewardedAdCompletion();
        int callbackCount = 0;
        bool firstResult = true;
        Require(latch.Begin("continue-1", value => { callbackCount++; firstResult = value; }), "begin timed out request");
        Require(!latch.Complete(), "no-open timeout completes false");
        Require(!latch.RegisterReward("continue-1"), "late reward after completion ignored");

        bool secondResult = true;
        Require(latch.Begin("continue-2", value => { callbackCount++; secondResult = value; }), "begin next request");
        Require(!latch.RegisterReward("continue-1"), "previous request ID cannot grant next request");
        Require(!latch.Complete(), "mismatched callback leaves next request unearned");
        Require(callbackCount == 2 && !firstResult && !secondResult, "both results fail exactly once");
    }

    private static void QuarantineAllowsRetryAfterCooldown()
    {
        var latch = new RewardedAdCompletion();
        latch.QuarantineFor(100d, 15d);
        Require(latch.IsQuarantined(100d), "quarantine blocks immediate retry");
        Require(latch.IsQuarantined(114.99d), "quarantine remains during cooldown");
        Require(!latch.IsQuarantined(115d), "quarantine expires and permits recovery");
    }

#if STORE_RUSTORE
    private static void RuStoreServiceCallbacksAreOneShot()
    {
        var host = new GameObject("RewardedAdContractProbe");
        host.SetActive(false); // keep Awake/SDK initialization out of this isolated callback test
        try
        {
            var service = host.AddComponent<YandexMobileAdsService>();
            var field = typeof(YandexMobileAdsService).GetField("_rewarded", BindingFlags.Instance | BindingFlags.NonPublic);
            var latch = (RewardedAdCompletion)field.GetValue(service);
            int callbackCount = 0;
            bool result = false;
            latch.Begin("service-1", value => { callbackCount++; result = value; });
            typeof(YandexMobileAdsService).GetMethod("OnReward", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(service, new object[] { "service-1" });
            typeof(YandexMobileAdsService).GetMethod("OnRewardedClosed", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(service, null);
            typeof(YandexMobileAdsService).GetMethod("OnRewardedClosed", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(service, null);
            Require(callbackCount == 1 && result, "RuStore service reward callback wins once");

            bool failedResult = true;
            latch.Begin("service-2", value => { callbackCount++; failedResult = value; });
            typeof(YandexMobileAdsService).GetMethod("OnRewardedClosed", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(service, null); // SDK error/close without reward
            Require(callbackCount == 2 && !failedResult, "RuStore service close/error returns false");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
    }
#endif

    private static void Require(bool condition, string caseName)
    {
        if (!condition)
            throw new InvalidOperationException("[AdsContractChecks] FAIL: " + caseName);
    }
}
#endif
