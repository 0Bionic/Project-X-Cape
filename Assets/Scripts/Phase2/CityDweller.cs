using UnityEngine;

// City dweller AI, built as a finite state machine (FSM).
//
//   Idle --(timer)--> Wander --(arrived)--> Idle
//     \                  |
//      +--(sees player)--+--> Flee --(arrived somewhere safe)--> Idle
//
// Idle   : stand still for a random amount of time.
// Wander : walk to a random free spot near home (path found with A*).
// Flee   : the dweller saw the alien! Alert nearby officers, then run to a spot far from it.
//          The very first time this happens, a red "!" pops up above its head (only once).
//
// Seeing the player uses LineOfSight (distance + view cone + raycast).
// Moving uses PathFollower (A* path + animations).
[RequireComponent(typeof(PathFollower))]
public class CityDweller : MonoBehaviour
{
    enum State { Idle, Wander, Flee }

    [Header("Vision")]
    [SerializeField, Min(0.1f)] float viewDistance = 2.5f;
    [SerializeField, Range(1f, 360f)] float viewAngle = 120f;

    [Header("Wandering")]
    [Tooltip("How far from its starting point the dweller will wander.")]
    [SerializeField, Min(0f)] float wanderRadius = 1.5f;
    [SerializeField, Min(0f)] float minIdleTime = 1.5f;
    [SerializeField, Min(0f)] float maxIdleTime = 4f;

    [Header("Fleeing")]
    [Tooltip("How far the dweller looks for a place to run to.")]
    [SerializeField, Min(0.5f)] float fleeDistance = 3f;
    [Tooltip("Officers within this distance are alerted when the dweller spots the player.")]
    [SerializeField, Min(0.1f)] float alertRadius = 4f;
    [Tooltip("Minimum seconds between two alerts from the same dweller.")]
    [SerializeField, Min(0f)] float alertCooldown = 3f;

    [Header("Exclamation Mark")]
    [Tooltip("How high above the dweller's centre the red '!' appears.")]
    [SerializeField] float exclamationHeight = 0.45f;
    [Tooltip("How many seconds the red '!' stays visible.")]
    [SerializeField, Min(0.1f)] float exclamationDuration = 1f;

    State state;
    PathFollower mover;
    TopDownController player;
    Vector2 home;
    float idleTimer;
    float nextAlertTime;
    bool hasSpottedPlayer; // becomes true the first time we see the player, so the '!' only shows once

    void Awake()
    {
        mover = GetComponent<PathFollower>();
    }

    void Start()
    {
        player = FindAnyObjectByType<TopDownController>();
        home = transform.position;
        ChangeState(State.Idle);
    }

    void Update()
    {
        if (player == null)
            return;

        bool seesPlayer = LineOfSight.CanSee(transform.position, mover.Facing, player.transform.position, viewDistance, viewAngle);
        if (seesPlayer && state != State.Flee)
            ChangeState(State.Flee);

        switch (state)
        {
            case State.Idle:
                idleTimer -= Time.deltaTime;
                if (idleTimer <= 0f)
                    ChangeState(State.Wander);
                break;

            case State.Wander:
                if (!mover.IsMoving)
                    ChangeState(State.Idle);
                break;

            case State.Flee:
                if (!mover.IsMoving)
                    ChangeState(State.Idle); // reached safety, calm down
                break;
        }
    }

    // Everything that should happen once, at the moment we enter a state.
    void ChangeState(State newState)
    {
        state = newState;

        switch (newState)
        {
            case State.Idle:
                mover.Stop();
                idleTimer = Random.Range(minIdleTime, maxIdleTime);
                break;

            case State.Wander:
                if (!mover.MoveTo(PickWanderSpot(), false))
                    ChangeState(State.Idle);
                break;

            case State.Flee:
                // Only the very first time this dweller sees the player.
                if (!hasSpottedPlayer)
                {
                    hasSpottedPlayer = true;
                    ShowExclamationMark();
                    Phase2Audio.PlaySound("DwellerSpotted");
                }

                AlertNearbyOfficers();
                if (!mover.MoveTo(PickFleeSpot(), true))
                    ChangeState(State.Idle);
                break;
        }
    }

    // A random free spot near home, so dwellers don't drift across the whole map.
    Vector2 PickWanderSpot()
    {
        PathGrid grid = PathGrid.Instance;
        if (grid != null && grid.TryGetRandomWalkablePoint(home, wanderRadius, out Vector2 spot))
            return spot;
        return home;
    }

    // Try a few random spots around us and keep the one furthest from the player.
    Vector2 PickFleeSpot()
    {
        Vector2 playerPosition = player.transform.position;
        Vector2 bestSpot = transform.position;
        float bestDistance = -1f;

        PathGrid grid = PathGrid.Instance;
        if (grid == null)
            return bestSpot;

        for (int i = 0; i < 8; i++)
        {
            if (!grid.TryGetRandomWalkablePoint(transform.position, fleeDistance, out Vector2 candidate))
                continue;

            float distanceFromPlayer = Vector2.Distance(candidate, playerPosition);
            if (distanceFromPlayer > bestDistance)
            {
                bestDistance = distanceFromPlayer;
                bestSpot = candidate;
            }
        }

        return bestSpot;
    }

    // Creates a red "!" above the dweller's head and deletes it after a short time.
    // It is a child of the dweller, so it moves with them while they run away.
    void ShowExclamationMark()
    {
        GameObject mark = new GameObject("Exclamation Mark");
        mark.transform.SetParent(transform);
        mark.transform.localPosition = new Vector3(0f, exclamationHeight, 0f);

        // TextMesh shows text in the game world (not on the UI canvas).
        TextMesh text = mark.AddComponent<TextMesh>();
        text.text = "!";
        text.color = Color.red;
        text.fontStyle = FontStyle.Bold;
        text.anchor = TextAnchor.MiddleCenter;
        text.fontSize = 64;          // big font size = sharp letter...
        text.characterSize = 0.04f;  // ...scaled down to fit the small sprites
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Draw the text with its font, and in front of the character sprites.
        MeshRenderer textRenderer = mark.GetComponent<MeshRenderer>();
        textRenderer.material = text.font.material;
        textRenderer.sortingOrder = 100;

        Destroy(mark, exclamationDuration);
    }

    void AlertNearbyOfficers()
    {
        // A dweller that is cornered keeps re-entering Flee, so only shout every few seconds.
        if (Time.time < nextAlertTime)
            return;
        nextAlertTime = Time.time + alertCooldown;

        Collider2D[] nearby = Physics2D.OverlapCircleAll(transform.position, alertRadius);
        foreach (Collider2D collider in nearby)
        {
            NiceOfficer officer = collider.GetComponentInParent<NiceOfficer>();
            if (officer != null)
                officer.Alert(player.transform.position);
        }
    }

    void OnDrawGizmos()
    {
        Vector2 facing = mover != null ? mover.Facing : Vector2.right;
        LineOfSight.DrawViewCone(transform.position, facing, viewDistance, viewAngle, Color.yellow);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, alertRadius);
    }
}
