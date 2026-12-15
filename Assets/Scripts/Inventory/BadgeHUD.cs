using UnityEngine;
using UnityEngine.UI;

// Shows the N.I.C.E. badges: dark until earned, then in full colour.
// The images and texts already exist in the Canvas; this only changes their colour and words.
public class BadgeHUD : MonoBehaviour
{
    [Tooltip("The four badge images, in the order N, I, C, E.")]
    [SerializeField] Image[] badgeImages;
    [SerializeField] Color notEarnedColor = new Color(0.1f, 0.13f, 0.2f, 0.75f);
    [SerializeField] Text messageText;
    [SerializeField, Min(0f)] float messageTime = 3.5f;

    void Start()
    {
        messageText.text = "";

        if (Inventory.Instance != null)
        {
            Inventory.Instance.Changed += Refresh;
            Refresh();
        }
    }

    // The inventory outlives this scene, so stop listening when the HUD goes away.
    void OnDestroy()
    {
        if (Inventory.Instance != null)
            Inventory.Instance.Changed -= Refresh;
    }

    void Refresh()
    {
        Inventory inventory = Inventory.Instance;

        for (int i = 0; i < badgeImages.Length; i++)
            badgeImages[i].color = inventory.Has((Badge)i) ? Color.white : notEarnedColor;

        if (inventory.Message != "")
        {
            messageText.text = inventory.Message;
            CancelInvoke(nameof(HideMessage));
            Invoke(nameof(HideMessage), messageTime);
        }
    }

    // The message is only cleared after it has been on screen for its full time. If the scene
    // changes before that, the next scene's HUD shows it again.
    void HideMessage()
    {
        messageText.text = "";
        Inventory.Instance.ClearMessage();
    }
}
