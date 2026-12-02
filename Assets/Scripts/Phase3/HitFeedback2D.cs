using System.Collections;
using UnityEngine;

public enum HitMaterialType
{
    Organic,
    Metallic
}

/// <summary>
/// Shared damage feedback helper for Elon, Goons, and Drones:
/// - Crisp 0.06s pure-white hit-flash (solid-white shader material swap, zero extra sprites needed)
/// - Directional ParticleSystem impact bursts (Organic = red blood/ink droplets; Metallic = sparks + tumbling metal scraps)
/// - Optional low-HP damage smoke/spark trail
/// - Global micro-hitstop helper (uses unscaled time so Pause/Death time scales are respected safely)
/// </summary>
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
    ParticleSystem lowHpSmoke;

    static Material cachedWhiteFlashMaterial;
    static Material cachedParticleMaterial;
    static HitstopRunner hitstopRunner;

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
        if (active)
        {
            if (lowHpSmoke == null)
                lowHpSmoke = CreateLowHpSmokeEmitter();
            if (!lowHpSmoke.isPlaying)
                lowHpSmoke.Play();
        }
        else if (lowHpSmoke != null && lowHpSmoke.isPlaying)
        {
            lowHpSmoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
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

        Material whiteMat = GetWhiteFlashMaterial();
        if (whiteMat != null)
        {
            targetRenderer.sharedMaterial = whiteMat;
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
        int mult = isDeathBurst ? 2 : 1;

        if (materialType == HitMaterialType.Organic)
        {
            SpawnBurstSystem(
                "OrganicHitBurst",
                hitPoint,
                hitDir,
                sparkOrDropCount * mult,
                new Color(0.85f, 0.08f, 0.12f, 1f),
                new Color(0.45f, 0.02f, 0.05f, 1f),
                0.24f,
                0.42f,
                particleSpeed * 0.85f,
                2.2f,
                stretched: false,
                sortingOrder);
        }
        else
        {
            // Bright yellow-white directional sparks
            SpawnBurstSystem(
                "MetallicSparkBurst",
                hitPoint,
                hitDir,
                sparkOrDropCount * mult,
                new Color(1f, 0.96f, 0.55f, 1f),
                new Color(1f, 0.45f, 0.1f, 1f),
                0.16f,
                0.32f,
                particleSpeed * 1.35f,
                1.4f,
                stretched: true,
                sortingOrder);

            // Tumbling grey metal scraps/bolts
            if (metalScrapCount > 0)
            {
                SpawnBurstSystem(
                    "MetallicScrapBurst",
                    hitPoint,
                    Vector2.Lerp(hitDir, Vector2.up, 0.5f).normalized,
                    metalScrapCount * mult,
                    new Color(0.76f, 0.8f, 0.86f, 1f),
                    new Color(0.32f, 0.36f, 0.42f, 1f),
                    0.26f,
                    0.58f,
                    particleSpeed * 0.72f,
                    2.8f,
                    stretched: false,
                    sortingOrder - 1);
            }
        }
    }

    static void SpawnBurstSystem(
        string name,
        Vector2 origin,
        Vector2 direction,
        int count,
        Color startColor,
        Color endColor,
        float startSize,
        float lifetime,
        float speed,
        float gravityMod,
        bool stretched,
        int sortingOrder)
    {
        GameObject go = new GameObject(name);
        go.transform.position = new Vector3(origin.x, origin.y, 0f);
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = lifetime;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed * 1.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.7f, startSize * 1.25f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = startColor;
        main.gravityModifier = gravityMod;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.Max(8, count * 2);

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 36f;
        shape.radius = 0.15f;
        shape.rotation = new Vector3(0f, 90f, 0f);

        ParticleSystem.ColorOverLifetimeModule colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(startColor, 0f), new GradientColorKey(endColor, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colOverLife.color = grad;

        ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sortingOrder = sortingOrder;
        renderer.material = GetParticleMaterial();
        if (stretched)
        {
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.06f;
            renderer.lengthScale = 1.6f;
        }

        ps.Play();
        Destroy(go, lifetime + 0.35f);
    }

    ParticleSystem CreateLowHpSmokeEmitter()
    {
        GameObject go = new GameObject("LowHpDamageSmoke");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.zero;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
        main.startColor = new Color(0.22f, 0.22f, 0.26f, 0.72f);
        main.gravityModifier = -0.35f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 14f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.9f;

        ParticleSystem.ColorOverLifetimeModule colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.28f, 0.26f, 0.3f), 0f),
                new GradientColorKey(new Color(0.12f, 0.12f, 0.15f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.7f, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        colOverLife.color = grad;

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sortingOrder = targetRenderer != null ? targetRenderer.sortingOrder + 1 : 5;
        renderer.material = GetParticleMaterial();

        return ps;
    }

    public static void TriggerHitstop(float duration)
    {
        if (duration <= 0f || Time.timeScale <= 0.01f)
            return;

        if (hitstopRunner == null)
        {
            GameObject go = new GameObject("HitstopRunner");
            DontDestroyOnLoad(go);
            hitstopRunner = go.AddComponent<HitstopRunner>();
        }

        hitstopRunner.RunHitstop(duration);
    }

    static Material GetWhiteFlashMaterial()
    {
        if (cachedWhiteFlashMaterial != null)
            return cachedWhiteFlashMaterial;

        Shader shader = Shader.Find("GUI/Text Shader");
        if (shader != null)
            cachedWhiteFlashMaterial = new Material(shader);

        return cachedWhiteFlashMaterial;
    }

    static Material GetParticleMaterial()
    {
        if (cachedParticleMaterial != null)
            return cachedParticleMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        if (shader != null)
            cachedParticleMaterial = new Material(shader);

        return cachedParticleMaterial;
    }

    class HitstopRunner : MonoBehaviour
    {
        Coroutine activeRoutine;
        float savedTimeScale = 1f;

        public void RunHitstop(float duration)
        {
            if (activeRoutine != null)
                return;

            activeRoutine = StartCoroutine(HitstopRoutine(duration));
        }

        IEnumerator HitstopRoutine(float duration)
        {
            savedTimeScale = Time.timeScale;
            if (savedTimeScale <= 0.01f)
            {
                activeRoutine = null;
                yield break;
            }

            Time.timeScale = 0.04f;
            yield return new WaitForSecondsRealtime(duration);

            // Only restore if Pause / Death did not change time scale to 0 or slow-mo.
            if (Mathf.Approximately(Time.timeScale, 0.04f))
                Time.timeScale = savedTimeScale;

            activeRoutine = null;
        }
    }
}
