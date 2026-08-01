using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Automatically sets all UI graphics to fully opaque, then waits for an initial delay
/// before fading the panel (CanvasGroup) from fully opaque to fully transparent while
/// fading in audio from 0 to original volume.
/// </summary>
public class AutoFadePanelAndAudio : MonoBehaviour
{
    [Header("UI Panel Fade")]
    [Tooltip("The CanvasGroup of the panel to fade (controls alpha).")]
    public CanvasGroup panelCanvasGroup;

    [Header("Child Image Fade (optional)")]
    [Tooltip("Add a CanvasGroup component to your child image and assign it here. " +
             "It fades independently of the panel, with its own delay/duration below, " +
             "instead of being multiplied together with the panel's fade.")]
    public CanvasGroup imageCanvasGroup;

    [Header("Audio Fade In")]
    [Tooltip("Audio sources that will fade in from volume 0 to their original volume.")]
    public AudioSource[] audioSources;

    [Header("Panel Settings")]
    [Tooltip("Duration of the panel fade (seconds).")]
    public float fadeDuration = 1.0f;

    [Header("Panel Initial Delay")]
    [Tooltip("How long the panel stays fully opaque before starting its fade (seconds).")]
    public float initialDelay = 0.2f;

    [Tooltip("Alternatively, wait a number of frames before starting the panel fade (overrides initialDelay if > 0).")]
    public int initialFrameDelay = 2;

    [Header("Image Settings")]
    [Tooltip("Duration of the child image's fade (seconds). Only used if Image Canvas Group is assigned.")]
    public float imageFadeDuration = 1.0f;

    [Header("Image Initial Delay")]
    [Tooltip("How long the image stays fully opaque before starting its fade (seconds). " +
             "Set smaller than Initial Delay to have the image fade out before the panel.")]
    public float imageInitialDelay = 0f;

    [Tooltip("Alternatively, wait a number of frames before starting the image fade (overrides imageInitialDelay if > 0).")]
    public int imageInitialFrameDelay = 0;

    // Store original volumes of each audio source
    private float[] originalVolumes;

    private void Awake()
    {
        // Validate or auto-add CanvasGroup
        if (panelCanvasGroup == null)
        {
            panelCanvasGroup = GetComponent<CanvasGroup>();
            if (panelCanvasGroup == null)
            {
                Debug.LogError("AutoFadePanelAndAudio: No CanvasGroup assigned or found. Please add a CanvasGroup component to the panel.");
                return;
            }
        }

        // --- Set ALL graphic elements to fully opaque (alpha = 1) ---
        SetAllGraphicsAlpha(panelCanvasGroup.gameObject, 1f);

        // Set CanvasGroup alpha to fully opaque
        panelCanvasGroup.alpha = 1f;

        // Child image starts fully opaque too, faded independently below
        if (imageCanvasGroup != null)
            imageCanvasGroup.alpha = 1f;

        // --- Setup audio: store original volumes and start at 0 ---
        if (audioSources != null && audioSources.Length > 0)
        {
            originalVolumes = new float[audioSources.Length];
            for (int i = 0; i < audioSources.Length; i++)
            {
                if (audioSources[i] != null)
                {
                    originalVolumes[i] = audioSources[i].volume;
                    audioSources[i].volume = 0f;   // Start silent

                    // Begin playing so the fade-in is heard
                    if (!audioSources[i].isPlaying)
                        audioSources[i].Play();
                }
                else
                {
                    Debug.LogWarning($"AutoFadePanelAndAudio: AudioSource at index {i} is null.");
                }
            }
        }
        else
        {
            Debug.LogWarning("AutoFadePanelAndAudio: No AudioSources assigned. Audio fade will be skipped.");
        }

        // Start the delayed fade routines (panel+audio and image run independently)
        StartCoroutine(DelayedFadeRoutine());

        if (imageCanvasGroup != null)
            StartCoroutine(DelayedImageFadeRoutine());
    }

    /// <summary>
    /// Recursively sets the alpha of every Image and Text (including TMP) component
    /// inside the target GameObject to the specified value (0 = transparent, 1 = opaque).
    /// </summary>
    private void SetAllGraphicsAlpha(GameObject target, float alpha)
    {
        if (target == null) return;

        // Set alpha for standard UI Image
        Image[] images = target.GetComponentsInChildren<Image>(true);
        foreach (Image img in images)
        {
            Color c = img.color;
            c.a = alpha;
            img.color = c;
        }

        // Set alpha for standard UI Text
        Text[] texts = target.GetComponentsInChildren<Text>(true);
        foreach (Text txt in texts)
        {
            Color c = txt.color;
            c.a = alpha;
            txt.color = c;
        }

        // Optional: Support TextMeshPro if you have it (uncomment if using TMP)
        // TMPro.TextMeshProUGUI[] tmps = target.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
        // foreach (var tmp in tmps)
        // {
        //     Color c = tmp.color;
        //     c.a = alpha;
        //     tmp.color = c;
        // }
    }

    private IEnumerator DelayedFadeRoutine()
    {
        // Wait for either the frame delay or the time delay
        if (initialFrameDelay > 0)
        {
            for (int i = 0; i < initialFrameDelay; i++)
                yield return null;
        }
        else if (initialDelay > 0f)
        {
            yield return new WaitForSeconds(initialDelay);
        }
        // If both are zero, start fading immediately

        // Now perform the actual fade
        yield return StartCoroutine(FadeRoutine());
    }

    private IEnumerator FadeRoutine()
    {
        float elapsed = 0f;
        float startAlpha = panelCanvasGroup.alpha;   // Should be 1
        float targetAlpha = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);

            // Fade panel alpha
            if (panelCanvasGroup != null)
                panelCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);

            // Fade audio volume from 0 to original
            if (audioSources != null && originalVolumes != null)
            {
                for (int i = 0; i < audioSources.Length; i++)
                {
                    if (audioSources[i] != null && i < originalVolumes.Length)
                        audioSources[i].volume = Mathf.Lerp(0f, originalVolumes[i], t);
                }
            }

            yield return null;
        }

        // Final exact values
        if (panelCanvasGroup != null)
            panelCanvasGroup.alpha = targetAlpha;

        if (audioSources != null && originalVolumes != null)
        {
            for (int i = 0; i < audioSources.Length; i++)
            {
                if (audioSources[i] != null && i < originalVolumes.Length)
                    audioSources[i].volume = originalVolumes[i];
            }
        }

        // Optional: deactivate panel after fade (prevents blocking clicks)
        // if (panelCanvasGroup != null) panelCanvasGroup.gameObject.SetActive(false);
    }

    private IEnumerator DelayedImageFadeRoutine()
    {
        if (imageInitialFrameDelay > 0)
        {
            for (int i = 0; i < imageInitialFrameDelay; i++)
                yield return null;
        }
        else if (imageInitialDelay > 0f)
        {
            yield return new WaitForSeconds(imageInitialDelay);
        }

        yield return StartCoroutine(ImageFadeRoutine());
    }

    private IEnumerator ImageFadeRoutine()
    {
        float elapsed = 0f;
        float startAlpha = imageCanvasGroup.alpha; // Should be 1
        float targetAlpha = 0f;

        while (elapsed < imageFadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / imageFadeDuration);
            imageCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        imageCanvasGroup.alpha = targetAlpha;
    }
}