using UnityEngine;
using UnityEngine.UI;
using System.Collections;

[RequireComponent(typeof(Button))]
public class RewardButtonInstantiator : MonoBehaviour
{
    #region Serialized Fields
    [Header("Prefab Settings")]
    [SerializeField] private GameObject prefabToInstantiate;
    #endregion

    #region Private Fields
    private Button instantiateButton;
    #endregion

    #region Unity Lifecycle
    private void Start()
    {
        InitializeButton();
    }
    #endregion

    #region Initialization
    private void InitializeButton()
    {
        instantiateButton = GetComponent<Button>();
        if (instantiateButton != null)
            instantiateButton.onClick.AddListener(InstantiateRewardButton);
    }
    #endregion

    #region Public Methods
    public void InstantiateRewardButton()
    {
        if (!ValidateInstantiation())
            return;

        GameObject newRewardButton = CreateRewardButton();
        if (newRewardButton != null)
            StartCoroutine(ActivateEditMode(newRewardButton));
    }
    #endregion

    #region Instantiation Logic
    private bool ValidateInstantiation()
    {
        if (prefabToInstantiate == null)
        {
            Debug.LogWarning("RewardButtonInstantiator missing prefab reference!", this);
            return false;
        }

        if (transform.parent == null)
        {
            Debug.LogWarning("RewardButtonInstantiator has no parent!", this);
            return false;
        }

        return true;
    }

    private GameObject CreateRewardButton()
    {
        Transform parentTransform = transform.parent;
        int insertIndex = transform.GetSiblingIndex();

        GameObject newRewardButton = Instantiate(prefabToInstantiate, parentTransform);
        newRewardButton.transform.SetSiblingIndex(insertIndex);

        return newRewardButton;
    }
    #endregion

    #region Edit Mode Activation
    private IEnumerator ActivateEditMode(GameObject rewardButton)
    {
        yield return null;

        RewardButtonManager rewardManager = rewardButton.GetComponent<RewardButtonManager>();
        if (rewardManager == null)
        {
            Debug.LogWarning("Instantiated prefab missing RewardButtonManager component!", rewardButton);
            yield break;
        }

        RegisterWithOrderManager(rewardManager);
        ApplyRandomInitialSprite(rewardManager);
        rewardManager.EnableEditModeAndFocus();
    }

    private void RegisterWithOrderManager(RewardButtonManager rewardManager)
    {
        // --- FIX: Replace FindFirstObjectByType with FindAnyObjectByType ---
        RewardButtonOrderManager orderManager = Object.FindAnyObjectByType<RewardButtonOrderManager>();
        if (orderManager != null)
            orderManager.RegisterNewButton(rewardManager);
        else
            Debug.LogWarning("RewardButtonOrderManager not found in scene!", this);
    }

    private void ApplyRandomInitialSprite(RewardButtonManager rewardManager)
    {
        var sets = rewardManager.arrivalAnimationSets;
        if (sets == null || sets.Length == 0) return;

        int index = Random.Range(0, sets.Length);
        var frames = sets[index]?.frames;
        if (frames == null || frames.Length == 0) return;

        rewardManager.SetInitialSprite(frames[frames.Length - 1]);
    }
    #endregion
}