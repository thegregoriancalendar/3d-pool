using UnityEngine;
using UnityEngine.UI;

public class Line
{
    public Vector3 start;
    public Vector3 end;

    public static GameObject linePrefab;

    private const float StickThicknessPx = 10f;

    private GameObject displayLine;
    private RectTransform rectTransform;
    private Image image;
    private Color defaultColor = Color.white;

    public Line(Vector3 point, Transform parent) : this(point, point, parent) { }

    public Line(Vector3 start, Vector3 end, Transform parent)
    {
        this.start = start;
        this.end = end;

        displayLine = new GameObject("FeltStick", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        displayLine.transform.SetParent(parent, false);

        rectTransform = displayLine.GetComponent<RectTransform>();
        rectTransform.pivot = new Vector2(0.5f, 0.5f);

        image = displayLine.GetComponent<Image>();
        image.sprite = BlueprintTextures.GetFeltStickSprite();
        image.type = Image.Type.Tiled;
        image.pixelsPerUnitMultiplier = 1.6f;
        image.color = Color.white;
        image.raycastTarget = false;
        defaultColor = image.color;

        UpdateVisual();
    }

    public void UpdateLine(Vector3 pos, bool isStart)
    {
        if (isStart)
        {
            start = pos;
        }
        else
        {
            end = pos;
        }

        UpdateVisual();
    }

    public void SetEndpoints(Vector3 newStart, Vector3 newEnd)
    {
        start = newStart;
        end = newEnd;
        UpdateVisual();
    }

    private void UpdateVisual()
    {
        if (rectTransform == null) return;

        Vector3 diff = end - start;
        float dist = diff.magnitude;
        rectTransform.position = (start + end) * 0.5f;

        // Convert screen-pixel distance to parent-local width if Canvas is scaled
        float parentScale = rectTransform.parent != null ? rectTransform.parent.lossyScale.x : 1f;
        if (parentScale < 1e-4f) parentScale = 1f;

        rectTransform.sizeDelta = new Vector2((dist / parentScale) + StickThicknessPx * 0.4f, StickThicknessPx);

        float angle = dist > 1e-4f ? Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg : 0f;
        rectTransform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    public void SetColor(Color color)
    {
        if (image != null) image.color = color;
    }

    public void ResetColor()
    {
        SetColor(defaultColor);
    }

    public void Destroy()
    {
        if (displayLine != null)
        {
            Object.Destroy(displayLine);
            displayLine = null;
            rectTransform = null;
            image = null;
        }
    }
}
