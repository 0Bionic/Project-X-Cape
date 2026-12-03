using UnityEngine;

// Shows an officer's line of sight in the game as a see-through cone of light, like a torch.
//
// How it works (every frame):
//   1. Shoot 'RayCount' rays, spread evenly across the view cone.
//   2. Each ray stops at the first wall it hits, or at the view distance if it hits nothing.
//   3. Join the end points of the rays into triangles to build a fan-shaped mesh:
//
//          end1   end2   end3
//            \     |     /
//             \    |    /        each slice of the fan is one triangle:
//              \   |   /         (officer, end1, end2), (officer, end2, end3), ...
//               officer
//
// Because the rays stop at walls, the light is cut off by buildings, the same way
// the real check in LineOfSight.CanSee is.
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class TorchLight : MonoBehaviour
{
    const int RayCount = 40; // more rays = smoother edge, but more work each frame

    Mesh mesh;
    MeshRenderer meshRenderer;

    void Awake()
    {
        mesh = new Mesh();
        GetComponent<MeshFilter>().mesh = mesh;

        // "Sprites/Default" is Unity's normal sprite shader. It supports see-through colours.
        meshRenderer = GetComponent<MeshRenderer>();
        meshRenderer.material = new Material(Shader.Find("Sprites/Default"));

        // Drawing order: roads are 0, characters are 1, buildings are 2.
        // We use 1 like the characters, but sit slightly further from the camera,
        // so the light is drawn on top of the road and underneath the characters.
        meshRenderer.sortingOrder = 1;
        transform.localPosition = new Vector3(0f, 0f, 0.01f);
    }

    // Rebuilds the cone. Called by NiceOfficer every frame.
    public void Draw(Vector2 facing, float viewDistance, float viewAngle, Color color)
    {
        Vector3 eyes = transform.position;

        // Vertex 0 is the tip of the cone (right here, at the officer).
        // Then one vertex at the end of each ray.
        Vector3[] vertices = new Vector3[RayCount + 2];
        vertices[0] = Vector3.zero;

        float startAngle = -viewAngle / 2f;
        float angleBetweenRays = viewAngle / RayCount;

        for (int i = 0; i <= RayCount; i++)
        {
            Vector2 direction = LineOfSight.Rotate(facing, startAngle + angleBetweenRays * i);
            float distance = Walls.DistanceToWall(eyes, direction, viewDistance);
            Vector3 rayEnd = eyes + (Vector3)(direction * distance);

            // Mesh points are stored relative to this object (and the officers are scaled),
            // so convert the world position into this object's local space.
            vertices[i + 1] = transform.InverseTransformPoint(rayEnd);
        }

        // One triangle between the tip and every two neighbouring ray ends.
        int[] triangles = new int[RayCount * 3];
        for (int i = 0; i < RayCount; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 1;
            triangles[i * 3 + 2] = i + 2;
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();

        meshRenderer.material.color = color;
    }
}
