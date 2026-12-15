using UnityEngine;

// N.I.C.E. officer AI, built as a finite state machine (FSM).
//
//   Patrol --(sees player)--> Chase --(lost sight)--> Search --(time up)--> Patrol
//      ^                        |                       |
//      |                        +--(close enough)--> Catch
//      +--- a City Dweller can also send us straight to Search with Alert()
//
// Patrol : walk between patrol points, or guard the spawn point and turn around now and then.
// Chase  : run at the player. The A* path is recalculated every 'repathInterval' seconds.
// Search : run to where the player was last seen, look around, then give up.
// Catch  : play the attack animation, tell the player they've been caught, pause, then go back to Search.
//
// Seeing the player uses LineOfSight (distance + view cone + raycast).
// Moving uses PathFollower (A* path + animations).
// The view cone is shown in the game by TorchLight (yellow normally, red while chasing).
//
// Officers can't shoot back: their only way to stop the player is catching them.
// Officers have health: Glorb's bullets (PlayerBullet) call TakeDamage, and at 0 health the officer dies.
[RequireComponent(typeof(PathFollower))]
public class NiceOfficer : MonoBehaviour, IDirectionalDamageable
{
    enum State { Patrol, Chase, Search, Catch }

    [Header("Health")]
    [SerializeField, Min(1)] int maxHealth = 3;
    [Tooltip("The Health Bar child of this prefab.")]
    [SerializeField] HealthBar healthBar;

    [Header("Vision")]
    [SerializeField, Min(0.1f)] float viewDistance = 3f;
    [SerializeField, Range(1f, 360f)] float viewAngle = 90f;

    [Header("Torch Light")]
    [Tooltip("The Torch child of this prefab.")]
    [SerializeField] TorchLight torch;
    [Tooltip("Colour of the view cone normally. The 4th value (alpha) is how see-through it is.")]
    [SerializeField] Color torchColor = new Color(1f, 0.95f, 0.6f, 0.25f);
    [Tooltip("Colour of the view cone while chasing the player.")]
    [SerializeField] Color chaseTorchColor = new Color(1f, 0.2f, 0.2f, 0.3f);

    [Header("Patrol")]
    [Tooltip("Points to walk between. Leave empty to guard the spawn point instead.")]
    [SerializeField] Transform[] patrolPoints;
    [Tooltip("Seconds to wait at each patrol point. Guards turn around this often.")]
    [SerializeField, Min(0f)] float waitTime = 2f;

    [Header("Chase / Search")]
    [Tooltip("How often (seconds) to recalculate the A* path while chasing.")]
    [SerializeField, Min(0.05f)] float repathInterval = 0.3f;
    [Tooltip("The player is caught when they get this close to the officer.")]
    [SerializeField, Min(0.05f)] float catchDistance = 0.25f;
    [Tooltip("How long to look around the last known position before going back to patrol.")]
    [SerializeField, Min(0f)] float searchTime = 4f;
    [Tooltip("Pause after catching the player, so they can get away.")]
    [SerializeField, Min(0f)] float catchPause = 1.5f;

    [Header("Sounds")]
    [SerializeField] AudioClip alertClip;
    [SerializeField] AudioClip hitClip;
    [SerializeField] AudioClip defeatedClip;

    State state;
    PathFollower mover;
    Animator animator;
    TopDownController player;
    float health;

    Vector2 guardPost;              // where we spawned
    int patrolIndex;
    Vector2 lastKnownPlayerPosition;
    float waitTimer;
    float searchTimer;
    float nextRepathTime;

    void Awake()
    {
        mover = GetComponent<PathFollower>();
        animator = GetComponent<Animator>();
    }

    void Start()
    {
        player = FindAnyObjectByType<TopDownController>();
        guardPost = transform.position;

        health = maxHealth;
        healthBar.SetFraction(1f);

        ChangeState(State.Patrol);
    }

    // Called by PlayerBullet, through the IDamageable interfaces from Phase 3.
    // Officers can only be shot, so melee hits are ignored.
    public void TakeDamage(float amount, Vector2 hitPoint, Vector2 hitDirection, bool isMelee)
    {
        if (!isMelee)
            TakeDamage(amount);
    }

    public void TakeDamage(float amount)
    {
        if (health <= 0)
            return; // already dead

        health -= amount;
        healthBar.SetFraction(health / maxHealth);

        if (health <= 0)
            Die();
        else
            UIButtonSFX.PlayClip(hitClip, 0.7f);
    }

    void Die()
    {
        UIButtonSFX.PlayClip(defeatedClip, 1f);
        if (GameStats.Instance != null)
            GameStats.Instance.AddOfficerDefeated();
        Destroy(gameObject); // also removes the torch light and health bar, because they are our children
    }

    // LateUpdate runs after every Update, so the light uses this frame's final facing direction.
    void LateUpdate()
    {
        Color color = state == State.Chase ? chaseTorchColor : torchColor;
        torch.Draw(mover.Facing, viewDistance, viewAngle, color);
    }

    void Update()
    {
        if (player == null)
            return;

        if (state == State.Catch)
        {
            UpdateCatch();
            return;
        }

        Vector2 playerPosition = player.transform.position;
        bool seesPlayer = LineOfSight.CanSee(transform.position, mover.Facing, playerPosition, viewDistance, viewAngle);

        if (seesPlayer)
        {
            lastKnownPlayerPosition = playerPosition;
            if (state != State.Chase)
                ChangeState(State.Chase);
        }

        switch (state)
        {
            case State.Patrol: UpdatePatrol(); break;
            case State.Chase:  UpdateChase(seesPlayer); break;
            case State.Search: UpdateSearch(); break;
        }
    }

    // Called by a CityDweller that spotted the player nearby.
    public void Alert(Vector2 playerPosition)
    {
        if (state == State.Chase || state == State.Catch)
            return;

        AchievementManager.Instance?.RecordDetected();
        lastKnownPlayerPosition = playerPosition;
        ChangeState(State.Search);
    }

    // Everything that should happen once, at the moment we enter a state.
    void ChangeState(State newState)
    {
        state = newState;
        waitTimer = 0f;

        switch (newState)
        {
            case State.Patrol:
                // Head back to our route (or our post) at walking speed.
                mover.MoveTo(GetPatrolTarget(), false);
                break;

            case State.Chase:
                nextRepathTime = 0f; // make a path straight away
                AchievementManager.Instance?.RecordDetected();
                UIButtonSFX.PlayClip(alertClip, 0.7f);
                break;

            case State.Search:
                searchTimer = 0f;
                mover.MoveTo(lastKnownPlayerPosition, true);
                break;

            case State.Catch:
                AchievementManager.Instance?.RecordDetected();
                mover.Stop();
                if (animator != null)
                    animator.SetTrigger("Catch");
                player.CaughtByOfficer(transform.position);
                break;
        }
    }

    void UpdatePatrol()
    {
        if (mover.IsMoving)
            return;

        // Reached the point: wait a bit before doing anything.
        waitTimer += Time.deltaTime;
        if (waitTimer < waitTime)
            return;
        waitTimer = 0f;

        if (patrolPoints != null && patrolPoints.Length > 0)
        {
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
            mover.MoveTo(GetPatrolTarget(), false);
        }
        else
        {
            // Guarding: turn around so the view cone covers the other side too.
            mover.LookTowards(-mover.Facing);
        }
    }

    void UpdateChase(bool seesPlayer)
    {
        if (IsCloseEnoughToCatch())
        {
            ChangeState(State.Catch);
            return;
        }

        if (!seesPlayer)
        {
            // Lost them (e.g. they went round a corner). Go to where we last saw them.
            ChangeState(State.Search);
            return;
        }

        // Recalculating A* every frame would be wasteful, so do it on a timer.
        if (Time.time >= nextRepathTime)
        {
            nextRepathTime = Time.time + repathInterval;
            mover.MoveTo(player.transform.position, true);
        }
    }

    void UpdateSearch()
    {
        if (IsCloseEnoughToCatch())
        {
            ChangeState(State.Catch);
            return;
        }

        if (mover.IsMoving)
            return;

        // Arrived at the last known position: look left and right, then give up.
        searchTimer += Time.deltaTime;
        waitTimer += Time.deltaTime;
        if (waitTimer >= 1f)
        {
            waitTimer = 0f;
            mover.LookTowards(-mover.Facing);
        }

        if (searchTimer >= searchTime)
            ChangeState(State.Patrol);
    }

    // The player lost a heart but may still be alive, so carry on after a short pause.
    void UpdateCatch()
    {
        waitTimer += Time.deltaTime;
        if (waitTimer < catchPause)
            return;

        lastKnownPlayerPosition = player.transform.position;
        ChangeState(State.Search);
    }

    Vector2 GetPatrolTarget()
    {
        if (patrolPoints != null && patrolPoints.Length > 0 && patrolPoints[patrolIndex] != null)
            return patrolPoints[patrolIndex].position;
        return guardPost;
    }

    bool IsCloseEnoughToCatch()
    {
        float distance = Vector2.Distance(transform.position, player.transform.position);
        return distance <= catchDistance;
    }

    // Touching the player also counts as catching them.
    // The officer's collider is a trigger, so it doesn't physically block the player;
    // Unity calls this method when the player walks into it instead.
    void OnTriggerEnter2D(Collider2D other)
    {
        if (state == State.Catch || player == null)
            return;

        if (other.GetComponentInParent<TopDownController>() == player)
            ChangeState(State.Catch);
    }

    void OnDrawGizmos()
    {
        Vector2 facing = mover != null ? mover.Facing : Vector2.right;
        Color coneColor = state == State.Chase ? Color.red : new Color(1f, 0.6f, 0f);
        LineOfSight.DrawViewCone(transform.position, facing, viewDistance, viewAngle, coneColor);
    }
}
