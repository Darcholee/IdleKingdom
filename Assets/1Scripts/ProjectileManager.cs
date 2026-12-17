using UnityEngine;
using System.Collections;
using System;

public class ProjectileManager : MonoBehaviour
{
    #region Enums
    public enum TargetType
    {
        Enemy,
        Unit
    }
    #endregion

    #region Serialized Fields
    [Header("Target & Hit Detection")]
    [SerializeField] private TargetType targetTag = TargetType.Enemy;

    [Header("Initial Rotation")]
    [Range(-180f, 180f)]
    [SerializeField] private float startingZRotation = 0f;

    [Header("Flight Behavior")]
    [SerializeField] private float baseSpeed = 10f;
    [Range(0f, 1f)]
    [SerializeField] private float arcHeightFactor = 0.25f;
    [SerializeField] private bool useSmoothStep = true;
    [SerializeField] private AnimationCurve speedCurve = AnimationCurve.Linear(0, 1, 1, 1);

    [Header("Target Prediction")]
    [Range(0, 5)]
    [SerializeField] private int predictionIterations = 3;
    [SerializeField] private bool useTargetPrediction = true;

    [Header("Random Hit Point")]
    [SerializeField] private bool randomizeHitPoint = true;
    [Range(0f, 1f)]
    [SerializeField] private float hitPointVariance = 1f;

    // NEW: Hit behaviour – when true, projectile flies to the random point and triggers there
    [Header("Hit Behaviour")]
    [SerializeField] private bool alwaysUsePointHit = true;   // if false, falls back to trigger collision

    [Header("Hit Animation")]
    [SerializeField] private string defaultAnimationName = "Default";
    [SerializeField] private string hitAnimationName = "Hit";
    [SerializeField] private float freezeDuration = 0.5f;

    [Header("Audio")]
    [SerializeField] private AudioClip launchClip;
    [SerializeField] private AudioClip hitClip;
    #endregion

    #region Private Fields
    private Transform target;
    private Vector3 targetPoint;
    private int damage = 1;

    private Vector3 startPos;
    private float journeyLength;
    private float startTime;
    private Vector3 lastPos;
    private bool hasHit = false;
    private Vector3 stuckLocalPosition;
    private Quaternion stuckLocalRotation;

    private AudioSource audioSource;
    private Animator animator;
    private Rigidbody2D rb;
    private float hitAnimationLength = 0f;

    // Critical hit VFX — set externally via SetCriticalHitVFX()
    private GameObject criticalHitVFXPrefab = null;

    [Header("Projectile Crit VFX Spawn")]
    [Tooltip("Where the critical hit VFX spawns on impact. " +
             "If left empty, defaults to the projectile's position at impact.")]
    [SerializeField] private Transform projectileCritVFXSpawnPoint;

    public Action onHit;

    // NEW: flag to use point-based hit instead of trigger
    private bool usePointHit = false;
    #endregion

    #region Unity Lifecycle
    private void Start()
    {
        InitializeComponents();
    }

    private void Update()
    {
        if (target == null && !hasHit)
        {
            Destroy(gameObject);
            return;
        }

        if (hasHit)
        {
            HandlePostHit();
            return;
        }

        UpdateFlight();
    }
    #endregion

    #region Initialization
    private void InitializeComponents()
    {
        audioSource = GetComponent<AudioSource>();
        animator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();
        transform.rotation = Quaternion.Euler(0, 0, startingZRotation);

        if (animator != null)
            animator.Play(defaultAnimationName, 0, 0f);
    }
    #endregion

    #region Public Methods
    public void SetTarget(Transform newTarget, int projectileDamage)
    {
        EnsureComponentsExist();
        target = newTarget;
        damage = projectileDamage;

        startPos = transform.position;

        if (useTargetPrediction)
        {
            SetupPredictedTarget();
        }
        else
        {
            SetupDirectTarget();
        }

        InitializeFlightParameters();
        PlayLaunchSound();

        // Determine if we should use point-based hit
        usePointHit = randomizeHitPoint || alwaysUsePointHit;
    }

    /// <summary>
    /// Called by UnitManager when this projectile carries a critical hit.
    /// Stores the VFX prefab so it can be spawned on impact.
    /// </summary>
    public void SetCriticalHitVFX(GameObject vfxPrefab)
    {
        criticalHitVFXPrefab = vfxPrefab;
    }
    #endregion

    #region Target Setup
    private void SetupDirectTarget()
    {
        targetPoint = target.position;

        if (randomizeHitPoint)
        {
            targetPoint = GetRandomizedHitPoint();
        }
    }

    private Vector3 GetRandomizedHitPoint()
    {
        BoxCollider2D box = target.GetComponent<BoxCollider2D>();
        if (box != null)
        {
            return GetRandomPointInBox(box);
        }

        CircleCollider2D circle = target.GetComponent<CircleCollider2D>();
        if (circle != null)
        {
            return GetRandomPointInCircle(circle);
        }

        return target.position;
    }

    private Vector3 GetRandomPointInBox(BoxCollider2D box)
    {
        Vector3 center = box.transform.TransformPoint(box.offset);

        float minX = center.x - (box.size.x * box.transform.localScale.x * 0.5f);
        float maxX = center.x + (box.size.x * box.transform.localScale.x * 0.5f);
        float minY = center.y - (box.size.y * box.transform.localScale.y * 0.5f);
        float maxY = center.y + (box.size.y * box.transform.localScale.y * 0.5f);

        float width = (maxX - minX) * hitPointVariance;
        float height = (maxY - minY) * hitPointVariance;

        float randX = UnityEngine.Random.Range(center.x - width * 0.5f, center.x + width * 0.5f);
        float randY = UnityEngine.Random.Range(center.y - height * 0.5f, center.y + height * 0.5f);

        return new Vector3(randX, randY, center.z);
    }

    private Vector3 GetRandomPointInCircle(CircleCollider2D circle)
    {
        Vector2 randomDir = UnityEngine.Random.insideUnitCircle * circle.radius * hitPointVariance;
        Vector3 localHit = new Vector3(randomDir.x, randomDir.y, 0);
        return circle.transform.TransformPoint(localHit);
    }

    private void SetupPredictedTarget()
    {
        // Always predict where the target will be first, regardless of randomization.
        Vector3 predictedCenter = PredictTargetCenter(target.position);

        if (randomizeHitPoint)
        {
            // Randomize around the target's current collider, then shift that random
            // point by the same lead offset so it lands where the target will be.
            Vector3 leadOffset = predictedCenter - target.position;
            targetPoint = GetRandomizedHitPoint() + leadOffset;
        }
        else
        {
            targetPoint = predictedCenter;
        }
    }

    private Vector3 PredictTargetCenter(Vector3 currentCenter)
    {
        Rigidbody2D targetRb = target.GetComponent<Rigidbody2D>();
        Vector2 targetVelocity = (targetRb != null) ? targetRb.linearVelocity : Vector2.zero;

        Vector3 predictedCenter = currentCenter;
        for (int i = 0; i < predictionIterations; i++)
        {
            float dist = Vector3.Distance(startPos, predictedCenter);
            float time = dist / baseSpeed;
            predictedCenter = currentCenter + (Vector3)targetVelocity * time;
        }

        return predictedCenter;
    }
    #endregion

    #region Flight Management
    private void InitializeFlightParameters()
    {
        startPos = transform.position;
        startTime = Time.time;
        journeyLength = Vector3.Distance(startPos, targetPoint);
        lastPos = startPos;
    }

    private void UpdateFlight()
    {
        if (target == null && !hasHit)
        {
            Destroy(gameObject);
            return;
        }

        float elapsed = Time.time - startTime;

        if (journeyLength <= 0.001f)
        {
            HandleHit(null);
            return;
        }

        float normalizedTime = Mathf.Clamp01(elapsed * baseSpeed / journeyLength);
        float speedMultiplier = speedCurve.Evaluate(normalizedTime);
        float distanceCovered = elapsed * baseSpeed * speedMultiplier;
        float fracJourney = Mathf.Clamp01(distanceCovered / journeyLength);

        if (useSmoothStep)
            fracJourney = Mathf.SmoothStep(0f, 1f, fracJourney);

        Vector3 currentPosition = CalculateProjectilePosition(fracJourney);
        transform.position = currentPosition;
        UpdateRotation(currentPosition);
        lastPos = currentPosition;

        // NEW: If using point-based hit and we've reached the target point, trigger the hit
        if (usePointHit && fracJourney >= 1f)
        {
            HandlePointHit();
        }
    }

    private Vector3 CalculateProjectilePosition(float fraction)
    {
        Vector3 straightLine = Vector3.Lerp(startPos, targetPoint, fraction);
        float dynamicHeight = journeyLength * arcHeightFactor;
        straightLine.y += 4 * dynamicHeight * fraction * (1 - fraction);
        return straightLine;
    }

    private void UpdateRotation(Vector3 currentPosition)
    {
        Vector3 velocity = (currentPosition - lastPos).normalized;
        if (velocity.sqrMagnitude > 0.0001f)
        {
            float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0, 0, angle);
        }
    }
    #endregion

    #region Hit Handling
    // NEW: Handle point-based hit (arrived at target point)
    private void HandlePointHit()
    {
        if (hasHit) return;
        hasHit = true;

        // Disable collider to avoid extra triggers
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        // Capture the final position (the target point)
        CaptureHitState();

        // Apply damage to the target
        ApplyDamage();

        // Spawn critical VFX if needed
        SpawnCritVFXIfNeeded();

        // Invoke callbacks
        InvokeHitCallback();

        // Play sounds
        PlayHitSound();

        // Start the hit animation sequence (freeze, then destroy)
        StartHitAnimationSequence();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit) return;

        // If we're using point‑based hit and this is the target, ignore the trigger
        if (usePointHit && ShouldHitTarget(other))
            return;

        // Otherwise, handle normal trigger hit (for other enemies or when not using point hit)
        if (ShouldHitTarget(other) || target == null)
        {
            HandleHit(other);
        }
    }

    private bool ShouldHitTarget(Collider2D other)
    {
        if (target != null)
        {
            return other.transform == target || other.transform.IsChildOf(target);
        }
        else
        {
            string tagToCheck = targetTag == TargetType.Enemy ? "Enemy" : "Unit";
            return other.CompareTag(tagToCheck);
        }
    }

    private void HandleHit(Collider2D other)
    {
        if (hasHit) return;
        hasHit = true;

        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        CaptureHitState();
        StickToTarget(other);
        ApplyDamage();
        SpawnCritVFXIfNeeded();
        InvokeHitCallback();
        PlayHitSound();
        StartHitAnimationSequence();
    }

    private void SpawnCritVFXIfNeeded()
    {
        if (criticalHitVFXPrefab == null) return;

        Vector3 spawnPos = projectileCritVFXSpawnPoint != null
            ? projectileCritVFXSpawnPoint.position
            : transform.position;

        Instantiate(criticalHitVFXPrefab, spawnPos, Quaternion.identity);
    }

    private void CaptureHitState()
    {
        Vector3 hitWorldPos = transform.position;
        Quaternion hitWorldRot = transform.rotation;
        transform.SetParent(target, true);
        transform.position = hitWorldPos;
        transform.rotation = hitWorldRot;
        stuckLocalPosition = transform.localPosition;
        stuckLocalRotation = transform.localRotation;
    }

    private void StickToTarget(Collider2D other)
    {
        Transform targetTransform = other.attachedRigidbody != null
            ? other.attachedRigidbody.transform
            : other.transform;

        target = targetTransform;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.gravityScale = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    private void ApplyDamage()
    {
        if (targetTag == TargetType.Enemy)
        {
            ApplyDamageToEnemy();
        }
        else
        {
            ApplyDamageToUnit();
        }
    }

    private void ApplyDamageToEnemy()
    {
        EnemyManager enemy = target.GetComponent<EnemyManager>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage);
        }
    }

    private void ApplyDamageToUnit()
    {
        UnitManager unit = target.GetComponentInParent<UnitManager>();
        if (unit != null && !unit.isDead)
        {
            unit.TakeDamage(damage);
        }
    }

    private void InvokeHitCallback()
    {
        onHit?.Invoke();
    }

    private void PlayHitSound()
    {
        if (audioSource != null && hitClip != null)
            audioSource.PlayOneShot(hitClip);
    }

    private void StartHitAnimationSequence()
    {
        if (animator != null)
        {
            animator.Play(hitAnimationName, 0, 0f);
            hitAnimationLength = GetAnimationClipLength(hitAnimationName);
        }
        else
        {
            hitAnimationLength = 0f; // no animation
        }
        StartCoroutine(PlayHitAnimationSequence());
    }

    private float GetAnimationClipLength(string clipName)
    {
        // Look up by name first: right after Play(), the Animator hasn't evaluated
        // yet, so GetCurrentAnimatorClipInfo would still report the previous clip.
        RuntimeAnimatorController ac = animator.runtimeAnimatorController;
        if (ac != null)
        {
            foreach (AnimationClip clip in ac.animationClips)
            {
                if (clip.name == clipName)
                {
                    return clip.length;
                }
            }
        }

        AnimatorClipInfo[] clipInfo = animator.GetCurrentAnimatorClipInfo(0);
        if (clipInfo.Length > 0)
        {
            return clipInfo[0].clip.length;
        }

        return 1f;
    }
    #endregion

    #region Post-Hit Handling
    private void HandlePostHit()
    {
        transform.localPosition = stuckLocalPosition;
        transform.localRotation = stuckLocalRotation;
    }
    #endregion

    #region Animation Sequence
    private IEnumerator PlayHitAnimationSequence()
    {
        yield return StartCoroutine(PlayHitAnimation());
        yield return StartCoroutine(FreezeAfterHit());
        Destroy(gameObject);
    }

    private IEnumerator PlayHitAnimation()
    {
        float elapsed = 0f;
        while (elapsed < hitAnimationLength)
        {
            if (target == null)
            {
                Destroy(gameObject);
                yield break;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (animator != null)
            animator.speed = 0f;
    }

    private IEnumerator FreezeAfterHit()
    {
        float elapsed = 0f;
        while (elapsed < freezeDuration)
        {
            if (target == null)
            {
                Destroy(gameObject);
                yield break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    #endregion

    #region Utility Methods
    private void EnsureComponentsExist()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (animator == null) animator = GetComponent<Animator>();
        if (rb == null) rb = GetComponent<Rigidbody2D>();
    }

    private void PlayLaunchSound()
    {
        if (audioSource != null && launchClip != null)
            audioSource.PlayOneShot(launchClip);
    }
    #endregion
}