using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class ParallaxBackgroundManager : MonoBehaviour
{
    #region Serializable Classes
    [System.Serializable]
    public class ParallaxLayer
    {
        [Header("Layer Settings")]
        public Transform layer;
        [Range(-1f, 1f)] public float parallaxFactor = 0.5f;
        public bool belowScrollContent = false;

        [Header("Offsets")]
        public float initialYOffset = 0f;
        public float initialXOffset = 0f;

        [HideInInspector] public Vector3 startPos;
        [HideInInspector] public Vector3 offsetFromAnchor;
        [HideInInspector] public float initialContentHeight;
    }
    #endregion

    #region Serialized Fields
    [Header("UI Reference")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform endAnchor;

    [Header("Layers")]
    [SerializeField] private ParallaxLayer[] layers;
    [SerializeField] private float belowContentDistanceScale = 100f;

    [Header("Town Manager")]
    [SerializeField] private TownManager townManager;

    [Header("Audio Sources")]
    [SerializeField] private AudioSource topAudioSource;
    [SerializeField] private AudioSource bottomAudioSource;

    [Header("Audio Curves & Timing")]
    [SerializeField] private AnimationCurve topVolumeCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
    [SerializeField] private AnimationCurve bottomVolumeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [SerializeField] private AnimationCurve initialVolumeCurve;
    [SerializeField] private float fadeOutTime = 1f;
    [SerializeField] private float fadeInTime = 1f;
    #endregion

    #region Private Fields
    private Coroutine fadeCoroutine;
    private bool isInitialFadeComplete = false;
    private bool layersInitialized = false;

    private AudioClip currentTopClip;
    private AudioClip currentBottomClip;

    private TownManager.TimeOfDay lastKnownTimeOfDay;

    private float scrollDrivenTopVolume = 1f;
    private float scrollDrivenBottomVolume = 0f;

    private float masterVolume = 0f;

    private AudioClip lastTopClip;
    private AudioClip lastBottomClip;

    private AudioSource battleAudioSource;
    private bool battleAudioPlaying = false;
    private float battleVolume = 0f;
    #endregion

    #region Unity Lifecycle
    private void Start()
    {
        if (scrollRect == null) return;

        if (topAudioSource != null)
        {
            topAudioSource.playOnAwake = false;
            topAudioSource.loop = true;
            topAudioSource.volume = 0f;
        }
        if (bottomAudioSource != null)
        {
            bottomAudioSource.playOnAwake = false;
            bottomAudioSource.loop = true;
            bottomAudioSource.volume = 0f;
        }

        RefreshAudioClipsFromTownManager();
        // Delay audio initialisation to avoid blocking startup
        StartCoroutine(DelayedAudioInit());
        StartCoroutine(InitialFadeIn());
        StartCoroutine(DelayedLayerInit());
    }

    private void Update()
    {
        if (scrollRect == null || !scrollRect.enabled || !layersInitialized) return;

        CheckForTimeOfDayChange();
        UpdateParallaxLayers();
        UpdateAudio();
    }

    private void OnDisable()
    {
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }
    }
    #endregion

    #region Initialization
    private void InitializeLayers()
    {
        foreach (var layer in layers)
        {
            if (layer.layer != null)
            {
                layer.startPos = layer.layer.localPosition;
            }
        }
    }

    private void InitializeAudio()
    {
        if (topAudioSource != null)
        {
            topAudioSource.Stop();
            topAudioSource.loop = true;
            topAudioSource.volume = 0f;
            topAudioSource.playOnAwake = false;

            if (currentTopClip != null)
            {
                topAudioSource.clip = currentTopClip;
                topAudioSource.Play();
            }
        }

        if (bottomAudioSource != null)
        {
            bottomAudioSource.Stop();
            bottomAudioSource.loop = true;
            bottomAudioSource.volume = 0f;
            bottomAudioSource.playOnAwake = false;

            if (currentBottomClip != null)
            {
                bottomAudioSource.clip = currentBottomClip;
                bottomAudioSource.Play();
            }
        }
    }

    private IEnumerator DelayedAudioInit()
    {
        yield return null;
        InitializeAudio();
    }

    private IEnumerator DelayedLayerInit()
    {
        // Wait until content size stabilizes (not just one frame) — layout
        // groups / async-loaded content can take more than one frame to
        // settle, which was leaving layers permanently mispositioned.
        float lastHeight = -1f;
        int stableFrames = 0;
        while (stableFrames < 2)
        {
            yield return new WaitForEndOfFrame();
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);

            float height = scrollRect.content.rect.height;
            stableFrames = Mathf.Approximately(height, lastHeight) ? stableFrames + 1 : 0;
            lastHeight = height;
        }

        InitializeLayers();
        layersInitialized = true;

        // Snap layers to their correct resting position immediately,
        // don't wait for the next Update().
        UpdateParallaxLayers();
    }
    #endregion

    #region Audio Clip Refresh
    private void RefreshAudioClipsFromTownManager()
    {
        if (townManager == null) return;

        townManager.GetCurrentAudioClips(out currentTopClip, out currentBottomClip);
        lastKnownTimeOfDay = townManager.GetCurrentTimeOfDay();
    }

    private void CheckForTimeOfDayChange()
    {
        if (townManager == null) return;

        TownManager.TimeOfDay newTimeOfDay = townManager.GetCurrentTimeOfDay();
        if (newTimeOfDay == lastKnownTimeOfDay) return;

        townManager.GetCurrentAudioClips(out AudioClip newTopClip, out AudioClip newBottomClip);

        if (newTopClip == null && newBottomClip == null)
        {
            lastKnownTimeOfDay = newTimeOfDay;
            return;
        }

        currentTopClip = newTopClip;
        currentBottomClip = newBottomClip;
        lastKnownTimeOfDay = newTimeOfDay;

        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(CrossfadeToNewClips());
    }

    private IEnumerator CrossfadeToNewClips()
    {
        float startMaster = masterVolume;
        float elapsed = 0f;
        while (elapsed < fadeOutTime)
        {
            elapsed += Time.deltaTime;
            masterVolume = Mathf.Lerp(startMaster, 0f, Mathf.Clamp01(elapsed / fadeOutTime));
            ApplyVolumes();
            yield return null;
        }
        masterVolume = 0f;
        ApplyVolumes();

        if (topAudioSource != null)
        {
            if (currentTopClip != null && currentTopClip != lastTopClip)
            {
                lastTopClip = currentTopClip;
                topAudioSource.Stop();
                topAudioSource.clip = currentTopClip;
                topAudioSource.loop = true;
                topAudioSource.Play();
            }
        }

        if (bottomAudioSource != null)
        {
            if (currentBottomClip != null && currentBottomClip != lastBottomClip)
            {
                lastBottomClip = currentBottomClip;
                bottomAudioSource.Stop();
                bottomAudioSource.clip = currentBottomClip;
                bottomAudioSource.loop = true;
                bottomAudioSource.Play();
            }
        }

        elapsed = 0f;
        while (elapsed < fadeInTime)
        {
            elapsed += Time.deltaTime;
            masterVolume = Mathf.Lerp(0f, 1f, Mathf.Clamp01(elapsed / fadeInTime));
            ApplyVolumes();
            yield return null;
        }
        masterVolume = 1f;
        ApplyVolumes();
    }
    #endregion

    #region Parallax Updates
    private void UpdateParallaxLayers()
    {
        float contentHeight = scrollRect.content.rect.height;
        float viewportHeight = scrollRect.viewport.rect.height;
        float scrollableHeight = Mathf.Max(contentHeight - viewportHeight, 1f);
        float contentY = scrollRect.content.localPosition.y;
        float scrollOffset = Mathf.Clamp01(contentY / scrollableHeight);

        foreach (var layer in layers)
        {
            if (layer.layer != null)
                UpdateLayerPosition(layer, scrollOffset, scrollableHeight, viewportHeight);
        }
    }

    private void UpdateLayerPosition(ParallaxLayer layer, float scrollOffset, float scrollableHeight, float viewportHeight)
    {
        if (layer.belowScrollContent && endAnchor != null)
            UpdateBelowContentLayer(layer, scrollOffset, viewportHeight);
        else
            UpdateStandardLayer(layer, scrollOffset, scrollableHeight);
    }

    private void UpdateBelowContentLayer(ParallaxLayer layer, float scrollOffset, float viewportHeight)
    {
        Vector3 worldPos = endAnchor.position;
        worldPos.y += layer.initialYOffset;
        worldPos.x += layer.initialXOffset;
        worldPos.y += scrollOffset * layer.parallaxFactor * (viewportHeight / Mathf.Max(belowContentDistanceScale, 0.0001f));
        layer.layer.position = worldPos;
    }

    private void UpdateStandardLayer(ParallaxLayer layer, float scrollOffset, float scrollableHeight)
    {
        Vector3 pos = layer.startPos;
        pos.y += scrollOffset * layer.parallaxFactor * (scrollableHeight / 100f);
        layer.layer.localPosition = pos;
    }
    #endregion

    #region Audio Management
    private void UpdateAudio()
    {
        if (!isInitialFadeComplete) return;

        float contentHeight = scrollRect.content.rect.height;
        float viewportHeight = scrollRect.viewport.rect.height;
        float scrollableHeight = Mathf.Max(contentHeight - viewportHeight, 1f);
        float contentY = scrollRect.content.localPosition.y;
        float scrollOffset = Mathf.Clamp01(contentY / scrollableHeight);

        scrollDrivenTopVolume = topVolumeCurve.Evaluate(scrollOffset);
        scrollDrivenBottomVolume = bottomVolumeCurve.Evaluate(scrollOffset);

        ApplyVolumes();
    }

    private void ApplyVolumes()
    {
        if (topAudioSource != null)
            topAudioSource.volume = scrollDrivenTopVolume * masterVolume;

        if (bottomAudioSource != null)
            bottomAudioSource.volume = scrollDrivenBottomVolume * masterVolume;

        if (battleAudioSource != null && battleAudioPlaying)
            battleAudioSource.volume = battleVolume;
    }

    private IEnumerator InitialFadeIn()
    {
        const float duration = 2f;
        float startTime = Time.time;

        while (Time.time - startTime < duration)
        {
            float t = (Time.time - startTime) / duration;
            masterVolume = (initialVolumeCurve != null && initialVolumeCurve.length > 0)
                ? initialVolumeCurve.Evaluate(t)
                : t;
            ApplyVolumes();
            yield return null;
        }

        masterVolume = 1f;
        ApplyVolumes();
        isInitialFadeComplete = true;
    }

    public void SetParallaxActive(bool active)
    {
        if (scrollRect != null)
        {
            scrollRect.velocity = Vector2.zero;
            scrollRect.enabled = active;
        }

        FadeAudio(active ? 1f : 0f);
    }

    public void FadeAudio(float targetVolume)
    {
        if (fadeCoroutine != null)
            StopCoroutine(fadeCoroutine);

        float duration = targetVolume == 0f ? fadeOutTime : fadeInTime;
        fadeCoroutine = StartCoroutine(FadeMasterVolume(targetVolume, duration));
    }

    private IEnumerator FadeMasterVolume(float targetVolume, float duration)
    {
        float startVolume = masterVolume;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            masterVolume = Mathf.Lerp(startVolume, targetVolume, Mathf.Clamp01(elapsed / duration));
            ApplyVolumes();
            yield return null;
        }

        masterVolume = targetVolume;
        ApplyVolumes();
    }

    public void PlayBattleAudio(AudioClip clip)
    {
        if (clip == null) return;

        if (battleAudioSource == null)
        {
            GameObject battleAudioObj = new GameObject("BattleAudioSource");
            battleAudioObj.transform.parent = transform;
            battleAudioSource = battleAudioObj.AddComponent<AudioSource>();
            battleAudioSource.playOnAwake = false;
            battleAudioSource.loop = true;
            battleAudioSource.volume = 0f;
        }

        if (battleAudioSource.isPlaying)
        {
            battleAudioSource.Stop();
        }

        battleAudioSource.clip = clip;
        battleAudioSource.loop = true;
        battleAudioSource.Play();
        battleAudioPlaying = true;

        StartCoroutine(TransitionToBattleAudio());
    }

    private IEnumerator TransitionToBattleAudio()
    {
        float fadeDuration = fadeInTime;
        float elapsed = 0f;

        float regularTopStartVolume = topAudioSource != null ? topAudioSource.volume : 0f;
        float regularBottomStartVolume = bottomAudioSource != null ? bottomAudioSource.volume : 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);

            if (topAudioSource != null)
                topAudioSource.volume = Mathf.Lerp(regularTopStartVolume, 0f, t);

            if (bottomAudioSource != null)
                bottomAudioSource.volume = Mathf.Lerp(regularBottomStartVolume, 0f, t);

            battleVolume = Mathf.Lerp(0f, 1f, t);
            if (battleAudioSource != null)
                battleAudioSource.volume = battleVolume;

            yield return null;
        }

        if (topAudioSource != null) topAudioSource.volume = 0f;
        if (bottomAudioSource != null) bottomAudioSource.volume = 0f;

        battleVolume = 1f;
        if (battleAudioSource != null) battleAudioSource.volume = battleVolume;
    }

    public void StopBattleAudio()
    {
        if (battleAudioPlaying && battleAudioSource != null)
        {
            StartCoroutine(TransitionFromBattleAudio());
        }
    }

    private IEnumerator TransitionFromBattleAudio()
    {
        float fadeDuration = fadeOutTime;
        float elapsed = 0f;

        float battleStartVolume = battleVolume;

        UpdateAudio();
        float regularTopTargetVolume = scrollDrivenTopVolume * masterVolume;
        float regularBottomTargetVolume = scrollDrivenBottomVolume * masterVolume;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);

            battleVolume = Mathf.Lerp(battleStartVolume, 0f, t);
            if (battleAudioSource != null)
                battleAudioSource.volume = battleVolume;

            if (topAudioSource != null)
                topAudioSource.volume = Mathf.Lerp(0f, regularTopTargetVolume, t);

            if (bottomAudioSource != null)
                bottomAudioSource.volume = Mathf.Lerp(0f, regularBottomTargetVolume, t);

            yield return null;
        }

        battleVolume = 0f;
        if (battleAudioSource != null)
        {
            battleAudioSource.Stop();
            battleAudioSource.volume = 0f;
        }

        battleAudioPlaying = false;

        if (topAudioSource != null) topAudioSource.volume = regularTopTargetVolume;
        if (bottomAudioSource != null) bottomAudioSource.volume = regularBottomTargetVolume;
    }
    #endregion

    #region Public Methods
    public void RecalculateParallaxPositions()
    {
        if (scrollRect == null) return;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
        layersInitialized = true;
        UpdateParallaxLayers();
    }
    #endregion
}