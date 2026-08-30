using UnityEngine;
using TMPro;
using System.Collections;

public class SpeechBubbleController : MonoBehaviour
{
    public enum ExpandDirection
    {
        Center,
        Left,
        Right
    }

    [Header("Growth Direction")]
    [SerializeField] private ExpandDirection expandDirection = ExpandDirection.Left;

    [Header("Typewriter Effect")]
    [SerializeField] private float charactersPerSecond = 30f;
    [SerializeField] private Camera visibilityCamera;

    [Header("Padding (extra space around text)")]
    public Vector2 padding = new Vector2(20f, 15f);

    [Header("Minimum Size")]
    public Vector2 minSize = new Vector2(40f, 30f);

    [Header("Text Box Constraints")]
    [SerializeField] private float maxTextWidth = 3f;
    [SerializeField] private bool autoHeight = true;
    [SerializeField] private float maxTextHeight = 2f;

    [Header("9-Slice Vertical Correction")]
    [SerializeField] private bool autoCorrectSliceOffset = true;
    [SerializeField] private float manualYOffset = 0f;

    [Header("Keep On Screen")]
    [SerializeField] private bool clampToCamera = true;
    [Tooltip("Gap kept from the screen edge, in viewport units (0 = touching the edge, 0.1 = 10% of the screen).")]
    [SerializeField, Range(0f, 0.2f)] private float screenEdgeMargin = 0.02f;

    private SpriteRenderer spriteRenderer;
    private TextMeshPro tmpText;
    private BoxCollider2D boxCollider;

    private TownieDialogManager ownerManager;

    private Coroutine typewriterCoroutine;
    private int totalCharacterCount;
    private float lastTargetWidth;
    private float lastTargetHeight;
    private bool currentFlip;
    private float anchorX;
    private float anchorY;
    private ExpandDirection currentEffectiveDirection;
    private int lastVisibleLineIndex; 
    private float topAnchorOffset;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        tmpText = GetComponentInChildren<TextMeshPro>();
        boxCollider = GetComponent<BoxCollider2D>();
        spriteRenderer.drawMode = SpriteDrawMode.Sliced;
        boxCollider.isTrigger = true;
    }

    private float GetSliceVerticalOffset()
    {
        if (!autoCorrectSliceOffset || spriteRenderer.sprite == null)
            return manualYOffset;

        Vector4 border = spriteRenderer.sprite.border;
        float ppu = spriteRenderer.sprite.pixelsPerUnit;

        float correction = (border.y - border.w) / ppu / 2f;
        return correction + manualYOffset;
    }

    private void ApplyBubbleSize(float width, float height, bool flip)
    {
        width = Mathf.Max(width, minSize.x);
        height = Mathf.Max(height, minSize.y);

        spriteRenderer.size = new Vector2(width, height);
        boxCollider.size = new Vector2(width, height);

        float colliderX = flip ? -width / 2f : width / 2f;
        boxCollider.offset = new Vector2(colliderX, height / 2f);

        tmpText.transform.localPosition = new Vector3(
            colliderX,
            height - (padding.y / 2f) + GetSliceVerticalOffset() - topAnchorOffset,
            tmpText.transform.localPosition.z
        );

        if (currentEffectiveDirection == ExpandDirection.Center)
        {
            Vector3 rootPos = transform.localPosition;
            rootPos.x = anchorX - width / 2f;
            transform.localPosition = rootPos;
        }
    }

    private float GetHeightForLine(int lineIndex)
    {
        TMP_TextInfo textInfo = tmpText.textInfo;
        if (textInfo.lineCount == 0) return minSize.y;

        lineIndex = Mathf.Clamp(lineIndex, 0, textInfo.lineCount - 1);

        float topY = textInfo.lineInfo[0].ascender;
        float bottomY = textInfo.lineInfo[lineIndex].descender;
        float scaleY = tmpText.transform.localScale.y;

        return Mathf.Max((topY - bottomY) * scaleY + padding.y, minSize.y);
    }

    public void SetText(string text, TownieDialogManager manager, Vector2 offset)
    {
        ownerManager = manager;
        anchorX = offset.x;
        anchorY = offset.y;
        tmpText.alignment = TextAlignmentOptions.Top;
        Vector2 preferredSize = tmpText.GetPreferredValues(text, Mathf.Infinity, Mathf.Infinity);
        bool needsWrap = preferredSize.x > maxTextWidth;
        tmpText.textWrappingMode = needsWrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        float wrapWidth = needsWrap ? maxTextWidth : preferredSize.x;
        tmpText.rectTransform.sizeDelta = new Vector2(wrapWidth, 1000f);
        tmpText.text = text;
        tmpText.ForceMeshUpdate();
        totalCharacterCount = tmpText.textInfo.characterCount;
        Bounds textBounds = tmpText.textBounds;
        Vector3 tmpScale = tmpText.transform.localScale;
        Vector2 textSize = new Vector2(textBounds.size.x * tmpScale.x, textBounds.size.y * tmpScale.y);
        tmpText.rectTransform.sizeDelta = new Vector2(wrapWidth, autoHeight ? textSize.y : maxTextHeight);
        tmpText.ForceMeshUpdate();
        topAnchorOffset = tmpText.textInfo.lineInfo[0].ascender * tmpText.transform.localScale.y;
        float targetWidth = Mathf.Max(textSize.x + padding.x, minSize.x);
        float targetHeight = Mathf.Max(textSize.y + padding.y, minSize.y);
        lastTargetWidth = targetWidth;
        lastTargetHeight = targetHeight;
        ExpandDirection effectiveDirection = GetEffectiveDirection(anchorX, targetWidth, anchorY, transform.localPosition.z);
        currentEffectiveDirection = effectiveDirection;
        bool shouldFlip = expandDirection != ExpandDirection.Center && effectiveDirection != expandDirection;
        currentFlip = shouldFlip;
        spriteRenderer.flipX = shouldFlip;
        float effectiveAnchorX = shouldFlip ? -anchorX : anchorX;
        Vector3 rootPos = transform.localPosition;
        rootPos.x = effectiveDirection == ExpandDirection.Center ? anchorX - minSize.x / 2f : effectiveAnchorX;
        rootPos.y = anchorY;
        transform.localPosition = rootPos;
        ApplyBubbleSize(targetWidth, minSize.y, shouldFlip);
        ClampToCamera();

        if (typewriterCoroutine != null)
            StopCoroutine(typewriterCoroutine);
        tmpText.maxVisibleCharacters = 0;
        lastVisibleLineIndex = -1;
        typewriterCoroutine = StartCoroutine(TypeText());
    }

    public void UpdateAnchor(float newAnchorX, float newAnchorY)
    {
        anchorX = newAnchorX;
        anchorY = newAnchorY;
        ExpandDirection newEffective = GetEffectiveDirection(anchorX, lastTargetWidth, anchorY, transform.localPosition.z);
        currentEffectiveDirection = newEffective;
        bool shouldFlip = expandDirection != ExpandDirection.Center && newEffective != expandDirection;
        currentFlip = shouldFlip;
        spriteRenderer.flipX = shouldFlip;
        float colliderX = shouldFlip ? -lastTargetWidth / 2f : lastTargetWidth / 2f;
        boxCollider.offset = new Vector2(colliderX, boxCollider.offset.y);
        Vector3 tp = tmpText.transform.localPosition;
        tp.x = colliderX;
        tmpText.transform.localPosition = tp;
        float effectiveAnchorX = shouldFlip ? -anchorX : anchorX;
        Vector3 pos = transform.localPosition;
        pos.x = newEffective == ExpandDirection.Center ? anchorX - lastTargetWidth / 2f : effectiveAnchorX;
        pos.y = anchorY;
        transform.localPosition = pos;
        ClampToCamera();
    }

    private ExpandDirection GetEffectiveDirection(float anchorX, float width, float localY, float localZ)
    {
        if (!clampToCamera || expandDirection == ExpandDirection.Center)
            return expandDirection;

        Camera cam = visibilityCamera != null ? visibilityCamera : Camera.main;
        if (cam == null) return expandDirection;

        if (!WouldClipHorizontally(expandDirection, anchorX, width, localY, localZ, cam))
            return expandDirection;

        ExpandDirection flipped = expandDirection == ExpandDirection.Left ? ExpandDirection.Right : ExpandDirection.Left;
        return WouldClipHorizontally(flipped, anchorX, width, localY, localZ, cam) ? expandDirection : flipped;
    }

    private bool WouldClipHorizontally(ExpandDirection dir, float anchorX, float width, float localY, float localZ, Camera cam)
    {
        float leftX = dir == ExpandDirection.Right ? anchorX : anchorX - width;
        float rightX = dir == ExpandDirection.Left ? anchorX : anchorX + width;
        Vector3 localLeft = new Vector3(leftX, localY, localZ);
        Vector3 localRight = new Vector3(rightX, localY, localZ);
        Vector3 worldLeft = transform.parent != null ? transform.parent.TransformPoint(localLeft) : localLeft;
        Vector3 worldRight = transform.parent != null ? transform.parent.TransformPoint(localRight) : localRight;
        Vector3 vpLeft = cam.WorldToViewportPoint(worldLeft);
        Vector3 vpRight = cam.WorldToViewportPoint(worldRight);

        if (vpLeft.z <= 0f || vpRight.z <= 0f) return false;

        return vpLeft.x < screenEdgeMargin || vpRight.x > 1f - screenEdgeMargin;
    }

    private void ClampToCamera()
    {
        if (!clampToCamera) return;
        Camera cam = visibilityCamera != null ? visibilityCamera : Camera.main;
        if (cam == null) return;
        Bounds b = spriteRenderer.bounds;
        float z = b.center.z;
        Vector3 vpMin = cam.WorldToViewportPoint(new Vector3(b.min.x, b.min.y, z));
        Vector3 vpMax = cam.WorldToViewportPoint(new Vector3(b.max.x, b.max.y, z));
        if (vpMin.z <= 0f) return;
        float dxViewport = 0f;
        if (vpMin.x < screenEdgeMargin)
            dxViewport = screenEdgeMargin - vpMin.x;
        else if (vpMax.x > 1f - screenEdgeMargin)
            dxViewport = (1f - screenEdgeMargin) - vpMax.x;
        if (dxViewport == 0f) return;
        Vector3 worldA = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, vpMin.z));
        Vector3 worldB = cam.ViewportToWorldPoint(new Vector3(0.5f + dxViewport, 0.5f, vpMin.z));
        Vector3 worldDelta = worldB - worldA;
        transform.position += new Vector3(worldDelta.x, 0f, 0f);
    }

    private IEnumerator TypeText()
    {
        yield return new WaitUntil(IsOwnerFullyVisible);
        float charactersShown = 0f;
        int lastVisibleCount = -1;

        while (charactersShown < totalCharacterCount)
        {
            charactersShown += charactersPerSecond * Time.deltaTime;
            int visibleCount = Mathf.Min(Mathf.FloorToInt(charactersShown), totalCharacterCount);
            tmpText.maxVisibleCharacters = visibleCount;

            if (visibleCount != lastVisibleCount)
            {
                lastVisibleCount = visibleCount;
                int charIndex = Mathf.Clamp(visibleCount - 1, 0, totalCharacterCount - 1);
                int lineIndex = tmpText.textInfo.characterInfo[charIndex].lineNumber;

                if (lineIndex != lastVisibleLineIndex)
                {
                    lastVisibleLineIndex = lineIndex;
                    float growHeight = Mathf.Min(GetHeightForLine(lineIndex), lastTargetHeight);
                    ApplyBubbleSize(lastTargetWidth, growHeight, currentFlip);
                    ClampToCamera();
                }
            }
            yield return null;
        }

        tmpText.maxVisibleCharacters = totalCharacterCount;
        ApplyBubbleSize(lastTargetWidth, lastTargetHeight, currentFlip);
        ClampToCamera();
        typewriterCoroutine = null;
    }

    private bool IsOwnerFullyVisible()
    {
        if (ownerManager == null) return true;

        Camera cam = visibilityCamera != null ? visibilityCamera : Camera.main;
        if (cam == null) return true;

        SpriteRenderer bubbleRenderer = GetComponent<SpriteRenderer>();
        if (bubbleRenderer != null)
        {
            Bounds b = bubbleRenderer.bounds;
            Vector3[] corners = new Vector3[4];
            corners[0] = new Vector3(b.min.x, b.min.y, b.center.z);
            corners[1] = new Vector3(b.min.x, b.max.y, b.center.z);
            corners[2] = new Vector3(b.max.x, b.min.y, b.center.z);
            corners[3] = new Vector3(b.max.x, b.max.y, b.center.z);

            foreach (Vector3 corner in corners)
            {
                Vector3 viewportPoint = cam.WorldToViewportPoint(corner);
                if (viewportPoint.z > 0f &&
                    viewportPoint.x >= 0f && viewportPoint.x <= 1f &&
                    viewportPoint.y >= 0f && viewportPoint.y <= 1f)
                    return true;
            }
            return false;
        }

        SpriteRenderer npcRenderer = ownerManager.NpcSpriteRenderer;
        if (npcRenderer == null) return true;

        Bounds npcBounds = npcRenderer.bounds;
        Vector3[] npcCorners = new Vector3[4];
        npcCorners[0] = new Vector3(npcBounds.min.x, npcBounds.min.y, npcBounds.center.z);
        npcCorners[1] = new Vector3(npcBounds.min.x, npcBounds.max.y, npcBounds.center.z);
        npcCorners[2] = new Vector3(npcBounds.max.x, npcBounds.min.y, npcBounds.center.z);
        npcCorners[3] = new Vector3(npcBounds.max.x, npcBounds.max.y, npcBounds.center.z);

        foreach (Vector3 corner in npcCorners)
        {
            Vector3 viewportPoint = cam.WorldToViewportPoint(corner);
            if (viewportPoint.z > 0f &&
                viewportPoint.x >= 0f && viewportPoint.x <= 1f &&
                viewportPoint.y >= 0f && viewportPoint.y <= 1f)
                return true;
        }
        return false;
    }

    private void OnMouseDown()
    {
        if (ownerManager != null)
            TownieDialogManager.DismissCurrentTalk();
    }
}