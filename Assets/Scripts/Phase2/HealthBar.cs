using UnityEngine;

// The small health bar above an officer's head.
//
// It is the "Health Bar" child of the NiceOfficer prefab, made of two rectangles:
//   - Background: a dark rectangle that never changes
//   - Fill:       a red rectangle on top, whose width shows how much health is left
//
//   [#######-----]
//
// The Fill object sits on the left end of the bar, so making it narrower shrinks it towards the left.
public class HealthBar : MonoBehaviour
{
    [SerializeField] Transform fill;

    // fraction: 1 = full health, 0.5 = half, 0 = empty.
    public void SetFraction(float fraction)
    {
        fill.localScale = new Vector3(Mathf.Clamp01(fraction), 1f, 1f);
    }
}
