using System;
using System.Collections.Generic;
using UnityEngine;

public enum ScriptedEventType
{
    SwarmFastSkeletons,
    TankSquad,
    MiniBoss,
    FinalBoss
}

[Serializable]
public struct ScriptedTimelineEvent
{
    public int triggerAtSecond;
    public string announcementText;
    public Color bannerColor;
    public ScriptedEventType eventType;
    public int spawnCount;
}

public class SurvivalDirector : MonoBehaviour
{
    public static SurvivalDirector Instance { get; private set; }

    // Eventos SOLID (Patrón Observer) a los que se suscriben Spawners y UI
    public static event Action<int> OnSecondTick;
    public static event Action<float> OnDifficultyChanged;
    public static event Action<string, Color> OnBannerAnnouncement;
    public static void TriggerCustomBanner(string text, Color col) => OnBannerAnnouncement?.Invoke(text, col);

    [Header("Escalado Progresivo de Dificultad")]
    [Tooltip("Cuánto aumenta la velocidad de spawneo por cada minuto sobrevivido (1 = +100% por minuto)")]
    [SerializeField] private float difficultyGrowthPerMinute = 1.15f;

    [Header("Eventos Scripteados por Tiempo (Estilo Vampire Survivors)")]
    [SerializeField]
    private ScriptedTimelineEvent[] timelineEvents = new ScriptedTimelineEvent[]
    {
        new ScriptedTimelineEvent
        {
            triggerAtSecond = 15,
            announcementText = "¡OLEADA DE CORREDORES!",
            bannerColor = new Color(0.3f, 1f, 0.45f),
            eventType = ScriptedEventType.SwarmFastSkeletons,
            spawnCount = 4
        },
        new ScriptedTimelineEvent
        {
            triggerAtSecond = 35,
            announcementText = "¡GUARDIA PESADA EN CAMINO!",
            bannerColor = new Color(1f, 0.4f, 0.3f),
            eventType = ScriptedEventType.TankSquad,
            spawnCount = 3
        },
        new ScriptedTimelineEvent
        {
            triggerAtSecond = 60,
            announcementText = " ¡JEFE: SEÑOR DE LOS HUESOS! ",
            bannerColor = new Color(0.85f, 0.35f, 1f),
            eventType = ScriptedEventType.MiniBoss,
            spawnCount = 1
        },
        new ScriptedTimelineEvent
        {
            triggerAtSecond = 90,
            announcementText = "¡HORDA FRENÉTICA!",
            bannerColor = new Color(0.3f, 1f, 0.6f),
            eventType = ScriptedEventType.SwarmFastSkeletons,
            spawnCount = 7
        },
        new ScriptedTimelineEvent
        {
            triggerAtSecond = 120,
            announcementText = "¡JEFE FINAL: REY ESQUELETO ABISAL!",
            bannerColor = new Color(1f, 0.8f, 0.2f),
            eventType = ScriptedEventType.FinalBoss,
            spawnCount = 1
        }
    };

    public int ElapsedSeconds { get; private set; }
    public float DifficultyMultiplier { get; private set; } = 1f;

    private float secondAccumulator;
    private readonly HashSet<int> triggeredEventIndices = new HashSet<int>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Update()
    {
        secondAccumulator += Time.deltaTime;
        if (secondAccumulator >= 1f)
        {
            secondAccumulator -= 1f;
            ElapsedSeconds++;

            // Crecimiento continuo de dificultad y velocidad de spawn
            float minutes = ElapsedSeconds / 60f;
            DifficultyMultiplier = 1f + (minutes * difficultyGrowthPerMinute);

            OnDifficultyChanged?.Invoke(DifficultyMultiplier);
            OnSecondTick?.Invoke(ElapsedSeconds);

            CheckScriptedEvents(ElapsedSeconds);
        }
    }

    private void CheckScriptedEvents(int currentSecond)
    {
        if (timelineEvents == null) return;

        for (int i = 0; i < timelineEvents.Length; i++)
        {
            if (triggeredEventIndices.Contains(i)) continue;

            if (currentSecond >= timelineEvents[i].triggerAtSecond)
            {
                triggeredEventIndices.Add(i);
                ExecuteScriptedEvent(timelineEvents[i]);
            }
        }
    }

    private void ExecuteScriptedEvent(ScriptedTimelineEvent evt)
    {
        OnBannerAnnouncement?.Invoke(evt.announcementText, evt.bannerColor);
        DiabloCamera.Shake(0.3f, 0.35f, triggerHitStop: false);

        EnemySpawner targetSpawner = EnemySpawner.GetRandomActiveSpawner();
        if (targetSpawner == null) return;

        switch (evt.eventType)
        {
            case ScriptedEventType.SwarmFastSkeletons:
                targetSpawner.TriggerScriptedBurst(evt.spawnCount, new EnemyVariant
                {
                    variantName = "Corredor_Horda",
                    tintColor = new Color(0.3f, 1f, 0.4f),
                    scale = 0.42f,
                    maxHealth = 30f * DifficultyMultiplier,
                    moveSpeed = 5.4f,
                    damage = 9f,
                    useWalkAnim = false
                });
                break;

            case ScriptedEventType.TankSquad:
                targetSpawner.TriggerScriptedBurst(evt.spawnCount, new EnemyVariant
                {
                    variantName = "Tanque_Guardia",
                    tintColor = new Color(1f, 0.3f, 0.3f),
                    scale = 0.7f,
                    maxHealth = 140f * DifficultyMultiplier,
                    moveSpeed = 2.2f,
                    damage = 24f,
                    useWalkAnim = true
                });
                break;

            case ScriptedEventType.MiniBoss:
                targetSpawner.TriggerScriptedBurst(1, new EnemyVariant
                {
                    variantName = "JEFE_SenorDeLosHuesos",
                    tintColor = new Color(0.75f, 0.25f, 1f), // Violeta Jefe
                    scale = 1.05f,                            // El doble de alto que un esqueleto normal (0.5)
                    maxHealth = 450f,
                    moveSpeed = 2.7f,
                    damage = 35f,
                    useWalkAnim = true
                });
                break;

            case ScriptedEventType.FinalBoss:
                targetSpawner.TriggerScriptedBurst(1, new EnemyVariant
                {
                    variantName = "JEFE_ReyEsqueleto",
                    tintColor = new Color(1f, 0.8f, 0.2f), // Dorado Jefe Final
                    scale = 1.25f,
                    maxHealth = 950f,
                    moveSpeed = 3.0f,
                    damage = 45f,
                    useWalkAnim = true
                });
                break;
        }
    }
}