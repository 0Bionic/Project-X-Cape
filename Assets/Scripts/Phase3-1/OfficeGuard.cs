using System.Collections.Generic;
using UnityEngine;

// Armed Space-Y security guard.
//
//   Patrol --(sees or is shot by Glorb, or another guard raises the alarm)--> Hunt
//   Hunt   --(can see Glorb and is close enough)--> stops, aims, shoots, repeats
//   Hunt   --(hasn't seen Glorb for 'giveUpTime' seconds)--> Patrol
//
// The building is on high alert, so one guard spotting Glorb alerts every guard nearby.
// Walking uses the same A* PathFollower / PathGrid / LineOfSight scripts as Phase 2.
// The cone showing where a guard is looking is Phase 2's TorchLight, on the "Torch" child.
// The "!" mark and the health bar are children of the prefab; this script only shows and hides them.
[RequireComponent(typeof(PathFollower))]
public class OfficeGuard : MonoBehaviour, IDirectionalDamageable
{
    enum State { Patrol, Hunt, Dead }

    static readonly List<OfficeGuard> allGuards = new List<OfficeGuard>();

    [Header("Health")]
    [SerializeField, Min(1f)] float maxHealth = 3f;
    [SerializeField] GameObject healthBar;
    [Tooltip("Red part of the bar. Its pivot is on the left, so scaling X shrinks it.")]
    [SerializeField] Transform healthFill;

    [Header("Patrol")]
    [Tooltip("Empty objects to walk between. Leave empty to stand guard.")]
    [SerializeField] Transform[] patrolPoints;
    [SerializeField, Min(0f)] float waitTime = 1.2f;

    [Header("Senses")]
    [SerializeField, Min(0f)] float viewDistance = 9f;
    [SerializeField, Range(1f, 360f)] float viewAngle = 110f;
    [Tooltip("Guards within this distance are alerted too.")]
    [SerializeField, Min(0f)] float alarmRadius = 9f;
    [SerializeField, Min(0f)] float giveUpTime = 7f;

    [Header("Torch")]
    [SerializeField] TorchLight torch;
    [Tooltip("Colour of the view cone on patrol. The 4th value (alpha) is how see-through it is.")]
    [SerializeField] Color torchColor = new Color(1f, 0.95f, 0.6f, 0.16f);
    [Tooltip("Colour of the view cone once the guard is alerted.")]
    [SerializeField] Color alertTorchColor = new Color(1f, 0.2f, 0.2f, 0.22f);

    [Header("Shooting")]
    [SerializeField] OfficeBullet bulletPrefab;
    [Tooltip("How far in front of the guard, and how high, bullets appear.")]
    [SerializeField] Vector2 muzzleOffset = new Vector2(0.7f, 0.2f);
    [SerializeField, Min(0f)] float shootRange = 7f;
    [Tooltip("Pause before each shot, so the player can react.")]
    [SerializeField, Min(0f)] float aimTime = 0.45f;
    [SerializeField, Min(0f)] float shotCooldown = 0.9f;

    [Header("Feedback")]
    [SerializeField] GameObject alertMark;
    [SerializeField] HitFeedback2D hitFeedback;
    [SerializeField] AudioClip alertClip;
    [SerializeField] AudioClip shootClip;
    [SerializeField] GameObject dropPrefab;

    PathFollower mover;
    Animator animator;
    OfficePlayer player;
    State state;
    float health;
    int patrolIndex;
    Vector2 guardPost;
    Vector2 lastSeenPosition;
    float waitTimer;
    float lastSeenTime;
    float nextPathTime;
    float nextShotTime;
    float aimTimer;

    public bool IsDead => state == State.Dead;

    void OnEnable() { allGuards.Add(this); }
    void OnDisable() { allGuards.Remove(this); }

    void Start()
    {
        mover = GetComponent<PathFollower>();
        animator = GetComponent<Animator>();
        player = FindAnyObjectByType<OfficePlayer>();
        guardPost = transform.position;
        health = maxHealth;
        healthBar.SetActive(false);
        alertMark.SetActive(false);
    }

    void Update()
    {
        if (state == State.Dead || player == null)
            return;

        // Once alerted, guards look all around them instead of only ahead.
        float angle = state == State.Hunt ? 360f : viewAngle;
        bool seesPlayer = player.enabled && LineOfSight.CanSee(
            transform.position, mover.Facing, player.transform.position, viewDistance, angle);

        if (seesPlayer)
        {
            lastSeenPosition = player.transform.position;
            lastSeenTime = Time.time;
            if (state == State.Patrol)
                RaiseAlarm();
        }

        if (state == State.Hunt)
            Hunt(seesPlayer);
        else
            Patrol();

        alertMark.SetActive(state == State.Hunt);
    }

    // LateUpdate runs after every Update, so the torch uses this frame's final facing direction.
    void LateUpdate()
    {
        if (state != State.Dead)
            torch.Draw(mover.Facing, viewDistance, viewAngle, state == State.Hunt ? alertTorchColor : torchColor);
    }

    void Patrol()
    {
        if (mover.IsMoving)
            return;

        waitTimer += Time.deltaTime;
        if (waitTimer < waitTime)
            return;
        waitTimer = 0f;

        if (patrolPoints.Length > 0)
        {
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
            mover.MoveTo(patrolPoints[patrolIndex].position, false);
        }
        else if (Vector2.Distance(transform.position, guardPost) > 0.5f)
        {
            mover.MoveTo(guardPost, false);
        }
        else
        {
            mover.LookTowards(-mover.Facing);
        }
    }

    void Hunt(bool seesPlayer)
    {
        float distance = Vector2.Distance(transform.position, player.transform.position);
        if (seesPlayer && distance <= shootRange)
        {
            mover.Stop();
            mover.LookTowards(player.transform.position - transform.position);

            aimTimer += Time.deltaTime;
            if (aimTimer >= aimTime && Time.time >= nextShotTime)
                Shoot();
            return;
        }

        aimTimer = 0f;

        if (Time.time - lastSeenTime > giveUpTime)
        {
            state = State.Patrol;
            waitTimer = waitTime;
            return;
        }

        // Finding a path is slow-ish, so only do it a few times per second.
        if (Time.time >= nextPathTime)
        {
            nextPathTime = Time.time + 0.35f;
            mover.MoveTo(lastSeenPosition, true);
        }
    }

    void Shoot()
    {
        aimTimer = 0f;
        nextShotTime = Time.time + shotCooldown;
        animator.SetTrigger("Shoot");

        float side = mover.Facing.x < 0f ? -1f : 1f;
        Vector2 start = (Vector2)transform.position + new Vector2(muzzleOffset.x * side, muzzleOffset.y);
        if (Walls.IsLineBlocked(transform.position, start))
            start = transform.position;

        OfficeBullet bullet = Instantiate(bulletPrefab, start, Quaternion.identity);
        bullet.Launch((Vector2)player.transform.position - start);
        UIButtonSFX.PlayClip(shootClip, 0.5f);
    }

    // Alerts this guard and everyone close by.
    void RaiseAlarm()
    {
        AchievementManager.Instance?.RecordDetected();
        UIButtonSFX.PlayClip(alertClip, 0.6f);
        foreach (OfficeGuard guard in allGuards)
        {
            if (Vector2.Distance(transform.position, guard.transform.position) <= alarmRadius)
                guard.HearAlarm(player.transform.position);
        }
    }

    void HearAlarm(Vector2 playerPosition)
    {
        if (state != State.Patrol)
            return;

        state = State.Hunt;
        lastSeenPosition = playerPosition;
        lastSeenTime = Time.time;
        nextPathTime = 0f;
        aimTimer = 0f;
    }

    // Both are called by Ammar's PlayerBullet, through the IDamageable interfaces.
    public void TakeDamage(float damage)
    {
        TakeDamage(damage, transform.position, Vector2.up, false);
    }

    public void TakeDamage(float damage, Vector2 hitPoint, Vector2 hitDirection, bool isMelee)
    {
        // Guards can only be shot, so melee hits are ignored.
        if (state == State.Dead || isMelee)
            return;

        health -= damage;
        healthBar.SetActive(true);
        healthFill.localScale = new Vector3(Mathf.Clamp01(health / maxHealth), 1f, 1f);
        hitFeedback.PlayHit(hitPoint, hitDirection, health <= 0f);

        if (health <= 0f)
            Die();
        else if (state == State.Patrol)
            RaiseAlarm();
    }

    void Die()
    {
        state = State.Dead;
        if (GameStats.Instance != null)
            GameStats.Instance.AddOfficerDefeated();
        mover.Stop();
        GetComponent<Collider2D>().enabled = false;
        healthBar.SetActive(false);
        alertMark.SetActive(false);
        torch.gameObject.SetActive(false);
        animator.SetTrigger("Dead");

        if (dropPrefab != null)
            Instantiate(dropPrefab, transform.position, Quaternion.identity);
        Destroy(gameObject, 1.6f);
    }

    void OnDrawGizmosSelected()
    {
        Vector2 facing = mover != null ? mover.Facing : Vector2.right;
        LineOfSight.DrawViewCone(transform.position, facing, viewDistance, viewAngle, Color.red);
    }
}
