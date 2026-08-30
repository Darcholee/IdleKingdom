using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class TownieDialogManager : MonoBehaviour
{
    #region Dialog Types
    [System.Serializable]
    public class DialogLine
    {
        public string text;
    }

    public enum TimePeriod
    {
        Morning,
        Afternoon,
        Evening,
        Night
    }

    [System.Serializable]
    public class TimeSpecificLine : DialogLine
    {
        public TimePeriod period;
    }
    #endregion

    [Header("Dialog Settings - Repeatable")]
    public List<DialogLine> repeatableLines = new List<DialogLine>();

    [Header("Dialog Settings - Sequential (played in order)")]
    public List<DialogLine> sequentialLines = new List<DialogLine>();

    [Header("Dialog Settings - After Victory")]
    public List<DialogLine> afterVictoryLines = new List<DialogLine>();

    [Header("Dialog Settings - Time Specific")]
    public List<TimeSpecificLine> timeSpecificLines = new List<TimeSpecificLine>();

    [Header("Speech Bubble")]
    public GameObject speechBubblePrefab;
    public float bubbleOffsetX = 0f;
    public float bubbleOffsetY = 1.5f;
    [Tooltip("When enabled, the active speech bubble's position is refreshed every frame from the offsets above, so you can nudge them in the Inspector during Play Mode and see it move live. Leave off in normal play — it costs a per-frame update while a bubble is showing.")]
    public bool liveUpdateBubbleOffset = false;
    public string bubbleSortingLayerName = "UI";
    public int bubbleSortingOrder = 10;

    [Header("Talking Sprite")]
    public Sprite talkingSprite;

    [Header("Talk Position Restriction")]
    [Tooltip("If set, NPCs can only speak while within this box (defaults to the BoxCollider2D they were spawned in, since TownManager parents NPCs under their spawn point).")]
    [SerializeField] private BoxCollider2D talkArea;

    [Header("Global Timing")]
    public float minTalkInterval = 5f;
    public float maxTalkInterval = 15f;

    // --- Static state ---
    private static List<TownieDialogManager> allNPCs = new List<TownieDialogManager>();
    private static bool isTalking = false;
    private static TownieDialogManager currentTalkingNPC = null;
    private static GameObject currentBubble = null;
    private static SpeechBubbleController currentBubbleController = null;
    private static Coroutine talkCoroutine = null;
    private Collider2D npcCollider;


    // --- Sequential dialog progress (per NPC) ---
    private int nextSequentialIndex = 0;

    // --- Unique ID per NPC (generated once) ---
    [HideInInspector] public string uniqueID;

    private RestWalkRunScript restWalkRun;
    private SpriteRenderer spriteRenderer;
    public SpriteRenderer NpcSpriteRenderer => spriteRenderer;
    private Sprite originalSprite;
    private bool wasFlipped;

    private void Awake()
    {
        if (string.IsNullOrEmpty(uniqueID))
            uniqueID = System.Guid.NewGuid().ToString();

        restWalkRun = GetComponent<RestWalkRunScript>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            originalSprite = spriteRenderer.sprite;
            wasFlipped = spriteRenderer.flipX;
        }

        npcCollider = GetComponent<Collider2D>();
        if (npcCollider != null)
            npcCollider.enabled = false;

        if (talkArea == null)
            talkArea = GetComponentInParent<BoxCollider2D>();

        if (speechBubblePrefab == null)
            Debug.LogWarning($"[TownieDialogManager] No speech bubble prefab assigned on {gameObject.name}.");
        if (repeatableLines.Count == 0 && sequentialLines.Count == 0 && afterVictoryLines.Count == 0 && timeSpecificLines.Count == 0)
            Debug.LogWarning($"[TownieDialogManager] No dialog lines set on {gameObject.name}.");
    }

    private void Update()
    {
        if (!liveUpdateBubbleOffset) return;
        if (!isTalking || currentTalkingNPC != this) return;
        if (currentBubbleController == null) return;

        // --- FIX: Use the offset values directly to update anchor ---
        currentBubbleController.UpdateAnchor(bubbleOffsetX, bubbleOffsetY);
    }

    private void OnEnable()
    {
        if (!allNPCs.Contains(this))
            allNPCs.Add(this);

        if (talkCoroutine == null && allNPCs.Count > 0)
            talkCoroutine = StartCoroutine(TalkRoutine());
    }

    private void OnDisable()
    {
        allNPCs.Remove(this);
        if (currentTalkingNPC == this)
            DismissTalkInternal();
    }

    private void OnDestroy()
    {
        allNPCs.Remove(this);
        if (currentTalkingNPC == this)
            DismissTalkInternal();
        if (allNPCs.Count == 0 && talkCoroutine != null)
        {
            StopCoroutine(talkCoroutine);
            talkCoroutine = null;
        }
    }

    #region Static Reset (call from DailyWrapup on new day)
    public static void ResetDialogStates()
    {
        foreach (var npc in allNPCs)
        {
            if (npc != null)
                npc.nextSequentialIndex = 0;
        }
        Debug.Log("[TownieDialogManager] Sequential dialog progress reset for new day.");
    }
    #endregion

    #region Global Talk Coroutine
    private IEnumerator TalkRoutine()
    {
        while (true)
        {
            float waitTime = Random.Range(minTalkInterval, maxTalkInterval);
            yield return new WaitForSeconds(waitTime);

            if (isTalking) continue;

            List<TownieDialogManager> candidates = new List<TownieDialogManager>();
            foreach (var npc in allNPCs)
            {
                if (npc == null) continue;
                if (npc.restWalkRun != null && npc.restWalkRun.IsDead) continue;
                if (!npc.gameObject.activeInHierarchy) continue;
                if (!npc.IsWithinTalkArea()) continue;
                if (npc.GetAvailableDialogLines().Count == 0) continue;
                candidates.Add(npc);
            }

            if (candidates.Count == 0) continue;

            TownieDialogManager chosen = candidates[Random.Range(0, candidates.Count)];
            chosen.StartTalking();
        }
    }
    #endregion

    #region Dialog Selection
    private List<DialogLine> GetAvailableDialogLines()
    {
        List<DialogLine> available = new List<DialogLine>();

        available.AddRange(repeatableLines);

        if (nextSequentialIndex < sequentialLines.Count)
            available.Add(sequentialLines[nextSequentialIndex]);

        if (IsVictoryToday())
            available.AddRange(afterVictoryLines);

        TimePeriod? currentPeriod = GetCurrentTimePeriod();
        if (currentPeriod.HasValue)
        {
            foreach (var line in timeSpecificLines)
            {
                if (line.period == currentPeriod.Value)
                    available.Add(line);
            }
        }

        return available;
    }

    private bool IsWithinTalkArea()
    {
        if (talkArea == null) return true;
        return talkArea.OverlapPoint(transform.position);
    }

    public void SetTalkArea(BoxCollider2D area)
    {
        talkArea = area;
    }

    private bool IsVictoryToday()
    {
        string today = System.DateTime.Now.ToString("yyyy-MM-dd");
        if (PrefsManager.LoadCountdownCompletedDate() != today)
            return false;
        if (!PrefsManager.LoadBattleTriggered())
            return false;
        if (!PrefsManager.LoadBattleCompleted())
            return false;
        return PrefsManager.LoadLastBattleVictory();
    }

    private TimePeriod? GetCurrentTimePeriod()
    {
        if (GameManager.Instance == null) return null;

        float currentTime = System.DateTime.Now.Hour + (System.DateTime.Now.Minute / 60f);
        float morning = GameManager.Instance.GetMorningTime();
        float afternoon = GameManager.Instance.GetAfternoonTime();
        float evening = GameManager.Instance.GetEventTime();
        float night = GameManager.Instance.GetNightTime();

        if (currentTime < morning)
            return TimePeriod.Night;
        else if (currentTime < afternoon)
            return TimePeriod.Morning;
        else if (currentTime < evening)
            return TimePeriod.Afternoon;
        else if (currentTime < night)
            return TimePeriod.Evening;
        else
            return TimePeriod.Night;
    }
    #endregion

    #region Talking Logic
    public static void TriggerRandomSpeech()
    {
        if (isTalking)
        {
            Debug.Log("[TestManager] Dismissing current speech before forcing a new one.");
            DismissCurrentTalk();
        }

        List<TownieDialogManager> candidates = new List<TownieDialogManager>();
        foreach (var npc in allNPCs)
        {
            if (npc == null) continue;
            if (npc.restWalkRun != null && npc.restWalkRun.IsDead) continue;
            if (!npc.gameObject.activeInHierarchy) continue;
            if (!npc.IsWithinTalkArea()) continue;
            if (npc.GetAvailableDialogLines().Count == 0) continue;
            candidates.Add(npc);
        }

        if (candidates.Count == 0)
        {
            Debug.LogWarning("[TestManager] No NPCs available to speak.");
            return;
        }

        TownieDialogManager chosen = candidates[Random.Range(0, candidates.Count)];
        chosen.StartTalking();
    }

    public void StartTalking()
    {
        if (isTalking) return;
        if (speechBubblePrefab == null || spriteRenderer == null) return;

        List<DialogLine> available = GetAvailableDialogLines();
        if (available.Count == 0) return;

        DialogLine chosenLine = available[Random.Range(0, available.Count)];

        if (nextSequentialIndex < sequentialLines.Count && chosenLine == sequentialLines[nextSequentialIndex])
            nextSequentialIndex++;

        isTalking = true;
        currentTalkingNPC = this;

        if (npcCollider != null)
            npcCollider.enabled = true;

        if (restWalkRun != null)
            restWalkRun.Paused = true;

        if (talkingSprite != null)
            spriteRenderer.sprite = talkingSprite;

        currentBubble = Instantiate(speechBubblePrefab, transform);
        // --- FIX: Set initial local position, but will be overridden by SetText using the offset ---
        currentBubble.transform.localPosition = new Vector3(bubbleOffsetX, bubbleOffsetY, 0f);

        // --- Sorting layer setup ---
        SpriteRenderer bubbleSR = currentBubble.GetComponent<SpriteRenderer>();
        if (bubbleSR != null && !string.IsNullOrEmpty(bubbleSortingLayerName))
        {
            bubbleSR.sortingLayerName = bubbleSortingLayerName;
            bubbleSR.sortingOrder = bubbleSortingOrder;
        }

        TextMeshPro tmp = currentBubble.GetComponentInChildren<TextMeshPro>();
        if (tmp != null)
        {
            MeshRenderer textRenderer = tmp.GetComponent<MeshRenderer>();
            if (textRenderer != null && !string.IsNullOrEmpty(bubbleSortingLayerName))
            {
                textRenderer.sortingLayerName = bubbleSortingLayerName;
                textRenderer.sortingOrder = bubbleSortingOrder;
            }
        }

        SpeechBubbleController controller = currentBubble.GetComponent<SpeechBubbleController>();
        currentBubbleController = controller;
        if (controller != null)
        {
            // --- FIX: Pass the offset as a Vector2 ---
            controller.SetText(chosenLine.text, this, new Vector2(bubbleOffsetX, bubbleOffsetY));
        }
        else
        {
            TextMeshPro tmpFallback = currentBubble.GetComponentInChildren<TextMeshPro>();
            if (tmpFallback != null)
                tmpFallback.text = chosenLine.text;
            else
                Debug.LogWarning($"[TownieDialogManager] Bubble prefab has no SpeechBubbleController or TMP.");
        }
    }

    public static void DismissCurrentTalk()
    {
        if (currentTalkingNPC != null)
            currentTalkingNPC.DismissTalkInternal();
    }

    private void DismissTalkInternal()
    {
        if (!isTalking) return;
        if (currentTalkingNPC != this) return;

        if (currentBubble != null)
        {
            Destroy(currentBubble);
            currentBubble = null;
            currentBubbleController = null;
        }

        if (restWalkRun != null)
            restWalkRun.Paused = false;

        if (spriteRenderer != null)
        {
            spriteRenderer.sprite = originalSprite;
            spriteRenderer.flipX = wasFlipped;
        }

        if (npcCollider != null)
            npcCollider.enabled = false;

        isTalking = false;
        currentTalkingNPC = null;
    }

    private void OnMouseDown()
    {
        if (currentTalkingNPC == this && isTalking)
            DismissCurrentTalk();
    }
    #endregion
}