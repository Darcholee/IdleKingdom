using UnityEngine;
using TMPro;
using System.Collections;

public class BlacksmithPanelManager : MonoBehaviour
{
    #region Singleton
    public static BlacksmithPanelManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }
    #endregion

    [Header("Spearer Stats")]
    [SerializeField] private TextMeshProUGUI spearerStatsText;
    [Header("Archer Stats")]
    [SerializeField] private TextMeshProUGUI archerStatsText;
    [Header("Knight Stats")]
    [SerializeField] private TextMeshProUGUI knightStatsText;
    [Header("Mage Stats")]
    [SerializeField] private TextMeshProUGUI mageStatsText;

    [Header("Unit Prefabs (assign in Inspector for base stat defaults)")]
    [SerializeField] private UnitManager spearerPrefab;
    [SerializeField] private UnitManager archerPrefab;
    [SerializeField] private UnitManager knightPrefab;
    [SerializeField] private UnitManager magePrefab;

    private void Start()
    {
        WriteBaseStatsToPrefs();
        StartCoroutine(RefreshStatsNextFrame());
    }

    private IEnumerator RefreshStatsNextFrame()
    {
        yield return null; // Wait one frame for UI to settle
        RefreshAllUnitStats();
    }

    private void OnEnable()
    {
        RefreshAllUnitStats();
    }

    /// <summary>
    /// Persists the prefab Inspector values as base stats in PrefsManager.
    /// Called on Start and can be called any time prefabs change.
    /// </summary>
    private void WriteBaseStatsToPrefs()
    {
        if (spearerPrefab == null || archerPrefab == null ||
            knightPrefab == null || magePrefab == null)
        {
            Debug.LogWarning("[BlacksmithPanelManager] One or more unit prefabs not assigned – base stats not saved.");
            return;
        }

        PrefsManager.SaveBaseUnitStats(
            spearerPrefab.GetMaxHealth(), spearerPrefab.GetBaseAttack(),
            archerPrefab.GetMaxHealth(), archerPrefab.GetBaseAttack(),
            knightPrefab.GetMaxHealth(), knightPrefab.GetBaseAttack(),
            magePrefab.GetMaxHealth(), magePrefab.GetBaseAttack());
    }

    /// <summary>
    /// Public wrapper so reset callers (SettingsPanelManager, TestManager) can
    /// force base stats to be written to prefs BEFORE calling DeleteAllData.
    /// This ensures DeleteAllData has real prefab values to preserve, rather
    /// than reading zeroes and leaving Load* to fall back to the hardcoded 1.
    /// </summary>
    public void WriteBaseStatsToPrefsSafe() => WriteBaseStatsToPrefs();

    // -----------------------------------------------------------------------
    // Stat display
    // -----------------------------------------------------------------------

    public void RefreshAllUnitStats()
    {
        UpdateSpearerStats();
        UpdateArcherStats();
        UpdateKnightStats();
        UpdateMageStats();
    }

    public void UpdateSpearerStats()
    {
        UpdateUnitStats(spearerStatsText, "Spearer", GetUnitStats(ChoreButtonManager.UnitType.Spearer));
    }

    public void UpdateArcherStats()
    {
        UpdateUnitStats(archerStatsText, "Archer", GetUnitStats(ChoreButtonManager.UnitType.Archer));
    }

    public void UpdateKnightStats()
    {
        UpdateUnitStats(knightStatsText, "Knight", GetUnitStats(ChoreButtonManager.UnitType.Knight));
    }

    public void UpdateMageStats()
    {
        UpdateUnitStats(mageStatsText, "Mage", GetUnitStats(ChoreButtonManager.UnitType.Mage));
    }

    private UnitStats GetUnitStats(ChoreButtonManager.UnitType unitType)
    {
        UnitStats stats = new UnitStats();
        stats.hp = GetSavedHealth(unitType);
        stats.attack = GetSavedAttackDamage(unitType);
        return stats;
    }

    private int GetSavedHealth(ChoreButtonManager.UnitType unitType)
    {
        switch (unitType)
        {
            case ChoreButtonManager.UnitType.Spearer: return PrefsManager.LoadSpearerHealth();
            case ChoreButtonManager.UnitType.Archer: return PrefsManager.LoadArcherHealth();
            case ChoreButtonManager.UnitType.Knight: return PrefsManager.LoadKnightHealth();
            case ChoreButtonManager.UnitType.Mage: return PrefsManager.LoadMageHealth();
            default: return 0;
        }
    }

    private int GetSavedAttackDamage(ChoreButtonManager.UnitType unitType)
    {
        switch (unitType)
        {
            case ChoreButtonManager.UnitType.Spearer: return PrefsManager.LoadSpearerAttack();
            case ChoreButtonManager.UnitType.Archer: return PrefsManager.LoadArcherAttack();
            case ChoreButtonManager.UnitType.Knight: return PrefsManager.LoadKnightAttack();
            case ChoreButtonManager.UnitType.Mage: return PrefsManager.LoadMageAttack();
            default: return 0;
        }
    }

    private void UpdateUnitStats(TextMeshProUGUI statsText, string unitName, UnitStats stats)
    {
        if (statsText == null) return;
        statsText.text = $"{unitName}: HP: {stats.hp} Atk: {stats.attack}";
        FitTextHeight(statsText);
    }

    private void FitTextHeight(TextMeshProUGUI text)
    {
        if (text == null) return;
        text.ForceMeshUpdate();
        RectTransform rt = text.GetComponent<RectTransform>();
        if (rt != null)
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, text.preferredHeight);
    }
}

public struct UnitStats
{
    public int hp;
    public int attack;
}