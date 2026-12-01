using System;
using UnityEngine;

public class Health : MonoBehaviour, IDamageable
{
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float armor = 0f;       // Reduce el daño recibido
    [SerializeField] private float healthRegen = 0f; // Vida curada por segundo
    [SerializeField] private Team team = Team.Neutral;

    public Team Team => team;
    public float CurrentHealth { get; private set; }
    public float MaxHealth => maxHealth;
    public float Armor => armor;
    public float HealthRegen => healthRegen;
    public bool IsDead => CurrentHealth <= 0f;

    public event Action<float, float> OnHealthChanged;
    public event Action<float> OnDamaged;
    public event Action<float, bool> OnDamagedDetailed; // Incluye si fue Crítico
    public event Action OnDied;

    private void Awake()
    {
        CurrentHealth = maxHealth;
    }

    private void Update()
    {
        if (!IsDead && healthRegen > 0f && CurrentHealth < maxHealth)
        {
            Heal(healthRegen * Time.deltaTime);
        }
    }

    public void SetTeam(Team newTeam) => team = newTeam;

    public void Initialize(float newMaxHealth)
    {
        maxHealth = newMaxHealth;
        CurrentHealth = maxHealth;
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    public void TakeDamage(float amount, bool isCrit = false)
    {
        if (IsDead || amount <= 0f) return;

        // Fórmula clásica de Armadura: 25 de armadura reduce 20% el daño, 100 reduce 50%
        float damageMultiplier = 100f / (100f + Mathf.Max(0f, armor));
        float finalDamage = Mathf.Max(1f, amount * damageMultiplier);

        CurrentHealth = Mathf.Max(0f, CurrentHealth - finalDamage);
        OnDamaged?.Invoke(finalDamage);
        OnDamagedDetailed?.Invoke(finalDamage, isCrit);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

        if (CurrentHealth <= 0f)
        {
            OnDied?.Invoke();
        }
    }

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;

        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    public void UpgradeMaxHealth(float bonusHp)
    {
        maxHealth += bonusHp;
        Heal(bonusHp);
    }

    public void UpgradeArmor(float bonusArmor) => armor += bonusArmor;
    public void UpgradeRegen(float bonusRegenPerSec) => healthRegen += bonusRegenPerSec;
}