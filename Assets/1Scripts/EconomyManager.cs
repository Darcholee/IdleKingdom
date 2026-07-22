using UnityEngine;
using TMPro;
using System;
using System.Collections;

public class EconomyManager : MonoBehaviour
{
    #region Singleton
    public static EconomyManager Instance { get; private set; }
    #endregion

    #region Serialized Fields
    [Header("Currency Display")]
    [SerializeField] private TextMeshProUGUI coinsText;
    [SerializeField] private TextMeshProUGUI diamondsText;

    [Header("UI References")]
    [SerializeField] private GameObject marketCanvas;
    [SerializeField] private GameObject blackSmithCanvas;

    [Header("Base Reward Settings")]
    [SerializeField] private int baseCoinsReward = 50;
    [SerializeField] private int baseDiamondsReward = 5;
    #endregion

    #region Events
    public event Action<int> OnCoinsChanged;
    public event Action<int> OnDiamondsChanged;
    public event Action<int, int> OnRewardEarned;
    public event Action<int> OnWinStreakChanged;
    public event Action<int> OnLossStreakChanged;
    #endregion

    #region Constants
    private const string CoinsKey = "PlayerCoins";
    private const string DiamondsKey = "PlayerDiamonds";
    private const string WinStreakKey = "WinStreak";
    private const string LossStreakKey = "LossStreak";
    private const string TotalWinsKey = "TotalWins";
    private const string TotalLossesKey = "TotalLosses";
    #endregion

    #region Private Fields
    private int currentCoins;
    private int currentDiamonds;
    private int currentWinStreak;
    private int currentLossStreak;
    private int totalWins;
    private int totalLosses;
    #endregion

    #region Currency Animation Lock (NEW)
    private static int _currencyAnimationCount = 0;

    /// <summary>
    /// Returns true if any currency animation (coins/diamonds) is currently playing.
    /// </summary>
    public static bool IsCurrencyAnimationPlaying => _currencyAnimationCount > 0;

    /// <summary>
    /// Call when a currency animation starts. Increments the lock counter.
    /// </summary>
    public static void AddAnimationLock()
    {
        _currencyAnimationCount++;
    }

    /// <summary>
    /// Call when a currency animation finishes. Decrements the lock counter.
    /// </summary>
    public static void RemoveAnimationLock()
    {
        if (_currencyAnimationCount > 0)
            _currencyAnimationCount--;
    }
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        InitializeSingleton();
    }

    private void Start()
    {
        LoadEconomyData();
        UpdateAllDisplays();
    }
    #endregion

    #region Singleton Management
    private void InitializeSingleton()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }
    #endregion

    #region Currency Management
    public void AddCoins(int amount)
    {
        if (amount <= 0) return;

        currentCoins += amount;
        SaveAndNotifyCurrencyChange(SaveCoins, UpdateCoinDisplay, OnCoinsChanged, currentCoins);
    }

    public bool SpendCoins(int amount)
    {
        if (amount <= 0) return false;
        if (currentCoins < amount) return false;

        currentCoins -= amount;
        SaveAndNotifyCurrencyChange(SaveCoins, UpdateCoinDisplay, OnCoinsChanged, currentCoins);
        return true;
    }

    public void AddDiamonds(int amount)
    {
        if (amount <= 0) return;

        currentDiamonds += amount;
        SaveAndNotifyCurrencyChange(SaveDiamonds, UpdateDiamondDisplay, OnDiamondsChanged, currentDiamonds);
    }

    public bool SpendDiamonds(int amount)
    {
        if (amount <= 0) return false;
        if (currentDiamonds < amount) return false;

        currentDiamonds -= amount;
        SaveAndNotifyCurrencyChange(SaveDiamonds, UpdateDiamondDisplay, OnDiamondsChanged, currentDiamonds);
        return true;
    }

    public void SpendCurrencyAnimated(int amount, float spawnWindowDuration, bool useDiamonds)
    {
        if (amount <= 0) return;

        StartCoroutine(AnimatedSpendCoroutine(amount, spawnWindowDuration, useDiamonds));
    }
    #endregion

    #region Battle Rewards
    public void AwardBattleRewards()
    {
        AddCoins(baseCoinsReward);
        AddDiamonds(baseDiamondsReward);
        OnRewardEarned?.Invoke(baseCoinsReward, baseDiamondsReward);
    }

    public void RecordWin()
    {
        currentWinStreak++;
        currentLossStreak = 0;
        totalWins++;
        SaveAndNotifyStreakChange();
    }

    public void RecordLoss()
    {
        currentLossStreak++;
        currentWinStreak = 0;
        totalLosses++;
        SaveAndNotifyStreakChange();
    }
    #endregion

    #region Data Access
    public int GetCoins() => currentCoins;
    public int GetDiamonds() => currentDiamonds;
    public int GetWinStreak() => currentWinStreak;
    public int GetLossStreak() => currentLossStreak;
    public int GetTotalWins() => totalWins;
    public int GetTotalLosses() => totalLosses;

    public float GetWinRate()
    {
        int totalBattles = totalWins + totalLosses;
        return totalBattles > 0 ? (float)totalWins / totalBattles : 0f;
    }
    #endregion

    #region Display Management
    private void UpdateAllDisplays()
    {
        UpdateCoinDisplay();
        UpdateDiamondDisplay();
    }

    private void UpdateCoinDisplay()
    {
        if (coinsText != null)
        {
            coinsText.text = currentCoins.ToString();
        }
    }

    private void UpdateDiamondDisplay()
    {
        if (diamondsText != null)
        {
            diamondsText.text = currentDiamonds.ToString();
        }
    }
    #endregion

    #region Data Persistence
    private void LoadEconomyData()
    {
        currentCoins = PlayerPrefs.GetInt(CoinsKey, 0);
        currentDiamonds = PlayerPrefs.GetInt(DiamondsKey, 0);
        currentWinStreak = PlayerPrefs.GetInt(WinStreakKey, 0);
        currentLossStreak = PlayerPrefs.GetInt(LossStreakKey, 0);
        totalWins = PlayerPrefs.GetInt(TotalWinsKey, 0);
        totalLosses = PlayerPrefs.GetInt(TotalLossesKey, 0);
    }

    private void SaveCoins()
    {
        PlayerPrefs.SetInt(CoinsKey, currentCoins);
        PlayerPrefs.Save();
    }

    private void SaveDiamonds()
    {
        PlayerPrefs.SetInt(DiamondsKey, currentDiamonds);
        PlayerPrefs.Save();
    }

    private void SaveStreakData()
    {
        PlayerPrefs.SetInt(WinStreakKey, currentWinStreak);
        PlayerPrefs.SetInt(LossStreakKey, currentLossStreak);
        PlayerPrefs.SetInt(TotalWinsKey, totalWins);
        PlayerPrefs.SetInt(TotalLossesKey, totalLosses);
        PlayerPrefs.Save();
    }

    public void ResetEconomy()
    {
        currentCoins = 0;
        currentDiamonds = 0;
        currentWinStreak = 0;
        currentLossStreak = 0;
        totalWins = 0;
        totalLosses = 0;

        SaveCoins();
        SaveDiamonds();
        SaveStreakData();

        UpdateAllDisplays();
    }
    #endregion

    #region Helper Methods
    private void SaveAndNotifyCurrencyChange(
        Action saveAction,
        Action updateDisplayAction,
        Action<int> notifyAction,
        int currentValue)
    {
        saveAction?.Invoke();
        updateDisplayAction?.Invoke();
        notifyAction?.Invoke(currentValue);
    }

    private void SaveAndNotifyStreakChange()
    {
        SaveStreakData();
        OnWinStreakChanged?.Invoke(currentWinStreak);
        OnLossStreakChanged?.Invoke(currentLossStreak);
    }
    #endregion

    #region Coroutines
    private IEnumerator AnimatedSpendCoroutine(int amount, float spawnWindowDuration, bool useDiamonds)
    {
        int startingAmount = useDiamonds ? currentDiamonds : currentCoins;
        int targetAmount = startingAmount - amount;

        if (startingAmount < amount)
        {
            Debug.LogWarning($"Cannot afford to spend {amount} {(useDiamonds ? "diamonds" : "coins")}!");
            yield break;
        }

        TextMeshProUGUI targetText = useDiamonds ? diamondsText : coinsText;

        if (targetText == null)
        {
            Debug.LogWarning("Currency text reference is missing!");
            yield break;
        }

        if (spawnWindowDuration > 0f)
        {
            float elapsed = 0f;

            while (elapsed < spawnWindowDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / spawnWindowDuration);

                int displayValue = Mathf.RoundToInt(Mathf.Lerp(startingAmount, targetAmount, t));
                targetText.text = displayValue.ToString();

                yield return null;
            }
        }

        targetText.text = targetAmount.ToString();

        if (useDiamonds)
        {
            currentDiamonds = targetAmount;
            SaveAndNotifyCurrencyChange(SaveDiamonds, UpdateDiamondDisplay, OnDiamondsChanged, currentDiamonds);
        }
        else
        {
            currentCoins = targetAmount;
            SaveAndNotifyCurrencyChange(SaveCoins, UpdateCoinDisplay, OnCoinsChanged, currentCoins);
        }
    }
    #endregion

    #region Debug Tools
#if UNITY_EDITOR
    [ContextMenu("Add 100 Coins")]
    private void DebugAdd100Coins()
    {
        AddCoins(100);
    }

    [ContextMenu("Add 10 Diamonds")]
    private void DebugAdd10Diamonds()
    {
        AddDiamonds(10);
    }

    [ContextMenu("Simulate Win")]
    private void DebugSimulateWin()
    {
        RecordWin();
        AwardBattleRewards();
    }

    [ContextMenu("Simulate Loss")]
    private void DebugSimulateLoss()
    {
        RecordLoss();
    }

    [ContextMenu("Reset Economy")]
    private void DebugResetEconomy()
    {
        ResetEconomy();
    }
#endif
    #endregion
}