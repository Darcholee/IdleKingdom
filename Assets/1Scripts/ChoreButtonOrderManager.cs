using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;

public class ChoreButtonOrderManager : MonoBehaviour
{
    #region Serialized Fields
    [Header("Parent of all buttons")]
    [SerializeField] private Transform buttonParent;
    [SerializeField] private GameObject prefabToInstantiate;

    [Header("Top Elements")]
    [SerializeField] private List<Transform> topStaticElements = new List<Transform>();

    [Header("Bottom Elements")]
    [SerializeField] private List<Transform> bottomStaticElements = new List<Transform>();

    [Header("Parallax")]
    [SerializeField] private ParallaxBackgroundManager parallaxManager;
    #endregion

    #region Private Fields
    private readonly List<ChoreButtonManager> unitButtons = new List<ChoreButtonManager>();
    private ChoreButtonManager currentlyEditingButton;
    #endregion

    #region Unity Lifecycle
    private void Start()
    {
        StartCoroutine(DelayedStart());
    }

    private IEnumerator DelayedStart()
    {
        // Wait until GameManager signals that essential objects are ready
        while (GameManager.Instance == null || !GameManager.EssentialLoadComplete)
        {
            yield return null;
        }

        // Wait one more frame to avoid a massive spike
        yield return null;

        // Now load and instantiate all chore buttons
        yield return LoadAndInstantiateButtonsAsync();
        RefreshOrder();
    }
    #endregion

    #region Public Methods
    public void RefreshOrder()
    {
        ApplyHierarchyOrder();
    }

    public void RegisterNewButton(ChoreButtonManager button)
    {
        if (button == null) return;
        int nextIndex = unitButtons.Count;
        var data = PrefsManager.LoadUnitButtonData(button.Id) ?? CreateDefaultUnitButtonData(button, nextIndex);
        data.siblingIndex = nextIndex;
        PrefsManager.SaveUnitButtonData(data);
        if (!unitButtons.Contains(button)) unitButtons.Add(button);
        button.SetOrderManager(this);
        if (button.IsEditing) NotifyEditingStarted(button);
        RefreshOrder();
    }

    public void RemoveButton(ChoreButtonManager button)
    {
        if (button == null) return;

        unitButtons.Remove(button);
        PrefsManager.DeleteUnitButtonData(button.Id);

        // Remove ID from the master list
        List<string> ids = PrefsManager.LoadButtonIDs();
        ids.Remove(button.Id);
        PrefsManager.SaveButtonIDs(ids);

        NotifyEditingStopped(button);
        RefreshOrder();
    }

    /// <summary>
    /// Called by a ChoreButtonManager when it enters edit mode. Closes edit mode on
    /// whichever other button was previously being edited, so only one is ever editable.
    /// </summary>
    public void NotifyEditingStarted(ChoreButtonManager button)
    {
        if (button == null) return;

        if (currentlyEditingButton != null && currentlyEditingButton != button)
            currentlyEditingButton.CloseEditingExternally();

        currentlyEditingButton = button;
    }

    /// <summary>
    /// Called by a ChoreButtonManager when it exits edit mode (manually or via deletion).
    /// </summary>
    public void NotifyEditingStopped(ChoreButtonManager button)
    {
        if (currentlyEditingButton == button)
            currentlyEditingButton = null;
    }

    public bool MoveButton(ChoreButtonManager button, int direction)
    {
        if (button == null) return false;
        int currentIndex = unitButtons.IndexOf(button);
        if (currentIndex < 0) return false;
        int newIndex = currentIndex + direction;
        if (newIndex < 0 || newIndex >= unitButtons.Count) return false;

        ChoreButtonManager targetButton = unitButtons[newIndex];
        unitButtons[newIndex] = button;
        unitButtons[currentIndex] = targetButton;

        var buttonData = PrefsManager.LoadUnitButtonData(button.Id);
        var targetData = PrefsManager.LoadUnitButtonData(targetButton.Id);
        if (buttonData != null && targetData != null)
        {
            int tempIndex = buttonData.siblingIndex;
            buttonData.siblingIndex = targetData.siblingIndex;
            targetData.siblingIndex = tempIndex;
            PrefsManager.SaveUnitButtonData(buttonData);
            PrefsManager.SaveUnitButtonData(targetData);
        }

        StartCoroutine(SmoothSwapButtons(button, targetButton));
        ApplyHierarchyOrder();
        return true;
    }

    public IEnumerator SmoothSwapButtons(ChoreButtonManager button1, ChoreButtonManager button2)
    {
        if (button1 != null && button2 != null)
            yield return StartCoroutine(button1.SmoothSwapWith(button2));
        yield return null;
    }

    /// <summary>
    /// Destroys all managed chore button GameObjects and clears the internal tracking list.
    /// Call this before a full prefs reset so live scene objects are removed along with their saved data.
    /// </summary>
    public void ClearAllButtons()
    {
        foreach (var button in unitButtons)
        {
            if (button != null && button.gameObject != null)
                Destroy(button.gameObject);
        }
        unitButtons.Clear();
        currentlyEditingButton = null;
        Debug.Log("ChoreButtonOrderManager: All chore buttons cleared from scene.");
    }
    #endregion

    #region Private Methods
    private IEnumerator LoadAndInstantiateButtonsAsync()
    {
        var ids = PrefsManager.LoadButtonIDs();
        int batchSize = 5;
        int processed = 0;

        foreach (var id in ids)
        {
            var data = PrefsManager.LoadUnitButtonData(id);
            if (data == null) continue;

            GameObject newItem = Instantiate(prefabToInstantiate, buttonParent);
            ChoreButtonManager choreButton = newItem.GetComponent<ChoreButtonManager>();
            if (choreButton != null)
            {
                choreButton.Initialize(data.id, data.text, data.unitType);
                choreButton.SetOrderManager(this);
                unitButtons.Add(choreButton);
            }
            else
            {
                Destroy(newItem);
            }
            processed++;
            if (processed % batchSize == 0) yield return null;
        }
        RefreshOrder();

        if (parallaxManager == null)
            parallaxManager = FindFirstObjectByType<ParallaxBackgroundManager>();
        parallaxManager?.RecalculateParallaxPositions();
    }

    private void SortUnitButtonsBySiblingIndex()
    {
        unitButtons.Sort((a, b) =>
        {
            var dataA = PrefsManager.LoadUnitButtonData(a.Id);
            var dataB = PrefsManager.LoadUnitButtonData(b.Id);
            int indexA = dataA?.siblingIndex ?? 0;
            int indexB = dataB?.siblingIndex ?? 0;
            return indexA.CompareTo(indexB);
        });
    }

    private void ApplyHierarchyOrder()
    {
        int siblingCounter = 0;
        foreach (var topElement in topStaticElements.Where(element => element != null))
            topElement.SetSiblingIndex(siblingCounter++);
        for (int i = 0; i < unitButtons.Count; i++)
        {
            var button = unitButtons[i];
            if (button == null || button.gameObject == null) continue;
            button.transform.SetSiblingIndex(siblingCounter++);
            var data = PrefsManager.LoadUnitButtonData(button.Id);
            if (data != null)
            {
                data.siblingIndex = i;
                PrefsManager.SaveUnitButtonData(data);
            }
        }
        foreach (var bottomElement in bottomStaticElements.Where(element => element != null))
            bottomElement.SetSiblingIndex(siblingCounter++);
    }

    private UnitButtonData CreateDefaultUnitButtonData(ChoreButtonManager button, int index)
    {
        return new UnitButtonData
        {
            id = button.Id,
            text = button.name,
            unitType = button.Type,
            siblingIndex = index
        };
    }
    #endregion
}