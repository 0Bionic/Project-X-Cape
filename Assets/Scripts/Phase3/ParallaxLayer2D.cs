using UnityEngine;

/// <summary>
/// Camera-driven 2D Parallax Layer for creating true foreground/midground/background depth:
/// - Far sky/horizon: parallaxX = 0.90..0.98 (almost sticks to camera, moves very slowly)
/// - Midground launch towers/silos: parallaxX = 0.40..0.75
/// - Foreground occluders (in front of characters, higher sortingOrder): parallaxX = -0.15..-0.25 (scrolls FASTER than camera!)
/// </summary>
public class ParallaxLayer2D : MonoBehaviour
{
    [Header("Parallax Factors")]
    [Tooltip("0 = static world object; 0.9 = far sky (moves slowly); negative (e.g. -0.18) = foreground occluder moving faster than camera.")]
    [SerializeField, Range(-0.5f, 1f)] float parallaxX = 0.5f;
    [SerializeField, Range(-0.3f, 1f)] float parallaxY = 0.15f;
    [SerializeField] bool lockVerticalToCamera;
    [SerializeField] Transform cameraTransform;

    Vector3 anchorPosition;
    Vector3 cameraStartPosition;
    bool initialized;

    public void Configure(float factorX, float factorY, bool lockY = false)
    {
        parallaxX = factorX;
        parallaxY = factorY;
        lockVerticalToCamera = lockY;
    }

    void Start()
    {
        Initialize();
    }

    void Initialize()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        anchorPosition = transform.position;
        if (cameraTransform != null)
            cameraStartPosition = cameraTransform.position;

        initialized = true;
    }

    void LateUpdate()
    {
        if (!initialized)
            Initialize();

        if (cameraTransform == null)
            return;

        Vector3 camDelta = cameraTransform.position - cameraStartPosition;
        float x = anchorPosition.x + camDelta.x * parallaxX;
        float y = lockVerticalToCamera
            ? cameraTransform.position.y + (anchorPosition.y - cameraStartPosition.y)
            : anchorPosition.y + camDelta.y * parallaxY;

        transform.position = new Vector3(x, y, anchorPosition.z);
    }
}
