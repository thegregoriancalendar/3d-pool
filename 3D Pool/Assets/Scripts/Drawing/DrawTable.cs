using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class DrawTable : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public enum ToolMode
    {
        Draw,
        Drag,
        Remove,
        Pocket
    }

    public GameObject linePrefab;

    List<Line> lines = new List<Line>();

    public EventSystem eventSys;

    public bool addLineMode = true;

    private bool mouseIsOver;

    float distanceTolerance = 20f;

    public float width = 0.2f;

    public GameObject highlightCirclePrefab;
    GameObject highlightCircle;

    public GameObject poolTable;

    public GameObject dingle;

    public Camera fakeCamera;

    // UI references
    public TMP_Text statusText;
    public Button playButton;
    public Button clearButton;

    public Button drawToolButton;
    public Button dragToolButton;
    public Button removeToolButton;
    public Button pocketToolButton;

    // Current tool & polygon state
    public ToolMode currentTool = ToolMode.Draw;

    private List<Vector3> cornerScreenPoints = new List<Vector3>();
    private List<Vector2> cornerPreviewXZ = new List<Vector2>();
    private bool polygonClosed = false;
    private bool isDraggingNewLine = false;
    private int draggingCornerIndex = -1;
    private int hoveredRemoveSegment = -1;

    private HashSet<int> selectedPockets = new HashSet<int>();
    private List<GameObject> cornerMarkers2D = new List<GameObject>();
    private Dictionary<int, GameObject> pocketPreview3D = new Dictionary<int, GameObject>();

    private const float PreviewFloorY = -3.6f;
    private const float PreviewFloorThickness = 0.2f;
    private const float PreviewWallHeight = 0.55f;

    private static readonly Color ActiveToolColor = new Color(0.14f, 0.68f, 0.38f, 1f);
    private static readonly Color InactiveToolColor = new Color(0.14f, 0.20f, 0.25f, 0.92f);

    void Start()
    {
        Line.linePrefab = linePrefab;
        currentTool = ToolMode.Draw;
        addLineMode = true;

        // Apply crisp architectural blueprint grid to the drawing panel
        var panelImg = GetComponent<Image>();
        if (panelImg != null)
        {
            panelImg.sprite = BlueprintTextures.GetBlueprintSprite();
            panelImg.type = Image.Type.Tiled;
            panelImg.pixelsPerUnitMultiplier = 1f;
            panelImg.color = Color.white;
        }

        if (poolTable != null)
        {
            var mf = poolTable.GetComponent<MeshFilter>();
            if (mf != null) mf.mesh = new Mesh();
        }

        WireButton(playButton, PlayGame);
        WireButton(clearButton, ClearTable);
        WireButton(drawToolButton, SelectDrawTool);
        WireButton(dragToolButton, SelectDragTool);
        WireButton(removeToolButton, SelectRemoveTool);
        WireButton(pocketToolButton, SelectPocketTool);

        UpdateUI();
    }

    private void WireButton(Button btn, UnityEngine.Events.UnityAction action)
    {
        if (btn == null) return;
        btn.onClick.RemoveListener(action);
        btn.onClick.AddListener(action);
    }

    public void SelectDrawTool()
    {
        currentTool = ToolMode.Draw;
        addLineMode = true;
        draggingCornerIndex = -1;
        UpdateUI();
    }

    public void SelectDragTool()
    {
        currentTool = ToolMode.Drag;
        addLineMode = false;
        isDraggingNewLine = false;
        draggingCornerIndex = -1;
        UpdateUI();
    }

    public void SelectRemoveTool()
    {
        currentTool = ToolMode.Remove;
        addLineMode = false;
        isDraggingNewLine = false;
        draggingCornerIndex = -1;
        UpdateUI();
    }

    public void SelectPocketTool()
    {
        if (!polygonClosed) return;
        currentTool = ToolMode.Pocket;
        addLineMode = false;
        isDraggingNewLine = false;
        draggingCornerIndex = -1;
        UpdateUI();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        mouseIsOver = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        mouseIsOver = false;
    }

    void Update()
    {
        if (!mouseIsOver && draggingCornerIndex < 0 && !isDraggingNewLine)
        {
            ClearHoverHighlight();
            ClearHoveredRemoveSegment();
            return;
        }

        if (currentTool != ToolMode.Remove)
        {
            ClearHoveredRemoveSegment();
        }

        switch (currentTool)
        {
            case ToolMode.Draw:
                HandleDrawTool();
                break;
            case ToolMode.Drag:
                HandleDragTool();
                break;
            case ToolMode.Remove:
                HandleRemoveTool();
                break;
            case ToolMode.Pocket:
                HandlePocketTool();
                break;
        }
    }

    // ------------------------------------------------------------------------
    // DRAW TOOL
    // ------------------------------------------------------------------------
    private void HandleDrawTool()
    {
        if (polygonClosed)
        {
            ClearHoverHighlight();
            return;
        }

        int hoveredCorner = FindNearestCorner(Input.mousePosition, distanceTolerance, ignoreLastWhileDragging: isDraggingNewLine);
        UpdateHoverHighlight(hoveredCorner >= 0 ? (Vector3?)cornerScreenPoints[hoveredCorner] : null);

        if (Input.GetMouseButtonDown(0) && mouseIsOver)
        {
            Vector3 startPos;
            if (cornerScreenPoints.Count == 0)
            {
                startPos = Input.mousePosition;
                AddCorner(startPos);
            }
            else if (hoveredCorner >= 0)
            {
                startPos = cornerScreenPoints[hoveredCorner];
            }
            else
            {
                startPos = cornerScreenPoints[cornerScreenPoints.Count - 1];
            }

            Line newLine = new Line(startPos, transform);
            lines.Add(newLine);
            isDraggingNewLine = true;
        }

        if (Input.GetMouseButton(0) && isDraggingNewLine && lines.Count > 0)
        {
            Vector3 targetPos = hoveredCorner >= 0 ? cornerScreenPoints[hoveredCorner] : Input.mousePosition;
            lines[lines.Count - 1].UpdateLine(targetPos, false);
        }

        if (Input.GetMouseButtonUp(0) && isDraggingNewLine && lines.Count > 0)
        {
            isDraggingNewLine = false;

            if (hoveredCorner == 0 && cornerScreenPoints.Count >= 3)
            {
                lines[lines.Count - 1].UpdateLine(cornerScreenPoints[0], false);
                ClosePolygon();
            }
            else
            {
                Vector3 endPos = hoveredCorner >= 0 ? cornerScreenPoints[hoveredCorner] : Input.mousePosition;
                if (Vector3.Distance(endPos, cornerScreenPoints[cornerScreenPoints.Count - 1]) > 8f)
                {
                    lines[lines.Count - 1].UpdateLine(endPos, false);
                    AddCorner(endPos);
                    RebuildAllVisuals();
                }
                else
                {
                    // Tiny accidental click-drag: remove the degenerate line
                    lines[lines.Count - 1].Destroy();
                    lines.RemoveAt(lines.Count - 1);
                }
            }
        }
    }

    // ------------------------------------------------------------------------
    // DRAG TOOL (reposition any corner live)
    // ------------------------------------------------------------------------
    private void HandleDragTool()
    {
        if (draggingCornerIndex < 0)
        {
            int hoveredCorner = FindNearestCorner(Input.mousePosition, 26f, ignoreLastWhileDragging: false);
            UpdateHoverHighlight(hoveredCorner >= 0 ? (Vector3?)cornerScreenPoints[hoveredCorner] : null);

            if (Input.GetMouseButtonDown(0) && mouseIsOver && hoveredCorner >= 0)
            {
                draggingCornerIndex = hoveredCorner;
            }
        }
        else
        {
            if (Input.GetMouseButton(0))
            {
                Vector3 clamped = ClampToPanel(Input.mousePosition);
                cornerScreenPoints[draggingCornerIndex] = clamped;
                cornerPreviewXZ[draggingCornerIndex] = ScreenToPreviewXZ(clamped);
                UpdateHoverHighlight(clamped);
                RebuildAllVisuals();
            }

            if (Input.GetMouseButtonUp(0))
            {
                draggingCornerIndex = -1;
            }
        }
    }

    // ------------------------------------------------------------------------
    // REMOVE TOOL (click any line segment to remove it)
    // ------------------------------------------------------------------------
    private void HandleRemoveTool()
    {
        ClearHoverHighlight();
        int segIdx = FindNearestSegment(Input.mousePosition, 16f);

        if (segIdx != hoveredRemoveSegment)
        {
            if (hoveredRemoveSegment >= 0 && hoveredRemoveSegment < lines.Count)
            {
                lines[hoveredRemoveSegment].ResetColor();
            }
            hoveredRemoveSegment = segIdx;
            if (hoveredRemoveSegment >= 0 && hoveredRemoveSegment < lines.Count)
            {
                lines[hoveredRemoveSegment].SetColor(new Color(0.95f, 0.25f, 0.25f, 1f));
            }
        }

        if (Input.GetMouseButtonDown(0) && mouseIsOver && segIdx >= 0)
        {
            RemoveSegmentAt(segIdx);
        }
    }

    private void ClearHoveredRemoveSegment()
    {
        if (hoveredRemoveSegment >= 0 && hoveredRemoveSegment < lines.Count)
        {
            lines[hoveredRemoveSegment].ResetColor();
        }
        hoveredRemoveSegment = -1;
    }

    private int FindNearestSegment(Vector3 screenPos, float tolerance)
    {
        Vector2 p = new Vector2(screenPos.x, screenPos.y);
        int bestIdx = -1;
        float bestDist = tolerance;

        for (int i = 0; i < lines.Count; i++)
        {
            Vector2 a = new Vector2(lines[i].start.x, lines[i].start.y);
            Vector2 b = new Vector2(lines[i].end.x, lines[i].end.y);
            float d = PolygonTriangulator.DistanceToSegment(p, a, b);
            if (d < bestDist)
            {
                bestDist = d;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    private void RemoveSegmentAt(int segIdx)
    {
        if (segIdx < 0 || segIdx >= lines.Count) return;
        hoveredRemoveSegment = -1;

        int n = cornerScreenPoints.Count;
        if (polygonClosed && n >= 3)
        {
            // Open the closed polygon right at segment (segIdx -> (segIdx + 1) % n).
            // Rotate vertex order so the open chain starts at (segIdx + 1) % n and ends at segIdx.
            int startIdx = (segIdx + 1) % n;
            var rotatedScreen = new List<Vector3>(n);
            var rotatedXZ = new List<Vector2>(n);
            var remappedPockets = new HashSet<int>();

            for (int k = 0; k < n; k++)
            {
                int oldIdx = (startIdx + k) % n;
                rotatedScreen.Add(cornerScreenPoints[oldIdx]);
                rotatedXZ.Add(cornerPreviewXZ[oldIdx]);
                if (selectedPockets.Contains(oldIdx))
                {
                    remappedPockets.Add(k);
                }
            }

            cornerScreenPoints = rotatedScreen;
            cornerPreviewXZ = rotatedXZ;
            selectedPockets = remappedPockets;
            polygonClosed = false;
        }
        else
        {
            // Open chain: segments are (0->1), (1->2), ..., (n-2 -> n-1)
            if (lines.Count <= 1)
            {
                // Removing the only segment clears the stray endpoints
                cornerScreenPoints.Clear();
                cornerPreviewXZ.Clear();
                selectedPockets.Clear();
            }
            else if (segIdx == 0)
            {
                // Remove leading segment by dropping vertex 0
                cornerScreenPoints.RemoveAt(0);
                cornerPreviewXZ.RemoveAt(0);
                var updated = new HashSet<int>();
                foreach (int p in selectedPockets)
                {
                    if (p > 0) updated.Add(p - 1);
                }
                selectedPockets = updated;
            }
            else
            {
                // Trim from segIdx + 1 onward so the remaining chain stays one continuous path
                int keepCount = segIdx + 1;
                cornerScreenPoints.RemoveRange(keepCount, n - keepCount);
                cornerPreviewXZ.RemoveRange(keepCount, n - keepCount);
                selectedPockets.RemoveWhere(p => p >= keepCount);
            }
        }

        RebuildAllVisuals();
        UpdateUI();
    }

    // ------------------------------------------------------------------------
    // POCKET TOOL (toggle pockets at any corner of closed polygon, >= 3 min)
    // ------------------------------------------------------------------------
    private void HandlePocketTool()
    {
        if (!polygonClosed)
        {
            ClearHoverHighlight();
            return;
        }

        int hoveredCorner = FindNearestCorner(Input.mousePosition, 26f, ignoreLastWhileDragging: false);
        UpdateHoverHighlight(hoveredCorner >= 0 ? (Vector3?)cornerScreenPoints[hoveredCorner] : null);

        if (Input.GetMouseButtonDown(0) && mouseIsOver && hoveredCorner >= 0)
        {
            TogglePocketAtCorner(hoveredCorner);
        }
    }

    // ------------------------------------------------------------------------
    // GEOMETRY & VISUAL REBUILD HELPERS
    // ------------------------------------------------------------------------
    private Vector2 ScreenToPreviewXZ(Vector3 screenPos)
    {
        Vector3 worldPt = fakeCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -PreviewFloorY));
        return new Vector2(worldPt.x, worldPt.z);
    }

    private Vector3 ClampToPanel(Vector3 screenPos)
    {
        var rt = GetComponent<RectTransform>();
        if (rt == null) return screenPos;
        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        float x = Mathf.Clamp(screenPos.x, corners[0].x + 12f, corners[2].x - 12f);
        float y = Mathf.Clamp(screenPos.y, corners[0].y + 12f, corners[2].y - 12f);
        return new Vector3(x, y, screenPos.z);
    }

    private void AddCorner(Vector3 screenPos)
    {
        cornerScreenPoints.Add(screenPos);
        cornerPreviewXZ.Add(ScreenToPreviewXZ(screenPos));
    }

    private void ClosePolygon()
    {
        polygonClosed = true;
        addLineMode = false;
        currentTool = ToolMode.Pocket;
        ClearHoverHighlight();

        RebuildAllVisuals();
        UpdateUI();
    }

    private void RebuildAllVisuals()
    {
        // 1) Rebuild 2D lines
        foreach (Line l in lines) l.Destroy();
        lines.Clear();

        int n = cornerScreenPoints.Count;
        int edgeCount = polygonClosed ? n : Mathf.Max(0, n - 1);
        for (int i = 0; i < edgeCount; i++)
        {
            Vector3 a = cornerScreenPoints[i];
            Vector3 b = cornerScreenPoints[(i + 1) % n];
            lines.Add(new Line(a, b, transform));
        }

        // 2) Rebuild 3D table preview mesh (including live carved pocket alcoves!)
        List<Vector2> previewPocketCenters = null;
        if (poolTable != null)
        {
            var mf = poolTable.GetComponent<MeshFilter>();
            if (mf != null)
            {
                if (cornerPreviewXZ.Count >= 3)
                {
                    List<Vector2> ccw = PolygonTriangulator.NormalizeCCW(cornerPreviewXZ, out bool reversed);
                    var mappedPockets = new HashSet<int>();
                    if (polygonClosed)
                    {
                        foreach (int idx in selectedPockets)
                        {
                            int m = reversed ? (ccw.Count - 1 - idx) : idx;
                            if (m >= 0 && m < ccw.Count) mappedPockets.Add(m);
                        }
                    }

                    TableMeshBuilder.ExpandPolygonWithPocketAlcoves(ccw, mappedPockets, 0.28f, 0.34f, out previewPocketCenters);
                    mf.mesh = TableMeshBuilder.BuildTableMesh(
                        ccw,
                        floorY: PreviewFloorY,
                        floorThickness: PreviewFloorThickness,
                        wallHeight: PreviewWallHeight,
                        wallThickness: Mathf.Max(width, 0.14f),
                        pocketCornerIndices: mappedPockets,
                        jawSetback: 0.28f,
                        pocketDepth: 0.34f);
                }
                else
                {
                    mf.mesh = new Mesh();
                }
            }
        }

        // 3) Rebuild 2D corner markers & 3D pocket previews
        RebuildCornerMarkersAndPockets(previewPocketCenters);
    }

    private void ClearCornerMarkers()
    {
        foreach (GameObject m in cornerMarkers2D)
        {
            if (m != null) Destroy(m);
        }
        cornerMarkers2D.Clear();
    }

    private void Clear3DPockets()
    {
        foreach (var kv in pocketPreview3D)
        {
            if (kv.Value != null) Destroy(kv.Value);
        }
        pocketPreview3D.Clear();
    }

    private void RebuildCornerMarkersAndPockets(List<Vector2> previewPocketCenters = null)
    {
        ClearCornerMarkers();
        Clear3DPockets();

        Sprite circle = BlueprintTextures.GetCircleSprite();
        for (int i = 0; i < cornerScreenPoints.Count; i++)
        {
            bool isPocket = selectedPockets.Contains(i);
            GameObject marker = new GameObject($"CornerMarker_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            marker.transform.SetParent(transform, false);
            var rt = marker.GetComponent<RectTransform>();
            rt.position = cornerScreenPoints[i];
            rt.sizeDelta = isPocket ? new Vector2(18f, 18f) : new Vector2(12f, 12f);

            var img = marker.GetComponent<Image>();
            img.sprite = circle;
            img.color = isPocket
                ? new Color(0.18f, 0.92f, 0.44f, 1f)
                : new Color(0.82f, 0.94f, 1f, 0.95f);
            img.raycastTarget = false;

            if (isPocket)
            {
                var inner = new GameObject("PocketInner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                inner.transform.SetParent(marker.transform, false);
                var irt = inner.GetComponent<RectTransform>();
                irt.anchoredPosition = Vector2.zero;
                irt.sizeDelta = new Vector2(10f, 10f);
                var iimg = inner.GetComponent<Image>();
                iimg.sprite = circle;
                iimg.color = new Color(0.05f, 0.08f, 0.10f, 1f);
                iimg.raycastTarget = false;
            }

            cornerMarkers2D.Add(marker);
        }

        if (polygonClosed && previewPocketCenters != null)
        {
            for (int i = 0; i < previewPocketCenters.Count; i++)
            {
                Vector2 pos = previewPocketCenters[i];
                GameObject marker3D = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                marker3D.name = $"PocketPreview_{i}";
                marker3D.transform.position = new Vector3(pos.x, PreviewFloorY + 0.05f, pos.y);
                marker3D.transform.localScale = new Vector3(0.32f, 0.05f, 0.32f);
                Destroy(marker3D.GetComponent<Collider>());

                var rend = marker3D.GetComponent<Renderer>();
                if (rend != null)
                {
                    rend.material.color = new Color(0.05f, 0.05f, 0.05f, 1f);
                }
                pocketPreview3D[i] = marker3D;
            }
        }
    }

    private void TogglePocketAtCorner(int cornerIdx)
    {
        if (selectedPockets.Contains(cornerIdx))
        {
            selectedPockets.Remove(cornerIdx);
        }
        else
        {
            selectedPockets.Add(cornerIdx);
        }

        RebuildAllVisuals();
        UpdateUI();
    }

    private void SetMarkerColor(GameObject marker, Color color)
    {
        var img = marker.GetComponent<Image>();
        if (img != null) img.color = color;
    }

    public void PlayGame()
    {
        if (!polygonClosed || selectedPockets.Count < CustomTableData.MinPockets) return;

        CustomTableData.SetFromDrawing(cornerPreviewXZ, selectedPockets);
        SceneManager.LoadScene("idfk");
    }

    public void ClearTable()
    {
        polygonClosed = false;
        isDraggingNewLine = false;
        draggingCornerIndex = -1;
        currentTool = ToolMode.Draw;
        addLineMode = true;

        cornerScreenPoints.Clear();
        cornerPreviewXZ.Clear();
        selectedPockets.Clear();

        foreach (Line l in lines) l.Destroy();
        lines.Clear();
        ClearCornerMarkers();
        Clear3DPockets();
        ClearHoverHighlight();

        // Clean any leftover spawned children
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Destroy(transform.GetChild(i).gameObject);
        }

        if (poolTable != null)
        {
            var mf = poolTable.GetComponent<MeshFilter>();
            if (mf != null) mf.mesh = new Mesh();
        }

        UpdateUI();
    }

    public void setLineMode()
    {
        SelectDrawTool();
    }

    private void UpdateUI()
    {
        if (playButton != null)
        {
            playButton.interactable = polygonClosed && selectedPockets.Count >= CustomTableData.MinPockets;
        }

        if (pocketToolButton != null)
        {
            pocketToolButton.interactable = polygonClosed;
        }

        SetToolButtonStyle(drawToolButton, currentTool == ToolMode.Draw);
        SetToolButtonStyle(dragToolButton, currentTool == ToolMode.Drag);
        SetToolButtonStyle(removeToolButton, currentTool == ToolMode.Remove);
        SetToolButtonStyle(pocketToolButton, currentTool == ToolMode.Pocket);

        if (statusText != null)
        {
            switch (currentTool)
            {
                case ToolMode.Draw:
                    if (polygonClosed)
                    {
                        statusText.text = "Table closed! Use Drag/Remove to tweak corners, or Pocket to place pockets.";
                    }
                    else
                    {
                        statusText.text = cornerScreenPoints.Count < 3
                            ? "Draw Tool: click & drag edges on the left"
                            : "Draw Tool: add more corners, or connect back to the first corner to close";
                    }
                    break;
                case ToolMode.Drag:
                    statusText.text = "Drag Tool: grab any corner to reshape the table";
                    break;
                case ToolMode.Remove:
                    statusText.text = "Remove Tool: click any line segment to remove it";
                    break;
                case ToolMode.Pocket:
                    if (selectedPockets.Count < CustomTableData.MinPockets)
                    {
                        statusText.text = $"Pocket Tool: click corners to place pockets ({selectedPockets.Count}/{CustomTableData.MinPockets} minimum)";
                    }
                    else
                    {
                        statusText.text = $"Pockets: {selectedPockets.Count} placed — click more corners or press Play!";
                    }
                    break;
            }
        }
    }

    private void SetToolButtonStyle(Button btn, bool active)
    {
        if (btn == null) return;
        var img = btn.GetComponent<Image>();
        if (img != null)
        {
            img.color = active ? ActiveToolColor : InactiveToolColor;
        }
    }

    private int FindNearestCorner(Vector3 screenPos, float tolerance, bool ignoreLastWhileDragging)
    {
        int limit = ignoreLastWhileDragging ? cornerScreenPoints.Count - 1 : cornerScreenPoints.Count;
        int bestIdx = -1;
        float bestDist = tolerance;

        for (int i = 0; i < limit; i++)
        {
            float d = Vector3.Distance(screenPos, cornerScreenPoints[i]);
            if (d < bestDist)
            {
                bestDist = d;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    private void UpdateHoverHighlight(Vector3? screenPos)
    {
        if (screenPos.HasValue)
        {
            if (highlightCircle == null)
            {
                highlightCircle = new GameObject("HoverHighlight", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                highlightCircle.transform.SetParent(transform, false);
                var rt = highlightCircle.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(22f, 22f);
                var img = highlightCircle.GetComponent<Image>();
                img.sprite = BlueprintTextures.GetCircleSprite();
                img.color = new Color(0.45f, 0.92f, 1f, 0.45f);
                img.raycastTarget = false;
            }
            highlightCircle.transform.position = screenPos.Value;
        }
        else
        {
            ClearHoverHighlight();
        }
    }

    private void ClearHoverHighlight()
    {
        if (highlightCircle != null)
        {
            Destroy(highlightCircle);
            highlightCircle = null;
        }
    }
}
