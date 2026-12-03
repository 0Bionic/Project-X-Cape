using UnityEngine;

// Every physics question the Phase 2 AI asks about the level goes through this class.
//
// The rule for what counts as a "wall" is simple: any solid collider that never moves.
//   - Buildings and the city bounds are walls (they have a collider but no Rigidbody2D).
//   - The player and the NPCs are NOT walls (they have a Rigidbody2D because they move).
// Because of this rule we don't need a special layer for the buildings.
public static class Walls
{
    public static bool IsWall(Collider2D collider)
    {
        if (collider == null || collider.isTrigger)
            return false;

        Rigidbody2D body = collider.attachedRigidbody;
        return body == null || body.bodyType == RigidbodyType2D.Static;
    }

    // Is there a wall touching this circle? Used to decide which grid cells are walkable.
    public static bool IsAreaBlocked(Vector2 center, float radius)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius);
        foreach (Collider2D hit in hits)
        {
            if (IsWall(hit))
                return true;
        }
        return false;
    }

    // Raycast: shoot a thin ray from 'from' to 'to'. Blocked if the ray hits a wall.
    // Used for line of sight ("can I see the player?").
    public static bool IsLineBlocked(Vector2 from, Vector2 to)
    {
        Vector2 direction = to - from;
        float distance = direction.magnitude;
        if (distance < 0.0001f)
            return false;

        RaycastHit2D[] hits = Physics2D.RaycastAll(from, direction / distance, distance);
        foreach (RaycastHit2D hit in hits)
        {
            if (IsWall(hit.collider))
                return true;
        }
        return false;
    }

    // How far a ray can travel from 'from' in 'direction' before it hits a wall.
    // Returns maxDistance if there is no wall in the way.
    // Used by TorchLight so the officers' light stops at buildings.
    public static float DistanceToWall(Vector2 from, Vector2 direction, float maxDistance)
    {
        float closest = maxDistance;

        RaycastHit2D[] hits = Physics2D.RaycastAll(from, direction, maxDistance);
        foreach (RaycastHit2D hit in hits)
        {
            if (IsWall(hit.collider) && hit.distance < closest)
                closest = hit.distance;
        }
        return closest;
    }

    // Circle cast: like a raycast, but the ray is as thick as the NPC's body.
    // Used to shorten A* paths: if the NPC's whole body fits along a straight line,
    // it can walk straight there instead of following every grid cell.
    public static bool IsWideLineBlocked(Vector2 from, Vector2 to, float radius)
    {
        Vector2 direction = to - from;
        float distance = direction.magnitude;
        if (distance < 0.0001f)
            return false;

        RaycastHit2D[] hits = Physics2D.CircleCastAll(from, radius, direction / distance, distance);
        foreach (RaycastHit2D hit in hits)
        {
            if (IsWall(hit.collider))
                return true;
        }
        return false;
    }
}
