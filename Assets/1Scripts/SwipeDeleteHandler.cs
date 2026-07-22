using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections;

public class SwipeDeleteHandler : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler,
    IInitializePotentialDragHandler
{
    [Header("Auto Repeat")]
    [SerializeField] private float autoRepeatInitialDelay = 0.4f;
    [SerializeField] private float autoRepeatSubsequentDelay = 0.15f;

    [Header("Auto Scroll")]
    [SerializeField] private float scrollSmoothTime = 0.1f;
    private Coroutine scrollCoroutine;
    private float targetFingerY;

    private ChoreButtonManager manager;
    private ScrollRect scrollRect;
    private Button button;

    private enum GestureState { Idle, Holding, Ready, Swiping, Scrolling, Reordering }
    private GestureState state = GestureState.Idle;

    private Vector2 pointerDownPos;
    private float pointerDownTime;
    private Vector2 dragStartPos;
    private bool scrollPassedBegin;
    private float lastFingerY;
    private Vector2 lastFingerPosDuringReorder;

    private float smoothedVelocity;
    private float lastDragX;
    private float lastDragTime;

    private float reorderBaseY;

    private Coroutine holdCoroutine;
    private bool dragOccurred = false;

    private const float DirectionLockThreshold = 14f;
    private const float HoldWanderLimit = 10f;
    private const float VelocityEmaAlpha = 0.25f;
    private Coroutine autoRepeatCoroutine;
    private int autoRepeatDirection = 0;  // 0 = none, 1 = down, -1 = up

    public void Initialize(ChoreButtonManager m, ScrollRect sr, Button b)
    {
        manager = m;
        scrollRect = sr;
        button = b;

        // Subscribe to reorder swap complete event to reset baseline
        if (manager != null)
        {
            manager.OnReorderSwapComplete += OnReorderSwapCompleteHandler;
        }
    }

    private void OnReorderSwapCompleteHandler(Vector3 screenPosBefore)
    {
        if (manager == null || scrollRect == null || scrollRect.viewport == null || scrollRect.content == null)
            return;

        RectTransform containerRect = manager.ContainerRect;
        Canvas canvas = containerRect.GetComponentInParent<Canvas>();
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? canvas.worldCamera : null;

        Vector3 screenPosAfter = RectTransformUtility.WorldToScreenPoint(cam,
            containerRect.TransformPoint(containerRect.rect.center));

        float deltaY = screenPosAfter.y - screenPosBefore.y;
        float scaleFactor = (canvas != null && canvas.scaleFactor > 0f) ? canvas.scaleFactor : 1f;
        float scrollableScreenH = (scrollRect.content.rect.height - scrollRect.viewport.rect.height) * scaleFactor;
        if (scrollableScreenH > 0f)
        {
            float normalizedDelta = deltaY / scrollableScreenH;
            scrollRect.verticalNormalizedPosition = Mathf.Clamp01(scrollRect.verticalNormalizedPosition + normalizedDelta);
        }
    }

    public void OnPointerDown(PointerEventData e)
    {
        StopAutoRepeat();
        if (manager != null && manager.IsAnimating) return;

        pointerDownPos = e.position;
        pointerDownTime = Time.time;
        smoothedVelocity = 0f;
        dragOccurred = false;

        manager?.OnButtonPointerDown(e);
        scrollRect?.OnInitializePotentialDrag(e);

        state = GestureState.Holding;
        holdCoroutine = StartCoroutine(HoldCountdown());
    }

    public void OnPointerUp(PointerEventData e)
    {
        StopAutoRepeat();   // <-- add this line

        if (state == GestureState.Holding || state == GestureState.Ready)
        {
            CancelHold();
            manager?.OnButtonPointerUp(e);
            manager?.RestoreButtonInteractable();
        }
        else if (state == GestureState.Reordering)
        {
            manager?.CancelReorder();
            manager?.RestoreButtonInteractable();
        }

        if (dragOccurred)
        {
            manager?.SuppressNextClick();
            dragOccurred = false;
        }
    }

    public void OnInitializePotentialDrag(PointerEventData e)
    {
        scrollRect?.OnInitializePotentialDrag(e);
    }

    public void OnBeginDrag(PointerEventData e)
    {
        dragOccurred = true;
        manager?.OnButtonPointerUp(e);
        scrollPassedBegin = false;
    }

    public void OnDrag(PointerEventData e)
    {
        if (manager != null && manager.IsAnimating) return;

        switch (state)
        {
            case GestureState.Holding:
                if (Vector2.Distance(e.position, pointerDownPos) > HoldWanderLimit)
                {
                    CancelHold();
                    BeginScroll(e);
                }
                break;

            case GestureState.Ready:
                Vector2 totalDelta = e.position - pointerDownPos;
                if (totalDelta.magnitude < DirectionLockThreshold) break;

                if (Mathf.Abs(totalDelta.y) > Mathf.Abs(totalDelta.x))
                {
                    dragStartPos = e.position;
                    // reorderBaseY intentionally NOT set here — it was recorded at hold completion
                    manager?.BeginReorderHold(pointerDownPos);
                    state = GestureState.Reordering;
                }
                else if (totalDelta.x > 0f)
                {
                    dragStartPos = e.position;
                    lastDragX = e.position.x;
                    lastDragTime = Time.time;
                    manager?.BeginSwipe();
                    state = GestureState.Swiping;
                }
                else
                {
                    BeginScroll(e);
                }
                break;

            case GestureState.Swiping:
                float fingerDelta = e.position.x - dragStartPos.x;
                manager?.UpdateSwipe(fingerDelta);
                UpdateSmoothedVelocity(e.position.x);
                manager?.SetReleaseVelocity(smoothedVelocity);
                break;

            case GestureState.Reordering:
                float deltaFromBase = e.position.y - reorderBaseY;
                lastFingerY = e.position.y;
                targetFingerY = e.position.y;
                lastFingerPosDuringReorder = e.position;   // <-- add this line
                manager?.UpdateReorderPosition(deltaFromBase);
                if (autoRepeatDirection != 0)
                {
                    UpdateAutoScrollDuringReorder(e.position.y);
                }


                if (Mathf.Abs(deltaFromBase) >= (manager != null ? manager.ReorderThreshold : 50f))
                {
                    int direction = deltaFromBase > 0f ? -1 : 1;
                    if (autoRepeatDirection != direction)
                    {
                        StopAutoRepeat();
                        autoRepeatDirection = direction;
                        autoRepeatCoroutine = StartCoroutine(AutoRepeatCoroutine(direction));
                    }
                    reorderBaseY = e.position.y;
                }
                break;

            case GestureState.Scrolling:
                scrollRect?.OnDrag(e);
                break;
        }
    }

    public void OnEndDrag(PointerEventData e)
    {
        StopAutoRepeat();
        switch (state)
        {
            case GestureState.Swiping:
                float offset = manager != null ? manager.SwipeOffset : 0f;
                float threshold = manager != null ? manager.DeleteThreshold : 160f;
                if (offset >= threshold)
                {
                    manager?.CommitDelete();
                    state = GestureState.Idle;
                    return;
                }
                else
                {
                    manager?.CancelSwipe();
                }
                break;

            case GestureState.Scrolling:
                if (scrollPassedBegin) scrollRect?.OnEndDrag(e);
                break;

            case GestureState.Reordering:
                manager?.CancelReorder();
                break;
        }

        manager?.RestoreButtonInteractable();
        state = GestureState.Idle;
    }

    private void BeginScroll(PointerEventData e)
    {
        state = GestureState.Scrolling;
        scrollRect?.OnBeginDrag(e);
        scrollPassedBegin = true;
    }

    private void CancelHold()
    {
        if (holdCoroutine != null)
        {
            StopCoroutine(holdCoroutine);
            holdCoroutine = null;
        }
        transform.localScale = Vector3.one;
        state = GestureState.Idle;
    }

    private void StopAutoRepeat()
    {
        if (autoRepeatCoroutine != null)
        {
            StopCoroutine(autoRepeatCoroutine);
            autoRepeatCoroutine = null;
        }
        autoRepeatDirection = 0;
    }

    private Vector3 GetButtonScreenPosition()
    {
        if (manager == null || manager.ContainerRect == null)
            return Vector3.zero;

        // Measure the container (prefab root), not the child button.
        // The child button has a visual drag offset applied during reordering
        // which would corrupt the before/after delta used for scroll compensation.
        RectTransform containerRect = manager.ContainerRect;
        Canvas canvas = containerRect.GetComponentInParent<Canvas>();
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? canvas.worldCamera
            : null;

        Vector3 worldPos = containerRect.TransformPoint(containerRect.rect.center);
        return RectTransformUtility.WorldToScreenPoint(cam, worldPos);
    }

    private IEnumerator ScrollToTargetY(float targetScreenY)
    {
        if (scrollRect == null || scrollRect.viewport == null || manager?.ButtonRect == null)
            yield break;

        RectTransform viewport = scrollRect.viewport;
        float viewportHeight = viewport.rect.height;
        if (viewportHeight <= 0f) yield break;

        // Get button's screen position
        Vector3 buttonWorldPos = manager.ButtonRect.TransformPoint(manager.ButtonRect.rect.center);
        Canvas canvas = viewport.GetComponentInParent<Canvas>();
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
        Vector3 buttonScreenPos = RectTransformUtility.WorldToScreenPoint(cam, buttonWorldPos);
        float deltaY = targetScreenY - buttonScreenPos.y;

        float normalizedDelta = deltaY / viewportHeight;
        float startNorm = scrollRect.verticalNormalizedPosition;
        float targetNorm = Mathf.Clamp01(startNorm + normalizedDelta);

        float elapsed = 0f;
        while (elapsed < scrollSmoothTime)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / scrollSmoothTime);
            scrollRect.verticalNormalizedPosition = Mathf.Lerp(startNorm, targetNorm, t);
            yield return null;
        }
        scrollRect.verticalNormalizedPosition = targetNorm;
        scrollCoroutine = null;
    }

    // Add this method inside SwipeDeleteHandler class

    private void UpdateAutoScrollDuringReorder(float fingerScreenY)
    {
        if (scrollRect == null || scrollRect.viewport == null || manager == null || manager.ButtonRect == null)
            return;

        RectTransform viewport = scrollRect.viewport;
        Canvas canvas = viewport.GetComponentInParent<Canvas>();
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;

        // Get viewport screen corners
        Vector3[] corners = new Vector3[4];
        viewport.GetWorldCorners(corners);
        Vector2 topEdge = RectTransformUtility.WorldToScreenPoint(cam, corners[1]);
        Vector2 bottomEdge = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);

        float edgeThreshold = 80f;      // pixels from edge to start scrolling
        float maxScrollSpeed = 0.6f;    // normalized scroll units per second

        if (fingerScreenY > topEdge.y - edgeThreshold)
        {
            // Near top edge → scroll up (move content down, increase normalized position)
            float distance = fingerScreenY - (topEdge.y - edgeThreshold);
            float t = Mathf.Clamp01(distance / edgeThreshold);
            float scrollDelta = t * maxScrollSpeed * Time.deltaTime;
            scrollRect.verticalNormalizedPosition += scrollDelta;
        }
        else if (fingerScreenY < bottomEdge.y + edgeThreshold)
        {
            // Near bottom edge → scroll down (decrease normalized position)
            float distance = (bottomEdge.y + edgeThreshold) - fingerScreenY;
            float t = Mathf.Clamp01(distance / edgeThreshold);
            float scrollDelta = t * maxScrollSpeed * Time.deltaTime;
            scrollRect.verticalNormalizedPosition -= scrollDelta;
        }

        scrollRect.verticalNormalizedPosition = Mathf.Clamp01(scrollRect.verticalNormalizedPosition);
    }

    private IEnumerator AutoRepeatCoroutine(int direction)
    {
        // Initial delay before first auto‑move
        yield return new WaitForSeconds(autoRepeatInitialDelay);

        while (true)
        {
            // Record button screen position before the move
            Vector3 screenPosBefore = GetButtonScreenPosition();

            bool moved = false;
            bool completed = false;

            manager?.RequestMove(direction, success =>
            {
                moved = success;
                completed = true;
            });

            // Wait for the move to complete
            while (!completed) yield return null;

            if (!moved)
            {
                StopAutoRepeat();
                yield break;
            }

            // After the move, adjust scroll so the button stays at the same screen Y
            Vector3 screenPosAfter = GetButtonScreenPosition();
            float deltaY = screenPosAfter.y - screenPosBefore.y;

            if (Mathf.Abs(deltaY) > 0.01f && scrollRect != null && scrollRect.viewport != null && scrollRect.content != null)
            {
                Canvas canvas = scrollRect.GetComponentInParent<Canvas>();
                float scaleFactor = (canvas != null && canvas.scaleFactor > 0f) ? canvas.scaleFactor : 1f;
                float scrollableScreenH = (scrollRect.content.rect.height - scrollRect.viewport.rect.height) * scaleFactor;
                if (scrollableScreenH > 0f)
                {
                    float normalizedDelta = deltaY / scrollableScreenH;
                    scrollRect.verticalNormalizedPosition = Mathf.Clamp01(scrollRect.verticalNormalizedPosition + normalizedDelta);
                }
            }

            // Wait before the next auto‑move (shorter delay)
            yield return new WaitForSeconds(autoRepeatSubsequentDelay);
        }
    }

    private IEnumerator HoldCountdown()
    {
        float holdDur = manager != null ? manager.HoldDuration : 0.25f;
        yield return new WaitForSeconds(holdDur);

        if (state != GestureState.Holding) yield break;

        int durationMs = manager != null ? manager.VibrationDurationMs : 50;
        int amplitude = manager != null ? manager.VibrationAmplitude : 128;

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            using var versionClass = new AndroidJavaClass("android.os.Build$VERSION");
            int sdkInt = versionClass.GetStatic<int>("SDK_INT");

            AndroidJavaObject vibrator;
            if (sdkInt >= 31)
            {
                using var vibratorManager = activity.Call<AndroidJavaObject>("getSystemService", "vibrator_manager");
                if (vibratorManager == null)
                {
                    Debug.LogWarning("[SwipeDeleteHandler] VibratorManager null – check VIBRATE permission.");
                    yield break;
                }
                vibrator = vibratorManager.Call<AndroidJavaObject>("getDefaultVibrator");
            }
            else
            {
                vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }

            if (vibrator == null) yield break;

            using (vibrator)
            {
                if (sdkInt >= 26)
                {
                    using var vibEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
                    using var effect = vibEffectClass.CallStatic<AndroidJavaObject>("createOneShot", (long)durationMs, amplitude);
                    vibrator.Call("vibrate", effect);
                }
                else
                {
                    vibrator.Call("vibrate", (long)durationMs);
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[SwipeDeleteHandler] Vibration failed: {ex.Message}");
        }
#elif UNITY_IOS && !UNITY_EDITOR
        Handheld.Vibrate();
#endif

        manager?.NotifyHoldComplete();

        float peak = manager != null ? manager.PulsePeakScale : 1.06f;
        float halfDur = manager != null ? manager.PulseHalfDuration : 0.07f;
        manager?.PulseAll(peak, halfDur);

        yield return new WaitForSeconds(halfDur * 2f);

        if (state == GestureState.Holding)
        {
            reorderBaseY = pointerDownPos.y; // capture finger Y at hold completion
            state = GestureState.Ready;
        }

        holdCoroutine = null;
    }

    private void UpdateSmoothedVelocity(float currentX)
    {
        float dt = Time.time - lastDragTime;
        if (dt > 0.001f)
        {
            float instant = Mathf.Abs(currentX - lastDragX) / dt;
            smoothedVelocity = Mathf.Lerp(smoothedVelocity, instant, VelocityEmaAlpha);
        }
        lastDragX = currentX;
        lastDragTime = Time.time;
    }

    private void OnDestroy()
    {
        StopAutoRepeat();
        if (manager != null)
            manager.OnReorderSwapComplete -= OnReorderSwapCompleteHandler;
    }
}