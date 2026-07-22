using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class GeneralButtonManager : MonoBehaviour,
    IPointerDownHandler,
    IPointerUpHandler,
    IBeginDragHandler,
    IDragHandler,
    IEndDragHandler,
    IInitializePotentialDragHandler
{
    #region Serialized Fields
    [Header("Visual Settings")]
    [SerializeField] private Sprite normalSprite;
    [SerializeField] private Sprite pressedSprite;

    [Header("Audio Settings")]
    [SerializeField] private AudioClip buttonPressSound;

    [Header("Toggle Mode")]
    [SerializeField] private bool toggleSprite = false;
    [SerializeField] private GameObject linkedPanel;
    #endregion

    #region Private Fields
    private Button button;
    private ScrollRect parentScrollRect;
    private Image targetImage;
    private AudioSource audioSource;
    private bool isDragging = false;
    private bool isToggled = false;
    #endregion

    #region Public Properties
    public bool editingEnabled = false;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        InitializeComponents();
    }

    private void Update()
    {
        UpdateButtonVisualState();
        SyncWithLinkedPanel();
    }
    #endregion

    #region Component Initialization
    private void InitializeComponents()
    {
        button = GetComponent<Button>();
        parentScrollRect = GetComponentInParent<ScrollRect>();
        targetImage = GetComponent<Image>();
        audioSource = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
    }
    #endregion

    #region Input Validation
    private bool ShouldRespondToInput()
    {
        return !editingEnabled && button != null && button.interactable;
    }
    #endregion

    #region Event System Interface Implementation
    public void OnInitializePotentialDrag(PointerEventData eventData)
    {
        if (parentScrollRect != null)
            ExecuteEvents.Execute(parentScrollRect.gameObject, eventData, ExecuteEvents.initializePotentialDrag);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        isDragging = false;

        if (ShouldRespondToInput())
        {
            HandlePointerDownVisuals();
        }

        ForwardEventToScrollRect(eventData, ExecuteEvents.pointerDownHandler);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        isDragging = true;
        ResetToNormalSpriteIfNeeded();
        ForwardEventToScrollRect(eventData, ExecuteEvents.beginDragHandler);

        eventData.pointerPress = null;
        eventData.rawPointerPress = null;
    }

    public void OnDrag(PointerEventData eventData)
    {
        ForwardEventToScrollRect(eventData, ExecuteEvents.dragHandler);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        ForwardEventToScrollRect(eventData, ExecuteEvents.endDragHandler);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        ForwardEventToScrollRect(eventData, ExecuteEvents.pointerUpHandler);

        if (isDragging)
        {
            eventData.pointerPress = null;
            eventData.rawPointerPress = null;
        }
        else if (ShouldRespondToInput())
        {
            if (linkedPanel != null)
            {
                bool willBeActive = !linkedPanel.activeSelf;
                if (willBeActive)
                {
                    PlayButtonSound();
                }
            }
            else if (toggleSprite)
            {
                PlayButtonSound();
            }
            else
            {
                PlayButtonSound();
            }

            HandlePointerUpLogic();
        }

        ResetToNormalSpriteIfNeeded();
        isDragging = false;
    }
    #endregion

    #region Event Handling Helpers
    private void HandlePointerDownVisuals()
    {
        if (!toggleSprite && targetImage != null && pressedSprite != null)
            targetImage.sprite = pressedSprite;
    }

    private void HandlePointerUpLogic()
    {
        if (toggleSprite)
        {
            ToggleSpriteState();
        }
    }

    private void ToggleSpriteState()
    {
        isToggled = !isToggled;
        if (targetImage != null)
        {
            targetImage.sprite = isToggled ? pressedSprite : normalSprite;
        }
    }

    private void ResetToNormalSpriteIfNeeded()
    {
        if (ShouldRespondToInput() && !toggleSprite && targetImage != null && normalSprite != null)
            targetImage.sprite = normalSprite;
    }

    private void ForwardEventToScrollRect<T>(PointerEventData eventData, ExecuteEvents.EventFunction<T> eventFunction) where T : IEventSystemHandler
    {
        if (parentScrollRect != null)
            ExecuteEvents.Execute(parentScrollRect.gameObject, eventData, eventFunction);
    }

    private void PlayButtonSound()
    {
        if (buttonPressSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(buttonPressSound);
        }
    }
    #endregion

    #region Public Methods
    public void ResetToggle()
    {
        isToggled = false;
        if (targetImage != null && normalSprite != null)
            targetImage.sprite = normalSprite;
    }

    public void SetToggleState(bool toggled)
    {
        if (!toggleSprite) return;

        isToggled = toggled;
        if (targetImage != null)
        {
            targetImage.sprite = isToggled ? pressedSprite : normalSprite;
        }
    }

    public void ForceToggleState(bool toggled)
    {
        if (!toggleSprite) return;

        isToggled = toggled;
        if (targetImage != null && normalSprite != null && pressedSprite != null)
        {
            targetImage.sprite = isToggled ? pressedSprite : normalSprite;
        }
    }

    public void UpdateVisualState()
    {
        if (targetImage != null && normalSprite != null && button != null && !button.interactable)
        {
            if (!toggleSprite || !isToggled)
            {
                if (targetImage.sprite != normalSprite)
                {
                    targetImage.sprite = normalSprite;
                }
            }
        }
    }

    public void SyncWithPanelState()
    {
        if (linkedPanel == null || targetImage == null) return;

        bool isPanelActive = linkedPanel.activeSelf;

        if (toggleSprite)
        {
            isToggled = isPanelActive;
            targetImage.sprite = isToggled ? pressedSprite : normalSprite;
        }
        else
        {
            if (!isPanelActive && normalSprite != null)
            {
                targetImage.sprite = normalSprite;
            }
        }
    }
    #endregion

    #region Update Methods
    private void UpdateButtonVisualState()
    {
        if (button != null && !button.interactable && targetImage != null && normalSprite != null)
        {
            if (!toggleSprite || !isToggled)
            {
                if (targetImage.sprite != normalSprite)
                {
                    targetImage.sprite = normalSprite;
                }
            }
        }
    }

    private void SyncWithLinkedPanel()
    {
        if (linkedPanel != null)
        {
            SyncWithPanelState();
        }
    }
    #endregion
}
