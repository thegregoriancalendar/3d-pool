using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class StateHandler
{
    public static GameObject[] arrows = new GameObject[4];
    public static float pathSpacing = 0.25f;

    // score stuff
    public static int score = 0;
    public static GameObject scoreText;

    public static float movementThreshold = 0.05f; // total sqrMagnitude threshold below which balls halt and gamestate progresses

    public static List<GameObject> ballsack = new List<GameObject>(); // ballsack[0] is cue ball

    public static List<GameObject> holes = new List<GameObject>();

    public static float ballRadius = 0.5f;

    // gamestate stuff
    public static bool paused = false;
    public static float sfxvolume = 1f;

    public enum GameState
    {
        SELECT_BALL,
        ROTATE_CUE,
        SHOOT_CUE,
        CUE_RELEASED,
        BALLS_MOVING
    }

    public static bool player1Turn = true;
    public static bool singlePlayer = true;
    public static GameState currentState = GameState.SELECT_BALL;

    public static bool hasScratched = false;

    // ball path planner
    public static Ray[] paths = new Ray[2];
    public static float[] lengths = new float[2];

    public static GameObject predictionIndicator;
    private static List<GameObject> dingleList = new List<GameObject>();

    public static void ResetForNewGame()
    {
        arrows = new GameObject[4];
        score = 0;
        ballsack = new List<GameObject>();
        holes = new List<GameObject>();
        paused = false;
        player1Turn = true;
        singlePlayer = true;
        currentState = GameState.SELECT_BALL;
        hasScratched = false;
        paths = new Ray[2];
        lengths = new float[2];
        dingleList = new List<GameObject>();
    }

    // UTILITY METHODS

    public static void shootCue()
    {
        currentState = GameState.SHOOT_CUE;
        foreach (GameObject arrow in arrows)
        {
            if (arrow != null) Object.Destroy(arrow);
        }
        arrows = new GameObject[4];

        ClearPathIndicators();
    }

    public static void ClearPathIndicators()
    {
        foreach (GameObject dingle in dingleList)
        {
            if (dingle != null) Object.Destroy(dingle);
        }
        dingleList = new List<GameObject>();
    }

    public static void addArrow(GameObject arrow)
    {
        for (int i = 0; i < arrows.Length; i++)
        {
            if (arrows[i] == null)
            {
                arrows[i] = arrow;
                return;
            }
        }
    }

    // ball path planner

    public static void updatePaths()
    {
        int layerMask = LayerMask.GetMask("Default", "pooltable");
        for (int i = 0; i < paths.Length; i++)
        {
            Vector3 dir = paths[i].direction;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f)
            {
                lengths[i] = 0f;
                continue;
            }
            dir.Normalize();
            paths[i].direction = dir;

            Vector3 rayOrigin = (i == 0) ? paths[i].origin + dir * (ballRadius * 1.05f) : paths[i].origin + dir * 0.05f;
            if (Physics.Raycast(rayOrigin, dir, out RaycastHit hit, 50f, layerMask, QueryTriggerInteraction.Ignore))
            {
                lengths[i] = hit.distance + ((i == 0) ? ballRadius * 1.05f : 0.05f);
                if (i + 1 < paths.Length)
                {
                    paths[i + 1].origin = hit.point;
                    Vector3 refl = Vector3.Reflect(dir, hit.normal);
                    refl.y = 0f;
                    paths[i + 1].direction = refl.sqrMagnitude > 1e-6f ? refl.normalized : dir;
                }
            }
            else
            {
                lengths[i] = 10f;
                if (i + 1 < paths.Length)
                {
                    lengths[i + 1] = 0f;
                }
            }
        }
    }

    public static void drawPaths()
    {
        ClearPathIndicators();
        if (predictionIndicator == null) return;

        float totalLen = Mathf.Max(lengths.Sum(), 0.001f);
        int currentRayNum = 0;
        float currentLength = pathSpacing;
        int maxDots = 80;
        int count = 0;

        while (currentRayNum < paths.Length && count < maxDots)
        {
            if (currentLength < lengths[currentRayNum])
            {
                GameObject dingle = Object.Instantiate(
                    predictionIndicator,
                    paths[currentRayNum].GetPoint(currentLength),
                    Quaternion.identity);
                var rend = dingle.GetComponent<Renderer>();
                if (rend != null)
                {
                    rend.material.color = new Color(1f, 1f, 0f, Mathf.Clamp01((lengths[currentRayNum] - currentLength) / totalLen));
                }
                dingleList.Add(dingle);
                count++;
                currentLength += pathSpacing;
            }
            else
            {
                currentLength = pathSpacing;
                currentRayNum++;
            }
        }
    }

    // cycling gamestate for player to cue

    public static float getNetMovement()
    {
        float totalVelocity = 0f;
        foreach (GameObject ball in ballsack)
        {
            if (ball == null) continue;
            var rb = ball.GetComponent<Rigidbody>();
            if (rb != null)
            {
                totalVelocity += rb.linearVelocity.sqrMagnitude;
            }
        }
        return totalVelocity;
    }

    public static void haltBallMovement()
    {
        foreach (GameObject ball in ballsack)
        {
            if (ball == null) continue;
            var rb = ball.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            ball.transform.rotation = Quaternion.identity;
        }
    }

    // ai behavior

    public static Vector3 directionToHit()
    {
        if (ballsack.Count == 0 || ballsack[0] == null)
        {
            return Vector3.forward;
        }

        GameObject cueBall = ballsack[0];
        Vector3 cuePos = cueBall.transform.position;
        int obstacleMask = LayerMask.GetMask("Default", "pooltable");
        float castRadius = ballRadius * 0.85f;

        bool foundBest = false;
        float bestScore = float.NegativeInfinity;
        Vector3 bestDirection = Vector3.forward;

        foreach (GameObject hole in holes)
        {
            if (hole == null) continue;

            for (int i = 1; i < ballsack.Count; i++)
            {
                GameObject targetBall = ballsack[i];
                if (targetBall == null) continue;

                Vector3 ballPos = targetBall.transform.position;
                Vector3 holePos = hole.transform.position;
                holePos.y = ballPos.y;

                Vector3 toHole = holePos - ballPos;
                float distToHole = toHole.magnitude;
                if (distToHole < 0.05f) continue;
                Vector3 toHoleDir = toHole / distToHole;

                // 1) Check clear path from target ball to pocket
                float holeClearDist = distToHole - ballRadius * 1.4f;
                if (holeClearDist > 0.05f)
                {
                    Vector3 startFromBall = ballPos + toHoleDir * (ballRadius * 1.15f);
                    if (Physics.SphereCast(startFromBall, castRadius, toHoleDir, out RaycastHit holeHit, holeClearDist, obstacleMask, QueryTriggerInteraction.Ignore))
                    {
                        if (holeHit.collider.gameObject != targetBall)
                        {
                            continue;
                        }
                    }
                }

                // 2) Ghost-ball impact point behind target ball along pocket line
                Vector3 ghostPoint = ballPos - toHoleDir * (ballRadius * 2f);
                ghostPoint.y = cuePos.y;

                Vector3 cueToGhost = ghostPoint - cuePos;
                float distToGhost = cueToGhost.magnitude;
                if (distToGhost < 0.05f) continue;
                Vector3 cueToGhostDir = cueToGhost / distToGhost;

                // Reject impossible / backward cut angles (> ~78 degrees)
                float alignment = Vector3.Dot(cueToGhostDir, toHoleDir);
                if (alignment < 0.2f) continue;

                // 3) Check clear path from cue ball to ghost point
                float cueClearDist = distToGhost - ballRadius * 1.25f;
                if (cueClearDist > 0.05f)
                {
                    Vector3 startFromCue = cuePos + cueToGhostDir * (ballRadius * 1.15f);
                    if (Physics.SphereCast(startFromCue, castRadius, cueToGhostDir, out RaycastHit cueHit, cueClearDist, obstacleMask, QueryTriggerInteraction.Ignore))
                    {
                        if (cueHit.collider.gameObject != cueBall && cueHit.collider.gameObject != targetBall)
                        {
                            continue;
                        }
                    }
                }

                // Prefer straighter cut angles and shorter total distance
                float shotScore = alignment * 10f - (distToGhost + distToHole) * 0.1f;
                if (shotScore > bestScore)
                {
                    bestScore = shotScore;
                    bestDirection = cueToGhostDir;
                    foundBest = true;
                }
            }
        }

        if (foundBest)
        {
            return bestDirection;
        }

        // Fallback: aim directly at the closest remaining object ball
        float nearestDistSq = float.MaxValue;
        Vector3 fallbackDir = Vector3.zero;
        for (int i = 1; i < ballsack.Count; i++)
        {
            if (ballsack[i] == null) continue;
            Vector3 diff = ballsack[i].transform.position - cuePos;
            diff.y = 0f;
            float dSq = diff.sqrMagnitude;
            if (dSq > 1e-4f && dSq < nearestDistSq)
            {
                nearestDistSq = dSq;
                fallbackDir = diff.normalized;
            }
        }

        if (fallbackDir.sqrMagnitude > 1e-4f)
        {
            return fallbackDir;
        }

        float randomAngle = Random.Range(0f, 2f * Mathf.PI);
        return new Vector3(Mathf.Sin(randomAngle), 0f, Mathf.Cos(randomAngle));
    }

    public static Vector3 scratchPlacement()
    {
        int obstacleMask = LayerMask.GetMask("Default", "pooltable");
        float castRadius = ballRadius * 0.85f;

        foreach (GameObject hole in holes)
        {
            if (hole == null) continue;

            for (int i = 1; i < ballsack.Count; i++)
            {
                GameObject ball = ballsack[i];
                if (ball == null) continue;

                Vector3 ballPos = ball.transform.position;
                Vector3 holePos = hole.transform.position;
                holePos.y = ballPos.y;

                Vector3 toHole = holePos - ballPos;
                float distToHole = toHole.magnitude;
                if (distToHole < 0.1f) continue;
                Vector3 toHoleDir = toHole / distToHole;

                // Check space between ball and hole
                float forwardDist = distToHole - ballRadius * 1.4f;
                if (forwardDist > 0.05f &&
                    Physics.SphereCast(ballPos + toHoleDir * (ballRadius * 1.15f), castRadius, toHoleDir, out _, forwardDist, obstacleMask, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                // Check space behind ball (using backDir, not forward ray)
                Vector3 backDir = -toHoleDir;
                if (Physics.SphereCast(ballPos + backDir * (ballRadius * 1.15f), castRadius, backDir, out _, ballRadius * 3.2f, obstacleMask, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                Vector3 candidate = ballPos + backDir * (ballRadius * 3.2f);
                candidate.y = 1f;

                if (IsInsideTable(candidate, ballRadius * 1.5f) && !isSpotTaken(candidate))
                {
                    return candidate;
                }
            }
        }

        return randomFreeSpot();
    }

    public static bool IsInsideTable(Vector3 worldPos, float wallClearance)
    {
        if (CustomTableData.hasCustomTable && CustomTableData.polygonXZ.Count >= 3)
        {
            Vector2 p = new Vector2(worldPos.x, worldPos.z);
            return PolygonTriangulator.PointInPolygon(p, CustomTableData.polygonXZ) &&
                   PolygonTriangulator.DistanceToEdges(p, CustomTableData.polygonXZ) >= wallClearance;
        }

        float limit = 8.5f - wallClearance * 0.5f;
        return Mathf.Abs(worldPos.x) <= limit && Mathf.Abs(worldPos.z) <= limit;
    }

    public static Vector3 randomFreeSpot()
    {
        float wallClearance = ballRadius * 1.6f;

        if (CustomTableData.hasCustomTable && CustomTableData.polygonXZ.Count >= 3)
        {
            PolygonTriangulator.GetBounds(CustomTableData.polygonXZ, out Vector2 minB, out Vector2 maxB);
            for (int attempt = 0; attempt < 250; attempt++)
            {
                Vector3 spot = new Vector3(
                    Random.Range(minB.x, maxB.x),
                    1f,
                    Random.Range(minB.y, maxB.y));

                if (IsInsideTable(spot, wallClearance) && !isSpotTaken(spot))
                {
                    return spot;
                }
            }

            Vector2 avg = Vector2.zero;
            for (int i = 0; i < CustomTableData.polygonXZ.Count; i++) avg += CustomTableData.polygonXZ[i];
            avg /= CustomTableData.polygonXZ.Count;
            return new Vector3(avg.x, 1f, avg.y);
        }

        for (int attempt = 0; attempt < 250; attempt++)
        {
            Vector3 spot = new Vector3(Random.Range(-8.0f, 8.0f), 1f, Random.Range(-8.0f, 8.0f));
            if (!isSpotTaken(spot))
            {
                return spot;
            }
        }

        return new Vector3(-4f, 1f, 0f);
    }

    /// <summary>
    /// Returns true if another ball or pocket is already occupying the given spot.
    /// </summary>
    public static bool isSpotTaken(Vector3 spot)
    {
        float minBallSep = ballRadius * 2.2f;
        foreach (GameObject ball in ballsack)
        {
            if (ball == null) continue;
            if (Vector3.Distance(ball.transform.position, spot) < minBallSep)
            {
                return true;
            }
        }

        float minHoleSep = ballRadius * 2.4f;
        foreach (GameObject hole in holes)
        {
            if (hole == null) continue;
            if (Vector3.Distance(hole.transform.position, spot) < minHoleSep)
            {
                return true;
            }
        }

        return false;
    }

    public static GameObject getFastestBall()
    {
        GameObject fastestBall = null;
        float fastest = -1f;
        for (int i = 0; i < ballsack.Count; i++)
        {
            if (ballsack[i] == null) continue;

            var rb = ballsack[i].GetComponent<Rigidbody>();
            float speedSq = rb != null ? rb.linearVelocity.sqrMagnitude : 0f;
            if (speedSq >= fastest)
            {
                fastest = speedSq;
                fastestBall = ballsack[i];
            }
        }

        return fastestBall;
    }
}
