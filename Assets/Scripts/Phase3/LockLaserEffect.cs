using UnityEngine;

public class LockLaserEffect : MonoBehaviour
{
    [SerializeField] LineRenderer lineRenderer;
    [SerializeField, Min(0.01f)] float normalWidth = 0.14f;
    [SerializeField, Min(0.01f)] float lockedWidth = 0.28f;

    float timer;
    bool configured;
    Color baseColor = Color.red;

    void Awake()
    {
        if (lineRenderer == null)
            lineRenderer = GetComponent<LineRenderer>();
    }

    public void Configure(Color color, float duration)
    {
        if (lineRenderer == null)
            lineRenderer = GetComponent<LineRenderer>();

        baseColor = color;
        timer = Mathf.Max(0.05f, duration);
        configured = true;

        if (lineRenderer != null)
        {
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            lineRenderer.startWidth = normalWidth;
            lineRenderer.endWidth = normalWidth;
        }
    }

    public void UpdateEndpoints(Vector3 start, Vector3 end)
    {
        if (lineRenderer == null)
            return;

        lineRenderer.SetPosition(0, start);
        lineRenderer.SetPosition(1, end);
    }

    public void SetLockedHighlight(bool locked)
    {
        if (lineRenderer == null)
            return;

        Color c = locked ? Color.white : baseColor;
        lineRenderer.startColor = c;
        lineRenderer.endColor = c;

        float w = locked ? lockedWidth : normalWidth;
        lineRenderer.startWidth = w;
        lineRenderer.endWidth = w;
    }

    void Update()
    {
        if (!configured)
            return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
            Destroy(gameObject);
    }
}
