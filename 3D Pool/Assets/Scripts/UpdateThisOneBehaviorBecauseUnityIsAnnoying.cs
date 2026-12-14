using UnityEngine;

public class UpdateThisOneBehaviorBecauseUnityIsAnnoying : MonoBehaviour
{
    public GameObject poolTable;
    public GameObject predictionIndicator;
    public GameObject ball;
    public GameObject hole;
    public GameObject scoreText;

    private StateHandler.GameState prevState;

    private float botTimer;

    private Vector3 botDirection;

    void Start()
    {
        StateHandler.ResetForNewGame();
        botTimer = 0f;

        StateHandler.ballRadius = ball.GetComponent<SphereCollider>().radius;
        StateHandler.scoreText = scoreText;
        StateHandler.predictionIndicator = predictionIndicator;

        if (CustomTableData.hasCustomTable && CustomTableData.polygonXZ.Count >= 3)
        {
            SetupCustomTable();
        }
        else
        {
            SetupDefaultTable();
        }
    }

    private void SetupCustomTable()
    {
        Mesh customMesh = TableMeshBuilder.BuildTableMesh(
            CustomTableData.polygonXZ,
            CustomTableData.floorY,
            CustomTableData.floorThickness,
            CustomTableData.wallHeight,
            CustomTableData.wallThickness,
            CustomTableData.pocketCornerIndices,
            TableMeshBuilder.DefaultJawSetback,
            TableMeshBuilder.DefaultPocketDepth);

        if (poolTable != null)
        {
            poolTable.transform.position = Vector3.zero;
            poolTable.transform.rotation = Quaternion.identity;
            poolTable.transform.localScale = Vector3.one;

            var mf = poolTable.GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = customMesh;

            var mc = poolTable.GetComponent<MeshCollider>();
            if (mc != null)
            {
                mc.sharedMesh = null;
                mc.sharedMesh = customMesh;
            }
        }

        // Spawn user-selected pockets recessed inside each carved pocket alcove
        foreach (Vector3 pocketPos in CustomTableData.pocketWorldPositions)
        {
            GameObject spawnedHole = Instantiate(hole, pocketPos, Quaternion.identity);
            spawnedHole.transform.localScale = Vector3.one * 0.72f;
            StateHandler.holes.Add(spawnedHole);
        }

        // Spawn cue ball inside the polygon
        Vector3 cueSpawn = FindInteriorSpotPreferring(new Vector3(-7f, 1f, 0f));
        StateHandler.ballsack.Add(Instantiate(ball, cueSpawn, Quaternion.identity));

        // Spawn 15 object balls: try a neat triangle rack near interior center, falling back to randomFreeSpot
        Vector3 rackAnchor = FindInteriorSpotPreferring(new Vector3(4f, 1f, 0f));
        float spacing = StateHandler.ballRadius * 2.15f;

        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                Vector3 candidate = new Vector3(
                    rackAnchor.x + i * spacing * 0.87f,
                    1f,
                    rackAnchor.z + (j - i * 0.5f) * spacing);

                Vector3 spawnPos = (StateHandler.IsInsideTable(candidate, StateHandler.ballRadius * 1.6f) && !StateHandler.isSpotTaken(candidate))
                    ? candidate
                    : StateHandler.randomFreeSpot();

                GameObject currentBall = Instantiate(ball, spawnPos, Quaternion.identity);
                Destroy(currentBall.GetComponent<BallSelect>());
                currentBall.GetComponent<Renderer>().material.color = Color.HSVToRGB(Random.Range(0f, 1f), 1f, 0.5f);
                StateHandler.ballsack.Add(currentBall);
            }
        }
    }

    private Vector3 FindInteriorSpotPreferring(Vector3 preferred)
    {
        if (StateHandler.IsInsideTable(preferred, StateHandler.ballRadius * 1.6f) && !StateHandler.isSpotTaken(preferred))
        {
            return preferred;
        }
        return StateHandler.randomFreeSpot();
    }

    private void SetupDefaultTable()
    {
        // pockets
        StateHandler.holes.Add(Instantiate(hole, new Vector3(8.75f, 1, 8.75f), Quaternion.identity));
        StateHandler.holes.Add(Instantiate(hole, new Vector3(-8.75f, 1, 8.75f), Quaternion.identity));
        StateHandler.holes.Add(Instantiate(hole, new Vector3(8.75f, 1, -8.75f), Quaternion.identity));
        StateHandler.holes.Add(Instantiate(hole, new Vector3(-8.75f, 1, -8.75f), Quaternion.identity));

        // cue ball
        StateHandler.ballsack.Add(Instantiate(ball, new Vector3(-4, 1, 0), Quaternion.identity));

        // other balls
        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                GameObject currentBall = Instantiate(ball, new Vector3(i, 1, j - i * 0.5f), Quaternion.identity);
                Destroy(currentBall.GetComponent<BallSelect>());
                currentBall.GetComponent<Renderer>().material.color = Color.HSVToRGB(Random.Range(0f, 1f), 1f, 0.5f);
                StateHandler.ballsack.Add(currentBall);
            }
        }
    }

    public void updateThisOneBehaviorBecauseUnityIsAnnoying()
    {
        StateHandler.shootCue();
    }

    public void Update()
    {
        if (StateHandler.paused) return;

        botTimer += Time.deltaTime;

        if (StateHandler.currentState == StateHandler.GameState.BALLS_MOVING)
        {
            if (StateHandler.getNetMovement() < StateHandler.movementThreshold)
            {
                StateHandler.currentState = StateHandler.GameState.SELECT_BALL;
                if (StateHandler.singlePlayer)
                {
                    StateHandler.player1Turn = !StateHandler.player1Turn;
                }
                botTimer = 0f;
            }
        }

        if (StateHandler.currentState == StateHandler.GameState.SELECT_BALL)
        {
            StateHandler.haltBallMovement();
            if (StateHandler.hasScratched)
            {
                deScratch();
            }
        }

        if (prevState != StateHandler.currentState)
        {
            Debug.Log($"{StateHandler.currentState} (Turn: {(StateHandler.player1Turn ? "Player" : "AI")})");
        }

        prevState = StateHandler.currentState;

        if (!StateHandler.player1Turn && StateHandler.singlePlayer)
        {
            if (StateHandler.ballsack.Count == 0 || StateHandler.ballsack[0] == null)
            {
                return;
            }

            switch (StateHandler.currentState)
            {
                case StateHandler.GameState.SELECT_BALL:
                    if (botTimer < 0.8f) break;

                    if (StateHandler.hasScratched)
                    {
                        deScratch();
                    }

                    StateHandler.ballsack[0].GetComponent<BallSelect>().selectTheBall();
                    botDirection = StateHandler.directionToHit();
                    break;

                case StateHandler.GameState.ROTATE_CUE:
                    bool movementFinished = StateHandler.ballsack[0].GetComponent<BallSelect>().botMove(botDirection);

                    if (movementFinished && botTimer > 1.5f)
                    {
                        updateThisOneBehaviorBecauseUnityIsAnnoying();
                    }
                    break;
            }
        }
    }

    public void deScratch()
    {
        StateHandler.hasScratched = false;
        StateHandler.ballsack[0] = Instantiate(ball, StateHandler.scratchPlacement(), Quaternion.identity);
    }
}
