using System;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class collision_kill : MonoBehaviour
{
    [Tooltip("Mark true for pit death zones (BottomWall_Death) so Phase 3 deducts 1 heart and rescues Glorb if hearts remain.")]
    [SerializeField] bool isPitFallHazard;

    void OnCollisionEnter2D(Collision2D collision)
    {
        HitPlayer(collision.collider);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        HitPlayer(other);
    }

    void HitPlayer(Collider2D other)
    {
        Phase1Controller player = other.GetComponent<Phase1Controller>();
        if (player == null)
            player = other.GetComponentInParent<Phase1Controller>();
        if (player == null)
            return;

        bool treatAsPit = isPitFallHazard ||
                          gameObject.name.IndexOf("BottomWall", StringComparison.OrdinalIgnoreCase) >= 0;
        player.Hit(transform.position, treatAsPit);
    }
}
