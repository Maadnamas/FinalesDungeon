using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [Header("Configuración del Spawner")]
    [SerializeField] private SkeletonEnemy skeletonPrefab;
    [SerializeField] private float spawnInterval = 3f;
    [SerializeField] private float minSpawnRadius = 4f;
    [SerializeField] private float maxSpawnRadius = 10f;
    [SerializeField] private int maxAliveEnemies = 10;

    [Header("Variantes de Esqueletos (Escala base 0.5)")]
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
            tintColor = new Color(0.4f, 1f, 0.45f), // Verde
            scale = 0.425f,
            maxHealth = 25f,
            moveSpeed = 5f,
            damage = 8f,
            useWalkAnim = false
        },
        new EnemyVariant
        {
            variantName = "Tanque",
            tintColor = new Color(1f, 0.35f, 0.35f), // Rojo
            scale = 0.675f,
            maxHealth = 120f,
            moveSpeed = 2.1f,
            damage = 22f,
            useWalkAnim = true
        }
    };

    private readonly List<SkeletonEnemy> aliveEnemies = new List<SkeletonEnemy>();
    private float timer;

    private void Update()
    {
        if (skeletonPrefab == null || variants.Length == 0) return;
        if (aliveEnemies.Count >= maxAliveEnemies) return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            SpawnRandomSkeleton();
            timer = spawnInterval;
        }
    }

    private void SpawnRandomSkeleton()
    {
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float radius = Random.Range(minSpawnRadius, maxSpawnRadius);
        Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        Vector3 spawnPos = transform.position + offset;

        SkeletonEnemy enemy = Instantiate(skeletonPrefab, spawnPos, Quaternion.identity);

        EnemyVariant chosen = variants[Random.Range(0, variants.Length)];
        enemy.ApplyVariant(chosen);

        aliveEnemies.Add(enemy);
        enemy.OnDied += HandleEnemyDied;
    }

    private void HandleEnemyDied(SkeletonEnemy enemy)
    {
        aliveEnemies.Remove(enemy);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, maxSpawnRadius);
        Gizmos.color = new Color(0f, 1f, 1f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, minSpawnRadius);
    }
}