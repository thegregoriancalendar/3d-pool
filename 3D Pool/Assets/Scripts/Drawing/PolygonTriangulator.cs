using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2D polygon geometry and Ear-Clipping triangulation for arbitrary simple polygons
/// (convex or concave) in the XZ plane.
/// </summary>
public static class PolygonTriangulator
{
    private const float Epsilon = 1e-5f;

    /// <summary>
    /// Shoelace signed area of a 2D polygon.
    /// Positive = counter-clockwise (CCW), negative = clockwise (CW).
    /// </summary>
    public static float SignedArea(IReadOnlyList<Vector2> poly)
    {
        if (poly == null || poly.Count < 3) return 0f;
        float sum = 0f;
        int n = poly.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = poly[i];
            Vector2 b = poly[(i + 1) % n];
            sum += (a.x * b.y) - (b.x * a.y);
        }
        return 0.5f * sum;
    }

    /// <summary>
    /// Returns a copy of the polygon guaranteed to have counter-clockwise (CCW) winding.
    /// Also strips consecutive near-duplicate vertices.
    /// </summary>
    public static List<Vector2> NormalizeCCW(IReadOnlyList<Vector2> rawPoly, out bool wasReversed)
    {
        var poly = new List<Vector2>(rawPoly.Count);
        for (int i = 0; i < rawPoly.Count; i++)
        {
            Vector2 p = rawPoly[i];
            if (poly.Count == 0 || Vector2.Distance(poly[poly.Count - 1], p) > 1e-3f)
            {
                poly.Add(p);
            }
        }
        if (poly.Count > 1 && Vector2.Distance(poly[0], poly[poly.Count - 1]) <= 1e-3f)
        {
            poly.RemoveAt(poly.Count - 1);
        }

        wasReversed = false;
        if (SignedArea(poly) < 0f)
        {
            poly.Reverse();
            wasReversed = true;
        }
        return poly;
    }

    /// <summary>
    /// Triangulates a simple CCW 2D polygon using Ear Clipping.
    /// Returns triangle vertex indices (3 ints per triangle, each triangle CCW in 2D).
    /// </summary>
    public static List<int> Triangulate(IReadOnlyList<Vector2> ccwPoly)
    {
        var triangles = new List<int>();
        if (ccwPoly == null || ccwPoly.Count < 3) return triangles;

        var indices = new List<int>(ccwPoly.Count);
        for (int i = 0; i < ccwPoly.Count; i++)
        {
            indices.Add(i);
        }

        int maxIterations = ccwPoly.Count * ccwPoly.Count;
        int iter = 0;

        while (indices.Count > 3 && iter < maxIterations)
        {
            iter++;
            bool clipped = false;
            int count = indices.Count;

            for (int i = 0; i < count; i++)
            {
                int prevIdx = indices[(i - 1 + count) % count];
                int currIdx = indices[i];
                int nextIdx = indices[(i + 1) % count];

                Vector2 a = ccwPoly[prevIdx];
                Vector2 b = ccwPoly[currIdx];
                Vector2 c = ccwPoly[nextIdx];

                // 1) Convex corner check: for CCW winding, cross((b-a), (c-b)) > 0
                if (Cross2D(b - a, c - b) <= Epsilon)
                {
                    continue;
                }

                // 2) Empty triangle check: no other remaining vertex may lie inside triangle (a, b, c)
                bool containsOther = false;
                for (int j = 0; j < count; j++)
                {
                    int testIdx = indices[j];
                    if (testIdx == prevIdx || testIdx == currIdx || testIdx == nextIdx) continue;

                    if (PointInTriangle(ccwPoly[testIdx], a, b, c))
                    {
                        containsOther = true;
                        break;
                    }
                }

                if (containsOther) continue;

                // Valid ear: record triangle and clip currIdx
                triangles.Add(prevIdx);
                triangles.Add(currIdx);
                triangles.Add(nextIdx);
                indices.RemoveAt(i);
                clipped = true;
                break;
            }

            if (!clipped)
            {
                // Fallback for nearly collinear / degenerate vertices: clip the sharpest convex vertex
                int bestI = -1;
                float bestCross = -1f;
                for (int i = 0; i < count; i++)
                {
                    Vector2 a = ccwPoly[indices[(i - 1 + count) % count]];
                    Vector2 b = ccwPoly[indices[i]];
                    Vector2 c = ccwPoly[indices[(i + 1) % count]];
                    float cr = Cross2D(b - a, c - b);
                    if (cr > bestCross)
                    {
                        bestCross = cr;
                        bestI = i;
                    }
                }

                if (bestI < 0) break;

                int prevIdx = indices[(bestI - 1 + count) % count];
                int currIdx = indices[bestI];
                int nextIdx = indices[(bestI + 1) % count];
                triangles.Add(prevIdx);
                triangles.Add(currIdx);
                triangles.Add(nextIdx);
                indices.RemoveAt(bestI);
            }
        }

        if (indices.Count == 3)
        {
            triangles.Add(indices[0]);
            triangles.Add(indices[1]);
            triangles.Add(indices[2]);
        }

        return triangles;
    }

    public static float Cross2D(Vector2 u, Vector2 v)
    {
        return u.x * v.y - u.y * v.x;
    }

    public static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float c1 = Cross2D(b - a, p - a);
        float c2 = Cross2D(c - b, p - b);
        float c3 = Cross2D(a - c, p - c);
        return c1 >= -Epsilon && c2 >= -Epsilon && c3 >= -Epsilon;
    }

    /// <summary>
    /// Ray-casting even-odd rule for point-in-polygon testing.
    /// </summary>
    public static bool PointInPolygon(Vector2 p, IReadOnlyList<Vector2> poly)
    {
        if (poly == null || poly.Count < 3) return false;
        bool inside = false;
        int n = poly.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            Vector2 pi = poly[i];
            Vector2 pj = poly[j];
            bool intersects = ((pi.y > p.y) != (pj.y > p.y)) &&
                              (p.x < (pj.x - pi.x) * (p.y - pi.y) / ((pj.y - pi.y) + 1e-12f) + pi.x);
            if (intersects) inside = !inside;
        }
        return inside;
    }

    /// <summary>
    /// Minimum Euclidean distance from point p to any edge of the polygon.
    /// </summary>
    public static float DistanceToEdges(Vector2 p, IReadOnlyList<Vector2> poly)
    {
        if (poly == null || poly.Count < 2) return 0f;
        float minDist = float.MaxValue;
        int n = poly.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = poly[i];
            Vector2 b = poly[(i + 1) % n];
            float d = DistanceToSegment(p, a, b);
            if (d < minDist) minDist = d;
        }
        return minDist;
    }

    public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 1e-8f) return Vector2.Distance(p, a);
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        Vector2 proj = a + t * ab;
        return Vector2.Distance(p, proj);
    }

    /// <summary>
    /// Computes an inset point slightly inside a CCW polygon at the given corner index,
    /// so a pocket sits cleanly inside the walls at that corner.
    /// </summary>
    public static Vector2 ComputeInwardCornerPosition(IReadOnlyList<Vector2> ccwPoly, int index, float inset)
    {
        int n = ccwPoly.Count;
        Vector2 prev = ccwPoly[(index - 1 + n) % n];
        Vector2 curr = ccwPoly[index];
        Vector2 next = ccwPoly[(index + 1) % n];

        Vector2 ePrev = (curr - prev).normalized;
        Vector2 eNext = (next - curr).normalized;

        // For a CCW polygon, the inward normal of edge (u -> v) is (-dir.y, dir.x).
        Vector2 inPrev = new Vector2(-ePrev.y, ePrev.x);
        Vector2 inNext = new Vector2(-eNext.y, eNext.x);

        Vector2 bisector = inPrev + inNext;
        if (bisector.sqrMagnitude < 1e-5f)
        {
            bisector = inNext;
        }
        else
        {
            bisector.Normalize();
        }

        // Scale along bisector so perpendicular distance to both edges is roughly `inset` (clamped for sharp corners).
        float dot = Mathf.Max(Vector2.Dot(bisector, inNext), 0.35f);
        float dist = Mathf.Min(inset / dot, inset * 2.5f);

        Vector2 candidate = curr + bisector * dist;
        if (PointInPolygon(candidate, ccwPoly))
        {
            return candidate;
        }

        // For reflex (concave) corners, step directly along the inward bisector by a smaller amount
        candidate = curr + bisector * (inset * 0.75f);
        return candidate;
    }

    /// <summary>
    /// Computes the bounding box of a 2D polygon.
    /// </summary>
    public static void GetBounds(IReadOnlyList<Vector2> poly, out Vector2 min, out Vector2 max)
    {
        min = new Vector2(float.MaxValue, float.MaxValue);
        max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 p = poly[i];
            if (p.x < min.x) min.x = p.x;
            if (p.y < min.y) min.y = p.y;
            if (p.x > max.x) max.x = p.x;
            if (p.y > max.y) max.y = p.y;
        }
    }
}
