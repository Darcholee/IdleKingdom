using UnityEngine;

public class CriticalHitVFX : MonoBehaviour
{
    [SerializeField] private float lifetime = 1f;

    private void Start()
    {
        ParticleSystem particleEffect = GetComponent<ParticleSystem>();

        particleEffect.Play();

        Destroy(gameObject, lifetime);
    }
}