using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(Button))]
public class ChoreButtonInstantiator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject chorePrefab;
    [SerializeField] private Transform scrollContent;
    [SerializeField] private ParallaxBackgroundManager parallaxManager;

    private Button instantiateButton;

    private void Start()
    {
        instantiateButton = GetComponent<Button>();
        if (instantiateButton != null)
            instantiateButton.onClick.AddListener(OnInstantiateButtonClick);
    }

    private void OnInstantiateButtonClick()
    {
        if (!ValidateReferences())
        {
            return;
        }

        int insertionIndex = GetInsertionIndex();
        GameObject newItem = Instantiate(chorePrefab, scrollContent);
        newItem.transform.SetSiblingIndex(insertionIndex);

        string newId = System.Guid.NewGuid().ToString();
        InitializeChoreItem(newItem, newId);
        SaveChoreData(newId, insertionIndex);

        NotifyParallaxManagerNextFrame();
    }

    private bool ValidateReferences()
    {
        return chorePrefab != null && scrollContent != null;
    }

    private int GetInsertionIndex()
    {
        Transform parentContainer = transform.parent;
        return parentContainer != null ? parentContainer.GetSiblingIndex() : scrollContent.childCount;
    }

    private void InitializeChoreItem(GameObject item, string id)
    {
        var choreButtonManager = item.GetComponent<ChoreButtonManager>();
        if (choreButtonManager != null)
        {
            choreButtonManager.Initialize(id, string.Empty, ChoreButtonManager.UnitType.Unassigned, true);

            // --- FIX: Replace FindFirstObjectByType with FindAnyObjectByType ---
            var orderManager = FindAnyObjectByType<ChoreButtonOrderManager>();
            if (orderManager != null)
            {
                choreButtonManager.SetOrderManager(orderManager);
                orderManager.RegisterNewButton(choreButtonManager);
            }
        }
    }

    private void SaveChoreData(string id, int index)
    {
        var data = new UnitButtonData
        {
            id = id,
            text = string.Empty,
            unitType = ChoreButtonManager.UnitType.Unassigned,
            siblingIndex = index
        };

        PrefsManager.SaveUnitButtonData(data);

        List<string> existingIds = PrefsManager.LoadButtonIDs();
        int clampedIndex = Mathf.Clamp(index, 0, existingIds.Count);
        existingIds.Insert(clampedIndex, id);
        PrefsManager.SaveButtonIDs(existingIds);
    }

    private void NotifyParallaxManagerNextFrame()
    {
        if (parallaxManager == null)
        {
            parallaxManager = Object.FindAnyObjectByType<ParallaxBackgroundManager>();
        }

        if (parallaxManager != null)
        {
            StartCoroutine(InvokeAfterFrame(() => parallaxManager.RecalculateParallaxPositions()));
        }
    }

    private IEnumerator InvokeAfterFrame(System.Action callback)
    {
        yield return new WaitForEndOfFrame();
        callback?.Invoke();
    }
}