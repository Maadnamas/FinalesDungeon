using System.Collections.Generic;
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

    [Header("Círculo del Cursor + Anillo Radial de Cooldown")]
    [SerializeField] private Color inRangeColor = new Color(0.2f, 1f, 0.4f, 0.85f);
    [SerializeField] private Color outOfRangeColor = new Color(1f, 0.25f, 0.25f, 0.6f);
    [SerializeField] private Color cooldownArcColor = new Color(0.2f, 1f, 0.8f, 0.9f);
    [SerializeField] private float cursorLineWidth = 0.08f;
    [SerializeField] private float cooldownArcWidth = 0.22f;
    [SerializeField] private int cursorDashCount = 16;
    [SerializeField] private float cursorRotateSpeed = -35f;

    [Header("Menú Radial de Cargas de Dash (Shift)")]
    [SerializeField] private bool dashIndicatorOnCursor = false; // False = pegado al Mago, True = pegado al Mouse
    [SerializeField] private float dashRingRadius = 1.15f;
    [SerializeField] private float dashArcWidth = 0.14f;
    [SerializeField] private Color dashReadyColor = new Color(0.15f, 0.95f, 1f, 0.92f);     // Cian brillante (carga lista)
    [SerializeField] private Color dashChargingColor = new Color(0.2f, 0.7f, 1f, 0.65f);   // Cargando
    [SerializeField] private Color dashEmptySlotColor = new Color(1f, 1f, 1f, 0.16f);      // Casillero vacío

    [Header("Calidad")]
    [SerializeField] private int segments = 64;

    private PlayerMovement player;
    private Camera mainCamera;

    private Transform rangeRingTransform;
    private LineRenderer rangeLine;

    private Transform cursorRingTransform;
    private LineRenderer cursorLine;

    private Transform cooldownFillTransform;
    private LineRenderer cooldownFillLine;

    private readonly List<LineRenderer> dashBgSlots = new List<LineRenderer>();
    private readonly List<LineRenderer> dashFillArcs = new List<LineRenderer>();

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
        CreateRing("CursorCooldownArc", cooldownArcWidth, 0, cooldownArcColor, out cooldownFillTransform, out cooldownFillLine);

        UpdateRingGeometry(rangeLine, player.AttackRange);
        UpdateRingGeometry(cursorLine, player.AttackRadius);
        lastRange = player.AttackRange;
        lastRadius = player.AttackRadius;

        EnsureDashChargeArcs(player.MaxDashCharges);
    }

    private void LateUpdate()
    {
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

        rangeRingTransform.position = transform.position + Vector3.up * 0.05f;
        rangeRingTransform.Rotate(0f, 0f, rangeRotateSpeed * Time.deltaTime, Space.Self);

        Vector3 cursorWorldPos = transform.position;

        if (Mouse.current != null && mainCamera != null)
        {
            Vector2 mousePos = Mouse.current.position.ReadValue();
            Ray ray = mainCamera.ScreenPointToRay(mousePos);
            Plane groundPlane = new Plane(Vector3.up, transform.position);

            if (groundPlane.Raycast(ray, out float enter))
            {
                cursorWorldPos = ray.GetPoint(enter);
                cursorRingTransform.position = cursorWorldPos + Vector3.up * 0.06f;
                cursorRingTransform.Rotate(0f, 0f, cursorRotateSpeed * Time.deltaTime, Space.Self);

                float dist = Vector3.Distance(transform.position, cursorWorldPos);
                bool inRange = dist <= player.AttackRange;
                float cdProgress = player.CooldownProgress;

                Color borderColor = inRange ? inRangeColor : outOfRangeColor;
                if (cdProgress < 1f) borderColor.a *= 0.35f;
                cursorLine.startColor = borderColor;
                cursorLine.endColor = borderColor;

                UpdateCooldownRadialArc(cursorWorldPos, cdProgress, inRange);
            }
        }

        // Actualizar el menú radial de las 3 cargas de Dash (alrededor del Mago o del Mouse)
        Vector3 dashCenter = dashIndicatorOnCursor ? cursorWorldPos : transform.position;
        float radiusToUse = dashIndicatorOnCursor ? (player.AttackRadius + 0.32f) : dashRingRadius;
        UpdateDashChargesRadialUI(dashCenter + Vector3.up * 0.07f, radiusToUse);
    }

    private void EnsureDashChargeArcs(int maxCharges)
    {
        while (dashBgSlots.Count < maxCharges)
        {
            int idx = dashBgSlots.Count;
            CreateRing($"DashSlotBG_{idx}", dashArcWidth, 0, dashEmptySlotColor, out _, out LineRenderer bgLr);
            CreateRing($"DashSlotFill_{idx}", dashArcWidth, 0, dashReadyColor, out _, out LineRenderer fillLr);
            dashBgSlots.Add(bgLr);
            dashFillArcs.Add(fillLr);
        }
    }

    private void UpdateDashChargesRadialUI(Vector3 centerPos, float radius)
    {
        int maxCharges = player.MaxDashCharges;
        EnsureDashChargeArcs(maxCharges);

        float sliceAngleDeg = 360f / maxCharges;
        float gapDeg = 22f; // Separación limpia entre cada barrita de carga
        float maxArcDeg = sliceAngleDeg - gapDeg;

        for (int i = 0; i < maxCharges; i++)
        {
            float startDeg = i * sliceAngleDeg + gapDeg * 0.5f;

            // 1. Casillero de fondo (siempre muestra el slot completo)
            LineRenderer bg = dashBgSlots[i];
            bg.transform.position = centerPos;
            DrawArc(bg, radius, startDeg, maxArcDeg);

            // 2. Relleno de la carga
            LineRenderer fill = dashFillArcs[i];
            fill.transform.position = centerPos + Vector3.up * 0.005f;

            if (i < player.CurrentDashCharges)
            {
                // Carga llena y lista para usar
                fill.enabled = true;
                fill.startColor = dashReadyColor;
                fill.endColor = dashReadyColor;
                DrawArc(fill, radius, startDeg, maxArcDeg);
            }
            else if (i == player.CurrentDashCharges)
            {
                // Esta es la carga que se está llenando actualmente
                fill.enabled = true;
                fill.startColor = dashChargingColor;
                fill.endColor = dashChargingColor;
                DrawArc(fill, radius, startDeg, maxArcDeg * player.DashRechargeProgress);
            }
            else
            {
                // Carga en cola esperando que termine la anterior
                fill.enabled = false;
            }
        }
    }

    private void DrawArc(LineRenderer lr, float radius, float startAngleDeg, float sweepAngleDeg)
    {
        int steps = Mathf.Max(2, Mathf.RoundToInt(20f * (sweepAngleDeg / 100f)));
        lr.positionCount = steps + 1;

        for (int s = 0; s <= steps; s++)
        {
            float t = (float)s / steps;
            float rad = (startAngleDeg + t * sweepAngleDeg) * Mathf.Deg2Rad;
            lr.SetPosition(s, new Vector3(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius, 0f));
        }
    }

    private void UpdateCooldownRadialArc(Vector3 hitPoint, float progress, bool inRange)
    {
        if (progress >= 0.999f)
        {
            cooldownFillLine.enabled = false;
            return;
        }

        cooldownFillLine.enabled = true;
        cooldownFillTransform.position = hitPoint + Vector3.up * 0.065f;

        float arcRadius = player.AttackRadius * 0.78f;
        cooldownFillLine.startWidth = cooldownArcWidth;
        cooldownFillLine.endWidth = cooldownArcWidth;

        Color col = inRange ? cooldownArcColor : new Color(1f, 0.3f, 0.3f, 0.8f);
        cooldownFillLine.startColor = col;
        cooldownFillLine.endColor = col;

        int arcSteps = Mathf.Max(2, Mathf.RoundToInt(segments * progress));
        cooldownFillLine.positionCount = arcSteps + 1;

        for (int i = 0; i <= arcSteps; i++)
        {
            float t = (float)i / arcSteps;
            float angle = t * progress * Mathf.PI * 2f;
            cooldownFillLine.SetPosition(i, new Vector3(Mathf.Cos(angle) * arcRadius, Mathf.Sin(angle) * arcRadius, 0f));
        }
    }

    private void CreateRing(string objName, float width, int dashCount, Color color, out Transform ringTr, out LineRenderer lr)
    {
        GameObject obj = new GameObject(objName);
        ringTr = obj.transform;
        ringTr.rotation = Quaternion.Euler(90f, 0f, 0f);

        lr = obj.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.alignment = LineAlignment.TransformZ;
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
        else
        {
            mat.mainTexture = Texture2D.whiteTexture;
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

    private Texture2D CreateDashedTexture()
    {
        Texture2D tex = new Texture2D(16, 1, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Point;
        for (int x = 0; x < 16; x++)
            tex.SetPixel(x, 0, x < 9 ? Color.white : Color.clear);
        tex.Apply();
        return tex;
    }

    private void OnDestroy()
    {
        if (rangeRingTransform != null) Destroy(rangeRingTransform.gameObject);
        if (cursorRingTransform != null) Destroy(cursorRingTransform.gameObject);
        if (cooldownFillTransform != null) Destroy(cooldownFillTransform.gameObject);
        foreach (LineRenderer lr in dashBgSlots) if (lr != null) Destroy(lr.gameObject);
        foreach (LineRenderer lr in dashFillArcs) if (lr != null) Destroy(lr.gameObject);
    }
}