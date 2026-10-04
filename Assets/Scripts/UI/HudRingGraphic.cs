using UnityEngine;
using UnityEngine.UI;

public sealed class HudRingGraphic : MaskableGraphic
{
    [Range(0f, 1f)] public float progress01;
    public float thickness = 15f;
    public Color trackColor = new Color(0.25f, 0.39f, 0.43f, 0.68f);
    public Color startColor = new Color(0.20f, 1f, 0.48f, 1f);
    public Color endColor = new Color(0.16f, 0.88f, 1f, 1f);

    public void SetProgress(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Approximately(progress01, value)) return;
        progress01 = value;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float radius = Mathf.Max(0f, Mathf.Min(rect.width, rect.height) * 0.5f - thickness * 0.5f);
        Vector2 center = rect.center;
        const int trackSegments = 96;
        for (int i = 0; i < trackSegments; i++)
        {
            float a0 = 90f - 360f * i / trackSegments;
            float a1 = 90f - 360f * (i + 1) / trackSegments;
            AddSegment(vh, center, radius, thickness * 0.5f, a0, a1, trackColor, trackColor);
        }

        int fillSegments = Mathf.CeilToInt(trackSegments * progress01);
        for (int i = 0; i < fillSegments; i++)
        {
            float t0 = i / (float)trackSegments;
            float t1 = Mathf.Min(progress01, (i + 1f) / trackSegments);
            float a0 = 90f - 360f * t0;
            float a1 = 90f - 360f * t1;
            AddSegment(vh, center, radius, thickness * 0.5f, a0, a1,
                Color.Lerp(startColor, endColor, t0 / Mathf.Max(progress01, 0.001f)),
                Color.Lerp(startColor, endColor, t1 / Mathf.Max(progress01, 0.001f)));
        }
    }

    private static void AddSegment(VertexHelper vh, Vector2 center, float radius, float halfThickness,
        float angle0, float angle1, Color color0, Color color1)
    {
        Vector2 d0 = new Vector2(Mathf.Cos(angle0 * Mathf.Deg2Rad), Mathf.Sin(angle0 * Mathf.Deg2Rad));
        Vector2 d1 = new Vector2(Mathf.Cos(angle1 * Mathf.Deg2Rad), Mathf.Sin(angle1 * Mathf.Deg2Rad));
        int first = vh.currentVertCount;
        AddVertex(vh, center + d0 * (radius + halfThickness), color0);
        AddVertex(vh, center + d0 * (radius - halfThickness), color0);
        AddVertex(vh, center + d1 * (radius + halfThickness), color1);
        AddVertex(vh, center + d1 * (radius - halfThickness), color1);
        vh.AddTriangle(first, first + 1, first + 2);
        vh.AddTriangle(first + 2, first + 1, first + 3);
    }

    private static void AddVertex(VertexHelper vh, Vector2 position, Color color)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = color;
        vh.AddVert(vertex);
    }
}
