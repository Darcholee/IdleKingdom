using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class FadePanelAndAudio : MonoBehaviour
{
    [Header("Image Fade In")]
    public CanvasGroup panelCanvasGroup;
    public CanvasGroup imageCanvasGroup;
    public int panelInitialFrameDelay = 2;
    public float panelFadeDuration = 1.0f;

    public float imageFadeDuration = 1.0f;
    public int imageInitialFrameDelay = 0;

    // --- NEW: Fade curves for panel and image ---
    [Header("Fade Curves")]
    public AnimationCurve panelFadeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    public AnimationCurve imageFadeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [Header("Audio Fade In")]
    public AudioSource[] audioSources;

    private float[] originalVolumes;

    private void Awake()
    {
        originalVolumes = new float[audioSources.Length];

        for (int i = 0; i < audioSources.Length; i++)
        {
            if (audioSources[i] != null)
            {
                originalVolumes[i] = audioSources[i].volume;
                audioSources[i].volume = 0f;
                if (!audioSources[i].isPlaying)
                    audioSources[i].Play();
            }
        }

        StartCoroutine(DelayedFadeRoutine());
        StartCoroutine(DelayedImageFadeRoutine());
    }

    private IEnumerator DelayedFadeRoutine()
    {
        if (panelInitialFrameDelay > 0)
        {
            for (int i = 0; i < panelInitialFrameDelay; i++)
                yield return null;
        }

        yield return StartCoroutine(FadeRoutine());
    }

    private IEnumerator FadeRoutine()
    {
        float elapsed = 0f;
        float startAlpha = panelCanvasGroup.alpha;
        float targetAlpha = 0f;

        while (elapsed < panelFadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / panelFadeDuration);

            // --- Use the panel fade curve ---
            float curveValue = panelFadeCurve.Evaluate(t);
            panelCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, curveValue);

            for (int i = 0; i < audioSources.Length; i++)
            {
                if (i < originalVolumes.Length)
                    audioSources[i].volume = Mathf.Lerp(0f, originalVolumes[i], t); // audio stays linear
            }
            yield return null;
        }

        panelCanvasGroup.alpha = targetAlpha;
        for (int i = 0; i < audioSources.Length; i++)
        {
            if (i < originalVolumes.Length)
                audioSources[i].volume = originalVolumes[i];
        }
    }

    private IEnumerator DelayedImageFadeRoutine()
    {
        if (imageInitialFrameDelay > 0)
        {
            for (int i = 0; i < imageInitialFrameDelay; i++)
                yield return null;
        }
        yield return StartCoroutine(ImageFadeRoutine());
    }

    private IEnumerator ImageFadeRoutine()
    {
        float elapsed = 0f;
        float startAlpha = imageCanvasGroup.alpha;
        float targetAlpha = 0f;

        while (elapsed < imageFadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / imageFadeDuration);

            // --- Use the image fade curve ---
            float curveValue = imageFadeCurve.Evaluate(t);
            imageCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, curveValue);
            yield return null;
        }
        imageCanvasGroup.alpha = targetAlpha;
    }
}