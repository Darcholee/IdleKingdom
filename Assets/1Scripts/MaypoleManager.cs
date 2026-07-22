using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class StringSway : MonoBehaviour
{
    [Header("Ribbon Shape")]
    [SerializeField] private float ribbonLength = 3f;

    [SerializeField, Range(4, 40)] private int segmentCount = 16;


    [Header("Breeze")]
    [SerializeField] private float maxSwayDistance = 0.6f;
    [SerializeField] private float swaySmoothing = 1.5f;

    [Header("Breeze Timing")]
    [SerializeField] private float minIdleTime = 2f;
    [SerializeField] private float maxIdleTime = 7f;
    [SerializeField] private float minBreezeDuration = 0.8f;
    [SerializeField] private float maxBreezeDuration = 2.5f;

    private LineRenderer lr;
    private float currentOffset = 0f;
    private float targetOffset = 0f;
    private float offsetVelocity = 0f;
    private float timer = 0f;
    private bool breezing = false;

    private void Awake()
    {
        lr = GetComponent<LineRenderer>();
        lr.positionCount = segmentCount;
        lr.useWorldSpace = true;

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

            lr.SetPosition(i, new Vector3(x, y, anchor.z));
        }

        lr.SetPosition(0, anchor);
    }
}