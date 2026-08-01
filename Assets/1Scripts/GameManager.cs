using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Audio;

#if UNITY_ANDROID
using Unity.Notifications.Android;
#endif

public class GameManager : MonoBehaviour
{
    #region Singleton
    public static GameManager Instance { get; private set; }
    public static bool battleActive = false;
    public static bool EssentialLoadComplete = false;
    public bool IsSpawningUnits => isSpawning;
    #endregion

    #region Serialized Fields
    // In the serialized fields section (around line 40):
    [Header("Enemy Settings")]
    [SerializeField] private GameObject[] enemyPrefabs;
    [SerializeField] private Transform morningSpawnStart;
    [SerializeField] private Transform morningSpawnEnd;
    [SerializeField] private Transform afternoonSpawnStart;
    [SerializeField] private Transform afternoonSpawnEnd;
    [SerializeField] private Transform eveningSpawnPoint;
    public Transform EveningSpawnPoint => eveningSpawnPoint;

    [Header("Time Settings")]
    [Range(0, 23)][SerializeField] private int morningHour = 6;
    [Range(0, 23)][SerializeField] private int afternoonHour = 12;
    [Range(0, 22)][SerializeField] private int defaultTargetHour = 18;
    private int currentTargetHour;
    private bool isRefreshingEnemy = false;
    private bool isSpawningEnemy = false;
    private Coroutine enemyWalkCoroutine;

    [Header("Countdown Display")]
    [SerializeField] private string countdownDefaultText = "A Monster will reach the castle in: ";
    [SerializeField] private string enemyReadyText = "Leige, there is a monster at the gate!";
    [SerializeField] private string inProgressText = "Have Faith, surely we've done enough today.";
    [SerializeField] private string afterVictoryText = "The Castle is Safe, Leige.";
    [SerializeField] private string afterDefeatText = "The enemy grows stronger...";
    [SerializeField] private TextMeshProUGUI countdownText;

    [Header("Unit UI Score Displays")]
    [SerializeField] private TextMeshProUGUI spearerText;
    [SerializeField] private TextMeshProUGUI archerText;
    [SerializeField] private TextMeshProUGUI knightText;
    [SerializeField] private TextMeshProUGUI mageText;

    [Header("Unit Spawn Zones")]
    [SerializeField] private Transform spearerZone;
    [SerializeField] private Transform archerZone;
    [SerializeField] private Transform knightZone;
    [SerializeField] private Transform mageZone;

    [Header("Unit Prefabs")]
    public GameObject spearerPrefab;
    public GameObject archerPrefab;
    public GameObject knightPrefab;
    public GameObject magePrefab;

    [Header("UI Buttons")]
    [SerializeField] private Button blackSmithButton;
    [SerializeField] private Button battleButton;
    [SerializeField] private Button marketButton;
    [SerializeField] private Sprite battleButtonNormalSprite;
    [SerializeField] private Sprite battleButtonPressedSprite;

    [Header("Audio")]
    [SerializeField] private AudioClip battleStartSound;
    [SerializeField] private AudioSource audioSource;

    [Header("UI Panel Audio")]
    [SerializeField] private AudioClip blackSmithMusicClip;
    [SerializeField] private AudioClip marketMusicClip;
    [SerializeField] private AudioSource uiAudioSource;

    [Header("Battle Button Animation")]
    [SerializeField] private Sprite[] battleAnimFrames;
    [SerializeField] private float battleAnimFrameRate = 12f;
    [SerializeField] private int battleSoundFrame = 0;

    [Header("UI Panels")]
    [SerializeField] private GameObject blackSmithUI;
    [SerializeField] private GameObject marketUI;
    [SerializeField] private ScrollRect mainScrollView;

    [Header("Button Fade Settings")]
    [SerializeField] private float triggerDistance = 100f;
    [SerializeField] private float fadeOutTime = 0.3f;
    [SerializeField] private float fadeInTime = 0.3f;

    [Header("Enemy Difficulty Scaling")]
    [Range(0.05f, 0.5f)][SerializeField] private float scalingStep = 0.1f;
    [Range(1f, 10f)][SerializeField] private float maxEnemyScaling = 5f;
    [Range(0.1f, 1.0f)][SerializeField] private float minEnemyScaling = 0.5f;

    [Header("Notification")]
    [SerializeField] private string notificationTitle = "Lord, you must defend your castle.";
    [SerializeField] private string notificationText = "Have you done enough today to defend the people?";
    #endregion

    #region Private Fields
    private DateTime targetTime;
    private DateTime midnightTime;
    private float currentDifficultyMultiplier = 1f;
    private bool checkingForOutcome = true;
    private bool hasRespawnedEnemyThisFrame = false;
    private bool lastBattleWasVictory = false;
    private ParallaxBackgroundManager parallaxManager;
    private int lastSpearer, lastArcher, lastKnight, lastMage;
    private Vector3 blackSmithStartPos, battleStartPos, marketStartPos;
    private CanvasGroup blackSmithCanvasGroup, battleCanvasGroup, marketCanvasGroup;
    private Image battleButtonImage;
    private bool isBattleButtonPressed = false;
    private bool waitForWrapupClose = false;

    private bool blackSmithButtonInRange = true;
    private bool battleButtonInRange = true;
    private bool marketButtonInRange = true;
    private Coroutine blackSmithFadeCoroutine;
    private Coroutine battleFadeCoroutine;
    private Coroutine marketFadeCoroutine;

    private GeneralButtonManager blackSmithButtonManager;
    private GeneralButtonManager marketButtonManager;

    private string lastCheckedDate = "";

    private bool isSpawning = false;
    private int activeUIPanelCount = 0;
    private AudioClip currentUIMusicClip = null;

    // NEW: Auto‑relocate enemy on time change
    private enum EnemyTimePeriod { None, Morning, Afternoon, Evening }
    private EnemyTimePeriod lastEnemyPeriod = EnemyTimePeriod.None;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        InitializeApplicationSettings();
        InitializeSingleton();
        CancelBattleNotification();
        InitializeUIAudioSource();
    }

    private void Start()
    {
        currentTargetHour = PrefsManager.LoadEventTime();
        currentTargetHour = Mathf.Clamp(currentTargetHour, 5, 22);

        InitializeGameSystems();
        StartCoroutine(SpawnAllUnitsAsync());
        StartCoroutine(InitializeCountdownAsync());
        StartCoroutine(RecordStartPositionsNextFrame());

        InitializeUnitAttackDefaults();
        InitializeUnitHealthAndCooldownDefaults();

        PrefsManager.MarkFirstLaunchComplete();

        ForceResetIfNewDay();
        StartCoroutine(StartupSequence());
    }

    private void Update()
    {
        ProcessGameUpdates();
        // NEW: Check if enemy needs to move because time of day changed
        CheckEnemyTimeOfDayChange();
    }
    #endregion

    #region Public Methods for Settings
    public void SetEventTime(int hour)
    {
        if (battleActive) return;
        hour = Mathf.Clamp(hour, 5, 22);

        // ★ Do nothing if the hour hasn't changed
        if (currentTargetHour == hour) return;

        currentTargetHour = hour;
        CalculateTargetTime();
        CancelBattleNotification();
        ScheduleBattleNotification();
        UpdateDisplay();
        RefreshEnemyState();
    }

    public float GetEventTime() => currentTargetHour;

    public void RefreshEnemyState()
    {
        if (battleActive || isRefreshingEnemy) return;
        StartCoroutine(RefreshEnemyStateCoroutine());
    }

    private IEnumerator StartupSequence()
    {
        // Wait for the heavy initialisation to finish
        // (unit spawning, enemy spawning, and any in-progress enemy refresh)
        while (isSpawning || isSpawningEnemy || isRefreshingEnemy)
        {
            yield return null;
        }

        // One extra frame to ensure all objects are fully initialised
        yield return null;

        // Signal to all secondary systems that they can now load
        EssentialLoadComplete = true;
        Debug.Log("[GameManager] Essential content loaded. Secondary systems may now start.");
    }

    private IEnumerator RefreshEnemyStateCoroutine()
    {
        // ✅ Set the flag BEFORE the first yield so no other path can sneak in
        isRefreshingEnemy = true;

        string today = GetTodayString(DateTime.Now);
        string savedDate = PrefsManager.LoadCountdownCompletedDate();
        if (savedDate != today)
        {
            PrefsManager.SaveCountdownCompletedDate("");
            PrefsManager.SaveBattleCompleted(false);
            PrefsManager.SaveBattleTriggered(false);
            Debug.Log("RefreshEnemyState: Cleared stale battle flags.");
        }

        if (enemyWalkCoroutine != null)
        {
            StopCoroutine(enemyWalkCoroutine);
            enemyWalkCoroutine = null;
        }

        // ✅ Wait for any in-progress SpawnEnemy coroutine to finish before sweeping
        while (isSpawningEnemy)
            yield return null;

        GameObject[] existingEnemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (var existingEnemy in existingEnemies)
        {
            if (existingEnemy == null) continue;
            EnemyManager em = existingEnemy.GetComponent<EnemyManager>();
            if (em != null)
                yield return StartCoroutine(em.FadeOutAndDestroy(0.2f));
            else
                Destroy(existingEnemy);
        }

        yield return null;

        yield return StartCoroutine(SpawnEnemyCoroutine(force: true));

        isRefreshingEnemy = false;
    }

    private IEnumerator SpawnEnemyCoroutine(bool force = false)
    {
        string today = GetTodayString(DateTime.Now);
        bool battleCompletedToday = PrefsManager.LoadBattleCompleted() &&
                                    PrefsManager.LoadCountdownCompletedDate() == today;
        if (battleCompletedToday)
        {
            Debug.Log("SpawnEnemyCoroutine: Battle already completed today. No new enemy will spawn.");
            yield break;
        }

        if (!force && IsDebugMode()) yield break;

        Transform spawnPoint = GetCurrentSpawnPoint();

        if (force && spawnPoint == null)
        {
            spawnPoint = eveningSpawnPoint ?? afternoonSpawnStart ?? morningSpawnStart; // CHANGED
            if (spawnPoint == null)
            {
                Debug.LogWarning("SpawnEnemyCoroutine: No spawn point assigned. Creating temporary at (0,0).");
                GameObject tempSpawn = new GameObject("TempSpawnPoint");
                tempSpawn.transform.position = Vector3.zero;
                spawnPoint = tempSpawn.transform;
            }
        }

        if (spawnPoint == null) yield break;

        string savedDate = PrefsManager.LoadEnemyDate();
        string defeatedDate = PrefsManager.LoadEnemyDefeatedDate();
        if (!force && IsEnemyDefeatedToday(today, defeatedDate, savedDate)) yield break;

        int savedIndex = PrefsManager.LoadEnemyIndex();
        int index = DetermineEnemyIndex(savedIndex, savedDate, today);

        yield return StartCoroutine(InstantiateEnemyWithDelay(index, spawnPoint));
        PrefsManager.SaveEnemyIndex(index);
    }
    #endregion

    #region Initialization (rest unchanged)
    private void InitializeApplicationSettings()
    {
        Application.targetFrameRate = 90;
        QualitySettings.vSyncCount = 0;
    }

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

    private void InitializeGameSystems()
    {
        InitializeManagers();
        InitializeUI();
        InitializeButtons();
        InitializeCanvasGroups();
        LoadLastBattleResult();
        InvokeRepeating(nameof(UpdateDisplay), 0f, 1f);

        lastCheckedDate = GetTodayString(DateTime.Now);

        if (PrefsManager.LoadBattleCompleted() && !PrefsManager.LoadPostBattleResetDone())
        {
            ResetUnitsAfterBattle();
        }
    }

    private void InitializeUnitAttackDefaults()
    {
        if (!PrefsManager.IsFirstLaunch()) return;

        int spearerAtk = GetPrefabAttackDamage(spearerPrefab);
        int archerAtk = GetPrefabAttackDamage(archerPrefab);
        int knightAtk = GetPrefabAttackDamage(knightPrefab);
        int mageAtk = GetPrefabAttackDamage(magePrefab);

        PrefsManager.SaveSpearerAttack(spearerAtk);
        PrefsManager.SaveArcherAttack(archerAtk);
        PrefsManager.SaveKnightAttack(knightAtk);
        PrefsManager.SaveMageAttack(mageAtk);
    }

    private int GetPrefabAttackDamage(GameObject prefab)
    {
        if (prefab == null) return 1;
        UnitManager unit = prefab.GetComponent<UnitManager>();
        if (unit == null) return 1;

        if (unit.GetCombatType() == UnitManager.CombatType.Melee)
        {
            var field = typeof(UnitManager).GetField("damagePerAttack",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null) return (int)field.GetValue(unit);
        }
        else
        {
            var field = typeof(UnitManager).GetField("projectileDamage",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null) return (int)field.GetValue(unit);
        }
        return 1;
    }

    private void InitializeUnitHealthAndCooldownDefaults()
    {
        if (!PrefsManager.IsFirstLaunch()) return;

        PrefsManager.SaveSpearerHealth(GetPrefabMaxHealth(spearerPrefab));
        PrefsManager.SaveArcherHealth(GetPrefabMaxHealth(archerPrefab));
        PrefsManager.SaveKnightHealth(GetPrefabMaxHealth(knightPrefab));
        PrefsManager.SaveMageHealth(GetPrefabMaxHealth(magePrefab));

        PrefsManager.SaveSpearerCooldownMultiplier(1f);
        PrefsManager.SaveArcherCooldownMultiplier(1f);
        PrefsManager.SaveKnightCooldownMultiplier(1f);
        PrefsManager.SaveMageCooldownMultiplier(1f);
    }

    private int GetPrefabMaxHealth(GameObject prefab)
    {
        if (prefab == null) return 10;
        UnitManager unit = prefab.GetComponent<UnitManager>();
        return unit != null ? unit.GetMaxHealth() : 10;
    }

    /// <summary>
    /// Re-writes the original prefab stats (health, attack, cooldown) back to
    /// PlayerPrefs. Called after a full prefs reset so units return to their
    /// pre-upgrade Inspector values instead of falling back to the hardcoded 1.
    /// </summary>
    public void RestoreDefaultUnitStats()
    {
        PrefsManager.SaveSpearerAttack(GetPrefabAttackDamage(spearerPrefab));
        PrefsManager.SaveArcherAttack(GetPrefabAttackDamage(archerPrefab));
        PrefsManager.SaveKnightAttack(GetPrefabAttackDamage(knightPrefab));
        PrefsManager.SaveMageAttack(GetPrefabAttackDamage(magePrefab));

        PrefsManager.SaveSpearerHealth(GetPrefabMaxHealth(spearerPrefab));
        PrefsManager.SaveArcherHealth(GetPrefabMaxHealth(archerPrefab));
        PrefsManager.SaveKnightHealth(GetPrefabMaxHealth(knightPrefab));
        PrefsManager.SaveMageHealth(GetPrefabMaxHealth(magePrefab));

        PrefsManager.SaveSpearerCooldownMultiplier(1f);
        PrefsManager.SaveArcherCooldownMultiplier(1f);
        PrefsManager.SaveKnightCooldownMultiplier(1f);
        PrefsManager.SaveMageCooldownMultiplier(1f);

        Debug.Log("[GameManager] Default unit stats restored from prefabs.");
    }

    private void InitializeUIAudioSource()
    {
        if (uiAudioSource == null)
        {
            GameObject go = new GameObject("UIAudioSource");
            go.transform.SetParent(transform);
            uiAudioSource = go.AddComponent<AudioSource>();
            uiAudioSource.playOnAwake = false;
            uiAudioSource.loop = true;
        }
    }
    #endregion

    #region UI Panel Audio Management
    private void PauseMainAudioAndPlayUI(AudioClip clip)
    {
        if (parallaxManager == null) return;

        if (activeUIPanelCount > 0 && currentUIMusicClip == clip)
        {
            activeUIPanelCount++;
            return;
        }

        if (activeUIPanelCount == 0)
        {
            parallaxManager.FadeAudio(0f);
        }

        uiAudioSource.Stop();
        uiAudioSource.clip = clip;
        uiAudioSource.volume = 1f;
        uiAudioSource.Play();

        currentUIMusicClip = clip;
        activeUIPanelCount++;
    }

    private void ResumeMainAudioAndStopUI()
    {
        if (parallaxManager == null) return;

        activeUIPanelCount--;
        if (activeUIPanelCount > 0) return;

        uiAudioSource.Stop();
        uiAudioSource.clip = null;
        currentUIMusicClip = null;

        parallaxManager.FadeAudio(1f);
    }
    #endregion

    #region Game Updates (unchanged)
    private void ProcessGameUpdates()
    {
        CheckForMidnightReset();
        CheckBattleOutcome();
        HandleEnemyRespawnDebug();
        MonitorUnitChanges();
        UpdateUnitScoreUI();
        UpdateButtonFades();
        UpdateBattleButtonState();
        HandleBackButton();
    }

    private void HandleBackButton()
    {
        if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.isPressed == true)
        {
            bool isBlacksmithActive = blackSmithUI != null && blackSmithUI.activeSelf;
            bool isMarketActive = marketUI != null && marketUI.activeSelf;

            if (isBlacksmithActive)
            {
                ToggleBlackSmithUI();
            }
            else if (isMarketActive)
            {
                ToggleMarketUI();
            }
        }
    }
    #endregion

    #region Time Management
    private void CheckForMidnightReset()
    {
        string today = GetTodayString(DateTime.Now);
        string lastBattleDate = PrefsManager.LoadCountdownCompletedDate();

        // If the last recorded battle date is not today → we've crossed midnight since the last battle.
        if (!string.IsNullOrEmpty(lastBattleDate) && lastBattleDate != today)
        {
            ResetForNewDay();
            // Also clear the battle completed flag (already done inside ResetForNewDay, but be explicit)
            PrefsManager.SaveBattleCompleted(false);
            PrefsManager.SavePostBattleResetDone(false);

            // Refresh UI and units
            LoadUnitCounts();
            UpdateUnitScoreUI();
            StartCoroutine(SpawnAllUnitsAsync());

            // Force respawn the enemy for the new day
            RefreshEnemyState();
        }
    }

    private void ForceResetIfNewDay()
    {
        string today = GetTodayString(DateTime.Now);
        string savedBattleDate = PrefsManager.LoadCountdownCompletedDate();

        if (!string.IsNullOrEmpty(savedBattleDate) && savedBattleDate != today)
        {
            Debug.Log("New day detected on startup. Resetting game state.");
            ResetForNewDay();
            PrefsManager.SaveBattleCompleted(false);
            PrefsManager.SavePostBattleResetDone(false);

            LoadUnitCounts();
            UpdateUnitScoreUI();
            StartCoroutine(SpawnAllUnitsAsync());

            // Only refresh enemy if there was an existing saved date (i.e., not a brand new install)
            RefreshEnemyState();
        }
    }

    public float GetMorningTime() => morningHour;
    public float GetAfternoonTime() => afternoonHour;
    public float GetNightTime() => 23.99f;

    private Transform GetCurrentSpawnPoint()
    {
        if (IsDebugMode())
            return eveningSpawnPoint ?? afternoonSpawnStart;

        float currentTime = DateTime.Now.Hour + (DateTime.Now.Minute / 60f);
        float morningTime = GetMorningTime();
        float afternoonTime = GetAfternoonTime();
        float targetTimeOfDay = GetEventTime();

        bool isInBattleWindow = currentTime >= targetTimeOfDay && currentTime < 24f;
        bool battleAlreadyOccurred = PrefsManager.LoadBattleTriggered() &&
                                    PrefsManager.LoadCountdownCompletedDate() == DateTime.Now.ToString("yyyy-MM-dd");

        if (currentTime < morningTime)
            return null;
        else if (currentTime >= morningTime && currentTime < afternoonTime)
            return morningSpawnStart ?? afternoonSpawnStart;   // CHANGED
        else if (currentTime >= afternoonTime && currentTime < targetTimeOfDay)
            return afternoonSpawnStart ?? eveningSpawnPoint;   // CHANGED
        else if (isInBattleWindow && !battleAlreadyOccurred)
            return eveningSpawnPoint ?? afternoonSpawnStart;   // CHANGED
        else
            return null;
    }

    private bool IsEventTimeActive(DateTime now)
    {
        float currentTime = now.Hour + (now.Minute / 60f);
        float targetTimeOfDay = GetEventTime();
        return currentTime >= targetTimeOfDay && currentTime < 24f;
    }

    private bool IsPastMidnight(DateTime now) => now > midnightTime;

    private string GetTodayString(DateTime date) => date.ToString("yyyy-MM-dd");

    // NEW: Determines which time period the enemy should be in (for auto‑relocation)
    private EnemyTimePeriod GetCurrentEnemyPeriod()
    {
        if (IsDebugMode())
            return EnemyTimePeriod.Evening;

        float currentTime = DateTime.Now.Hour + (DateTime.Now.Minute / 60f);
        float morning = GetMorningTime();
        float afternoon = GetAfternoonTime();
        float evening = GetEventTime();

        if (currentTime < morning)
            return EnemyTimePeriod.None;
        else if (currentTime < afternoon)
            return EnemyTimePeriod.Morning;
        else if (currentTime < evening)
            return EnemyTimePeriod.Afternoon;
        else
            return EnemyTimePeriod.Evening;
    }

    // NEW: Called every Update to relocate enemy when time period changes
    private void CheckEnemyTimeOfDayChange()
    {
        // Do nothing if battle is active or today's battle already completed
        if (battleActive) return;
        string today = GetTodayString(DateTime.Now);
        bool battleCompletedToday = PrefsManager.LoadBattleCompleted() &&
                                    PrefsManager.LoadCountdownCompletedDate() == today;
        if (battleCompletedToday) return;

        EnemyTimePeriod currentPeriod = GetCurrentEnemyPeriod();
        if (currentPeriod == lastEnemyPeriod) return;

        // Period changed → refresh enemy position
        lastEnemyPeriod = currentPeriod;
        RefreshEnemyState();
    }
    #endregion

    #region UI Management
    private void InitializeUI()
    {
        if (blackSmithUI) blackSmithUI.SetActive(false);
        if (marketUI) marketUI.SetActive(false);
    }

    private void UpdateUnitScoreUI()
    {
        if (spearerText) spearerText.text = PrefsManager.LoadSpearer().ToString();
        if (archerText) archerText.text = PrefsManager.LoadArcher().ToString();
        if (knightText) knightText.text = PrefsManager.LoadKnight().ToString();
        if (mageText) mageText.text = PrefsManager.LoadMage().ToString();
    }

    private void SetCountdownText(string text)
    {
        if (countdownText) countdownText.text = text;
    }

    private void SetMainScrollViewActive(bool active)
    {
        if (mainScrollView != null)
        {
            mainScrollView.enabled = active;
            if (!active)
            {
                mainScrollView.velocity = Vector2.zero;
            }
        }
    }
    #endregion

    #region Manager Initialization
    private void InitializeManagers() => parallaxManager = FindFirstObjectByType<ParallaxBackgroundManager>();

    private void InitializeButtons()
    {
        if (blackSmithButton)
        {
            blackSmithButton.onClick.AddListener(ToggleBlackSmithUI);
            blackSmithButtonManager = blackSmithButton.GetComponent<GeneralButtonManager>();
        }

        if (marketButton)
        {
            marketButton.onClick.AddListener(ToggleMarketUI);
            marketButtonManager = marketButton.GetComponent<GeneralButtonManager>();
        }

        if (battleButton)
        {
            battleButtonImage = battleButton.GetComponent<Image>();

            if (battleButtonImage != null && battleButtonNormalSprite != null)
            {
                battleButtonImage.sprite = battleButtonNormalSprite;
            }

            battleButton.onClick.AddListener(OnBattleButtonClicked);
            SetBattleButtonInteractable(false);
        }
    }

    private void OnBattleButtonClicked()
    {
        if (battleActive) return;
        if (CanBattle())
        {
            SetBattleButtonPressed(true);
            SetBattleButtonInteractable(false);
            StartCoroutine(PlayBattleButtonAnimation());
        }
    }

    private IEnumerator PlayBattleButtonAnimation()
    {
        if (battleAnimFrames != null && battleAnimFrames.Length > 0 && battleButtonImage != null)
        {
            float frameDelay = battleAnimFrameRate > 0f ? 1f / battleAnimFrameRate : 0.083f;
            int clampedSoundFrame = Mathf.Clamp(battleSoundFrame, 0, battleAnimFrames.Length - 1);

            for (int i = 0; i < battleAnimFrames.Length; i++)
            {
                if (battleAnimFrames[i] != null)
                    battleButtonImage.sprite = battleAnimFrames[i];

                if (i == clampedSoundFrame && audioSource != null && battleStartSound != null)
                    audioSource.PlayOneShot(battleStartSound);

                yield return new WaitForSeconds(frameDelay);
            }
        }
        else
        {
            if (audioSource != null && battleStartSound != null)
                audioSource.PlayOneShot(battleStartSound);
        }

        StartBattleForAllUnits();
        MarkBattleStarted();
    }

    private void InitializeCanvasGroups()
    {
        if (blackSmithButton) blackSmithCanvasGroup = GetOrAddCanvasGroup(blackSmithButton.gameObject);
        if (battleButton) battleCanvasGroup = GetOrAddCanvasGroup(battleButton.gameObject);
        if (marketButton) marketCanvasGroup = GetOrAddCanvasGroup(marketButton.gameObject);
    }

    private CanvasGroup GetOrAddCanvasGroup(GameObject obj)
    {
        CanvasGroup group = obj.GetComponent<CanvasGroup>();
        return group ?? obj.AddComponent<CanvasGroup>();
    }

    private void SetBattleButtonPressed(bool pressed)
    {
        isBattleButtonPressed = pressed;
        if (battleButtonImage != null)
        {
            battleButtonImage.sprite = pressed ? battleButtonPressedSprite : battleButtonNormalSprite;
        }
    }
    #endregion

    #region Unit Management (Async Spawning)
    private void LoadUnitCounts()
    {
        lastSpearer = PrefsManager.LoadSpearer();
        lastArcher = PrefsManager.LoadArcher();
        lastKnight = PrefsManager.LoadKnight();
        lastMage = PrefsManager.LoadMage();
    }

    private void MonitorUnitChanges()
    {
        bool hasChanged = lastSpearer != PrefsManager.LoadSpearer() ||
                         lastArcher != PrefsManager.LoadArcher() ||
                         lastKnight != PrefsManager.LoadKnight() ||
                         lastMage != PrefsManager.LoadMage();

        if (hasChanged)
        {
            LoadUnitCounts();
            StartCoroutine(SpawnAllUnitsAsync());
        }
    }

    private IEnumerator SpawnAllUnitsAsync()
    {
        if (isSpawning) yield break;
        isSpawning = true;

        DestroyAllUnits();
        yield return null;

        yield return SpawnUnitsAsync(spearerPrefab, spearerZone, lastSpearer, PrefsManager.LoadSpearerPositions, PrefsManager.SaveSpearerPositions);
        yield return SpawnUnitsAsync(archerPrefab, archerZone, lastArcher, PrefsManager.LoadArcherPositions, PrefsManager.SaveArcherPositions);
        yield return SpawnUnitsAsync(knightPrefab, knightZone, lastKnight, PrefsManager.LoadKnightPositions, PrefsManager.SaveKnightPositions);
        yield return SpawnUnitsAsync(magePrefab, mageZone, lastMage, PrefsManager.LoadMagePositions, PrefsManager.SaveMagePositions);

        isSpawning = false;
    }

    [SerializeField] private float minUnitSpawnSpacing = 0.6f; // min distance kept between units spawned in the same zone
    [SerializeField] private int maxSpawnPositionAttempts = 12; // tries before falling back to the least-crowded candidate

    // Each unit "slot" (index within its type) keeps the position it was first given for the
    // day, loaded from/saved to PlayerPrefs, so units don't jump around on respawn or app
    // relaunch. PrefsManager.ResetUnits() clears these after each battle so tomorrow is fresh.
    private IEnumerator SpawnUnitsAsync(GameObject prefab, Transform zone, int count,
        Func<List<Vector3>> loadPositions, Action<List<Vector3>> savePositions)
    {
        if (!CanSpawnUnits(prefab, zone, count)) yield break;
        BoxCollider2D box = zone.GetComponent<BoxCollider2D>();
        int batchSize = 20;
        int spawnedInBatch = 0;

        // Saved positions are stored LOCAL to the zone, not world space. The zone can move
        // (parallax scroll resets on relaunch, resolution-driven rescaling, etc.) between the
        // moment a slot was saved and the moment it's reused, so we always re-derive the
        // current world position from the zone's live transform rather than trusting a cached
        // world Vector3.
        List<Vector3> savedLocalPositions = loadPositions();
        List<Vector3> usedWorldPositions = new List<Vector3>();
        foreach (Vector3 localPos in savedLocalPositions)
            usedWorldPositions.Add(zone.TransformPoint(localPos));
        bool positionsChanged = false;

        for (int i = 0; i < count; i++)
        {
            Vector3 pos;
            if (i < savedLocalPositions.Count)
            {
                pos = zone.TransformPoint(savedLocalPositions[i]);
            }
            else
            {
                pos = box != null ? GetSpacedRandomPositionInBox(zone, box, usedWorldPositions) : zone.position;
                usedWorldPositions.Add(pos);
                savedLocalPositions.Add(zone.InverseTransformPoint(pos));
                positionsChanged = true;
            }

            GameObject unit = Instantiate(prefab, pos, Quaternion.identity);
            unit.transform.SetParent(zone);
            ApplySortingOrder(unit);

            UnitManager unitManager = unit.GetComponent<UnitManager>();
            if (unitManager != null)
            {
                int health = 0, attack = 0;
                float cooldown = 1f;

                if (prefab == spearerPrefab)
                {
                    health = PrefsManager.LoadSpearerHealth();
                    attack = PrefsManager.LoadSpearerAttack();
                    cooldown = PrefsManager.LoadSpearerCooldownMultiplier();
                }
                else if (prefab == archerPrefab)
                {
                    health = PrefsManager.LoadArcherHealth();
                    attack = PrefsManager.LoadArcherAttack();
                    cooldown = PrefsManager.LoadArcherCooldownMultiplier();
                }
                else if (prefab == knightPrefab)
                {
                    health = PrefsManager.LoadKnightHealth();
                    attack = PrefsManager.LoadKnightAttack();
                    cooldown = PrefsManager.LoadKnightCooldownMultiplier();
                }
                else if (prefab == magePrefab)
                {
                    health = PrefsManager.LoadMageHealth();
                    attack = PrefsManager.LoadMageAttack();
                    cooldown = PrefsManager.LoadMageCooldownMultiplier();
                }

                unitManager.ApplyUpgrades(health, attack, cooldown);
            }

            spawnedInBatch++;
            if (spawnedInBatch >= batchSize)
            {
                spawnedInBatch = 0;
                yield return null;
            }
        }

        if (positionsChanged)
            savePositions(savedLocalPositions);
    }

    private void DestroyAllUnits()
    {
        foreach (GameObject unit in GameObject.FindGameObjectsWithTag("Unit"))
            Destroy(unit);
    }

    private Vector3 GetRandomPositionInBox(Transform zone, BoxCollider2D box)
    {
        Bounds bounds = box.bounds;
        float x = UnityEngine.Random.Range(bounds.min.x, bounds.max.x);
        float y = UnityEngine.Random.Range(bounds.min.y, bounds.max.y);
        return new Vector3(x, y, 0f);
    }

    // Picks a random point in the box, retrying a few times to keep it at
    // least minUnitSpawnSpacing away from already-placed units in this zone.
    // If it can't find a clear spot in time, it just uses the least-crowded
    // candidate it found so units still spread out instead of clumping.
    private Vector3 GetSpacedRandomPositionInBox(Transform zone, BoxCollider2D box, List<Vector3> usedPositions)
    {
        Vector3 bestPos = GetRandomPositionInBox(zone, box);

        if (usedPositions.Count == 0 || minUnitSpawnSpacing <= 0f)
            return bestPos;

        float bestDist = NearestDistance(bestPos, usedPositions);

        for (int attempt = 1; attempt < maxSpawnPositionAttempts; attempt++)
        {
            Vector3 candidate = GetRandomPositionInBox(zone, box);
            float dist = NearestDistance(candidate, usedPositions);

            if (dist >= minUnitSpawnSpacing)
                return candidate;

            if (dist > bestDist)
            {
                bestDist = dist;
                bestPos = candidate;
            }
        }

        return bestPos;
    }

    private float NearestDistance(Vector3 point, List<Vector3> others)
    {
        float nearest = float.MaxValue;
        for (int i = 0; i < others.Count; i++)
        {
            float d = Vector3.Distance(point, others[i]);
            if (d < nearest) nearest = d;
        }
        return nearest;
    }

    private void ApplySortingOrder(GameObject unit)
    {
        SpriteRenderer sr = unit.GetComponent<SpriteRenderer>();
        if (sr == null) return;
        sr.sortingLayerName = "Units";
        sr.sortingOrder = Mathf.RoundToInt(unit.transform.position.y * -100);
    }

    private void ResetUnitsAfterBattle()
    {
        PrefsManager.ResetUnits(); // clears counts AND today's saved unit/battlefield-sprite positions
        PrefsManager.SavePostBattleResetDone(true);

        LoadUnitCounts();
        UpdateUnitScoreUI();
        StartCoroutine(SpawnAllUnitsAsync());
    }

    private bool CanSpawnUnits(GameObject prefab, Transform zone, int count) =>
        prefab != null && zone != null && count > 0;

    public void RespawnUnits()
    {
        StartCoroutine(SpawnAllUnitsAsync());
    }
    #endregion

    #region Battle Management
    private void StartBattleForAllUnits()
    {
        battleActive = true;
        SetUIButtonsActive(false);
        SetCountdownText(inProgressText);

        StartBattleAudio();

        GameObject[] units = GameObject.FindGameObjectsWithTag("Unit");
        foreach (GameObject obj in units)
        {
            UnitManager unit = obj.GetComponent<UnitManager>();
            if (unit) unit.StartBattle();
        }

        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (GameObject obj in enemies)
        {
            EnemyManager enemy = obj.GetComponent<EnemyManager>();
            if (enemy) enemy.StartBattle();
        }
    }

    private void StartBattleAudio()
    {
        if (parallaxManager != null)
        {
            TownManager townManager = FindFirstObjectByType<TownManager>();
            if (townManager != null)
            {
                AudioClip battleLoopClip = townManager.GetBattleAudioClip();
                if (battleLoopClip != null)
                {
                    parallaxManager.PlayBattleAudio(battleLoopClip);
                }
            }
        }
    }

    private void CheckBattleOutcome()
    {
        if (!battleActive || !checkingForOutcome) return;

        int enemyCount = GetEnemyCount();
        int unitCount = GetUnitCount();

        if (enemyCount == 0 && unitCount > 0)
        {
            StartCoroutine(HandleVictory());
        }
        else if (unitCount == 0 && enemyCount > 0)
        {
            StartCoroutine(HandleDefeat());
        }
        else if (enemyCount == 0 && unitCount == 0)
        {
            StartCoroutine(HandleDraw());
        }
    }

    private IEnumerator HandleVictory()
    {
        yield return ProcessBattleEnd(true, "Victory!");
    }

    private IEnumerator HandleDefeat()
    {
        yield return ProcessBattleEnd(false, "Defeat!");
    }

    private IEnumerator HandleDraw()
    {
        yield return ProcessBattleEnd(false, "Draw - everyone was defeated.");
    }

    private IEnumerator ProcessBattleEnd(bool isVictory, string logMessage)
    {
        checkingForOutcome = false;
        battleActive = false;

        CancelBattleNotification();
        SetBattleButtonPressed(false);

        if (isVictory)
        {
            EconomyManager.Instance?.RecordWin();
            PrefsManager.SaveLastBattleVictory(true);
            lastBattleWasVictory = true;
            SetCountdownText(afterVictoryText);
        }
        else
        {
            EconomyManager.Instance?.RecordLoss();
            PrefsManager.SaveLastBattleVictory(false);
            lastBattleWasVictory = false;
            SetCountdownText(afterDefeatText);
        }

        float previousMultiplier = PrefsManager.LoadDifficultyMultiplier();
        float nextMultiplier = isVictory
            ? previousMultiplier + scalingStep
            : previousMultiplier - scalingStep;
        nextMultiplier = Mathf.Clamp(nextMultiplier, minEnemyScaling, maxEnemyScaling);
        PrefsManager.SaveDifficultyMultiplier(nextMultiplier);

        if (isVictory)
        {
            EconomyManager.Instance?.AwardBattleRewards();
        }

        PrefsManager.SaveBattleCompleted(true);
        PrefsManager.SavePostBattleResetDone(false);

        yield return new WaitForSeconds(1f);

        parallaxManager?.StopBattleAudio();

        waitForWrapupClose = true;
        SetMainScrollViewActive(false);
        TriggerDailyWrapup(isVictory);

        yield return new WaitForSeconds(0.1f);

        float characterFadeDuration = 3.0f;
        if (!isVictory)
        {
            foreach (GameObject obj in GameObject.FindGameObjectsWithTag("Enemy"))
            {
                EnemyManager enemy = obj.GetComponent<EnemyManager>();
                if (enemy != null)
                    StartCoroutine(enemy.FadeOutAndDestroy(characterFadeDuration));
            }
        }
        else
        {
            foreach (GameObject obj in GameObject.FindGameObjectsWithTag("Unit"))
            {
                UnitManager unit = obj.GetComponent<UnitManager>();
                if (unit != null)
                    StartCoroutine(unit.FadeOutAndDestroy(characterFadeDuration));
            }
        }

        StartCoroutine(WaitForWrapupClose());

        checkingForOutcome = true;
    }

    private IEnumerator WaitForWrapupClose()
    {
        while (waitForWrapupClose)
        {
            yield return null;
        }

        ResetUnitsAfterBattle();

        TownManager townManager = FindFirstObjectByType<TownManager>();
        townManager?.TriggerOutcomeAnimals();

        BattlefieldController battlefieldController = FindFirstObjectByType<BattlefieldController>();
        battlefieldController?.OnPostBattleAnimalsSpawned();

        SetUIButtonsActive(true);
        SetParallaxState(true);
        SetMainScrollViewActive(true);
    }

    public void SignalWrapupClosed()
    {
        waitForWrapupClose = false;
    }

    private void TriggerDailyWrapup(bool isVictory)
    {
        if (DailyWrapup.Instance != null)
        {
            DailyWrapup.Instance.NotifyBattleEnded(isVictory);
            DailyWrapup.Instance.ForceSpawnSummary();
        }
    }

    private void MarkBattleStarted()
    {
        PrefsManager.SaveBattleTriggered(true);
        PrefsManager.SaveBattleCompleted(false);
        PrefsManager.SavePostBattleResetDone(false);
        SetParallaxState(false);
    }

    private bool CanBattle()
    {
        if (IsDebugBattleMode()) return PrefsManager.GetTotalSoldierCount() > 0;

        DateTime now = DateTime.Now;
        string today = GetTodayString(now);
        bool isEventDay = PrefsManager.LoadCountdownCompletedDate() == today;
        bool hasNotBattled = !PrefsManager.LoadBattleTriggered();
        bool isInBattleWindow = IsEventTimeActive(now);

        return isEventDay && hasNotBattled && isInBattleWindow &&
               PrefsManager.GetTotalSoldierCount() > 0 && GetEnemyCount() > 0;
    }

    public void SetUIButtonsActive(bool active)
    {
        if (blackSmithButton) blackSmithButton.interactable = active;
        if (marketButton) marketButton.interactable = active;

        if (!active)
        {
            if (blackSmithUI) blackSmithUI.SetActive(false);
            if (marketUI) marketUI.SetActive(false);
            SetBattleButtonInteractable(false);
        }
    }

    private void SetBattleButtonInteractable(bool interactable)
    {
        if (battleButton != null)
        {
            if (battleActive)
            {
                battleButton.interactable = true;
                return;
            }

            battleButton.interactable = interactable;

            if (!interactable && battleButtonImage != null && battleButtonNormalSprite != null)
            {
                battleButtonImage.sprite = battleButtonNormalSprite;
            }
        }
    }

    private void UpdateBattleButtonState()
    {
        if (battleButton)
        {
            bool isUIOpen = (blackSmithUI?.activeSelf == true) || (marketUI?.activeSelf == true);
            bool shouldBeInteractable = !isUIOpen && CanBattle();

            SetBattleButtonInteractable(shouldBeInteractable);
        }
    }
    #endregion

    #region Countdown Management (Async)
    private IEnumerator InitializeCountdownAsync()
    {
        yield return null;
        SpawnEnemy();
        CalculateTargetTime();
    }

    private void CalculateTargetTime()
    {
        DateTime now = DateTime.Now;
        targetTime = new DateTime(now.Year, now.Month, now.Day, currentTargetHour, 0, 0);
        midnightTime = new DateTime(now.Year, now.Month, now.Day, 23, 59, 59);
        if (now >= targetTime)
        {
            targetTime = targetTime.AddDays(1);
        }
        ScheduleBattleNotification();
    }

    private void UpdateDisplay()
    {
        if (IsDebugBattleMode())
        {
            SetCountdownText(enemyReadyText);
            return;
        }

        DateTime now = DateTime.Now;
        string today = GetTodayString(now);

        if (battleActive)
        {
            SetCountdownText(inProgressText);
            return;
        }

        if (IsEventTimeActive(now))
        {
            HandleEventTime(today);
            return;
        }

        if (IsPastMidnight(now))
        {
            SetCountdownText(PrefsManager.LoadBattleTriggered() ? GetAfterBattleText() : enemyReadyText);
            return;
        }

        TimeSpan remaining = targetTime - now;
        SetCountdownText($"{countdownDefaultText}{remaining.Hours:D2}:{remaining.Minutes:D2}:{remaining.Seconds:D2}");
    }

    private void HandleEventTime(string today)
    {
        if (PrefsManager.LoadCountdownCompletedDate() != today)
        {
            PrefsManager.SaveCountdownCompletedDate(today);
            PrefsManager.SaveBattleTriggered(false);

            // Only spawn if no refresh/spawn is already underway
            if (!isRefreshingEnemy && !isSpawningEnemy)
                SpawnEnemy(true);
        }

        // Safety respawn — already has the guard, but also ensure no refresh is running
        if (GetEnemyCount() == 0 && !PrefsManager.LoadBattleTriggered()
            && !isRefreshingEnemy && !isSpawningEnemy)
        {
            Debug.Log("Enemy missing during event time – respawning.");
            SpawnEnemy(true);
        }

        SetCountdownText(PrefsManager.LoadBattleTriggered() ? GetAfterBattleText() : enemyReadyText);
    }

    private string GetAfterBattleText() => lastBattleWasVictory ? afterVictoryText : afterDefeatText;
    #endregion

    #region Enemy Management
    private void SpawnEnemy(bool force = false)
    {
        // ✅ Block if refresh OR an async spawn is already running
        if (isRefreshingEnemy || isSpawningEnemy) return;

        if (GetEnemyCount() > 0) return;

        string today = GetTodayString(DateTime.Now);
        bool battleCompletedToday = PrefsManager.LoadBattleCompleted() &&
                                    PrefsManager.LoadCountdownCompletedDate() == today;
        if (battleCompletedToday)
        {
            Debug.Log("SpawnEnemy: Battle already completed today. No new enemy will spawn.");
            return;
        }

        if (!force && IsDebugMode()) return;

        Transform spawnPoint = GetCurrentSpawnPoint();

        if (force && spawnPoint == null)
        {
            if (eveningSpawnPoint != null)
                spawnPoint = eveningSpawnPoint;
            else if (afternoonSpawnStart != null)    // CHANGED
                spawnPoint = afternoonSpawnStart;    // CHANGED
            else if (morningSpawnStart != null)      // CHANGED
                spawnPoint = morningSpawnStart;      // CHANGED
            else
            {
                Debug.LogWarning("SpawnEnemy: No spawn point assigned in inspector. Creating a temporary spawn point at (0,0).");
                GameObject tempSpawn = new GameObject("TempSpawnPoint");
                tempSpawn.transform.position = Vector3.zero;
                spawnPoint = tempSpawn.transform;
            }
        }

        if (spawnPoint == null && !force) return;

        string savedDate = PrefsManager.LoadEnemyDate();
        string defeatedDate = PrefsManager.LoadEnemyDefeatedDate();

        if (!force && IsEnemyDefeatedToday(today, defeatedDate, savedDate)) return;

        int savedIndex = PrefsManager.LoadEnemyIndex();
        int index = DetermineEnemyIndex(savedIndex, savedDate, today);

        InstantiateEnemy(index, spawnPoint);
        PrefsManager.SaveEnemyIndex(index);
    }

    private void InstantiateEnemy(int index, Transform spawnPoint)
    {
        StartCoroutine(InstantiateEnemyWithDelay(index, spawnPoint));
    }

    private IEnumerator InstantiateEnemyWithDelay(int index, Transform spawnPoint)
    {
        isSpawningEnemy = true;

        yield return null;

        if (spawnPoint == null)
        {
            Debug.LogError("InstantiateEnemyWithDelay: spawnPoint is null. Attempting to recover...");

            Transform fallback = GetCurrentSpawnPoint();
            if (fallback == null)
                fallback = eveningSpawnPoint ?? afternoonSpawnStart ?? morningSpawnStart; // CHANGED

            if (fallback == null)
            {
                GameObject temp = new GameObject("EmergencySpawn");
                temp.transform.position = transform.position;
                fallback = temp.transform;
                Debug.LogWarning("InstantiateEnemyWithDelay: Created emergency spawn point.");
            }

            spawnPoint = fallback;
        }

        if (index < 0 || index >= enemyPrefabs.Length || enemyPrefabs[index] == null)
        {
            Debug.LogError($"InstantiateEnemyWithDelay: Invalid enemy prefab at index {index}");
            isSpawningEnemy = false;
            yield break;
        }

        currentDifficultyMultiplier = CalculateEnemyDifficulty();

        GameObject enemy = Instantiate(enemyPrefabs[index], spawnPoint.position, spawnPoint.rotation);
        enemy.transform.SetParent(spawnPoint);

        EnemyManager enemyManager = enemy.GetComponent<EnemyManager>();

        bool scalingReset = TestManager.Instance?.IsEnemyScalingResetToOne() == true;
        float finalMultiplier = scalingReset ? 1f : currentDifficultyMultiplier;

        ScaleEnemyStats(enemyManager, finalMultiplier);

        if (spawnPoint != eveningSpawnPoint && enemyManager != null)
        {
            enemyManager.SetSortingFromSpawnPoint(spawnPoint);
        }

        HelpPanelManager.Instance?.RefreshBossStatsDisplay();

        if (spawnPoint.gameObject.name == "TempSpawnPoint" || spawnPoint.gameObject.name == "EmergencySpawn")
        {
            Destroy(spawnPoint.gameObject, 0.1f);
        }

        StartEnemyWalkToEnd(enemy, spawnPoint);

        isSpawningEnemy = false;
    }

    // ADD: Determines which end transform corresponds to the spawn start the enemy was placed at
    private Transform GetWalkEndPoint(Transform spawnStart)
    {
        if (spawnStart == morningSpawnStart)
            return morningSpawnEnd;
        if (spawnStart == afternoonSpawnStart)
            return afternoonSpawnEnd;
        return null; // evening has no walk — it stays put until battle
    }

    // ADD: Slowly moves the enemy from its spawn start toward its period's end point,
    // taking the full remaining time in that period so it arrives exactly at the transition.
    private void StartEnemyWalkToEnd(GameObject enemy, Transform spawnStart)
    {
        Transform endPoint = GetWalkEndPoint(spawnStart);
        if (endPoint == null) return; // evening or unrecognised — no walk needed

        if (enemyWalkCoroutine != null)
            StopCoroutine(enemyWalkCoroutine);

        enemyWalkCoroutine = StartCoroutine(WalkEnemyToEnd(enemy, endPoint, spawnStart));
    }

    private IEnumerator WalkEnemyToEnd(GameObject enemy, Transform endPoint, Transform spawnStart)
    {
        float now = DateTime.Now.Hour + (DateTime.Now.Minute / 60f);
        float morning = GetMorningTime();
        float afternoon = GetAfternoonTime();
        float evening = GetEventTime();

        float periodStart, periodEnd;
        if (spawnStart == morningSpawnStart)
        {
            periodStart = morning;
            periodEnd = afternoon;
        }
        else
        {
            periodStart = afternoon;
            periodEnd = evening;
        }

        float totalPeriodHours = periodEnd - periodStart;
        float elapsedHours = Mathf.Clamp(now - periodStart, 0f, totalPeriodHours);
        float remainingHours = totalPeriodHours - elapsedHours;
        float remainingSeconds = remainingHours * 3600f;

        if (remainingSeconds <= 0f) yield break;

        Transform referenceParent = spawnStart.parent;

        Vector3 localStart = referenceParent != null
            ? referenceParent.InverseTransformPoint(spawnStart.position)
            : spawnStart.position;

        Vector3 localEnd = referenceParent != null
            ? referenceParent.InverseTransformPoint(endPoint.position)
            : endPoint.position;

        float startFraction = elapsedHours / totalPeriodHours;
        Vector3 localStartPos = Vector3.Lerp(localStart, localEnd, startFraction);

        float elapsed = 0f;
        while (elapsed < remainingSeconds)
        {
            if (enemy == null) yield break;
            if (battleActive) yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / remainingSeconds);

            Vector3 localPos = Vector3.Lerp(localStartPos, localEnd, t);
            if (referenceParent != null)
                enemy.transform.position = referenceParent.TransformPoint(localPos);
            else
                enemy.transform.position = localPos;

            yield return null;
        }

        if (enemy != null)
        {
            if (referenceParent != null)
                enemy.transform.position = referenceParent.TransformPoint(localEnd);
            else
                enemy.transform.position = localEnd;
        }

        enemyWalkCoroutine = null;
    }

    private bool IsEnemyDefeatedToday(string today, string defeatedDate, string savedDate) =>
        defeatedDate == today && savedDate == today;

    private int DetermineEnemyIndex(int savedIndex, string savedDate, string today) =>
        (savedIndex < 0 || savedDate != today) ? UnityEngine.Random.Range(0, enemyPrefabs.Length) : savedIndex;

    private bool CanSpawnEnemy() => enemyPrefabs != null && enemyPrefabs.Length > 0 &&
                                   (GetCurrentSpawnPoint() != null || IsDebugMode());

    private int GetEnemyCount() => GameObject.FindGameObjectsWithTag("Enemy").Length;
    private int GetUnitCount() => GameObject.FindGameObjectsWithTag("Unit").Length;
    #endregion

    #region Difficulty Scaling
    private float CalculateEnemyDifficulty()
    {
        float multiplier = PrefsManager.LoadDifficultyMultiplier();
        float clamped = Mathf.Clamp(multiplier, minEnemyScaling, maxEnemyScaling);
        return clamped;
    }

    private void ScaleEnemyStats(EnemyManager enemy, float multiplier)
    {
        enemy.ScaleStats(multiplier, maxEnemyScaling, minEnemyScaling);
    }

    public float GetCurrentDifficultyMultiplier() => currentDifficultyMultiplier;
    #endregion

    #region Day Reset
    private void ResetForNewDay()
    {
        PrefsManager.ResetUnits(); // clears counts AND today's saved unit/battlefield-sprite positions
        PrefsManager.SaveCountdownCompletedDate("");
        PrefsManager.SaveBattleTriggered(false);
        PrefsManager.SaveBattleCompleted(false);
        PrefsManager.SavePostBattleResetDone(false);
        CalculateTargetTime();
    }
    #endregion

    #region UI Panel Management
    public void ToggleBlackSmithUI()
    {
        if (EconomyManager.IsCurrencyAnimationPlaying) return;

        if (battleActive || !blackSmithUI) return;

        bool isActive = !blackSmithUI.activeSelf;
        blackSmithUI.SetActive(isActive);

        if (isActive)
        {
            if (marketUI) marketUI.SetActive(false);
            PauseMainAudioAndPlayUI(blackSmithMusicClip);
        }
        else
        {
            ResumeMainAudioAndStopUI();
        }

        SetParallaxState(!isActive);
        SetMainScrollViewActive(!isActive);
        SyncButtonSpritesWithPanels();
    }

    public bool IsBlacksmithUIActive()
    {
        return blackSmithUI != null && blackSmithUI.activeSelf;
    }

    public void ToggleMarketUI()
    {
        if (EconomyManager.IsCurrencyAnimationPlaying) return;

        if (battleActive || !marketUI) return;

        bool isActive = !marketUI.activeSelf;
        marketUI.SetActive(isActive);

        if (isActive)
        {
            if (blackSmithUI) blackSmithUI.SetActive(false);
            PauseMainAudioAndPlayUI(marketMusicClip);
        }
        else
        {
            ResumeMainAudioAndStopUI();
        }

        SetParallaxState(!isActive);
        SetMainScrollViewActive(!isActive);
        SyncButtonSpritesWithPanels();
    }

    public bool IsMarketUIActive()
    {
        return marketUI != null && marketUI.activeSelf;
    }

    private void SyncButtonSpritesWithPanels()
    {
        if (blackSmithButtonManager != null)
        {
            blackSmithButtonManager.SyncWithPanelState();
        }

        if (marketButtonManager != null)
        {
            marketButtonManager.SyncWithPanelState();
        }
    }
    #endregion

    #region Button Fade System
    private IEnumerator RecordStartPositionsNextFrame()
    {
        yield return null;
        if (blackSmithButton)
        {
            blackSmithStartPos = blackSmithButton.transform.position;
            if (blackSmithCanvasGroup) blackSmithCanvasGroup.alpha = 1f;
        }
        if (battleButton)
        {
            battleStartPos = battleButton.transform.position;
            if (battleCanvasGroup) battleCanvasGroup.alpha = 1f;
        }
        if (marketButton)
        {
            marketStartPos = marketButton.transform.position;
            if (marketCanvasGroup) marketCanvasGroup.alpha = 1f;
        }
    }

    private void UpdateButtonFades()
    {
        if (blackSmithStartPos == Vector3.zero && battleStartPos == Vector3.zero && marketStartPos == Vector3.zero)
            return;

        if (blackSmithButton && blackSmithCanvasGroup)
            UpdateButtonFade(blackSmithButton, blackSmithCanvasGroup, blackSmithStartPos,
                           ref blackSmithButtonInRange, ref blackSmithFadeCoroutine);

        if (battleButton && battleCanvasGroup)
            UpdateButtonFade(battleButton, battleCanvasGroup, battleStartPos,
                           ref battleButtonInRange, ref battleFadeCoroutine);

        if (marketButton && marketCanvasGroup)
            UpdateButtonFade(marketButton, marketCanvasGroup, marketStartPos,
                           ref marketButtonInRange, ref marketFadeCoroutine);
    }

    private void UpdateButtonFade(Button button, CanvasGroup canvasGroup, Vector3 startPos,
                                ref bool inRange, ref Coroutine fadeCoroutine)
    {
        float distance = Vector3.Distance(button.transform.position, startPos);
        bool shouldBeInRange = distance <= triggerDistance;

        if (shouldBeInRange != inRange)
        {
            inRange = shouldBeInRange;

            if (fadeCoroutine != null)
            {
                StopCoroutine(fadeCoroutine);
                fadeCoroutine = null;
            }

            if (inRange)
            {
                fadeCoroutine = StartCoroutine(FadeButton(canvasGroup, 1f, fadeInTime, () =>
                {
                    if (button != battleButton && !battleActive)
                    {
                        button.interactable = true;
                    }
                }));
            }
            else
            {
                if (button != battleButton && !battleActive)
                {
                    button.interactable = false;
                }
                fadeCoroutine = StartCoroutine(FadeButton(canvasGroup, 0f, fadeOutTime, null));
            }
        }
    }

    private IEnumerator FadeButton(CanvasGroup canvasGroup, float targetAlpha, float duration, Action onComplete)
    {
        float startAlpha = canvasGroup.alpha;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
        onComplete?.Invoke();
    }
    #endregion

    #region Persistence
    private void LoadLastBattleResult()
    {
        lastBattleWasVictory = PrefsManager.LoadLastBattleVictory();
    }
    #endregion

    #region Debug Systems
    private void HandleEnemyRespawnDebug()
    {
        var testMgr = TestManager.Instance;
        if (testMgr?.IsEnemyRespawnEnabled() == true && !hasRespawnedEnemyThisFrame)
        {
            SpawnEnemy(force: true);
            hasRespawnedEnemyThisFrame = true;
        }
        if (testMgr?.IsEnemyRespawnEnabled() == false)
            hasRespawnedEnemyThisFrame = false;
    }

    private bool IsDebugBattleMode() => TestManager.Instance?.IsForceBattleEnabled() == true;
    private bool IsDebugMode() => TestManager.Instance?.IsForceBattleEnabled() == true ||
                                 TestManager.Instance?.IsEnemyRespawnEnabled() == true;
    #endregion

    #region Notifications
    private void ScheduleBattleNotification()
    {
#if UNITY_ANDROID
    AndroidNotificationCenter.CancelAllScheduledNotifications();
    var channel = new AndroidNotificationChannel() 
    { 
        Id = "battle_channel", 
        Name = "Battle Alerts", 
        Importance = Importance.Default, 
        Description = "Daily battle countdown notifications" 
    };
    AndroidNotificationCenter.RegisterNotificationChannel(channel);
    var notification = new AndroidNotification() 
    { 
        Title = notificationTitle, 
        Text = notificationText, 
        FireTime = targetTime 
    };
    AndroidNotificationCenter.SendNotification(notification, "battle_channel");
#endif
    }

    private void CancelBattleNotification()
    {
#if UNITY_ANDROID
    AndroidNotificationCenter.CancelAllScheduledNotifications();
    AndroidNotificationCenter.CancelAllNotifications();
#endif
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (!pauseStatus)
        {
            CancelBattleNotification();
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            CancelBattleNotification();
        }
    }
    #endregion

    #region Parallax Management
    private void SetParallaxState(bool active) => parallaxManager?.SetParallaxActive(active);
    #endregion
}