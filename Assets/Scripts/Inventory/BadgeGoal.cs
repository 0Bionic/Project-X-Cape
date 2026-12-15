using UnityEngine;

// Put this on the exit of a phase. When Glorb reaches the exit, it checks the goal
// chosen in the Inspector and gives the badge if it was met.
// Missing a badge never blocks the exit.
[RequireComponent(typeof(Collider2D))]
public class BadgeGoal : MonoBehaviour
{
    enum Goal { NeverCaught, AllGuardsDefeated }

    [SerializeField] Badge badge;
    [SerializeField] Goal goal;
    [Tooltip("Glorb in this scene.")]
    [SerializeField] GameObject player;

    void OnTriggerEnter2D(Collider2D other)
    {
        bool isPlayer = other.attachedRigidbody != null && other.attachedRigidbody.gameObject == player;
        if (isPlayer && Inventory.Instance != null && GoalMet())
            Inventory.Instance.Earn(badge);
    }

    bool GoalMet()
    {
        switch (goal)
        {
            case Goal.NeverCaught:
                return !player.GetComponent<TopDownController>().WasCaught;

            default:
                foreach (OfficeGuard guard in FindObjectsByType<OfficeGuard>(FindObjectsSortMode.None))
                {
                    if (!guard.IsDead)
                        return false;
                }
                return true;
        }
    }
}
