using UnityEngine;

public class SpriteCanvasScaler : MonoBehaviour
{

    [Header("Default Resolution")]
    public int referenceWidth = 1080;
    public int referenceHeight = 2400;

    [Header("Match Width/Height : 0/1")]
    [Range(0f, 1f)]
    public float match = 1f;

    [Header("Base scale at reference resolution")]
    public float baseScale = 1f;

    private void Start()
    {
        float screenW = Screen.width;
        float screenH = Screen.height;

        float scaleW = (float)referenceWidth / screenW;
        float scaleH = (float)referenceHeight / screenH;

        float finalScale = Mathf.Lerp(scaleW, scaleH, match);

        transform.localScale = new Vector3(finalScale * baseScale, finalScale * baseScale, 1f);
    }
}