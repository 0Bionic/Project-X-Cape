using UnityEngine;

public class LootDropper : MonoBehaviour
{
    [Header("Base Drop Weights (Auto-Normalized)")]
    [SerializeField, Min(0f)] float ammoWeight = 40f;
    [SerializeField, Min(0f)] float healthWeight = 25f;
    [SerializeField, Min(0f)] float nothingWeight = 35f;
    [Tooltip("Set > 0 later to enable rare time-limited Laser Blaster drops (e.g. 5).")]
    [SerializeField, Min(0f)] float laserBlasterWeight = 0f;

    [Header("Context Modifiers")]
    [Tooltip("Below this ammo fraction (e.g. 0.25 = 25%), multiply ammo drop weight.")]
    [SerializeField, Range(0.05f, 0.75f)] float lowAmmoThresholdRatio = 0.25f;
    [SerializeField, Min(1f)] float lowAmmoWeightMultiplier = 2.5f;
    [SerializeField] bool redirectHealthWhenFullHp = true;

    [Header("Optional Prefab & Sprite Overrides")]
    [SerializeField] LootPickup ammoPickupPrefab;
    [SerializeField] LootPickup healthPickupPrefab;
    [SerializeField] LootPickup laserPickupPrefab;
    [SerializeField] Sprite ammoSpriteOverride;
    [SerializeField] Sprite healthSpriteOverride;
    [SerializeField] Sprite laserSpriteOverride;

    [Header("Shared Global Phase 3 SFX Registry (Auto-Wired)")]
    [SerializeField] AudioClip defaultMetalHitClip;
    [SerializeField] AudioClip defaultOrganicHitClip;
    [SerializeField] AudioClip defaultExplosionClip;
    [SerializeField] AudioClip defaultPickupClip;

    static LootPickup defaultAmmoPrefab;
    static LootPickup defaultHealthPrefab;
    static LootPickup defaultLaserPrefab;

    void Awake()
    {
        HitFeedback2D.SetDefaultClips(defaultMetalHitClip, defaultOrganicHitClip, defaultExplosionClip);
        LootPickup.SetDefaultPickupClip(defaultPickupClip);
        if (ammoPickupPrefab != null) defaultAmmoPrefab = ammoPickupPrefab;
        if (healthPickupPrefab != null) defaultHealthPrefab = healthPickupPrefab;
        if (laserPickupPrefab != null) defaultLaserPrefab = laserPickupPrefab;
    }

    public LootPickup TryDropLoot(Vector3 dropPosition, bool guaranteeItem = false)
    {
        Phase3PlayerCombat combat = FindAnyObjectByType<Phase3PlayerCombat>();
        PlayerHealth health = FindAnyObjectByType<PlayerHealth>();

        float effAmmo = ammoWeight;
        float effHealth = healthWeight;
        float effLaser = laserBlasterWeight;
        float effNothing = guaranteeItem ? 0f : nothingWeight;

        bool isLowAmmo = combat != null && combat.MaxAmmo > 0 &&
                         ((float)combat.CurrentAmmo / combat.MaxAmmo) <= lowAmmoThresholdRatio;
        if (isLowAmmo)
            effAmmo *= lowAmmoWeightMultiplier;

        bool isFullHp = health != null && health.CurrentHearts >= health.MaxHearts;
        if (isFullHp && redirectHealthWhenFullHp)
        {
            if (guaranteeItem)
                effAmmo += effHealth;
            else
                effNothing += effHealth;
            effHealth = 0f;
        }

        // Slightly boost health chance if Glorb is down to 1 heart so boss remains tense yet fair.
        if (!isFullHp && health != null && health.CurrentHearts == 1)
            effHealth *= 1.45f;

        float total = effAmmo + effHealth + effLaser + effNothing;
        if (total <= 0.0001f)
            return null;

        float roll = Random.Range(0f, total);
        if (roll < effAmmo)
            return LootPickup.Spawn(LootType.Ammo, dropPosition, ammoPickupPrefab, spriteOverride: ammoSpriteOverride);
        roll -= effAmmo;

        if (roll < effHealth)
            return LootPickup.Spawn(LootType.Health, dropPosition, healthPickupPrefab, spriteOverride: healthSpriteOverride);
        roll -= effHealth;

        if (roll < effLaser)
            return LootPickup.Spawn(LootType.LaserBlaster, dropPosition, laserPickupPrefab, spriteOverride: laserSpriteOverride);

        return null;
    }

    public static LootPickup DropDefaultAt(Vector3 position, bool guaranteeItem = false)
    {
        LootDropper existing = FindAnyObjectByType<LootDropper>();
        if (existing != null)
            return existing.TryDropLoot(position, guaranteeItem);

        // Fallback using default 40 / 25 / 35 split when no LootDropper component is attached.
        Phase3PlayerCombat combat = FindAnyObjectByType<Phase3PlayerCombat>();
        PlayerHealth health = FindAnyObjectByType<PlayerHealth>();

        float effAmmo = 40f;
        float effHealth = 25f;
        float effNothing = guaranteeItem ? 0f : 35f;

        if (combat != null && combat.MaxAmmo > 0 && ((float)combat.CurrentAmmo / combat.MaxAmmo) <= 0.25f)
            effAmmo *= 2.5f;

        if (health != null && health.CurrentHearts >= health.MaxHearts)
        {
            if (guaranteeItem)
                effAmmo += effHealth;
            else
                effNothing += effHealth;
            effHealth = 0f;
        }
        else if (health != null && health.CurrentHearts == 1)
        {
            effHealth *= 1.45f;
        }

        float total = effAmmo + effHealth + effNothing;
        float roll = Random.Range(0f, total);
        if (roll < effAmmo)
            return defaultAmmoPrefab != null ? LootPickup.Spawn(LootType.Ammo, position, defaultAmmoPrefab) : null;
        if (roll < effAmmo + effHealth)
            return defaultHealthPrefab != null ? LootPickup.Spawn(LootType.Health, position, defaultHealthPrefab) : null;
        return null;
    }
}
