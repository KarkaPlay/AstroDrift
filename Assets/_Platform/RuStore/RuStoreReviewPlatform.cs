#if STORE_RUSTORE && YandexMobileAdsPlatform_yg && Review_yg
using System;
using System.Collections.Generic;
using RuStore;
using RuStore.Review;
using UnityEngine;
using YG.Insides;

namespace YG
{
    /// <summary>
    /// Модуль Review из PluginYG2 знает только Яндекс Игры. Здесь его реализация для RuStore: пакет
    /// ru.rustore.review. Ответы SDK приходят в основном потоке. В редакторе SDK отвечает отказом.
    /// </summary>
    public partial class PlatformYG2 : IPlatformsYG2
    {
        public void LoadReview()
        {
            YG2.reviewCanShow = false;
            try
            {
                var manager = RuStoreReviewManager.Instance;
                if (!manager.IsInitialized) manager.Init();
                manager.RequestReviewFlow(
                    error =>
                    {
                        LogReviewError("окно сейчас недоступно", error);
                        Analytics.Log("review_unavailable", new Dictionary<string, object> { { "reason", error?.name ?? "" } });
                    },
                    () =>
                    {
                        YG2.reviewCanShow = true;
                        Debug.Log("[RuStoreReview] Окно оценки готово к показу.");
                    });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[RuStoreReview] Не удалось запросить окно оценки: " + ex.Message);
            }
        }

        public void ReviewShow()
        {
            try
            {
                RuStoreReviewManager.Instance.LaunchReviewFlow(
                    error =>
                    {
                        LogReviewError("окно не показано", error);
                        YGInsides.ReviewSent(false);
                    },
                    () =>
                    {
                        // RuStore сообщает только о закрытии окна, а не о том, поставлена ли оценка.
                        Debug.Log("[RuStoreReview] Окно оценки закрыто.");
                        YGInsides.ReviewSent(true);
                    });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[RuStoreReview] Не удалось открыть окно оценки: " + ex.Message);
                YGInsides.ReviewSent(false);
            }
        }

        private static void LogReviewError(string what, RuStoreError error)
            => Debug.Log($"[RuStoreReview] {what}: {error?.name} {error?.description}");
    }
}
#endif
