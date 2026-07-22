using UnityEngine;

/// <summary>
/// Attach this to your critical hit VFX prefab.
/// It plays the particle system (or animation) on spawn and then self-destructs.
/// </summary>
public class CriticalHitVFX : MonoBehaviour
{
    #region Serialized Fields
    [Header("Lifetime")]
    [Tooltip("How long before this object destroys itself. " +
             "Set this to match the length of your particle effect / animation.")]
    [SerializeField] private float lifetime = 1f;

    [Header("Optional Components")]
    [Tooltip("If left empty the script will search for a ParticleSystem on this GameObject.")]
    [SerializeField] private ParticleSystem particleEffect;

    [Tooltip("If left empty the script will search for an Animator on this GameObject.")]
    [SerializeField] private Animator animator;

    [Tooltip("Animation state name to play on spawn. Leave blank to skip.")]
    [SerializeField] private string playAnimationState = "";
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        // Auto-find components if not assigned in the inspector
        if (particleEffect == null)
            particleEffect = GetComponent<ParticleSystem>();

        if (animator == null)
            animator = GetComponent<Animator>();
    }

    private void Start()
    {
        PlayEffect();
        Destroy(gameObject, lifetime);
    }
    #endregion

    #region VFX Playback
    private void PlayEffect()
    {
        if (particleEffect != null)
        {
            particleEffect.Play();
        }

        if (animator != null && !string.IsNullOrEmpty(playAnimationState))
        {
            animator.Play(playAnimationState, 0, 0f);
        }
    }
    #endregion
}