using System.Collections;
using UnityEngine;

public class EggScript : MonoBehaviour
{
    #region Serialized Fields
    [Header("Lifecycle Settings")]
    [SerializeField] private float stayDuration = 3f;
    [SerializeField] private float fadeDuration = 1.5f;
    #endregion

    #region Private Fields
    private SpriteRenderer spriteRenderer;
    #endregion

    #region Unity Lifecycle
    private void Start()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();

        if (spriteRenderer == null)
        {
            Debug.LogWarning("EggScript: No SpriteRenderer found on this GameObject.");
        }

        StartCoroutine(EggLifecycle());
    }

    #endregion

    #region Public Methods
    public void SetSortingOrder(int sortingLayerID, int orderInLayer)
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.sortingLayerID = sortingLayerID;
            sr.sortingOrder = orderInLayer;
        }
    }
    #endregion

    #region Lifecycle Coroutine
    private IEnumerator EggLifecycle()
    {
        yield return new WaitForSeconds(stayDuration);

        if (spriteRenderer != null && fadeDuration > 0f)
        {
            float elapsed = 0f;
            Color originalColor = spriteRenderer.color;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);
                spriteRenderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, alpha);
                yield return null;
            }
        }

        Destroy(gameObject);
    }
    #endregion
}