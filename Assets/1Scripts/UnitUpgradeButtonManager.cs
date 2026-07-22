using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class UnitUpgradeButtonManager : MonoBehaviour
{
    public enum UnitType { Spearer, Archer, Knight, Mage }

    [Header("Unit Type")]
    [SerializeField] private UnitType unitType;

    [Header("Upgrade Cost")]
    [SerializeField] private int diamondCost = 100;

    [Header("Stat Increases")]
    [SerializeField] private int healthIncrease = 10;
    [SerializeField] private int attackIncrease = 2;
    [Range(0f, 0.5f)]
    [SerializeField] private float cooldownReduction = 0.05f;

    [Header("Diamond Animation")]
    [SerializeField] private CurrencyAnimator diamondAnimator;
    [SerializeField] private RectTransform currencyEndRect;

    [Header("Audio")]
    [SerializeField] private AudioClip upgradeSound;

    [Header("Optional UI")]
    [SerializeField] private TextMeshProUGUI costText;

    private Button button;
    private AudioSource audioSource;
    private bool isUpgrading = false;

    private void Awake()
    {
        button = GetComponent<Button>();
        audioSource = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();
        if (button != null)
            button.onClick.AddListener(OnUpgradeButtonClick);

        if (diamondAnimator == null)
        {
            GameObject diamondObj = GameObject.FindGameObjectWithTag("DiamondAnimator");
            if (diamondObj != null)
                diamondAnimator = diamondObj.GetComponent<CurrencyAnimator>();
            else
                Debug.LogWarning("[UnitUpgradeButtonManager] No 'DiamondAnimator' tagged GameObject found.");
        }

        UpdateCostDisplay();
    }

    private void UpdateCostDisplay()
    {
        if (costText != null)
            costText.text = diamondCost.ToString();
    }

    private void OnUpgradeButtonClick()
    {
        if (isUpgrading) return;
        if (EconomyManager.Instance == null) return;

        if (EconomyManager.Instance.GetDiamonds() < diamondCost) return;

        isUpgrading = true;
        button.interactable = false;

        ApplyUpgradeToUnitType();
        PlayerPrefs.Save();

        Debug.Log($"[Upgrade] New {unitType} stats - Health: {GetSavedHealth()}, Attack: {GetSavedAttack()}, Cooldown: {GetSavedCooldown():F2}");

        if (diamondAnimator != null && currencyEndRect != null)
        {
            EconomyManager.AddAnimationLock();
            diamondAnimator.Play(diamondCost, currencyEndRect,
                onFirstArrival: null,
                onAllArrived: () => { BlacksmithPanelManager.Instance?.RefreshAllUnitStats(); },
                onBurstComplete: () =>
                {
                    EconomyManager.RemoveAnimationLock();
                    StartCoroutine(DelayedRespawn());
                    isUpgrading = false;
                    button.interactable = true;
                });
        }
        else
        {
            // fallback if no animator
            isUpgrading = false;
            button.interactable = true;
        }

        float totalAnimDuration = 0f;
        if (diamondAnimator != null)
        {
            float spawnWindow = diamondAnimator.SpawnStagger * (diamondCost - 1);
            totalAnimDuration = spawnWindow + diamondAnimator.BurstDuration + diamondAnimator.MaxChaseDuration * 0.5f;
        }
        EconomyManager.Instance.SpendCurrencyAnimated(diamondCost, totalAnimDuration, true);
        if (upgradeSound != null && audioSource != null) audioSource.PlayOneShot(upgradeSound);
    }

    private IEnumerator DelayedRespawn()
    {
        yield return new WaitForSeconds(0.2f); // 200ms delay ensures PlayerPrefs is written
        if (GameManager.Instance != null)
            GameManager.Instance.RespawnUnits();
    }

    private void ApplyUpgradeToUnitType()
    {
        switch (unitType)
        {
            case UnitType.Spearer:
                Upgrade(
                    PrefsManager.LoadSpearerHealth, PrefsManager.SaveSpearerHealth,
                    PrefsManager.LoadSpearerAttack, PrefsManager.SaveSpearerAttack,
                    PrefsManager.LoadSpearerCooldownMultiplier, PrefsManager.SaveSpearerCooldownMultiplier);
                break;
            case UnitType.Archer:
                Upgrade(
                    PrefsManager.LoadArcherHealth, PrefsManager.SaveArcherHealth,
                    PrefsManager.LoadArcherAttack, PrefsManager.SaveArcherAttack,
                    PrefsManager.LoadArcherCooldownMultiplier, PrefsManager.SaveArcherCooldownMultiplier);
                break;
            case UnitType.Knight:
                Upgrade(
                    PrefsManager.LoadKnightHealth, PrefsManager.SaveKnightHealth,
                    PrefsManager.LoadKnightAttack, PrefsManager.SaveKnightAttack,
                    PrefsManager.LoadKnightCooldownMultiplier, PrefsManager.SaveKnightCooldownMultiplier);
                break;
            case UnitType.Mage:
                Upgrade(
                    PrefsManager.LoadMageHealth, PrefsManager.SaveMageHealth,
                    PrefsManager.LoadMageAttack, PrefsManager.SaveMageAttack,
                    PrefsManager.LoadMageCooldownMultiplier, PrefsManager.SaveMageCooldownMultiplier);
                break;
        }
    }

    private void Upgrade(
        System.Func<int> loadHealth, System.Action<int> saveHealth,
        System.Func<int> loadAttack, System.Action<int> saveAttack,
        System.Func<float> loadCooldown, System.Action<float> saveCooldown)
    {
        int newHealth = loadHealth() + healthIncrease;
        int newAttack = loadAttack() + attackIncrease;
        float newCooldown = Mathf.Clamp(loadCooldown() - cooldownReduction, 0.3f, 1f);

        saveHealth(newHealth);
        saveAttack(newAttack);
        saveCooldown(newCooldown);
    }

    // Helper methods for debug logging
    private int GetSavedHealth()
    {
        switch (unitType)
        {
            case UnitType.Spearer: return PrefsManager.LoadSpearerHealth();
            case UnitType.Archer: return PrefsManager.LoadArcherHealth();
            case UnitType.Knight: return PrefsManager.LoadKnightHealth();
            case UnitType.Mage: return PrefsManager.LoadMageHealth();
            default: return 0;
        }
    }

    private int GetSavedAttack()
    {
        switch (unitType)
        {
            case UnitType.Spearer: return PrefsManager.LoadSpearerAttack();
            case UnitType.Archer: return PrefsManager.LoadArcherAttack();
            case UnitType.Knight: return PrefsManager.LoadKnightAttack();
            case UnitType.Mage: return PrefsManager.LoadMageAttack();
            default: return 0;
        }
    }

    private float GetSavedCooldown()
    {
        switch (unitType)
        {
            case UnitType.Spearer: return PrefsManager.LoadSpearerCooldownMultiplier();
            case UnitType.Archer: return PrefsManager.LoadArcherCooldownMultiplier();
            case UnitType.Knight: return PrefsManager.LoadKnightCooldownMultiplier();
            case UnitType.Mage: return PrefsManager.LoadMageCooldownMultiplier();
            default: return 1f;
        }
    }
}