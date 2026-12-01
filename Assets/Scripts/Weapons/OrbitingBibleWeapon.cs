using System.Collections.Generic;
using UnityEngine;

public class OrbitingBibleWeapon : MonoBehaviour
{
    [Header("Configuración de los Orbes Orbitantes")]
    [SerializeField] private GameObject orbVfxPrefab;
    [SerializeField] private int startingOrbs = 0;
    [SerializeField] private float orbitRadius = 2.6f;
    [SerializeField] private float orbitHeight = 0.9f;
    [SerializeField] private float rotationSpeed = 160f;
    [SerializeField] private float orbHitRadius = 0.65f;
    [SerializeField] private float orbDamage = 18f;
    [SerializeField] private float hitCooldownPerTarget = 0.45f;

    public int OrbCount => orbs.Count;

    private Transform orbitContainer;
    private Vector3 lastCenterPos;
    private readonly List<Transform> orbs = new List<Transform>();
    private readonly List<TrailRenderer> orbTrails = new List<TrailRenderer>();
    private readonly Dictionary<IDamageable, float> hitCooldowns = new Dictionary<IDamageable, float>();
    private float currentAngle;
    private PlayerStats stats;

    private void Awake()
    {
        GameObject containerObj = new GameObject("OrbitingBibleContainer");
        orbitContainer = containerObj.transform;
        orbitContainer.position = transform.position + Vector3.up * orbitHeight;
        lastCenterPos = orbitContainer.position;
        stats = GetComponent<PlayerStats>();
        if (stats == null) stats = gameObject.AddComponent<PlayerStats>();
    }

    private void Start()
    {
        for (int i = 0; i < startingOrbs; i++)
            AddOrbUpgrade();
    }

    public void AddOrbUpgrade()
    {
        GameObject orbObj;
        if (orbVfxPrefab != null)
        {
            orbObj = Instantiate(orbVfxPrefab, orbitContainer);
        }
        else
        {
            orbObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(orbObj.GetComponent<Collider>());
            orbObj.transform.SetParent(orbitContainer, false);
            orbObj.transform.localScale = Vector3.one * 0.35f;
        }

        orbObj.name = "ArcaneOrbitOrb_" + (orbs.Count + 1);

        // Si el prefab no trae ni Trail ni Partículas, le agregamos un Trail básico
        if (orbObj.GetComponentInChildren<TrailRenderer>() == null && orbObj.GetComponentInChildren<ParticleSystem>() == null)
        {
            TrailRenderer tr = orbObj.AddComponent<TrailRenderer>();
            tr.time = 0.35f;
            tr.startWidth = 0.3f;
            tr.endWidth = 0f;
            tr.material = new Material(Shader.Find("Sprites/Default"));
            tr.startColor = new Color(0.3f, 1f, 0.55f, 0.9f);
            tr.endColor = new Color(0.1f, 0.8f, 1f, 0f);
        }

        // Hacer que todas las partículas en World Space se simulen relativas al contenedor del mago
        ParticleSystem[] particleSystems = orbObj.GetComponentsInChildren<ParticleSystem>(true);
        foreach (ParticleSystem ps in particleSystems)
        {
            var main = ps.main;
            if (main.simulationSpace == ParticleSystemSimulationSpace.World)
            {
                main.simulationSpace = ParticleSystemSimulationSpace.Custom;
                main.customSimulationSpace = orbitContainer;
            }
        }

        // Guardar referencias a los TrailRenderers para mover sus vértices con el mago
        TrailRenderer[] trails = orbObj.GetComponentsInChildren<TrailRenderer>(true);
        foreach (TrailRenderer tr in trails)
        {
            orbTrails.Add(tr);
        }

        orbs.Add(orbObj.transform);

        if (orbs.Count > 1)
        {
            rotationSpeed += 20f;
            orbDamage += 5f;
        }
    }

    // Usamos LateUpdate para actualizar siempre DESPUÉS de que el mago se movió
    private void LateUpdate()
    {
        if (orbitContainer == null) return;

        Vector3 newCenter = transform.position + Vector3.up * orbitHeight;
        Vector3 centerDelta = newCenter - lastCenterPos;

        orbitContainer.position = newCenter;
        lastCenterPos = newCenter;

        if (orbs.Count == 0) return;

        // Desplazar los puntos existentes de los TrailRenderers junto con el mago
        if (centerDelta.sqrMagnitude > 0.000001f)
        {
            for (int t = 0; t < orbTrails.Count; t++)
            {
                TrailRenderer tr = orbTrails[t];
                if (tr == null) continue;

                int posCount = tr.positionCount;
                for (int p = 0; p < posCount; p++)
                {
                    tr.SetPosition(p, tr.GetPosition(p) + centerDelta);
                }
            }
        }

        currentAngle += rotationSpeed * Time.deltaTime;
        if (currentAngle >= 360f) currentAngle -= 360f;

        int count = orbs.Count;
        for (int i = 0; i < count; i++)
        {
            if (orbs[i] == null) continue;

            float angleDeg = currentAngle + (360f / count) * i;
            float rad = angleDeg * Mathf.Deg2Rad;

            Vector3 localOffset = new Vector3(Mathf.Cos(rad) * orbitRadius, 0f, Mathf.Sin(rad) * orbitRadius);
            orbs[i].localPosition = localOffset;

            Vector3 tangent = new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            if (tangent.sqrMagnitude > 0.001f)
                orbs[i].localRotation = Quaternion.LookRotation(tangent);

            CheckOrbHits(orbs[i].position);
        }
    }

    private void CheckOrbHits(Vector3 orbWorldPos)
    {
        Collider[] cols = Physics.OverlapSphere(orbWorldPos, orbHitRadius);
        float now = Time.time;

        foreach (Collider col in cols)
        {
            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target == null || target.IsDead || target.Team == Team.Player) continue;

            if (!hitCooldowns.TryGetValue(target, out float nextHitTime) || now >= nextHitTime)
            {
                hitCooldowns[target] = now + hitCooldownPerTarget;
                float finalDmg = stats.RollDamage(orbDamage, isClickAttack: false, out bool isCrit);
                target.TakeDamage(finalDmg, isCrit);
            }
        }
    }

    private void OnDestroy()
    {
        if (orbitContainer != null)
            Destroy(orbitContainer.gameObject);
    }
}