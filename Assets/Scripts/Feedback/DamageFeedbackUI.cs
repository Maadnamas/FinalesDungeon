using UnityEngine;

[RequireComponent(typeof(Health))]
public class DamageFeedbackUI : MonoBehaviour
{
    [Header("Barra de Vida + Ghost Bar Blanca")]
    [SerializeField] private float heightOffset = 3.8f;
    [SerializeField] private float barWidth = 2.2f;
    [SerializeField] private float barHeight = 0.3f;
    [SerializeField] private Color barColor = new Color(1f, 0.2f, 0.2f, 0.95f);
    [SerializeField] private Color ghostColor = new Color(1f, 1f, 1f, 0.95f);
    [SerializeField] private Color bgColor = new Color(0.08f, 0.08f, 0.08f, 0.9f);
    [SerializeField] private float ghostDelay = 0.22f;
    [SerializeField] private float ghostDrainSpeed = 2.5f;

    [Header("Números Flotantes")]
    [SerializeField] private Color normalTextColor = new Color(1f, 0.92f, 0.2f);
    [SerializeField] private Color critTextColor = new Color(1f, 0.35f, 0.1f);
    [SerializeField] private float textFloatSpeed = 1.8f;
    [SerializeField] private float textDuration = 0.65f;

    private Health health;
    private Camera mainCam;
    private Transform barRoot;
    private Transform fillTransform;
    private Transform ghostTransform;

    private float targetPct = 1f;
    private float ghostPct = 1f;
    private float ghostDelayTimer;
    private float barPunchScale = 1f;

    private static Sprite whiteSprite;

    private void Awake()
    {
        health = GetComponent<Health>();
        mainCam = Camera.main;

        if (whiteSprite == null)
        {
            Texture2D tex = Texture2D.whiteTexture;
            whiteSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0f, 0.5f), tex.width);
        }

        CreateHealthBar();
    }

    private void OnEnable()
    {
        health.OnHealthChanged += UpdateBar;
        health.OnDamagedDetailed += SpawnDamagePopup;
        health.OnDied += HideBar;
    }

    private void OnDisable()
    {
        health.OnHealthChanged -= UpdateBar;
        health.OnDamagedDetailed -= SpawnDamagePopup;
        health.OnDied -= HideBar;
    }

    private void LateUpdate()
    {
        if (barRoot == null || !barRoot.gameObject.activeSelf) return;

        if (mainCam != null)
            barRoot.rotation = mainCam.transform.rotation;

        barPunchScale = Mathf.Lerp(barPunchScale, 1f, 15f * Time.deltaTime);
        barRoot.localScale = Vector3.one * barPunchScale;

        if (ghostDelayTimer > 0f)
        {
            ghostDelayTimer -= Time.deltaTime;
        }
        else if (ghostPct > targetPct)
        {
            ghostPct = Mathf.MoveTowards(ghostPct, targetPct, ghostDrainSpeed * Time.deltaTime);
            ghostTransform.localScale = new Vector3(barWidth * ghostPct, barHeight, 1f);
        }
    }

    private void CreateHealthBar()
    {
        Transform oldBar = transform.Find("FloatingHealthBar");
        if (oldBar != null) Destroy(oldBar.gameObject);

        GameObject rootObj = new GameObject("FloatingHealthBar");
        barRoot = rootObj.transform;
        barRoot.SetParent(transform, false);
        barRoot.localPosition = new Vector3(0f, heightOffset, 0f);

        CreateBarLayer("BG", bgColor, 50);
        ghostTransform = CreateBarLayer("GhostFill", ghostColor, 51);
        fillTransform = CreateBarLayer("Fill", barColor, 52);

        barRoot.gameObject.SetActive(false);
    }

    private Transform CreateBarLayer(string layerName, Color color, int sortingOrder)
    {
        GameObject obj = new GameObject(layerName);
        obj.transform.SetParent(barRoot, false);
        obj.transform.localPosition = new Vector3(-barWidth * 0.5f, 0f, 0f);
        obj.transform.localScale = new Vector3(barWidth, barHeight, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = whiteSprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        return obj.transform;
    }

    private void UpdateBar(float current, float max)
    {
        if (barRoot == null) return;

        float newPct = max > 0f ? Mathf.Clamp01(current / max) : 0f;

        if (newPct > targetPct)
        {
            ghostPct = newPct;
            ghostTransform.localScale = new Vector3(barWidth * ghostPct, barHeight, 1f);
        }
        else if (newPct < targetPct)
        {
            ghostDelayTimer = ghostDelay;
            barPunchScale = 1.25f;
        }

        targetPct = newPct;
        fillTransform.localScale = new Vector3(barWidth * targetPct, barHeight, 1f);
        barRoot.gameObject.SetActive(targetPct < 0.999f && targetPct > 0f);
    }

    private void HideBar()
    {
        if (barRoot != null)
            barRoot.gameObject.SetActive(false);
    }

    private void SpawnDamagePopup(float damage, bool isCrit)
    {
        GameObject popupObj = new GameObject("DamagePopup");
        Vector3 randomOffset = new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.2f, 0.2f));
        popupObj.transform.position = transform.position + Vector3.up * (heightOffset * transform.localScale.y) + randomOffset;

        TextMesh tm = popupObj.AddComponent<TextMesh>();
        int rounded = Mathf.RoundToInt(damage);
        tm.text = isCrit ? $"CRIT! -{rounded}" : $"-{rounded}";
        tm.characterSize = isCrit ? 0.18f : 0.14f;
        tm.fontSize = 48;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = isCrit ? critTextColor : normalTextColor;

        popupObj.AddComponent<FloatingPopupRunner>().Setup(tm, mainCam, textFloatSpeed, textDuration, isCrit ? 2.1f : 1.65f);
    }
}

public class FloatingPopupRunner : MonoBehaviour
{
    private TextMesh textMesh;
    private Camera cam;
    private float speed;
    private float duration;
    private float elapsed;
    private Color startColor;

    public void Setup(TextMesh tm, Camera mainCam, float floatSpeed, float lifeTime, float popScale = 1.65f)
    {
        textMesh = tm;
        cam = mainCam;
        speed = floatSpeed;
        duration = lifeTime;
        startColor = tm.color;
        transform.localScale = Vector3.one * popScale;
    }

    private void Update()
    {
        if (textMesh == null) return;

        elapsed += Time.deltaTime;
        float t = elapsed / duration;

        if (cam != null)
            transform.rotation = cam.transform.rotation;

        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one, 18f * Time.deltaTime);
        transform.position += Vector3.up * (speed * (1f - t * 0.5f) * Time.deltaTime);

        Color c = startColor;
        c.a = Mathf.Lerp(1f, 0f, t * t);
        textMesh.color = c;

        if (elapsed >= duration)
            Destroy(gameObject);
    }
}