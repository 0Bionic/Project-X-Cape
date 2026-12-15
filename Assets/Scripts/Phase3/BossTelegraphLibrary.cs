using System;
using UnityEngine;

[CreateAssetMenu(fileName = "BossTelegraphLibrary", menuName = "Phase3/Boss Telegraph Library")]
public class BossTelegraphLibrary : ScriptableObject
{
    [Header("Telegraph Prefabs")]
    [SerializeField] GameObject targetReticlePrefab;
    [SerializeField] GameObject carChargePrefab;
    [SerializeField] GameObject rocketShowerColumnPrefab;
    [SerializeField] LockLaserEffect lockLaserPrefab;
    [SerializeField] GameObject summonRingPrefab;
    [SerializeField] GameObject dropArrowPrefab;

    [Header("Fallback Sprites")]
    [SerializeField] Sprite reticleFallbackSprite;

    public GameObject SpawnTargetReticle(
        Vector3 worldPos,
        Color color,
        float duration,
        float scale = 2.4f,
        Sprite customSprite = null)
    {
        if (targetReticlePrefab == null)
            return null;

        float safeDuration = Mathf.Max(0.05f, duration);
        GameObject go = Instantiate(targetReticlePrefab, worldPos, Quaternion.identity);
        go.transform.localScale = Vector3.one * scale;

        SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            if (customSprite != null)
                sr.sprite = customSprite;
            else if (sr.sprite == null && reticleFallbackSprite != null)
                sr.sprite = reticleFallbackSprite;

            sr.color = color;
        }

        ScaleAnimatorToDuration(go, safeDuration);
        Destroy(go, safeDuration);
        return go;
    }

    public GameObject SpawnChargeWarning(
        Transform bossTransform,
        int directionSign,
        float duration,
        float laneLength = 22f)
    {
        if (carChargePrefab == null || bossTransform == null)
            return null;

        float safeDuration = Mathf.Max(0.05f, duration);
        int dir = directionSign < 0 ? -1 : 1;

        GameObject go = Instantiate(carChargePrefab, bossTransform.position, Quaternion.identity);
        go.transform.localScale = new Vector3(dir, 1f, 1f);

        const int chevronCount = 9;
        const float startOffset = 2.6f;
        const float laneYOffset = -0.35f;
        float effectiveLane = Mathf.Max(startOffset + 1f, laneLength);
        float spacing = (effectiveLane - startOffset) / Mathf.Max(1, chevronCount - 1);

        for (int i = 0; i < chevronCount; i++)
        {
            Transform chevron = go.transform.Find($"Chevron_{i}");
            if (chevron != null)
                chevron.localPosition = new Vector3(startOffset + i * spacing, laneYOffset, 0f);
        }

        Transform floorRail = go.transform.Find("ChargeFloorRail");
        if (floorRail != null)
        {
            floorRail.localPosition = new Vector3(
                startOffset + (effectiveLane - startOffset) * 0.5f,
                laneYOffset - 0.85f,
                0f);
            floorRail.localScale = new Vector3(effectiveLane - startOffset + 1.2f, 0.12f, 1f);
        }

        FollowTransform2D follow = go.GetComponent<FollowTransform2D>();
        if (follow != null)
            follow.Attach(bossTransform, Vector3.zero);

        Destroy(go, safeDuration);
        return go;
    }

    public GameObject[] SpawnShowerColumns(
        float[] columnXs,
        float topY,
        float bottomY,
        float duration,
        Color color)
    {
        if (rocketShowerColumnPrefab == null || columnXs == null || columnXs.Length == 0)
            return Array.Empty<GameObject>();

        float safeDuration = Mathf.Max(0.05f, duration);
        float colHeight = Mathf.Max(4f, topY - bottomY);
        float midY = (topY + bottomY) * 0.5f;
        float arrowLocalY = (topY - 0.8f) - midY;

        GameObject[] spawned = new GameObject[columnXs.Length];
        for (int i = 0; i < columnXs.Length; i++)
        {
            GameObject colObj = Instantiate(
                rocketShowerColumnPrefab,
                new Vector3(columnXs[i], midY, 0f),
                Quaternion.identity);

            Transform dangerCol = colObj.transform.Find("DangerCol");
            if (dangerCol != null)
            {
                dangerCol.localPosition = Vector3.zero;
                dangerCol.localScale = new Vector3(0.55f, colHeight, 1f);
                SpriteRenderer colSr = dangerCol.GetComponent<SpriteRenderer>();
                if (colSr != null)
                    colSr.color = new Color(color.r, color.g, color.b, 0.24f);
            }

            Transform dangerArrow = colObj.transform.Find("DangerArrow");
            if (dangerArrow != null)
            {
                dangerArrow.localPosition = new Vector3(0f, arrowLocalY, 0f);
                SpriteRenderer arrowSr = dangerArrow.GetComponent<SpriteRenderer>();
                if (arrowSr != null)
                    arrowSr.color = new Color(color.r, color.g, color.b, 0.95f);
            }

            Destroy(colObj, safeDuration);
            spawned[i] = colObj;
        }

        return spawned;
    }

    public LockLaserEffect SpawnLockLaser(
        Vector3 startPos,
        Vector3 endPos,
        Color color,
        float duration)
    {
        if (lockLaserPrefab == null)
            return null;

        LockLaserEffect fx = Instantiate(lockLaserPrefab, Vector3.zero, Quaternion.identity);
        fx.Configure(color, duration);
        fx.UpdateEndpoints(startPos, endPos);
        return fx;
    }

    public GameObject SpawnSummonRing(
        Vector3 worldPos,
        Color color,
        float duration = 0.5f,
        float maxScale = 4.2f)
    {
        if (summonRingPrefab == null)
            return null;

        float safeDuration = Mathf.Max(0.05f, duration);
        GameObject go = Instantiate(summonRingPrefab, worldPos, Quaternion.identity);
        go.transform.localScale = Vector3.one * maxScale;

        SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
            sr.color = color;

        ScaleAnimatorToDuration(go, safeDuration);
        Destroy(go, safeDuration);
        return go;
    }

    public GameObject SpawnDropIndicator(Vector3 worldPos, float duration = 0.4f)
    {
        if (dropArrowPrefab == null)
            return null;

        GameObject go = Instantiate(dropArrowPrefab, worldPos, Quaternion.identity);
        if (duration > 0f)
            Destroy(go, Mathf.Max(0.05f, duration));
        return go;
    }

    static void ScaleAnimatorToDuration(GameObject go, float duration)
    {
        Animator anim = go.GetComponent<Animator>();
        if (anim == null || anim.runtimeAnimatorController == null)
            return;

        AnimationClip[] clips = anim.runtimeAnimatorController.animationClips;
        if (clips == null || clips.Length == 0)
            return;

        float clipLength = clips[0].length;
        if (clipLength > 0.001f)
            anim.speed = clipLength / Mathf.Max(0.05f, duration);
    }
}
