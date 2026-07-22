using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

public class EnemyManager : MonoBehaviour
{
    #region Serialized Fields
    [Header("Health Settings")]
    [SerializeField] private int maxHealth;

    [Header("UI")]
    [SerializeField] private GameObject healthBar;
    [SerializeField] private Transform foregroundBar;

    [Header("Attack Settings")]
    [SerializeField] private float minAttackCooldown = 1f;
    [SerializeField] private float maxAttackCooldown = 3f;

    [Header("Attack Type Toggles")]
    [SerializeField] private bool enableMeleeAttack = true;
    [SerializeField] private bool enableRangedAttack = true;

    [Header("Melee Attack Settings")]
    [SerializeField] private float meleeAttackRange = 2f;
    [SerializeField] private int meleeAttackDamage = 10;

    [Header("Ranged Attack Settings")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform projectileSpawnPoint;
    [SerializeField] private int projectileDamage = 5;
    [SerializeField] private float rangedAttackRange = 5f;

    [Header("Range Detection Offset")]
    [SerializeField] private Vector2 rangeOffset = Vector2.zero;

    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 2f;

    [Header("Walk Speed Curve Settings")]
    [SerializeField] private bool useWalkSpeedCurve = false;
    [SerializeField] private AnimationCurve walkSpeedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);

    [Header("Attack Vibration Settings")]
    [Range(1, 500)]
    [SerializeField] private int vibrationDurationMs = 50;

    [Range(1, 255)]
    [SerializeField] private int vibrationAmplitude = 128;
    #endregion

    #region Properties (For GameManager access)
    public int MaxHealth { get; private set; }
    public int MeleeAttackDamage { get; private set; }
    public int ProjectileDamage { get; private set; }
    public float MinAttackCooldown { get; private set; }
    public float MaxAttackCooldown { get; private set; }
    public bool EnableMeleeAttack => enableMeleeAttack;
    public bool EnableRangedAttack => enableRangedAttack;
    #endregion

    #region Private Fields
    private int currentHealth;
    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private Transform currentTarget;
    private bool isUsingRangedAttack = false;
    private bool battleStarted = false;
    private bool isMoving = false;
    private Dictionary<UnitManager, int> pendingDamage = new Dictionary<UnitManager, int>();
    private string currentIdleAnimation = "EveningIdle";
    private bool waitForAnimationCompletion = false;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        InitializeComponents();
    }

    private void Start()
    {
        InitializeEnemy();
    }

    private void OnDestroy()
    {
        HandleDestruction();
    }
    #endregion

    #region Public Methods
    public void SetSortingFromSpawnPoint(Transform spawnPointTransform)
    {
        if (spawnPointTransform == null || spriteRenderer == null)
        {
            return;
        }

        SpriteRenderer spawnPointRenderer = spawnPointTransform.GetComponent<SpriteRenderer>();
        if (spawnPointRenderer != null)
        {
            spriteRenderer.sortingLayerName = spawnPointRenderer.sortingLayerName;
            spriteRenderer.sortingOrder = spawnPointRenderer.sortingOrder;
        }
    }

    public void SetSorting(string sortingLayerName, int sortingOrder)
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.sortingLayerName = sortingLayerName;
            spriteRenderer.sortingOrder = sortingOrder;
        }
    }

    public void StartBattle()
    {
        battleStarted = true;
        StartCoroutine(BattleLoop());
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0) return;

        currentHealth = Mathf.Clamp(currentHealth - amount, 0, maxHealth);
        UpdateHealthBar();

        if (currentHealth <= 0)
        {
            HandleDeath();
        }
    }

    public void AttackMelee()
    {
        if (!battleStarted || !enableMeleeAttack) return;

        // Prioritize the current target
        if (currentTarget != null && currentTarget.gameObject.activeInHierarchy)
        {
            UnitManager unit = currentTarget.GetComponent<UnitManager>();
            if (unit != null && !unit.isDead)
            {
                TriggerVibration();
                unit.TakeDamage(meleeAttackDamage);
                return;
            }
        }

        // Fallback: damage any unit in melee range
        Vector2 rangeCenter = GetRangeCenter();
        Collider2D[] hits = Physics2D.OverlapCircleAll(rangeCenter, meleeAttackRange, LayerMask.GetMask("Unit"));
        foreach (Collider2D hit in hits)
        {
            if (hit == null) continue;
            UnitManager unit = hit.GetComponent<UnitManager>();
            if (unit != null && !unit.isDead)
            {
                TriggerVibration();
                unit.TakeDamage(meleeAttackDamage);
                break; // damage only one unit per attack
            }
        }
    }

    public void AttackRanged()
    {
        if (!battleStarted || !enableRangedAttack) return;
        if (currentTarget == null || !currentTarget.gameObject.activeInHierarchy) return;

        if (projectilePrefab != null)
        {
            Vector3 spawnPos = projectileSpawnPoint != null ? projectileSpawnPoint.position : transform.position;
            GameObject projectile = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
            ProjectileManager projectileScript = projectile.GetComponent<ProjectileManager>();

            if (projectileScript != null)
            {
                UnitManager targetUnit = currentTarget.GetComponent<UnitManager>();
                projectileScript.SetTarget(currentTarget, projectileDamage);

                if (targetUnit != null)
                {
                    projectileScript.onHit += () => {
                        TriggerVibration();
                        ClearPendingDamageOnHit(targetUnit, projectileDamage);
                    };
                }
                else
                {
                    projectileScript.onHit += () => {
                        TriggerVibration();
                    };
                }
            }
        }
    }

    public void ScaleStats(float multiplier, float maxScaling, float minScaling)
    {
        multiplier = Mathf.Clamp(multiplier, minScaling, maxScaling);

        int originalMaxHealth = maxHealth;
        int originalMeleeDamage = meleeAttackDamage;
        int originalProjectileDamage = projectileDamage;
        float originalMinCooldown = minAttackCooldown;
        float originalMaxCooldown = maxAttackCooldown;

        maxHealth = Mathf.RoundToInt(maxHealth * multiplier);
        meleeAttackDamage = Mathf.Max(1, Mathf.RoundToInt(meleeAttackDamage * multiplier));
        projectileDamage = Mathf.Max(1, Mathf.RoundToInt(projectileDamage * multiplier));

        float cooldownReduction = Mathf.Lerp(1f, 0.8f, (multiplier - 1f) / (maxScaling - 1f));
        minAttackCooldown *= cooldownReduction;
        maxAttackCooldown *= cooldownReduction;

        if (originalMaxHealth > 0)
        {
            float healthRatio = (float)currentHealth / originalMaxHealth;
            currentHealth = Mathf.RoundToInt(maxHealth * healthRatio);
        }

        MaxHealth = maxHealth;
        MeleeAttackDamage = meleeAttackDamage;
        ProjectileDamage = projectileDamage;
        MinAttackCooldown = minAttackCooldown;
        MaxAttackCooldown = maxAttackCooldown;

#if UNITY_EDITOR
LogScalingInfo(multiplier, maxScaling, minScaling);
#endif

    }

    public void LogScalingInfo(float multiplier, float maxScaling, float minScaling)
    {
        Debug.Log($"[Enemy Scaling] Original values - Health: {maxHealth}, Melee: {meleeAttackDamage}, Ranged: {projectileDamage}");
        Debug.Log($"[Enemy Scaling] Multiplier: {multiplier:F2}, Clamped: {Mathf.Clamp(multiplier, minScaling, maxScaling):F2}");
        Debug.Log($"[Enemy Scaling] Final values - Health: {MaxHealth}, Melee: {MeleeAttackDamage}, Ranged: {ProjectileDamage}");
    }

    #endregion

    #region Initialization
    private void InitializeComponents()
    {
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        MaxHealth = maxHealth;
        MeleeAttackDamage = meleeAttackDamage;
        ProjectileDamage = projectileDamage;
        MinAttackCooldown = minAttackCooldown;
        MaxAttackCooldown = maxAttackCooldown;
    }

    private void InitializeEnemy()
    {
        currentHealth = maxHealth;
        UpdateHealthBar();
        StartCoroutine(UpdateVisualsOverTime());
    }
    #endregion

    #region Visual Management
    private IEnumerator UpdateVisualsOverTime()
    {
        while (true)
        {
            UpdateTimeBasedVisuals();
            yield return new WaitForSeconds(60f);
        }
    }

    private void UpdateTimeBasedVisuals()
    {
        if (GameManager.Instance == null || animator == null) return;

        float currentTime = System.DateTime.Now.Hour + (System.DateTime.Now.Minute / 60f);
        float afternoonTime = GameManager.Instance.GetAfternoonTime();
        float eveningTime = GameManager.Instance.GetEventTime();

        if (currentTime < afternoonTime)
        {
            animator.Play("MorningIdle");
            healthBar.SetActive(false);
        }
        else if (currentTime < eveningTime)
        {
            animator.Play("AfternoonIdle");
            healthBar.SetActive(false);
        }
        else
        {
            animator.Play("EveningIdle");
            healthBar.SetActive(true);
        }
    }
    #endregion

    #region Combat Logic
    private Vector2 GetRangeCenter()
    {
        return (Vector2)transform.position + rangeOffset;
    }

    private IEnumerator BattleLoop()
    {
        while (battleStarted)
        {
            currentTarget = FindTarget();

            if (currentTarget != null)
            {
                isMoving = false;
                yield return StartCoroutine(AttackTargetUntilDead(currentTarget));
                currentTarget = null;

                isMoving = false;
                if (animator != null) animator.Play("Walk", 0, 0f);
            }
            else
            {
                MoveForward();
                yield return null;
            }
        }

        HandleBattleStop();
    }

    private IEnumerator AttackTargetUntilDead(Transform target)
    {
        isMoving = false;

        while (true)
        {
            if (!battleStarted) yield break;

            Transform betterTarget = FindTarget();
            if (betterTarget != null)
            {
                currentTarget = betterTarget;
            }

            if (currentTarget == null || !currentTarget.gameObject.activeInHierarchy)
                yield break;

            UnitManager targetUnit = currentTarget.GetComponent<UnitManager>();
            if (targetUnit == null || targetUnit.isDead)
                yield break;

            if (!HasAnyLivingTargets())
                yield break;

            waitForAnimationCompletion = false;
            if (!isUsingRangedAttack)
            {
                ExecuteMeleeAttack(targetUnit);
            }
            else
            {
                ExecuteRangedAttack(targetUnit);
            }

            while (waitForAnimationCompletion)
            {
                if (!HasAnyLivingTargets())
                {
                    waitForAnimationCompletion = false;
                    yield break;
                }
                yield return null;
            }

            if (animator != null) animator.Play(currentIdleAnimation, 0, 0f);

            float cooldown = UnityEngine.Random.Range(minAttackCooldown, maxAttackCooldown);
            float elapsed = 0f;
            while (elapsed < cooldown)
            {
                if (!HasAnyLivingTargets())
                    yield break;

                if (elapsed > cooldown * 0.5f)
                {
                    Transform updatedTarget = FindTarget();
                    if (updatedTarget != null && updatedTarget != currentTarget)
                    {
                        currentTarget = updatedTarget;
                        break;
                    }
                }

                elapsed += Time.deltaTime;
                yield return null;
            }
        }
    }

    private bool HasAnyLivingTargets()
    {
        foreach (UnitManager unit in UnitManager.AllUnits)
        {
            if (unit != null && !unit.isDead && unit.gameObject.activeInHierarchy)
                return true;
        }
        return false;
    }

    private Transform FindTarget()
    {
        Vector2 rangeCenter = GetRangeCenter();

        if (enableMeleeAttack)
        {
            Collider2D[] meleeHits = Physics2D.OverlapCircleAll(rangeCenter, meleeAttackRange, LayerMask.GetMask("Unit"));
            foreach (var hit in meleeHits)
            {
                UnitManager unit = hit.GetComponent<UnitManager>();
                if (unit != null && !unit.isDead)
                {
                    isUsingRangedAttack = false;
                    return hit.transform;
                }
            }
        }

        if (enableRangedAttack)
        {
            Collider2D[] rangedHits = Physics2D.OverlapCircleAll(rangeCenter, rangedAttackRange, LayerMask.GetMask("Unit"));
            foreach (var hit in rangedHits)
            {
                UnitManager unit = hit.GetComponent<UnitManager>();
                if (unit != null && !unit.isDead)
                {
                    isUsingRangedAttack = true;
                    return hit.transform;
                }
            }
        }

        return null;
    }

    private bool CheckForTargetsInRange()
    {
        return FindTarget() != null;
    }

    private int CalculateAttacksNeeded(UnitManager unit)
    {
        if (unit == null || unit.isDead) return 0;

        int unitCurrentHealth = unit.GetCurrentHealth();
        int damage = isUsingRangedAttack ? projectileDamage : meleeAttackDamage;
        int pending = pendingDamage.ContainsKey(unit) ? pendingDamage[unit] : 0;
        int effectiveHealth = unitCurrentHealth - pending;

        return effectiveHealth <= 0 ? 0 : Mathf.CeilToInt((float)effectiveHealth / damage);
    }

    private void AddPendingDamage(UnitManager unit, int damage)
    {
        if (unit == null) return;

        if (!pendingDamage.ContainsKey(unit))
        {
            pendingDamage[unit] = 0;
        }
        pendingDamage[unit] += damage;
    }

    private void ClearPendingDamage(UnitManager unit)
    {
        if (unit != null && pendingDamage.ContainsKey(unit))
        {
            pendingDamage.Remove(unit);
        }
    }

    private void ClearPendingDamageOnHit(UnitManager unit, int damage)
    {
        if (unit != null && pendingDamage.ContainsKey(unit))
        {
            pendingDamage[unit] = Mathf.Max(0, pendingDamage[unit] - damage);
            if (pendingDamage[unit] <= 0)
            {
                pendingDamage.Remove(unit);
            }
        }
    }




    private void ExecuteMeleeAttack(UnitManager targetUnit)
    {
        isMoving = false;
        isUsingRangedAttack = false;
        waitForAnimationCompletion = true;
        if (animator != null)
        {
            animator.Play("AttackMelee", 0, 0f);
            StartCoroutine(WaitForSpecificAnimationCompletion("AttackMelee"));
        }
        else
        {
            waitForAnimationCompletion = false;
        }
    }

    private void ExecuteRangedAttack(UnitManager targetUnit)
    {
        isMoving = false;
        isUsingRangedAttack = true;
        waitForAnimationCompletion = true;
        if (animator != null)
        {
            animator.Play("AttackRanged", 0, 0f);
            StartCoroutine(WaitForSpecificAnimationCompletion("AttackRanged"));
        }
        else
        {
            waitForAnimationCompletion = false;
        }
        AddPendingDamage(targetUnit, projectileDamage);
    }




    private IEnumerator WaitForAnimationCompletion()
    {
        if (animator == null)
        {
            waitForAnimationCompletion = false;
            yield break;
        }

        yield return null;

        AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);

        yield return new WaitForSeconds(stateInfo.length);

        waitForAnimationCompletion = false;
    }

    private IEnumerator WaitForSpecificAnimationCompletion(string animationName)
    {
        if (animator == null)
        {
            waitForAnimationCompletion = false;
            yield break;
        }

        int waitFrames = 5;
        while (waitFrames > 0 && !animator.GetCurrentAnimatorStateInfo(0).IsName(animationName))
        {
            yield return null;
            waitFrames--;
        }

        while (animator.GetCurrentAnimatorStateInfo(0).IsName(animationName) &&
               animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1.0f)
        {
            yield return null;
        }

        waitForAnimationCompletion = false;
    }




    private void MoveForward()
    {
        if (!isMoving)
        {
            isMoving = true;
            if (animator != null) animator.Play("Walk", 0, 0f);
        }

        float speed = moveSpeed;
        if (useWalkSpeedCurve && animator != null)
        {
            float t = animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f;
            speed = moveSpeed * walkSpeedCurve.Evaluate(t);
        }

        transform.position += Vector3.right * speed * Time.deltaTime;
    }

    private void TriggerVibration()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var unityPlayer  = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity     = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");

            using var versionClass = new AndroidJavaClass("android.os.Build$VERSION");
            int sdkInt = versionClass.GetStatic<int>("SDK_INT");

            AndroidJavaObject vibrator;
            if (sdkInt >= 31)
            {
                using var vibratorManager = activity.Call<AndroidJavaObject>(
                    "getSystemService", "vibrator_manager");

                if (vibratorManager == null)
                {
                    Debug.LogWarning("[EnemyManager] VibratorManager is null — " +
                                     "ensure android.permission.VIBRATE is in AndroidManifest.xml.");
                    return;
                }

                vibrator = vibratorManager.Call<AndroidJavaObject>("getDefaultVibrator");
            }
            else
            {
                vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }

            if (vibrator == null)
            {
                Debug.LogWarning("[EnemyManager] Vibrator service is null — " +
                                 "device may have no vibrator hardware.");
                return;
            }

            using (vibrator)
            {
                if (sdkInt >= 26)
                {
                    using var vibEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
                    using var effect = vibEffectClass.CallStatic<AndroidJavaObject>(
                        "createOneShot", (long)vibrationDurationMs, vibrationAmplitude);
                    vibrator.Call("vibrate", effect);
                }
                else
                {
                    vibrator.Call("vibrate", (long)vibrationDurationMs);
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[EnemyManager] Vibration failed: {ex.Message}\n" +
                             "Check that android.permission.VIBRATE is declared in AndroidManifest.xml.");
        }

#elif UNITY_IOS && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

    private void HandleBattleStop()
    {
        isMoving = false;
    }
    #endregion

    #region Damage Management
    private void UpdateHealthBar()
    {
        if (foregroundBar == null) return;

        float healthPercent = (float)currentHealth / maxHealth;
        foregroundBar.localScale = new Vector3(healthPercent, 1, 1);
    }
    #endregion

    #region Destruction Handling
    private void HandleDestruction()
    {
        StopAllCoroutines();
    }

    private void HandleDeath()
    {
        StopAllCoroutines();
        StartCoroutine(DieAndCheckBattleEnd());
    }

    private IEnumerator DieAndCheckBattleEnd()
    {
        yield return StartCoroutine(CheckForBattleEnd());
        Destroy(gameObject);
    }

    private IEnumerator CheckForBattleEnd()
    {
        yield return null;

        if (GameObject.FindGameObjectsWithTag("Enemy").Length == 0)
        {
            foreach (var unit in UnitManager.AllUnits)
            {
                if (unit != null && !unit.isDead && unit.gameObject.activeInHierarchy)
                {
                    unit.StartCoroutine(unit.CheckForVictory());
                }
            }
        }
    }

    public IEnumerator FadeOutAndDestroy(float duration)
    {
        battleStarted = false;
        isMoving = false;

        if (animator != null)
            animator.Play("Walk", 0, 0f);

        SpriteRenderer myRenderer = spriteRenderer;
        GameObject healthBarObj = healthBar;
        SpriteRenderer[] healthBarRenderers = (healthBarObj != null) ? healthBarObj.GetComponentsInChildren<SpriteRenderer>() : null;

        Color spriteStartColor = (myRenderer != null) ? myRenderer.color : Color.white;
        Color[] healthBarStartColors = null;
        if (healthBarRenderers != null && healthBarRenderers.Length > 0)
        {
            healthBarStartColors = new Color[healthBarRenderers.Length];
            for (int i = 0; i < healthBarRenderers.Length; i++)
            {
                if (healthBarRenderers[i] != null)
                    healthBarStartColors[i] = healthBarRenderers[i].color;
            }
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (this == null || gameObject == null)
                yield break;

            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsed / duration);

            if (myRenderer != null && myRenderer.gameObject != null)
                myRenderer.color = new Color(spriteStartColor.r, spriteStartColor.g, spriteStartColor.b, alpha);

            if (healthBarRenderers != null)
            {
                for (int i = 0; i < healthBarRenderers.Length; i++)
                {
                    if (healthBarRenderers[i] != null && healthBarRenderers[i].gameObject != null)
                    {
                        if (healthBarStartColors != null && i < healthBarStartColors.Length)
                        {
                            Color c = healthBarStartColors[i];
                            healthBarRenderers[i].color = new Color(c.r, c.g, c.b, alpha);
                        }
                    }
                }
            }

            yield return null;
        }

        if (this != null && gameObject != null)
            Destroy(gameObject);
    }
    #endregion

    #region Gizmos
    private void OnDrawGizmosSelected()
    {
        Vector2 rangeCenter = GetRangeCenter();

        if (enableMeleeAttack)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(rangeCenter, meleeAttackRange);
        }

        if (enableRangedAttack)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(rangeCenter, rangedAttackRange);
        }
    }
    #endregion
}