using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds a solid 3D pool table mesh (flat triangulated felt floor + mitered perimeter walls
/// + recessed corner pocket alcoves with angled bounce jaws) from an arbitrary closed 2D polygon in XZ.
/// </summary>
public static class TableMeshBuilder
{
    public const float DefaultJawSetback = 1.35f;
    public const float DefaultPocketDepth = 1.55f;

    /// <summary>
    /// Expands a CCW polygon by carving a recessed pocket alcove ([J_A, B_A, B_B, J_B])
    /// into every selected corner so balls must pass between angled cushion jaws before falling in.
    /// Outputs the exact world XZ centers where the recessed pocket triggers should be placed.
    /// </summary>
    public static List<Vector2> ExpandPolygonWithPocketAlcoves(
        IReadOnlyList<Vector2> ccwPoly,
        IReadOnlyCollection<int> pocketCornerIndices,
        float jawSetback,
        float pocketDepth,
        out List<Vector2> pocketCentersXZ)
    {
        pocketCentersXZ = new List<Vector2>();
        if (ccwPoly == null || ccwPoly.Count < 3) return new List<Vector2>();

        if (pocketCornerIndices == null || pocketCornerIndices.Count == 0)
        {
            return new List<Vector2>(ccwPoly);
        }

        var pocketSet = new HashSet<int>(pocketCornerIndices);
        var expanded = new List<Vector2>(ccwPoly.Count + pocketSet.Count * 3);
        int n = ccwPoly.Count;

        for (int i = 0; i < n; i++)
        {
            Vector2 prev = ccwPoly[(i - 1 + n) % n];
            Vector2 curr = ccwPoly[i];
            Vector2 next = ccwPoly[(i + 1) % n];

            if (!pocketSet.Contains(i))
            {
                expanded.Add(curr);
                continue;
            }

            Vector2 toCurr = curr - prev;
            Vector2 fromCurr = next - curr;
            float prevLen = toCurr.magnitude;
            float nextLen = fromCurr.magnitude;

            if (prevLen < 1e-4f || nextLen < 1e-4f)
            {
                expanded.Add(curr);
                continue;
            }

            Vector2 dPrev = toCurr / prevLen;
            Vector2 dNext = fromCurr / nextLen;

            // Clamp setback so neighboring pockets on short edges never collide
            float setback = Mathf.Min(jawSetback, prevLen * 0.28f, nextLen * 0.28f);
            float depth = Mathf.Min(pocketDepth, Mathf.Max(setback * 1.15f, 0.2f));

            // Jaw nose points where the two adjacent cushions end
            Vector2 jawA = curr - dPrev * setback;
            Vector2 jawB = curr + dNext * setback;

            Vector2 mouthVec = jawB - jawA;
            float mouthWidth = mouthVec.magnitude;
            if (mouthWidth < 1e-4f)
            {
                expanded.Add(curr);
                continue;
            }

            Vector2 mouthDir = mouthVec / mouthWidth;
            // For CCW polygon, outward perpendicular to mouth (jawA -> jawB) is (mouthDir.y, -mouthDir.x)
            Vector2 outward = new Vector2(mouthDir.y, -mouthDir.x);

            // Slightly tapered throat behind the jaws so off-center shots rattle/bounce out
            float throatHalf = mouthWidth * 0.43f;
            Vector2 mouthMid = (jawA + jawB) * 0.5f;

            Vector2 backA = mouthMid + outward * depth - mouthDir * throatHalf;
            Vector2 backB = mouthMid + outward * depth + mouthDir * throatHalf;

            // Insert the 4-vertex recessed alcove in CCW order
            expanded.Add(jawA);
            expanded.Add(backA);
            expanded.Add(backB);
            expanded.Add(jawB);

            // Place the actual pocket hole center recessed behind the jaw noses
            Vector2 pocketCenter = mouthMid + outward * (depth * 0.62f);
            pocketCentersXZ.Add(pocketCenter);
        }

        return expanded;
    }

    public static Mesh BuildTableMesh(
        IReadOnlyList<Vector2> rawPolyXZ,
        float floorY = 0.5f,
        float floorThickness = 0.5f,
        float wallHeight = 1.2f,
        float wallThickness = 0.6f,
        IReadOnlyCollection<int> pocketCornerIndices = null,
        float jawSetback = DefaultJawSetback,
        float pocketDepth = DefaultPocketDepth)
    {
        var mesh = new Mesh { name = "CustomPoolTable" };
        if (rawPolyXZ == null || rawPolyXZ.Count < 3) return mesh;

        List<Vector2> basePoly = PolygonTriangulator.NormalizeCCW(rawPolyXZ, out _);
        if (basePoly.Count < 3) return mesh;

        List<Vector2> poly = (pocketCornerIndices != null && pocketCornerIndices.Count > 0)
            ? ExpandPolygonWithPocketAlcoves(basePoly, pocketCornerIndices, jawSetback, pocketDepth, out _)
            : basePoly;

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        float bottomY = floorY - floorThickness;
        float topWallY = floorY + wallHeight;

        PolygonTriangulator.GetBounds(poly, out Vector2 minB, out Vector2 maxB);
        Vector2 sizeB = maxB - minB;
        float uvScale = Mathf.Max(sizeB.x, sizeB.y, 1f);

        // 1) Flat floor / felt mesh (ear-clipping triangulation extends cleanly into every pocket alcove)
        List<int> floorTris = PolygonTriangulator.Triangulate(poly);

        // Top felt face (at y = floorY, normal = +Y)
        int topBase = verts.Count;
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 p = poly[i];
            verts.Add(new Vector3(p.x, floorY, p.y));
            uvs.Add((p - minB) / uvScale);
        }
        // In Unity's left-handed XZ plane, CCW 2D triangle (a, b, c) needs (a, c, b) for +Y normal.
        for (int i = 0; i < floorTris.Count; i += 3)
        {
            tris.Add(topBase + floorTris[i]);
            tris.Add(topBase + floorTris[i + 2]);
            tris.Add(topBase + floorTris[i + 1]);
        }

        // Bottom underside face (at y = bottomY, normal = -Y)
        int botBase = verts.Count;
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 p = poly[i];
            verts.Add(new Vector3(p.x, bottomY, p.y));
            uvs.Add((p - minB) / uvScale);
        }
        for (int i = 0; i < floorTris.Count; i += 3)
        {
            tris.Add(botBase + floorTris[i]);
            tris.Add(botBase + floorTris[i + 1]);
            tris.Add(botBase + floorTris[i + 2]);
        }

        // 2) Perimeter cushion walls & pocket jaws with exact mitered outer corners
        int n = poly.Count;
        var outerPoly = new Vector2[n];
        float maxMiter = wallThickness * 2.2f;

        for (int i = 0; i < n; i++)
        {
            Vector2 prev = poly[(i - 1 + n) % n];
            Vector2 curr = poly[i];
            Vector2 next = poly[(i + 1) % n];

            Vector2 dPrev = (curr - prev).normalized;
            Vector2 dNext = (next - curr).normalized;

            Vector2 nPrev = new Vector2(dPrev.y, -dPrev.x);
            Vector2 nNext = new Vector2(dNext.y, -dNext.x);

            Vector2 bisector = nPrev + nNext;
            if (bisector.sqrMagnitude < 1e-5f)
            {
                outerPoly[i] = curr + nNext * wallThickness;
            }
            else
            {
                bisector.Normalize();
                float cosHalf = Mathf.Max(Vector2.Dot(bisector, nNext), 0.35f);
                float miterDist = Mathf.Min(wallThickness / cosHalf, maxMiter);
                outerPoly[i] = curr + bisector * miterDist;
            }
        }

        for (int i = 0; i < n; i++)
        {
            int nextIdx = (i + 1) % n;
            Vector2 i0 = poly[i];
            Vector2 i1 = poly[nextIdx];
            if ((i1 - i0).sqrMagnitude < 1e-6f) continue;

            Vector2 o0 = outerPoly[i];
            Vector2 o1 = outerPoly[nextIdx];

            Vector3 ib0 = new Vector3(i0.x, bottomY, i0.y);
            Vector3 ib1 = new Vector3(i1.x, bottomY, i1.y);
            Vector3 it0 = new Vector3(i0.x, topWallY, i0.y);
            Vector3 it1 = new Vector3(i1.x, topWallY, i1.y);

            Vector3 ob0 = new Vector3(o0.x, bottomY, o0.y);
            Vector3 ob1 = new Vector3(o1.x, bottomY, o1.y);
            Vector3 ot0 = new Vector3(o0.x, topWallY, o0.y);
            Vector3 ot1 = new Vector3(o1.x, topWallY, o1.y);

            // Inner wall / jaw face
            AddQuad(verts, uvs, tris, ib0, ib1, it1, it0);
            // Outer wall face
            AddQuad(verts, uvs, tris, ob1, ob0, ot0, ot1);
            // Top rail face (+Y)
            AddQuad(verts, uvs, tris, it0, it1, ot1, ot0);
            // Bottom face (-Y)
            AddQuad(verts, uvs, tris, ob0, ob1, ib1, ib0);
        }

        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddQuad(
        List<Vector3> verts,
        List<Vector2> uvs,
        List<int> tris,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d)
    {
        int start = verts.Count;
        verts.Add(a);
        verts.Add(b);
        verts.Add(c);
        verts.Add(d);

        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(1f, 0f));
        uvs.Add(new Vector2(1f, 1f));
        uvs.Add(new Vector2(0f, 1f));

        tris.Add(start);
        tris.Add(start + 1);
        tris.Add(start + 2);

        tris.Add(start);
        tris.Add(start + 2);
        tris.Add(start + 3);
    }
}
