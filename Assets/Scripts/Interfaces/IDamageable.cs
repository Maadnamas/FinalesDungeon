public enum Team
{
    Player,
    Enemy,
    Neutral // Barriles, cajas o cristales: les puede pegar cualquiera
}

public interface IDamageable
{
    Team Team { get; }
    bool IsDead { get; }
    void TakeDamage(float amount);
}