using UnityEngine;
using System.Collections.Generic;
using TMPro;

/// <summary>
/// Manages debug and testing features including forced battles, enemy respawning,
/// preference resetting, and FPS monitoring.
/// </summary>
public class TestManager : MonoBehaviour
{
    #region Singleton
    public static TestManager Instance { get; private set; }
    #endregion

    #region Serialized Fields
    [Header("Debug / Testing")]
    [SerializeField] private bool forceBattle;
    [SerializeField] private bool allowEnemyRespawn;
    [SerializeField] private bool resetPrefs;
    [SerializeField] private bool fPSCounter;
    [SerializeField] private bool forceSpeech;

    [Header("Difficulty Debug")]
    [SerializeField] private bool resetEnemyScalingToOne;

    [Header("Economy Debug")]
    [SerializeField] private bool add50Coins;
    [SerializeField] private bool add25Diamonds;
    #endregion

    #region Private Fields
    private int frameCount = 0;
    private float deltaTime = 0.0f;
    private float fps = 0.0f;
    private float updateInterval = 0.5f;
    private GUIStyle style;

    // --- NEW: track previous state of allowEnemyRespawn ---
    private bool previousAllowEnemyRespawn;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        InitializeSingleton();
    }

    private void Start()
    {
        InitializeGUIStyle();
        previousAllowEnemyRespawn = allowEnemyRespawn; // initialise
    }

    private void Update()
    {
        HandlePreferenceReset();
        UpdateFPSCounter();
        HandleEconomyDebug();
        HandleForceSpeech();

        // --- NEW: detect toggle change for enemy respawn ---
        if (allowEnemyRespawn && !previousAllowEnemyRespawn)
        {
            if (GameManager.Instance != null)
                GameManager.Instance.SetupDebugEvening();
        }
        if (!allowEnemyRespawn && previousAllowEnemyRespawn)
        {
            GameManager.DebugForceEvening = false;
            Debug.Log("[TestManager] Debug evening mode disabled.");
        }
        previousAllowEnemyRespawn = allowEnemyRespawn;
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
    }
    #endregion

    #region GUI Initialization
    private void InitializeGUIStyle()
    {
        style = new GUIStyle();
        style.fontSize = Mathf.Max(Screen.height / 50, 25);
        style.normal.textColor = Color.white;
        style.alignment = TextAnchor.UpperLeft;
    }
    #endregion

    #region Public Methods

    public bool IsForceBattleEnabled() => forceBattle;

    public bool IsEnemyRespawnEnabled() => allowEnemyRespawn;

    public bool IsEnemyScalingResetToOne() => resetEnemyScalingToOne;
    #endregion

    #region Preference Management
    private void HandlePreferenceReset()
    {
        if (resetPrefs)
        {
            ResetAllPrefs();
            resetPrefs = false;
        }
    }

    private void ResetAllPrefs()
    {
        Object.FindAnyObjectByType<ChoreButtonOrderManager>()?.ClearAllButtons();
        Object.FindAnyObjectByType<RewardButtonOrderManager>()?.ClearAllButtons();

        PrefsManager.DeleteAllData();

        GameManager.Instance?.RestoreDefaultUnitStats();

        EconomyManager.Instance?.ResetEconomy();
        GameManager.battleActive = false;
        DailyWrapup.Instance?.HardReset();

        BlacksmithPanelManager.Instance?.RefreshAllUnitStats();

        Debug.Log("Hard PlayerPrefs reset complete.");
    }

    private void HandleForceSpeech()
    {
        if (forceSpeech)
        {
            forceSpeech = false;
            TownieDialogManager.TriggerRandomSpeech();
        }
    }
    #endregion

    #region FPS Counter
    private void UpdateFPSCounter()
    {
        frameCount++;
        deltaTime += Time.unscaledDeltaTime;

        if (deltaTime > updateInterval)
        {
            fps = frameCount / deltaTime;
            frameCount = 0;
            deltaTime = 0;
        }
    }

    private void OnGUI()
    {
        if (!fPSCounter) return;

        string fpsText = $"FPS: {fps:F1}";
        Rect rect = new Rect(10, 10, 200, 40);
        GUI.Label(rect, fpsText, style);
    }
    #endregion

    #region Economy Debug
    private void HandleEconomyDebug()
    {
        if (EconomyManager.Instance == null)
            return;

        if (add50Coins)
        {
            EconomyManager.Instance.AddCoins(50);
            add50Coins = false;
        }

        if (add25Diamonds)
        {
            EconomyManager.Instance.AddDiamonds(25);
            add25Diamonds = false;
        }
    }
    #endregion
}