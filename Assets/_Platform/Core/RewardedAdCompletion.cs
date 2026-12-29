using System;

/// <summary>
/// Tracks one PluginYG rewarded request. Only a matching SDK reward event can
/// make completion successful; close, error, and no-open timeout complete false.
/// Request IDs prevent late Yandex Games callbacks from rewarding a later attempt.
/// </summary>
public sealed class RewardedAdCompletion
{
    private string _requestId;
    private Action<bool> _callback;
    private bool _rewarded;
    private double _quarantineUntil;

    public bool IsPending => _callback != null;

    public bool IsQuarantined(double realtimeNow)
    {
        if (_quarantineUntil > 0d && realtimeNow >= _quarantineUntil)
            _quarantineUntil = 0d;
        return _quarantineUntil > realtimeNow;
    }

    public void QuarantineFor(double realtimeNow, double seconds)
    {
        _quarantineUntil = realtimeNow + Math.Max(0d, seconds);
    }

    public void ReleaseQuarantine() => _quarantineUntil = 0d;

    public bool Begin(string requestId, Action<bool> callback)
    {
        if (IsPending || string.IsNullOrEmpty(requestId) || callback == null)
            return false;

        _requestId = requestId;
        _callback = callback;
        _rewarded = false;
        return true;
    }

    public bool RegisterReward(string requestId)
    {
        if (IsPending && string.Equals(requestId, _requestId, StringComparison.Ordinal))
        {
            _rewarded = true;
            return true;
        }

        return false;
    }

    public bool Complete()
    {
        if (!IsPending)
            return false;

        Action<bool> callback = _callback;
        bool rewarded = _rewarded;
        _requestId = null;
        _callback = null;
        _rewarded = false;
        callback(rewarded);
        return rewarded;
    }

    public bool Fail()
    {
        if (!IsPending)
            return false;

        Action<bool> callback = _callback;
        _requestId = null;
        _callback = null;
        _rewarded = false;
        callback(false);
        return true;
    }
}
