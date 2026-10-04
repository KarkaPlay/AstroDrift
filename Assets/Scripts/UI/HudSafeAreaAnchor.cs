using UnityEngine;

/// <summary>Fits the HUD wrapper to the device safe area; child prefab layout stays untouched.</summary>
[ExecuteAlways]
public sealed class HudSafeAreaAnchor : MonoBehaviour
{
    [Tooltip("Additional logical UI pixels inset from safe area: left, bottom, right, top.")]
    [SerializeField] private Vector4 paddingPixels;

    private RectTransform _rect;
    private RectTransform _parent;
    private int _lastWidth = -1;
    private int _lastHeight = -1;
    private Rect _lastSafeArea;

    private void OnEnable()
    {
        CacheRects();
        Apply();
    }

    private void Update()
    {
        if (Screen.width != _lastWidth || Screen.height != _lastHeight || Screen.safeArea != _lastSafeArea)
            Apply();
    }

    private void CacheRects()
    {
        if (_rect == null) _rect = transform as RectTransform;
        if (_parent == null && transform.parent != null) _parent = transform.parent as RectTransform;
    }

    private void Apply()
    {
        CacheRects();
        if (_rect == null || _parent == null || Screen.width <= 0 || Screen.height <= 0) return;
        Rect safe = Screen.safeArea;
        _rect.anchorMin = new Vector2(
            Mathf.Clamp01(safe.xMin / Screen.width + paddingPixels.x / Mathf.Max(1f, _parent.rect.width)),
            Mathf.Clamp01(safe.yMin / Screen.height + paddingPixels.y / Mathf.Max(1f, _parent.rect.height)));
        _rect.anchorMax = new Vector2(
            Mathf.Clamp01(safe.xMax / Screen.width - paddingPixels.z / Mathf.Max(1f, _parent.rect.width)),
            Mathf.Clamp01(safe.yMax / Screen.height - paddingPixels.w / Mathf.Max(1f, _parent.rect.height)));
        _rect.offsetMin = _rect.offsetMax = Vector2.zero;
        _lastWidth = Screen.width;
        _lastHeight = Screen.height;
        _lastSafeArea = safe;
    }
}
