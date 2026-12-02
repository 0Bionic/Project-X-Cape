using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(BoxCollider2D))]
public class CampfireCheckpoint : MonoBehaviour
{
    [SerializeField] Transform respawnPoint;
    [SerializeField] Key interactionKey = Key.E;
    [SerializeField] Text promptText;

    BoxCollider2D interactionArea;
    Phase1Controller player;
    Collider2D playerCollider;

    void Awake()
    {
        interactionArea = GetComponent<BoxCollider2D>();
        interactionArea.isTrigger = true;
        ShowPrompt(false);
    }

    void Start()
    {
        player = FindAnyObjectByType<Phase1Controller>();
        if (player != null)
            playerCollider = player.GetComponent<Collider2D>();
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        bool nearby = player != null && player.isActiveAndEnabled &&
            playerCollider != null && playerCollider.enabled &&
            interactionArea.enabled &&
            interactionArea.Distance(playerCollider).isOverlapped;

        if (promptText != null)
        {
            string keyName = keyboard != null
                ? keyboard[interactionKey].displayName
                : interactionKey.ToString();
            promptText.text = $"[Press {keyName} to set Respawn Point]";
        }

        ShowPrompt(nearby);
        if (nearby && keyboard != null && respawnPoint != null &&
            keyboard[interactionKey].wasPressedThisFrame)
        {
            player.SetRespawnPoint(respawnPoint.position);
        }
    }

    void OnDisable()
    {
        ShowPrompt(false);
    }

    void ShowPrompt(bool visible)
    {
        if (promptText != null && promptText.gameObject.activeSelf != visible)
            promptText.gameObject.SetActive(visible);
    }
}
