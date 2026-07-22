using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;

public class RestWalkRunScript : MonoBehaviour
{
    #region Enums
    private enum ActionType
    {
        RestRight = 0,
        RestLeft = 1,
        WalkRight = 2,
        WalkLeft = 3,
        RunRight = 4,
        RunLeft = 5,
        SleepRight = 6,
        SleepLeft = 7
    }
    #endregion

    #region Serialized Fields
    [Header("Components")]
    [SerializeField] private Animator animator;
    [Header("Animation Toggles")]
    [SerializeField] private bool canRest = true;
    [SerializeField] private bool canWalk = true;
    [SerializeField] private bool canRun = true;
    [SerializeField] private bool canSleep = true;
    [SerializeField] private bool canFlip = true;
    [Header("Death Settings")]
    [SerializeField] private bool canDie = false;
    [SerializeField] private Sprite deadSprite;
    [SerializeField] private string deadAnimationName = "Dead";
    [Header("Movement Settings")]
    [SerializeField] private float walkSpeed = 1f;
    [SerializeField] private float runSpeed = 2f;
    [SerializeField] private float leftBoundary = -5f;
    [SerializeField] private float rightBoundary = 5f;
    [Header("Speed Curve Settings")]
    [SerializeField] private bool useWalkSpeedCurve = false;
    [SerializeField] private AnimationCurve walkSpeedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
    [SerializeField] private bool useRunSpeedCurve = false;
    [SerializeField] private AnimationCurve runSpeedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
    [Header("Sleep Settings")]
    [SerializeField] private float minSleepDuration = 2f;
    [SerializeField] private float maxSleepDuration = 5f;
    [Header("Egg Settings")]
    [SerializeField] private GameObject eggPrefab;
    [SerializeField] private int eggLayChance = 5;
    [SerializeField] private Transform eggSpawnPoint;

    #endregion

    #region Private Fields
    private SpriteRenderer spriteRenderer;
    private float moveSpeed = 0f;
    private float moveDirection = 1f;
    private bool isWalking = false;
    private bool isRunning = false;
    private List<ActionType> availableActions = new List<ActionType>();
    private bool isSleeping = false;
    private bool sleepAnimationPaused = false;
    private bool isDead = false;
    private Coroutine animationLoopCoroutine;
    #endregion

    #region Unity Lifecycle
    private void Start()
    {
        InitializeComponents();
        BuildAvailableActions();
        animationLoopCoroutine = StartCoroutine(AnimationLoop());
    }

    private void Update()
    {
        if (GameManager.battleActive == false &&
            GameManager.Instance != null &&
            !isDead &&
            canDie &&
            BattleOccurredToday())
        {
            if (!PrefsManager.LoadLastBattleVictory() && PrefsManager.LoadBattleCompleted())
            {
                Die();
                return;
            }
        }
        if (isDead && !BattleOccurredToday())
        {
            Revive();
            return;
        }
        if (moveSpeed != 0f && !isSleeping && !isDead)
        {
            MoveCharacter();
            CheckBoundary();
        }
    }
    #endregion

    #region Initialization
    private void InitializeComponents()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }
    }
    #endregion

    #region Action Management
    private void BuildAvailableActions()
    {
        if (isDead) return;
        availableActions.Clear();
        if (canRest)
        {
            availableActions.Add(ActionType.RestRight);
            if (canFlip) availableActions.Add(ActionType.RestLeft);
        }
        if (canWalk)
        {
            availableActions.Add(ActionType.WalkRight);
            if (canFlip) availableActions.Add(ActionType.WalkLeft);
        }
        if (canRun)
        {
            availableActions.Add(ActionType.RunRight);
            if (canFlip) availableActions.Add(ActionType.RunLeft);
        }
        if (canSleep)
        {
            availableActions.Add(ActionType.SleepRight);
            if (canFlip) availableActions.Add(ActionType.SleepLeft);
        }
        if (availableActions.Count == 0)
        {
            canWalk = true;
            availableActions.Add(ActionType.WalkRight);
            if (canFlip) availableActions.Add(ActionType.WalkLeft);
        }
    }

    private IEnumerator AnimationLoop()
    {
        while (true)
        {
            if (isDead) yield break;
            ActionType randomAction = availableActions[UnityEngine.Random.Range(0, availableActions.Count)];
            PerformAction(randomAction);
            yield return null;
            if (animator != null)
            {
                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                float animationLength = info.length;
                if (randomAction == ActionType.SleepRight || randomAction == ActionType.SleepLeft)
                {
                    while (isSleeping)
                    {
                        yield return null;
                    }
                    yield return new WaitForSeconds(0.1f);
                }
                else
                {
                    yield return new WaitForSeconds(animationLength);
                }
            }
            else
            {
                yield return new WaitForSeconds(1f);
            }
        }
    }

    private void PerformAction(ActionType action)
    {
        switch (action)
        {
            case ActionType.RestRight:
                Rest(false);
                break;
            case ActionType.RestLeft:
                Rest(true);
                break;
            case ActionType.WalkRight:
                Walk(false);
                break;
            case ActionType.WalkLeft:
                Walk(true);
                break;
            case ActionType.RunRight:
                Run(false);
                break;
            case ActionType.RunLeft:
                Run(true);
                break;
            case ActionType.SleepRight:
                Sleep(false);
                break;
            case ActionType.SleepLeft:
                Sleep(true);
                break;
        }
    }
    #endregion

    #region Movement
    private void MoveCharacter()
    {
        float speed = moveSpeed;
        if (animator != null)
        {
            float t = animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f;
            if (isWalking && useWalkSpeedCurve)
                speed = moveDirection * walkSpeed * walkSpeedCurve.Evaluate(t);
            else if (isRunning && useRunSpeedCurve)
                speed = moveDirection * runSpeed * runSpeedCurve.Evaluate(t);
        }
        transform.position += new Vector3(speed * Time.deltaTime, 0, 0);
    }

    private void CheckBoundary()
    {
        float xPos = transform.position.x;

        if (xPos < leftBoundary || xPos > rightBoundary)
        {
            float clampedX = Mathf.Clamp(xPos, leftBoundary, rightBoundary);
            transform.position = new Vector3(clampedX, transform.position.y, transform.position.z);
            ReverseDirection();
        }
    }

    private void ReverseDirection()
    {
        if (canFlip)
        {
            moveSpeed = -moveSpeed;
            moveDirection = -moveDirection;
            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = !spriteRenderer.flipX;
            }
        }
        else
        {
            moveSpeed = 0f;
        }
    }
    #endregion

    #region Action Implementations

    private void Rest(bool faceLeft)
    {
        if (animator != null) animator.Play("Rest");
        moveSpeed = 0f;
        isWalking = false;
        isRunning = false;
        SetSpriteDirection(faceLeft);
    }

    private void Walk(bool faceLeft)
    {
        if (animator != null) animator.Play("Walk");
        moveDirection = faceLeft ? 1f : -1f;
        moveSpeed = faceLeft ? walkSpeed : -walkSpeed;
        isWalking = true;
        isRunning = false;
        SetSpriteDirection(faceLeft);
    }

    private void Run(bool faceLeft)
    {
        if (animator != null) animator.Play("Run");
        moveDirection = faceLeft ? 1f : -1f;
        moveSpeed = faceLeft ? runSpeed : -runSpeed;
        isWalking = false;
        isRunning = true;
        SetSpriteDirection(faceLeft);
    }

    private void Sleep(bool faceLeft)
    {
        if (animator != null) animator.Play("Sleep");
        moveSpeed = 0f;
        isWalking = false;
        isRunning = false;
        isSleeping = true;
        sleepAnimationPaused = false;
        SetSpriteDirection(faceLeft);
    }

    public void Sleeping()
    {
        if (isSleeping && !sleepAnimationPaused)
        {
            sleepAnimationPaused = true;
            float sleepDuration = UnityEngine.Random.Range(minSleepDuration, maxSleepDuration);
            StartCoroutine(PauseSleepAnimation(sleepDuration));
        }
    }

    private IEnumerator PauseSleepAnimation(float duration)
    {
        if (animator != null)
        {
            animator.speed = 0f;
        }
        yield return new WaitForSeconds(duration);
        if (animator != null)
        {
            animator.speed = 1f;
        }
        isSleeping = false;
        sleepAnimationPaused = false;
    }

    public void LayAnEgg()
    {
        if (eggPrefab == null)
        {
            Debug.LogWarning("RestWalkRunScript: LayAnEgg called but eggPrefab is not assigned.");
            return;
        }

        if (UnityEngine.Random.Range(0, eggLayChance) == 0)
        {
            Vector3 spawnPosition = transform.position;
            if (eggSpawnPoint != null)
            {
                Vector3 relativePosition = eggSpawnPoint.localPosition;
                if (spriteRenderer != null && spriteRenderer.flipX)
                {
                    relativePosition.x = -relativePosition.x;
                }
                spawnPosition = transform.TransformPoint(relativePosition);
            }
            GameObject egg = Instantiate(eggPrefab, spawnPosition, Quaternion.identity);
            if (transform.parent != null)
            {
                egg.transform.SetParent(transform.parent);
            }
            EggScript eggScript = egg.GetComponent<EggScript>();
            if (eggScript != null && spriteRenderer != null)
            {
                eggScript.SetSortingOrder(spriteRenderer.sortingLayerID, spriteRenderer.sortingOrder);
            }
        }
    }

    private void SetSpriteDirection(bool faceLeft)
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = faceLeft;
        }
    }
    #endregion

    #region Death Management
    private void Die()
    {
        isDead = true;
        moveSpeed = 0f;
        isWalking = false;
        isRunning = false;
        isSleeping = false;
        if (animator != null && !string.IsNullOrEmpty(deadAnimationName))
        {
            animator.Play(deadAnimationName);
        }
        else if (deadSprite != null && spriteRenderer != null)
        {
            spriteRenderer.sprite = deadSprite;
        }
    }

    private void Revive()
    {
        if (animationLoopCoroutine != null)
        {
            StopCoroutine(animationLoopCoroutine);
            animationLoopCoroutine = null;
        }
        isDead = false;
        moveSpeed = 0f;
        isWalking = false;
        isRunning = false;
        isSleeping = false;
        sleepAnimationPaused = false;
        if (animator != null) animator.speed = 1f;
        BuildAvailableActions();
        animationLoopCoroutine = StartCoroutine(AnimationLoop());
    }

    private bool BattleOccurredToday()
    {
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        string battleTriggeredDate = PrefsManager.LoadCountdownCompletedDate();
        return battleTriggeredDate == today && PrefsManager.LoadBattleTriggered();
    }
    #endregion

    #region Public Methods
    public void RefreshAvailableActions()
    {
        BuildAvailableActions();
    }
    #endregion
}