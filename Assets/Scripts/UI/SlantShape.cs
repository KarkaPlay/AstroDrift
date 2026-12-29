using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

/// <summary>
/// Плашка со скошенными гранями (Docs/Art/PosterUI.md). Заменяет сетку Image ровным
/// многоугольником его цвета, поэтому кнопки, заливки и ссылки на Image работают как раньше.
/// Наклоны заданы в единицах канваса, углы в градусах: форма не искажается при растягивании.
/// </summary>
[RequireComponent(typeof(Image))]
[AddComponentMenu("AstroDrift/Slant Shape")]
public class SlantShape : BaseMeshEffect
{
    [Tooltip("Насколько верх левой грани сдвинут вправо")]
    [SerializeField, Min(0f)] private float leanLeft;
    [Tooltip("Насколько низ правой грани сдвинут влево")]
    [SerializeField, Min(0f)] private float leanRight;
    [Tooltip("Угол нижней грани: правый конец поднимается")]
    [SerializeField, Range(0f, 15f)] private float bottomAngle;
    [Tooltip("Угол верхней грани: правый конец поднимается над рамкой")]
    [SerializeField, Range(0f, 15f)] private float topAngle;
    [Tooltip("Предел подъёма граней на широких экранах. 0 — без предела")]
    [SerializeField, Min(0f)] private float maxRise;

    private static readonly Vector2[] Corners = new Vector2[4];
    private static readonly Vector2[] Miters = new Vector2[4];

    public void Set(float left, float right, float bottom = 0f, float top = 0f, float riseLimit = 0f)
    {
        leanLeft = left;
        leanRight = right;
        bottomAngle = bottom;
        topAngle = top;
        maxRise = riseLimit;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || !(graphic is Image image)) return;
        vh.Clear();

        Rect r = image.GetPixelAdjustedRect();
        float width = r.width;
        if (image.type == Image.Type.Filled) width *= image.fillAmount;
        if (width < 0.5f || r.height < 0.5f) return;

        // Узкая заливка (начало бара) не должна выворачиваться наизнанку.
        float left = Mathf.Min(leanLeft, width);
        float right = Mathf.Min(leanRight, width);
        Corners[0] = new Vector2(r.xMin, r.yMin);
        Corners[1] = new Vector2(r.xMin + left, r.yMax);
        Corners[2] = new Vector2(r.xMin + width, r.yMax + Rise(topAngle, width));
        Corners[3] = new Vector2(r.xMin + width - right, r.yMin + Rise(bottomAngle, width));

        // MSAA у канваса нет: край сглаживаем полупрозрачной каймой в один пиксель экрана.
        float feather = image.canvas != null ? 1f / Mathf.Max(0.01f, image.canvas.scaleFactor) : 1f;
        for (int i = 0; i < 4; i++)
            Miters[i] = Miter(Corners[(i + 3) % 4], Corners[i], Corners[(i + 1) % 4]) * (feather * 0.5f);

        Sprite sprite = image.overrideSprite;
        Vector4 uvRect = sprite != null ? DataUtility.GetOuterUV(sprite) : new Vector4(0f, 0f, 1f, 1f);
        var uv = new Vector2((uvRect.x + uvRect.z) * 0.5f, (uvRect.y + uvRect.w) * 0.5f);
        Color32 solid = image.color;
        Color32 clear = solid;
        clear.a = 0;

        for (int i = 0; i < 4; i++) vh.AddVert(Corners[i] - Miters[i], solid, uv);
        for (int i = 0; i < 4; i++) vh.AddVert(Corners[i] + Miters[i], clear, uv);
        vh.AddTriangle(0, 1, 2);
        vh.AddTriangle(0, 2, 3);
        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            vh.AddTriangle(i, i + 4, next + 4);
            vh.AddTriangle(i, next + 4, next);
        }
    }

    private float Rise(float angle, float width)
    {
        float rise = Mathf.Tan(angle * Mathf.Deg2Rad) * width;
        return maxRise > 0f ? Mathf.Min(rise, maxRise) : rise;
    }

    /// <summary>Внешнее направление угла (обход по часовой стрелке), длина ограничена у острых углов.</summary>
    private static Vector2 Miter(Vector2 prev, Vector2 at, Vector2 next)
    {
        Vector2 a = Outward(at - prev);
        Vector2 b = Outward(next - at);
        Vector2 sum = a + b;
        if (sum.sqrMagnitude < 1e-4f) return a;
        sum.Normalize();
        return sum * Mathf.Min(2f, 1f / Mathf.Max(0.1f, Vector2.Dot(sum, a)));
    }

    private static Vector2 Outward(Vector2 edge) => new Vector2(-edge.y, edge.x).normalized;
}
