using System;
using UnityEngine;

public class PlayerExperience : MonoBehaviour
{
    [SerializeField] private float baseXpRequired = 30f;
    [SerializeField] private float xpGrowthMultiplier = 1.35f;
    [SerializeField] private GameObject levelUpVfxPrefab; // <- Arrastrá "vfx_Heal_01"

    public int CurrentLevel { get; private set; } = 1;
    public float CurrentXp { get; private set; }
    public float XpToNextLevel { get; private set; }

    public event Action<float, float, int> OnXpChanged; // (actual, requerido, nivel)
    public event Action<int> OnLevelUp;

    private void Awake()
    {
        XpToNextLevel = baseXpRequired;
    }

    public void AddXp(float amount)
    {
        if (amount <= 0f) return;

        CurrentXp += amount;

        while (CurrentXp >= XpToNextLevel)
        {
            CurrentXp -= XpToNextLevel;
            CurrentLevel++;
            XpToNextLevel = Mathf.Round(XpToNextLevel * xpGrowthMultiplier);

            if (levelUpVfxPrefab != null)
            {
                GameObject vfx = Instantiate(levelUpVfxPrefab, transform.position, levelUpVfxPrefab.transform.rotation);
                vfx.transform.SetParent(transform, true);
                if (vfx.GetComponent<VfxFadeOut>() == null)
                    vfx.AddComponent<VfxFadeOut>();
            }

            OnLevelUp?.Invoke(CurrentLevel);
        }

        OnXpChanged?.Invoke(CurrentXp, XpToNextLevel, CurrentLevel);
    }
}