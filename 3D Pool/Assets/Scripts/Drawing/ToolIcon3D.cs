using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Renders a procedural 3D icon (pencil, drag gizmo, remove X, or pocket) into a UI RawImage
/// via a lightweight off-screen RenderTexture camera, and spins the 3D model when hovered.
/// </summary>
public class ToolIcon3D : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public enum IconKind
    {
        Pencil,
        Drag,
        Remove,
        Pocket
    }

    public IconKind kind = IconKind.Pencil;
    public RawImage targetImage;
    public int stageIndex = 0;

    public float hoverSpinSpeed = 180f;
    public float idleReturnSpeed = 6f;

    private bool isHovered = false;
    private GameObject stageRoot;
    private Transform spinPivot;
    private RenderTexture rt;
    private Quaternion restRotation;

    private void Start()
    {
        BuildStage();
    }

    private void Update()
    {
        if (spinPivot == null) return;

        if (isHovered)
        {
            spinPivot.Rotate(Vector3.up, hoverSpinSpeed * Time.deltaTime, Space.World);
            spinPivot.localScale = Vector3.Lerp(spinPivot.localScale, Vector3.one * 1.14f, Time.deltaTime * 10f);
        }
        else
        {
            spinPivot.localRotation = Quaternion.Slerp(spinPivot.localRotation, restRotation, Time.deltaTime * idleReturnSpeed);
            spinPivot.localScale = Vector3.Lerp(spinPivot.localScale, Vector3.one, Time.deltaTime * 10f);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
    }

    private void OnDestroy()
    {
        if (stageRoot != null) Destroy(stageRoot);
        if (rt != null)
        {
            rt.Release();
            Destroy(rt);
        }
    }

    private void BuildStage()
    {
        if (targetImage == null) targetImage = GetComponentInChildren<RawImage>();
        if (targetImage == null) return;

        rt = new RenderTexture(192, 192, 16, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.Create();
        targetImage.texture = rt;

        // Place each icon's mini 3D stage far off-screen so it never overlaps the main scene
        Vector3 stagePos = new Vector3(1000f + stageIndex * 25f, -500f, 0f);
        stageRoot = new GameObject($"ToolIconStage_{kind}_{stageIndex}");
        stageRoot.transform.position = stagePos;

        // Mini orthographic camera
        var camGo = new GameObject("IconCam");
        camGo.transform.SetParent(stageRoot.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 0.35f, -4.5f);
        camGo.transform.LookAt(stagePos);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 1.35f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 12f;
        cam.targetTexture = rt;
        cam.depth = -10;

        // Dedicated key light for the icon
        var lightGo = new GameObject("IconLight");
        lightGo.transform.SetParent(stageRoot.transform, false);
        lightGo.transform.localPosition = new Vector3(-2f, 2.5f, -2.5f);
        var lt = lightGo.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.range = 10f;
        lt.intensity = 2.4f;
        lt.color = Color.white;

        var pivotGo = new GameObject("SpinPivot");
        pivotGo.transform.SetParent(stageRoot.transform, false);
        pivotGo.transform.localPosition = Vector3.zero;
        spinPivot = pivotGo.transform;

        switch (kind)
        {
            case IconKind.Pencil:
                BuildPencil3D(spinPivot);
                restRotation = Quaternion.Euler(12f, -20f, -35f);
                break;
            case IconKind.Drag:
                BuildDrag3D(spinPivot);
                restRotation = Quaternion.Euler(18f, -25f, 0f);
                break;
            case IconKind.Remove:
                BuildRemove3D(spinPivot);
                restRotation = Quaternion.Euler(14f, -18f, 0f);
                break;
            case IconKind.Pocket:
                BuildPocket3D(spinPivot);
                restRotation = Quaternion.Euler(28f, -15f, 0f);
                break;
        }

        spinPivot.localRotation = restRotation;
    }

    private static Material MakeMat(Color c, float gloss = 0.55f, float metallic = 0.05f)
    {
        var shader = Shader.Find("Standard");
        var mat = new Material(shader);
        mat.color = c;
        mat.SetFloat("_Glossiness", gloss);
        mat.SetFloat("_Metallic", metallic);
        return mat;
    }

    private static GameObject MakePart(PrimitiveType prim, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(prim);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject MakeCone(Transform parent, string name, Vector3 pos, float radius, float height, Material mat, bool pointDown = true)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;

        int segs = 12;
        var verts = new Vector3[segs + 2];
        var tris = new int[segs * 6];
        float baseY = pointDown ? height * 0.5f : -height * 0.5f;
        float tipY = pointDown ? -height * 0.5f : height * 0.5f;

        verts[0] = new Vector3(0f, tipY, 0f);
        verts[1] = new Vector3(0f, baseY, 0f);
        for (int i = 0; i < segs; i++)
        {
            float a = i * Mathf.PI * 2f / segs;
            verts[i + 2] = new Vector3(Mathf.Cos(a) * radius, baseY, Mathf.Sin(a) * radius);
        }

        for (int i = 0; i < segs; i++)
        {
            int curr = i + 2;
            int next = ((i + 1) % segs) + 2;
            if (pointDown)
            {
                tris[i * 6 + 0] = 0; tris[i * 6 + 1] = curr; tris[i * 6 + 2] = next;
                tris[i * 6 + 3] = 1; tris[i * 6 + 4] = next; tris[i * 6 + 5] = curr;
            }
            else
            {
                tris[i * 6 + 0] = 0; tris[i * 6 + 1] = next; tris[i * 6 + 2] = curr;
                tris[i * 6 + 3] = 1; tris[i * 6 + 4] = curr; tris[i * 6 + 5] = next;
            }
        }

        var mesh = new Mesh();
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static void BuildPencil3D(Transform parent)
    {
        var yellow = MakeMat(new Color(0.98f, 0.78f, 0.14f), 0.5f);
        var silver = MakeMat(new Color(0.78f, 0.82f, 0.86f), 0.8f, 0.7f);
        var pink = MakeMat(new Color(0.94f, 0.48f, 0.56f), 0.3f);
        var wood = MakeMat(new Color(0.86f, 0.68f, 0.46f), 0.25f);
        var graphite = MakeMat(new Color(0.14f, 0.14f, 0.17f), 0.6f);

        // Body
        MakePart(PrimitiveType.Cylinder, parent, "Body", new Vector3(0f, 0.08f, 0f), new Vector3(0.36f, 0.68f, 0.36f), yellow);
        // Metal ferrule
        MakePart(PrimitiveType.Cylinder, parent, "Ferrule", new Vector3(0f, 0.84f, 0f), new Vector3(0.38f, 0.10f, 0.38f), silver);
        // Eraser
        MakePart(PrimitiveType.Cylinder, parent, "Eraser", new Vector3(0f, 1.03f, 0f), new Vector3(0.35f, 0.13f, 0.35f), pink);
        // Wood cone
        MakeCone(parent, "WoodTip", new Vector3(0f, -0.82f, 0f), 0.18f, 0.46f, wood, pointDown: true);
        // Graphite lead tip
        MakeCone(parent, "GraphiteTip", new Vector3(0f, -1.03f, 0f), 0.068f, 0.18f, graphite, pointDown: true);
    }

    private static void BuildDrag3D(Transform parent)
    {
        var cyan = MakeMat(new Color(0.20f, 0.78f, 0.94f), 0.65f);
        var white = MakeMat(new Color(0.95f, 0.98f, 1f), 0.75f);

        // Center hub
        MakePart(PrimitiveType.Sphere, parent, "Center", Vector3.zero, Vector3.one * 0.36f, white);
        // Horizontal & vertical shafts
        MakePart(PrimitiveType.Cylinder, parent, "ShaftY", Vector3.zero, new Vector3(0.16f, 0.68f, 0.16f), cyan);
        MakePart(PrimitiveType.Cylinder, parent, "ShaftX", Vector3.zero, new Vector3(0.16f, 0.68f, 0.16f), cyan, new Vector3(0f, 0f, 90f));
        // 4 Arrowheads
        MakeCone(parent, "Up", new Vector3(0f, 0.88f, 0f), 0.24f, 0.40f, cyan, pointDown: false);
        MakeCone(parent, "Down", new Vector3(0f, -0.88f, 0f), 0.24f, 0.40f, cyan, pointDown: true);
        var right = MakeCone(parent, "Right", new Vector3(0.88f, 0f, 0f), 0.24f, 0.40f, cyan, pointDown: false);
        right.transform.localEulerAngles = new Vector3(0f, 0f, -90f);
        var left = MakeCone(parent, "Left", new Vector3(-0.88f, 0f, 0f), 0.24f, 0.40f, cyan, pointDown: false);
        left.transform.localEulerAngles = new Vector3(0f, 0f, 90f);
    }

    private static void BuildRemove3D(Transform parent)
    {
        var red = MakeMat(new Color(0.90f, 0.25f, 0.28f), 0.55f);
        MakePart(PrimitiveType.Cube, parent, "BarA", Vector3.zero, new Vector3(1.65f, 0.34f, 0.34f), red, new Vector3(0f, 0f, 45f));
        MakePart(PrimitiveType.Cube, parent, "BarB", Vector3.zero, new Vector3(1.65f, 0.34f, 0.34f), red, new Vector3(0f, 0f, -45f));
    }

    private static void BuildPocket3D(Transform parent)
    {
        var felt = MakeMat(new Color(0.14f, 0.68f, 0.38f), 0.35f);
        var hole = MakeMat(new Color(0.06f, 0.06f, 0.08f), 0.2f);
        var cue = MakeMat(Color.white, 0.85f);

        MakePart(PrimitiveType.Cylinder, parent, "FeltRim", new Vector3(0f, -0.25f, 0f), new Vector3(1.55f, 0.14f, 1.55f), felt);
        MakePart(PrimitiveType.Cylinder, parent, "PocketHole", new Vector3(0f, -0.22f, 0f), new Vector3(1.02f, 0.16f, 1.02f), hole);
        MakePart(PrimitiveType.Sphere, parent, "CueBall", new Vector3(0.32f, 0.28f, -0.15f), Vector3.one * 0.62f, cue);
    }
}
