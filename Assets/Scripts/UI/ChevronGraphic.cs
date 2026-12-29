using UnityEngine;
using UnityEngine.UI;

/// <summary>Двойной шеврон подсказки управления: геометрия вместо символов «&lt;» и «&gt;» шрифта.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class ChevronGraphic : MaskableGraphic
{
    private const float Thickness = 0.2f;   // доли высоты
    private const float Depth = 0.45f;
    private const float Step = 0.42f;
    private const float BackAlpha = 0.35f;  // второй шеврон, ближе к центру экрана

    private bool _pointsRight;

    public void SetDirection(bool pointsRight)
    {
        _pointsRight = pointsRight;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        float h = r.height;
        AddChevron(vh, r.center, h, 0.5f * Step * h, 1f);
        AddChevron(vh, r.center, h, -0.5f * Step * h, BackAlpha);
    }

    /// <param name="shift">Сдвиг вершины шеврона по направлению указания.</param>
    private void AddChevron(VertexHelper vh, Vector2 center, float h, float shift, float alpha)
    {
        float dir = _pointsRight ? 1f : -1f;
        float tip = shift + Depth * h * 0.5f;
        float back = tip - Depth * h;
        float t = Thickness * h;
        Color32 c = new Color(color.r, color.g, color.b, color.a * alpha);
        int i = vh.currentVertCount;
        Add(vh, center, dir * back, h * 0.5f, c);
        Add(vh, center, dir * tip, 0f, c);
        Add(vh, center, dir * back, -h * 0.5f, c);
        Add(vh, center, dir * (back - t), h * 0.5f, c);
        Add(vh, center, dir * (tip - t), 0f, c);
        Add(vh, center, dir * (back - t), -h * 0.5f, c);
        vh.AddTriangle(i, i + 1, i + 4);
        vh.AddTriangle(i, i + 4, i + 3);
        vh.AddTriangle(i + 1, i + 2, i + 5);
        vh.AddTriangle(i + 1, i + 5, i + 4);
    }

    private static void Add(VertexHelper vh, Vector2 center, float x, float y, Color32 c)
        => vh.AddVert(new Vector3(center.x + x, center.y + y), c, Vector2.zero);
}
