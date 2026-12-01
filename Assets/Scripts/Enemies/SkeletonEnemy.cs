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

    [Header("Efectos Visuales (ToonExplosions)")]
    [SerializeField] private GameObject spawnVfxPrefab; // <- Arrastrá "Smoke"
    [SerializeField] private GameObject hitVfxPrefab;   // <- Arrastrá "Triangles Explode" o "Blood Splash"
    [SerializeField] private GameObject deathVfxPrefab; // <- Arrastrá "Explosion Fire" o "Spheres Explode"
    [SerializeField] private float vfxScale = 0.6f;     // Ajustalo si se ven muy grandes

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
    private Renderer[] renderers;

    private float verticalVelocity;
    private float attackTimer;
    private bool useWalk;
    private string currentAnim;
    private Color baseTint = Color.white;
    private Coroutine flashRoutine;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        renderers = GetComponentsInChildren<Renderer>();

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null)
        {
            playerTransform = player.transform;
            playerDamageable = player.GetComponent<IDamageable>();
        }
    }

    private void Start()
    {
        // Humo al aparecer en el mapa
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
        transform.localScale = Vector3.one * variant.scale;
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
        if (health.IsDead || playerTransform == null) return;

        if (playerDamageable != null && playerDamageable.IsDead)
        {
            PlayAnim(celebrateAnim);
            return;
        }

        if (attackTimer > 0f) attackTimer -= Time.deltaTime;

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

        moveVector.y = verticalVelocity;
        controller.Move(moveVector * Time.deltaTime);
    }

    private void HandleDamaged(float _)
    {
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(HitFlash());

        // Efecto de golpe en el pecho del esqueleto
        SpawnVfx(hitVfxPrefab, transform.position + Vector3.up * 0.8f, vfxScale);
    }

    private void HandleDied()
    {
        controller.enabled = false;
        SetColor(baseTint * 0.5f);
        PlayAnim(dieAnim, forceRestart: true);

        // Explosión al morir
        SpawnVfx(deathVfxPrefab, transform.position + Vector3.up * 0.5f, vfxScale * 1.2f);

        OnDied?.Invoke(this);
        StartCoroutine(SinkAndDestroy());
    }

    private IEnumerator SinkAndDestroy()
    {
        yield return new WaitForSeconds(1.4f); // Espera a que caiga al piso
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

    private IEnumerator HitFlash()
    {
        SetColor(Color.white * 2f);
        yield return new WaitForSeconds(0.1f);
        if (!health.IsDead) SetColor(baseTint);
    }

    private void SetColor(Color color)
    {
        foreach (Renderer r in renderers)
        {
            foreach (Material mat in r.materials)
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