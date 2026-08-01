// RewardButtonManager.cs
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class RewardButtonManager : MonoBehaviour
{
    #region Serializable Classes
    [System.Serializable]
    public class OptionButtonData
    {
        public Button button;
        public Sprite normalSprite;

        [HideInInspector] public Image buttonImage;
    }

    [System.Serializable]
    public class ArrivalAnimationSet
    {
        [Tooltip("Frames that make up this animation clip.")]
        public Sprite[] frames;
    }
    #endregion

    #region Serialized Fields
    [Header("UI References")]
    [SerializeField] private Button headerButton;
    [SerializeField] private GameObject optionsPanel;

    [Header("Option Buttons")]
    [SerializeField] private OptionButtonData[] optionButtonsData;

    [Header("Text Fields")]
    [SerializeField] private TMP_InputField priceInputField;
    [SerializeField] private TMP_InputField titleInputField;

    [Header("Delete Button")]
    [SerializeField] private Button deleteButton;

    [Header("Main Button Sprites")]
    [SerializeField] private Sprite normalSprite;
    [SerializeField] private Sprite pressedSprite;
    [SerializeField] private Sprite editSprite;

    [Header("Edit Toggle")]
    [SerializeField] private Button editToggleButton;
    [SerializeField] private Sprite editOnSprite;
    [SerializeField] private Sprite editOffSprite;

    [Header("Audio")]
    [SerializeField] private AudioClip buttonSound;
    [SerializeField] private AudioClip editButtonSound;

    [Header("Currency Animation")]
    [Tooltip("Which currency this button costs.")]
    [SerializeField] private CurrencyAnimator.CurrencyType currencyType = CurrencyAnimator.CurrencyType.Coins;

    [Tooltip("The RectTransform this button's coins/diamonds fly toward. Assign in the prefab.")]
    [SerializeField] private RectTransform currencyEndRect;

    [Header("Arrival Sprite Animation")]
    [Tooltip("The Image that will display the arrival sprite animation at the end-point target.")]
    [SerializeField] private Image arrivalAnimationImage;

    [Tooltip("Each entry is one animation clip. A random clip is chosen each time the button is pressed.")]
    [SerializeField] public ArrivalAnimationSet[] arrivalAnimationSets;

    [Tooltip("How many frames per second to cycle through the chosen animation clip.")]
    [SerializeField] private float arrivalAnimationFPS = 12f;

    [Header("Button Overlay Animation")]
    [SerializeField] private Image buttonOverlayImage;

    [Header("Scroll Centering")]
    [SerializeField] private float centerOffset = 0f;
    #endregion

    #region Private Fields
    private bool isOpen = false;
    private bool isEditable = false;
    private Sprite defaultHeaderSprite;
    private Image headerImage;
    private Image targetImage;
    private AudioSource audioSource;
    private string buttonID = "";
    private int storedPrice = 0;
    private Coroutine arrivalAnimationCoroutine;
    private CurrencyAnimator coinAnimator;
    private CurrencyAnimator diamondAnimator;
    private Image priceInputFieldImage;
    private Image titleInputFieldImage;
    private OptionButtonData selectedOption;
    private ScrollRect scrollRect;
    private bool editingEnabled = false;
    private RewardButtonOrderManager orderManager;

    private Sprite[] chosenFrames;
    private float arrivalAnimationStartTime;
    private int lastArrivalAnimationIndex = -1;
    private Sprite savedInitialSprite;

    // NEW: CanvasGroups for input fields to control raycast blocking
    private CanvasGroup priceCanvasGroup;
    private CanvasGroup titleCanvasGroup;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        InitializeComponents();
        SetupEventListeners();
        SetupInputFields();
        SetupEditButton();
        SetupDeleteButton();
        SetupHeaderButton();
        FindCurrencyAnimators();
    }

    private void Start()
    {
        // If a saved sprite was applied before Start (e.g. during load), preserve it
        if (savedInitialSprite != null)
            normalSprite = savedInitialSprite;

        UpdateButtonSprite();
        SetupHeaderImageRaycast();
        UpdatePriceDisplay();

        // Re‑apply saved header sprite from persistent data
        if (!string.IsNullOrEmpty(buttonID))
        {
            var data = PrefsManager.LoadRewardButtonData(buttonID);
            if (data != null && !string.IsNullOrEmpty(data.headerSpriteName))
            {
                Sprite savedHeader = GetSpriteByName(data.headerSpriteName);
                if (savedHeader != null)
                    SetHeaderSprite(savedHeader);
            }
        }
    }

    private void OnDestroy()
    {
        if (editingEnabled)
            GetOrderManager()?.NotifyEditingStopped(this);
    }
    #endregion

    #region Initialization
    private void InitializeComponents()
    {
        headerImage = headerButton.GetComponent<Image>();
        defaultHeaderSprite = headerImage.sprite;
        optionsPanel.SetActive(false);
        targetImage = GetComponent<Image>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        if (buttonOverlayImage != null)
            buttonOverlayImage.enabled = false;

        InitializeScrollRect();
    }

    private void SetupEventListeners()
    {
        Button mainButton = GetComponent<Button>();
        if (mainButton != null)
            mainButton.onClick.AddListener(OnMainButtonClick);

        headerButton.onClick.AddListener(TogglePanel);

        foreach (var optionData in optionButtonsData)
        {
            if (optionData.button != null)
            {
                optionData.buttonImage = optionData.button.GetComponent<Image>();
                RegisterOption(optionData);
                SetOptionButtonSprite(optionData);
            }
        }
    }

    private void SetupInputFields()
    {
        // --- PRICE INPUT FIELD ---
        if (priceInputField != null)
        {
            priceInputField.contentType = TMP_InputField.ContentType.IntegerNumber;
            priceInputField.interactable = false;
            priceInputField.onValueChanged.AddListener(OnNumberInputChanged);
            priceInputField.onEndEdit.AddListener(OnPriceEditEnd);
            priceInputField.onSelect.AddListener(OnInputFieldSelect);

            priceInputFieldImage = priceInputField.GetComponent<Image>();
            if (priceInputFieldImage != null)
            {
                priceInputFieldImage.enabled = false;
                priceInputFieldImage.raycastTarget = false;
            }

            var priceText = priceInputField.textComponent;
            if (priceText != null)
                priceText.raycastTarget = false; // also disable text raycast

            // Ensure CanvasGroup exists and set initial state
            priceCanvasGroup = priceInputField.gameObject.GetComponent<CanvasGroup>();
            if (priceCanvasGroup == null)
                priceCanvasGroup = priceInputField.gameObject.AddComponent<CanvasGroup>();
            priceCanvasGroup.blocksRaycasts = false;
        }

        // --- TITLE INPUT FIELD ---
        if (titleInputField != null)
        {
            titleInputField.interactable = false;
            titleInputField.onEndEdit.AddListener(OnTitleEditEnd);
            titleInputField.onSelect.AddListener(OnInputFieldSelect);

            titleInputFieldImage = titleInputField.GetComponent<Image>();
            if (titleInputFieldImage != null)
            {
                titleInputFieldImage.enabled = false;
                titleInputFieldImage.raycastTarget = false;
            }

            var titleText = titleInputField.textComponent;
            if (titleText != null)
                titleText.raycastTarget = false;

            titleCanvasGroup = titleInputField.gameObject.GetComponent<CanvasGroup>();
            if (titleCanvasGroup == null)
                titleCanvasGroup = titleInputField.gameObject.AddComponent<CanvasGroup>();
            titleCanvasGroup.blocksRaycasts = false;
        }
    }

    public void EnableEditModeAndFocus()
    {
        if (!isEditable)
            ToggleEditing();
        else
            FocusTitleInputField();
    }

    public void FocusTitleInputField()
    {
        if (titleInputField != null)
        {
            titleInputField.Select();
            titleInputField.ActivateInputField();
        }
    }

    private void SetupEditButton()
    {
        if (editToggleButton != null)
        {
            editToggleButton.onClick.AddListener(ToggleEditing);

            Image editToggleImage = editToggleButton.GetComponent<Image>();
            if (editToggleImage != null && editOffSprite != null)
                editToggleImage.sprite = editOffSprite;
        }
    }

    private void SetupDeleteButton()
    {
        if (deleteButton != null)
        {
            deleteButton.onClick.AddListener(DeleteReward);
            deleteButton.gameObject.SetActive(false);
        }
    }

    private void SetupHeaderButton()
    {
        if (headerButton != null)
        {
            headerButton.interactable = false;

            if (headerImage != null)
                headerImage.raycastTarget = false;
        }
    }

    private void InitializeScrollRect()
    {
        scrollRect = GetComponentInParent<ScrollRect>();
    }

    private void FindCurrencyAnimators()
    {
        GameObject coinObj = GameObject.FindGameObjectWithTag("CoinAnimator");
        if (coinObj != null)
            coinAnimator = coinObj.GetComponent<CurrencyAnimator>();
        else
            Debug.LogWarning("[RewardButtonManager] No GameObject tagged 'CoinAnimator' found in scene.");

        GameObject diamondObj = GameObject.FindGameObjectWithTag("DiamondAnimator");
        if (diamondObj != null)
            diamondAnimator = diamondObj.GetComponent<CurrencyAnimator>();
        else
            Debug.LogWarning("[RewardButtonManager] No GameObject tagged 'DiamondAnimator' found in scene.");
    }

    private void SetupHeaderImageRaycast()
    {
        if (headerImage != null) headerImage.raycastTarget = false;
    }
    #endregion

    #region Edit Mode
    public void ToggleEditing()
    {
        editingEnabled = !editingEnabled;
        isEditable = editingEnabled;

        if (editingEnabled)
        {
            if (audioSource != null && editButtonSound != null)
                audioSource.PlayOneShot(editButtonSound);

            GetOrderManager()?.NotifyEditingStarted(this);
        }
        else
        {
            GetOrderManager()?.NotifyEditingStopped(this);
        }

        RefreshEditModeUI();

        if (editingEnabled)
            FocusTitleInputField();
    }

    /// <summary>
    /// Closes edit mode without toggling it back open. Called by RewardButtonOrderManager
    /// when another button becomes the one being edited, to enforce single-editor exclusivity.
    /// </summary>
    public void CloseEditingExternally()
    {
        if (!editingEnabled) return;

        editingEnabled = false;
        isEditable = false;
        RefreshEditModeUI();
    }

    private void RefreshEditModeUI()
    {
        HandleEditModeExit();
        UpdateButtonSprite();
        UpdateInputFieldInteractivity();
        UpdateEditButtonSprite();
        UpdateDeleteButtonVisibility();
        UpdateHeaderButtonInteractivity();
        UpdateHeaderImage();
        UpdateEditToggleVisual();
        UpdatePriceDisplay();
    }

    private RewardButtonOrderManager GetOrderManager()
    {
        if (orderManager == null)
            orderManager = Object.FindFirstObjectByType<RewardButtonOrderManager>();
        return orderManager;
    }

    private void UpdateEditToggleVisual()
    {
        if (editToggleButton != null)
        {
            Image editToggleImage = editToggleButton.GetComponent<Image>();
            if (editToggleImage != null && editOnSprite != null && editOffSprite != null)
                editToggleImage.sprite = editingEnabled ? editOnSprite : editOffSprite;
        }
    }

    private void HandleEditModeExit()
    {
        if (!isEditable && isOpen)
        {
            ClosePanel();
            ApplySelectedOptionOrDefaultSprite();
        }
    }

    private void ApplySelectedOptionOrDefaultSprite()
    {
        if (selectedOption?.normalSprite != null)
            headerImage.sprite = selectedOption.normalSprite;
        else if (headerImage != null)
            headerImage.sprite = defaultHeaderSprite;
    }

    // ── FIX: Toggle CanvasGroup blocksRaycasts ──
    private void UpdateInputFieldInteractivity()
    {
        // Price input field
        if (priceInputField != null)
        {
            priceInputField.interactable = isEditable;
            if (priceInputFieldImage != null)
            {
                priceInputFieldImage.enabled = isEditable;
                // raycastTarget is handled by CanvasGroup, but keep it false for safety
                priceInputFieldImage.raycastTarget = false;
            }
            // Toggle CanvasGroup to block/clip raycasts
            if (priceCanvasGroup != null)
                priceCanvasGroup.blocksRaycasts = isEditable;
        }

        // Title input field
        if (titleInputField != null)
        {
            titleInputField.interactable = isEditable;
            if (titleInputFieldImage != null)
            {
                titleInputFieldImage.enabled = isEditable;
                titleInputFieldImage.raycastTarget = false;
            }
            if (titleCanvasGroup != null)
                titleCanvasGroup.blocksRaycasts = isEditable;
        }
    }

    private void UpdateEditButtonSprite()
    {
        UpdateEditToggleVisual();
    }

    private void UpdateDeleteButtonVisibility()
    {
        if (deleteButton != null) deleteButton.gameObject.SetActive(isEditable);
    }

    private void UpdateHeaderButtonInteractivity()
    {
        if (headerButton != null)
        {
            headerButton.interactable = isEditable;
            if (headerImage != null) headerImage.raycastTarget = isEditable;
        }
    }
    #endregion

    #region Price Display
    private void UpdatePriceDisplay()
    {
        if (priceInputField != null) priceInputField.gameObject.SetActive(true);
    }
    #endregion

    #region Event Handlers
    private void OnInputFieldSelect(string value)
    {
        CenterInputField();
        PlayButtonSound();
    }

    private void OnNumberInputChanged(string value) { SaveTextData(); }
    private void OnPriceEditEnd(string value) { SaveTextData(); }
    private void OnTitleEditEnd(string value) { SaveTextData(); }

    // ── FIX: Prevent overlapping animations ──
    private void OnMainButtonClick()
    {
        if (isEditable) return;
        // Block if any currency animation is already playing
        if (EconomyManager.IsCurrencyAnimationPlaying) return;

        int price = GetNumberValue();
        if (EconomyManager.Instance == null) return;

        int available = currencyType == CurrencyAnimator.CurrencyType.Diamonds
                        ? EconomyManager.Instance.GetDiamonds()
                        : EconomyManager.Instance.GetCoins();
        if (available < price) return;

        PlayCurrencyAnimation(price);
    }

    private void CenterInputField()
    {
        if (scrollRect == null)
            InitializeScrollRect();

        if (scrollRect != null)
            StartCoroutine(ScrollToCenter());
    }
    #endregion

    #region Currency Animation
    private void PlayCurrencyAnimation(int price)
    {
        CurrencyAnimator animator = currencyType == CurrencyAnimator.CurrencyType.Diamonds
            ? diamondAnimator
            : coinAnimator;

        if (animator == null || currencyEndRect == null)
            return;

        Sprite burstSprite = headerImage != null ? headerImage.sprite : null;

        float spawnWindowDuration = animator.SpawnStagger * Mathf.Max(0, price - 1);

        // Full expected window from first coin's onArrival to the burst firing:
        // stagger gap + the last coin's chase tail after arrivalBurstTriggerTime.
        float chaseTail = animator.MaxChaseDuration * (1f - animator.ArrivalBurstTriggerTime);
        float fullWindow = spawnWindowDuration + chaseTail;

        EconomyManager.AddAnimationLock();

        animator.Play(price, currencyEndRect,
            onFirstArrival: () => HandleFirstArrival(fullWindow),
            onAllArrived: () => EconomyManager.RemoveAnimationLock(),
            onBurstComplete: null,
            burstSprite: burstSprite,
            onBurstFired: HandleBurstFired);

        bool useDiamonds = currencyType == CurrencyAnimator.CurrencyType.Diamonds;
        if (EconomyManager.Instance != null)
            EconomyManager.Instance.SpendCurrencyAnimated(price, spawnWindowDuration, useDiamonds);
    }

    private void HandleFirstArrival(float fullWindow)
    {
        chosenFrames = PickRandomArrivalAnimation();
        if (chosenFrames == null || chosenFrames.Length == 0) return;

        if (arrivalAnimationCoroutine != null)
        {
            StopCoroutine(arrivalAnimationCoroutine);
            arrivalAnimationCoroutine = null;
        }

        arrivalAnimationStartTime = Time.time;

        // Cap FPS so the animation cannot finish before the burst fires.
        float maxSafeFPS = (fullWindow > 0f && chosenFrames.Length > 1)
            ? (chosenFrames.Length - 1) / fullWindow
            : arrivalAnimationFPS;
        float clampedFPS = Mathf.Min(arrivalAnimationFPS, maxSafeFPS);

        Image targetImg = buttonOverlayImage != null ? buttonOverlayImage : arrivalAnimationImage;
        if (targetImg != null)
        {
            targetImg.sprite = chosenFrames[0];
            targetImg.enabled = true;
            arrivalAnimationCoroutine = StartCoroutine(ArrivalAnimationOnce(chosenFrames, clampedFPS, targetImg));
        }
    }

    private void HandleBurstFired()
    {
        // Stop the coroutine immediately so it can't advance any more frames
        if (arrivalAnimationCoroutine != null)
        {
            StopCoroutine(arrivalAnimationCoroutine);
            arrivalAnimationCoroutine = null;
        }

        if (chosenFrames == null || chosenFrames.Length == 0) return;

        Image targetImg = buttonOverlayImage != null ? buttonOverlayImage : arrivalAnimationImage;
        Sprite lastFrame = chosenFrames[chosenFrames.Length - 1];

        if (targetImg != null)
            targetImg.sprite = lastFrame;

        BakeLastFrame(lastFrame);

        if (targetImg != null)
            targetImg.enabled = false;
    }

    private Sprite[] PickRandomArrivalAnimation()
    {
        if (arrivalAnimationSets == null || arrivalAnimationSets.Length == 0)
            return null;

        var validIndices = new System.Collections.Generic.List<int>();
        for (int i = 0; i < arrivalAnimationSets.Length; i++)
        {
            if (i == lastArrivalAnimationIndex) continue;

            var frames = arrivalAnimationSets[i]?.frames;
            if (frames == null || frames.Length == 0) continue;

            if (frames[frames.Length - 1] == normalSprite) continue;

            validIndices.Add(i);
        }

        if (validIndices.Count == 0)
            return null;

        int index = validIndices[Random.Range(0, validIndices.Count)];
        lastArrivalAnimationIndex = index;
        return arrivalAnimationSets[index].frames;
    }

    private IEnumerator ArrivalAnimationOnce(Sprite[] frames, float fps, Image target)
    {
        float frameDuration = fps > 0f ? 1f / fps : 1f / 12f;

        for (int i = 0; i < frames.Length - 1; i++)
        {
            target.sprite = frames[i];
            yield return new WaitForSeconds(frameDuration);
        }

        target.sprite = frames[frames.Length - 1];
        BakeLastFrame(frames[frames.Length - 1]);
        target.enabled = false;
        arrivalAnimationCoroutine = null;
    }

    private void BakeLastFrame(Sprite finalSprite)
    {
        if (targetImage != null)
            targetImage.sprite = finalSprite;

        normalSprite = finalSprite;
        savedInitialSprite = finalSprite;

        SaveCurrentSprite(finalSprite.name);
    }

    private void SaveCurrentSprite(string spriteName)
    {
        if (string.IsNullOrEmpty(buttonID)) return;

        var data = PrefsManager.LoadRewardButtonData(buttonID);
        if (data != null)
        {
            data.currentSpriteName = spriteName;
            PrefsManager.SaveRewardButtonData(data);
        }
    }
    #endregion

    #region Panel Management
    private void TogglePanel()
    {
        isOpen = !isOpen;

        if (optionsPanel != null)
            optionsPanel.SetActive(isOpen);

        PlayButtonSound();

        if (headerImage != null && !isEditable)
            headerImage.enabled = !isOpen;
    }

    private void ClosePanel()
    {
        isOpen = false;

        if (optionsPanel != null)
            optionsPanel.SetActive(false);

        if (headerImage != null)
            headerImage.enabled = true;
    }
    #endregion

    #region Option Selection
    private void RegisterOption(OptionButtonData optionData)
    {
        optionData.button.onClick.AddListener(() => OnOptionSelected(optionData));
    }

    private void SetOptionButtonSprite(OptionButtonData optionData)
    {
        if (optionData.buttonImage != null && optionData.normalSprite != null)
            optionData.buttonImage.sprite = optionData.normalSprite;
    }

    private void OnOptionSelected(OptionButtonData optionData)
    {
        selectedOption = optionData;
        PlayButtonSound();
        UpdateSelectedOptionSprite(optionData);
        ClosePanel();
        SaveSelectedOptionData(optionData);
    }

    private void UpdateSelectedOptionSprite(OptionButtonData optionData)
    {
        if (headerImage != null && optionData.normalSprite != null)
        {
            headerImage.sprite = optionData.normalSprite;
            headerImage.enabled = true;

            RectTransform headerButtonRect = headerButton.GetComponent<RectTransform>();
            if (headerButtonRect != null)
            {
                headerImage.SetNativeSize();
                headerButtonRect.sizeDelta = headerImage.rectTransform.sizeDelta;
            }
        }
    }

    private void SaveSelectedOptionData(OptionButtonData optionData)
    {
        if (string.IsNullOrEmpty(buttonID) || optionData?.normalSprite == null)
            return;

        var data = PrefsManager.LoadRewardButtonData(buttonID);

        if (data == null)
        {
            data = new RewardButtonData
            {
                id = buttonID,
                title = GetTextValue(),
                price = GetNumberValue(),
                siblingIndex = 0,
                isAltState = false
            };
        }

        data.headerSpriteName = optionData.normalSprite.name;
        PrefsManager.SaveRewardButtonData(data);
    }
    #endregion

    #region Data Management
    private void SaveTextData()
    {
        if (string.IsNullOrEmpty(buttonID))
            return;

        var data = PrefsManager.LoadRewardButtonData(buttonID);
        if (data != null)
        {
            data.price = GetNumberValue();
            data.title = GetTextValue();
            PrefsManager.SaveRewardButtonData(data);
        }
    }
    #endregion

    #region Sprite Management
    private void UpdateButtonSprite()
    {
        if (targetImage != null)
        {
            if (isEditable && editSprite != null)
                targetImage.sprite = editSprite;
            else if (normalSprite != null)
                targetImage.sprite = normalSprite;
        }

        if (buttonOverlayImage != null)
            buttonOverlayImage.enabled = false;

        if (arrivalAnimationCoroutine != null)
        {
            StopCoroutine(arrivalAnimationCoroutine);
            arrivalAnimationCoroutine = null;
        }
    }

    private void UpdateHeaderImage()
    {
        if (headerImage == null) return;

        if (selectedOption != null && selectedOption.normalSprite != null)
            headerImage.sprite = selectedOption.normalSprite;
        else
        {
            Sprite found = FindMatchingOptionSprite();
            if (found != null) headerImage.sprite = found;
        }
    }

    private Sprite FindMatchingOptionSprite()
    {
        foreach (var optionData in optionButtonsData)
        {
            if (optionData.normalSprite == headerImage.sprite)
            {
                selectedOption = optionData;
                return optionData.normalSprite;
            }
        }
        return null;
    }
    #endregion

    #region Scroll Centering
    private IEnumerator ScrollToCenter()
    {
        yield return null;

        if (scrollRect == null) InitializeScrollRect();
        if (scrollRect == null || scrollRect.content == null || scrollRect.viewport == null) yield break;

        RectTransform buttonRect = GetComponent<RectTransform>();
        RectTransform contentRect = scrollRect.content;
        RectTransform viewportRect = scrollRect.viewport;

        float contentHeight = contentRect.rect.height;
        float viewportHeight = viewportRect.rect.height;
        float scrollableHeight = contentHeight - viewportHeight;
        if (scrollableHeight <= 0f) yield break;

        Vector3 worldButtonCenter = buttonRect.TransformPoint(buttonRect.rect.center);
        Vector3 viewportLocalButtonPos = viewportRect.InverseTransformPoint(worldButtonCenter);
        float diffFromCenter = viewportLocalButtonPos.y - centerOffset;
        float normalizedOffset = diffFromCenter / scrollableHeight;
        float targetNormalized = Mathf.Clamp01(scrollRect.verticalNormalizedPosition + normalizedOffset);

        float duration = 0.25f;
        float elapsed = 0f;
        float startNormalized = scrollRect.verticalNormalizedPosition;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            scrollRect.verticalNormalizedPosition = Mathf.Lerp(startNormalized, targetNormalized, t);
            yield return null;
        }

        scrollRect.verticalNormalizedPosition = targetNormalized;
    }
    #endregion

    #region Deletion
    private void DeleteReward()
    {
        if (string.IsNullOrEmpty(buttonID))
        {
            Destroy(gameObject);
            return;
        }

        RewardButtonOrderManager orderManager = Object.FindFirstObjectByType<RewardButtonOrderManager>();
        if (orderManager != null)
        {
            orderManager.RemoveButton(this);
        }
        else
        {
            PrefsManager.DeleteRewardButtonData(buttonID);
            var ids = PrefsManager.LoadRewardButtonIDs();
            ids.Remove(buttonID);
            PrefsManager.SaveRewardButtonIDs(ids);
        }

        Destroy(gameObject);
    }
    #endregion

    #region Public Methods
    public int GetNumberValue() =>
        priceInputField != null && int.TryParse(priceInputField.text, out int value) ? value : storedPrice;

    public string GetTextValue() => titleInputField != null ? titleInputField.text : "";

    public void SetNumberValue(int value)
    {
        storedPrice = value;
        if (priceInputField != null) priceInputField.text = value.ToString();
    }

    public void SetTextValue(string text)
    {
        if (titleInputField != null) titleInputField.text = text;
    }

    public void SetButtonID(string id) => buttonID = id;
    public string GetButtonID() => buttonID;

    public Sprite GetSpriteByName(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName))
            return null;

        // Search option buttons
        if (optionButtonsData != null)
        {
            foreach (var optionData in optionButtonsData)
            {
                if (optionData.normalSprite != null && optionData.normalSprite.name == spriteName)
                    return optionData.normalSprite;
            }
        }

        // Search animation set frames
        if (arrivalAnimationSets != null)
        {
            foreach (var set in arrivalAnimationSets)
            {
                if (set?.frames == null || set.frames.Length == 0)
                    continue;
                foreach (var frame in set.frames)
                {
                    if (frame != null && frame.name == spriteName)
                        return frame;
                }
            }
        }

        // Fallback: try to load from Resources if the sprite is stored elsewhere
        Sprite fallback = Resources.Load<Sprite>(spriteName);
        if (fallback != null)
            return fallback;

        Debug.LogWarning($"[RewardButtonManager] Sprite '{spriteName}' not found in option buttons or animation frames.");
        return null;
    }

    public void SetHeaderSprite(Sprite sprite)
    {
        if (headerImage != null && sprite != null)
        {
            foreach (var optionData in optionButtonsData)
            {
                if (optionData.normalSprite == sprite)
                {
                    selectedOption = optionData;
                    break;
                }
            }
            headerImage.sprite = sprite;
            headerImage.enabled = true;
            headerImage.SetNativeSize();
            RectTransform headerButtonRect = headerButton.GetComponent<RectTransform>();
            if (headerButtonRect != null)
                headerButtonRect.sizeDelta = headerImage.rectTransform.sizeDelta;

            // Save the header sprite name immediately
            if (!string.IsNullOrEmpty(buttonID))
            {
                var data = PrefsManager.LoadRewardButtonData(buttonID);
                if (data != null)
                {
                    data.headerSpriteName = sprite.name;
                    PrefsManager.SaveRewardButtonData(data);
                }
            }
        }
    }

    public void SetInitialSprite(Sprite sprite)
    {
        if (sprite == null) return;
        normalSprite = sprite;
        savedInitialSprite = sprite;
        UpdateButtonSprite();
        SaveCurrentSprite(sprite.name);
    }

    public string GetCurrentSpriteName() => normalSprite != null ? normalSprite.name : "";

    public void LoadToggleState(bool altState) { UpdateButtonSprite(); UpdateHeaderImage(); UpdatePriceDisplay(); }
    public bool GetToggleState() => false;
    public string GetSelectedHeaderSpriteName() => selectedOption?.normalSprite != null ? selectedOption.normalSprite.name : "";
    #endregion

    #region Utility Methods
    private void PlayButtonSound()
    {
        if (buttonSound != null && audioSource != null) audioSource.PlayOneShot(buttonSound);
    }
    #endregion
}