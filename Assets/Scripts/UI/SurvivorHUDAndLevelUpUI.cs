using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(PlayerMovement), typeof(PlayerExperience), typeof(Health))]
public class SurvivorHUDAndLevelUpUI : MonoBehaviour
{
    [SerializeField] private float antiMissclickDelay = 0.45f;

    private struct UpgradeOption
    {
        public string title;
        public Func<string> getDescription; // Calcula el texto en vivo con tus stats actuales
        public Color accentColor;
        public Action applyAction;
    }

    private PlayerMovement playerMovement;
    private PlayerExperience playerXp;
    private Health playerHealth;
    private PlayerStats playerStats;
    private OrbitingBibleWeapon bibleWeapon;
    private TerraprismaWeapon terraprismaWeapon;
    private FireballWeapon fireballWeapon;

    private Image xpFillImage;
    private Text levelText;
    private Text timerText;
    private Text bannerAnnouncementText;
    private Image hpFillImage;
    private Text hpText;
    private Text statsSummaryText;

    private GameObject levelUpPanel;
    private Text headerText;
    private readonly RectTransform[] cardRects = new RectTransform[3];
    private readonly Image[] cardBorders = new Image[3];
    private readonly Text[] cardTitles = new Text[3];
    private readonly Text[] cardDescs = new Text[3];
    private readonly UpgradeOption[] currentChoices = new UpgradeOption[3];

    private GameObject gameOverPanel;
    private RectTransform gameOverCardRect;
    private RectTransform retryButtonRect;
    private Text gameOverStatsText;
    private bool isGameOver;
    private float gameOverGraceTimer;

    private List<UpgradeOption> allUpgrades;
    private bool isChoosingUpgrade;
    private int pendingLevelUps;
    private float graceTimer;
    private Coroutine bannerRoutine;
    private Font uiFont;

    private void Awake()
    {
        Time.timeScale = 1f;

        playerMovement = GetComponent<PlayerMovement>();
        playerXp = GetComponent<PlayerExperience>();
        playerHealth = GetComponent<Health>();

        playerStats = GetComponent<PlayerStats>() ?? gameObject.AddComponent<PlayerStats>();
        bibleWeapon = GetComponent<OrbitingBibleWeapon>() ?? gameObject.AddComponent<OrbitingBibleWeapon>();
        terraprismaWeapon = GetComponent<TerraprismaWeapon>() ?? gameObject.AddComponent<TerraprismaWeapon>();
        fireballWeapon = GetComponent<FireballWeapon>() ?? gameObject.AddComponent<FireballWeapon>();

        if (FindFirstObjectByType<SurvivalDirector>() == null)
        {
            new GameObject("SurvivalDirector").AddComponent<SurvivalDirector>();
        }

        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        BuildUpgradesCatalog();
        BuildCanvasUI();
    }

    private void OnEnable()
    {
        playerXp.OnXpChanged += UpdateXpUI;
        playerXp.OnLevelUp += HandleLevelUp;
        playerHealth.OnHealthChanged += UpdateHpUI;
        playerHealth.OnDied += HandlePlayerDied;
        SurvivalDirector.OnSecondTick += UpdateClockUI;
        SurvivalDirector.OnBannerAnnouncement += ShowBannerAnnouncement;
    }

    private void OnDisable()
    {
        playerXp.OnXpChanged -= UpdateXpUI;
        playerXp.OnLevelUp -= HandleLevelUp;
        playerHealth.OnHealthChanged -= UpdateHpUI;
        playerHealth.OnDied -= HandlePlayerDied;
        SurvivalDirector.OnSecondTick -= UpdateClockUI;
        SurvivalDirector.OnBannerAnnouncement -= ShowBannerAnnouncement;
    }

    private void Start()
    {
        UpdateXpUI(playerXp.CurrentXp, playerXp.XpToNextLevel, playerXp.CurrentLevel);
        UpdateHpUI(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        RefreshStatsSummary();
    }

    private void Update()
    {
        if (isGameOver)
        {
            UpdateGameOverInput();
            return;
        }

        if (!isChoosingUpgrade) return;

        if (Time.timeScale != 0f) Time.timeScale = 0f;

        if (graceTimer > 0f)
        {
            graceTimer -= Time.unscaledDeltaTime;
            float t = 1f - Mathf.Clamp01(graceTimer / antiMissclickDelay);
            for (int i = 0; i < 3; i++)
                cardRects[i].localScale = Vector3.one * Mathf.Lerp(0.75f, 1f, t);

            if (graceTimer <= 0f)
                headerText.text = "SUBISTE DE NIVEL - ELEGI UNA MEJORA (Click o Teclas 1-2-3)";

            return;
        }

        if (Keyboard.current != null)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame) { SelectCard(0); return; }
            if (Keyboard.current.digit2Key.wasPressedThisFrame) { SelectCard(1); return; }
            if (Keyboard.current.digit3Key.wasPressedThisFrame) { SelectCard(2); return; }
        }

        if (Mouse.current != null)
        {
            Vector2 mousePos = Mouse.current.position.ReadValue();
            for (int i = 0; i < 3; i++)
            {
                bool hovered = RectTransformUtility.RectangleContainsScreenPoint(cardRects[i], mousePos, null);
                float targetScale = hovered ? 1.07f : 1f;
                cardRects[i].localScale = Vector3.Lerp(cardRects[i].localScale, Vector3.one * targetScale, 15f * Time.unscaledDeltaTime);

                if (hovered && Mouse.current.leftButton.wasPressedThisFrame)
                {
                    SelectCard(i);
                    return;
                }
            }
        }
    }

    private void HandlePlayerDied()
    {
        isChoosingUpgrade = false;
        levelUpPanel.SetActive(false);
        StartCoroutine(GameOverSequenceRoutine());
    }

    private IEnumerator GameOverSequenceRoutine()
    {
        yield return new WaitForSecondsRealtime(1.7f);

        isGameOver = true;
        gameOverGraceTimer = 0.5f;
        Time.timeScale = 0f;

        int secs = SurvivalDirector.Instance != null ? SurvivalDirector.Instance.ElapsedSeconds : 0;
        string timeStr = $"{secs / 60:00}:{secs % 60:00}";

        gameOverStatsText.text =
            $"TIEMPO SOBREVIVIDO:  <color=#4DFFAA>{timeStr}</color>\n" +
            $"NIVEL ALCANZADO:  <color=#FFE04D>NIVEL {playerXp.CurrentLevel}</color>\n\n" +
            $"--- TU BUILD FINAL ---\n" +
            $"Dano de Click: {Mathf.RoundToInt(playerStats.ClickDamageMultiplier * 100)}%   |   Dano Hechizos: {Mathf.RoundToInt(playerStats.SpellDamageMultiplier * 100)}%\n" +
            $"Critico: {Mathf.RoundToInt(playerStats.CritChance * 100)}% (x{playerStats.CritMultiplier:F1})   |   Armadura: {Mathf.RoundToInt(playerHealth.Armor)}\n" +
            $"Orbes: {bibleWeapon.OrbCount}   |   Espadas: {terraprismaWeapon.SwordCount}   |   Fireball Nv: {fireballWeapon.WeaponLevel}\n" +
            $"Cargas de Dash: {playerMovement.MaxDashCharges}";

        gameOverCardRect.localScale = Vector3.one * 0.7f;
        gameOverPanel.SetActive(true);
    }

    private void UpdateGameOverInput()
    {
        if (Time.timeScale != 0f) Time.timeScale = 0f;

        gameOverCardRect.localScale = Vector3.Lerp(gameOverCardRect.localScale, Vector3.one, 12f * Time.unscaledDeltaTime);

        if (gameOverGraceTimer > 0f)
        {
            gameOverGraceTimer -= Time.unscaledDeltaTime;
            return;
        }

        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            RestartRun();
            return;
        }

        if (Mouse.current != null)
        {
            Vector2 mousePos = Mouse.current.position.ReadValue();
            bool hovered = RectTransformUtility.RectangleContainsScreenPoint(retryButtonRect, mousePos, null);
            float targetScale = hovered ? 1.08f : 1f;
            retryButtonRect.localScale = Vector3.Lerp(retryButtonRect.localScale, Vector3.one * targetScale, 15f * Time.unscaledDeltaTime);

            if (hovered && Mouse.current.leftButton.wasPressedThisFrame)
            {
                RestartRun();
            }
        }
    }

    private void RestartRun()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void UpdateClockUI(int totalSeconds)
    {
        if (timerText == null) return;
        timerText.text = $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }

    private void ShowBannerAnnouncement(string message, Color color)
    {
        if (bannerAnnouncementText == null) return;
        if (bannerRoutine != null) StopCoroutine(bannerRoutine);
        bannerRoutine = StartCoroutine(BannerRoutine(message, color));
    }

    private IEnumerator BannerRoutine(string message, Color color)
    {
        bannerAnnouncementText.gameObject.SetActive(true);
        bannerAnnouncementText.text = message;
        bannerAnnouncementText.color = color;
        bannerAnnouncementText.transform.localScale = Vector3.one * 1.45f;

        float elapsed = 0f;
        float duration = 3.5f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            bannerAnnouncementText.transform.localScale = Vector3.Lerp(bannerAnnouncementText.transform.localScale, Vector3.one, 12f * Time.deltaTime);

            if (elapsed > duration - 0.8f)
            {
                Color c = color;
                c.a = Mathf.Clamp01((duration - elapsed) / 0.8f);
                bannerAnnouncementText.color = c;
            }
            yield return null;
        }

        bannerAnnouncementText.gameObject.SetActive(false);
    }

    private void BuildUpgradesCatalog()
    {
        allUpgrades = new List<UpgradeOption>
        {
            new UpgradeOption
            {
                title = "PIROCLASTO COLOSAL",
                accentColor = new Color(1f, 0.45f, 0.1f),
                getDescription = () => fireballWeapon.WeaponLevel == 0
                    ? "[NUEVO HECHIZO]\nCae un Meteorito del cielo sobre\nel grupo mas grande (120 Dano)."
                    : $"[MEJORA NV {fireballWeapon.WeaponLevel} -> {fireballWeapon.WeaponLevel + 1}]\n+45 Dano Base de impacto\n+0.45m Radio de explosion\n-14% Cooldown de caida",
                applyAction = () => fireballWeapon.UpgradeFireball()
            },
            new UpgradeOption
            {
                title = "ESPADA ASTRAL",
                accentColor = new Color(0.3f, 0.95f, 1f),
                getDescription = () => terraprismaWeapon.SwordCount == 0
                    ? "[NUEVO HECHIZO]\nInvoca 1 Espada Terraprisma que\ncaza enemigos y hace Slashes."
                    : $"[ESPADAS: {terraprismaWeapon.SwordCount} -> {terraprismaWeapon.SwordCount + 1}]\n+1 Espada Terraprisma autonoma\n+4 Dano Base en todos los Slashes",
                applyAction = () => terraprismaWeapon.AddSwordUpgrade()
            },
            new UpgradeOption
            {
                title = "ORBES ARCANOS",
                accentColor = new Color(1f, 0.55f, 0.2f),
                getDescription = () => bibleWeapon.OrbCount == 0
                    ? "[NUEVO HECHIZO]\nInvoca 1 Orbe de fuego que\ngira permanente a tu alrededor."
                    : $"[ORBES: {bibleWeapon.OrbCount} -> {bibleWeapon.OrbCount + 1}]\n+1 Orbe de fuego al anillo\n+5 Dano Base y +20 Vel. de giro",
                applyAction = () => bibleWeapon.AddOrbUpgrade()
            },
            new UpgradeOption
            {
                title = "TORMENTA ENCADENADA",
                accentColor = new Color(0.3f, 1f, 0.55f),
                getDescription = () => playerMovement.ExtraMiniLightnings == 0
                    ? "[MEJORA DE CLICK]\nTu rayo principal dispara +2\nMini-Rayos extra alrededor."
                    : $"[MINI-RAYOS: {playerMovement.ExtraMiniLightnings} -> {playerMovement.ExtraMiniLightnings + 2}]\n+2 Mini-Rayos adicionales por Click\n(55% del dano principal cada uno)",
                applyAction = () => playerMovement.AddMiniLightnings(2)
            },
            new UpgradeOption
            {
                title = "IMPULSO ASTRAL",
                accentColor = new Color(0.15f, 0.95f, 1f),
                getDescription = () =>
                    $"[CARGAS DASH: {playerMovement.MaxDashCharges} -> {Mathf.Min(6, playerMovement.MaxDashCharges + 1)}]\n" +
                    "+1 Carga maxima de Dash (Shift)\n-18% Tiempo de recarga por carga",
                applyAction = () => playerMovement.UpgradeDash()
            },
            new UpgradeOption
            {
                title = "PODER DE CLICK",
                accentColor = new Color(1f, 0.85f, 0.2f),
                getDescription = () =>
                {
                    int cur = Mathf.RoundToInt(playerStats.ClickDamageMultiplier * 100);
                    int next = Mathf.RoundToInt(playerStats.ClickDamageMultiplier * 1.35f * 100);
                    return $"[DANO CLICK: {cur}% -> {next}%]\n+35% Dano en tu rayo principal\ny en los Mini-Rayos de click.";
                },
                applyAction = () => playerStats.UpgradeClickDamage(1.35f)
            },
            new UpgradeOption
            {
                title = "MAESTRIA EN HECHIZOS",
                accentColor = new Color(0.8f, 0.4f, 1f),
                getDescription = () =>
                {
                    int cur = Mathf.RoundToInt(playerStats.SpellDamageMultiplier * 100);
                    int next = Mathf.RoundToInt(playerStats.SpellDamageMultiplier * 1.4f * 100);
                    return $"[DANO HECHIZOS: {cur}% -> {next}%]\n+40% Dano para Orbes, Espadas\ny Piroclasto Colosal.";
                },
                applyAction = () => playerStats.UpgradeSpellDamage(1.4f)
            },
            new UpgradeOption
            {
                title = "IMPACTO CRITICO",
                accentColor = new Color(1f, 0.35f, 0.2f),
                getDescription = () =>
                {
                    int curC = Mathf.RoundToInt(playerStats.CritChance * 100);
                    int nextC = Mathf.Min(100, curC + 12);
                    return $"[CRITICO: {curC}% -> {nextC}%]\n+12% Probabilidad de Critico\nMultiplicador: x{playerStats.CritMultiplier:F2} -> x{playerStats.CritMultiplier + 0.25f:F2}";
                },
                applyAction = () => { playerStats.UpgradeCritChance(0.12f); playerStats.UpgradeCritDamage(0.25f); }
            },
            new UpgradeOption
            {
                title = "EXPANSION RUNICA",
                accentColor = new Color(0.2f, 1f, 0.7f),
                getDescription = () =>
                    $"[RADIO IMPACTO: {playerMovement.AttackRadius:F1}m -> {playerMovement.AttackRadius * 1.25f:F1}m]\n" +
                    "+25% Tamano del circulo verde\nde tu ataque con el Mouse.",
                applyAction = () => playerMovement.UpgradeRadius(1.25f)
            },
            new UpgradeOption
            {
                title = "ALCANCE ARCANO",
                accentColor = new Color(0.85f, 0.9f, 1f),
                getDescription = () =>
                    $"[RANGO MAXIMO: {playerMovement.AttackRange:F1}m -> {playerMovement.AttackRange * 1.22f:F1}m]\n" +
                    "+22% Distancia maxima de casteo\n(Circulo blanco punteado).",
                applyAction = () => playerMovement.UpgradeRange(1.22f)
            },
            new UpgradeOption
            {
                title = "MENTE RAPIDA",
                accentColor = new Color(0.6f, 0.5f, 1f),
                getDescription = () =>
                    "[RECARGA DE CLICK]\n-20% Cooldown entre ataques\ncon el boton izquierdo del Mouse.",
                applyAction = () => playerMovement.UpgradeCooldown(0.8f)
            },
            new UpgradeOption
            {
                title = "CORAZA Y SANGRE",
                accentColor = new Color(0.4f, 1f, 0.4f),
                getDescription = () =>
                    $"[ARMADURA: {Mathf.RoundToInt(playerHealth.Armor)} -> {Mathf.RoundToInt(playerHealth.Armor + 25)}]\n" +
                    $"Regeneracion: +{playerHealth.HealthRegen:F1}/s -> +{playerHealth.HealthRegen + 2.5f:F1}/s",
                applyAction = () => { playerHealth.UpgradeArmor(25f); playerHealth.UpgradeRegen(2.5f); }
            },
            new UpgradeOption
            {
                title = "VITALIDAD Y PASO",
                accentColor = new Color(1f, 0.4f, 0.6f),
                getDescription = () =>
                    $"[VIDA MAX: {Mathf.RoundToInt(playerHealth.MaxHealth)} -> {Mathf.RoundToInt(playerHealth.MaxHealth + 30)}]\n" +
                    "Cura +30 de Vida al instante\ny +15% Velocidad de movimiento.",
                applyAction = () => { playerHealth.UpgradeMaxHealth(30f); playerMovement.UpgradeMoveSpeed(1.15f); }
            }
        };
    }

    private void HandleLevelUp(int newLevel)
    {
        if (isGameOver) return;
        pendingLevelUps++;
        if (!isChoosingUpgrade)
            ShowNextLevelUpCards();
    }

    private void ShowNextLevelUpCards()
    {
        isChoosingUpgrade = true;
        graceTimer = antiMissclickDelay;
        Time.timeScale = 0f;
        levelUpPanel.SetActive(true);
        headerText.text = "SUBISTE DE NIVEL (Preparando cartas...)";

        List<UpgradeOption> pool = new List<UpgradeOption>(allUpgrades);
        for (int i = 0; i < 3; i++)
        {
            int idx = UnityEngine.Random.Range(0, pool.Count);
            currentChoices[i] = pool[idx];
            pool.RemoveAt(idx);

            cardTitles[i].text = $"[{i + 1}] {currentChoices[i].title}";
            cardTitles[i].color = currentChoices[i].accentColor;
            cardDescs[i].text = currentChoices[i].getDescription();
            cardBorders[i].color = currentChoices[i].accentColor;
            cardRects[i].localScale = Vector3.one * 0.75f;
        }
    }

    private void SelectCard(int index)
    {
        currentChoices[index].applyAction?.Invoke();
        RefreshStatsSummary();
        pendingLevelUps--;

        if (pendingLevelUps > 0)
        {
            ShowNextLevelUpCards();
        }
        else
        {
            isChoosingUpgrade = false;
            levelUpPanel.SetActive(false);
            Time.timeScale = 1f;
        }
    }

    private void RefreshStatsSummary()
    {
        if (statsSummaryText == null) return;
        statsSummaryText.text =
            $"Click Dmg: {Mathf.RoundToInt(playerStats.ClickDamageMultiplier * 100)}%  |  " +
            $"Hechizos Dmg: {Mathf.RoundToInt(playerStats.SpellDamageMultiplier * 100)}%  |  " +
            $"Critico: {Mathf.RoundToInt(playerStats.CritChance * 100)}% (x{playerStats.CritMultiplier:F1})  |  " +
            $"Armadura: {Mathf.RoundToInt(playerHealth.Armor)}  |  " +
            $"Regen: +{playerHealth.HealthRegen:F1}/s  |  " +
            $"Orbes: {bibleWeapon.OrbCount}  |  Espadas: {terraprismaWeapon.SwordCount}  |  Fireball: {fireballWeapon.WeaponLevel}  |  Dash: {playerMovement.MaxDashCharges}";
    }

    private void UpdateXpUI(float current, float req, int level)
    {
        if (xpFillImage != null)
            xpFillImage.fillAmount = req > 0f ? Mathf.Clamp01(current / req) : 0f;
        if (levelText != null)
            levelText.text = $"NIVEL {level}";
    }

    private void UpdateHpUI(float current, float max)
    {
        if (hpFillImage != null)
            hpFillImage.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (hpText != null)
            hpText.text = $"VIDA: {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
    }

    private void BuildCanvasUI()
    {
        GameObject canvasObj = new GameObject("SurvivorHUD_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        Sprite whiteSpr = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));

        // 1. Barra de XP
        Image xpBg = CreateImage("XP_BG", canvasObj.transform, whiteSpr, new Color(0.08f, 0.08f, 0.12f, 0.9f));
        SetRect(xpBg.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -18f), new Vector2(0f, 36f));

        xpFillImage = CreateImage("XP_Fill", xpBg.transform, whiteSpr, new Color(0.2f, 0.95f, 0.7f, 1f));
        xpFillImage.type = Image.Type.Filled;
        xpFillImage.fillMethod = Image.FillMethod.Horizontal;
        SetRect(xpFillImage.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        levelText = CreateText("LevelText", xpBg.transform, "NIVEL 1", 24, Color.white);
        SetRect(levelText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        statsSummaryText = CreateText("StatsSummary", canvasObj.transform, "", 18, new Color(0.85f, 0.92f, 1f, 0.9f));
        SetRect(statsSummaryText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -52f), new Vector2(0f, 28f));

        timerText = CreateText("TimerText", canvasObj.transform, "00:00", 38, Color.white);
        SetRect(timerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -95f), new Vector2(260f, 50f));

        bannerAnnouncementText = CreateText("BannerAnnouncement", canvasObj.transform, "", 40, Color.yellow);
        SetRect(bannerAnnouncementText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -165f), new Vector2(1400f, 70f));
        bannerAnnouncementText.gameObject.SetActive(false);

        // 2. Barra de Vida
        Image hpBg = CreateImage("HP_BG", canvasObj.transform, whiteSpr, new Color(0.1f, 0.08f, 0.08f, 0.9f));
        SetRect(hpBg.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(210f, 50f), new Vector2(340f, 34f));

        hpFillImage = CreateImage("HP_Fill", hpBg.transform, whiteSpr, new Color(0.9f, 0.2f, 0.25f, 1f));
        hpFillImage.type = Image.Type.Filled;
        hpFillImage.fillMethod = Image.FillMethod.Horizontal;
        SetRect(hpFillImage.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        hpText = CreateText("HPText", hpBg.transform, "VIDA: 100 / 100", 20, Color.white);
        SetRect(hpText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // 3. Panel de Level Up
        Image overlay = CreateImage("LevelUpOverlay", canvasObj.transform, whiteSpr, new Color(0.03f, 0.04f, 0.08f, 0.84f));
        SetRect(overlay.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        levelUpPanel = overlay.gameObject;

        headerText = CreateText("Header", overlay.transform, "SUBISTE DE NIVEL", 36, new Color(1f, 0.9f, 0.3f));
        SetRect(headerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 260f), new Vector2(1300f, 70f));

        float[] xOffsets = { -420f, 0f, 420f };
        for (int i = 0; i < 3; i++)
        {
            Image border = CreateImage($"CardBorder_{i}", overlay.transform, whiteSpr, Color.cyan);
            SetRect(border.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(xOffsets[i], -20f), new Vector2(370f, 430f));
            cardRects[i] = border.rectTransform;
            cardBorders[i] = border;

            Image cardBg = CreateImage("CardBG", border.transform, whiteSpr, new Color(0.11f, 0.13f, 0.19f, 1f));
            SetRect(cardBg.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-10f, -10f));

            cardTitles[i] = CreateText("Title", cardBg.transform, "MEJORA", 27, Color.white);
            SetRect(cardTitles[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -65f), new Vector2(330f, 80f));

            cardDescs[i] = CreateText("Desc", cardBg.transform, "Descripcion", 22, new Color(0.85f, 0.88f, 0.92f));
            SetRect(cardDescs[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(320f, 220f));
        }
        levelUpPanel.SetActive(false);

        // 4. Panel de Game Over
        Image goOverlay = CreateImage("GameOverOverlay", canvasObj.transform, whiteSpr, new Color(0.05f, 0.02f, 0.03f, 0.88f));
        SetRect(goOverlay.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        gameOverPanel = goOverlay.gameObject;

        Image goBorder = CreateImage("GameOverCardBorder", goOverlay.transform, whiteSpr, new Color(1f, 0.25f, 0.3f, 1f));
        SetRect(goBorder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 560f));
        gameOverCardRect = goBorder.rectTransform;

        Image goCardBg = CreateImage("GameOverCardBG", goBorder.transform, whiteSpr, new Color(0.11f, 0.10f, 0.15f, 1f));
        SetRect(goCardBg.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -12f));

        Text goTitle = CreateText("GOTitle", goCardBg.transform, "HAS CAIDO EN COMBATE", 42, new Color(1f, 0.3f, 0.35f));
        SetRect(goTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -65f), new Vector2(700f, 70f));

        gameOverStatsText = CreateText("GOStats", goCardBg.transform, "", 24, new Color(0.9f, 0.92f, 0.96f));
        gameOverStatsText.supportRichText = true;
        SetRect(gameOverStatsText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 15f), new Vector2(680f, 260f));

        Image retryBorder = CreateImage("RetryBtnBorder", goCardBg.transform, whiteSpr, new Color(0.2f, 0.95f, 0.65f, 1f));
        SetRect(retryBorder.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 75f), new Vector2(440f, 78f));
        retryButtonRect = retryBorder.rectTransform;

        Image retryBg = CreateImage("RetryBtnBG", retryBorder.transform, whiteSpr, new Color(0.12f, 0.22f, 0.20f, 1f));
        SetRect(retryBg.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8f, -8f));

        Text retryTxt = CreateText("RetryTxt", retryBg.transform, "[CLICK o TECLA R]  VOLVER A JUGAR", 25, new Color(0.3f, 1f, 0.75f));
        SetRect(retryTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        gameOverPanel.SetActive(false);
    }

    private Image CreateImage(string name, Transform parent, Sprite spr, Color color)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        Image img = obj.AddComponent<Image>();
        img.sprite = spr;
        img.color = color;
        return img;
    }

    private Text CreateText(string name, Transform parent, string content, int size, Color color)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        Text t = obj.AddComponent<Text>();
        t.font = uiFont;
        t.text = content;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        return t;
    }

    private void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
    }
}