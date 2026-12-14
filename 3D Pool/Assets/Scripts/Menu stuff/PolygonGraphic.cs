using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lightweight procedural N-sided polygon UI graphic for stylized low-poly emblems and accents.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class PolygonGraphic : MaskableGraphic
{
    [Range(3, 12)]
    public int sides = 6;
    public float rotationDegrees = 0f;
    public float irregularity = 0.08f;
    public int seed = 7;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        int n = Mathf.Clamp(sides, 3, 12);
        Rect r = GetPixelAdjustedRect();
        Vector2 center = r.center;
        float rx = r.width * 0.5f;
        float ry = r.height * 0.5f;

        UIVertex v = UIVertex.simpleVert;
        v.color = color;
        v.position = center;
        vh.AddVert(v);

        float rotRad = rotationDegrees * Mathf.Deg2Rad;
        for (int i = 0; i < n; i++)
        {
            float angle = rotRad + (i * Mathf.PI * 2f / n);
            float jitter = 1f + irregularity * Mathf.Sin((i + 1) * 2.17f + seed);
            Vector2 pos = new Vector2(
                center.x + Mathf.Cos(angle) * rx * jitter,
                center.y + Mathf.Sin(angle) * ry * jitter);
            v.position = pos;
            vh.AddVert(v);
        }

        for (int i = 0; i < n; i++)
        {
            int curr = i + 1;
            int next = (i + 1) % n + 1;
            vh.AddTriangle(0, curr, next);
        }
    }
}
