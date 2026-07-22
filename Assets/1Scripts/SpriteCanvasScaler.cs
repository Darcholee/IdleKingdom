using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteCanvasScaler : MonoBehaviour
{
    [Header("Reference resolution you designed for")]
    public int referenceWidth = 1080;
    public int referenceHeight = 2400;

    [Header("Match 0 = Width, 1 = Height")]
    [Range(0f, 1f)]
    public float match = 1f;

    [Header("Base scale at reference resolution")]
    public float baseScale = 1f;

    private SpriteRenderer sr;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        if (sr == null || sr.sprite == null)
            return;

        float screenW = Screen.width;
        float screenH = Screen.height;

        float scaleW = (float)referenceWidth / screenW;
        float scaleH = (float)referenceHeight / screenH;

        float finalScale = Mathf.Lerp(scaleW, scaleH, match);

        transform.localScale = new Vector3(finalScale * baseScale, finalScale * baseScale, 1f);
    }
}
