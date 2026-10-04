using UnityEngine;
using UnityEngine.UI;

public sealed class HudRoundedPanelGraphic : MaskableGraphic
{
    public Color fillColor = new Color(0.025f, 0.055f, 0.075f, 0.92f);
    public Color borderColor = new Color(0.20f, 0.34f, 0.39f, 0.82f);
    public float cornerRadius = 28f;
    public float borderWidth = 1.5f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float outerRadius = Mathf.Clamp(cornerRadius, 0f, Mathf.Min(rect.width, rect.height) * 0.5f);
        float border = Mathf.Clamp(borderWidth, 0f, outerRadius);
        const int stepsPerCorner = 10;
        Vector2[] outer = BuildRoundedOutline(rect, outerRadius, stepsPerCorner);
        Rect innerRect = Rect.MinMaxRect(rect.xMin + border, rect.yMin + border,
            rect.xMax - border, rect.yMax - border);
        Vector2[] inner = BuildRoundedOutline(innerRect, Mathf.Max(0f, outerRadius - border), stepsPerCorner);

        for (int i = 0; i < outer.Length; i++)
        {
            int next = (i + 1) % outer.Length;
            AddVertex(vh, outer[i], borderColor);
            AddVertex(vh, inner[i], fillColor);
            AddVertex(vh, outer[next], borderColor);
            AddVertex(vh, inner[next], fillColor);
            int start = i * 4;
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start + 2, start + 1, start + 3);
        }

        int center = vh.currentVertCount;
        AddVertex(vh, innerRect.center, fillColor);
        int innerStart = center + 1;
        for (int i = 0; i < inner.Length; i++) AddVertex(vh, inner[i], fillColor);
        for (int i = 0; i < inner.Length; i++)
            vh.AddTriangle(center, innerStart + i, innerStart + (i + 1) % inner.Length);
    }

    private static Vector2[] BuildRoundedOutline(Rect rect, float radius, int steps)
    {
        Vector2[] points = new Vector2[steps * 4];
        Vector2[] centers =
        {
            new Vector2(rect.xMin + radius, rect.yMin + radius),
            new Vector2(rect.xMax - radius, rect.yMin + radius),
            new Vector2(rect.xMax - radius, rect.yMax - radius),
            new Vector2(rect.xMin + radius, rect.yMax - radius),
        };
        float[] starts = { 180f, 270f, 0f, 90f };
        int index = 0;
        for (int corner = 0; corner < 4; corner++)
        {
            for (int step = 0; step < steps; step++)
            {
                float angle = (starts[corner] + 90f * step / (steps - 1)) * Mathf.Deg2Rad;
                points[index++] = centers[corner] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
        }
        return points;
    }

    private static void AddVertex(VertexHelper vh, Vector2 position, Color color)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = color;
        vh.AddVert(vertex);
    }
}
