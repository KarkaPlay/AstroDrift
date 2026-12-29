using UnityEngine;

/// <summary>Fits the score HUD to the safe-area width and shrinks it as a whole in landscape.</summary>
[ExecuteAlways]
public sealed class HudResponsiveLayout : MonoBehaviour
{
    [Tooltip("Предел ширины на горизонтальном экране")]
    [SerializeField, Min(1f)] private float maxWidth = 1200f;
    [SerializeField, Min(1f)] private float height = 200f;
    [Tooltip("Масштаб панели на широком экране: она уже и закрывает меньше поля")]
    [SerializeField, Range(0.3f, 1f)] private float landscapeScale = 0.65f;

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
        bool landscape = _parent.rect.width > _parent.rect.height;
        float scale = landscape ? landscapeScale : 1f;
        // Вертикальный экран любой ширины панель закрывает целиком: обрезанные края видны на планшете.
        float width = Mathf.Max(1f, _parent.rect.width / scale);
        if (landscape) width = Mathf.Min(maxWidth, width);
        _rect.anchorMin = new Vector2(0.5f, 1f);
        _rect.anchorMax = new Vector2(0.5f, 1f);
        _rect.pivot = new Vector2(0.5f, 1f);
        if (_rect.anchoredPosition != Vector2.zero) _rect.anchoredPosition = Vector2.zero;
        if (!Mathf.Approximately(_rect.localScale.x, scale)) _rect.localScale = new Vector3(scale, scale, 1f);
        if (_rect.sizeDelta != new Vector2(width, height))
            _rect.sizeDelta = new Vector2(width, height);
        _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
        _lastParentWidth = _parent.rect.width;
        _lastParentHeight = _parent.rect.height;
        _layoutDirty = false;
    }
}
