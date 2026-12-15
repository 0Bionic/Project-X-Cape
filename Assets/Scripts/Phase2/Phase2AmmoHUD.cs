using UnityEngine;
using UnityEngine.UI;

// Shows the ammo in the bottom-left corner of Phase 2.
// Phase3PlayerCombat tells us whenever it changes, so nothing has to be checked every frame.
public class Phase2AmmoHUD : MonoBehaviour
{
    [SerializeField] Phase3PlayerCombat combat;
    [SerializeField] Text magazineText;
    [SerializeField] Text reserveText;
    [SerializeField] GameObject reloadingLabel;

    void OnEnable()
    {
        combat.OnMagAmmoChanged += ShowAmmo;
        ShowAmmo(combat.CurrentMag, combat.MagazineSize, combat.ReserveAmmo, combat.IsReloading);
    }

    void OnDisable()
    {
        combat.OnMagAmmoChanged -= ShowAmmo;
    }

    void ShowAmmo(int inMagazine, int magazineSize, int inReserve, bool isReloading)
    {
        magazineText.text = inMagazine.ToString();
        reserveText.text = "/ " + inReserve;
        reloadingLabel.SetActive(isReloading);
    }
}
