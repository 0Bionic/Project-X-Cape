using System;
using UnityEngine;

// Orthographic cameras don't create depth parallax automatically. Artwork,
// materials and region outlines remain ordinary editable Unity components.
[DefaultExecutionOrder(300)]
public class Phase1ParallaxBackground : MonoBehaviour
{
    [Serializable]
    public class DepthLayer
    {
        public Transform group;
        [Range(0f, 1f)] public float scrollRate = 0.15f;
        [NonSerialized] public SpriteRenderer[] sprites;
        [NonSerialized] public Color[] colors;
    }

    [Serializable]
    public class Region
    {
        public string name;
        [Tooltip("Edit this native PolygonCollider2D to adjust the environment boundary. Later regions take priority where outlines overlap.")]
        public PolygonCollider2D outline;
        public Transform artwork;
        public Vector2 scrollOrigin;
        public DepthLayer[] layers;
        [NonSerialized] public float visibility;
    }

    [SerializeField] Camera targetCamera;
    [SerializeField] Transform player;
    [SerializeField, Min(0f)] float transitionSeconds = 0.65f;
    [SerializeField, Min(1.05f)] float overscan = 1.3f;
    [SerializeField, Range(0f, 1f)] float verticalParallax = 0.15f;
    [SerializeField] Region[] regions;

    const float TileWidth = 3.84f;
    const float TileHeight = 2.16f;

    void Start()
    {
        if (targetCamera == null) targetCamera = Camera.main;
        if (player == null)
        {
            Phase1Controller controller = FindAnyObjectByType<Phase1Controller>();
            if (controller != null) player = controller.transform;
        }

        if (regions == null) return;
        foreach (Region region in regions)
        {
            if (region.layers == null) continue;
            foreach (DepthLayer layer in region.layers)
            {
                if (layer.group == null) continue;
                layer.sprites = layer.group.GetComponentsInChildren<SpriteRenderer>(true);
                layer.colors = new Color[layer.sprites.Length];
                for (int i = 0; i < layer.sprites.Length; i++)
                    layer.colors[i] = layer.sprites[i].color;
            }
        }

        // A death reload starts directly in the checkpoint's environment.
        int selected = SelectRegion();
        for (int i = 0; i < regions.Length; i++)
            regions[i].visibility = i == selected ? 1f : 0f;
        RenderRegions();
    }

    void LateUpdate()
    {
        if (regions == null || targetCamera == null || player == null) return;
        int selected = SelectRegion();
        for (int i = 0; i < regions.Length; i++)
        {
            float target = i == selected ? 1f : 0f;
            regions[i].visibility = transitionSeconds <= 0f ? target : Mathf.MoveTowards(
                regions[i].visibility, target, Time.deltaTime / transitionSeconds);
        }
        RenderRegions();
    }

    int SelectRegion()
    {
        if (player == null || regions == null) return -1;
        for (int i = regions.Length - 1; i >= 0; i--)
        {
            PolygonCollider2D outline = regions[i].outline;
            if (outline != null && outline.enabled && outline.OverlapPoint(player.position))
                return i;
        }
        // No background is imposed on the separate testing room.
        return -1;
    }

    void RenderRegions()
    {
        if (targetCamera == null || regions == null) return;
        Vector3 cameraPosition = targetCamera.transform.position;
        float viewHeight = targetCamera.orthographicSize * 2f;
        float viewWidth = viewHeight * targetCamera.aspect;
        float scale = Mathf.Max(viewHeight * overscan / TileHeight,
            viewWidth * 1.1f / TileWidth);
        float tileWidth = TileWidth * scale;
        float verticalMargin = Mathf.Max(0f, (TileHeight * scale - viewHeight) * 0.5f - 0.02f);

        foreach (Region region in regions)
        {
            if (region.artwork == null || region.layers == null) continue;
            region.artwork.position = new Vector3(cameraPosition.x, cameraPosition.y, 8f);
            region.artwork.localScale = Vector3.one * scale;

            foreach (DepthLayer layer in region.layers)
            {
                if (layer.group == null || layer.sprites == null) continue;
                float x = -(cameraPosition.x - region.scrollOrigin.x) * layer.scrollRate;
                x = Mathf.Repeat(x + tileWidth * 0.5f, tileWidth) - tileWidth * 0.5f;
                float y = Mathf.Clamp(-(cameraPosition.y - region.scrollOrigin.y) *
                    layer.scrollRate * verticalParallax, -verticalMargin, verticalMargin);
                layer.group.localPosition = new Vector3(x / scale, y / scale, 0f);

                for (int i = 0; i < layer.sprites.Length; i++)
                {
                    SpriteRenderer sprite = layer.sprites[i];
                    sprite.enabled = region.visibility > 0.001f;
                    Color color = layer.colors[i];
                    color.a *= region.visibility;
                    sprite.color = color;
                }
            }
        }
    }
}
