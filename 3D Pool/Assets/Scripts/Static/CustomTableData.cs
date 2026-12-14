using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Carries the player's custom-drawn polygon pool table and selected pockets
/// from the drawing menu scene ("draw") into the gameplay scene ("idfk").
/// </summary>
public static class CustomTableData
{
    public const int MinPockets = 3;

    public static bool hasCustomTable = false;

    /// <summary>
    /// Closed CCW polygon vertices in gameplay world XZ coordinates (centered at origin, scaled to playable size).
    /// </summary>
    public static List<Vector2> polygonXZ = new List<Vector2>();

    /// <summary>
    /// Normalized CCW corner indices where recessed pockets are carved into the table mesh.
    /// </summary>
    public static List<int> pocketCornerIndices = new List<int>();

    /// <summary>
    /// World-space pocket positions (at y = floorY + ballRadius), recessed behind the pocket jaws.
    /// </summary>
    public static List<Vector3> pocketWorldPositions = new List<Vector3>();

    public static float floorY = 0.5f;
    public static float floorThickness = 0.6f;
    public static float wallHeight = 1.35f;
    public static float wallThickness = 0.9f;

    public static void SetFromDrawing(
        IReadOnlyList<Vector2> rawPolyXZ,
        IReadOnlyCollection<int> selectedCornerIndices,
        float targetMaxSpan = 32f,
        float ballRadius = 0.5f)
    {
        // Map selected indices across potential CCW reversal
        var rawSelected = new HashSet<int>(selectedCornerIndices);
        List<Vector2> cleaned = new List<Vector2>();
        var cleanedSelected = new HashSet<int>();

        for (int i = 0; i < rawPolyXZ.Count; i++)
        {
            Vector2 p = rawPolyXZ[i];
            if (cleaned.Count == 0 || Vector2.Distance(cleaned[cleaned.Count - 1], p) > 1e-3f)
            {
                if (rawSelected.Contains(i)) cleanedSelected.Add(cleaned.Count);
                cleaned.Add(p);
            }
        }
        if (cleaned.Count > 1 && Vector2.Distance(cleaned[0], cleaned[cleaned.Count - 1]) <= 1e-3f)
        {
            if (cleanedSelected.Contains(cleaned.Count - 1)) cleanedSelected.Add(0);
            cleanedSelected.Remove(cleaned.Count - 1);
            cleaned.RemoveAt(cleaned.Count - 1);
        }

        if (PolygonTriangulator.SignedArea(cleaned) < 0f)
        {
            int n = cleaned.Count;
            cleaned.Reverse();
            var flipped = new HashSet<int>();
            foreach (int idx in cleanedSelected)
            {
                flipped.Add(n - 1 - idx);
            }
            cleanedSelected = flipped;
        }

        // Center and scale to playable pool table size (~18 units across, matching the default 20x20 table)
        PolygonTriangulator.GetBounds(cleaned, out Vector2 minB, out Vector2 maxB);
        Vector2 center = (minB + maxB) * 0.5f;
        float span = Mathf.Max(maxB.x - minB.x, maxB.y - minB.y, 0.1f);
        float scale = targetMaxSpan / span;

        polygonXZ = new List<Vector2>(cleaned.Count);
        for (int i = 0; i < cleaned.Count; i++)
        {
            polygonXZ.Add((cleaned[i] - center) * scale);
        }

        // Store normalized CCW pocket corner indices and compute recessed pocket centers
        pocketCornerIndices = new List<int>(cleanedSelected);
        TableMeshBuilder.ExpandPolygonWithPocketAlcoves(
            polygonXZ,
            pocketCornerIndices,
            TableMeshBuilder.DefaultJawSetback,
            TableMeshBuilder.DefaultPocketDepth,
            out List<Vector2> recessedCenters);

        pocketWorldPositions = new List<Vector3>(recessedCenters.Count);
        float pocketY = floorY + ballRadius;
        for (int i = 0; i < recessedCenters.Count; i++)
        {
            Vector2 pos2D = recessedCenters[i];
            pocketWorldPositions.Add(new Vector3(pos2D.x, pocketY, pos2D.y));
        }

        hasCustomTable = polygonXZ.Count >= 3 && pocketWorldPositions.Count >= MinPockets;
    }

    public static void Clear()
    {
        hasCustomTable = false;
        polygonXZ.Clear();
        pocketCornerIndices.Clear();
        pocketWorldPositions.Clear();
    }
}
