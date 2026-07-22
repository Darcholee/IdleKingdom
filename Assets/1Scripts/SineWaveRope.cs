using System.Collections;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class SineWaveRope : MonoBehaviour
{
    [Header("Rope Shape")]
    public Transform startPoint;
    public Transform endPoint;
    public int segments = 20;

    [Header("Sag Settings")]
    public float sagAmount = 0.5f;

    [Header("Wind Wave Settings")]
    public float waveAmplitude = 0.2f;
    public float waveLength = 2f;
    public float waveSpeed = 2f;

    [Header("Wind Gust Timing")]
    public float minGustDelay = 2f;
    public float maxGustDelay = 5f;
    public float gustFadeTime = 0.5f;

    [Header("Sprites Along Rope")]
    public GameObject segmentSpritePrefab;

    [Header("Flag Animation")]
    public float flagStaggerDelay = 0.1f;
    public Color[] flagColours = new Color[] { Color.red, Color.blue, Color.green, Color.yellow };

    private Transform[] segmentSprites;
    private Animator[] segmentAnimators;

    private LineRenderer lr;
    private float waveTimer = 0f;
    private float waveActiveTime = 0f;
    private bool waveActive = false;
    private bool wasWaveActive = false;
    private float gustProgress = 0f;
    private Coroutine gustAnimCoroutine;

    private float waveTravel = 0f;

    void Awake()
    {
        lr = GetComponent<LineRenderer>();
    }

    void Start()
    {
        ScheduleNextGust();
        segmentSprites = new Transform[segments];
        segmentAnimators = new Animator[segments];
        for (int i = 1; i < segments - 1; i++)
        {
            GameObject g = Instantiate(segmentSpritePrefab, transform);
            segmentSprites[i] = g.transform;

            SpriteRenderer sr = g.GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                if (flagColours != null && flagColours.Length > 0)
                    sr.color = flagColours[Random.Range(0, flagColours.Length)];

                sr.sortingLayerID = lr.sortingLayerID;
                sr.sortingOrder = lr.sortingOrder;
            }

            Animator anim = g.GetComponentInChildren<Animator>();
            segmentAnimators[i] = anim;
            if (anim != null)
            {
                anim.speed = 0f;
            }
        }
    }

    void Update()
    {
        UpdateWindGust();
        DrawRope();
    }

    void ScheduleNextGust()
    {
        waveTimer = Random.Range(minGustDelay, maxGustDelay);
        waveActive = false;
    }

    void UpdateWindGust()
    {
        if (!waveActive)
        {
            waveTimer -= Time.deltaTime;
            if (waveTimer <= 0f)
            {
                waveActive = true;
                waveActiveTime = 0f;
                waveTravel = 0f;
            }
        }
        else
        {
            waveActiveTime += Time.deltaTime;
            waveTravel += Time.deltaTime;

            if (waveActiveTime > 1.5f)
            {
                waveActive = false;
                ScheduleNextGust();
            }
        }

        float target = waveActive ? 1f : 0f;
        gustProgress = Mathf.MoveTowards(gustProgress, target, Time.deltaTime / gustFadeTime);

        if (waveActive && !wasWaveActive)
        {
            if (gustAnimCoroutine != null)
                StopCoroutine(gustAnimCoroutine);
            gustAnimCoroutine = StartCoroutine(PlayFlagAnimationsSequentially());
        }
        wasWaveActive = waveActive;
    }

    IEnumerator PlayFlagAnimationsSequentially()
    {
        for (int i = 1; i < segments - 1; i++)
        {
            Animator anim = segmentAnimators[i];
            if (anim == null) continue;

            float clipLength = anim.GetCurrentAnimatorStateInfo(0).length;

            anim.Play(anim.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, 0f);
            anim.speed = 1f;

            StartCoroutine(ResetAnimatorAfterPlay(anim, clipLength));

            yield return new WaitForSeconds(flagStaggerDelay);
        }
    }

    IEnumerator ResetAnimatorAfterPlay(Animator anim, float clipLength)
    {
        yield return new WaitForSeconds(clipLength);
        if (anim != null)
        {
            anim.Play(anim.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, 0f);
            anim.speed = 0f;
        }
    }

    void DrawRope()
    {
        if (segments < 2)
            segments = 2;

        lr.positionCount = segments;

        Vector3 start = startPoint.position;
        Vector3 end = endPoint.position;

        Vector3 dir = (end - start).normalized;
        Vector3 perp = new Vector3(-dir.y, dir.x, 0);

        for (int i = 0; i < segments; i++)
        {
            float t = i / (float)(segments - 1);
            Vector3 pos = Vector3.Lerp(start, end, t);

            float falloff = Mathf.Sin(t * Mathf.PI);

            float sag = falloff * sagAmount;

            float wave = 0f;
            if (gustProgress > 0f)
            {
                float travelingPhase = (t * waveLength) - (waveTravel * waveSpeed);
                wave = Mathf.Sin(travelingPhase) * waveAmplitude * falloff * gustProgress;
            }

            pos += perp * (sag + wave);

            lr.SetPosition(i, pos);
        }

        for (int i = 1; i < segments - 1; i++)
        {
            Vector3 pos = lr.GetPosition(i);
            segmentSprites[i].position = pos;

            Vector3 next = lr.GetPosition(i + 1);
            Vector3 dirToNext = (next - pos).normalized;

            float angle = Mathf.Atan2(dirToNext.y, dirToNext.x) * Mathf.Rad2Deg;
            segmentSprites[i].rotation = Quaternion.Euler(0, 0, angle);
        }
    }
}