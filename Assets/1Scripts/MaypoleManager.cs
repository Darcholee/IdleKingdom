using UnityEngine;

public class MaypoleManager : MonoBehaviour
{

    [Header("Ribbon Shape")]
    [SerializeField] private float ribbonLength;
    [SerializeField] private int segmentCount;

    [Header("Breeze")]
    [SerializeField] private float maxSwayDistance;
    [SerializeField] private float swaySmoothing;

    [Header("Breeze Timing")]
    [SerializeField] private float minIdleTime;
    [SerializeField] private float maxIdleTime;
    [SerializeField] private float minBreezeDuration;
    [SerializeField] private float maxBreezeDuration;

    private LineRenderer lineRenderer;
    private float currentOffset = 0f;
    private float targetOffset = 0f;
    private float offsetVelocity = 0f;
    private float timer = 0f;
    private bool breezing = false;

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.positionCount = segmentCount;
        lineRenderer.useWorldSpace = true;
        ScheduleIdle();
    }

    private void Update()
    {
        timer -= Time.deltaTime;

        if (timer <= 0f)
        {
            if (breezing)
            {
                targetOffset = 0f;
                breezing = false;
                ScheduleIdle();
            }

            else
            {
                float breezeDuration = Random.Range(minBreezeDuration, maxBreezeDuration);
                float durationRatio = Mathf.InverseLerp(minBreezeDuration, maxBreezeDuration, breezeDuration);
                targetOffset = Random.Range(0.4f, 1f) * maxSwayDistance * Mathf.Lerp(0.2f, 1f, durationRatio);
                breezing = true;
                timer = breezeDuration;
            }
        }

        currentOffset = Mathf.SmoothDamp(currentOffset, targetOffset, ref offsetVelocity, swaySmoothing);
        DrawRibbon();
    }

    private void ScheduleIdle()
    {
        timer = Random.Range(minIdleTime, maxIdleTime);
    }

    private void DrawRibbon()
    {
        Vector3 anchor = transform.position;

        for (int i = 0; i < segmentCount; i++)
        {
            float t = (float)i / (segmentCount - 1);
            float bow = t * t;
            float x = anchor.x + currentOffset * bow;
            float y = anchor.y - t * ribbonLength;
            lineRenderer.SetPosition(i, new Vector3(x, y, anchor.z));
        }

        lineRenderer.SetPosition(0, anchor);
    }
}