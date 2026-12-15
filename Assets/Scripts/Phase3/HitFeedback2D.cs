using UnityEngine;

public enum HitMaterialType
{
    Organic,
    Metallic
}

public class HitFeedback2D : MonoBehaviour
{
    [Header("Flash & Material Type")]
    [SerializeField] HitMaterialType materialType = HitMaterialType.Metallic;
    [SerializeField, Min(0.02f)] float flashDuration = 0.065f;
    [SerializeField] SpriteRenderer targetRenderer;

    [Header("Particle Burst Tuning")]
    [SerializeField, Min(2)] int sparkOrDropCount = 10;
    [SerializeField, Min(0)] int metalScrapCount = 4;
    [SerializeField] float particleSpeed = 9f;

    [Header("Impact SFX (Optional — Auto-Wired)")]
    [SerializeField] AudioClip hitSfxClip;
    [SerializeField] AudioClip deathSfxClip;

    [Header("Native VFX Assets")]
    [SerializeField] Material whiteFlashMaterial;
    [SerializeField] GameObject organicBurstPrefab;
    [SerializeField] GameObject metallicBurstPrefab;
    [SerializeField] GameObject deathScrapBurstPrefab;
    [SerializeField] ParticleSystem lowHpSmokeEmitter;

    static AudioClip defaultMetalHitClip;
    static AudioClip defaultOrganicHitClip;
    static AudioClip defaultDeathExplosionClip;

    public static void SetDefaultClips(AudioClip metalHit, AudioClip organicHit, AudioClip explosion)
    {
        defaultMetalHitClip = metalHit;
        defaultOrganicHitClip = organicHit;
        defaultDeathExplosionClip = explosion;
    }

    Material originalMaterial;
    Color originalColor = Color.white;
    float flashTimer;
    bool isFlashing;

    public void Configure(HitMaterialType type, SpriteRenderer rendererOverride = null)
    {
        materialType = type;
        if (rendererOverride != null)
            SetTargetRenderer(rendererOverride);
    }

    public void SetTargetRenderer(SpriteRenderer sr)
    {
        if (sr == null)
            return;

        RestoreMaterialImmediate();
        targetRenderer = sr;
        originalMaterial = sr.sharedMaterial;
        originalColor = sr.color;
    }

    void Awake()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponentInChildren<SpriteRenderer>();

        if (targetRenderer != null)
        {
            originalMaterial = targetRenderer.sharedMaterial;
            originalColor = targetRenderer.color;
        }
    }

    void Update()
    {
        if (!isFlashing)
            return;

        flashTimer -= Time.unscaledDeltaTime;
        if (flashTimer <= 0f)
            RestoreMaterialImmediate();
    }

    void OnDisable()
    {
        RestoreMaterialImmediate();
    }

    public void PlayHit(Vector2 hitPoint, Vector2 hitDirection, bool isDeathBurst = false)
    {
        TriggerWhiteFlash();
        Vector2 dir = hitDirection.sqrMagnitude > 0.001f ? hitDirection.normalized : Vector2.up;
        SpawnImpactBurst(hitPoint, dir, isDeathBurst);

        if (isDeathBurst)
        {
            AudioClip exp = deathSfxClip != null ? deathSfxClip : defaultDeathExplosionClip;
            UIButtonSFX.PlayClip(exp, 0.78f);
        }
        else
        {
            AudioClip clip = hitSfxClip != null
                ? hitSfxClip
                : (materialType == HitMaterialType.Organic ? defaultOrganicHitClip : defaultMetalHitClip);
            UIButtonSFX.PlayClip(clip, 0.55f);
        }
    }

    public void SetLowHpSmokeActive(bool active)
    {
        if (lowHpSmokeEmitter == null)
            return;

        if (active)
        {
            if (!lowHpSmokeEmitter.isPlaying)
                lowHpSmokeEmitter.Play();
        }
        else if (lowHpSmokeEmitter.isPlaying)
        {
            lowHpSmokeEmitter.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    void TriggerWhiteFlash()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponentInChildren<SpriteRenderer>();
        if (targetRenderer == null)
            return;

        if (!isFlashing)
        {
            originalMaterial = targetRenderer.sharedMaterial;
            originalColor = targetRenderer.color;
        }

        if (whiteFlashMaterial != null)
        {
            targetRenderer.sharedMaterial = whiteFlashMaterial;
            targetRenderer.color = Color.white;
        }
        else
        {
            targetRenderer.color = new Color(1f, 0.92f, 0.92f, originalColor.a);
        }

        isFlashing = true;
        flashTimer = flashDuration;
    }

    void RestoreMaterialImmediate()
    {
        if (!isFlashing)
            return;

        isFlashing = false;
        flashTimer = 0f;
        if (targetRenderer != null)
        {
            if (originalMaterial != null)
                targetRenderer.sharedMaterial = originalMaterial;
            targetRenderer.color = originalColor;
        }
    }

    void SpawnImpactBurst(Vector2 hitPoint, Vector2 hitDir, bool isDeathBurst)
    {
        int sortingOrder = targetRenderer != null ? targetRenderer.sortingOrder + 3 : 8;

        if (materialType == HitMaterialType.Organic)
        {
            SpawnBurstPrefab(organicBurstPrefab, hitPoint, hitDir, sortingOrder, isDeathBurst ? sparkOrDropCount : 0);
            return;
        }

        SpawnBurstPrefab(metallicBurstPrefab, hitPoint, hitDir, sortingOrder, isDeathBurst ? sparkOrDropCount : 0);

        if (metalScrapCount > 0 || isDeathBurst)
        {
            Vector2 scrapDir = Vector2.Lerp(hitDir, Vector2.up, 0.5f).normalized;
            SpawnBurstPrefab(deathScrapBurstPrefab, hitPoint, scrapDir, sortingOrder - 1, isDeathBurst ? metalScrapCount : 0);
        }
    }

    static void SpawnBurstPrefab(GameObject prefab, Vector2 origin, Vector2 direction, int sortingOrder, int extraDeathCount)
    {
        if (prefab == null)
            return;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        GameObject instance = Instantiate(prefab, new Vector3(origin.x, origin.y, 0f), Quaternion.Euler(0f, 0f, angle));
        ParticleSystem ps = instance.GetComponent<ParticleSystem>();
        if (ps != null)
        {
            ParticleSystemRenderer psRenderer = ps.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null)
                psRenderer.sortingOrder = sortingOrder;

            if (!ps.isPlaying)
                ps.Play();

            if (extraDeathCount > 0)
                ps.Emit(extraDeathCount);
        }
    }

    public static void TriggerHitstop(float duration)
    {
        if (duration <= 0f || Time.timeScale <= 0.01f)
            return;

        HitstopRunner.Instance?.Trigger(duration);
    }
}
