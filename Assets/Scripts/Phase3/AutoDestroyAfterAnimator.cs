using UnityEngine;

public class AutoDestroyAfterAnimator : MonoBehaviour
{
    [SerializeField, Min(0.05f)] float fallbackMaxLifetime = 1.2f;

    Animator animator;
    float elapsed;

    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= fallbackMaxLifetime)
        {
            Destroy(gameObject);
            return;
        }

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            if (!info.loop && info.normalizedTime >= 1f && elapsed > 0.04f)
                Destroy(gameObject);
        }
    }
}
