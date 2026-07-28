using UnityEngine;
using TMPro;
using System.Collections;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class TMPInputFieldEnhancer : MonoBehaviour, IPointerClickHandler
{
    [Header("Caret Settings")]
    public Color caretColor = Color.black;
    public int caretWidth = 2;
    public float caretBlinkRate = 0.8f;

    [Header("Touch Selection")]
    public bool enableTouchSelection = true;

    [Header("Hover Effects")]
    public bool enableHoverEffect = true;
    public float hoverScale = 1.02f;
    public float scaleSpeed = 5f;

    private TMP_InputField inputField;
    private RectTransform rectTransform;
    private RectTransform textAreaRectTransform;
    private TMP_Text tmpTextComponent;

    private Vector3 targetScale = Vector3.one;
    private Vector3 originalScale = Vector3.one;

    private string androidTextCache = "";

    void Start()
    {
        InitializeComponents();
        AddEventListeners();
        ApplyCaretSettings();

#if UNITY_ANDROID && !UNITY_EDITOR
        if (inputField != null)
            inputField.shouldHideMobileInput = true;
#endif
    }

    void Update()
    {
        if (enableHoverEffect && rectTransform != null)
        {
            rectTransform.localScale = Vector3.Lerp(
                rectTransform.localScale, targetScale, Time.deltaTime * scaleSpeed);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        // Re-apply caret settings every frame on Android as the IME can reset them
        if (inputField != null && inputField.isFocused)
            ApplyCaretSettings();
#endif
    }

    void InitializeComponents()
    {
        inputField = GetComponent<TMP_InputField>();
        rectTransform = GetComponent<RectTransform>();

        if (inputField != null)
        {
            tmpTextComponent = inputField.textComponent;

            Transform textArea = inputField.transform.Find("Text Area");
            if (textArea != null)
                textAreaRectTransform = textArea.GetComponent<RectTransform>();
        }

        originalScale = rectTransform != null ? rectTransform.localScale : Vector3.one;
    }

    void AddEventListeners()
    {
        if (inputField != null)
        {
            inputField.onSelect.AddListener(OnInputFieldSelected);
            inputField.onDeselect.AddListener(OnInputFieldDeselected);
            inputField.onEndEdit.AddListener(OnEndEdit);
        }
    }

    void ApplyCaretSettings()
    {
        if (inputField == null) return;

        // skip if already correct — avoids rebuilding the caret mesh every frame while typing
        if (inputField.customCaretColor &&
            inputField.caretWidth == caretWidth &&
            Mathf.Approximately(inputField.caretBlinkRate, caretBlinkRate) &&
            inputField.caretColor.Equals(caretColor))
            return;

        inputField.caretWidth = caretWidth;
        inputField.caretBlinkRate = caretBlinkRate;
        inputField.caretColor = caretColor;
        inputField.customCaretColor = true;
    }

    // ── Focus events ──────────────────────────────────────────────────────────

    private void OnInputFieldSelected(string value)
    {
        androidTextCache = inputField.text;
        ApplyCaretSettings();

#if UNITY_ANDROID && !UNITY_EDITOR
    StartCoroutine(RestoreAndroidTextCoroutine());
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
private IEnumerator RestoreAndroidTextCoroutine()
{
    float timeout = 3f;
    float elapsed = 0f;

    while (elapsed < timeout)
    {
        yield return new WaitForSeconds(0.05f);
        elapsed += 0.05f;

        if (TouchScreenKeyboard.visible)
        {
            // Only step in if the keyboard actually wiped the text (the known
            // Unity bug). If the user has already typed something, don't touch it.
            if (string.IsNullOrEmpty(inputField.text) && !string.IsNullOrEmpty(androidTextCache))
            {
                inputField.SetTextWithoutNotify(androidTextCache);
                if (inputField.touchScreenKeyboard != null)
                    inputField.touchScreenKeyboard.text = androidTextCache;

                int pos = androidTextCache.Length;
                inputField.caretPosition = pos;
                inputField.selectionAnchorPosition = pos;
                inputField.selectionFocusPosition = pos;
                ApplyCaretSettings();
            }
            yield break;
        }
    }
}
#endif

    private void OnInputFieldDeselected(string value) { }

    private void OnEndEdit(string value) { }

    // ── Pointer click ─────────────────────────────────────────────────────────

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!enableTouchSelection || inputField == null) return;

        inputField.Select();
        inputField.ActivateInputField();

        RectTransform refRect = textAreaRectTransform != null
            ? textAreaRectTransform : rectTransform;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            refRect,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 localPoint);

        int charIndex = GetCharacterIndexFromPosition(localPoint, refRect);
        ApplyCaretIndex(charIndex);
    }

    private void ApplyCaretIndex(int index)
    {
        inputField.caretPosition = index;
        inputField.selectionAnchorPosition = index;
        inputField.selectionFocusPosition = index;
    }

    int GetCharacterIndexFromPosition(Vector2 localPoint, RectTransform referenceRect)
    {
        if (tmpTextComponent == null || string.IsNullOrEmpty(inputField.text))
            return 0;

        tmpTextComponent.ForceMeshUpdate();
        TMP_TextInfo textInfo = tmpTextComponent.textInfo;
        if (textInfo == null || textInfo.characterCount == 0) return 0;

        Vector3 worldPoint = referenceRect.TransformPoint(
            new Vector3(localPoint.x, localPoint.y, 0f));
        Vector2 textLocalPos = tmpTextComponent.transform.InverseTransformPoint(worldPoint);

        float bestDistance = float.MaxValue;
        int bestIndex = 0;

        for (int i = 0; i < textInfo.characterCount; i++)
        {
            TMP_CharacterInfo c = textInfo.characterInfo[i];
            if (!c.isVisible) continue;

            float midX = (c.topLeft.x + c.topRight.x) * 0.5f;
            float dist = Mathf.Abs(textLocalPos.x - midX)
                       + Mathf.Abs(textLocalPos.y - c.baseLine);

            if (dist < bestDistance)
            {
                bestDistance = dist;
                bestIndex = (textLocalPos.x < midX) ? i : i + 1;
            }
        }

        return Mathf.Clamp(bestIndex, 0, inputField.text.Length);
    }

    public void OnPointerEnter()
    {
        if (enableHoverEffect) targetScale = Vector3.one * hoverScale;
    }

    public void OnPointerExit()
    {
        if (enableHoverEffect) targetScale = originalScale;
    }


    public void FocusInputField()
    {
        if (inputField == null) return;

        inputField.Select();
        inputField.ActivateInputField();
    }

    public void ClearInput()
    {
        if (inputField != null) inputField.text = "";
    }

    void OnDestroy()
    {
        if (inputField != null)
        {
            inputField.onSelect.RemoveListener(OnInputFieldSelected);
            inputField.onDeselect.RemoveListener(OnInputFieldDeselected);
            inputField.onEndEdit.RemoveListener(OnEndEdit);
        }
    }
}
