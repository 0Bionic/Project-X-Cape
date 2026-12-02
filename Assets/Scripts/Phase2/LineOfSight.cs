using UnityEngine;

// "Can this NPC see the target?"
// Three checks, cheapest first. The target is seen only if all three pass:
//   1. Distance - is the target within viewDistance?
//   2. Angle    - is the target inside the view cone (viewAngle wide, centred on 'facing')?
//   3. Raycast  - does a straight ray from the eyes reach the target without hitting a wall?
public static class LineOfSight
{
    public static bool CanSee(Vector2 eyes, Vector2 facing, Vector2 target, float viewDistance, float viewAngle)
    {
        Vector2 toTarget = target - eyes;
        float distance = toTarget.magnitude;

        // 1. Distance check
        if (distance > viewDistance)
            return false;

        // 2. View cone check (half the angle on each side of where we are facing)
        if (distance > 0.001f && Vector2.Angle(facing, toTarget) > viewAngle * 0.5f)
            return false;

        // 3. Raycast check
        bool blocked = Walls.IsLineBlocked(eyes, target);

        // Shows the ray in the Scene view while playing: green = seen, red = blocked by a wall.
        Debug.DrawLine(eyes, target, blocked ? Color.red : Color.green);

        return !blocked;
    }

    // Older version kept so other scripts (e.g. Phase 3 MiniBoss) still work.
    // It works out the facing direction from whether the sprite is flipped.
    public static bool CanSee(Transform viewer, Transform target, float viewDistance, float viewAngle)
    {
        if (viewer == null || target == null)
            return false;

        Vector2 facing = Vector2.right;
        SpriteRenderer sprite = viewer.GetComponentInChildren<SpriteRenderer>();
        if (sprite != null && sprite.flipX)
            facing = Vector2.left;

        return CanSee(viewer.position, facing, target.position, viewDistance, viewAngle);
    }

    // Draws the view cone in the Scene view. Call this from OnDrawGizmos.
    public static void DrawViewCone(Vector2 eyes, Vector2 facing, float viewDistance, float viewAngle, Color color)
    {
        Gizmos.color = color;

        Vector2 leftEdge = Rotate(facing, viewAngle * 0.5f) * viewDistance;
        Vector2 rightEdge = Rotate(facing, -viewAngle * 0.5f) * viewDistance;
        Gizmos.DrawLine(eyes, eyes + leftEdge);
        Gizmos.DrawLine(eyes, eyes + rightEdge);

        // Approximate the curved edge of the cone with short straight lines.
        const int segments = 12;
        Vector2 previous = eyes + rightEdge;
        for (int i = 1; i <= segments; i++)
        {
            float angle = -viewAngle * 0.5f + viewAngle * i / segments;
            Vector2 next = eyes + Rotate(facing, angle) * viewDistance;
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }

    // Turns a direction by 'degrees' (positive = anticlockwise). Also used by TorchLight.
    public static Vector2 Rotate(Vector2 vector, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        return new Vector2(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos).normalized;
    }
}
