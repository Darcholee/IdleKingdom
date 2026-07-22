using UnityEngine;
using TMPro;

[RequireComponent(typeof(TMP_Text))]
public class TMPStaticWave : MonoBehaviour
{
    [Header("Wave Settings")]
    public float amplitude = 5f;
    public float wavelength = 20f;
    public float defaultPhaseOffset = 0f;
    public float cyclesPerAnimation = 1f;

    [Header("Vertical Movement Settings")]
    public AnimationCurve verticalMovementCurve = AnimationCurve.EaseInOut(0, 0, 1, 0);

    [Header("Animation Settings")]
    public bool forceMeshUpdate = true;
    private TMP_Text textComponent;
    private RectTransform rectTransform;
    private bool isAnimating = false;
    private float animationStartTime;
    private float animationDuration = 0.5f;
    private float currentPhaseOffset;
    private float animationTargetPhase;
    private Vector2 defaultAnchoredPosition;
    private Vector2 currentOffset = Vector2.zero;

    private int targetFrameRate = 13;
    private float targetFrameInterval = 0f;

    void Awake()
    {
        textComponent = GetComponent<TMP_Text>();
        rectTransform = GetComponent<RectTransform>();
        textComponent.OnPreRenderText += OnPreRenderText;
        currentPhaseOffset = defaultPhaseOffset;
        defaultAnchoredPosition = rectTransform.anchoredPosition;

        targetFrameInterval = 1f / targetFrameRate;
    }

    void OnDestroy()
    {
        if (textComponent != null)
            textComponent.OnPreRenderText -= OnPreRenderText;
    }

    void Update()
    {
        if (isAnimating)
        {
            if (Time.time - lastUpdateTime >= targetFrameInterval)
            {
                lastUpdateTime = Time.time;
                if (forceMeshUpdate)
                {
                    textComponent.ForceMeshUpdate();
                }
            }
        }
        else if (forceMeshUpdate)
        {
            textComponent.ForceMeshUpdate();
        }
    }

    void OnPreRenderText(TMP_TextInfo textInfo)
    {
        if (isAnimating)
        {
            float elapsed = Time.time - animationStartTime;
            float progress = Mathf.Clamp01(elapsed / animationDuration);

            currentPhaseOffset = Mathf.Lerp(defaultPhaseOffset, animationTargetPhase, progress);

            float verticalOffset = verticalMovementCurve.Evaluate(progress);

            Vector2 newPosition = defaultAnchoredPosition + new Vector2(0, verticalOffset);
            rectTransform.anchoredPosition = newPosition;

            if (progress >= 1f)
            {
                isAnimating = false;
                currentPhaseOffset = defaultPhaseOffset;
                rectTransform.anchoredPosition = defaultAnchoredPosition;
            }
        }
        else
        {
            currentPhaseOffset = defaultPhaseOffset;
        }

        ApplyWave(textInfo);
    }

    public void SetTargetFrameRate(int frameRate)
    {
        targetFrameRate = Mathf.Max(1, frameRate);
        targetFrameInterval = 1f / targetFrameRate;
    }

    public int GetTargetFrameRate()
    {
        return targetFrameRate;
    }

    public void TriggerAnimation(float duration)
    {
        isAnimating = true;
        animationStartTime = Time.time;
        animationDuration = duration;
        lastUpdateTime = Time.time;

        animationTargetPhase = defaultPhaseOffset + (-cyclesPerAnimation * Mathf.PI * 2f);
    }

    void ApplyWave(TMP_TextInfo textInfo)
    {
        for (int i = 0; i < textInfo.characterCount; i++)
        {
            var charInfo = textInfo.characterInfo[i];
            if (!charInfo.isVisible) continue;

            int vIndex = charInfo.vertexIndex;
            int mIndex = charInfo.materialReferenceIndex;

            Vector3[] verts = textInfo.meshInfo[mIndex].vertices;

            for (int v = 0; v < 4; v++)
            {
                Vector3 orig = verts[vIndex + v];
                float wave = Mathf.Sin((orig.x / wavelength) + currentPhaseOffset) * amplitude;
                verts[vIndex + v] = orig + new Vector3(0, wave, 0);
            }
        }

        for (int i = 0; i < textInfo.meshInfo.Length; i++)
        {
            textInfo.meshInfo[i].mesh.vertices = textInfo.meshInfo[i].vertices;
        }
    }

    private float lastUpdateTime = 0f;
}