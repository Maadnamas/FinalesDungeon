using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FireballWeapon : MonoBehaviour
{
    [Header("VFX de la Bola de Fuego (Opcional: Gabriel Aguiar)")]
    [SerializeField] private GameObject projectileVfxPrefab;
    [SerializeField] private GameObject explosionVfxPrefab;
    [SerializeField] private bool skipVfxStartDelay = true; // Elimina el delay interno del prefab de cráter/explosión
    [SerializeField] private Shader lineShader;

    [Header("Stats (Alto Cooldown, Daño en Área Masivo)")]
    [SerializeField] private int weaponLevel = 0;
    [SerializeField] private float cooldown = 6.5f;
    [SerializeField] private float baseDamage = 120f;
    [SerializeField] private float explosionRadius = 3.8f;
    [SerializeField] private float searchRange = 12f;
    [SerializeField] private float explosionShakeIntensity = 0.95f; // Subilo a 1.3 si querés terremoto total
    [SerializeField] private float explosionShakeDuration = 0.45f;

    [Header("Caída desde el Cielo y Sincronización")]
    [SerializeField] private float fallDuration = 0.55f;
    [SerializeField] private float impactLeadTime = 0.08f; // Adelanta la explosión al momento en que la panza toca el piso
    [SerializeField] private float skySpawnHeight = 16f;
    [SerializeField] private Vector2 skyDiagonalOffset = new Vector2(-4f, 4f);

    public int WeaponLevel => weaponLevel;

    private PlayerStats stats;
    private float timer;

    private void Awake()
    {
        stats = GetComponent<PlayerStats>() ?? gameObject.AddComponent<PlayerStats>();
        if (lineShader == null)
            lineShader = Shader.Find("Custom/AlwaysOnTopLine") ?? Shader.Find("Sprites/Default");
        timer = 1.5f;
    }

    public void UpgradeFireball()
    {
        weaponLevel++;
        if (weaponLevel > 1)
        {
            baseDamage += 45f;
            explosionRadius += 0.45f;
            cooldown = Mathf.Max(2.8f, cooldown * 0.86f);
        }
        timer = 0.4f;
    }

    private void Update()
    {
        if (weaponLevel <= 0) return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            if (TryFindBestEnemyCluster(out Vector3 targetPos))
            {
                StartCoroutine(LaunchFireballFromSkyRoutine(targetPos));
                timer = cooldown;
            }
            else
            {
                timer = 0.5f;
            }
        }
    }

    private bool TryFindBestEnemyCluster(out Vector3 bestClusterPos)
    {
        Collider[] cols = Physics.OverlapSphere(transform.position, searchRange);
        List<Transform> enemies = new List<Transform>();
        HashSet<IDamageable> seen = new HashSet<IDamageable>();

        foreach (Collider col in cols)
        {
            IDamageable dmg = col.GetComponentInParent<IDamageable>();
            if (dmg == null || dmg.IsDead || dmg.Team == Team.Player || !seen.Add(dmg)) continue;
            MonoBehaviour mb = dmg as MonoBehaviour;
            enemies.Add(mb != null ? mb.transform : col.transform);
        }

        if (enemies.Count == 0)
        {
            bestClusterPos = Vector3.zero;
            return false;
        }

        Transform bestCenter = enemies[0];
        int maxNeighbors = -1;

        for (int i = 0; i < enemies.Count; i++)
        {
            int neighbors = 0;
            Vector3 posA = enemies[i].position;
            for (int j = 0; j < enemies.Count; j++)
            {
                if (Vector3.Distance(posA, enemies[j].position) <= explosionRadius)
                    neighbors++;
            }

            if (neighbors > maxNeighbors)
            {
                maxNeighbors = neighbors;
                bestCenter = enemies[i];
            }
        }

        bestClusterPos = bestCenter.position;
        bestClusterPos.y = transform.position.y;
        return true;
    }

    private IEnumerator LaunchFireballFromSkyRoutine(Vector3 targetPos)
    {
        Vector3 skyStartPos = targetPos + new Vector3(skyDiagonalOffset.x, skySpawnHeight, skyDiagonalOffset.y);
        Vector3 impactPos = targetPos + Vector3.up * 0.4f;

        GameObject fireball = CreateFireballProjectile(skyStartPos);
        Vector3 fallDir = (impactPos - skyStartPos).normalized;
        fireball.transform.rotation = Quaternion.LookRotation(fallDir);

        LineRenderer outerRing = CreateWarningRing(targetPos, explosionRadius, 0.12f, new Color(1f, 0.4f, 0.1f, 0.8f));
        LineRenderer innerRing = CreateWarningRing(targetPos, 0.1f, 0.14f, new Color(1f, 0.65f, 0.15f, 0.9f));

        bool hasExploded = false;
        float triggerTime = Mathf.Max(0.05f, fallDuration - impactLeadTime);

        float elapsed = 0f;
        while (elapsed < fallDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fallDuration);
            float fallCurve = t * t;

            if (fireball != null)
            {
                fireball.transform.position = Vector3.Lerp(skyStartPos, impactPos, fallCurve);
            }

            if (innerRing != null)
            {
                float ringT = Mathf.Clamp01(elapsed / triggerTime);
                UpdateRingRadius(innerRing, Mathf.Lerp(0.15f, explosionRadius, ringT * ringT));
            }

            // Detona justo cuando la panza de la bola toca el piso (sin esperar de más)
            if (!hasExploded && elapsed >= triggerTime)
            {
                hasExploded = true;
                if (outerRing != null) Destroy(outerRing.gameObject);
                if (innerRing != null) Destroy(innerRing.gameObject);
                if (fireball != null) Destroy(fireball);
                ExplodeAt(targetPos);
                yield break;
            }

            yield return null;
        }

        if (!hasExploded)
        {
            if (outerRing != null) Destroy(outerRing.gameObject);
            if (innerRing != null) Destroy(innerRing.gameObject);
            if (fireball != null) Destroy(fireball);
            ExplodeAt(targetPos);
        }
    }

    private void ExplodeAt(Vector3 center)
    {
        DiabloCamera.Shake(explosionShakeIntensity, explosionShakeDuration, triggerHitStop: true);

        if (explosionVfxPrefab != null)
        {
            GameObject vfx = Instantiate(explosionVfxPrefab, center + Vector3.up * 0.1f, explosionVfxPrefab.transform.rotation);
            vfx.transform.localScale *= (explosionRadius / 2.2f);

            // Si el prefab trae delay interno antes de mostrar el cráter, lo eliminamos para que sea instantáneo
            if (skipVfxStartDelay)
            {
                foreach (ParticleSystem ps in vfx.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = ps.main;
                    main.startDelay = 0f;
                    ps.Play(true);
                }
            }

            if (vfx.GetComponent<VfxFadeOut>() == null)
                vfx.AddComponent<VfxFadeOut>();
        }
        else
        {
            StartCoroutine(FallbackShockwaveRing(center));
        }

        Collider[] hits = Physics.OverlapSphere(center, explosionRadius);
        HashSet<IDamageable> damaged = new HashSet<IDamageable>();

        foreach (Collider col in hits)
        {
            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target != null && !target.IsDead && target.Team != Team.Player && damaged.Add(target))
            {
                float finalDmg = stats.RollDamage(baseDamage, isClickAttack: false, out bool isCrit);
                target.TakeDamage(finalDmg, isCrit);
            }
        }
    }

    private GameObject CreateFireballProjectile(Vector3 startPos)
    {
        GameObject root = new GameObject("SkyMeteorFireball");
        root.transform.position = startPos;

        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(sphere.GetComponent<Collider>());
        sphere.transform.SetParent(root.transform, false);
        sphere.transform.localScale = Vector3.one * 0.95f;

        Renderer r = sphere.GetComponent<Renderer>();
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
        Material mat = new Material(unlit);
        Color fireCol = new Color(1f, 0.45f, 0.1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", fireCol * 3f);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", fireCol * 3f);
        r.material = mat;

        TrailRenderer tr = root.AddComponent<TrailRenderer>();
        tr.time = 0.28f;
        tr.startWidth = 0.85f;
        tr.endWidth = 0f;
        tr.material = new Material(Shader.Find("Sprites/Default"));
        tr.startColor = new Color(1f, 0.55f, 0.1f, 0.95f);
        tr.endColor = new Color(1f, 0.1f, 0f, 0f);

        Light ptLight = root.AddComponent<Light>();
        ptLight.type = LightType.Point;
        ptLight.color = new Color(1f, 0.5f, 0.15f);
        ptLight.range = 7f;
        ptLight.intensity = 4f;

        if (projectileVfxPrefab != null)
        {
            GameObject vfx = Instantiate(projectileVfxPrefab, root.transform);
            vfx.transform.localPosition = Vector3.zero;
        }

        return root;
    }

    private LineRenderer CreateWarningRing(Vector3 center, float radius, float width, Color col)
    {
        GameObject obj = new GameObject("FireballTargetRing");
        obj.transform.position = center + Vector3.up * 0.06f;
        obj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        LineRenderer lr = obj.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.alignment = LineAlignment.TransformZ;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.startColor = col;
        lr.endColor = col;

        Material mat = new Material(lineShader);
        mat.mainTexture = Texture2D.whiteTexture;
        lr.material = mat;

        UpdateRingRadius(lr, radius);
        return lr;
    }

    private void UpdateRingRadius(LineRenderer lr, float radius)
    {
        int segs = 40;
        lr.positionCount = segs + 1;
        for (int i = 0; i <= segs; i++)
        {
            float a = (float)i / segs * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
        }
    }

    private IEnumerator FallbackShockwaveRing(Vector3 center)
    {
        LineRenderer ring = CreateWarningRing(center, 0.2f, 0.35f, new Color(1f, 0.5f, 0.1f, 0.9f));

        float elapsed = 0f;
        float dur = 0.35f;
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / dur;
            UpdateRingRadius(ring, Mathf.Lerp(0.2f, explosionRadius, t));
            yield return null;
        }
        if (ring != null) Destroy(ring.gameObject);
    }
}