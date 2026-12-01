using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerMovement))]
public class AttackIndicators : MonoBehaviour
{
    [Header("Shader (arrastrá AlwaysOnTopLine acá)")]
    [SerializeField] private Shader lineShader;

    [Header("Círculo de Rango (Punteado y giratorio)")]
    [SerializeField] private Color rangeColor = new Color(1f, 1f, 1f, 0.55f);
    [SerializeField] private float rangeLineWidth = 0.08f;
    [SerializeField] private int rangeDashCount = 40;
    [SerializeField] private float rangeRotateSpeed = 15f;

    [Header("Círculo del Cursor (Área del ataque)")]
    [SerializeField] private Color inRangeColor = new Color(0.2f, 1f, 0.4f, 0.85f);   // Verde si podés atacar
    [SerializeField] private Color outOfRangeColor = new Color(1f, 0.25f, 0.25f, 0.6f); // Rojo si está lejos
    [SerializeField] private float cursorLineWidth = 0.08f;
    [SerializeField] private int cursorDashCount = 16; // Poné 0 si lo querés sólido (sin puntitos)
    [SerializeField] private float cursorRotateSpeed = -35f;

    [Header("Calidad")]
    [SerializeField] private int segments = 64;

    private PlayerMovement player;
    private Camera mainCamera;

    private Transform rangeRingTransform;
    private LineRenderer rangeLine;

    private Transform cursorRingTransform;
    private LineRenderer cursorLine;

    private Texture2D dashedTex;
    private float lastRange;
    private float lastRadius;

    private void Awake()
    {
        player = GetComponent<PlayerMovement>();
        mainCamera = Camera.main;

        if (lineShader == null)
            lineShader = Shader.Find("Custom/AlwaysOnTopLine") ?? Shader.Find("Sprites/Default");

        dashedTex = CreateDashedTexture();

        CreateRing("RangeIndicatorRing", rangeLineWidth, rangeDashCount, rangeColor, out rangeRingTransform, out rangeLine);
        CreateRing("CursorAoERing", cursorLineWidth, cursorDashCount, inRangeColor, out cursorRingTransform, out cursorLine);

        UpdateRingGeometry(rangeLine, player.AttackRange);
        UpdateRingGeometry(cursorLine, player.AttackRadius);
        lastRange = player.AttackRange;
        lastRadius = player.AttackRadius;
    }

    private void LateUpdate()
    {
        // Si cambiás AttackRange o AttackRadius en el Inspector en vivo, se actualizan solos
        if (!Mathf.Approximately(lastRange, player.AttackRange))
        {
            lastRange = player.AttackRange;
            UpdateRingGeometry(rangeLine, lastRange);
        }
        if (!Mathf.Approximately(lastRadius, player.AttackRadius))
        {
            lastRadius = player.AttackRadius;
            UpdateRingGeometry(cursorLine, lastRadius);
        }

        // 1. Círculo de rango: sigue al player sin copiar su rotación y gira suave
        rangeRingTransform.position = transform.position + Vector3.up * 0.05f;
        rangeRingTransform.Rotate(0f, 0f, rangeRotateSpeed * Time.deltaTime, Space.Self);

        // 2. Círculo del cursor: sigue al mouse en el plano del piso y cambia de color según rango
        if (Mouse.current != null && mainCamera != null)
        {
            Vector2 mousePos = Mouse.current.position.ReadValue();
            Ray ray = mainCamera.ScreenPointToRay(mousePos);
            Plane groundPlane = new Plane(Vector3.up, transform.position);

            if (groundPlane.Raycast(ray, out float enter))
            {
                Vector3 hitPoint = ray.GetPoint(enter);
                cursorRingTransform.position = hitPoint + Vector3.up * 0.06f;
                cursorRingTransform.Rotate(0f, 0f, cursorRotateSpeed * Time.deltaTime, Space.Self);

                float dist = Vector3.Distance(transform.position, hitPoint);
                Color c = (dist <= player.AttackRange) ? inRangeColor : outOfRangeColor;
                cursorLine.startColor = c;
                cursorLine.endColor = c;
            }
        }
    }

    private void CreateRing(string objName, float width, int dashCount, Color color, out Transform ringTr, out LineRenderer lr)
    {
        GameObject obj = new GameObject(objName);
        ringTr = obj.transform;
        ringTr.rotation = Quaternion.Euler(90f, 0f, 0f); // Acostado plano en el suelo

        lr = obj.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.alignment = LineAlignment.TransformZ; // Siempre plano al piso
        lr.startWidth = width;
        lr.endWidth = width;
        lr.startColor = color;
        lr.endColor = color;
        lr.textureMode = LineTextureMode.Stretch;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;

        Material mat = new Material(lineShader);
        if (dashCount > 0)
        {
            mat.mainTexture = dashedTex;
            mat.mainTextureScale = new Vector2(dashCount, 1f);
        }
        lr.material = mat;
    }

    private void UpdateRingGeometry(LineRenderer lr, float radius)
    {
        lr.positionCount = segments + 1;
        for (int i = 0; i <= segments; i++)
        {
            float angle = (float)i / segments * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
        }
    }

    // Genera una mini textura mitad blanca / mitad transparente para hacer los puntitos sin Photoshop
    private Texture2D CreateDashedTexture()
    {
        Texture2D tex = new Texture2D(16, 1, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Point;

        for (int x = 0; x < 16; x++)
        {
            // Primeros 9 pixeles visibles, últimos 7 transparentes (ajustable)
            tex.SetPixel(x, 0, x < 9 ? Color.white : Color.clear);
        }
        tex.Apply();
        return tex;
    }

    private void OnDestroy()
    {
        if (rangeRingTransform != null) Destroy(rangeRingTransform.gameObject);
        if (cursorRingTransform != null) Destroy(cursorRingTransform.gameObject);
    }
}