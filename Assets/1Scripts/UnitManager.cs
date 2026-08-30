using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UnitManager : MonoBehaviour
{
    #region Enums
    public enum UnitType { Archer, Knight, Mage, Spearer }
    public enum CombatType { Melee, Ranged }
    #endregion

    #region Static Fields
    public static List<UnitManager> AllUnits = new List<UnitManager>();
    #endregion

    #region Serialized Fields
    [Header("Unit Configuration")]
    [SerializeField] private UnitType unitType = UnitType.Knight;
    [SerializeField] private CombatType combatType = CombatType.Melee;

    [Header("Health Settings")]
    [SerializeField] private int maxHealth = 10;
    [SerializeField] private float fadeDuration = 1f;

    [Header("Movement & Detection")]
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private float attackRange = 2f;
    [Range(0f, 100f)][SerializeField] private float attackRangeVariationPercent = 10f;
    [SerializeField] private string enemyTargetPointName = "EnemySpawnPoint";

    [Header("Attack Range Offsets")]
    [SerializeField] private Vector2 meleeRangeOffset = Vector2.zero;
    [SerializeField] private Vector2 rangedRangeOffset = Vector2.zero;

    [Header("Path Correction Settings")]
    [SerializeField] private float checkDistanceInterval = 1f;
    [SerializeField] private float yAxisThreshold = 0.5f;

    [Header("Critical Hit Settings")]
    [Range(0f, 100f)]
    [SerializeField] private float criticalHitChance = 20f;
    [SerializeField] private float criticalHitMultiplier = 2f;
    [SerializeField] private GameObject criticalHitVFXPrefab;

    [Header("Melee VFX Spawn")]
    [Tooltip("Where the critical hit VFX spawns for melee attacks. " +
             "If left empty, defaults to this unit's position.")]
    [SerializeField] private Transform meleeCritVFXSpawnPoint;

    [Header("Melee Combat Settings")]
    [SerializeField] private int damagePerAttack = 1;
    [SerializeField] private AudioClip attackSound;

    [Header("Ranged Combat Settings")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform projectileSpawnPoint;
    [SerializeField] private int projectileDamage = 1;
    [SerializeField] private float minHold = 0.3f;
    [SerializeField] private float maxHold = 0.8f;

    [Header("Animation State Names")]
    [SerializeField] private string walkStateName = "Walk";
    [SerializeField] private string attackStateName = "Attack";
    [SerializeField] private string dieStateName = "Die";
    [SerializeField] private string celebrateStateName = "Celebrate";
    [SerializeField] private string hitStateName = "Hit";
    #endregion

    #region Public Fields
    public bool isDead = false;
    #endregion

    #region Private Fields
    private int currentHealth;
    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private AudioSource audioSource;

    private bool battleStarted = false;
    private Transform currentTarget;
    private Transform trackedEnemy; // nearest live enemy, used for steering before it's in attack range
    private Transform enemyTargetPoint;
    private float actualAttackRange;
    private string currentAnimationState = "";
    private Vector2 movementDirection = Vector2.right;

    private float distanceTraveled = 0f;
    private Vector3 lastPathCheckPosition;
    private bool hasDetectedEnemy = false;

    private bool isPlayingHitAnimation = false;

    // NEW: Store original hold times for upgrade calculations
    private float baseMinHold;
    private float baseMaxHold;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        InitializeUnit();

        // Store original hold times before any upgrades
        baseMinHold = minHold;
        baseMaxHold = maxHold;
    }

    private void OnDestroy()
    {
        AllUnits.Remove(this);
    }

    private void Update()
    {
        if (!battleStarted || isDead) return;

        ProcessBattleLogic();
    }
    #endregion

    #region Initialization
    private void InitializeUnit()
    {
        AllUnits.Add(this);
        InitializeComponents();
        InitializeHealth();
        InitializeAttackRange();
        FindEnemyTargetPoint();
    }

    private void InitializeComponents()
    {
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        audioSource = GetComponent<AudioSource>();
    }

    private void InitializeHealth()
    {
        currentHealth = maxHealth;
    }

    private void InitializeAttackRange()
    {
        float variation = attackRange * (attackRangeVariationPercent / 100f);
        actualAttackRange = Random.Range(attackRange - variation, attackRange + variation);
    }

    private void FindEnemyTargetPoint()
    {
        if (enemyTargetPoint == null && !string.IsNullOrEmpty(enemyTargetPointName))
        {
            GameObject target = GameObject.Find(enemyTargetPointName);
            if (target != null)
            {
                enemyTargetPoint = target.transform;
            }
        }
    }
    #endregion

    #region Upgrade Application (NEW)
    /// <summary>
    /// Applies persistent upgrade stats to this unit instance.
    /// Called after instantiation, before battle.
    /// </summary>
    public void ApplyUpgrades(int newMaxHealth, int newAttackDamage, float cooldownMultiplier)
    {
        if (isDead) return;

        // Update health
        maxHealth = newMaxHealth;
        currentHealth = newMaxHealth; // start at full health

        // Update attack damage (reflection because fields are private)
        if (combatType == CombatType.Melee)
        {
            var field = typeof(UnitManager).GetField("damagePerAttack",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null) field.SetValue(this, newAttackDamage);
        }
        else
        {
            var field = typeof(UnitManager).GetField("projectileDamage",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null) field.SetValue(this, newAttackDamage);
        }

        // Adjust hold times (attack speed)
        minHold = baseMinHold * cooldownMultiplier;
        maxHold = baseMaxHold * cooldownMultiplier;
    }
    #endregion

    #region Battle Logic
    private void ProcessBattleLogic()
    {
        if (isPlayingHitAnimation) return;

        UpdateTargetDetection();
        HandleTargetInteraction();
    }

    private void UpdateTargetDetection()
    {
        if (currentTarget == null || !currentTarget.gameObject.activeInHierarchy)
        {
            currentTarget = DetectEnemy();
        }

        if (currentTarget != null && !hasDetectedEnemy)
        {
            hasDetectedEnemy = true;
        }

        if (trackedEnemy == null || !trackedEnemy.gameObject.activeInHierarchy)
        {
            trackedEnemy = FindNearestLiveEnemy();
        }
    }

    private void HandleTargetInteraction()
    {
        if (currentTarget == null)
        {
            // Not close enough to attack yet — steer toward whatever enemy we're tracking
            // so we don't walk straight past it if it isn't directly ahead.
            CheckAndCorrectPath(trackedEnemy);
            MoveForward();
            return;
        }

        float distanceToAttack = GetDistanceToEnemyFront(currentTarget);
        if (distanceToAttack > actualAttackRange)
        {
            CheckAndCorrectPath(currentTarget);
            MoveForward();
        }
        else
        {
            PlayAnimation(attackStateName);
        }
    }
    #endregion

    #region Target Detection
    private Transform DetectEnemy()
    {
        Vector2 rangeCenter = GetRangeCenter();
        Collider2D hit = Physics2D.OverlapCircle(rangeCenter, actualAttackRange, LayerMask.GetMask("Enemy"));
        return (hit != null && hit.CompareTag("Enemy")) ? hit.transform : null;
    }

    // Finds the closest active enemy in the scene regardless of attack range.
    // Used purely for path steering, not for triggering attacks.
    private Transform FindNearestLiveEnemy()
    {
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        Transform nearest = null;
        float nearestSqrDist = float.MaxValue;

        foreach (GameObject enemy in enemies)
        {
            if (enemy == null || !enemy.activeInHierarchy) continue;

            float sqrDist = ((Vector2)enemy.transform.position - (Vector2)transform.position).sqrMagnitude;
            if (sqrDist < nearestSqrDist)
            {
                nearestSqrDist = sqrDist;
                nearest = enemy.transform;
            }
        }

        return nearest;
    }

    private Vector2 GetRangeCenter()
    {
        Vector2 basePosition = transform.position;
        Vector2 offset = combatType == CombatType.Melee ? meleeRangeOffset : rangedRangeOffset;
        return basePosition + offset;
    }

    private float GetDistanceToEnemyFront(Transform enemy)
    {
        if (enemy == null) return float.MaxValue;

        BoxCollider2D enemyCollider = enemy.GetComponent<BoxCollider2D>();
        if (enemyCollider == null)
        {
            return Vector2.Distance(GetRangeCenter(), enemy.position);
        }

        Vector2 attackPosition = GetRangeCenter();
        Vector2 closestPoint = enemyCollider.ClosestPoint(attackPosition);

        return Vector2.Distance(attackPosition, closestPoint);
    }
    #endregion

    #region Movement & Path Correction
    public void StartBattle()
    {
        battleStarted = true;
        lastPathCheckPosition = transform.position;
        distanceTraveled = 0f;
        hasDetectedEnemy = false;
        SetInitialMovementDirection();
    }

    private void SetInitialMovementDirection()
    {
        trackedEnemy = FindNearestLiveEnemy();

        if (trackedEnemy != null)
        {
            movementDirection = ((Vector2)trackedEnemy.position - (Vector2)transform.position).normalized;
        }
        else if (enemyTargetPoint != null)
        {
            movementDirection = (enemyTargetPoint.position - transform.position).normalized;
        }
        else
        {
            movementDirection = Vector2.left;
        }
    }

    private void CheckAndCorrectPath(Transform target)
    {
        if (target == null) return;

        float distanceThisFrame = Vector3.Distance(transform.position, lastPathCheckPosition);
        distanceTraveled += distanceThisFrame;
        lastPathCheckPosition = transform.position;

        if (distanceTraveled < checkDistanceInterval) return;

        distanceTraveled = 0f;

        BoxCollider2D enemyCollider = target.GetComponent<BoxCollider2D>();
        if (enemyCollider == null) return;

        Bounds enemyBounds = enemyCollider.bounds;

        // Look ahead far enough to actually reach the enemy's current horizontal position
        // (plus attack range as a buffer), rather than a fixed short distance. A short
        // lookahead only catches misses at the last moment, which is often too late to
        // correct in time and lets the unit walk straight past the enemy.
        float horizontalDistance = Mathf.Abs(target.position.x - transform.position.x);
        float lookaheadDistance = horizontalDistance + actualAttackRange;

        Vector2 futurePosition = (Vector2)transform.position + movementDirection * lookaheadDistance;

        // Pad the enemy's bounds by the attack range so we only correct when the unit would
        // actually fail to get within attacking distance, not for every minor offset.
        bool willIntersectY = futurePosition.y >= enemyBounds.min.y - actualAttackRange
                            && futurePosition.y <= enemyBounds.max.y + actualAttackRange;

        if (!willIntersectY || Mathf.Abs(transform.position.y - target.position.y) > yAxisThreshold)
        {
            // Aim at the nearest point on the enemy's actual collider (its current position,
            // which may have moved) rather than its transform origin, so the recalculated
            // angle triangulates a proper intercept.
            Vector2 aimPoint = enemyCollider.ClosestPoint(transform.position);
            Vector2 directionToEnemy = (aimPoint - (Vector2)transform.position).normalized;

            movementDirection = Vector2.Lerp(movementDirection, directionToEnemy, 0.5f).normalized;
        }
    }

    private void MoveForward()
    {
        transform.Translate(movementDirection * moveSpeed * Time.deltaTime, Space.World);
        PlayAnimation(walkStateName);
    }
    #endregion

    #region Animation Management
    private void PlayAnimation(string stateName)
    {
        if (currentAnimationState == stateName || animator == null) return;
        currentAnimationState = stateName;
        animator.Play(stateName);
    }

    private void PlayHitAnimation()
    {
        if (animator == null) return;
        isPlayingHitAnimation = true;
        currentAnimationState = hitStateName;
        animator.Play(hitStateName);
        StartCoroutine(ResetHitFlagAfterAnimation());
    }

    private IEnumerator ResetHitFlagAfterAnimation()
    {
        float clipLength = GetAnimationClipLength(hitStateName);
        yield return new WaitForSeconds(clipLength);
        isPlayingHitAnimation = false;
        currentAnimationState = "";
    }

    // Helper method (reuse existing one if you have it; otherwise add this)
    private float GetAnimationClipLength(string stateName)
    {
        if (animator == null) return 0.5f;
        RuntimeAnimatorController ac = animator.runtimeAnimatorController;
        if (ac == null) return 0.5f;
        foreach (AnimationClip clip in ac.animationClips)
            if (clip.name == stateName) return clip.length;
        return 0.5f;
    }

    public void OnHitAnimationComplete()
    {
        isPlayingHitAnimation = false;
        currentAnimationState = "";
    }
    #endregion

    #region Combat Actions
    public void DealDamage()
    {
        if (currentTarget == null || isDead) return;

        if (combatType == CombatType.Melee)
        {
            DealMeleeDamage();
        }
        else if (combatType == CombatType.Ranged)
        {
            StartCoroutine(HoldAnimationAndFireProjectile());
        }
    }

    public void RestBetweenShot()
    {
        if (currentTarget == null || isDead) return;
        StartCoroutine(HoldAnimation(Random.Range(minHold, maxHold)));
    }

    private void DealMeleeDamage()
    {
        if (currentTarget == null) return;

        EnemyManager enemyHealth = currentTarget.GetComponent<EnemyManager>();
        if (enemyHealth != null)
        {
            PlayAttackSound();

            bool isCrit = RollForCrit();
            int finalDamage = isCrit
                ? Mathf.RoundToInt(damagePerAttack * criticalHitMultiplier)
                : damagePerAttack;

            enemyHealth.TakeDamage(finalDamage);

            if (isCrit)
                SpawnMeleeCritVFX();
        }
    }

    private bool RollForCrit()
    {
        return Random.Range(0f, 100f) < criticalHitChance;
    }

    private void SpawnMeleeCritVFX()
    {
        if (criticalHitVFXPrefab == null) return;

        Vector3 spawnPos = meleeCritVFXSpawnPoint != null
            ? meleeCritVFXSpawnPoint.position
            : transform.position;

        Instantiate(criticalHitVFXPrefab, spawnPos, Quaternion.identity);
    }

    private void PlayAttackSound()
    {
        if (audioSource != null && attackSound != null)
        {
            audioSource.PlayOneShot(attackSound);
        }
    }

    private void FireProjectile()
    {
        if (currentTarget == null || projectilePrefab == null) return;

        Vector3 spawnPos = projectileSpawnPoint != null
            ? projectileSpawnPoint.position
            : GetRangeCenter();

        bool isCrit = RollForCrit();
        int finalDamage = isCrit
            ? Mathf.RoundToInt(projectileDamage * criticalHitMultiplier)
            : projectileDamage;

        GameObject projectile = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        ProjectileManager projectileScript = projectile.GetComponent<ProjectileManager>();

        if (projectileScript != null)
        {
            projectileScript.SetTarget(currentTarget, finalDamage);

            if (isCrit && criticalHitVFXPrefab != null)
                projectileScript.SetCriticalHitVFX(criticalHitVFXPrefab);
        }
    }
    #endregion

    #region Coroutines
    private IEnumerator HoldAnimationAndFireProjectile()
    {
        yield return StartCoroutine(HoldAnimation(Random.Range(minHold, maxHold)));
        FireProjectile();
    }

    private IEnumerator HoldAnimation(float duration)
    {
        if (animator != null)
        {
            animator.speed = 0f;
            yield return new WaitForSeconds(duration);
            animator.speed = 1f;
        }
        else
        {
            yield return new WaitForSeconds(duration);
        }
    }

    public IEnumerator CheckForVictory()
    {
        yield return new WaitForSeconds(0.1f);

        if (!GameManager.battleActive || isDead) yield break;

        if (GameObject.FindGameObjectsWithTag("Enemy").Length == 0)
        {
            TriggerCelebration();
        }
    }

    private IEnumerator FadeAndDestroy()
    {
        if (spriteRenderer == null)
        {
            Destroy(gameObject);
            yield break;
        }

        float elapsed = 0f;
        Color originalColor = spriteRenderer.color;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);
            spriteRenderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, alpha);
            yield return null;
        }

        Destroy(gameObject);
    }

    public IEnumerator FadeOutAndDestroy(float duration)
    {
        battleStarted = false;

        if (!isDead && animator != null)
            animator.Play(celebrateStateName, 0, 0f);

        if (spriteRenderer == null)
        {
            Destroy(gameObject);
            yield break;
        }

        Color startColor = spriteRenderer.color;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (spriteRenderer == null) yield break;

            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsed / duration);
            spriteRenderer.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
            yield return null;
        }

        Destroy(gameObject);
    }
    #endregion

    #region Health Management
    public void TakeDamage(int amount)
    {
        if (isDead) return;

        currentHealth = Mathf.Clamp(currentHealth - amount, 0, maxHealth);

        PlayHitAnimation();

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        if (isDead) return;

        isDead = true;
        battleStarted = false;
        PlayAnimation(dieStateName);
    }

    public void OnDeathComplete()
    {
        StartCoroutine(FadeAndDestroy());
    }
    #endregion

    #region Victory Management
    public void TriggerCelebration()
    {
        battleStarted = false;
        PlayAnimation(celebrateStateName);
    }

    public void OnCelebrationComplete()
    {
        StartCoroutine(FadeAndDestroy());
    }
    #endregion

    #region Public Accessors
    public int GetCurrentHealth() => currentHealth;
    public int GetMaxHealth() => maxHealth;
    public UnitType GetUnitType() => unitType;
    public CombatType GetCombatType() => combatType;

    /// <summary>
    /// Returns the base (pre-upgrade) attack damage as set in the Inspector.
    /// Melee units use damagePerAttack; ranged units use projectileDamage.
    /// </summary>
    public int GetBaseAttack() =>
        combatType == CombatType.Melee ? damagePerAttack : projectileDamage;
    #endregion

    #region Debug Visualization
    private void OnDrawGizmosSelected()
    {
        Vector2 rangeCenter = GetRangeCenter();
        Gizmos.color = Color.red;
        float range = Application.isPlaying ? actualAttackRange : attackRange;
        Gizmos.DrawWireSphere(rangeCenter, range);

        if (Application.isPlaying && battleStarted)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, transform.position + (Vector3)movementDirection * 2f);
        }
    }
    #endregion
}