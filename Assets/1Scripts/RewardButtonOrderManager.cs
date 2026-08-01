using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;


public class RewardButtonOrderManager : MonoBehaviour
{
    #region Serialized Fields
    [Header("Parent of all reward buttons")]
    [SerializeField] private Transform buttonParent;
    [SerializeField] private GameObject rewardButtonPrefab;

    [Header("Top Elements (e.g., headers, titles)")]
    [SerializeField] private List<Transform> topStaticElements = new List<Transform>();

    [Header("Bottom Elements (e.g., instantiator button)")]
    [SerializeField] private List<Transform> bottomStaticElements = new List<Transform>();
    #endregion

    #region Private Fields
    private readonly List<RewardButtonManager> rewardButtons = new List<RewardButtonManager>();
    private RewardButtonManager currentlyEditingButton;
    #endregion

    #region Unity Lifecycle
    private void Start()
    {
        StartCoroutine(DelayedStart());
    }

    private IEnumerator DelayedStart()
    {
        while (GameManager.Instance == null || !GameManager.EssentialLoadComplete)
        {
            yield return null;
        }

        yield return null;

        yield return LoadAndInstantiateButtonsAsync();
        RefreshOrder();
    }
    #endregion

    #region Public Methods

    public void RefreshOrder()
    {
        ApplyHierarchyOrder();
    }

    public void RegisterNewButton(RewardButtonManager button)
    {
        if (button == null) return;

        string newID = System.Guid.NewGuid().ToString();
        int nextIndex = rewardButtons.Count;

        InitializeNewButton(button, newID, nextIndex);
        AddButtonToTracking(button, newID);
        RefreshOrder();
    }

    public void RemoveButton(RewardButtonManager button)
    {
        if (button == null) return;

        string buttonID = GetRewardButtonID(button);
        RemoveButtonFromTracking(button, buttonID);
        RefreshOrder();
    }

    /// <summary>
    /// Called by a RewardButtonManager when it enters edit mode. Closes edit mode on
    /// whichever other button was previously being edited, so only one is ever editable.
    /// </summary>
    public void NotifyEditingStarted(RewardButtonManager button)
    {
        if (button == null) return;

        if (currentlyEditingButton != null && currentlyEditingButton != button)
            currentlyEditingButton.CloseEditingExternally();

        currentlyEditingButton = button;
    }

    /// <summary>
    /// Called by a RewardButtonManager when it exits edit mode (manually or via deletion).
    /// </summary>
    public void NotifyEditingStopped(RewardButtonManager button)
    {
        if (currentlyEditingButton == button)
            currentlyEditingButton = null;
    }

    /// <summary>
    /// Destroys all managed reward button GameObjects and clears the internal tracking list.
    /// Call this before a full prefs reset so live scene objects are removed along with their saved data.
    /// </summary>
    public void ClearAllButtons()
    {
        foreach (var button in rewardButtons)
        {
            if (button != null && button.gameObject != null)
                Destroy(button.gameObject);
        }
        rewardButtons.Clear();
        currentlyEditingButton = null;
        Debug.Log("RewardButtonOrderManager: All reward buttons cleared from scene.");
    }
    #endregion

    #region Private Methods

    private IEnumerator LoadAndInstantiateButtonsAsync()
    {
        var ids = PrefsManager.LoadRewardButtonIDs();

        int batchSize = 5;
        int processed = 0;

        foreach (var id in ids)
        {
            var data = PrefsManager.LoadRewardButtonData(id);
            if (data == null) continue;

            GameObject newButton = Instantiate(rewardButtonPrefab, buttonParent);
            RewardButtonManager rewardManager = newButton.GetComponent<RewardButtonManager>();

            if (rewardManager != null)
            {
                ConfigureRewardButton(rewardManager, data, id);
                rewardButtons.Add(rewardManager);

                processed++;

                if (processed % batchSize == 0)
                {
                    yield return null;
                }
            }
            else
            {
                Destroy(newButton);
            }
        }

        RefreshOrder();
    }

    private void ConfigureRewardButton(RewardButtonManager rewardManager, RewardButtonData data, string id)
    {
        rewardManager.SetButtonID(id);
        rewardManager.SetTextValue(data.title);
        rewardManager.SetNumberValue(data.price);

        if (!string.IsNullOrEmpty(data.headerSpriteName))
        {
            Sprite savedSprite = rewardManager.GetSpriteByName(data.headerSpriteName);
            if (savedSprite != null)
                rewardManager.SetHeaderSprite(savedSprite);
        }

        if (!string.IsNullOrEmpty(data.currentSpriteName))
        {
            Sprite currentSprite = rewardManager.GetSpriteByName(data.currentSpriteName);
            if (currentSprite != null)
                rewardManager.SetInitialSprite(currentSprite);
        }

        rewardManager.LoadToggleState(data.isAltState);
    }

    private void SortRewardButtonsBySiblingIndex()
    {
        rewardButtons.Sort((a, b) =>
        {
            var dataA = PrefsManager.LoadRewardButtonData(GetRewardButtonID(a));
            var dataB = PrefsManager.LoadRewardButtonData(GetRewardButtonID(b));
            int indexA = dataA?.siblingIndex ?? 0;
            int indexB = dataB?.siblingIndex ?? 0;
            return indexA.CompareTo(indexB);
        });
    }

    private void ApplyHierarchyOrder()
    {
        int siblingCounter = 0;

        foreach (var topElement in topStaticElements.Where(element => element != null))
        {
            topElement.SetSiblingIndex(siblingCounter++);
        }

        for (int i = 0; i < rewardButtons.Count; i++)
        {
            var button = rewardButtons[i];
            if (button == null || button.gameObject == null) continue;

            button.transform.SetSiblingIndex(siblingCounter++);
            UpdateButtonSiblingIndex(button, i);
        }

        foreach (var bottomElement in bottomStaticElements.Where(element => element != null))
        {
            bottomElement.SetSiblingIndex(siblingCounter++);
        }
    }

    private void UpdateButtonSiblingIndex(RewardButtonManager button, int index)
    {
        string buttonID = GetRewardButtonID(button);
        var data = PrefsManager.LoadRewardButtonData(buttonID);
        if (data != null)
        {
            data.siblingIndex = index;
            PrefsManager.SaveRewardButtonData(data);
        }
    }

    private void InitializeNewButton(RewardButtonManager button, string id, int index)
    {
        button.SetButtonID(id);

        var data = new RewardButtonData
        {
            id = id,
            title = button.GetTextValue(),
            price = button.GetNumberValue(),
            headerSpriteName = "",
            currentSpriteName = button.GetCurrentSpriteName(),
            siblingIndex = index,
            isAltState = false
        };

        PrefsManager.SaveRewardButtonData(data);
    }

    private void AddButtonToTracking(RewardButtonManager button, string id)
    {
        rewardButtons.Add(button);
        AddButtonIDToList(id);
    }

    private void RemoveButtonFromTracking(RewardButtonManager button, string id)
    {
        rewardButtons.Remove(button);
        PrefsManager.DeleteRewardButtonData(id);
        RemoveButtonIDFromList(id);
        NotifyEditingStopped(button);
    }

    private void AddButtonIDToList(string id)
    {
        var ids = PrefsManager.LoadRewardButtonIDs();
        ids.Add(id);
        PrefsManager.SaveRewardButtonIDs(ids);
    }

    private void RemoveButtonIDFromList(string id)
    {
        var ids = PrefsManager.LoadRewardButtonIDs();
        ids.Remove(id);
        PrefsManager.SaveRewardButtonIDs(ids);
    }

    private string GetValidButtonID(RewardButtonManager button)
    {
        string buttonID = button.GetButtonID();
        return string.IsNullOrEmpty(buttonID) ? GetRewardButtonID(button) : buttonID;
    }

    private string GetRewardButtonID(RewardButtonManager button)
    {
        string directID = button.GetButtonID();
        if (!string.IsNullOrEmpty(directID))
            return directID;

        var ids = PrefsManager.LoadRewardButtonIDs();
        int buttonIndex = rewardButtons.IndexOf(button);

        if (buttonIndex >= 0 && buttonIndex < ids.Count)
        {
            return ids[buttonIndex];
        }

        return System.Guid.NewGuid().ToString();
    }
    #endregion
}