using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    private static readonly List<EnemySpawner> activeSpawners = new List<EnemySpawner>();

    [Header("Activación por Evento de Tiempo y Velocidad Progresiva")]
    [SerializeField] private SkeletonEnemy skeletonPrefab;
    [SerializeField] private int activateAtSecond = 0;       // Poné 0 en el 1°, 25 en el 2°, 55 en el 3°
    [SerializeField] private float baseSpawnInterval = 2.8f; // Velocidad inicial
    [SerializeField] private float minSpawnInterval = 0.45f; // Velocidad máxima cuando avanza la partida
    [SerializeField] private int baseMaxAliveEnemies = 12;

    [Header("Geometría de la Zona de Peligro")]
    [SerializeField] private float minSpawnRadius = 2f;
    [SerializeField] private float maxSpawnRadius = 9f;
    [SerializeField] private float minDistanceFromPlayer = 4.5f;

    [Header("Telegraph (Marca previa) y Portal")]
    [SerializeField] private bool showDangerZone = true;
    [SerializeField] private float telegraphDuration = 1.05f;
    [SerializeField] private GameObject portalVfxPrefab;
    [SerializeField] private float portalHeightOffset = 0.9f;
    [SerializeField] private Shader lineShader;

    [Header("Variantes Base (Escala base 0.5)")]
    [SerializeField]
    private EnemyVariant[] variants = new EnemyVariant[]
    {
        new EnemyVariant
        {
            variantName = "Normal",
            tintColor = Color.white,
            scale = 0.5f,
            maxHealth = 50f,
            moveSpeed = 3.2f,
            damage = 10f,
            useWalkAnim = false
        },
        new EnemyVariant
        {
            variantName = "Rapido",
            tintColor = new Color(0.4f, 1f, 0.45f),
            scale = 0.425f,
            maxHealth = 25f,
            moveSpeed = 5f,
            damage = 8f,
            useWalkAnim = false
        },
        new EnemyVariant
        {
            variantName = "Tanque",
            tintColor = new Color(1f, 0.35f, 0.35f),
            scale = 0.675f,
            maxHealth = 120f,
            moveSpeed = 2.1f,
            damage = 22f,
            useWalkAnim = true
        }
    };

    private readonly List<SkeletonEnemy> aliveEnemies = new List<SkeletonEnemy>();
    private Transform playerTransform;
    private LineRenderer dangerZoneLine;
    private Texture2D dashedTex;

    private float timer;
    private float currentSpawnInterval;
    private float currentDifficulty = 1f;
    private int currentMaxAlive;
    private bool isActive;
    private int pendingSpawns;

    public static EnemySpawner GetRandomActiveSpawner()
    {
        if (activeSpawners.Count == 0) return null;
        return activeSpawners[Random.Range(0, activeSpawners.Count)];
    }

    private void Awake()
    {
        if (lineShader == null)
            lineShader = Shader.Find("Custom/AlwaysOnTopLine") ?? Shader.Find("Sprites/Default");

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null) playerTransform = player.transform;

        dashedTex = CreateDashedTexture();
        currentSpawnInterval = baseSpawnInterval;
        currentMaxAlive = baseMaxAliveEnemies;
    }

    private void OnEnable()
    {
        SurvivalDirector.OnSecondTick += HandleSecondTick;
        SurvivalDirector.OnDifficultyChanged += HandleDifficultyChanged;
    }

    private void OnDisable()
    {
        SurvivalDirector.OnSecondTick -= HandleSecondTick;
        SurvivalDirector.OnDifficultyChanged -= HandleDifficultyChanged;
        activeSpawners.Remove(this);
    }

    private void Start()
    {
        if (activateAtSecond <= 0)
            ActivateSpawner();
    }

    private void HandleSecondTick(int currentSecond)
    {
        if (!isActive && currentSecond >= activateAtSecond)
        {
            ActivateSpawner();
            SurvivalDirector.OnSecondTick -= HandleSecondTick;
        }
    }

    private void HandleDifficultyChanged(float difficultyMult)
    {
        currentDifficulty = difficultyMult;
        // El intervalo de spawn baja progresivamente a medida que sube la dificultad
        currentSpawnInterval = Mathf.Max(minSpawnInterval, baseSpawnInterval / difficultyMult);
        currentMaxAlive = Mathf.RoundToInt(baseMaxAliveEnemies * difficultyMult);
    }

    private void Update()
    {
        if (!isActive) return;

        if (dangerZoneLine != null)
            dangerZoneLine.transform.Rotate(0f, 0f, 8f * Time.deltaTime, Space.Self);

        if (skeletonPrefab == null || variants.Length == 0) return;
        if (aliveEnemies.Count + pendingSpawns >= currentMaxAlive) return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            if (TryFindValidSpawnPoint(out Vector3 spawnPos))
            {
                EnemyVariant chosen = variants[Random.Range(0, variants.Length)];
                // Escalar suavemente la vida de los esqueletos con los minutos sobrevividos
                chosen.maxHealth *= (1f + (currentDifficulty - 1f) * 0.5f);

                StartCoroutine(TelegraphAndSpawnRoutine(spawnPos, chosen));
                timer = currentSpawnInterval;
            }
        }
    }

    public void TriggerScriptedBurst(int count, EnemyVariant customVariant)
    {
        if (!isActive) ActivateSpawner();

        for (int i = 0; i < count; i++)
        {
            if (TryFindValidSpawnPoint(out Vector3 spawnPos))
            {
                StartCoroutine(TelegraphAndSpawnRoutine(spawnPos, customVariant));
            }
        }
    }

    private void ActivateSpawner()
    {
        if (isActive) return;
        isActive = true;
        timer = 0.4f;

        if (!activeSpawners.Contains(this))
            activeSpawners.Add(this);

        if (showDangerZone && dangerZoneLine == null)
        {
            dangerZoneLine = CreateCircleLine("SpawnerDangerZone", maxSpawnRadius, 0.1f, 48, new Color(1f, 0.2f, 0.2f, 0.45f), true);
            dangerZoneLine.transform.position = transform.position + Vector3.up * 0.04f;
        }
    }

    private bool TryFindValidSpawnPoint(out Vector3 validPos)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Random.Range(minSpawnRadius, maxSpawnRadius);
            Vector3 candidate = transform.position + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

            if (playerTransform == null || Vector3.Distance(candidate, playerTransform.position) >= minDistanceFromPlayer)
            {
                validPos = candidate;
                return true;
            }
        }

        validPos = transform.position + Vector3.forward * maxSpawnRadius;
        return true;
    }

    private IEnumerator TelegraphAndSpawnRoutine(Vector3 spawnPos, EnemyVariant variantToSpawn)
    {
        pendingSpawns++;

        if (portalVfxPrefab != null)
        {
            GameObject portal = Instantiate(portalVfxPrefab, spawnPos + Vector3.up * portalHeightOffset, portalVfxPrefab.transform.rotation);
            if (portal.GetComponent<VfxFadeOut>() == null)
                portal.AddComponent<VfxFadeOut>();
        }

        bool isBoss = variantToSpawn.scale >= 0.9f;
        float markRadius = isBoss ? 2.0f : 1.1f;
        Color markCol = isBoss ? new Color(0.85f, 0.2f, 1f, 0.95f) : new Color(1f, 0.25f, 0.25f, 0.85f);

        LineRenderer markOuter = CreateCircleLine("SpawnMark_Outer", markRadius, 0.08f, 14, markCol, true);
        LineRenderer markInner = CreateCircleLine("SpawnMark_Inner", 0.1f, 0.1f, 0, markCol, false);
        markOuter.transform.position = spawnPos + Vector3.up * 0.06f;
        markInner.transform.position = spawnPos + Vector3.up * 0.065f;

        float elapsed = 0f;
        while (elapsed < telegraphDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / telegraphDuration);

            SetCircleRadius(markInner, Mathf.Lerp(0.1f, markRadius, t));
            markOuter.transform.Rotate(0f, 0f, -95f * Time.deltaTime, Space.Self);
            yield return null;
        }

        if (markOuter != null) Destroy(markOuter.gameObject);
        if (markInner != null) Destroy(markInner.gameObject);

        SkeletonEnemy enemy = Instantiate(skeletonPrefab, spawnPos, Quaternion.identity);
        enemy.ApplyVariant(variantToSpawn);

        aliveEnemies.Add(enemy);
        enemy.OnDied += HandleEnemyDied;
        pendingSpawns--;
    }

    private LineRenderer CreateCircleLine(string name, float radius, float width, int dashes, Color col, bool dashed)
    {
        GameObject obj = new GameObject(name);
        obj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        LineRenderer lr = obj.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.alignment = LineAlignment.TransformZ;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.startColor = col;
        lr.endColor = col;
        lr.textureMode = LineTextureMode.Stretch;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;

        Material mat = new Material(lineShader);
        if (dashed && dashes > 0)
        {
            mat.mainTexture = dashedTex;
            mat.mainTextureScale = new Vector2(dashes, 1f);
        }
        else
        {
            mat.mainTexture = Texture2D.whiteTexture;
        }
        lr.material = mat;

        SetCircleRadius(lr, radius);
        return lr;
    }

    private void SetCircleRadius(LineRenderer lr, float radius)
    {
        int segs = 40;
        lr.positionCount = segs + 1;
        for (int i = 0; i <= segs; i++)
        {
            float a = (float)i / segs * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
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

    private void HandleEnemyDied(SkeletonEnemy enemy)
    {
        aliveEnemies.Remove(enemy);
    }

    private void OnDestroy()
    {
        if (dangerZoneLine != null) Destroy(dangerZoneLine.gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, maxSpawnRadius);
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, minSpawnRadius);
    }
}