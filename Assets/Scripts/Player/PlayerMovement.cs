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

    [Header("Ataque con Mouse (Área efectiva)")]
    [SerializeField] private float attackDamage = 25f;
    [SerializeField] private float attackRange = 6f;
    [SerializeField] private float attackRadius = 2f;
    [SerializeField] private float attackDuration = 0.55f;
    [SerializeField] private float attackCooldown = 0.7f;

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

    public float AttackRange => attackRange;
    public float AttackRadius => attackRadius;

    private CharacterController controller;
    private Health health;
    private Camera mainCamera;

    private Vector2 moveInput;
    private float verticalVelocity;
    private string currentAnim;
    private Quaternion attackTargetRotation;

    private bool isDead;
    private bool isAttacking;
    private bool isJumping;
    private bool isFalling;
    private float airTime;
    private float attackTimer;
    private float cooldownTimer;
    private float landingTimer;
    private Vector3 lastAttackPoint;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        health.SetTeam(Team.Player);

        mainCamera = Camera.main;
        attackTargetRotation = transform.rotation;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        if (health != null)
            health.OnDied += Die;
    }

    private void OnDisable()
    {
        if (health != null)
            health.OnDied -= Die;
    }

    private void Update()
    {
        if (isDead) return;

        UpdateTimers();
        ReadInput();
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

    private void HandleAttackInput()
    {
        if (Mouse.current == null) return;
        if (isAttacking || cooldownTimer > 0f) return;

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

        SpawnVfx(attackVfxPrefab, targetPoint + Vector3.up * 0.05f, 1f);
        SpawnVfx(attackBurstVfxPrefab, targetPoint + Vector3.up * 0.2f, 0.6f);

        // Detección 100% por contrato de interfaz IDamageable (sin LayerMasks)
        Collider[] hitColliders = Physics.OverlapSphere(targetPoint, attackRadius);
        HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();

        foreach (Collider col in hitColliders)
        {
            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target != null && !target.IsDead && target.Team != health.Team && damagedTargets.Add(target))
            {
                target.TakeDamage(attackDamage);
            }
        }
    }

    private void MoveAndJump()
    {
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

        bool isMoving = moveInput.sqrMagnitude > 0.01f;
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
        if (health != null) health.Initialize(health.MaxHealth);
        PlayBaseAnimation(idleAnim, 0.1f, forceRestart: true);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(lastAttackPoint, attackRadius);
    }
}