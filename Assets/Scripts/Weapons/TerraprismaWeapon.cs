using System.Collections.Generic;
using UnityEngine;

public class TerraprismaWeapon : MonoBehaviour
{
    [Header("VFX de Slash (Arrastrá tu prefab o varios acá)")]
    [SerializeField] private GameObject[] slashVfxPrefabs; // Podés poner 1 o varios slashes distintos para que alterne
    [SerializeField] private float slashVfxScale = 0.85f;

    [Header("Stats de las Espadas Astrales")]
    [SerializeField] private float baseSlashDamage = 24f;
    [SerializeField] private float slashHitRadius = 1.35f;
    [SerializeField] private float searchRadius = 9.5f;
    [SerializeField] private float flySpeed = 19f;
    [SerializeField] private float baseAttackInterval = 0.75f;
    [SerializeField] private float minSlashSeparationOnSameTarget = 0.22f; // Evita ataques sincronizados robóticos

    public int SwordCount => swords.Count;

    private class AstralSword
    {
        public Transform transform;
        public Transform currentTarget;
        public IDamageable currentTargetDamageable;
        public float attackTimer;
        public float retargetTimer;
        public float lungeTimer;
        public Vector3 lungeOffset;
    }

    private readonly List<AstralSword> swords = new List<AstralSword>();
    // Guarda cuándo fue el último slash que recibió cada enemigo para desfasar espadas stackeadas
    private readonly Dictionary<IDamageable, float> lastSlashTimeOnTarget = new Dictionary<IDamageable, float>();
    private PlayerStats stats;

    private void Awake()
    {
        stats = GetComponent<PlayerStats>();
        if (stats == null) stats = gameObject.AddComponent<PlayerStats>();
    }

    public void AddSwordUpgrade()
    {
        GameObject swordObj = new GameObject("TerraprismaSword_" + (swords.Count + 1));
        swordObj.transform.position = transform.position + Vector3.up * 1.5f;

        // Hoja visual de la espada
        GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(blade.GetComponent<Collider>());
        blade.transform.SetParent(swordObj.transform, false);
        blade.transform.localScale = new Vector3(0.12f, 0.04f, 0.9f);

        Renderer r = blade.GetComponent<Renderer>();
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
        Material mat = new Material(unlit);
        Color bladeColor = new Color(0.3f, 0.95f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", bladeColor * 2.5f);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", bladeColor * 2.5f);
        r.material = mat;

        TrailRenderer tr = swordObj.AddComponent<TrailRenderer>();
        tr.time = 0.18f;
        tr.startWidth = 0.2f;
        tr.endWidth = 0f;
        tr.material = new Material(Shader.Find("Sprites/Default"));
        tr.startColor = new Color(0.3f, 0.95f, 1f, 0.9f);
        tr.endColor = new Color(0.6f, 0.2f, 1f, 0f);

        swords.Add(new AstralSword
        {
            transform = swordObj.transform,
            // Desfase inicial orgánico para que no arranquen sincronizadas
            attackTimer = Random.Range(0.1f, baseAttackInterval),
            retargetTimer = Random.Range(0f, 0.25f)
        });

        if (swords.Count > 1)
        {
            baseSlashDamage += 4f;
        }
    }

    private void Update()
    {
        if (swords.Count == 0) return;

        for (int i = 0; i < swords.Count; i++)
        {
            UpdateSword(swords[i], i, swords.Count);
        }
    }

    private void UpdateSword(AstralSword s, int index, int total)
    {
        if (s.transform == null) return;

        s.retargetTimer -= Time.deltaTime;
        if (s.attackTimer > 0f) s.attackTimer -= Time.deltaTime;
        if (s.lungeTimer > 0f) s.lungeTimer -= Time.deltaTime;

        // Reevaluar objetivo periódicamente o si murió (permite des-stackearse si entra un enemigo nuevo)
        if (s.currentTarget == null || s.currentTargetDamageable == null || s.currentTargetDamageable.IsDead || s.retargetTimer <= 0f)
        {
            AssignSmartTarget(s);
            s.retargetTimer = Random.Range(0.25f, 0.45f);
        }

        if (s.currentTarget != null)
        {
            // Cada espada rodea al enemigo en un ángulo distinto (Ángulo Áureo 137.5°) para no encimarse
            float orbitAngle = (index * 137.5f + Time.time * 55f) * Mathf.Deg2Rad;
            Vector3 standoffOffset = new Vector3(Mathf.Cos(orbitAngle), 0f, Mathf.Sin(orbitAngle)) * 1.25f;
            Vector3 enemyCenter = s.currentTarget.position + Vector3.up * 0.9f;

            Vector3 desiredPos = enemyCenter + standoffOffset;
            if (s.lungeTimer > 0f)
            {
                // Durante el corte se abalanza hacia el enemigo
                desiredPos = enemyCenter + s.lungeOffset;
            }

            s.transform.position = Vector3.MoveTowards(s.transform.position, desiredPos, flySpeed * Time.deltaTime);

            // Mirar siempre hacia el enemigo que está acuchillando
            Vector3 lookDir = enemyCenter - s.transform.position;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized);
                s.transform.rotation = Quaternion.Slerp(s.transform.rotation, targetRot, 22f * Time.deltaTime);
            }

            // Si llegó cerca del enemigo y su timer está listo, verifica el desfase orgánico y tira el Slash
            float distToEnemy = Vector3.Distance(s.transform.position, enemyCenter);
            if (distToEnemy <= 1.75f && s.attackTimer <= 0f && CanSlashTargetNow(s.currentTargetDamageable))
            {
                PerformSlash(s, enemyCenter);
            }
        }
        else
        {
            // Sin enemigos: flota detrás de los hombros del mago
            float spread = (index - (total - 1) * 0.5f) * 0.75f;
            Vector3 floatOffset = -transform.forward * 1.2f + transform.right * spread + Vector3.up * (1.6f + Mathf.Sin(Time.time * 3.5f + index * 1.3f) * 0.15f);
            Vector3 desiredPos = transform.position + floatOffset;

            s.transform.position = Vector3.MoveTowards(s.transform.position, desiredPos, flySpeed * Time.deltaTime);
            s.transform.rotation = Quaternion.Slerp(s.transform.rotation, transform.rotation, 10f * Time.deltaTime);
        }
    }

    // Verifica que otra espada stackeada no haya tirado un slash en este mismo instante sobre el mismo enemigo
    private bool CanSlashTargetNow(IDamageable target)
    {
        if (target == null) return false;
        if (lastSlashTimeOnTarget.TryGetValue(target, out float lastTime))
        {
            if (Time.time - lastTime < minSlashSeparationOnSameTarget)
                return false;
        }
        return true;
    }

    private void PerformSlash(AstralSword s, Vector3 slashPos)
    {
        // Registrar el momento del slash en este enemigo + agregar variación orgánica (±22%) al próximo ataque
        lastSlashTimeOnTarget[s.currentTargetDamageable] = Time.time;
        s.attackTimer = baseAttackInterval * Random.Range(0.8f, 1.25f);
        s.lungeTimer = 0.14f;
        s.lungeOffset = Random.onUnitSphere * 0.35f;
        s.lungeOffset.y = 0f;

        // 1. Instanciar el VFX de Slash orientado con un giro dinámico de corte
        if (slashVfxPrefabs != null && slashVfxPrefabs.Length > 0)
        {
            GameObject chosenPrefab = slashVfxPrefabs[Random.Range(0, slashVfxPrefabs.Length)];
            if (chosenPrefab != null)
            {
                Quaternion slashRot = s.transform.rotation * Quaternion.Euler(0f, 0f, Random.Range(-55f, 55f));
                GameObject vfx = Instantiate(chosenPrefab, slashPos, slashRot);
                vfx.transform.localScale *= slashVfxScale;
                if (vfx.GetComponent<VfxFadeOut>() == null)
                    vfx.AddComponent<VfxFadeOut>();
            }
        }

        // 2. El Slash es el que aplica el daño en el área del corte
        Collider[] hits = Physics.OverlapSphere(slashPos, slashHitRadius);
        HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();

        foreach (Collider col in hits)
        {
            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target != null && !target.IsDead && target.Team != Team.Player && hitTargets.Add(target))
            {
                float dmg = stats.RollDamage(baseSlashDamage, isClickAttack: false, out bool isCrit);
                target.TakeDamage(dmg, isCrit);
            }
        }
    }

    // Reparto inteligente: prioriza siempre enemigos que tengan MENOS espadas asignadas
    private void AssignSmartTarget(AstralSword requestingSword)
    {
        Collider[] cols = Physics.OverlapSphere(transform.position, searchRadius);
        List<(Transform tr, IDamageable dmg)> candidates = new List<(Transform, IDamageable)>();
        HashSet<IDamageable> seen = new HashSet<IDamageable>();

        foreach (Collider col in cols)
        {
            IDamageable dmg = col.GetComponentInParent<IDamageable>();
            if (dmg == null || dmg.IsDead || dmg.Team == Team.Player || !seen.Add(dmg)) continue;

            MonoBehaviour mb = dmg as MonoBehaviour;
            Transform rootTr = mb != null ? mb.transform : col.transform;
            candidates.Add((rootTr, dmg));
        }

        if (candidates.Count == 0)
        {
            requestingSword.currentTarget = null;
            requestingSword.currentTargetDamageable = null;
            return;
        }

        // Contar cuántas OTRAS espadas están apuntando a cada enemigo candidato
        int minAssigned = int.MaxValue;
        int[] assignedCounts = new int[candidates.Count];

        for (int c = 0; c < candidates.Count; c++)
        {
            int count = 0;
            for (int i = 0; i < swords.Count; i++)
            {
                if (swords[i] != requestingSword && swords[i].currentTargetDamageable == candidates[c].dmg)
                    count++;
            }
            assignedCounts[c] = count;
            if (count < minAssigned)
                minAssigned = count;
        }

        // Entre los enemigos que tienen la menor cantidad de espadas encima (ej. 0), elegir el más cercano
        Transform bestTr = null;
        IDamageable bestDmg = null;
        float bestDist = float.MaxValue;

        for (int c = 0; c < candidates.Count; c++)
        {
            if (assignedCounts[c] > minAssigned) continue;

            float d = Vector3.Distance(requestingSword.transform.position, candidates[c].tr.position);
            if (d < bestDist)
            {
                bestDist = d;
                bestTr = candidates[c].tr;
                bestDmg = candidates[c].dmg;
            }
        }

        requestingSword.currentTarget = bestTr;
        requestingSword.currentTargetDamageable = bestDmg;
    }

    private void OnDestroy()
    {
        foreach (AstralSword s in swords)
        {
            if (s.transform != null) Destroy(s.transform.gameObject);
        }
    }
}