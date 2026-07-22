using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class SettingsPanelManager : MonoBehaviour
{
    [Header("Event Time Settings")]
    [SerializeField] private Slider eventTimeSlider;
    [Range(5, 22)]
    [SerializeField] private int minEventHour = 17;
    [Range(5, 22)]
    [SerializeField] private int maxEventHour = 22;
    private int currentEventHour;

    [Header("Mutual Exclusion")]
    [SerializeField] private GameObject helpPanel;

    // NEW: Reset button
    [Header("Reset Button")]
    [SerializeField] private Button resetButton;

    // NEW: Ruler configuration buttons
    [Header("Ruler Configuration")]
    [SerializeField] private Button kingOnlyButton;
    [SerializeField] private Button queenOnlyButton;
    [SerializeField] private Button kingAndQueenButton;
    [SerializeField] private Button kingAndKingButton;
    [SerializeField] private Button queenAndQueenButton;

    private void OnEnable()
    {
        // Close Help panel if it is open
        if (helpPanel != null && helpPanel.activeSelf)
        {
            helpPanel.SetActive(false);
        }

        LoadAndApplyEventTime();
        if (eventTimeSlider != null)
        {
            eventTimeSlider.wholeNumbers = true;
            eventTimeSlider.onValueChanged.AddListener(OnEventTimeSliderChanged);
        }

        // Register reset button listener
        if (resetButton != null)
        {
            resetButton.onClick.AddListener(OnResetButtonPressed);
        }

        // Register ruler button listeners
        RegisterRulerButtons();
        HighlightCurrentRulerSelection();
    }

    private void OnDisable()
    {
        if (eventTimeSlider != null)
            eventTimeSlider.onValueChanged.RemoveListener(OnEventTimeSliderChanged);

        // Remove reset button listener
        if (resetButton != null)
            resetButton.onClick.RemoveListener(OnResetButtonPressed);

        // Remove ruler button listeners to prevent them stacking on every open
        if (kingOnlyButton != null) kingOnlyButton.onClick.RemoveAllListeners();
        if (queenOnlyButton != null) queenOnlyButton.onClick.RemoveAllListeners();
        if (kingAndQueenButton != null) kingAndQueenButton.onClick.RemoveAllListeners();
        if (kingAndKingButton != null) kingAndKingButton.onClick.RemoveAllListeners();
        if (queenAndQueenButton != null) queenAndQueenButton.onClick.RemoveAllListeners();
    }

    private void LoadAndApplyEventTime()
    {
        currentEventHour = PrefsManager.LoadEventTime();
        currentEventHour = Mathf.Clamp(currentEventHour, minEventHour, maxEventHour);

        if (eventTimeSlider != null)
        {
            eventTimeSlider.minValue = minEventHour;
            eventTimeSlider.maxValue = maxEventHour;
            eventTimeSlider.wholeNumbers = true;
            eventTimeSlider.value = currentEventHour;
        }
    }

    private void OnEventTimeSliderChanged(float value)
    {
        int newHour = Mathf.RoundToInt(value);
        newHour = Mathf.Clamp(newHour, minEventHour, maxEventHour);

        if (newHour == currentEventHour) return;

        currentEventHour = newHour;
        ApplyEventTime(currentEventHour);
        PrefsManager.SaveEventTime(currentEventHour);

        // --- Only clear battle flags if the player hasn't fought today ---
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (PrefsManager.LoadCountdownCompletedDate() == today && !PrefsManager.LoadBattleCompleted())
        {
            // The event hour changed before the battle happened – safe to reset.
            PrefsManager.SaveBattleCompleted(false);
            PrefsManager.SaveBattleTriggered(false);
            Debug.Log("Settings: Cleared today's battle flags because event hour changed before battle.");
        }
        else if (PrefsManager.LoadBattleCompleted())
        {
            // Battle already happened today – do NOT allow another battle.
            Debug.Log("Settings: Battle already completed today. Event hour change will not reset battle state.");
        }
        // --- end of new code ---

        if (GameManager.Instance != null)
            GameManager.Instance.RefreshEnemyState();
    }

    private void ApplyEventTime(int hour)
    {
        if (GameManager.Instance != null)
            GameManager.Instance.SetEventTime(hour);
        else
            Debug.LogWarning("GameManager.Instance is null – event time not applied.");
    }

    // NEW: Reset button functionality
    private void OnResetButtonPressed()
    {
        ResetAllPrefs();
    }

    private void ResetAllPrefs()
    {
        UnityEngine.Object.FindFirstObjectByType<ChoreButtonOrderManager>()?.ClearAllButtons();
        UnityEngine.Object.FindFirstObjectByType<RewardButtonOrderManager>()?.ClearAllButtons();

        // NEW: destroy any live enemy before wiping prefs, so state and scene agree
        foreach (var enemy in GameObject.FindGameObjectsWithTag("Enemy"))
            Destroy(enemy);

        PrefsManager.DeleteAllData();

        GameManager.Instance?.RestoreDefaultUnitStats();
        EconomyManager.Instance?.ResetEconomy();
        GameManager.battleActive = false;
        DailyWrapup.Instance?.HardReset();
        BlacksmithPanelManager.Instance?.RefreshAllUnitStats();

        Debug.Log("Hard PlayerPrefs reset complete via Settings Panel.");
    }

    #region Ruler Configuration Methods
    private void RegisterRulerButtons()
    {
        if (kingOnlyButton != null)
            kingOnlyButton.onClick.AddListener(() => SetRulerOption(TownManager.RulerOption.KingOnly));
        if (queenOnlyButton != null)
            queenOnlyButton.onClick.AddListener(() => SetRulerOption(TownManager.RulerOption.QueenOnly));
        if (kingAndQueenButton != null)
            kingAndQueenButton.onClick.AddListener(() => SetRulerOption(TownManager.RulerOption.KingAndQueen));
        if (kingAndKingButton != null)
            kingAndKingButton.onClick.AddListener(() => SetRulerOption(TownManager.RulerOption.KingAndKing));
        if (queenAndQueenButton != null)
            queenAndQueenButton.onClick.AddListener(() => SetRulerOption(TownManager.RulerOption.QueenAndQueen));
    }

    private void SetRulerOption(TownManager.RulerOption option)
    {
        if (TownManager.Instance != null)
            TownManager.Instance.SetRulerConfig(option);
        HighlightCurrentRulerSelection();
    }

    private void HighlightCurrentRulerSelection()
    {
        if (TownManager.Instance == null) return;
        TownManager.RulerOption current = TownManager.Instance.GetCurrentRulerConfig();

        // Reset all button scales
        ResetButtonHighlight();

        Button activeButton = null;
        switch (current)
        {
            case TownManager.RulerOption.KingOnly: activeButton = kingOnlyButton; break;
            case TownManager.RulerOption.QueenOnly: activeButton = queenOnlyButton; break;
            case TownManager.RulerOption.KingAndQueen: activeButton = kingAndQueenButton; break;
            case TownManager.RulerOption.KingAndKing: activeButton = kingAndKingButton; break;
            case TownManager.RulerOption.QueenAndQueen: activeButton = queenAndQueenButton; break;
        }

        if (activeButton != null)
        {
            activeButton.transform.localScale = Vector3.one * 1.05f;
        }
    }

    private void ResetButtonHighlight()
    {
        Button[] buttons = { kingOnlyButton, queenOnlyButton, kingAndQueenButton, kingAndKingButton, queenAndQueenButton };
        foreach (var btn in buttons)
        {
            if (btn != null)
                btn.transform.localScale = Vector3.one;
        }
    }
    #endregion
}