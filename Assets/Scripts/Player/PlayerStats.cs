using UnityEngine;

public class PlayerStats : MonoBehaviour
{
    [Header("Multiplicadores de Daño")]
    [SerializeField] private float clickDamageMultiplier = 1f;
    [SerializeField] private float spellDamageMultiplier = 1f; // Biblia, Terraprisma, etc.

    [Header("Crítico")]
    [SerializeField] private float critChance = 0.10f;     // 10% base
    [SerializeField] private float critMultiplier = 2.0f;  // Daño x2

    public float ClickDamageMultiplier => clickDamageMultiplier;
    public float SpellDamageMultiplier => spellDamageMultiplier;
    public float CritChance => critChance;
    public float CritMultiplier => critMultiplier;

    public float RollDamage(float baseDamage, bool isClickAttack, out bool isCrit)
    {
        float mult = isClickAttack ? clickDamageMultiplier : spellDamageMultiplier;
        float dmg = baseDamage * mult;

        isCrit = Random.value < critChance;
        if (isCrit)
            dmg *= critMultiplier;

        return dmg;
    }

    public void UpgradeClickDamage(float factor) => clickDamageMultiplier *= factor;
    public void UpgradeSpellDamage(float factor) => spellDamageMultiplier *= factor;
    public void UpgradeCritChance(float bonusChance) => critChance = Mathf.Min(1f, critChance + bonusChance);
    public void UpgradeCritDamage(float bonusMult) => critMultiplier += bonusMult;
}