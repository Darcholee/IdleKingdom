using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;

public class RestWalkRunScript : MonoBehaviour
{
    private enum ActionType { RestRight, RestLeft, WalkRight, WalkLeft, RunRight, RunLeft, SleepRight, SleepLeft }

    [Header("Animation Toggles")]
    [SerializeField] private bool canRest = true;
    [SerializeField] private bool canWalk = true;
    [SerializeField] private bool canRun = true;
    [SerializeField] private bool canSleep = true;
    [SerializeField] private bool canFlip = true;

    [Header("Death Settings")]
    [SerializeField] private bool canDie = false;
    [SerializeField] private string deadAnimationName = "Dead";

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 1f;
    [SerializeField] private float runSpeed = 2f;
    [SerializeField] private float leftBoundary = -5f;
    [SerializeField] private float rightBoundary = 5f;

    [Header("Speed Curves")]
    [SerializeField] private bool useWalkSpeedCurve = false;
    [SerializeField] private AnimationCurve walkSpeedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
    [SerializeField] private bool useRunSpeedCurve = false;
    [SerializeField] private AnimationCurve runSpeedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
    [Tooltip("How fast (units/sec^2) actual speed lerps toward the target speed of the current state.")]
    [SerializeField] private float speedTransitionRate = 3f;

    [Header("Sleep")]
    [SerializeField] private float minSleepDuration = 2f;
    [SerializeField] private float maxSleepDuration = 5f;

    [Header("Egg")]
    [SerializeField] private GameObject eggPrefab;
    [SerializeField] private int eggLayChance = 5;
    [SerializeField] private Transform eggSpawnPoint;

    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private float moveSpeed = 0f;
    private float moveSpeedTarget = 0f;
    private float moveDirection = 1f;
    private bool isWalking = false;
    private bool isRunning = false;
    private bool isSleeping = false;
    private bool isDead = false;
    private bool paused = false;
    private Coroutine animationLoopCoroutine;
    private List<ActionType> availableActions = new List<ActionType>();
    private ActionType currentAction = ActionType.RestRight;
    private bool isScratching = false;

    public bool Paused
    {
        get => paused;
        set { if (paused == value) return; paused = value; if (animator) animator.enabled = !paused; }
    }
    public bool IsDead => isDead;

    private void Start()
    {
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        BuildAvailableActions();
        animationLoopCoroutine = StartCoroutine(AnimationLoop());
    }

    private void Update()
    {
        if (Paused) return;

        if (!GameManager.battleActive && GameManager.Instance != null && !isDead && canDie && IsBattleOccurredToday())
        {
            if (!PrefsManager.LoadLastBattleVictory() && PrefsManager.LoadBattleCompleted())
            {
                Die();
                return;
            }
        }
        if (isDead && !IsBattleOccurredToday())
        {
            Revive();
            return;
        }

        if (!isSleeping && !isDead)
        {
            float target = moveSpeedTarget;
            if (animator && moveSpeedTarget != 0f)
            {
                float t = animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f;
                if (isWalking && useWalkSpeedCurve)
                    target = moveDirection * walkSpeed * walkSpeedCurve.Evaluate(t);
                else if (isRunning && useRunSpeedCurve)
                    target = moveDirection * runSpeed * runSpeedCurve.Evaluate(t);
            }
            moveSpeed = Mathf.MoveTowards(moveSpeed, target, speedTransitionRate * Time.deltaTime);

            if (moveSpeed != 0f)
            {
                transform.position += new Vector3(moveSpeed * Time.deltaTime, 0, 0);
                CheckBoundary();
            }
        }
    }

    private bool IsBattleOccurredToday()
    {
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        return PrefsManager.LoadCountdownCompletedDate() == today && PrefsManager.LoadBattleTriggered();
    }

    private void CheckBoundary()
    {
        float x = transform.position.x;
        if (x < leftBoundary || x > rightBoundary)
        {
            transform.position = new Vector3(Mathf.Clamp(x, leftBoundary, rightBoundary), transform.position.y, transform.position.z);
            if (canFlip)
            {
                moveSpeed = -moveSpeed;
                moveSpeedTarget = -moveSpeedTarget;
                moveDirection = -moveDirection;
                if (spriteRenderer) spriteRenderer.flipX = !spriteRenderer.flipX;
            }
            else { moveSpeed = 0f; moveSpeedTarget = 0f; }
        }
    }

    public void BuildAvailableActions()
    {
        if (isDead) return;
        availableActions.Clear();
        if (canRest) { availableActions.Add(ActionType.RestRight); if (canFlip) availableActions.Add(ActionType.RestLeft); }
        if (canWalk) { availableActions.Add(ActionType.WalkRight); if (canFlip) availableActions.Add(ActionType.WalkLeft); }
        if (canRun) { availableActions.Add(ActionType.RunRight); if (canFlip) availableActions.Add(ActionType.RunLeft); }
        if (canSleep) { availableActions.Add(ActionType.SleepRight); if (canFlip) availableActions.Add(ActionType.SleepLeft); }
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
            while (Paused) yield return null;
            while (isScratching) yield return null;

            ActionType action = availableActions[UnityEngine.Random.Range(0, availableActions.Count)];

            bool isStoppingAction = action == ActionType.RestRight || action == ActionType.RestLeft ||
                                     action == ActionType.SleepRight || action == ActionType.SleepLeft;
            if (isStoppingAction)
            {
                // Keep the current animation playing and slow down to 0 first,
                // so the new (stopped) animation only starts once movement has fully stopped.
                moveSpeedTarget = 0f;
                while (Mathf.Abs(moveSpeed) > 0.01f)
                {
                    if (Paused) { yield return null; continue; }
                    yield return null;
                }
                moveSpeed = 0f;
            }

            PerformAction(action);
            yield return null;

            if (animator)
            {
                float length = animator.GetCurrentAnimatorStateInfo(0).length;
                if (action == ActionType.SleepRight || action == ActionType.SleepLeft)
                {
                    while (isSleeping) yield return null;
                    yield return new WaitForSeconds(0.1f);
                }
                else yield return new WaitForSeconds(length);
            }
            else yield return new WaitForSeconds(1f);
        }
    }

    private void PerformAction(ActionType action)
    {
        currentAction = action;
        switch (action)
        {
            case ActionType.RestRight: Rest(false); break;
            case ActionType.RestLeft: Rest(true); break;
            case ActionType.WalkRight: Walk(false); break;
            case ActionType.WalkLeft: Walk(true); break;
            case ActionType.RunRight: Run(false); break;
            case ActionType.RunLeft: Run(true); break;
            case ActionType.SleepRight: Sleep(false); break;
            case ActionType.SleepLeft: Sleep(true); break;
        }
    }

    private void SetMovement(float targetSpeed, bool faceLeft)
    {
        bool flipping = spriteRenderer != null && spriteRenderer.flipX != faceLeft;
        moveSpeedTarget = targetSpeed;
        if (flipping) moveSpeed = targetSpeed; // snap instantly on a facing change instead of lerping through the turn
        if (spriteRenderer) spriteRenderer.flipX = faceLeft;
    }

    private void Rest(bool faceLeft) { animator?.Play("Rest"); isWalking = isRunning = false; SetMovement(0f, faceLeft); }
    private void Walk(bool faceLeft) { animator?.Play("Walk"); moveDirection = faceLeft ? 1f : -1f; isWalking = true; isRunning = false; SetMovement(faceLeft ? walkSpeed : -walkSpeed, faceLeft); }
    private void Run(bool faceLeft) { animator?.Play("Run"); moveDirection = faceLeft ? 1f : -1f; isWalking = false; isRunning = true; SetMovement(faceLeft ? runSpeed : -runSpeed, faceLeft); }
    private void Sleep(bool faceLeft) { animator?.Play("Sleep"); isWalking = isRunning = false; isSleeping = true; SetMovement(0f, faceLeft); }

    public void Sleeping()
    {
        if (isSleeping && animator != null && animator.speed != 0f)
        {
            animator.speed = 0f;
            StartCoroutine(PauseSleepAnimation(UnityEngine.Random.Range(minSleepDuration, maxSleepDuration)));
        }
    }

    private IEnumerator PauseSleepAnimation(float duration)
    {
        yield return new WaitForSeconds(duration);
        if (animator) animator.speed = 1f;
        isSleeping = false;
    }

    // Call this from an Animation Event to interrupt with a scratch, then resume whatever was playing.
    public void Scratching()
    {
        if (isDead || isScratching || animator == null) return;
        StartCoroutine(ScratchRoutine());
    }

    private IEnumerator ScratchRoutine()
    {
        isScratching = true;
        moveSpeedTarget = 0f; // don't slide while scratching; existing speed lerp eases it to a stop

        int repeats = UnityEngine.Random.Range(0, 4); // 0-3 inclusive
        for (int i = 0; i < repeats; i++)
        {
            animator.Play("Scratch", 0, 0f); // flipX is left untouched, so it matches whatever facing was already set
            yield return null;
            yield return new WaitForSeconds(animator.GetCurrentAnimatorStateInfo(0).length);
        }

        // Resume the animation that was playing before the scratch interrupted it.
        PerformAction(currentAction);
        yield return null;
        if (currentAction == ActionType.SleepRight || currentAction == ActionType.SleepLeft)
            while (isSleeping) yield return null;
        else
            yield return new WaitForSeconds(animator.GetCurrentAnimatorStateInfo(0).length);

        isScratching = false;
    }

    public void LayAnEgg()
    {
        if (eggPrefab == null || UnityEngine.Random.Range(0, eggLayChance) != 0) return;
        Vector3 spawn = transform.position;
        if (eggSpawnPoint != null)
        {
            Vector3 offset = eggSpawnPoint.localPosition;
            if (spriteRenderer != null && spriteRenderer.flipX) offset.x = -offset.x;
            spawn = transform.TransformPoint(offset);
        }
        GameObject egg = Instantiate(eggPrefab, spawn, Quaternion.identity);
        egg.transform.SetParent(transform.parent);
        EggScript es = egg.GetComponent<EggScript>();
        if (es != null && spriteRenderer != null)
            es.SetSortingOrder(spriteRenderer.sortingLayerID, spriteRenderer.sortingOrder);
    }

    private void Die()
    {
        isDead = true;
        moveSpeed = 0f;
        moveSpeedTarget = 0f;
        isWalking = isRunning = isSleeping = false;
        if (animator != null && !string.IsNullOrEmpty(deadAnimationName))
            animator.Play(deadAnimationName);
    }

    private void Revive()
    {
        if (animationLoopCoroutine != null) { StopCoroutine(animationLoopCoroutine); animationLoopCoroutine = null; }
        isDead = false;
        moveSpeed = 0f;
        moveSpeedTarget = 0f;
        isWalking = isRunning = isSleeping = false;
        if (animator) animator.speed = 1f;
        BuildAvailableActions();
        animationLoopCoroutine = StartCoroutine(AnimationLoop());
    }
}