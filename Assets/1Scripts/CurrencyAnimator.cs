// CurrencyAnimator.cs
using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class CurrencyAnimator : MonoBehaviour
{
    #region Currency Type
    public enum CurrencyType { Coins, Diamonds }

    [Header("Currency Type")]
    public CurrencyType currencyType = CurrencyType.Coins;
    #endregion

    #region Serialized Fields
    [Header("Prefab")]
    [SerializeField] private RectTransform currencyPrefab;
    [SerializeField] private Canvas targetCanvas;

    [Header("Spawn")]
    [SerializeField] private float spawnStagger = 0.04f;
    public float BurstDuration => burstDuration;
    public float MaxChaseDuration => maxChaseDuration;

    [Header("Burst Phase")]
    [SerializeField] private float burstDuration = 0.35f;
    [SerializeField] private float burstRadius = 80f;
    [SerializeField] private float burstRadiusVariance = 30f;
    [SerializeField] private float burstSpin = 120f;
    [SerializeField] private float burstScalePeak = 1.3f;

    [Header("Chase Phase")]
    [SerializeField] private float chaseSpeed = 200f;
    [SerializeField] private float maxChaseDuration = 2f;
    [SerializeField] private float pathCurve = 50f;
    [SerializeField] private float wobbleAmount = 18f;
    [SerializeField] private float wobbleFrequency = 2.5f;
    [SerializeField] private float arrivalScale = 0.4f;
    [SerializeField] private AnimationCurve chaseCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Arrival Burst")]
    [Tooltip("Number of icons to burst out from the end point after the last coin arrives.")]
    [SerializeField] private int arrivalBurstCount = 8;
    [Tooltip("How far icons fly outward from the end point (pixels).")]
    [SerializeField] private float arrivalBurstRadius = 60f;
    [Tooltip("Random variance added to each icon's burst radius (pixels).")]
    [SerializeField] private float arrivalBurstRadiusVariance = 25f;
    [Tooltip("Initial outward speed of burst icons (pixels/sec).")]
    [SerializeField] private float arrivalBurstSpeed = 300f;
    [Tooltip("Half-angle of the upward burst cone in degrees. 0 = straight up, 90 = full hemisphere, 180 = full circle.")]
    [SerializeField] private float arrivalBurstConeAngle = 45f;
    [Tooltip("Downward gravity applied to burst icons (pixels/sec²).")]
    [SerializeField] private float arrivalBurstGravity = 400f;
    [Tooltip("How long each burst icon takes to fully fade out (seconds).")]
    [SerializeField] private float arrivalBurstFadeDuration = 0.6f;
    [Tooltip("Starting scale of each burst icon.")]
    [SerializeField] private float arrivalBurstStartScale = 1.0f;
    [Tooltip("Ending scale of each burst icon as it fades.")]
    [SerializeField] private float arrivalBurstEndScale = 0.3f;
    [Tooltip("Random spin speed applied to each burst icon (degrees/sec).")]
    [SerializeField] private float arrivalBurstSpinSpeed = 180f;
    [Tooltip("Normalised chase progress [0–1] at which the arrival burst fires. 0.8 = coin starts fading.")]
    [Range(0f, 1f)]
    [SerializeField] private float arrivalBurstTriggerTime = 0.8f;
    [Tooltip("Normalised chase progress of the FIRST coin at which the arrival sprite animation begins.")]
    [Range(0f, 1f)]
    [SerializeField] private float arrivalAnimationTriggerTime = 0.5f;

    [Header("Built-in Burst")]
    [Tooltip("If false, the built‑in coin burst is disabled. Use the OnAllCoinsArrived event to play a custom effect.")]
    [SerializeField] private bool useBuiltInArrivalBurst = true;
    #endregion

    #region Public Events
    /// <summary>Invoked when the first coin reaches its arrival trigger point.</summary>
    public System.Action OnFirstArrivalTriggered;

    /// <summary>Invoked when all coins have reached their arrival trigger point (right before the burst would fire).</summary>
    public System.Action OnAllCoinsArrived;
    #endregion

    #region Private Fields
    private RectTransform startRect;
    private readonly List<RectTransform> pool = new List<RectTransform>();
    private Sprite pendingBurstSprite;   // custom sprite for arrival burst
    #endregion

    #region Public Property
    public float SpawnStagger => spawnStagger;
    public float ArrivalBurstTriggerTime => arrivalBurstTriggerTime;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        startRect = GetComponent<RectTransform>();
        if (targetCanvas == null)
            targetCanvas = GetComponentInParent<Canvas>();
    }
    #endregion

    #region Public API
    /// <summary>Starts the currency fly animation.</summary>
    /// <param name="count">Number of currency icons.</param>
    /// <param name="endRect">Target RectTransform.</param>
    /// <param name="onFirstArrival">Called when first icon triggers arrival.</param>
    /// <param name="onAllArrived">Called when all icons have finished chasing (before burst).</param>
    /// <param name="onBurstComplete">Called after the arrival burst animation finishes (if enabled).</param>
    /// <param name="burstSprite">Optional custom sprite for the arrival burst icons. If null, uses the default currencyPrefab's sprite.</param>
    public void Play(int count, RectTransform endRect,
        System.Action onFirstArrival = null,
        System.Action onAllArrived = null,
        System.Action onBurstComplete = null,
        Sprite burstSprite = null,
        System.Action onBurstFired = null)
    {
        if (currencyPrefab == null)
        {
            Debug.LogWarning($"[CurrencyAnimator] currencyPrefab is not assigned on {gameObject.name}.");
            return;
        }
        if (endRect == null)
        {
            Debug.LogWarning($"[CurrencyAnimator] endRect passed to Play() is null on {gameObject.name}.");
            return;
        }

        pendingBurstSprite = burstSprite;   // store for burst routine

        int clamped = Mathf.Max(1, count);
        StartCoroutine(SpawnRoutine(clamped, endRect, onFirstArrival, onAllArrived, onBurstComplete, onBurstFired));
    }
    #endregion

    #region Core Routines
    private IEnumerator SpawnRoutine(int count, RectTransform endRect,
        System.Action onFirstArrival = null,
        System.Action onAllArrived = null,
        System.Action onBurstComplete = null,
        System.Action onBurstFired = null)
    {
        int remaining = count;
        bool firstArrivalFired = false;

        for (int i = 0; i < count; i++)
        {
            RectTransform icon = GetPooledIcon();
            StartCoroutine(AnimateIcon(icon, endRect, () =>
            {
                if (!firstArrivalFired)
                {
                    firstArrivalFired = true;
                    onFirstArrival?.Invoke();
                    OnFirstArrivalTriggered?.Invoke();
                }

                remaining--;
                if (remaining == 0)
                {
                    onAllArrived?.Invoke();
                    OnAllCoinsArrived?.Invoke();
                    onBurstFired?.Invoke();
                    if (useBuiltInArrivalBurst)
                        StartCoroutine(ArrivalBurstRoutine(endRect, count, onBurstComplete, pendingBurstSprite));
                    else
                        onBurstComplete?.Invoke();

                    // clear custom sprite after use
                    pendingBurstSprite = null;
                }
            }));
            if (spawnStagger > 0f)
                yield return new WaitForSeconds(spawnStagger);
        }
    }

    private IEnumerator AnimateIcon(RectTransform icon, RectTransform endRect, System.Action onArrival = null)
    {
        icon.gameObject.SetActive(true);
        icon.localScale = Vector3.one;
        icon.localRotation = Quaternion.identity;

        CanvasGroup cg = icon.GetComponent<CanvasGroup>();
        if (cg == null) cg = icon.gameObject.AddComponent<CanvasGroup>();
        cg.alpha = 1f;

        Vector2 startPos = RandomPointInRect(startRect);
        Vector2 endPos = RandomPointInRect(endRect);

        icon.anchoredPosition = startPos;

        float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        float radius = burstRadius + Random.Range(-burstRadiusVariance, burstRadiusVariance);
        Vector2 burstTarget = startPos + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

        float spinDir = Random.value > 0.5f ? 1f : -1f;
        float elapsed = 0f;

        while (elapsed < burstDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / burstDuration);
            float te = 1f - Mathf.Pow(1f - t, 3f);

            icon.anchoredPosition = Vector2.LerpUnclamped(startPos, burstTarget, te);

            float scaleCurve = t < 0.5f
                ? Mathf.Lerp(1f, burstScalePeak, t * 2f)
                : Mathf.Lerp(burstScalePeak, 1f, (t - 0.5f) * 2f);
            icon.localScale = Vector3.one * scaleCurve;
            icon.localRotation = Quaternion.Euler(0f, 0f, spinDir * burstSpin * te);

            yield return null;
        }

        icon.anchoredPosition = burstTarget;
        endPos = RandomPointInRect(endRect);

        Vector2 chaseStart = burstTarget;
        float wobblePhase = Random.Range(0f, Mathf.PI * 2f);

        Vector2 direction = endPos - chaseStart;
        Vector2 mid = (chaseStart + endPos) * 0.5f;
        Vector2 perpDir = Vector2.Perpendicular(direction.normalized);
        Vector2 ctrl = mid + perpDir * pathCurve * (Random.value > 0.5f ? 1f : -1f);

        float distance = Vector2.Distance(chaseStart, endPos);
        float chaseDuration = Mathf.Min(distance / chaseSpeed, maxChaseDuration);

        if (chaseDuration <= 0f)
        {
            icon.gameObject.SetActive(false);
            cg.alpha = 1f;
            onArrival?.Invoke();
            yield break;
        }

        elapsed = 0f;
        bool hasTriggeredArrival = false;

        while (elapsed < chaseDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / chaseDuration);
            float te = chaseCurve.Evaluate(t);

            Vector2 pos = QuadBezier(chaseStart, ctrl, endPos, te);

            float wobbleFade = 1f - Mathf.Pow(t, 2f);
            float wobbleOffset = Mathf.Sin(wobblePhase + t * wobbleFrequency * Mathf.PI * 2f)
                                 * wobbleAmount * wobbleFade;
            pos += perpDir * wobbleOffset;

            icon.anchoredPosition = pos;
            icon.localRotation = Quaternion.Euler(0f, 0f, spinDir * burstSpin * (1f - te) * 0.4f);
            icon.localScale = Vector3.one * Mathf.Lerp(1f, arrivalScale, Mathf.Pow(te, 2f));

            if (t >= arrivalBurstTriggerTime)
            {
                float fadeWindow = 1f - arrivalBurstTriggerTime;
                cg.alpha = fadeWindow > 0f ? Mathf.Lerp(1f, 0f, (t - arrivalBurstTriggerTime) / fadeWindow) : 0f;

                if (onArrival != null && !hasTriggeredArrival)
                {
                    onArrival();
                    hasTriggeredArrival = true;
                }
            }

            yield return null;
        }

        icon.gameObject.SetActive(false);
        cg.alpha = 1f;
    }

    private IEnumerator ArrivalBurstRoutine(RectTransform endRect, int burstCount, System.Action onComplete = null, Sprite customSprite = null)
    {
        if (burstCount <= 0 || arrivalBurstFadeDuration <= 0f)
        {
            onComplete?.Invoke();
            yield break;
        }

        Vector2 origin = GetRectCenter(endRect);

        for (int i = 0; i < burstCount; i++)
        {
            RectTransform icon = GetPooledIcon();
            StartCoroutine(ArrivalBurstIcon(icon, origin, arrivalBurstConeAngle, customSprite));
        }

        // Wait for the longest fade duration
        yield return new WaitForSeconds(arrivalBurstFadeDuration);
        onComplete?.Invoke();
    }

    private IEnumerator ArrivalBurstIcon(RectTransform icon, Vector2 origin, float coneAngle, Sprite customSprite)
    {
        icon.gameObject.SetActive(true);
        icon.anchoredPosition = origin;
        icon.localScale = Vector3.one * arrivalBurstStartScale;
        icon.localRotation = Quaternion.identity;

        // Store the original coin sprite so we can restore it after the burst
        Image img = icon.GetComponent<Image>();
        Sprite originalSprite = img != null ? img.sprite : null;

        // If a custom sprite is provided, apply it to the icon's Image for the burst only
        if (customSprite != null && img != null)
            img.sprite = customSprite;

        CanvasGroup cg = icon.GetComponent<CanvasGroup>();
        if (cg == null) cg = icon.gameObject.AddComponent<CanvasGroup>();
        cg.alpha = 1f;

        float clampedCone = Mathf.Clamp(coneAngle, 0f, 180f);
        float angle = (90f + Random.Range(-clampedCone, clampedCone)) * Mathf.Deg2Rad;
        float speed = arrivalBurstSpeed + Random.Range(-arrivalBurstRadiusVariance, arrivalBurstRadiusVariance);
        Vector2 velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;

        float spinDir = Random.value > 0.5f ? 1f : -1f;
        float spinSpeed = arrivalBurstSpinSpeed * spinDir * Random.Range(0.5f, 1.5f);

        float elapsed = 0f;
        Vector2 pos = origin;

        while (elapsed < arrivalBurstFadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / arrivalBurstFadeDuration);

            velocity.y -= arrivalBurstGravity * Time.deltaTime;
            pos += velocity * Time.deltaTime;
            icon.anchoredPosition = pos;

            icon.localScale = Vector3.one * Mathf.Lerp(arrivalBurstStartScale, arrivalBurstEndScale, t);
            icon.localRotation = Quaternion.Euler(0f, 0f, spinSpeed * elapsed);
            cg.alpha = Mathf.Lerp(1f, 0f, t);

            yield return null;
        }

        // Restore the original coin sprite before returning to the pool
        if (img != null && originalSprite != null)
            img.sprite = originalSprite;

        icon.gameObject.SetActive(false);
        cg.alpha = 1f;
        icon.localScale = Vector3.one;
    }
    #endregion

    #region Pool
    private RectTransform GetPooledIcon()
    {
        foreach (var c in pool)
            if (!c.gameObject.activeSelf)
                return c;

        RectTransform newIcon = Instantiate(currencyPrefab, GetSpawnParent());
        newIcon.gameObject.SetActive(false);
        pool.Add(newIcon);
        return newIcon;
    }

    private Transform GetSpawnParent()
    {
        if (targetCanvas == null) return transform;

        Transform layer = targetCanvas.transform.Find("CurrencyLayer");
        return layer != null ? layer : targetCanvas.transform;
    }
    #endregion

    #region Coordinate Helpers
    private Vector2 WorldToLocalInParent(RectTransform source)
    {
        Camera cam = targetCanvas != null && targetCanvas.renderMode == RenderMode.ScreenSpaceCamera
            ? targetCanvas.worldCamera
            : null;

        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(cam, source.position);

        RectTransform parent = GetSpawnParent() as RectTransform
                               ?? targetCanvas.GetComponent<RectTransform>();

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parent, screenPoint, cam, out Vector2 localPoint);
        return localPoint;
    }

    private Vector2 GetRectCenter(RectTransform source)
    {
        Transform parent = GetSpawnParent();
        return parent.InverseTransformPoint(source.TransformPoint(Vector3.zero));
    }

    private Vector2 RandomPointInRect(RectTransform source)
    {
        Rect r = source.rect;
        Vector2 localOffset = new Vector2(
            Random.Range(r.xMin, r.xMax),
            Random.Range(r.yMin, r.yMax));

        Vector3 worldPoint = source.TransformPoint(localOffset);
        Transform parent = GetSpawnParent();
        return parent.InverseTransformPoint(worldPoint);
    }

    private static Vector2 QuadBezier(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        float u = 1f - t;
        return u * u * p0 + 2f * u * t * p1 + t * t * p2;
    }
    #endregion
}