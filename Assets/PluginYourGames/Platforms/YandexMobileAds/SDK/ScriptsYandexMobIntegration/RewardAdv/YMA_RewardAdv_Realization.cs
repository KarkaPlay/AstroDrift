#if YandexMobileAdsPlatform_yg
#if RewardedAdv_yg
namespace YG
{
    public partial class PlatformYG2 : IPlatformsYG2
    {
        public void RewardedAdvShow(string id) => YMA_MainThread.Instance.rewardAdv.ShowRewardedAd(id);
        public void LoadRewardedAdv() => YMA_MainThread.Instance.rewardAdv.RequestAd();
    }
}
#endif

#endif
