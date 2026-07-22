using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[RequireComponent(typeof(ScrollRect))]
public class ScrollViewRaycastController : MonoBehaviour, ICanvasRaycastFilter
{
    #region Serialized Fields
    [Header("Raycast Exclusion Zone")]
    [SerializeField] private RectTransform exclusionZone;

    [Header("Alternative: Manual Exclusion")]
    [SerializeField] private bool useManualExclusion = false;
    [SerializeField] private Rect manualExclusionRect;
    #endregion

    #region Private Fields
    private ScrollRect scrollRect;
    private RectTransform rectTransform;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        InitializeComponents();
    }

    #endregion

    #region Initialization
    private void InitializeComponents()
    {
        scrollRect = GetComponent<ScrollRect>();
        rectTransform = GetComponent<RectTransform>();
    }
    #endregion

    #region ICanvasRaycastFilter Implementation

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        Vector2 localPoint = ScreenPointToLocalPoint(screenPoint, eventCamera);

        if (ShouldExcludePoint(screenPoint, localPoint, eventCamera))
        {
            return false;
        }

        return true;
    }
    #endregion

    #region Point Conversion
    private Vector2 ScreenPointToLocalPoint(Vector2 screenPoint, Camera eventCamera)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rectTransform,
            screenPoint,
            eventCamera,
            out Vector2 localPoint
        );
        return localPoint;
    }
    #endregion

    #region Exclusion Logic
    private bool ShouldExcludePoint(Vector2 screenPoint, Vector2 localPoint, Camera eventCamera)
    {
        if (exclusionZone != null)
        {
            return IsPointInExclusionZone(screenPoint, eventCamera);
        }
        else if (useManualExclusion)
        {
            return manualExclusionRect.Contains(localPoint);
        }

        return false;
    }

    private bool IsPointInExclusionZone(Vector2 screenPoint, Camera eventCamera)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            exclusionZone,
            screenPoint,
            eventCamera,
            out Vector2 exclusionLocalPoint
        );

        return exclusionZone.rect.Contains(exclusionLocalPoint);
    }
    #endregion
}
