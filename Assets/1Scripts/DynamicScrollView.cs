using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(ScrollRect))]
public class DynamicScrollView : MonoBehaviour
{
    [Header("Button Prefab")]
    public GameObject buttonPrefab;

    [Header("Grid Settings")]
    public int columnsPerRow = 3;
    public float rowSpacing = 10f;
    public int rowsBeforeScroll = 2;
    public float bottomPadding = 150f;

    [Header("Excluded Children")]
    public string[] excludedChildNames = { };

    private ScrollRect scrollRect;
    private RectTransform content;
    private RectTransform viewport;
    private float buttonHeight;
    private int lastButtonCount = -1;

    private void Awake()
    {
        scrollRect = GetComponent<ScrollRect>();
        content = scrollRect.content;
        viewport = scrollRect.viewport;

        if (content.GetComponent<ContentSizeFitter>() != null)
            Debug.LogError("DynamicScrollView: Remove the ContentSizeFitter from Content — " +
                           "it overrides this script and prevents scrolling.");

        if (buttonPrefab != null)
        {
            RectTransform rt = buttonPrefab.GetComponent<RectTransform>();
            buttonHeight = rt.sizeDelta.y;

            if (buttonHeight <= 0f)
            {
                Debug.LogWarning("DynamicScrollView: Prefab sizeDelta.y is 0, defaulting to 100. " +
                                 "Set the height on the prefab RectTransform.");
                buttonHeight = 100f;
            }
        }
        else
        {
            Debug.LogWarning("DynamicScrollView: No prefab assigned, defaulting button height to 100.");
            buttonHeight = 100f;
        }
    }

    private void Update()
    {
        int count = CountButtons();
        if (count == lastButtonCount) return;

        lastButtonCount = count;
        ApplyScrollHeight(count);
    }

    private void ApplyScrollHeight(int totalButtonCount)
    {
        float viewportHeight = viewport.rect.height;

        int totalRows = Mathf.CeilToInt((float)totalButtonCount / columnsPerRow);
        int extraRows = Mathf.Max(0, totalRows - rowsBeforeScroll);

        float newHeight = viewportHeight + RowsToHeight(extraRows) + bottomPadding;

        content.sizeDelta = new Vector2(content.sizeDelta.x, newHeight);

        if (extraRows == 0)
            scrollRect.verticalNormalizedPosition = 1f;
    }

    private float RowsToHeight(int rows)
    {
        if (rows <= 0) return 0f;
        return rows * buttonHeight + Mathf.Max(0, rows - 1) * rowSpacing;
    }

    private int CountButtons()
    {
        int count = 0;
        foreach (Transform child in content)
        {
            if (!child.gameObject.activeInHierarchy) continue;
            if (IsExcluded(child.name)) continue;
            count++;
        }
        return count;
    }

    private bool IsExcluded(string childName)
    {
        if (excludedChildNames == null) return false;
        foreach (string e in excludedChildNames)
            if (childName == e) return true;
        return false;
    }
}