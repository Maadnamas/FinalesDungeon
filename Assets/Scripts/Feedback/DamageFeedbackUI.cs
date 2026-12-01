using UnityEngine;

[RequireComponent(typeof(Health))]
public class DamageFeedbackUI : MonoBehaviour
{
    [Header("Barra de Vida Flotante")]
    [SerializeField] private float heightOffset = 3.8f; // Altura local sobre el esqueleto
    [SerializeField] private float barWidth = 2.2f;
    [SerializeField] private float barHeight = 0.28f;
    [SerializeField] private Color barColor = new Color(1f, 0.25f, 0.25f, 0.95f);
    [SerializeField] private Color bgColor = new Color(0.1f, 0.1f, 0.1f, 0.85f);

    [Header("Números Flotantes (-25)")]
    [SerializeField] private Color damageTextColor = new Color(1f, 0.9f, 0.2f);
    [SerializeField] private float textFloatSpeed = 1.6f;
    [SerializeField] private float textDuration = 0.65f;

    private Health health;
    private Camera mainCam;
    private Transform barRoot;
    private Transform fillTransform;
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
        health.OnDamaged += SpawnDamagePopup;
        health.OnDied += HideBar;
    }

    private void OnDisable()
    {
        health.OnHealthChanged -= UpdateBar;
        health.OnDamaged -= SpawnDamagePopup;
        health.OnDied -= HideBar;
    }

    private void LateUpdate()
    {
        if (barRoot != null && barRoot.gameObject.activeSelf && mainCam != null)
        {
            barRoot.rotation = mainCam.transform.rotation;
        }
    }

    private void CreateHealthBar()
    {
        GameObject rootObj = new GameObject("FloatingHealthBar");
        barRoot = rootObj.transform;
        barRoot.SetParent(transform, false);
        barRoot.localPosition = new Vector3(0f, heightOffset, 0f);

        // Fondo oscuro
        GameObject bgObj = new GameObject("BG");
        bgObj.transform.SetParent(barRoot, false);
        bgObj.transform.localPosition = new Vector3(-barWidth * 0.5f, 0f, 0f);
        bgObj.transform.localScale = new Vector3(barWidth, barHeight, 1f);
        SpriteRenderer bgSr = bgObj.AddComponent<SpriteRenderer>();
        bgSr.sprite = whiteSprite;
        bgSr.color = bgColor;
        bgSr.sortingOrder = 50;

        // Relleno de vida
        GameObject fillObj = new GameObject("Fill");
        fillTransform = fillObj.transform;
        fillTransform.SetParent(barRoot, false);
        fillTransform.localPosition = new Vector3(-barWidth * 0.5f, 0f, 0f);
        fillTransform.localScale = new Vector3(barWidth, barHeight, 1f);
        SpriteRenderer fillSr = fillObj.AddComponent<SpriteRenderer>();
        fillSr.sprite = whiteSprite;
        fillSr.color = barColor;
        fillSr.sortingOrder = 51;

        barRoot.gameObject.SetActive(false);
    }

    private void UpdateBar(float current, float max)
    {
        if (barRoot == null) return;

        float pct = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        barRoot.gameObject.SetActive(pct < 0.999f && pct > 0f);
        fillTransform.localScale = new Vector3(barWidth * pct, barHeight, 1f);
    }

    private void HideBar()
    {
        if (barRoot != null)
            barRoot.gameObject.SetActive(false);
    }

    private void SpawnDamagePopup(float damage)
    {
        GameObject popupObj = new GameObject("DamagePopup");
        Vector3 randomOffset = new Vector3(Random.Range(-0.35f, 0.35f), 0f, Random.Range(-0.2f, 0.2f));
        popupObj.transform.position = transform.position + Vector3.up * (heightOffset * transform.localScale.y) + randomOffset;

        TextMesh tm = popupObj.AddComponent<TextMesh>();
        tm.text = "-" + Mathf.RoundToInt(damage).ToString();
        tm.characterSize = 0.14f;
        tm.fontSize = 48;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = damageTextColor;

        popupObj.AddComponent<FloatingPopupRunner>().Setup(tm, mainCam, textFloatSpeed, textDuration);
    }
}

// Se encarga de flotar y destruir el texto aunque el enemigo muera o desaparezca
public class FloatingPopupRunner : MonoBehaviour
{
    private TextMesh textMesh;
    private Camera cam;
    private float speed;
    private float duration;
    private float elapsed;
    private Color startColor;

    public void Setup(TextMesh tm, Camera mainCam, float floatSpeed, float lifeTime)
    {
        textMesh = tm;
        cam = mainCam;
        speed = floatSpeed;
        duration = lifeTime;
        startColor = tm.color;
    }

    private void Update()
    {
        if (textMesh == null) return;

        elapsed += Time.deltaTime;
        float t = elapsed / duration;

        if (cam != null)
            transform.rotation = cam.transform.rotation;

        transform.position += Vector3.up * (speed * Time.deltaTime);

        Color c = startColor;
        c.a = Mathf.Lerp(1f, 0f, t * t);
        textMesh.color = c;

        if (elapsed >= duration)
            Destroy(gameObject);
    }
}