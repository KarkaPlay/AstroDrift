using UnityEngine;

/// <summary>Fits the score HUD to the safe-area width and uses compact orientation heights.</summary>
[ExecuteAlways]
public sealed class HudResponsiveLayout : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maxWidth = 960f;
    [SerializeField, Min(1f)] private float portraitHeight = 170f;
    [SerializeField, Min(1f)] private float landscapeHeight = 128f;
    [SerializeField, Min(0f)] private float sideMargin = 18f;
    [SerializeField, Min(0f)] private float topOffset = 20f;

    private RectTransform _rect;
    private RectTransform _parent;
    private Vector2Int _lastScreenSize;
    private float _lastParentWidth = -1f;
    private float _lastParentHeight = -1f;
    private bool _layoutDirty = true;

    private void OnEnable()
    {
        Cache();
        Apply();
    }

    private void OnValidate()
    {
        _layoutDirty = true;
    }

    private void OnRectTransformDimensionsChange() => Apply();

    private void Update()
    {
        Cache();
        if (_layoutDirty || Screen.width != _lastScreenSize.x || Screen.height != _lastScreenSize.y ||
            (_parent != null && (!Mathf.Approximately(_parent.rect.width, _lastParentWidth) ||
                                 !Mathf.Approximately(_parent.rect.height, _lastParentHeight))))
            Apply();
    }

    private void Cache()
    {
        if (_rect == null) _rect = transform as RectTransform;
        if (_parent == null && transform.parent != null) _parent = transform.parent as RectTransform;
    }

    private void Apply()
    {
        Cache();
        if (_rect == null || _parent == null) return;
        float available = Mathf.Max(1f, _parent.rect.width - sideMargin * 2f);
        float width = Mathf.Min(maxWidth, available);
        bool landscape = _parent.rect.width > _parent.rect.height;
        float height = landscape ? landscapeHeight : portraitHeight;
        _rect.anchorMin = new Vector2(0.5f, 1f);
        _rect.anchorMax = new Vector2(0.5f, 1f);
        _rect.pivot = new Vector2(0.5f, 1f);
        if (_rect.anchoredPosition != new Vector2(0f, -topOffset))
            _rect.anchoredPosition = new Vector2(0f, -topOffset);
        if (_rect.sizeDelta != new Vector2(width, height))
            _rect.sizeDelta = new Vector2(width, height);
        _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
        _lastParentWidth = _parent.rect.width;
        _lastParentHeight = _parent.rect.height;
        _layoutDirty = false;
    }
}
