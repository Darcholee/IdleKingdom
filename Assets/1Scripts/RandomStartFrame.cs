using UnityEngine;

public class RandomStartFrame : MonoBehaviour
{
    void Start()
    {
        Animator anim = GetComponent<Animator>();

        anim.Play(0, -1, Random.value);
    }
}