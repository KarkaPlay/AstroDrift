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
        private static string _loggedReason;

        public void LoadReview()
        {
            YG2.reviewCanShow = false;
            try
            {
                var manager = RuStoreReviewManager.Instance;
                if (!manager.IsInitialized) manager.Init();
                manager.RequestReviewFlow(OnRefused, () =>
                {
                    YG2.reviewCanShow = true;
                    Debug.Log("[RuStoreReview] Окно оценки готово к показу.");
                });
            }
            catch (Exception ex)
            {
                OnRefused(new RuStoreError { name = ex.GetType().Name, description = ex.Message });
            }
        }

        public void ReviewShow()
        {
            void OnFailed(RuStoreError error)
            {
                OnRefused(error);
                YGInsides.ReviewSent(false);
            }

            try
            {
                RuStoreReviewManager.Instance.LaunchReviewFlow(OnFailed, () =>
                {
                    // RuStore сообщает только о закрытии окна, а не о том, поставлена ли оценка.
                    Debug.Log("[RuStoreReview] Окно оценки закрыто.");
                    YGInsides.ReviewSent(true);
                });
            }
            catch (Exception ex)
            {
                OnFailed(new RuStoreError { name = ex.GetType().Name, description = ex.Message });
            }
        }

        private static void OnRefused(RuStoreError error)
        {
            string name = error?.name ?? "";
            PluginYGReviewService.Refusal = $"{Explain(name)} ({name}: {error?.description})";
            Debug.Log("[RuStoreReview] Отказ: " + PluginYGReviewService.Refusal);

            if (name == _loggedReason) return; // запрос идёт каждый забег, а причина обычно одна и та же
            _loggedReason = name;
            Analytics.Log("review_unavailable", new Dictionary<string, object> { { "reason", name } });
        }

        // Список ошибок: rustore.ru/help/guides/sdk-reviews-ratings
        private static string Explain(string name) => name switch
        {
            "RuStoreNotInstalledException" => "на телефоне нет приложения RuStore",
            "RuStoreOutdatedException" => "приложение RuStore нужно обновить",
            "RuStoreUserUnauthorizedException" => "в RuStore не выполнен вход",
            "RuStoreUserBannedException" => "аккаунт RuStore заблокирован",
            "RuStoreApplicationBannedException" => "игра заблокирована в RuStore",
            "RuStoreRequestLimitReached" => "окно уже запускали за последние сутки",
            "RuStoreReviewExists" => "этот аккаунт уже оценил игру",
            _ => "RuStore не открыл окно, возможно, подпись APK не совпала с опубликованной",
        };
    }
}
#endif
