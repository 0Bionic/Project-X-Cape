using UnityEngine;

// Something Glorb collects by walking over it: the elevator keycard, ammo or a medkit.
public class OfficePickup : MonoBehaviour
{
    enum Kind { Keycard, Ammo, Medkit }

    [SerializeField] Kind kind;
    [Tooltip("Bullets or hearts given. Ignored for the keycard.")]
    [SerializeField, Min(1)] int amount = 1;
    [SerializeField] string message = "+6 AMMO";
    [SerializeField] AudioClip pickupClip;

    void OnTriggerEnter2D(Collider2D other) { TryCollect(other); }

    // Also checked while standing on it, so a medkit can be used right after being hit.
    void OnTriggerStay2D(Collider2D other) { TryCollect(other); }

    void TryCollect(Collider2D other)
    {
        OfficePlayer player = other.GetComponentInParent<OfficePlayer>();
        if (player == null || !Give(player))
            return;

        UIButtonSFX.PlayClip(pickupClip, 0.75f);
        OfficeHUD.Show(message);
        Destroy(gameObject);
    }

    // Returns false if Glorb doesn't need it, so it stays on the floor for later.
    bool Give(OfficePlayer player)
    {
        switch (kind)
        {
            case Kind.Keycard:
                player.CollectKeycard();
                return true;

            case Kind.Ammo:
                PlayerProgress progress = PlayerProgress.Instance;
                if (progress == null || progress.CurrentAmmo >= progress.MaxAmmo)
                    return false;
                progress.AddAmmo(amount);
                return true;

            default:
                return player.Health.Heal(amount);
        }
    }
}
