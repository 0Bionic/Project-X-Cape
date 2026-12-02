using System.Collections;
using UnityEngine;

/// <summary>
/// Spawns audio-free visual telegraphs for Elon Musk and Hunter Drones:
/// - Pulsing pixel target-lock reticles (Rock Barrage)
/// - Car Charge warning exclamation + ground lane strip
/// - Rocket Shower ceiling danger columns
/// - Tracking-to-locked targeting laser (Aerial Rocket Charge & Drones)
/// - Summon rings & sky-drop arrows
/// </summary>
public static class BossTelegraphVFX
{
    static Sprite cachedReticleSprite;
    static Sprite cachedExclamationSprite;
    static Sprite cachedArrowDownSprite;
    static Sprite cachedSquareSprite;
    static Sprite cachedRingSprite;
    static Material cachedLineMaterial;

    public static GameObject SpawnTargetReticle(
        Vector3 worldPos,
        float duration,
        Color color,
        float scale = 2.4f,
        Sprite customSprite = null)
    {
        GameObject go = new GameObject("Telegraph_TargetReticle");
        go.transform.position = worldPos;
        go.transform.localScale = Vector3.one * scale;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = customSprite != null ? customSprite : GetReticleSprite();
        sr.color = color;
        sr.sortingOrder = 10;

        ReticlePulseEffect fx = go.AddComponent<ReticlePulseEffect>();
        fx.Init(duration, scale, color);
        return go;
    }

    public static GameObject SpawnChargeWarning(
        Transform bossTransform,
        float directionSign,
        float duration,
        float laneLength = 24f,
        float laneYOffset = -0.7f)
    {
        GameObject root = new GameObject("Telegraph_CarCharge");
        root.transform.position = bossTransform.position;

        // Bouncing yellow-red warning exclamation above hood
        GameObject icon = new GameObject("WarningIcon");
        icon.transform.SetParent(root.transform, false);
        icon.transform.localPosition = new Vector3(directionSign * 1.4f, 2.9f, 0f);
        icon.transform.localScale = Vector3.one * 2.3f;

        SpriteRenderer iconSr = icon.AddComponent<SpriteRenderer>();
        iconSr.sprite = GetExclamationSprite();
        iconSr.color = new Color(1f, 0.88f, 0.14f, 1f);
        iconSr.sortingOrder = 12;

        // Animated scrolling sci-fi chevron hazard runway (replaces plain flat red box!)
        GameObject lane = GameObject.CreatePrimitive(PrimitiveType.Quad);
        lane.name = "ChargeHazardChevronRunway";
        Object.Destroy(lane.GetComponent<Collider>());
        lane.transform.SetParent(root.transform, false);
        lane.transform.localPosition = new Vector3(directionSign * (laneLength * 0.5f), laneYOffset, 0f);
        lane.transform.localScale = new Vector3(laneLength, 1.35f, 1f);

        MeshRenderer mr = lane.GetComponent<MeshRenderer>();
        Shader sh = Shader.Find("Sprites/Default");
        Material mat = new Material(sh != null ? sh : Shader.Find("Universal Render Pipeline/Unlit"));
        mat.mainTexture = GetScrollingChevronTexture(directionSign > 0f);
        mat.mainTextureScale = new Vector2(laneLength * 0.45f, 1f);
        mat.color = new Color(1f, 1f, 1f, 0.85f);
        mr.material = mat;
        mr.sortingOrder = 3;

        // Glowing top & bottom laser guide rails framing the chevron runway
        for (int rail = -1; rail <= 1; rail += 2)
        {
            GameObject railObj = new GameObject(rail > 0 ? "TopGuideRail" : "BottomGuideRail");
            railObj.transform.SetParent(root.transform, false);
            railObj.transform.localPosition = new Vector3(directionSign * (laneLength * 0.5f), laneYOffset + rail * 0.72f, 0f);
            railObj.transform.localScale = new Vector3(laneLength, 0.14f, 1f);
            SpriteRenderer rsr = railObj.AddComponent<SpriteRenderer>();
            rsr.sprite = GetSquareSprite();
            rsr.color = new Color(1f, 0.22f, 0.12f, 0.95f);
            rsr.sortingOrder = 4;
        }

        ChargeRunwayAnimEffect fx = root.AddComponent<ChargeRunwayAnimEffect>();
        fx.Init(duration, bossTransform, mat, icon.transform, directionSign);
        return root;
    }

    class ChargeRunwayAnimEffect : MonoBehaviour
    {
        float duration;
        float elapsed;
        Transform follow;
        Material runwayMat;
        Transform iconTransform;
        float dirSign;
        Vector3 iconBasePos;

        public void Init(float dur, Transform followTarget, Material mat, Transform icon, float direction)
        {
            duration = Mathf.Max(0.05f, dur);
            follow = followTarget;
            runwayMat = mat;
            iconTransform = icon;
            dirSign = direction;
            if (iconTransform != null)
                iconBasePos = iconTransform.localPosition;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            if (follow != null)
                transform.position = follow.position;

            if (runwayMat != null)
            {
                // Scroll hazard chevrons rapidly in the charge direction!
                Vector2 off = runwayMat.mainTextureOffset;
                off.x -= dirSign * Time.deltaTime * 6.5f;
                runwayMat.mainTextureOffset = off;

                float pulse = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(elapsed * 24f));
                runwayMat.color = new Color(1f, 1f, 1f, pulse);
            }

            if (iconTransform != null)
            {
                float bounce = Mathf.Abs(Mathf.Sin(elapsed * 18f)) * 0.45f;
                iconTransform.localPosition = iconBasePos + Vector3.up * bounce;
                float s = 2.15f + Mathf.Abs(Mathf.Sin(elapsed * 22f)) * 0.35f;
                iconTransform.localScale = Vector3.one * s;
            }

            if (elapsed >= duration)
            {
                if (runwayMat != null)
                    Destroy(runwayMat);
                Destroy(gameObject);
            }
        }
    }

    static Texture2D GetScrollingChevronTexture(bool pointingRight)
    {
        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Repeat;

        Color bg = new Color(0.55f, 0.05f, 0.04f, 0.42f);
        Color chevronYellow = new Color(1f, 0.82f, 0.12f, 0.96f);
        Color chevronRed = new Color(1f, 0.24f, 0.1f, 0.92f);

        for (int y = 0; y < size; y++)
        {
            int dy = Mathf.Abs(y - size / 2);
            for (int x = 0; x < size; x++)
            {
                int sx = pointingRight ? x : (size - 1 - x);
                // Crisp chevron ">>" band
                int band = (sx + dy) % size;
                if (band < 7)
                    tex.SetPixel(x, y, chevronYellow);
                else if (band < 12)
                    tex.SetPixel(x, y, chevronRed);
                else
                    tex.SetPixel(x, y, bg);
            }
        }

        tex.Apply();
        return tex;
    }

    public static GameObject SpawnShowerColumns(
        float startX,
        float endX,
        int count,
        float topY,
        float bottomY,
        float duration)
    {
        GameObject root = new GameObject("Telegraph_RocketShower");
        float minX = Mathf.Min(startX, endX);
        float maxX = Mathf.Max(startX, endX);
        float colHeight = Mathf.Max(4f, topY - bottomY);
        float midY = (topY + bottomY) * 0.5f;

        for (int i = 0; i < Mathf.Max(1, count); i++)
        {
            float t = count == 1 ? 0.5f : (float)i / (count - 1);
            float x = Mathf.Lerp(minX, maxX, t);

            GameObject col = new GameObject($"DangerCol_{i}");
            col.transform.SetParent(root.transform, false);
            col.transform.position = new Vector3(x, midY, 0f);
            col.transform.localScale = new Vector3(0.55f, colHeight, 1f);

            SpriteRenderer sr = col.AddComponent<SpriteRenderer>();
            sr.sprite = GetSquareSprite();
            sr.color = new Color(1f, 0.22f, 0.1f, 0.24f);
            sr.sortingOrder = 2;

            GameObject arrow = new GameObject($"DangerArrow_{i}");
            arrow.transform.SetParent(root.transform, false);
            arrow.transform.position = new Vector3(x, topY - 0.8f, 0f);
            arrow.transform.localScale = Vector3.one * 1.6f;

            SpriteRenderer arrowSr = arrow.AddComponent<SpriteRenderer>();
            arrowSr.sprite = GetArrowDownSprite();
            arrowSr.color = new Color(1f, 0.3f, 0.12f, 0.95f);
            arrowSr.sortingOrder = 10;
        }

        FlashAndDestroyEffect fx = root.AddComponent<FlashAndDestroyEffect>();
        fx.Init(duration);
        return root;
    }

    public static LockLaserEffect SpawnLockLaser(
        Vector3 startPos,
        Vector3 endPos,
        Color color,
        float width = 0.18f,
        float duration = 0.6f)
    {
        GameObject go = new GameObject("Telegraph_LockLaser");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.sortingOrder = 9;
        lr.material = GetLineMaterial();
        lr.startColor = color;
        lr.endColor = color;
        lr.SetPosition(0, startPos);
        lr.SetPosition(1, endPos);

        LockLaserEffect fx = go.AddComponent<LockLaserEffect>();
        fx.Init(lr, duration, color);
        return fx;
    }

    public static GameObject SpawnSummonRing(Vector3 worldPos, Color color, float duration = 0.5f, float maxScale = 4.2f)
    {
        GameObject go = new GameObject("Telegraph_SummonRing");
        go.transform.position = worldPos;
        go.transform.localScale = Vector3.one * 0.4f;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetRingSprite();
        sr.color = color;
        sr.sortingOrder = 9;

        ExpandRingEffect fx = go.AddComponent<ExpandRingEffect>();
        fx.Init(sr, duration, maxScale, color);
        return go;
    }

    public static GameObject SpawnDropIndicator(Vector3 worldPos, float duration = 0.4f)
    {
        GameObject go = new GameObject("Telegraph_DropArrow");
        go.transform.position = worldPos;
        go.transform.localScale = Vector3.one * 2.1f;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetArrowDownSprite();
        sr.color = new Color(0.25f, 0.92f, 1f, 0.95f);
        sr.sortingOrder = 10;

        FlashAndDestroyEffect fx = go.AddComponent<FlashAndDestroyEffect>();
        fx.Init(duration);
        return go;
    }

    public class LockLaserEffect : MonoBehaviour
    {
        LineRenderer lr;
        float timer;
        Color baseColor;

        public void Init(LineRenderer lineRenderer, float duration, Color color)
        {
            lr = lineRenderer;
            timer = duration;
            baseColor = color;
        }

        public void UpdateEndpoints(Vector3 start, Vector3 end)
        {
            if (lr == null)
                return;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
        }

        public void SetLockedHighlight(bool locked)
        {
            if (lr == null)
                return;

            Color c = locked ? Color.white : baseColor;
            lr.startColor = c;
            lr.endColor = c;
            float w = locked ? 0.28f : 0.14f;
            lr.startWidth = w;
            lr.endWidth = w;
        }

        void Update()
        {
            timer -= Time.deltaTime;
            if (timer <= 0f)
                Destroy(gameObject);
        }
    }

    class ReticlePulseEffect : MonoBehaviour
    {
        float duration;
        float elapsed;
        float baseScale;
        SpriteRenderer sr;
        Color baseColor;

        public void Init(float dur, float scale, Color color)
        {
            duration = Mathf.Max(0.05f, dur);
            baseScale = scale;
            baseColor = color;
            sr = GetComponent<SpriteRenderer>();
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float scale = Mathf.Lerp(baseScale * 1.45f, baseScale * 0.85f, t);
            transform.localScale = Vector3.one * scale;
            transform.Rotate(0f, 0f, 120f * Time.deltaTime);

            if (sr != null)
            {
                bool bright = Mathf.Sin(elapsed * 32f) >= 0f;
                sr.color = bright ? Color.white : baseColor;
            }

            if (elapsed >= duration)
                Destroy(gameObject);
        }
    }

    class ExpandRingEffect : MonoBehaviour
    {
        SpriteRenderer sr;
        float duration;
        float elapsed;
        float maxScale;
        Color baseColor;

        public void Init(SpriteRenderer renderer, float dur, float targetScale, Color color)
        {
            sr = renderer;
            duration = Mathf.Max(0.05f, dur);
            maxScale = targetScale;
            baseColor = color;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            transform.localScale = Vector3.one * Mathf.Lerp(0.4f, maxScale, t);
            if (sr != null)
            {
                Color c = baseColor;
                c.a = Mathf.Lerp(0.95f, 0f, t);
                sr.color = c;
            }

            if (elapsed >= duration)
                Destroy(gameObject);
        }
    }

    class FlashAndDestroyEffect : MonoBehaviour
    {
        float duration;
        float elapsed;
        Transform follow;
        SpriteRenderer[] renderers;

        public void Init(float dur, Transform followTarget = null)
        {
            duration = Mathf.Max(0.05f, dur);
            follow = followTarget;
            renderers = GetComponentsInChildren<SpriteRenderer>();
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            if (follow != null)
                transform.position = follow.position;

            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(elapsed * 22f));
            if (renderers != null)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null) continue;
                    Color c = renderers[i].color;
                    c.a = Mathf.Clamp01(pulse * (i == 0 ? 0.95f : 0.45f));
                    renderers[i].color = c;
                }
            }

            if (elapsed >= duration)
                Destroy(gameObject);
        }
    }

    static Sprite GetReticleSprite()
    {
        if (cachedReticleSprite != null)
            return cachedReticleSprite;

        string[] rows =
        {
            "......WWWW......",
            "....WW....WW....",
            "...W...WW...W...",
            "..W....WW....W..",
            ".W............W.",
            ".W............W.",
            "W..WW......WW..W",
            "W..WW..WW..WW..W",
            "W..WW..WW..WW..W",
            "W..WW......WW..W",
            ".W............W.",
            ".W............W.",
            "..W....WW....W..",
            "...W...WW...W...",
            "....WW....WW....",
            "......WWWW......"
        };

        cachedReticleSprite = LootPickup.BuildPixelSprite(rows, c => c == 'W' ? Color.white : Color.clear, 16f);
        return cachedReticleSprite;
    }

    static Sprite GetExclamationSprite()
    {
        if (cachedExclamationSprite != null)
            return cachedExclamationSprite;

        string[] rows =
        {
            ".....OOOOOO.....",
            "....OWWWWWWO....",
            "....OWWWWWWO....",
            "....OWWWWWWO....",
            "....OWWWWWWO....",
            "....OWWWWWWO....",
            ".....OWWWWO.....",
            ".....OWWWWO.....",
            ".....OWWWWO.....",
            "......OOOO......",
            "................",
            ".....OOOOOO.....",
            "....OWWWWWWO....",
            "....OWWWWWWO....",
            ".....OOOOOO.....",
            "................"
        };

        cachedExclamationSprite = LootPickup.BuildPixelSprite(rows, c => c switch
        {
            'O' => new Color(0.1f, 0.05f, 0.05f, 1f),
            'W' => Color.white,
            _ => Color.clear
        }, 16f);
        return cachedExclamationSprite;
    }

    static Sprite GetArrowDownSprite()
    {
        if (cachedArrowDownSprite != null)
            return cachedArrowDownSprite;

        string[] rows =
        {
            "......OOOO......",
            ".....OWWWWO.....",
            ".....OWWWWO.....",
            ".....OWWWWO.....",
            ".....OWWWWO.....",
            ".....OWWWWO.....",
            "..OOOWWWWWWO0O..",
            ".OWWWWWWWWWWWWO.",
            "..OWWWWWWWWWWO..",
            "...OWWWWWWWWO...",
            "....OWWWWWWO....",
            ".....OWWWWO.....",
            "......OWWO......",
            ".......OO.......",
            "................",
            "................"
        };

        cachedArrowDownSprite = LootPickup.BuildPixelSprite(rows, c => c switch
        {
            'O' => new Color(0.08f, 0.08f, 0.1f, 1f),
            'W' => Color.white,
            _ => Color.clear
        }, 16f);
        return cachedArrowDownSprite;
    }

    static Sprite GetSquareSprite()
    {
        if (cachedSquareSprite != null)
            return cachedSquareSprite;

        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        cachedSquareSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return cachedSquareSprite;
    }

    static Sprite GetRingSprite()
    {
        if (cachedRingSprite != null)
            return cachedRingSprite;

        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Vector2 c = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c) / (size * 0.5f);
                bool onRing = d >= 0.72f && d <= 0.94f;
                tex.SetPixel(x, y, onRing ? Color.white : Color.clear);
            }
        }

        tex.Apply();
        cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedRingSprite;
    }

    static Material GetLineMaterial()
    {
        if (cachedLineMaterial != null)
            return cachedLineMaterial;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
            cachedLineMaterial = new Material(shader);
        return cachedLineMaterial;
    }
}
