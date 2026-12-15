using UnityEngine;

public class LowHpVignetteUI : MonoBehaviour
{
    static readonly int AnimIsLowHpHash = Animator.StringToHash("IsLowHp");

    [SerializeField] PlayerHealth playerHealth;
    [SerializeField] Animator vignetteAnimator;

    void Awake()
    {
        if (vignetteAnimator == null)
            vignetteAnimator = GetComponent<Animator>();
    }

    void Start()
    {
        if (playerHealth == null)
            playerHealth = FindAnyObjectByType<PlayerHealth>();

        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += HandleHealthChanged;
            playerHealth.OnPlayerDied += HandlePlayerDied;
            HandleHealthChanged(playerHealth.CurrentHearts, playerHealth.MaxHearts);
        }
        else
        {
            SetLowHp(false);
        }
    }

    void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= HandleHealthChanged;
            playerHealth.OnPlayerDied -= HandlePlayerDied;
        }
    }

    void HandleHealthChanged(int current, int max)
    {
        bool isLow = playerHealth != null && !playerHealth.IsDead && current == 1;
        SetLowHp(isLow);
    }

    void HandlePlayerDied()
    {
        SetLowHp(false);
    }

    void SetLowHp(bool isLow)
    {
        if (vignetteAnimator != null)
            vignetteAnimator.SetBool(AnimIsLowHpHash, isLow);
    }
}
