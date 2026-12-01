using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController), typeof(Health))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movimiento y Salto")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float attackMoveMultiplier = 0.85f;
    [SerializeField] private float rotationSpeed = 12f;
    [SerializeField] private float attackRotationSpeed = 20f;
    [SerializeField] private float jumpHeight = 1.6f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float landingDuration = 0.2f;

    [Header("Dash con Shift (Sistema de Cargas)")]
    [SerializeField] private int maxDashCharges = 3;
    [SerializeField] private float dashRechargeTime = 2.8f; // Segundos para recuperar 1 carga
    [SerializeField] private float dashSpeed = 21f;
    [SerializeField] private float dashDuration = 0.18f;
    [SerializeField] private GameObject dashVfxPrefab;      // <- Arrastrá tu efecto de líneas de movimiento acá
    [SerializeField] private float dashVfxScale = 0.22f;

    [Header("Ataque con Mouse (Área efectiva)")]
    [SerializeField] private float attackDamage = 25f;
    [SerializeField] private float attackRange = 6f;
    [SerializeField] private float attackRadius = 2f;
    public int ExtraMiniLightnings => extraMiniLightnings;
    [SerializeField] private float attackDuration = 0.55f;
    [SerializeField] private float attackCooldown = 0.7f;
    [SerializeField] private int extraMiniLightnings = 0;

    [Header("Efectos Visuales (VFX)")]
    [SerializeField] private GameObject attackVfxPrefab;
    [SerializeField] private GameObject attackBurstVfxPrefab;
    [SerializeField] private GameObject landVfxPrefab;

    [Header("Animaciones")]
    [SerializeField] private Animator animator;
    [SerializeField] private int upperBodyLayerIndex = 1;
    [SerializeField] private string idleAnim = "Idle";
    [SerializeField] private string runAnim = "Run";
    [SerializeField] private string attackAnim = "Attack";
    [SerializeField] private string jumpStartAnim = "JumpStart";
    [SerializeField] private string jumpAirAnim = "JumpAir";
    [SerializeField] private string jumpEndAnim = "JumpEnd";
    [SerializeField] private string dieAnim = "Die";

    // Propiedades públicas para AttackIndicators
    public float AttackRange => attackRange;
    public float AttackRadius => attackRadius;
    public float CooldownProgress => cooldownTimer <= 0f ? 1f : 1f - Mathf.Clamp01(cooldownTimer / Mathf.Max(0.01f, attackCooldown));

    public int MaxDashCharges => maxDashCharges;
    public int CurrentDashCharges { get; private set; }
    public float DashRechargeProgress => CurrentDashCharges >= maxDashCharges ? 1f : Mathf.Clamp01(dashRechargeTimer / Mathf.Max(0.01f, dashRechargeTime));

    private CharacterController controller;
    private Health health;
    private PlayerStats stats;
    private Camera mainCamera;

    private Vector2 moveInput;
    private float verticalVelocity;
    private string currentAnim;
    private Quaternion attackTargetRotation;

    private bool isDead;
    private bool isAttacking;
    private bool isJumping;
    private bool isFalling;
    private bool isDashing;
    private float dashTimer;
    private float dashRechargeTimer;
    private Vector3 dashDirection;

    private float airTime;
    private float attackTimer;
    private float cooldownTimer;
    private float landingTimer;
    private float vfxRadiusMultiplier = 1f;
    private Vector3 lastAttackPoint;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        health.SetTeam(Team.Player);

        stats = GetComponent<PlayerStats>() ?? gameObject.AddComponent<PlayerStats>();

        mainCamera = Camera.main;
        attackTargetRotation = transform.rotation;
        CurrentDashCharges = maxDashCharges;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        if (health != null) health.OnDied += Die;
    }

    private void OnDisable()
    {
        if (health != null) health.OnDied -= Die;
    }

    private void Update()
    {
        if (isDead || Time.timeScale == 0f) return;

        UpdateTimers();
        ReadInput();
        HandleDashInput();
        HandleAttackInput();
        MoveAndJump();
        UpdateAnimation();
    }

    private void UpdateTimers()
    {
        if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;
        if (landingTimer > 0f) landingTimer -= Time.deltaTime;

        if (isAttacking)
        {
            attackTimer -= Time.deltaTime;
            if (attackTimer <= 0f)
                isAttacking = false;
        }

        if (isDashing)
        {
            dashTimer -= Time.deltaTime;
            if (dashTimer <= 0f)
            {
                isDashing = false;
                controller.detectCollisions = true;
            }
        }

        // Recarga continua de las cargas de Dash
        if (CurrentDashCharges < maxDashCharges)
        {
            dashRechargeTimer += Time.deltaTime;
            if (dashRechargeTimer >= dashRechargeTime)
            {
                dashRechargeTimer -= dashRechargeTime;
                CurrentDashCharges++;
                if (CurrentDashCharges >= maxDashCharges)
                    dashRechargeTimer = 0f;
            }
        }
    }

    private void ReadInput()
    {
        moveInput = Vector2.zero;
        if (Keyboard.current == null) return;

        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) moveInput.y += 1f;
        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) moveInput.y -= 1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) moveInput.x += 1f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) moveInput.x -= 1f;
    }

    private void HandleDashInput()
    {
        if (Keyboard.current == null) return;
        if (isDashing || CurrentDashCharges <= 0) return;

        if (Keyboard.current.leftShiftKey.wasPressedThisFrame)
        {
            StartDash();
        }
    }

    private void StartDash()
    {
        CurrentDashCharges--;
        isDashing = true;
        dashTimer = dashDuration;

        // Durante el dash atraviesa esqueletos sin quedar encerrado
        controller.detectCollisions = false;

        // Si se está moviendo con WASD, dashea hacia ahí; si está quieto, hacia donde mira
        if (moveInput.sqrMagnitude > 0.01f)
        {
            Vector3 camForward = mainCamera.transform.forward;
            Vector3 camRight = mainCamera.transform.right;
            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();
            dashDirection = (camForward * moveInput.y + camRight * moveInput.x).normalized;
        }
        else
        {
            dashDirection = transform.forward;
        }

        transform.rotation = Quaternion.LookRotation(dashDirection);

        // Instanciar efecto de líneas de movimiento pegado al mago durante el dash
        if (dashVfxPrefab != null)
        {
            GameObject vfx = Instantiate(dashVfxPrefab, transform.position + Vector3.up * 0.9f, Quaternion.LookRotation(dashDirection));
            foreach (ParticleSystem ps in vfx.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            vfx.transform.localScale = Vector3.one * dashVfxScale;
            vfx.transform.SetParent(transform, true);
            if (vfx.GetComponent<VfxFadeOut>() == null)
                vfx.AddComponent<VfxFadeOut>();
        }
        else
        {
            SpawnVfx(landVfxPrefab, transform.position + Vector3.up * 0.1f, 0.55f);
        }

        DiabloCamera.Shake(0.1f, 0.1f, triggerHitStop: false);
    }

    private void HandleAttackInput()
    {
        if (Mouse.current == null) return;
        if (cooldownTimer > 0f) return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (TryGetMouseWorldPoint(out Vector3 clickPoint))
            {
                float distance = Vector3.Distance(transform.position, clickPoint);
                if (distance <= attackRange)
                {
                    PerformAttack(clickPoint);
                }
            }
        }
    }

    private bool TryGetMouseWorldPoint(out Vector3 point)
    {
        Vector2 mousePos = Mouse.current.position.ReadValue();
        Ray ray = mainCamera.ScreenPointToRay(mousePos);

        Plane groundPlane = new Plane(Vector3.up, transform.position);
        if (groundPlane.Raycast(ray, out float enter))
        {
            point = ray.GetPoint(enter);
            return true;
        }

        point = Vector3.zero;
        return false;
    }

    private void PerformAttack(Vector3 targetPoint)
    {
        isAttacking = true;
        attackTimer = attackDuration;
        cooldownTimer = attackCooldown;
        lastAttackPoint = targetPoint;

        Vector3 lookDir = targetPoint - transform.position;
        lookDir.y = 0f;
        if (lookDir.sqrMagnitude > 0.001f)
            attackTargetRotation = Quaternion.LookRotation(lookDir);
        else
            attackTargetRotation = transform.rotation;

        if (animator != null && animator.layerCount > upperBodyLayerIndex)
        {
            animator.Play(attackAnim, upperBodyLayerIndex, 0f);
        }

        SpawnVfx(attackVfxPrefab, targetPoint + Vector3.up * 0.05f, vfxRadiusMultiplier);
        SpawnVfx(attackBurstVfxPrefab, targetPoint + Vector3.up * 0.2f, 1f);

        DealAreaDamage(targetPoint, attackRadius, attackDamage);

        if (extraMiniLightnings > 0)
        {
            StartCoroutine(SpawnMiniLightningsRoutine(targetPoint, extraMiniLightnings));
        }
    }

    private IEnumerator SpawnMiniLightningsRoutine(Vector3 center, int count)
    {
        GameObject boltPrefab = attackBurstVfxPrefab != null ? attackBurstVfxPrefab : attackVfxPrefab;

        for (int i = 0; i < count; i++)
        {
            yield return new WaitForSeconds(0.14f);

            float angle = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(attackRadius * 0.55f, attackRadius * 1.15f);
            Vector3 miniPos = center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

            SpawnVfx(boltPrefab, miniPos + Vector3.up * 0.15f, 0.65f);
            DealAreaDamage(miniPos, attackRadius * 0.65f, attackDamage * 0.55f);
        }
    }

    private void DealAreaDamage(Vector3 center, float radius, float baseDmg)
    {
        Collider[] hitColliders = Physics.OverlapSphere(center, radius);
        HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();

        foreach (Collider col in hitColliders)
        {
            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target != null && !target.IsDead && target.Team != health.Team && damagedTargets.Add(target))
            {
                float finalDmg = stats.RollDamage(baseDmg, isClickAttack: true, out bool isCrit);
                target.TakeDamage(finalDmg, isCrit);
            }
        }
    }

    private void MoveAndJump()
    {
        // Si está en medio de un Dash, se desplaza horizontalmente a toda velocidad
        if (isDashing)
        {
            controller.Move(dashDirection * (dashSpeed * Time.deltaTime));
            return;
        }

        bool grounded = controller.isGrounded;

        if (grounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
            airTime = 0f;

            if (isJumping || isFalling)
            {
                isJumping = false;
                isFalling = false;
                landingTimer = landingDuration;
                PlayBaseAnimation(jumpEndAnim, 0.08f, forceRestart: true);
                SpawnVfx(landVfxPrefab, transform.position + Vector3.up * 0.05f, 0.4f);
            }
        }
        else if (!grounded)
        {
            airTime += Time.deltaTime;

            if (!isFalling && ((isJumping && verticalVelocity <= 0f) || (!isJumping && airTime > 0.15f)))
            {
                isFalling = true;
                PlayBaseAnimation(jumpAirAnim, 0.12f);
            }
        }

        if (grounded && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            isJumping = true;
            isFalling = false;
            landingTimer = 0f;
            PlayBaseAnimation(jumpStartAnim, 0.05f, forceRestart: true);
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 moveVector = Vector3.zero;

        if (moveInput.sqrMagnitude > 0.01f)
        {
            Vector3 camForward = mainCamera.transform.forward;
            Vector3 camRight = mainCamera.transform.right;
            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();

            Vector3 moveDir = (camForward * moveInput.y + camRight * moveInput.x).normalized;
            float currentSpeed = isAttacking ? moveSpeed * attackMoveMultiplier : moveSpeed;
            moveVector = moveDir * currentSpeed;

            if (!isAttacking)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
            }
        }

        if (isAttacking)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, attackTargetRotation, attackRotationSpeed * Time.deltaTime);
        }

        moveVector.y = verticalVelocity;
        controller.Move(moveVector * Time.deltaTime);
    }

    private void UpdateAnimation()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;

        if (animator.layerCount > upperBodyLayerIndex)
        {
            float targetWeight = (isAttacking && !isDead) ? 1f : 0f;
            float currentWeight = animator.GetLayerWeight(upperBodyLayerIndex);
            float blendSpeed = isAttacking ? 20f : 10f;
            animator.SetLayerWeight(upperBodyLayerIndex, Mathf.Lerp(currentWeight, targetWeight, blendSpeed * Time.deltaTime));
        }

        if (isJumping || isFalling || landingTimer > 0f) return;

        bool isMoving = isDashing || moveInput.sqrMagnitude > 0.01f;
        PlayBaseAnimation(isMoving ? runAnim : idleAnim, 0.1f);
    }

    private void PlayBaseAnimation(string animName, float transition = 0.1f, bool forceRestart = false)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (!forceRestart && currentAnim == animName) return;

        currentAnim = animName;
        animator.CrossFadeInFixedTime(animName, transition, 0, 0f);
    }

    private void SpawnVfx(GameObject prefab, Vector3 pos, float scale = 1f)
    {
        if (prefab == null) return;
        GameObject vfx = Instantiate(prefab, pos, prefab.transform.rotation);
        vfx.transform.localScale *= scale;
        if (vfx.GetComponent<VfxFadeOut>() == null)
            vfx.AddComponent<VfxFadeOut>();
    }

    [ContextMenu("Probar Muerte")]
    public void Die()
    {
        if (isDead) return;
        isDead = true;
        isAttacking = false;
        isJumping = false;
        isFalling = false;
        isDashing = false;
        controller.detectCollisions = true;

        if (animator != null && animator.layerCount > upperBodyLayerIndex)
            animator.SetLayerWeight(upperBodyLayerIndex, 0f);

        PlayBaseAnimation(dieAnim, 0.1f, forceRestart: true);
    }

    [ContextMenu("Revivir")]
    public void Revive()
    {
        isDead = false;
        isJumping = false;
        isFalling = false;
        isDashing = false;
        controller.detectCollisions = true;
        if (health != null) health.Initialize(health.MaxHealth);
        PlayBaseAnimation(idleAnim, 0.1f, forceRestart: true);
    }

    // Mejoras
    public void UpgradeCooldown(float mult) => attackCooldown = Mathf.Max(0.16f, attackCooldown * mult);
    public void UpgradeMoveSpeed(float mult) => moveSpeed *= mult;
    public void UpgradeRange(float mult) => attackRange *= mult;
    public void AddMiniLightnings(int count) => extraMiniLightnings += count;
    public void UpgradeRadius(float mult)
    {
        attackRadius *= mult;
        vfxRadiusMultiplier *= mult;
    }
    public void UpgradeDash()
    {
        maxDashCharges = Mathf.Min(6, maxDashCharges + 1);
        CurrentDashCharges = Mathf.Min(maxDashCharges, CurrentDashCharges + 1);
        dashRechargeTime *= 0.82f;
    }
}