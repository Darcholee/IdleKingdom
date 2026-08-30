using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine.EventSystems;

public class ChoreButtonManager : MonoBehaviour
{
    #region Enums
    public enum UnitType { Unassigned, Spearer, Archer, Knight, Mage }
    #endregion

    #region Serialized Fields
    [Header("UI References")]
    [SerializeField] private Button button;
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private TextMeshProUGUI inputLabel;

    [Header("Dropdown UI")]
    [SerializeField] private Button dropdownHeaderButton;
    [SerializeField] private GameObject dropdownOptionsPanel;
    [SerializeField] private Button spearmanButton;
    [SerializeField] private Button archerButton;
    [SerializeField] private Button knightButton;
    [SerializeField] private Button mageButton;

    [Header("Header Vertical Movement")]
    [SerializeField] private AnimationCurve headerVerticalCurve = AnimationCurve.EaseInOut(0, 0, 1, 0);
    [SerializeField] private float headerEditModeYOffset = -19.5f;

    [Header("Edit Toggle")]
    [SerializeField] private Button editButton;
    [SerializeField] private Sprite editOnSprite;
    [SerializeField] private Sprite editOffSprite;
    [SerializeField] private float centerOffset = 0f;

    [Header("Main Button Sprites")]
    [SerializeField] private Sprite normalModeSprite;
    [SerializeField] private Sprite editModeSprite;
    [SerializeField] private Sprite[] recruitSpritesOverride;
    [SerializeField] private int recruitAnimationFrameRate = 10;

    [Header("Chore Progress Sprites")]
    [SerializeField] private Image progressSpriteImage;
    [SerializeField] private Sprite[] choreProgressSprites;

    [Header("Audio")]
    [SerializeField] private AudioClip spearerSound;
    [SerializeField] private AudioClip archerSound;
    [SerializeField] private AudioClip knightSound;
    [SerializeField] private AudioClip mageSound;
    [SerializeField] private AudioClip buttonPressSound;
    [SerializeField] private AudioClip editButtonSound;
    [SerializeField] private AudioClip dropdownSound;
    [SerializeField] private AudioClip holdSound;
    [SerializeField] private AudioClip swipeSound;
    [SerializeField] private AudioClip capReachedSound;

    // --- NEW: Audio cooldown to prevent spam ---
    [Header("Audio Cooldown")]
    [SerializeField] private float minAudioGap = 0.5f;
    [SerializeField] private float maxAudioGap = 1.5f;
    private float nextAudioAllowedTime = 0f;

    [Header("Swipe to Delete")]
    [SerializeField] private float holdDuration = 0.25f;
    [SerializeField] private float deleteThreshold = 160f;
    [Range(0f, 1f)]
    [SerializeField] private float dragResistance = 0.4f;
    [SerializeField] private float flyOffSpeed = 1400f;
    [SerializeField] private float flyOffAcceleration = 4000f;
    [SerializeField] private float snapBackDuration = 0.22f;

    [Header("Hold Vibration")]
    [Range(1, 500)]
    [SerializeField] private int vibrationDurationMs = 50;
    [Range(1, 255)]
    [SerializeField] private int vibrationAmplitude = 128;

    [Header("Hold Pulse")]
    [Range(1f, 1.5f)]
    [SerializeField] private float pulsePeakScale = 1.06f;
    [SerializeField] private float buttonScaleMultiplier = 1f;
    [Range(0.01f, 0.5f)]
    [SerializeField] private float pulseHalfDuration = 0.07f;

    [Header("Reordering")]
    [SerializeField] private float reorderThreshold = 50f;
    [SerializeField] private float reorderWaitTimeMax = 0.5f;
    [SerializeField] private float reorderWaitTimeMin = 0.1f;
    [SerializeField] private int reorderTransitionSteps = 3;
    [SerializeField] private float cameraMoveSpeed = 5f;
    #endregion

    #region Properties
    public string Id => buttonID;
    public UnitType Type => unitType;
    public float HoldDuration => holdDuration;
    public float DeleteThreshold => deleteThreshold;
    public bool IsAnimating => swipeAnimating;
    public float SwipeOffset { get; private set; }
    public int VibrationDurationMs => vibrationDurationMs;
    public int VibrationAmplitude => vibrationAmplitude;
    public float PulsePeakScale => pulsePeakScale;
    public float PulseHalfDuration => pulseHalfDuration;
    public bool IsReordering { get; private set; }
    public bool IsEditing => editingEnabled;
    public float ReorderThreshold => reorderThreshold;
    public float ReorderWaitTime => reorderWaitTimeMax;
    public event System.Action<Vector3> OnReorderSwapComplete;
    public RectTransform ButtonRect => buttonRect;
    public RectTransform ContainerRect => GetComponent<RectTransform>();
    #endregion

    #region Private Fields
    private Image buttonImage;
    private Image editSpriteImage;
    private TMPStaticWave staticWaveComponent;
    private Image dropdownHeaderImage;
    private ScrollRect scrollRect;
    private AudioSource audioSource;
    private AudioSource gameManagerAudioSource;
    private Coroutine recruitAnimCoroutine;
    private Sprite[] recruitFrameSprites;
    private Vector2 headerDefaultAnchoredPosition;
    private Coroutine headerVerticalMovementCoroutine;

    private string customText = "";
    private bool editingEnabled = false;
    private UnitType unitType = UnitType.Unassigned;
    private string buttonID;
    private bool isDropdownOpen = false;
    private Sprite defaultDropdownSprite;
    private bool isPressed = false;
    private bool isPlayingUnitSound = false;
    private bool swipeAnimating = false;

    private bool holdWasCompleted = false;
    private bool suppressNextClick = false;
    private Coroutine swapCoroutine;
    private bool isSwapping = false;
    private Camera dragCanvasOriginalCamera;

    private RectTransform buttonRect;
    private RectTransform headerRect;
    private RectTransform editButtonRect;

    private float buttonRestX;
    private float buttonRestY;
    private float headerRestX;
    private float headerRestY;
    private float editButtonRestX;

    private float releaseVelocity = 0f;
    private Vector3 originalButtonScale = Vector3.one;
    private Vector3 originalHeaderScale = Vector3.one;
    private bool hasStoredOriginalScales = false;

    private bool reorderHoldCompleted = false;
    private Vector2 reorderStartPosition;
    private int reorderStepCount = 0;
    private Coroutine cameraMoveCoroutine;
    private ChoreButtonOrderManager orderManager;

    private float reorderVisualOffset = 0f;
    private RectTransform borderRect;
    private float reorderRestY_border;
    private float scrollCorrectionVisualOffsetY = 0f;
    private Coroutine scrollCorrectionCoroutine;

    private LayoutElement layoutElement;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        InitializeComponents();
        SetupEventListeners();
        InitializeDropdown();
        ApplyInitialStates();
        ApplyButtonScale();

        buttonRect = button.GetComponent<RectTransform>();
        layoutElement = GetComponent<LayoutElement>();
        if (layoutElement == null)
        {
            layoutElement = gameObject.AddComponent<LayoutElement>();
            Debug.LogWarning($"[ChoreButtonManager] {gameObject.name}: LayoutElement missing – added dynamically. Please add in prefab.");
        }
        layoutElement.ignoreLayout = false;
    }

    private void OnTransformParentChanged() => SaveCurrentState();
    #endregion

    #region Public Methods
    public void Initialize(string id, string text, UnitType type, bool startEditable = false)
    {
        buttonID = id;
        customText = text;
        unitType = type;
        inputField.text = text;
        inputLabel.text = text;
        SetDropdownHeaderForType(type);
        editingEnabled = startEditable;
        ApplyEditingState();
        UpdateEditToggleVisual();
        SaveCurrentState();
        DailyWrapup.Instance?.RegisterChore(buttonID, customText);
        RefreshProgressSprite();
        if (startEditable) StartCoroutine(FocusNextFrame());
    }

    public void SetUnitType(UnitType type)
    {
        unitType = type;
        SetDropdownHeaderForType(type);
        SaveCurrentState();
    }

    public void ToggleEditing()
    {
        editingEnabled = !editingEnabled;
        ApplyEditingState();
        UpdateEditToggleVisual();
        if (editingEnabled) StartCoroutine(FocusNextFrame());
        if (editingEnabled && audioSource != null && editButtonSound != null)
            audioSource.PlayOneShot(editButtonSound);

        if (editingEnabled)
            orderManager?.NotifyEditingStarted(this);
        else
            orderManager?.NotifyEditingStopped(this);
    }

    public void CloseEditingExternally()
    {
        if (!editingEnabled) return;
        editingEnabled = false;
        ApplyEditingState();
        UpdateEditToggleVisual();
    }

    public void DeleteSelf()
    {
        if (orderManager != null)
            orderManager.RemoveButton(this);

        PrefsManager.DeleteUnitButtonData(buttonID);
        var ids = PrefsManager.LoadButtonIDs();
        ids.Remove(buttonID);
        PrefsManager.SaveButtonIDs(ids);
        StartCoroutine(NotifyParallaxAfterDestroy());
        DailyWrapup.Instance?.UnregisterChore(buttonID);
        if (editingEnabled)
            orderManager?.NotifyEditingStopped(this);
        Destroy(gameObject);
    }

    public void RestoreButtonInteractable()
    {
        button.interactable = !editingEnabled;
    }

    public void SuppressNextClick()
    {
        suppressNextClick = true;
    }

    public void NotifyHoldComplete()
    {
        holdWasCompleted = true;
        audioSource?.PlayOneShot(holdSound);
    }

    public void SetOrderManager(ChoreButtonOrderManager manager)
    {
        orderManager = manager;
    }

    public void BeginReorderHold(Vector2 startPosition)
    {
        reorderHoldCompleted = true;
        reorderStartPosition = startPosition;
        reorderVisualOffset = 0f;
        reorderStepCount = 0;

        if (buttonRect == null)
            buttonRect = button.GetComponent<RectTransform>();
        buttonRestX = buttonRect.anchoredPosition.x;
        buttonRestY = buttonRect.anchoredPosition.y;

        if (headerRect == null)
            headerRect = dropdownHeaderButton?.GetComponent<RectTransform>();
        if (headerRect != null)
        {
            headerRestX = headerRect.anchoredPosition.x;
            headerRestY = headerRect.anchoredPosition.y;
        }

        Canvas dragCanvas = gameObject.GetComponent<Canvas>();
        if (dragCanvas != null)
        {
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            dragCanvasOriginalCamera = dragCanvas.worldCamera;
            dragCanvas.overrideSorting = true;
            dragCanvas.sortingLayerName = "Canvas";
            dragCanvas.sortingOrder = 100;
            if (parentCanvas != null)
                dragCanvas.worldCamera = parentCanvas.worldCamera;
        }

        if (gameObject.GetComponent<UnityEngine.UI.GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Debug.LogWarning($"[ChoreButtonManager] {gameObject.name}: GraphicRaycaster missing – added dynamically.");
        }

        if (orderManager == null)
        {
            orderManager = GetComponentInParent<ChoreButtonOrderManager>();
            if (orderManager == null)
            {
                Debug.LogError($"[ChoreButtonManager] {gameObject.name}: Reorder failed – no ChoreButtonOrderManager found.");
                CancelReorder();
                return;
            }
        }

        AddDragOverlay();
        audioSource?.PlayOneShot(holdSound);
    }

    public void UpdateReorderPosition(float deltaFromBase)
    {
        if (!reorderHoldCompleted) return;

        float resistance = 0.45f;
        float visualDelta = deltaFromBase * (1f - resistance);
        reorderVisualOffset = visualDelta;

        MoveButtonChild(reorderVisualOffset);

        if (IsReordering) return;

        if (Mathf.Abs(deltaFromBase) >= reorderThreshold)
        {
            int direction = deltaFromBase > 0f ? -1 : 1;

            StartCoroutine(PerformReorder(direction));
        }
    }

    public void ResetReorderVisual()
    {
        if (buttonRect != null)
        {
            Vector2 pos = buttonRect.anchoredPosition;
            pos.y = buttonRestY + scrollCorrectionVisualOffsetY;
            buttonRect.anchoredPosition = pos;
        }
        if (headerRect != null)
        {
            Vector2 pos = headerRect.anchoredPosition;
            pos.y = headerRestY + scrollCorrectionVisualOffsetY;
            headerRect.anchoredPosition = pos;
        }
        reorderVisualOffset = 0f;
    }

    private IEnumerator PerformReorder(int direction)
    {
        if (isSwapping) yield break;
        IsReordering = true;

        Vector3 screenPosBefore = GetContainerScreenPosition();

        bool moved = false;
        if (orderManager != null) moved = orderManager.MoveButton(this, direction);

        if (moved)
        {
            reorderStepCount++;

            StartSmoothScrollCorrection(screenPosBefore);

            while (isSwapping) yield return null;
        }

        ResetReorderVisual();
        OnReorderSwapComplete?.Invoke(screenPosBefore);

        yield return new WaitForSeconds(0.05f);
        IsReordering = false;
    }

    private void MoveButtonChild(float offsetY)
    {
        if (buttonRect != null)
        {
            Vector2 pos = buttonRect.anchoredPosition;
            pos.y = buttonRestY + offsetY + scrollCorrectionVisualOffsetY;
            buttonRect.anchoredPosition = pos;
        }
        if (headerRect != null)
        {
            Vector2 pos = headerRect.anchoredPosition;
            pos.y = headerRestY + offsetY + scrollCorrectionVisualOffsetY;
            headerRect.anchoredPosition = pos;
        }
    }

    private void ResetButtonChild()
    {
        if (buttonRect != null)
        {
            Vector2 pos = buttonRect.anchoredPosition;
            pos.y = buttonRestY;
            buttonRect.anchoredPosition = pos;
        }
        if (headerRect != null)
        {
            Vector2 pos = headerRect.anchoredPosition;
            pos.y = headerRestY;
            headerRect.anchoredPosition = pos;
        }
        reorderVisualOffset = 0f;
    }

    public void CancelReorder()
    {
        if (!reorderHoldCompleted) return;

        if (scrollCorrectionCoroutine != null)
        {
            StopCoroutine(scrollCorrectionCoroutine);
            scrollCorrectionCoroutine = null;
            scrollCorrectionVisualOffsetY = 0f;
        }

        reorderHoldCompleted = false;
        IsReordering = false;
        reorderStepCount = 0;
        StartCoroutine(SnapBackButtonCoroutine());

        if (layoutElement != null)
            layoutElement.ignoreLayout = false;

        Canvas dragCanvas = gameObject.GetComponent<Canvas>();
        if (dragCanvas != null)
        {
            dragCanvas.overrideSorting = false;
            dragCanvas.sortingOrder = 0;
            dragCanvas.worldCamera = dragCanvasOriginalCamera;
            dragCanvasOriginalCamera = null;
        }
    }

    public void RequestMove(int direction, System.Action<bool> onComplete)
    {
        StartCoroutine(PerformReorderWithCallback(direction, onComplete));
    }

    private IEnumerator PerformReorderWithCallback(int direction, System.Action<bool> onComplete)
    {
        if (isSwapping) { onComplete?.Invoke(false); yield break; }
        IsReordering = true;

        Vector3 screenPosBefore = GetContainerScreenPosition();

        bool moved = false;
        if (orderManager != null) moved = orderManager.MoveButton(this, direction);

        if (moved)
        {
            reorderStepCount++;

            StartSmoothScrollCorrection(screenPosBefore);

            while (isSwapping) yield return null;
        }

        ResetReorderVisual();
        onComplete?.Invoke(moved);

        yield return new WaitForSeconds(0.02f);
        IsReordering = false;
    }
    #endregion

    #region Swipe API
    public void BeginSwipe()
    {
        if (swipeAnimating) return;
        buttonRect = button?.GetComponent<RectTransform>();
        headerRect = dropdownHeaderButton?.GetComponent<RectTransform>();
        editButtonRect = editButton?.GetComponent<RectTransform>();
        buttonRestX = buttonRect != null ? buttonRect.anchoredPosition.x : 0f;
        headerRestX = headerRect != null ? headerRect.anchoredPosition.x : 0f;
        editButtonRestX = editButtonRect != null ? editButtonRect.anchoredPosition.x : 0f;
        SwipeOffset = 0f;
        releaseVelocity = 0f;
    }

    public void UpdateSwipe(float fingerDelta)
    {
        if (swipeAnimating) return;
        fingerDelta = Mathf.Max(0f, fingerDelta);
        SwipeOffset = ApplyResistance(fingerDelta);
        MoveElements(SwipeOffset);
    }

    public void SetReleaseVelocity(float pixelsPerSecond)
    {
        releaseVelocity = pixelsPerSecond;
    }

    public void CommitDelete()
    {
        if (swipeAnimating) return;
        swipeAnimating = true;
        AudioSource source = gameManagerAudioSource != null ? gameManagerAudioSource : audioSource;
        source?.PlayOneShot(swipeSound);
        StartCoroutine(FlyOffCoroutine());
    }

    public void CancelSwipe()
    {
        if (swipeAnimating) return;
        StartCoroutine(SnapBackCoroutine());
    }
    #endregion

    #region Event Handlers
    public void OnButtonPointerDown(PointerEventData e)
    {
        if (editingEnabled || !button.interactable) return;
        holdWasCompleted = false;
        isPressed = true;
    }

    public void OnButtonPointerUp(PointerEventData e)
    {
        if (!isPressed) return;
        isPressed = false;
    }

    private void OnButtonClicked()
    {
        if (editingEnabled) return;
        if (suppressNextClick)
        {
            suppressNextClick = false;
            return;
        }
        if (holdWasCompleted)
        {
            holdWasCompleted = false;
            return;
        }
        PlayButtonSound();
        PlayRecruitAnimation();
        IncrementUnitCount();
        DailyWrapup.Instance?.RecordPress(buttonID, customText);
        RefreshProgressSprite();
    }
    #endregion

    #region Initialization
    private void InitializeComponents()
    {
        buttonImage = button.GetComponent<Image>();
        editSpriteImage = editButton.GetComponent<Image>();
        scrollRect = GetComponentInParent<ScrollRect>();
        if (orderManager == null)
        {
            orderManager = GetComponentInParent<ChoreButtonOrderManager>();
            if (orderManager == null)
            {
                Debug.LogWarning($"[ChoreButtonManager] {gameObject.name}: orderManager not found in parent – reorder may fail.");
            }
        }
        staticWaveComponent = inputLabel != null ? inputLabel.GetComponent<TMPStaticWave>() : null;
        if (staticWaveComponent != null)
            staticWaveComponent.SetTargetFrameRate(Mathf.RoundToInt(recruitAnimationFrameRate));

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            Debug.LogWarning($"[ChoreButtonManager] {gameObject.name}: AudioSource missing – added dynamically.");
        }
        audioSource.playOnAwake = false;

        if (recruitSpritesOverride != null && recruitSpritesOverride.Length > 0)
            recruitFrameSprites = recruitSpritesOverride;

        if (dropdownHeaderButton != null)
        {
            dropdownHeaderImage = dropdownHeaderButton.GetComponent<Image>();
            var rt = dropdownHeaderButton.GetComponent<RectTransform>();
            if (rt != null) headerDefaultAnchoredPosition = rt.anchoredPosition;
        }

        // Initialize cooldown timer so first press always plays
        nextAudioAllowedTime = 0f;
    }

    private void SetupEventListeners()
    {
        button.onClick.AddListener(OnButtonClicked);
        editButton.onClick.AddListener(ToggleEditing);

        var handler = button.gameObject.GetComponent<SwipeDeleteHandler>()
                   ?? button.gameObject.AddComponent<SwipeDeleteHandler>();
        handler.Initialize(this, GetComponentInParent<ScrollRect>(), button);

        inputField.onEndEdit.AddListener(OnInputFieldEndEdit);
        inputField.onSelect.AddListener(OnInputFieldSelect);

        if (dropdownHeaderButton != null)
            dropdownHeaderButton.onClick.AddListener(ToggleDropdownPanel);

        RegisterDropdownOption(spearmanButton, UnitType.Spearer);
        RegisterDropdownOption(archerButton, UnitType.Archer);
        RegisterDropdownOption(knightButton, UnitType.Knight);
        RegisterDropdownOption(mageButton, UnitType.Mage);
    }

    private void InitializeDropdown()
    {
        if (dropdownHeaderImage != null)
            defaultDropdownSprite = dropdownHeaderImage.sprite;
        dropdownOptionsPanel?.SetActive(false);
        SetupDropdownHeaderRaycast();
    }

    private void ApplyInitialStates()
    {
        ApplyEditingState();
        UpdateEditToggleVisual();
    }
    #endregion

    #region Input Field
    private void OnInputFieldEndEdit(string value)
    {
        customText = value;
        inputLabel.text = value;
        SaveCurrentState();
    }

    private void OnInputFieldSelect(string value) => CenterInputField();

    private void CenterInputField()
    {
        if (scrollRect == null) scrollRect = GetComponentInParent<ScrollRect>();
        StartCoroutine(ScrollToCenter());
    }

    private IEnumerator FocusNextFrame()
    {
        yield return null;
        inputField?.ActivateInputField();
        inputField?.Select();
    }

    private Vector3 GetContainerScreenPosition()
    {
        Canvas canvas = ContainerRect.GetComponentInParent<Canvas>();
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? canvas.worldCamera : null;
        return RectTransformUtility.WorldToScreenPoint(cam, ContainerRect.TransformPoint(ContainerRect.rect.center));
    }
    #endregion

    #region Sprite Management
    private void RestoreNormalSprite()
    {
        if (buttonImage == null) return;
        buttonImage.sprite = editingEnabled ? editModeSprite : normalModeSprite;
    }

    private Sprite GetCurrentProgressSprite()
    {
        if (choreProgressSprites == null || choreProgressSprites.Length == 0) return null;
        int count = DailyWrapup.Instance?.GetPressCount(buttonID) ?? 0;
        int index = Mathf.Clamp(count, 0, choreProgressSprites.Length - 1);
        return choreProgressSprites[index];
    }

    public void RefreshProgressSprite()
    {
        if (progressSpriteImage == null) return;
        Sprite next = GetCurrentProgressSprite();
        if (next != null) progressSpriteImage.sprite = next;
    }

    private void PlayRecruitAnimation()
    {
        if (recruitFrameSprites == null || recruitFrameSprites.Length == 0) return;
        float frameDuration = 1f / recruitAnimationFrameRate;
        float animationDuration = frameDuration * recruitFrameSprites.Length;

        if (staticWaveComponent != null)
            staticWaveComponent.TriggerAnimation(animationDuration);

        if (dropdownHeaderButton != null)
        {
            if (headerVerticalMovementCoroutine != null)
                StopCoroutine(headerVerticalMovementCoroutine);
            headerVerticalMovementCoroutine = StartCoroutine(AnimateHeaderVerticalMovement(animationDuration));
        }
        if (editButton != null) editButton.interactable = false;

        if (recruitAnimCoroutine != null) StopCoroutine(recruitAnimCoroutine);
        recruitAnimCoroutine = StartCoroutine(RecruitAnimationCoroutine());
    }

    private IEnumerator RecruitAnimationCoroutine()
    {
        float frameDuration = 1f / recruitAnimationFrameRate;
        foreach (Sprite frame in recruitFrameSprites)
        {
            if (buttonImage != null) buttonImage.sprite = frame;
            yield return new WaitForSeconds(frameDuration);
        }
        if (buttonImage != null) buttonImage.sprite = editingEnabled ? editModeSprite : normalModeSprite;
        if (editButton != null) editButton.interactable = true;
        recruitAnimCoroutine = null;
    }

    private IEnumerator AnimateHeaderVerticalMovement(float duration)
    {
        if (dropdownHeaderButton == null) yield break;
        RectTransform headerRect = dropdownHeaderButton.GetComponent<RectTransform>();
        if (headerRect == null) yield break;
        float restY = headerDefaultAnchoredPosition.y + (editingEnabled ? headerEditModeYOffset : 0f);
        Vector2 startPosition = new Vector2(headerDefaultAnchoredPosition.x, restY);
        headerRect.anchoredPosition = startPosition;
        float frameRate = recruitAnimationFrameRate;
        if (staticWaveComponent != null) frameRate = staticWaveComponent.GetTargetFrameRate();
        float frameDuration = 1f / frameRate;
        int totalFrames = Mathf.RoundToInt(duration / frameDuration);
        for (int frame = 0; frame < totalFrames; frame++)
        {
            float progress = (float)frame / totalFrames;
            float verticalOffset = headerVerticalCurve.Evaluate(progress);
            headerRect.anchoredPosition = startPosition + new Vector2(0f, verticalOffset);
            yield return new WaitForSeconds(frameDuration);
        }
        headerRect.anchoredPosition = startPosition;
    }
    #endregion

    #region Dropdown
    private void RegisterDropdownOption(Button btn, UnitType type)
    {
        if (btn == null) return;
        var sprite = btn.GetComponent<Image>()?.sprite;
        btn.onClick.AddListener(() => SelectDropdownOption(sprite, type));
    }

    private void SelectDropdownOption(Sprite sprite, UnitType type)
    {
        if (dropdownHeaderImage != null)
        {
            dropdownHeaderImage.sprite = sprite;
            dropdownHeaderImage.enabled = true;
        }
        SetUnitType(type);
        CloseDropdownPanel();
        audioSource?.PlayOneShot(dropdownSound);
    }

    private void SetDropdownHeaderForType(UnitType type)
    {
        if (dropdownHeaderImage == null) return;
        Sprite sprite = type switch
        {
            UnitType.Spearer => spearmanButton?.GetComponent<Image>()?.sprite,
            UnitType.Archer => archerButton?.GetComponent<Image>()?.sprite,
            UnitType.Knight => knightButton?.GetComponent<Image>()?.sprite,
            UnitType.Mage => mageButton?.GetComponent<Image>()?.sprite,
            _ => defaultDropdownSprite
        };
        dropdownHeaderImage.sprite = sprite ?? defaultDropdownSprite;
        dropdownHeaderImage.enabled = true;
    }

    private void ToggleDropdownPanel()
    {
        isDropdownOpen = !isDropdownOpen;
        dropdownOptionsPanel?.SetActive(isDropdownOpen);
        if (dropdownHeaderImage != null) dropdownHeaderImage.enabled = !isDropdownOpen;
        audioSource?.PlayOneShot(dropdownSound);
    }

    private void CloseDropdownPanel()
    {
        isDropdownOpen = false;
        dropdownOptionsPanel?.SetActive(false);
        if (dropdownHeaderImage != null) dropdownHeaderImage.enabled = true;
    }

    private void SetupDropdownHeaderRaycast()
    {
        var img = dropdownHeaderButton?.GetComponent<Image>();
        if (img != null) img.raycastTarget = true;
    }

    private void UpdateDropdownHeaderRaycast()
    {
        var img = dropdownHeaderButton?.GetComponent<Image>();
        if (img != null) img.raycastTarget = editingEnabled;
    }
    #endregion

    #region State Management
    private void ApplyEditingState()
    {
        inputField.gameObject.SetActive(editingEnabled);
        inputLabel.gameObject.SetActive(!editingEnabled);
        inputField.readOnly = !editingEnabled;
        inputField.text = customText;
        isPressed = false;
        RestoreNormalSprite();
        if (dropdownHeaderButton != null) dropdownHeaderButton.interactable = editingEnabled;
        button.interactable = !editingEnabled;
        var gm = button.GetComponent<GeneralButtonManager>();
        if (gm != null) gm.editingEnabled = editingEnabled;
        if (!editingEnabled && isDropdownOpen)
        {
            CloseDropdownPanel();
            SetDropdownHeaderForType(unitType);
        }
        UpdateDropdownHeaderRaycast();
        UpdateHeaderButtonPosition();
    }

    private void UpdateHeaderButtonPosition()
    {
        if (dropdownHeaderButton == null) return;
        var rt = dropdownHeaderButton.GetComponent<RectTransform>();
        if (rt == null) return;
        float targetY = headerDefaultAnchoredPosition.y + (editingEnabled ? headerEditModeYOffset : 0f);
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, targetY);
    }

    private void UpdateEditToggleVisual()
    {
        if (editSpriteImage != null)
            editSpriteImage.sprite = editingEnabled ? editOnSprite : editOffSprite;
    }

    private void SaveCurrentState()
    {
        if (string.IsNullOrEmpty(buttonID)) return;
        var existing = PrefsManager.LoadUnitButtonData(buttonID);
        int preservedIndex = existing?.siblingIndex ?? 0;
        PrefsManager.SaveUnitButtonData(new UnitButtonData
        {
            id = buttonID,
            text = customText,
            unitType = unitType,
            siblingIndex = preservedIndex
        });
    }
    #endregion

    #region Audio
    private void PlayButtonSound()
    {
        // --- Audio cooldown: skip if not enough time has passed ---
        if (Time.time < nextAudioAllowedTime)
            return;

        if (audioSource == null || isPlayingUnitSound) return;
        AudioClip clip = unitType switch
        {
            UnitType.Spearer => spearerSound,
            UnitType.Archer => archerSound,
            UnitType.Knight => knightSound,
            UnitType.Mage => mageSound,
            _ => null
        };
        if (clip == null) return;

        // Set next allowed time with a random gap in the configured range
        nextAudioAllowedTime = Time.time + UnityEngine.Random.Range(minAudioGap, maxAudioGap);

        isPlayingUnitSound = true;
        audioSource.PlayOneShot(clip);
        StartCoroutine(WaitForSoundToFinish(clip));
    }

    private void IncrementUnitCount()
    {
        switch (unitType)
        {
            case UnitType.Spearer: PrefsManager.SaveSpearer(PrefsManager.LoadSpearer() + 1); break;
            case UnitType.Archer: PrefsManager.SaveArcher(PrefsManager.LoadArcher() + 1); break;
            case UnitType.Knight: PrefsManager.SaveKnight(PrefsManager.LoadKnight() + 1); break;
            case UnitType.Mage: PrefsManager.SaveMage(PrefsManager.LoadMage() + 1); break;
        }
    }
    #endregion

    #region Swipe Helpers
    private float ApplyResistance(float fingerDelta)
    {
        if (dragResistance <= 0f || deleteThreshold <= 0f) return fingerDelta;
        float t = fingerDelta / deleteThreshold;
        float curved = Mathf.Sqrt(t) * deleteThreshold;
        return Mathf.Lerp(fingerDelta, curved, dragResistance);
    }

    private void MoveElements(float offset)
    {
        SetRectX(buttonRect, buttonRestX + offset);
        SetRectX(headerRect, headerRestX + offset);
        SetRectX(editButtonRect, editButtonRestX + offset);
    }

    private void ResetElements()
    {
        SwipeOffset = 0f;
        SetRectX(buttonRect, buttonRestX);
        SetRectX(headerRect, headerRestX);
        SetRectX(editButtonRect, editButtonRestX);
    }

    private void SetRectX(RectTransform rt, float x)
    {
        if (rt == null) return;
        var pos = rt.anchoredPosition;
        pos.x = x;
        rt.anchoredPosition = pos;
    }

    private void MoveElementsY(float offset)
    {
        SetRectY(borderRect, reorderRestY_border + offset);
    }

    private void ResetElementsY()
    {
        reorderVisualOffset = 0f;
        SetRectY(borderRect, reorderRestY_border);
    }

    private void SetRectY(RectTransform rt, float y)
    {
        if (rt == null) return;
        var pos = rt.anchoredPosition;
        pos.y = y;
        rt.anchoredPosition = pos;
    }

    private IEnumerator SnapBackButtonCoroutine()
    {
        float startOffset = reorderVisualOffset;
        float elapsed = 0f;
        while (elapsed < snapBackDuration)
        {
            elapsed += Time.deltaTime;
            float t = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / snapBackDuration), 3f);
            float currentY = Mathf.Lerp(startOffset, 0f, t);
            if (buttonRect != null)
            {
                Vector2 pos = buttonRect.anchoredPosition;
                pos.y = buttonRestY + currentY;
                buttonRect.anchoredPosition = pos;
            }
            if (headerRect != null)
            {
                Vector2 pos = headerRect.anchoredPosition;
                pos.y = headerRestY + currentY;
                headerRect.anchoredPosition = pos;
            }
            yield return null;
        }
        ResetButtonChild();
        RemoveDragOverlay();
        orderManager?.RefreshOrder();
    }

    private void StartSmoothScrollCorrection(Vector3 screenPosBefore)
    {
        if (scrollCorrectionCoroutine != null)
        {
            StopCoroutine(scrollCorrectionCoroutine);
            scrollCorrectionCoroutine = null;
            scrollCorrectionVisualOffsetY = 0f;
        }
        scrollCorrectionCoroutine = StartCoroutine(SmoothScrollCorrectionCoroutine(screenPosBefore));
    }

    private IEnumerator SmoothScrollCorrectionCoroutine(Vector3 screenPosBefore, float duration = 0.15f)
    {
        Canvas.ForceUpdateCanvases();

        RectTransform containerRect = GetComponent<RectTransform>();
        Canvas canvas = containerRect.GetComponentInParent<Canvas>();
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? canvas.worldCamera : null;

        Vector3 screenPosAfter = RectTransformUtility.WorldToScreenPoint(cam,
            containerRect.TransformPoint(containerRect.rect.center));
        float screenDeltaY = screenPosAfter.y - screenPosBefore.y;

        if (Mathf.Abs(screenDeltaY) < 0.01f || scrollRect == null ||
            scrollRect.viewport == null || scrollRect.content == null)
        {
            scrollCorrectionCoroutine = null;
            yield break;
        }

        float scaleFactor = (canvas != null && canvas.scaleFactor > 0f) ? canvas.scaleFactor : 1f;
        float scrollableScreenH = (scrollRect.content.rect.height - scrollRect.viewport.rect.height) * scaleFactor;
        if (scrollableScreenH <= 0f) { scrollCorrectionCoroutine = null; yield break; }

        float startNorm = scrollRect.verticalNormalizedPosition;
        float targetNorm = Mathf.Clamp01(startNorm + screenDeltaY / scrollableScreenH);

        float canvasOffsetStart = -(screenDeltaY / scaleFactor);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));

            scrollRect.verticalNormalizedPosition = Mathf.Lerp(startNorm, targetNorm, t);

            scrollCorrectionVisualOffsetY = canvasOffsetStart * (1f - t);
            MoveButtonChild(reorderVisualOffset);

            yield return null;
        }

        scrollRect.verticalNormalizedPosition = targetNorm;
        scrollCorrectionVisualOffsetY = 0f;
        MoveButtonChild(reorderVisualOffset);
        scrollCorrectionCoroutine = null;
    }
    #endregion

    #region Coroutines
    private IEnumerator FlyOffCoroutine()
    {
        float speed = Mathf.Max(flyOffSpeed, releaseVelocity);
        float extraTravel = CalculateRemainingTravelToOffScreen();
        float travelled = 0f;
        while (travelled < extraTravel)
        {
            speed += flyOffAcceleration * Time.deltaTime;
            float step = speed * Time.deltaTime;
            travelled += step;
            SwipeOffset += step;
            MoveElements(SwipeOffset);
            yield return null;
        }
        DeleteSelf();
    }

    private IEnumerator SnapBackCoroutine()
    {
        swipeAnimating = true;
        float startOffset = SwipeOffset;
        float elapsed = 0f;
        while (elapsed < snapBackDuration)
        {
            elapsed += Time.deltaTime;
            float t = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / snapBackDuration), 3f);
            SwipeOffset = Mathf.Lerp(startOffset, 0f, t);
            MoveElements(SwipeOffset);
            yield return null;
        }
        ResetElements();
        swipeAnimating = false;
    }

    public IEnumerator SmoothSwapWith(ChoreButtonManager other, float duration = 0.3f)
    {
        if (other == null || isSwapping || other.isSwapping) yield break;
        isSwapping = true;
        other.isSwapping = true;
        RectTransform thisRect = GetComponent<RectTransform>();
        RectTransform otherRect = other.GetComponent<RectTransform>();
        Vector2 thisStartPos = thisRect.anchoredPosition;
        Vector2 otherStartPos = otherRect.anchoredPosition;
        Vector2 thisTargetPos = new Vector2(thisStartPos.x, otherStartPos.y);
        Vector2 otherTargetPos = new Vector2(otherStartPos.x, thisStartPos.y);
        float elapsedTime = 0;
        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.SmoothStep(0, 1, elapsedTime / duration);
            thisRect.anchoredPosition = Vector2.Lerp(thisStartPos, thisTargetPos, t);
            otherRect.anchoredPosition = Vector2.Lerp(otherStartPos, otherTargetPos, t);
            yield return null;
        }
        thisRect.anchoredPosition = thisTargetPos;
        otherRect.anchoredPosition = otherTargetPos;
        isSwapping = false;
        other.isSwapping = false;
    }

    private float CalculateRemainingTravelToOffScreen()
    {
        float buttonWidth = buttonRect != null ? buttonRect.rect.width : 200f;
        if (buttonRect == null) return buttonWidth + 60f;
        var corners = new Vector3[4];
        buttonRect.GetWorldCorners(corners);
        Canvas canvas = buttonRect.GetComponentInParent<Canvas>();
        Camera uiCam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
        float rightEdgeX = RectTransformUtility.WorldToScreenPoint(uiCam, corners[2]).x;
        float remaining = (Screen.width - rightEdgeX) + 60f;
        return Mathf.Max(remaining, buttonWidth + 60f);
    }

    private IEnumerator NotifyParallaxAfterDestroy()
    {
        yield return new WaitForEndOfFrame();
        FindAnyObjectByType<ParallaxBackgroundManager>()?.RecalculateParallaxPositions();
    }

    private IEnumerator ScrollToCenter()
    {
        yield return null;
        RectTransform bRect = GetComponent<RectTransform>();
        RectTransform contentR = scrollRect.content;
        RectTransform viewportR = scrollRect.viewport;
        float scrollableH = contentR.rect.height - viewportR.rect.height;
        if (scrollableH <= 0f) yield break;
        Vector3 worldCenter = bRect.TransformPoint(bRect.rect.center);
        Vector3 localPos = viewportR.InverseTransformPoint(worldCenter);
        float normOff = (localPos.y - centerOffset) / scrollableH;
        float targetNorm = Mathf.Clamp01(scrollRect.verticalNormalizedPosition + normOff);
        float duration = 0.25f, elapsed = 0f;
        float startNorm = scrollRect.verticalNormalizedPosition;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            scrollRect.verticalNormalizedPosition = Mathf.Lerp(startNorm, targetNorm, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        scrollRect.verticalNormalizedPosition = targetNorm;
    }

    private IEnumerator WaitForSoundToFinish(AudioClip clip)
    {
        yield return new WaitForSeconds(clip.length);
        isPlayingUnitSound = false;
    }

    private float GetCurrentReorderWaitTime()
    {
        if (reorderStepCount == 0) return reorderWaitTimeMax;
        if (reorderStepCount > reorderTransitionSteps) return reorderWaitTimeMin;
        float t = (float)reorderStepCount / reorderTransitionSteps;
        return Mathf.Lerp(reorderWaitTimeMax, reorderWaitTimeMin, t);
    }

    private IEnumerator MoveCameraToButton(int direction, float moveDuration)
    {
        var scrollView = GetComponentInParent<ScrollRect>();
        if (scrollView == null) yield break;
        RectTransform thisRect = GetComponent<RectTransform>();
        RectTransform contentRect = scrollView.content;
        RectTransform viewportRect = scrollView.viewport;
        float elapsedTime = 0f;
        while (elapsedTime < moveDuration)
        {
            elapsedTime += Time.deltaTime;
            float contentH = contentRect.rect.height;
            float viewportH = viewportRect.rect.height;
            float scrollableH = Mathf.Max(contentH - viewportH, 1f);
            if (scrollableH <= 0f) yield break;
            float buttonLocalY = -thisRect.anchoredPosition.y - thisRect.rect.height * 0.5f;
            float targetScrollFromTop = Mathf.Clamp(buttonLocalY - viewportH * 0.5f, 0f, scrollableH);
            float targetNorm = Mathf.Clamp01(1f - targetScrollFromTop / scrollableH);
            scrollView.verticalNormalizedPosition = Mathf.Lerp(scrollView.verticalNormalizedPosition, targetNorm, cameraMoveSpeed * Time.deltaTime);
            yield return null;
        }
    }
    #endregion

    #region Pulse
    public void PulseAll(float peak, float halfDuration)
    {
        if (button != null) StartCoroutine(PulseTransformScale(button.transform, peak, halfDuration));
        if (inputLabel != null) StartCoroutine(PulseTransformScale(inputLabel.transform, peak, halfDuration));
        if (dropdownHeaderButton != null) StartCoroutine(PulseTransformScale(dropdownHeaderButton.transform, peak, halfDuration));
    }

    private IEnumerator PulseTransformScale(Transform t, float peak, float halfDuration)
    {
        Vector3 originalScale = t.localScale;
        float elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / halfDuration);
            float currentScale = Mathf.Lerp(1f, peak * buttonScaleMultiplier, progress);
            t.localScale = new Vector3(originalScale.x * currentScale, originalScale.y * currentScale, originalScale.z);
            yield return null;
        }
        elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / halfDuration);
            float currentScale = Mathf.Lerp(peak * buttonScaleMultiplier, 1f, progress);
            t.localScale = new Vector3(originalScale.x * currentScale, originalScale.y * currentScale, originalScale.z);
            yield return null;
        }
        t.localScale = originalScale;
    }

    private void ApplyButtonScale()
    {
        if (!hasStoredOriginalScales)
        {
            if (button != null)
            {
                RectTransform buttonRect = button.GetComponent<RectTransform>();
                if (buttonRect != null) originalButtonScale = buttonRect.localScale;
            }
            if (dropdownHeaderButton != null)
            {
                RectTransform headerRect = dropdownHeaderButton.GetComponent<RectTransform>();
                if (headerRect != null) originalHeaderScale = headerRect.localScale;
            }
            hasStoredOriginalScales = true;
        }
        if (button != null && buttonScaleMultiplier != 1f)
        {
            RectTransform buttonRectLocal = button.GetComponent<RectTransform>();
            if (buttonRectLocal != null)
                buttonRectLocal.localScale = new Vector3(originalButtonScale.x * buttonScaleMultiplier, originalButtonScale.y * buttonScaleMultiplier, originalButtonScale.z);
        }
        if (dropdownHeaderButton != null && buttonScaleMultiplier != 1f)
        {
            RectTransform headerRectLocal = dropdownHeaderButton.GetComponent<RectTransform>();
            if (headerRectLocal != null)
                headerRectLocal.localScale = new Vector3(originalHeaderScale.x * buttonScaleMultiplier, originalHeaderScale.y * buttonScaleMultiplier, originalHeaderScale.z);
        }
    }
    #endregion

    #region Overlay Management
    private void AddDragOverlay() { }
    private void RemoveDragOverlay() { }
    #endregion
}