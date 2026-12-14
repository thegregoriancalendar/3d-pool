using UnityEngine;

/// <summary>
/// Generates crisp runtime procedural sprites for the blueprint drawing panel,
/// textured green cushion sticks, and anti-aliased corner/pocket circles.
/// </summary>
public static class BlueprintTextures
{
    private static Sprite blueprintSprite;
    private static Sprite feltStickSprite;
    private static Sprite circleSprite;

    public static Sprite GetBlueprintSprite()
    {
        if (blueprintSprite != null) return blueprintSprite;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;

        Color bg = new Color(0.055f, 0.145f, 0.245f, 1f);
        Color minorLine = new Color(0.11f, 0.25f, 0.40f, 1f);
        Color majorLine = new Color(0.18f, 0.38f, 0.58f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isMajor = (x == 0 || y == 0);
                bool isMinor = (x % 32 == 0 || y % 32 == 0);
                tex.SetPixel(x, y, isMajor ? majorLine : (isMinor ? minorLine : bg));
            }
        }
        tex.Apply();

        blueprintSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return blueprintSprite;
    }

    public static Sprite GetFeltStickSprite()
    {
        if (feltStickSprite != null) return feltStickSprite;

        const int w = 128;
        const int h = 24;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;

        Color borderDark = new Color(0.05f, 0.26f, 0.14f, 1f);
        Color highlightTop = new Color(0.28f, 0.76f, 0.46f, 1f);
        Color feltBase = new Color(0.13f, 0.56f, 0.32f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c;
                if (y <= 2 || y >= h - 3)
                {
                    c = borderDark;
                }
                else if (y == h - 4 || y == h - 5)
                {
                    c = highlightTop;
                }
                else
                {
                    // Subtle woven felt grain
                    float n = Mathf.PerlinNoise(x * 0.28f, y * 0.45f) - 0.5f;
                    float weave = (((x + y) & 1) == 0 ? 0.025f : -0.025f);
                    float delta = n * 0.12f + weave;
                    c = new Color(
                        Mathf.Clamp01(feltBase.r + delta * 0.6f),
                        Mathf.Clamp01(feltBase.g + delta),
                        Mathf.Clamp01(feltBase.b + delta * 0.7f),
                        1f);
                }
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();

        feltStickSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return feltStickSprite;
    }

    public static Sprite GetCircleSprite()
    {
        if (circleSprite != null) return circleSprite;

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float half = (size - 1) * 0.5f;
        float radius = half - 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half));
                float alpha = Mathf.Clamp01(radius - d + 1f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return circleSprite;
    }
}
