using UnityEngine;

// Splits the Phase 2 map into a grid of small square cells and remembers which cells
// an NPC can stand on. A* (see AStarPathfinder) searches over these cells.
//
// A cell is "walkable" if a circle the size of an NPC, placed at the cell's centre,
// does not touch any wall. Put exactly one PathGrid in the scene.
public class PathGrid : MonoBehaviour
{
    public static PathGrid Instance { get; private set; }

    [Tooltip("The map sprite. The grid covers exactly the area of this sprite.")]
    [SerializeField] SpriteRenderer mapArea;
    [Tooltip("Width of one grid cell in world units. Smaller = more accurate paths but slower searches.")]
    [SerializeField, Min(0.05f)] float cellSize = 0.2f;
    [Tooltip("Roughly half the width of an NPC. Cells closer than this to a wall are blocked.")]
    [SerializeField, Min(0.01f)] float agentRadius = 0.12f;
    [Tooltip("Draw blocked cells in red in the Scene view when this object is selected.")]
    [SerializeField] bool drawGrid = true;

    bool[,] walkable;   // walkable[x, y] is true if cell (x, y) is free
    int width;          // number of cells across
    int height;         // number of cells up
    Vector2 origin;     // world position of the bottom-left corner of cell (0, 0)

    public float AgentRadius => agentRadius;

    void Awake()
    {
        Instance = this;
        BuildGrid();
    }

    public void BuildGrid()
    {
        Bounds area;
        if (mapArea != null)
            area = mapArea.bounds;
        else
            area = new Bounds(transform.position, new Vector3(20f, 12f, 0f));

        origin = area.min;
        width = Mathf.CeilToInt(area.size.x / cellSize);
        height = Mathf.CeilToInt(area.size.y / cellSize);
        walkable = new bool[width, height];

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                Vector2 cellCenter = CellToWorld(new Vector2Int(x, y));
                walkable[x, y] = !Walls.IsAreaBlocked(cellCenter, agentRadius);
            }
        }
    }

    // ---------- Converting between world positions and cells ----------

    public Vector2Int WorldToCell(Vector2 worldPosition)
    {
        int x = Mathf.FloorToInt((worldPosition.x - origin.x) / cellSize);
        int y = Mathf.FloorToInt((worldPosition.y - origin.y) / cellSize);
        return new Vector2Int(x, y);
    }

    public Vector2 CellToWorld(Vector2Int cell)
    {
        float x = origin.x + (cell.x + 0.5f) * cellSize;
        float y = origin.y + (cell.y + 0.5f) * cellSize;
        return new Vector2(x, y);
    }

    // ---------- Questions about cells ----------

    public bool IsInsideGrid(Vector2Int cell)
    {
        return cell.x >= 0 && cell.x < width && cell.y >= 0 && cell.y < height;
    }

    public bool IsWalkable(Vector2Int cell)
    {
        return IsInsideGrid(cell) && walkable[cell.x, cell.y];
    }

    // If 'cell' is blocked (e.g. the player is hugging a wall), look in growing square
    // rings around it until we find a free cell.
    public bool TryGetNearestWalkableCell(Vector2Int cell, out Vector2Int result)
    {
        const int maxRings = 10;
        for (int ring = 0; ring <= maxRings; ring++)
        {
            for (int dx = -ring; dx <= ring; dx++)
            {
                for (int dy = -ring; dy <= ring; dy++)
                {
                    bool onRingEdge = Mathf.Abs(dx) == ring || Mathf.Abs(dy) == ring;
                    if (!onRingEdge)
                        continue;

                    Vector2Int candidate = new Vector2Int(cell.x + dx, cell.y + dy);
                    if (IsWalkable(candidate))
                    {
                        result = candidate;
                        return true;
                    }
                }
            }
        }

        result = cell;
        return false;
    }

    // Picks a random free spot within 'radius' of 'center'. Used for wandering and fleeing.
    public bool TryGetRandomWalkablePoint(Vector2 center, float radius, out Vector2 point)
    {
        const int attempts = 20;
        for (int i = 0; i < attempts; i++)
        {
            Vector2 candidate = center + Random.insideUnitCircle * radius;
            Vector2Int cell = WorldToCell(candidate);
            if (IsWalkable(cell))
            {
                point = CellToWorld(cell);
                return true;
            }
        }

        point = center;
        return false;
    }

    // ---------- Debug drawing ----------

    void OnValidate()
    {
        walkable = null; // settings changed, rebuild the preview next time it is drawn
    }

    void OnDrawGizmosSelected()
    {
        if (!drawGrid)
            return;
        if (walkable == null)
            BuildGrid();

        Gizmos.color = new Color(1f, 0f, 0f, 0.35f);
        Vector3 cubeSize = new Vector3(cellSize, cellSize, 0f) * 0.9f;
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                if (!walkable[x, y])
                    Gizmos.DrawCube(CellToWorld(new Vector2Int(x, y)), cubeSize);
            }
        }
    }
}
