using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;

public class DailyWrapup : MonoBehaviour
{
    #region Singleton
    public static DailyWrapup Instance { get; private set; }
    #endregion

    #region Serialized Fields
    [Header("Summary Panel")]
    [SerializeField] private GameObject summaryRowPrefab;
    [SerializeField] private RectTransform summaryPanel;

    [Header("Banner Settings")]
    [SerializeField] private RectTransform animationContainer;
    [SerializeField] private Image bannerImage;
    [SerializeField] private Sprite victorySprite;
    [SerializeField] private Sprite defeatSprite;
    [SerializeField] private Transform riseStartTransform;
    [SerializeField] private Transform riseEndTransform;

    [Header("Audio")]
    [SerializeField] private AudioClip victoryBannerSound;
    [SerializeField] private AudioClip defeatBannerSound;
    [SerializeField] private AudioClip buttonClickSound;

    [Header("Close Button")]
    [SerializeField] private Button closeButton;
    [SerializeField] private Image closeButtonImage;
    [SerializeField] private Sprite closeButtonIdleSprite;
    [SerializeField] private Sprite closeButtonPressedSprite;
    [SerializeField] private Sprite[] pressAnimationFrames;
    [SerializeField] private float frameDuration = 0.05f;
    [SerializeField] private float pulseScale = 1.1f;
    [SerializeField] private float pulseCycleDuration = 0.8f;

    [Header("Animation Settings")]
    [SerializeField] private float riseDuration = 1f;
    [SerializeField] private AnimationCurve riseCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Fade Out Settings")]
    [SerializeField] private float fadeDuration = 0.5f;
    [SerializeField] private float fadeDelay = 0f;

    [Header("Count Label Format")]
    [SerializeField] private string countFormat = "x{0}";

    [Header("Behaviour")]
    [SerializeField] private bool showZeroCounts = false;
    [SerializeField] private float pollInterval = 2f;
    #endregion

    #region Private Fields
    private Dictionary<string, int> pressCounts = new Dictionary<string, int>();
    private Dictionary<string, string> choreLabels = new Dictionary<string, string>();
    private HashSet<string> allRegisteredChores = new HashSet<string>();

    private bool summarySpawned = false;
    private Coroutine animationCoroutine;
    private Coroutine pulseCoroutine;
    private CanvasGroup canvasGroup;
    private bool battleResultReceived = false;
    private bool isVictory = false;
    private AudioSource audioSource;
    private bool isClosing = false;
    #endregion

    #region Constants
    private const string SessionStartKey = "WrapupSessionStart";
    private HashSet<Transform> permanentChildren = new HashSet<Transform>();
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        Instance = this;
        audioSource = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();
        LoadCountsFromPrefs();
    }

    private void Start()
    {
        InitWrapupPanel();
        StartCoroutine(RefreshProgressSpritesAsync());
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(CloseSummaryPanel);
        }
        InvokeRepeating(nameof(CheckForBattleOutcome), 1f, pollInterval);
    }
    #endregion

    #region Public API
    public int GetPressCount(string choreId)
    {
        if (string.IsNullOrEmpty(choreId)) return 0;
        return pressCounts.TryGetValue(choreId, out int count) ? count : 0;
    }

    public void RecordPress(string choreId, string choreText)
    {
        if (string.IsNullOrEmpty(choreId)) return;

        choreLabels[choreId] = choreText;
        allRegisteredChores.Add(choreId);

        if (!pressCounts.ContainsKey(choreId))
            pressCounts[choreId] = 0;

        pressCounts[choreId]++;

        SaveCountsToPrefs();
    }

    public void ForceSpawnSummary()
    {
        if (summaryPanel == null) return;

        CancelInvoke(nameof(CheckForBattleOutcome));

        SpawnSummary();
        summarySpawned = true;

        StartNewSession(DateTime.Now.ToString("yyyy-MM-dd"));

        if (animationCoroutine != null)
            StopCoroutine(animationCoroutine);
        animationCoroutine = StartCoroutine(ShowWrapupAnimation());
    }

    public void NotifyBattleEnded(bool victory)
    {
        battleResultReceived = true;
        isVictory = victory;
    }

    public void RegisterChore(string choreId, string choreText)
    {
        if (string.IsNullOrEmpty(choreId)) return;

        choreLabels[choreId] = choreText;
        allRegisteredChores.Add(choreId);

        if (!pressCounts.ContainsKey(choreId))
            pressCounts[choreId] = 0;
    }

    public void UnregisterChore(string choreId)
    {
        if (string.IsNullOrEmpty(choreId)) return;

        allRegisteredChores.Remove(choreId);

        bool wasPressed = pressCounts.TryGetValue(choreId, out int count) && count > 0;
        if (!wasPressed)
        {
            pressCounts.Remove(choreId);
            choreLabels.Remove(choreId);
        }

        SaveCountsToPrefs();
    }

    public void HardReset()
    {
        pressCounts.Clear();
        choreLabels.Clear();
        allRegisteredChores.Clear();
        summarySpawned = false;
        battleResultReceived = false;
        CancelInvoke(nameof(CheckForBattleOutcome));
        InvokeRepeating(nameof(CheckForBattleOutcome), 1f, pollInterval);

        TownieDialogManager.ResetDialogStates();

        StartCoroutine(RefreshProgressSpritesAsync());
    }

    public void PlayStampAudio()
    {
        audioSource?.PlayOneShot(buttonClickSound);
    }

    public void RefreshProgressForButton(ChoreButtonManager button)
    {
        button?.RefreshProgressSprite();
    }

    // --- NEW: Force close and reset for debug ---
    public void ForceCloseAndReset()
    {
        if (pulseCoroutine != null)
        {
            StopCoroutine(pulseCoroutine);
            pulseCoroutine = null;
        }
        if (animationCoroutine != null)
        {
            StopCoroutine(animationCoroutine);
            animationCoroutine = null;
        }

        if (animationContainer != null)
            animationContainer.gameObject.SetActive(false);

        summarySpawned = false;
        battleResultReceived = false;
        isClosing = false;

        if (closeButton != null)
        {
            closeButton.interactable = true;
            closeButton.transform.localScale = Vector3.one;
        }

        if (canvasGroup != null)
            canvasGroup.alpha = 1f;

        Debug.Log("[DailyWrapup] Force closed and reset for debug.");
    }
    #endregion

    #region Battle Outcome Detection
    public void CheckForBattleOutcome()
    {
        if (summarySpawned)
        {
            CancelInvoke(nameof(CheckForBattleOutcome));
            return;
        }

        if (GameManager.battleActive) return;

        string today = DateTime.Now.ToString("yyyy-MM-dd");
        string battleTriggeredDate = PrefsManager.LoadCountdownCompletedDate();

        bool battleOccurredToday = battleTriggeredDate == today
                                   && PrefsManager.LoadBattleTriggered();

        if (!battleOccurredToday) return;

        bool battleCompleted = PrefsManager.LoadBattleCompleted();
        if (!battleCompleted) return;

        string lastSessionStart = PlayerPrefs.GetString(SessionStartKey, "");
        if (lastSessionStart == battleTriggeredDate) return;

        if (!battleResultReceived) return;

        SpawnSummary();
        summarySpawned = true;
        StartNewSession(today);
        if (animationCoroutine != null)
            StopCoroutine(animationCoroutine);
        animationCoroutine = StartCoroutine(ShowWrapupAnimation());
    }
    #endregion

    #region Summary Spawning
    private void SpawnSummary()
    {
        if (summaryRowPrefab == null)
        {
            Debug.LogWarning("DailyWrapup: summaryRowPrefab is not assigned.");
            return;
        }

        if (summaryPanel == null)
        {
            Debug.LogWarning("DailyWrapup: summaryPanel is not assigned.");
            return;
        }

        foreach (Transform child in summaryPanel)
        {
            if (permanentChildren.Contains(child)) continue;
            Destroy(child.gameObject);
        }

        List<string> orderedIds = PrefsManager.LoadButtonIDs();
        bool anySpawned = false;

        foreach (string id in orderedIds)
        {
            if (!pressCounts.TryGetValue(id, out int count)) count = 0;
            if (!showZeroCounts && count == 0) continue;

            string label = choreLabels.TryGetValue(id, out string text) ? text : id;
            SpawnRow(label, count);
            anySpawned = true;
        }

        foreach (var kvp in pressCounts)
        {
            if (orderedIds.Contains(kvp.Key)) continue;
            if (allRegisteredChores.Contains(kvp.Key)) continue;

            if (!showZeroCounts && kvp.Value == 0) continue;

            string label = choreLabels.TryGetValue(kvp.Key, out string t) && !string.IsNullOrEmpty(t)
                ? t : "(deleted chore)";
            SpawnRow(label, kvp.Value);
            anySpawned = true;
        }

        if (!anySpawned)
            Debug.Log("DailyWrapup: No chores were pressed this session — no summary rows spawned.");
    }

    private void SpawnRow(string choreText, int count)
    {
        GameObject row = Instantiate(summaryRowPrefab, summaryPanel);

        TextMeshProUGUI[] textComponents = row.GetComponentsInChildren<TextMeshProUGUI>();

        if (textComponents.Length >= 1)
            textComponents[0].text = choreText;

        if (textComponents.Length >= 2)
            textComponents[1].text = string.Format(countFormat, count);

        if (summaryPanel.childCount > 1)
        {
            row.transform.SetSiblingIndex(1);
        }
    }

    private void InitWrapupPanel()
    {
        if (summaryPanel == null) return;

        permanentChildren.Clear();
        foreach (Transform child in summaryPanel)
            permanentChildren.Add(child);

        if (animationContainer != null)
            animationContainer.gameObject.SetActive(false);

        canvasGroup = summaryPanel.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = summaryPanel.gameObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;

        if (bannerImage != null)
            bannerImage.gameObject.SetActive(false);

        if (closeButtonImage != null)
        {
            closeButtonImage.sprite = closeButtonIdleSprite;
            closeButtonImage.enabled = true;
        }
    }

    private IEnumerator ShowWrapupAnimation()
    {
        if (animationContainer == null)
        {
            Debug.LogWarning("DailyWrapup: animationContainer is not assigned — skipping animation.");
            yield break;
        }

        if (canvasGroup == null)
        {
            canvasGroup = summaryPanel.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = summaryPanel.gameObject.AddComponent<CanvasGroup>();
        }

        canvasGroup.alpha = 1f;

        if (closeButton != null)
        {
            closeButton.interactable = true;
            isClosing = false;
        }

        if (bannerImage != null)
        {
            bannerImage.sprite = isVictory ? victorySprite : defeatSprite;
            bannerImage.gameObject.SetActive(true);
        }

        AudioClip bannerSound = isVictory ? victoryBannerSound : defeatBannerSound;
        if (bannerSound != null && audioSource != null)
            audioSource.PlayOneShot(bannerSound);

        if (riseStartTransform != null)
            animationContainer.position = riseStartTransform.position;

        animationContainer.gameObject.SetActive(true);

        Vector3 startPos = animationContainer.position;
        Vector3 endPos = riseEndTransform != null ? riseEndTransform.position : startPos;

        float elapsed = 0f;
        while (elapsed < riseDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / riseDuration);
            float curvedT = (riseCurve != null && riseCurve.length > 0) ? riseCurve.Evaluate(t) : t;
            animationContainer.position = Vector3.Lerp(startPos, endPos, curvedT);
            yield return null;
        }
        animationContainer.position = endPos;

        pulseCoroutine = StartCoroutine(PulseCloseButton());

        while (animationContainer.gameObject.activeSelf)
        {
            yield return null;
        }

        StopPulse();

        summarySpawned = false;
        battleResultReceived = false;
        InvokeRepeating(nameof(CheckForBattleOutcome), 1f, pollInterval);
    }
    #endregion

    #region Session Management
    private void StartNewSession(string date)
    {
        pressCounts.Clear();
        choreLabels.Clear();
        allRegisteredChores.Clear();
        PrefsManager.ResetWrapupSession(date);

        TownieDialogManager.ResetDialogStates();

        StartCoroutine(RefreshProgressSpritesAsync());
    }

    private IEnumerator RefreshProgressSpritesAsync()
    {
        var buttons = FindObjectsByType<ChoreButtonManager>();
        int batchSize = 20;
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].RefreshProgressSprite();
            if (i % batchSize == batchSize - 1)
                yield return null;
        }
    }
    #endregion

    #region Persistence
    private void SaveCountsToPrefs()
    {
        var session = new WrapupSessionData
        {
            sessionDate = PlayerPrefs.GetString(SessionStartKey,
                              DateTime.Now.ToString("yyyy-MM-dd"))
        };

        foreach (var kvp in pressCounts)
        {
            session.allChoreIds.Add(kvp.Key);
            session.choreCounts.Add(kvp.Value);
            session.choreLabels.Add(choreLabels.TryGetValue(kvp.Key, out string l) ? l : kvp.Key);
        }

        PrefsManager.SaveWrapupSession(session);
    }

    private void LoadCountsFromPrefs()
    {
        WrapupSessionData session = PrefsManager.LoadWrapupSession();
        string today = DateTime.Now.ToString("yyyy-MM-dd");

        if (!string.IsNullOrEmpty(session.sessionDate) && session.sessionDate != today)
        {
            string battleDate = PrefsManager.LoadCountdownCompletedDate();
            bool battleOccurredToday = battleDate == today && PrefsManager.LoadBattleTriggered();
            if (!battleOccurredToday)
            {
                PrefsManager.ResetWrapupSession(today);
                PlayerPrefs.SetString(SessionStartKey, today);
                PlayerPrefs.Save();
                return;
            }
        }

        if (!string.IsNullOrEmpty(session.sessionDate))
        {
            PlayerPrefs.SetString(SessionStartKey, session.sessionDate);
            PlayerPrefs.Save();
        }

        HashSet<string> liveButtonIds = new HashSet<string>(PrefsManager.LoadButtonIDs());

        for (int i = 0; i < session.allChoreIds.Count; i++)
        {
            string id = session.allChoreIds[i];
            if (string.IsNullOrEmpty(id)) continue;

            pressCounts[id] = i < session.choreCounts.Count ? session.choreCounts[i] : 0;
            choreLabels[id] = i < session.choreLabels.Count && !string.IsNullOrEmpty(session.choreLabels[i])
                                   ? session.choreLabels[i]
                                   : id;

            if (liveButtonIds.Contains(id))
                allRegisteredChores.Add(id);
        }
    }
    #endregion

    #region Close Button Handler
    private IEnumerator PulseCloseButton()
    {
        if (closeButton == null) yield break;
        Transform t = closeButton.transform;

        while (true)
        {
            float elapsed = 0f;
            float halfCycle = pulseCycleDuration * 0.5f;
            while (elapsed < halfCycle)
            {
                elapsed += Time.deltaTime;
                float s = Mathf.Lerp(1f, pulseScale, Mathf.SmoothStep(0f, 1f, elapsed / halfCycle));
                t.localScale = new Vector3(s, s, 1f);
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < halfCycle)
            {
                elapsed += Time.deltaTime;
                float s = Mathf.Lerp(pulseScale, 1f, Mathf.SmoothStep(0f, 1f, elapsed / halfCycle));
                t.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
        }
    }

    private void StopPulse()
    {
        if (pulseCoroutine != null)
        {
            StopCoroutine(pulseCoroutine);
            pulseCoroutine = null;
        }

        if (closeButton != null)
            closeButton.transform.localScale = Vector3.one;
    }

    private void CloseSummaryPanel()
    {
        if (isClosing) return;
        isClosing = true;

        if (closeButton != null)
            closeButton.interactable = false;

        StopPulse();

        if (animationContainer != null && animationContainer.gameObject.activeSelf)
        {
            if (GameManager.Instance != null)
                GameManager.Instance.SignalWrapupClosed();

            StartCoroutine(PlayPressSequence());
        }
        else
        {
            isClosing = false;
        }
    }

    private IEnumerator PlayPressSequence()
    {
        if (closeButtonImage != null && pressAnimationFrames != null && pressAnimationFrames.Length > 0)
        {
            for (int i = 0; i < pressAnimationFrames.Length; i++)
            {
                closeButtonImage.sprite = pressAnimationFrames[i];

                if (i == 0)
                    audioSource?.PlayOneShot(buttonClickSound);

                yield return new WaitForSeconds(frameDuration);
            }
        }

        if (closeButtonImage != null && closeButtonPressedSprite != null)
            closeButtonImage.sprite = closeButtonPressedSprite;

        yield return StartCoroutine(FadeOutSummaryPanel());

        isClosing = false;
    }

    private IEnumerator FadeOutSummaryPanel()
    {
        if (canvasGroup == null)
            canvasGroup = summaryPanel.GetComponent<CanvasGroup>();

        if (fadeDelay > 0f)
            yield return new WaitForSeconds(fadeDelay);

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);
            yield return null;
        }

        if (closeButtonImage != null)
            closeButtonImage.sprite = closeButtonIdleSprite;

        animationContainer.gameObject.SetActive(false);
        canvasGroup.alpha = 1f;
    }
    #endregion

    #region Debug
#if UNITY_EDITOR
    [ContextMenu("Debug: Force Spawn Summary Now")]
    private void DebugSpawnSummary()
    {
        summarySpawned = false;
        SpawnSummary();
        summarySpawned = true;
        if (animationCoroutine != null)
            StopCoroutine(animationCoroutine);
        animationCoroutine = StartCoroutine(ShowWrapupAnimation());
    }

    [ContextMenu("Debug: Print Current Counts")]
    private void DebugPrintCounts()
    {
        Debug.Log("=== DailyWrapup Counts ===");
        foreach (var kvp in pressCounts)
        {
            string label = choreLabels.TryGetValue(kvp.Key, out string t) ? t : kvp.Key;
            Debug.Log($"  {label}: {kvp.Value}");
        }
        Debug.Log("==========================");
    }

    [ContextMenu("Debug: Reset All Counts")]
    private void DebugResetCounts()
    {
        foreach (string id in new List<string>(pressCounts.Keys))
            pressCounts[id] = 0;
        SaveCountsToPrefs();
        summarySpawned = false;
        Debug.Log("DailyWrapup: All counts reset.");
    }
#endif
    #endregion
}