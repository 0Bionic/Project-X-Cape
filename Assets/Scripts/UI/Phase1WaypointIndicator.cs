using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public class Phase1WaypointIndicator : MonoBehaviour
{
    [SerializeField] Canvas indicatorCanvas;
    [SerializeField] RectTransform container;
    [SerializeField] RectTransform arrow;
    [SerializeField] GameObject destinationMarker;
    [SerializeField] Text captionText;
    [Tooltip("Padding in Canvas reference pixels, inside the camera's visible viewport.")]
    [SerializeField] Vector2 edgePadding = new Vector2(56f, 56f);
    [SerializeField] Vector2 onScreenOffset = new Vector2(0f, 42f);

    readonly Plane[] cameraPlanes = new Plane[6];
    public bool IsOnScreen { get; private set; }
    public Vector2 ScreenPosition { get; private set; }

    void Awake()
    {
        Hide();
    }

    public void Hide()
    {
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }

    public void Present(Camera view, Vector3 target, Vector3 markerPosition,
        Bounds? targetBounds, string caption)
    {
        if (view == null || indicatorCanvas == null || container == null ||
            arrow == null || destinationMarker == null)
            return;
        if (!gameObject.activeSelf) gameObject.SetActive(true);

        Rect viewport = view.pixelRect;
        Vector3 projected = view.WorldToScreenPoint(target);
        if (targetBounds.HasValue)
        {
            GeometryUtility.CalculateFrustumPlanes(view, cameraPlanes);
            IsOnScreen = GeometryUtility.TestPlanesAABB(cameraPlanes, targetBounds.Value);
        }
        else
            IsOnScreen = projected.z >= view.nearClipPlane &&
                projected.z <= view.farClipPlane && viewport.Contains(projected);

        float scale = Mathf.Max(0.0001f, indicatorCanvas.scaleFactor);
        Vector2 inset = (edgePadding + container.rect.size * 0.5f) * scale;
        Vector2 half = new Vector2(
            Mathf.Max(1f, viewport.width * 0.5f - inset.x),
            Mathf.Max(1f, viewport.height * 0.5f - inset.y));
        Vector2 center = viewport.center;

        if (IsOnScreen)
        {
            Vector2 point = (Vector2)view.WorldToScreenPoint(markerPosition) + onScreenOffset * scale;
            ScreenPosition = new Vector2(
                Mathf.Clamp(point.x, center.x - half.x, center.x + half.x),
                Mathf.Clamp(point.y, center.y - half.y, center.y + half.y));
        }
        else
        {
            Vector2 direction = (Vector2)projected - center;
            if (projected.z < 0f) direction = -direction;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
            float x = Mathf.Abs(direction.x) > 0.0001f ? half.x / Mathf.Abs(direction.x) : float.PositiveInfinity;
            float y = Mathf.Abs(direction.y) > 0.0001f ? half.y / Mathf.Abs(direction.y) : float.PositiveInfinity;
            ScreenPosition = center + direction * Mathf.Min(x, y);
            arrow.localRotation = Quaternion.Euler(0f, 0f,
                Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            (RectTransform)indicatorCanvas.transform, ScreenPosition, indicatorCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : indicatorCanvas.worldCamera, out Vector2 local);
        container.anchoredPosition = local;
        arrow.gameObject.SetActive(!IsOnScreen);
        destinationMarker.SetActive(IsOnScreen);
        if (captionText != null)
        {
            bool hasCaption = !string.IsNullOrEmpty(caption);
            captionText.gameObject.SetActive(hasCaption);
            if (hasCaption) captionText.text = caption;
        }
    }
}


