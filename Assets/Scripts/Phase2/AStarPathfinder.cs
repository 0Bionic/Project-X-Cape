using System.Collections.Generic;
using UnityEngine;

// A* search over the cells of a PathGrid.
//
// For every cell we keep two numbers:
//   g = the real cost of the cheapest route found so far from the start to this cell
//   h = a guess (heuristic) of the remaining cost from this cell to the goal
//   f = g + h
// A* always expands the open cell with the smallest f. Because h never over-estimates
// the real remaining cost, the first time we pop the goal we have the shortest path.
//
// After A* finds the cell-by-cell path, SmoothPath uses circle casts to cut corners
// wherever the NPC can walk in a straight line, so movement doesn't look "grid-like".
public static class AStarPathfinder
{
    const float StraightCost = 1f;
    const float DiagonalCost = 1.4142f; // square root of 2

    // The 8 neighbours of a cell: 4 straight, then 4 diagonal.
    static readonly Vector2Int[] Directions =
    {
        new Vector2Int(0, 1), new Vector2Int(0, -1), new Vector2Int(1, 0), new Vector2Int(-1, 0),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
    };

    // Returns a list of world positions to walk through (not including the start),
    // or null if there is no path.
    public static List<Vector2> FindPath(PathGrid grid, Vector2 startPosition, Vector2 goalPosition)
    {
        // Step 1: turn the world positions into grid cells (moving off walls if needed).
        if (!grid.TryGetNearestWalkableCell(grid.WorldToCell(startPosition), out Vector2Int start))
            return null;
        if (!grid.TryGetNearestWalkableCell(grid.WorldToCell(goalPosition), out Vector2Int goal))
            return null;

        // Step 2: the A* search.
        List<Vector2Int> openSet = new List<Vector2Int>();              // found, not yet expanded
        HashSet<Vector2Int> closedSet = new HashSet<Vector2Int>();      // already expanded
        Dictionary<Vector2Int, Vector2Int> cameFrom = new Dictionary<Vector2Int, Vector2Int>();
        Dictionary<Vector2Int, float> gCost = new Dictionary<Vector2Int, float>();
        Dictionary<Vector2Int, float> fCost = new Dictionary<Vector2Int, float>();

        openSet.Add(start);
        gCost[start] = 0f;
        fCost[start] = Heuristic(start, goal);

        while (openSet.Count > 0)
        {
            Vector2Int current = GetLowestFCost(openSet, fCost);

            if (current == goal)
            {
                List<Vector2> cellPath = BuildPath(grid, cameFrom, goal);
                return SmoothPath(cellPath, startPosition, grid.AgentRadius);
            }

            openSet.Remove(current);
            closedSet.Add(current);

            foreach (Vector2Int direction in Directions)
            {
                Vector2Int neighbour = current + direction;

                if (!grid.IsWalkable(neighbour) || closedSet.Contains(neighbour))
                    continue;

                bool isDiagonal = direction.x != 0 && direction.y != 0;
                if (isDiagonal && !CanMoveDiagonally(grid, current, direction))
                    continue;

                float newG = gCost[current] + (isDiagonal ? DiagonalCost : StraightCost);

                // Already found a cheaper (or equal) way to reach this neighbour? Skip it.
                bool alreadyInOpenSet = gCost.ContainsKey(neighbour);
                if (alreadyInOpenSet && newG >= gCost[neighbour])
                    continue;

                // This is the best route to the neighbour so far: remember it.
                cameFrom[neighbour] = current;
                gCost[neighbour] = newG;
                fCost[neighbour] = newG + Heuristic(neighbour, goal);

                if (!alreadyInOpenSet)
                    openSet.Add(neighbour);
            }
        }

        return null; // open set ran out: the goal can't be reached
    }

    // "Octile distance": the exact cost to reach the goal on an empty 8-direction grid.
    // Walk diagonally until lined up with the goal, then walk straight.
    static float Heuristic(Vector2Int from, Vector2Int to)
    {
        int dx = Mathf.Abs(from.x - to.x);
        int dy = Mathf.Abs(from.y - to.y);
        int diagonalSteps = Mathf.Min(dx, dy);
        int straightSteps = Mathf.Max(dx, dy) - diagonalSteps;
        return diagonalSteps * DiagonalCost + straightSteps * StraightCost;
    }

    static Vector2Int GetLowestFCost(List<Vector2Int> openSet, Dictionary<Vector2Int, float> fCost)
    {
        Vector2Int best = openSet[0];
        for (int i = 1; i < openSet.Count; i++)
        {
            if (fCost[openSet[i]] < fCost[best])
                best = openSet[i];
        }
        return best;
    }

    // Only allow a diagonal step if both straight cells beside it are free,
    // so NPCs never squeeze through the corner where two walls meet.
    static bool CanMoveDiagonally(PathGrid grid, Vector2Int from, Vector2Int direction)
    {
        Vector2Int sideA = new Vector2Int(from.x + direction.x, from.y);
        Vector2Int sideB = new Vector2Int(from.x, from.y + direction.y);
        return grid.IsWalkable(sideA) && grid.IsWalkable(sideB);
    }

    // Follow the cameFrom links backwards from the goal, then reverse the list.
    static List<Vector2> BuildPath(PathGrid grid, Dictionary<Vector2Int, Vector2Int> cameFrom, Vector2Int goal)
    {
        List<Vector2> path = new List<Vector2>();
        Vector2Int cell = goal;
        path.Add(grid.CellToWorld(cell));

        while (cameFrom.ContainsKey(cell))
        {
            cell = cameFrom[cell];
            path.Add(grid.CellToWorld(cell));
        }

        path.Reverse();
        return path;
    }

    // Path smoothing with circle casts ("string pulling").
    // Starting from where the NPC stands, keep looking further along the path. As soon as a
    // point can't be reached in a straight line, the point just before it becomes a corner
    // we must walk to. Everything in between is skipped.
    static List<Vector2> SmoothPath(List<Vector2> cellPath, Vector2 startPosition, float agentRadius)
    {
        List<Vector2> smoothPath = new List<Vector2>();
        Vector2 lastCorner = startPosition;

        for (int i = 1; i < cellPath.Count; i++)
        {
            if (Walls.IsWideLineBlocked(lastCorner, cellPath[i], agentRadius))
            {
                lastCorner = cellPath[i - 1];
                smoothPath.Add(lastCorner);
            }
        }

        smoothPath.Add(cellPath[cellPath.Count - 1]); // always end at the goal
        return smoothPath;
    }
}
