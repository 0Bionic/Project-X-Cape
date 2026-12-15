using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(400)]
public class Phase1Waypoint : MonoBehaviour
{
    [Header("Activation")]
    [Tooltip("Assign a native trigger Collider2D. Its outline is edited directly in Unity.")]
    [SerializeField] Collider2D activationArea;
    [Tooltip("Higher values win where regions overlap. Ties favor the last enabled region.")]
    [SerializeField] int priority;

    [Header("Destination")]
    [Tooltip("Leave empty to mark this object. Empty child objects can mark precise route positions.")]
    [SerializeField] Transform destination;
    [SerializeField] string caption = "This way";
    [SerializeField] Vector3 markerWorldOffset;

    [Header("References")]
    [Tooltip("Optional. The Phase 1 player and Main Camera are found automatically.")]
    [SerializeField] Phase1Controller player;
    [SerializeField] Camera targetCamera;
    [SerializeField] Phase1WaypointIndicator indicatorPrefab;

    static readonly List<Phase1Waypoint> regions = new List<Phase1Waypoint>();
    static Phase1Waypoint selected;
    static int selectionFrame = -1;
    Phase1WaypointIndicator indicator;
    Transform cachedDestination;
    Renderer[] destinationRenderers;

    void Reset()
    {
        activationArea = GetComponent<Collider2D>();
    }

    void Awake()
    {
        if (activationArea == null)
            activationArea = GetComponent<Collider2D>();
        if (activationArea == null || indicatorPrefab == null)
        {
            Debug.LogError("Assign an activation Collider2D and waypoint indicator prefab.", this);
            enabled = false;
        }
    }

    void OnEnable()
    {
        regions.Add(this);
        selectionFrame = -1;
    }

    void OnDisable()
    {
        regions.Remove(this);
        selectionFrame = -1;
        if (selected == this) selected = null;
        if (indicator != null) indicator.Hide();
    }

    void OnDestroy()
    {
        if (indicator != null) Destroy(indicator.gameObject);
    }

    bool ContainsPlayer()
    {
        if (!isActiveAndEnabled || activationArea == null || !activationArea.enabled ||
            !activationArea.gameObject.activeInHierarchy)
            return false;
        if (player == null) player = FindAnyObjectByType<Phase1Controller>();
        if (targetCamera == null) targetCamera = Camera.main;
        return player != null && player.isActiveAndEnabled && targetCamera != null &&
               activationArea.OverlapPoint(player.transform.position);
    }

    static Phase1Waypoint SelectRegion()
    {
        if (selectionFrame == Time.frameCount) return selected;
        selectionFrame = Time.frameCount;
        Phase1Waypoint next = null;
        for (int i = 0; i < regions.Count; i++)
        {
            Phase1Waypoint region = regions[i];
            if (region != null && region.ContainsPlayer() &&
                (next == null || region.priority >= next.priority))
                next = region;
        }
        if (selected != next && selected != null && selected.indicator != null)
            selected.indicator.Hide();
        selected = next;
        return selected;
    }

    void LateUpdate()
    {
        if (SelectRegion() != this)
        {
            if (indicator != null) indicator.Hide();
            return;
        }

        if (indicator == null)
        {
            // The Canvas and graphics are authored in the native prefab.
            indicator = Instantiate(indicatorPrefab);
            indicator.name = name + " - Waypoint UI";
            SceneManager.MoveGameObjectToScene(indicator.gameObject, gameObject.scene);
        }

        Transform goal = destination != null ? destination : transform;
        if (cachedDestination != goal)
        {
            cachedDestination = goal;
            destinationRenderers = goal.GetComponentsInChildren<Renderer>();
        }
        Bounds? bounds = null;
        foreach (Renderer renderer in destinationRenderers)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                continue;
            if (bounds.HasValue)
            {
                Bounds combined = bounds.Value;
                combined.Encapsulate(renderer.bounds);
                bounds = combined;
            }
            else bounds = renderer.bounds;
        }
        Vector3 target = bounds.HasValue ? bounds.Value.center : goal.position;
        Vector3 marker = bounds.HasValue
            ? new Vector3(bounds.Value.center.x, bounds.Value.max.y, bounds.Value.center.z)
            : goal.position;
        indicator.Present(targetCamera, target, marker + markerWorldOffset, bounds, caption);
    }

    void OnDrawGizmosSelected()
    {
        Transform goal = destination != null ? destination : transform;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, goal.position);
        Gizmos.DrawWireSphere(goal.position, 0.06f);
    }
}
