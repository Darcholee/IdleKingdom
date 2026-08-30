using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class HelpPanelManager : MonoBehaviour
{
    #region Singleton
    public static HelpPanelManager Instance { get; private set; }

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

    [Header("Parallax")]
    [SerializeField] private ParallaxBackgroundManager parallaxManager;

    [Header("Boss Stats Display")]
    [SerializeField] private TextMeshProUGUI bossStatsText;
    [SerializeField] private string noBossText = "No boss currently active.";

    [Header("Scroll View")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform scrollContent;
    [SerializeField] private RectTransform bottomSpacer;
    [SerializeField] private float bottomSpacerHeight = 40f;
    [SerializeField] private TextMeshProUGUI[] extraStatsTexts;
    [SerializeField][Range(0f, 0.1f)] private float scrollBottomThreshold = 0.01f;

    [Header("Mutual Exclusion")]
    [SerializeField] private GameObject settingsPanel;

    public bool HasScrolledToBottom { get; private set; } = false;

    private void Start()
    {
        if (scrollRect != null)
            scrollRect.onValueChanged.AddListener(OnScrollValueChanged);
    }

    private void OnDestroy()
    {
        if (scrollRect != null)
            scrollRect.onValueChanged.RemoveListener(OnScrollValueChanged);
    }

    private void OnEnable()
    {
        if (settingsPanel != null && settingsPanel.activeSelf)
        {
            settingsPanel.SetActive(false);
        }

        parallaxManager?.SetParallaxActive(false);
        HasScrolledToBottom = false;
        RefreshBossStatsDisplay();

        if (scrollRect != null)
            StartCoroutine(ResetScrollNextFrame());

        StartCoroutine(RebuildScrollContentNextFrame());
    }

    private void OnDisable()
    {
        if (this == null || parallaxManager == null) return;
        if (!GameManager.battleActive)
        {
            parallaxManager.SetParallaxActive(true);
        }
    }

    public void RefreshExtraStatsTexts()
    {
        if (extraStatsTexts == null) return;
        foreach (var t in extraStatsTexts)
            FitTextHeight(t);
    }

    private IEnumerator RebuildScrollContentNextFrame()
    {
        yield return null;

        if (bottomSpacer != null)
            bottomSpacer.sizeDelta = new Vector2(bottomSpacer.sizeDelta.x, bottomSpacerHeight);

        if (scrollContent != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollContent);

        yield return null;
        Canvas.ForceUpdateCanvases();
    }

    private void OnScrollValueChanged(Vector2 pos)
    {
        if (!HasScrolledToBottom && pos.y <= scrollBottomThreshold)
        {
            HasScrolledToBottom = true;
            OnReachedScrollBottom();
        }
    }

    private void OnReachedScrollBottom()
    {
        Debug.Log("[HelpPanelManager] Player has scrolled to the bottom.");
    }

    public void ScrollToBottom()
    {
        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 0f;
    }

    public void ScrollToTop()
    {
        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;
    }

    private IEnumerator ResetScrollNextFrame()
    {
        yield return null;
        ScrollToTop();
    }

    public void RefreshBossStatsDisplay()
    {
        if (bossStatsText == null) return;

        // --- FIX: Replace FindFirstObjectByType with FindAnyObjectByType ---
        EnemyManager enemy = Object.FindAnyObjectByType<EnemyManager>();
        if (enemy == null)
        {
            bossStatsText.text = noBossText;
            FitTextHeight(bossStatsText);
            return;
        }

        float scale = GameManager.Instance != null ? GameManager.Instance.GetCurrentDifficultyMultiplier() : 1f;

        string meleeStr = enemy.EnableMeleeAttack ? enemy.MeleeAttackDamage.ToString() : "N/A";
        string rangedStr = enemy.EnableRangedAttack ? enemy.ProjectileDamage.ToString() : "N/A";

        bossStatsText.text =
            $"Boss Scale: {scale:F1}\n" +
            $"Boss Health: {enemy.MaxHealth}\n" +
            $"Boss Melee Attack: {meleeStr}\n" +
            $"Boss Ranged Attack: {rangedStr}";

        FitTextHeight(bossStatsText);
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