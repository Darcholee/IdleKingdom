using System.Collections;
using UnityEngine;

public class EggScript : MonoBehaviour
{
    [Header("Lifecycle Settings")]
    [SerializeField] private float stayDuration;
    [SerializeField] private float fadeDuration;

    private SpriteRenderer spriteRenderer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }
    private void Start()
    {
        StartCoroutine(EggLifecycle());
    }

    public void SetSortingOrder(int sortingLayerID, int orderInLayer)
    {
            spriteRenderer.sortingLayerID = sortingLayerID;
            spriteRenderer.sortingOrder = orderInLayer;
    }

    private IEnumerator EggLifecycle()
    {
        yield return new WaitForSeconds(stayDuration);

        if (fadeDuration > 0f)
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
}