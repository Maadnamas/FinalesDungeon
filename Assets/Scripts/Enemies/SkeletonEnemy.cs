using System;
using System.Collections;
using UnityEngine;

[Serializable]
public struct EnemyVariant
{
    public string variantName;
    public Color tintColor;
    public float scale;
    public float maxHealth;
    public float moveSpeed;
    public float damage;
    public bool useWalkAnim;
}

[RequireComponent(typeof(CharacterController), typeof(Health))]
public class SkeletonEnemy : MonoBehaviour
{
    [Header("Movimiento y Combate")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float rotationSpeed = 10f;
    [SerializeField] private float damage = 10f;
    [SerializeField] private float attackDistance = 1.5f;
    [SerializeField] private float attackCooldown = 1.3f;
    [SerializeField] private float gravity = -20f;

    [Header("Game Feel al recibir golpe")]
    [SerializeField] private float flashDuration = 0.08f;
    [SerializeField] private float knockbackForce = 3.5f;
    [SerializeField] private float hitStunDuration = 0.12f;

    [Header("Efectos Visuales")]
    [SerializeField] private GameObject spawnVfxPrefab;
    [SerializeField] private GameObject hitVfxPrefab;
    [SerializeField] private GameObject deathVfxPrefab;
    [SerializeField] private float vfxScale = 0.6f;
    [SerializeField] private GameObject lootDropVfxPrefab; // <- Arrastrá "vfx_LootDrop_01"
    [SerializeField] private float xpReward = 15f;

    [Header("Animaciones")]
    [SerializeField] private Animator animator;
    [SerializeField] private string idleAnim = "Idle";
    [SerializeField] private string runAnim = "Run";
    [SerializeField] private string walkAnim = "Walk";
    [SerializeField] private string attackAnim = "Angry";
    [SerializeField] private string dieAnim = "Dying";
    [SerializeField] private string celebrateAnim = "Happy";

    public event Action<SkeletonEnemy> OnDied;

    private CharacterController controller;
    private Health health;
    private Transform playerTransform;
    private IDamageable playerDamageable;
    private SkinnedMeshRenderer[] meshRenderers;
    private Material[][] normalMaterials;
    private static Material whiteFlashMaterial;

    private Vector3 baseScale = Vector3.one * 0.5f;
    private Vector3 knockbackVelocity;
    private float hitStunTimer;
    private float verticalVelocity;
    private float attackTimer;
    private bool useWalk;
    private string currentAnim;
    private Color baseTint = Color.white;
    private Coroutine flashRoutine;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.enabled = true;

        health = GetComponent<Health>();
        health.SetTeam(Team.Enemy);

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        meshRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();
        normalMaterials = new Material[meshRenderers.Length][];
        for (int i = 0; i < meshRenderers.Length; i++)
        {
            normalMaterials[i] = meshRenderers[i].materials;
        }

        if (whiteFlashMaterial == null)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Unlit/Color")
                        ?? Shader.Find("Sprites/Default");
            whiteFlashMaterial = new Material(unlit);
            if (whiteFlashMaterial.HasProperty("_BaseColor")) whiteFlashMaterial.SetColor("_BaseColor", Color.white * 2f);
            if (whiteFlashMaterial.HasProperty("_Color")) whiteFlashMaterial.SetColor("_Color", Color.white * 2f);
        }

        baseScale = transform.localScale;

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null)
        {
            playerTransform = player.transform;
            playerDamageable = player.GetComponent<IDamageable>();
        }
    }

    private void Start()
    {
        SpawnVfx(spawnVfxPrefab, transform.position + Vector3.up * 0.1f, vfxScale);
    }

    private void OnEnable()
    {
        health.OnDamaged += HandleDamaged;
        health.OnDied += HandleDied;
    }

    private void OnDisable()
    {
        health.OnDamaged -= HandleDamaged;
        health.OnDied -= HandleDied;
    }

    public void ApplyVariant(EnemyVariant variant)
    {
        gameObject.name = "Skeleton_" + variant.variantName;
        baseScale = Vector3.one * variant.scale;
        transform.localScale = baseScale;

        health.Initialize(variant.maxHealth);
        moveSpeed = variant.moveSpeed;
        damage = variant.damage;
        useWalk = variant.useWalkAnim;
        attackDistance = 3f * variant.scale;
        baseTint = variant.tintColor;

        SetColor(baseTint);
    }

    private void Update()
    {
        // Volver elásticamente del Squash & Stretch a su escala normal
        transform.localScale = Vector3.Lerp(transform.localScale, baseScale, 16f * Time.deltaTime);

        if (health.IsDead || playerTransform == null) return;

        if (playerDamageable != null && playerDamageable.IsDead)
        {
            PlayAnim(celebrateAnim);
            return;
        }

        if (attackTimer > 0f) attackTimer -= Time.deltaTime;
        if (hitStunTimer > 0f) hitStunTimer -= Time.deltaTime;

        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        else
            verticalVelocity += gravity * Time.deltaTime;

        Vector3 toPlayer = playerTransform.position - transform.position;
        toPlayer.y = 0f;
        float dist = toPlayer.magnitude;

        if (dist > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(toPlayer.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }

        Vector3 moveVector = Vector3.zero;

        // Si no está aturdido por el golpe, camina o ataca
        if (hitStunTimer <= 0f)
        {
            if (dist > attackDistance)
            {
                moveVector = toPlayer.normalized * moveSpeed;
                PlayAnim(useWalk ? walkAnim : runAnim);
            }
            else
            {
                if (attackTimer <= 0f)
                {
                    attackTimer = attackCooldown;
                    PlayAnim(attackAnim, forceRestart: true);
                    playerDamageable?.TakeDamage(damage);
                }
                else if (currentAnim != attackAnim)
                {
                    PlayAnim(idleAnim);
                }
            }
        }

        // Aplicar y desacelerar el micro-knockback del golpe
        knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero, 14f * Time.deltaTime);
        moveVector += knockbackVelocity;

        moveVector.y = verticalVelocity;
        controller.Move(moveVector * Time.deltaTime);
    }

    private void HandleDamaged(float _)
    {
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(HitFlash());

        // Squash & Stretch (se ensancha y achata un instante por el impacto)
        transform.localScale = new Vector3(baseScale.x * 1.25f, baseScale.y * 0.78f, baseScale.z * 1.25f);

        // Micro-Knockback empujándolo hacia atrás desde el mago
        if (playerTransform != null)
        {
            Vector3 pushDir = (transform.position - playerTransform.position);
            pushDir.y = 0f;
            knockbackVelocity = pushDir.normalized * knockbackForce;
        }
        hitStunTimer = hitStunDuration;

        // Screen shake corto y seco al conectar golpe
        DiabloCamera.Shake(0.14f, 0.11f, triggerHitStop: true);

        SpawnVfx(hitVfxPrefab, transform.position + Vector3.up * 0.8f, vfxScale);
    }

    private void HandleDied()
    {
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        RestoreNormalMaterials();

        controller.enabled = false;
        SetColor(baseTint * 0.45f);
        PlayAnim(dieAnim, forceRestart: true);

        // Screen shake más fuerte al matar
        DiabloCamera.Shake(0.26f, 0.2f, triggerHitStop: false);

        SpawnVfx(deathVfxPrefab, transform.position + Vector3.up * 0.5f, vfxScale * 1.2f);

        OnDied?.Invoke(this);
        StartCoroutine(SinkAndDestroy());
        XpGem.Spawn(transform.position, xpReward, lootDropVfxPrefab);
    }

    private IEnumerator HitFlash()
    {
        // Reemplaza temporalmente el material por Blanco Puro Unlit (100% blanco sólido)
        for (int i = 0; i < meshRenderers.Length; i++)
        {
            Material[] flashMats = new Material[normalMaterials[i].Length];
            for (int m = 0; m < flashMats.Length; m++)
                flashMats[m] = whiteFlashMaterial;
            meshRenderers[i].materials = flashMats;
        }

        yield return new WaitForSeconds(flashDuration);

        if (!health.IsDead)
            RestoreNormalMaterials();
    }

    private void RestoreNormalMaterials()
    {
        for (int i = 0; i < meshRenderers.Length; i++)
        {
            if (meshRenderers[i] != null)
                meshRenderers[i].materials = normalMaterials[i];
        }
    }

    private IEnumerator SinkAndDestroy()
    {
        yield return new WaitForSeconds(1.4f);
        float elapsed = 0f;
        while (elapsed < 1f)
        {
            elapsed += Time.deltaTime;
            transform.position += Vector3.down * (0.8f * Time.deltaTime);
            yield return null;
        }
        Destroy(gameObject);
    }

    private void SpawnVfx(GameObject prefab, Vector3 pos, float scale)
    {
        if (prefab == null) return;
        GameObject vfx = Instantiate(prefab, pos, prefab.transform.rotation);
        vfx.transform.localScale *= scale;
        if (vfx.GetComponent<VfxFadeOut>() == null)
            vfx.AddComponent<VfxFadeOut>();
    }

    private void SetColor(Color color)
    {
        for (int i = 0; i < normalMaterials.Length; i++)
        {
            foreach (Material mat in normalMaterials[i])
            {
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            }
        }
    }

    private void PlayAnim(string animName, bool forceRestart = false)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (!forceRestart && currentAnim == animName) return;

        currentAnim = animName;
        animator.CrossFadeInFixedTime(animName, 0.1f, 0, 0f);
    }
}