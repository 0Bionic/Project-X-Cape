using System.Collections.Generic;
using UnityEngine;

// The "legs" of an NPC. Other scripts (CityDweller, NiceOfficer) decide WHERE to go;
// this script asks A* for a path there, walks along it, and keeps the sprite and
// animations in sync with the movement.
//
// Animator parameters it sets every frame:
//   Speed     (float) - how fast we are actually moving. ~0 means Idle.
//   IsRunning (bool)  - true when moving at runSpeed (Run animation), false for Walk.
[RequireComponent(typeof(Rigidbody2D))]
public class PathFollower : MonoBehaviour
{
    [SerializeField, Min(0f)] float walkSpeed = 0.8f;
    [SerializeField, Min(0f)] float runSpeed = 1.5f;
    [Tooltip("How close we need to get to a waypoint before moving on to the next one.")]
    [SerializeField, Min(0.01f)] float waypointReachedDistance = 0.05f;

    Rigidbody2D body;
    Animator animator;
    SpriteRenderer spriteRenderer;

    List<Vector2> path = new List<Vector2>();
    int nextWaypoint;
    bool running;

    // The direction the NPC is looking. Used for the view cone.
    public Vector2 Facing { get; private set; } = Vector2.right;

    // True while there are still waypoints left to walk to.
    public bool IsMoving => nextWaypoint < path.Count;

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        // Kinematic = moved by our code, not pushed around by physics forces.
        // Touching the player is still reported (officers use this for catching).
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;

        if (spriteRenderer != null && spriteRenderer.flipX)
            Facing = Vector2.left;
    }

    // Find a path to 'destination' with A* and start walking (or running) along it.
    // Returns false if there is no way to get there.
    public bool MoveTo(Vector2 destination, bool run)
    {
        running = run;

        // Already standing there? Nothing to do.
        const float alreadyThereDistance = 0.15f;
        if (Vector2.Distance(body.position, destination) <= alreadyThereDistance)
        {
            Stop();
            return true;
        }

        PathGrid grid = PathGrid.Instance;
        if (grid == null)
        {
            Debug.LogWarning("PathFollower: there is no PathGrid in the scene.", this);
            Stop();
            return false;
        }

        List<Vector2> newPath = AStarPathfinder.FindPath(grid, body.position, destination);
        if (newPath == null)
        {
            Stop();
            return false;
        }

        path = newPath;
        nextWaypoint = 0;
        return true;
    }

    public void Stop()
    {
        path.Clear();
        nextWaypoint = 0;
        body.linearVelocity = Vector2.zero;
    }

    public void LookTowards(Vector2 direction)
    {
        if (direction.sqrMagnitude > 0.0001f)
            Facing = direction.normalized;
    }

    void FixedUpdate()
    {
        if (!IsMoving)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 toWaypoint = path[nextWaypoint] - body.position;
        float speed = running ? runSpeed : walkSpeed;
        float stepThisFrame = speed * Time.fixedDeltaTime;

        // Close enough to this waypoint? Aim for the next one from the next physics step.
        if (toWaypoint.magnitude <= waypointReachedDistance + stepThisFrame)
        {
            nextWaypoint++;
            if (!IsMoving)
                body.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 direction = toWaypoint.normalized;
        body.linearVelocity = direction * speed;
        Facing = direction;
    }

    void Update()
    {
        // Sprites face right by default, so flip them when looking left.
        if (spriteRenderer != null && Mathf.Abs(Facing.x) > 0.01f)
            spriteRenderer.flipX = Facing.x < 0f;

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.SetFloat("Speed", body.linearVelocity.magnitude);
            animator.SetBool("IsRunning", running);
        }
    }

    // Draws the current path in the Scene view (cyan line + dots at each corner).
    void OnDrawGizmos()
    {
        if (!IsMoving)
            return;

        Gizmos.color = Color.cyan;
        Vector2 previous = transform.position;
        for (int i = nextWaypoint; i < path.Count; i++)
        {
            Gizmos.DrawLine(previous, path[i]);
            Gizmos.DrawWireSphere(path[i], 0.04f);
            previous = path[i];
        }
    }
}
