public enum Team
{
    Player,
    Enemy,
    Neutral
}

public interface IDamageable
{
    Team Team { get; }
    bool IsDead { get; }
    void TakeDamage(float amount, bool isCrit = false);
}