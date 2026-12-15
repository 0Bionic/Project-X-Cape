using UnityEngine;

// A badge lying in the level. Glorb earns it by touching it.
[RequireComponent(typeof(Collider2D))]
public class BadgePickup : MonoBehaviour
{
    [SerializeField] Badge badge = Badge.E;
    [Tooltip("Glorb in this scene.")]
    [SerializeField] GameObject player;
    [SerializeField] AudioClip pickupClip;

    void Start()
    {
        // Already earned before dying and retrying, so hide it.
        if (Inventory.Instance != null && Inventory.Instance.Has(badge))
            gameObject.SetActive(false);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        bool isPlayer = other.attachedRigidbody != null && other.attachedRigidbody.gameObject == player;
        if (!isPlayer || Inventory.Instance == null)
            return;

        Inventory.Instance.Earn(badge);
        UIButtonSFX.PlayClip(pickupClip, 0.8f);
        gameObject.SetActive(false);
    }
}
