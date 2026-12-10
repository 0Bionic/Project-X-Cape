using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public class CrumblingLedge : MonoBehaviour
{
    [SerializeField, Min(0f)] float timeToBreak = 0.75f;
    [SerializeField, Min(0.01f)] float respawnTime = 3f;

    [Header("Native Animation")]
    [SerializeField] Animator platformAnimator;
    [SerializeField] AnimationClip warningAnimation;

    enum State { Ready, Crumbling, Hidden }

    static readonly int StateParameter = Animator.StringToHash("State");
    static readonly int WarningSpeedParameter = Animator.StringToHash("WarningSpeed");

    Collider2D ledgeCollider;
    State state;
    float timer;

    void Awake()
    {
        ledgeCollider = GetComponent<Collider2D>();
        ledgeCollider.isTrigger = false;

        if (platformAnimator == null || warningAnimation == null)
        {
            Debug.LogError("Assign the crumbling platform Animator and warning animation.", this);
            enabled = false;
            return;
        }

        platformAnimator.SetInteger(StateParameter, (int)State.Ready);
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        TryStartCrumbling(collision);
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        TryStartCrumbling(collision);
    }

    void TryStartCrumbling(Collision2D collision)
    {
        if (state != State.Ready)
            return;

        if (collision.collider.GetComponentInParent<Phase1Controller>() == null)
            return;

        // A downward contact normal on the ledge means the player is on top.
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y < -0.5f)
            {
                state = State.Crumbling;
                timer = timeToBreak;
                platformAnimator.SetFloat(
                    WarningSpeedParameter,
                    warningAnimation.length / Mathf.Max(timeToBreak, 0.0001f));
                platformAnimator.SetInteger(StateParameter, (int)state);
                return;
            }
        }
    }

    void Update()
    {
        if (state == State.Ready)
            return;

        timer -= Time.deltaTime;

        if (state == State.Crumbling)
        {
            if (timer <= 0f)
            {
                state = State.Hidden;
                timer = respawnTime;
                ledgeCollider.enabled = false;
                platformAnimator.SetInteger(StateParameter, (int)state);
            }
        }
        else if (timer <= 0f)
        {
            state = State.Ready;
            ledgeCollider.enabled = true;
            platformAnimator.SetInteger(StateParameter, (int)state);
        }
    }
}
