using UnityEngine;

/// <summary>
/// Экран не мельчает по вёрстке: корень растянутой панели всегда видит не меньше
/// minWidth × minHeight единиц, а на узких и низких экранах масштабируется целиком.
/// Якоря корня — растяжение на весь родитель, pivot в центре.
/// </summary>
public class PosterFit : MonoBehaviour
{
    [SerializeField, Min(1f)] private float minWidth = 1080f;
    [SerializeField, Min(1f)] private float minHeight = 1640f;

    private RectTransform _rt;
    private RectTransform _parent;
    private Vector2 _lastParentSize;

    private void OnEnable() => Apply();
    private void LateUpdate() => Apply();

    /// <summary>Вызывается и снаружи, когда раскладке нужен размер до первого кадра панели.</summary>
    public void Apply()
    {
        if (_rt == null) _rt = (RectTransform)transform;
        if (_parent == null) _parent = transform.parent as RectTransform;
        if (_parent == null) return;
        Vector2 size = _parent.rect.size;
        if (size.x < 1f || size.y < 1f || size == _lastParentSize) return;
        _lastParentSize = size;
        float scale = Mathf.Min(1f, size.x / minWidth, size.y / minHeight);
        _rt.localScale = new Vector3(scale, scale, 1f);
        _rt.anchorMin = Vector2.zero;
        _rt.anchorMax = Vector2.one;
        _rt.anchoredPosition = Vector2.zero;
        _rt.sizeDelta = size / scale - size;
    }
}
