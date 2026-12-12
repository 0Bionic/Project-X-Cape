using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(BoxCollider2D))]
public class Phase1SpeechTrigger : MonoBehaviour
{
    [Header("Dialogue")]
    [TextArea(2, 6)]
    [SerializeField] string message = "I can jump again in midair!\nPress {jump} a second time.";
    [Tooltip("Letters per second. Set to zero to show the whole message immediately.")]
    [SerializeField, Min(0f)] float charactersPerSecond = 30f;
    [Tooltip("Seconds to keep the completed message visible.")]
    [SerializeField, Min(0f)] float displayDuration = 3f;
    [Tooltip("Play once per scene load. Reloading after death allows the hint again.")]
    [SerializeField] bool playOnce = true;
    [SerializeField] bool stopOnExit;

    [Header("Presentation")]
    [SerializeField] Vector2 headOffset = new Vector2(0f, 0.08f);
    [SerializeField] Canvas speechCanvas;
    [SerializeField] Text speechText;

    static Phase1SpeechTrigger activeSpeech;
    Phase1Controller target;
    Coroutine speechRoutine;
    bool hasPlayed;

    void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    void Awake()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
        if (speechCanvas == null || speechText == null || speechText.font == null)
        {
            Debug.LogError("Assign the speech Canvas, Text and its font.", this);
            enabled = false;
            return;
        }
        speechCanvas.gameObject.SetActive(false);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!isActiveAndEnabled || (playOnce && hasPlayed) || speechRoutine != null ||
            string.IsNullOrWhiteSpace(message))
            return;

        Phase1Controller player = other.GetComponentInParent<Phase1Controller>();
        if (player == null || !player.isActiveAndEnabled)
            return;

        if (activeSpeech != null)
            activeSpeech.CancelSpeech();

        activeSpeech = this;
        target = player;
        hasPlayed = true;
        speechText.text = string.Empty;
        speechCanvas.worldCamera = Camera.main;
        speechCanvas.gameObject.SetActive(true);
        FollowHead();
        speechRoutine = StartCoroutine(TypeMessage(ResolveBindings(message)));
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (stopOnExit && target != null &&
            other.GetComponentInParent<Phase1Controller>() == target)
            CancelSpeech();
    }

    IEnumerator TypeMessage(string line)
    {
        // Text elements keep accented letters and surrogate pairs intact.
        int[] elements = StringInfo.ParseCombiningCharacters(line);
        int visible = 0;
        float progress = 0f;

        if (charactersPerSecond <= 0f)
            speechText.text = line;
        else
        {
            while (visible < elements.Length)
            {
                progress += Time.deltaTime * charactersPerSecond;
                int count = Mathf.Min(elements.Length, Mathf.FloorToInt(progress));
                if (count != visible)
                {
                    visible = count;
                    int end = visible < elements.Length ? elements[visible] : line.Length;
                    speechText.text = line.Substring(0, end);
                }
                yield return null;
            }
        }

        yield return new WaitForSeconds(displayDuration);
        FinishSpeech();
    }

    static string ResolveBindings(string line)
    {
        return line.Replace("{jump}", InputBindings.GetBindingLabel(GameAction.Jump))
            .Replace("{dash}", InputBindings.GetBindingLabel(GameAction.Dash))
            .Replace("{interact}", InputBindings.GetBindingLabel(GameAction.Interact));
    }

    void LateUpdate()
    {
        if (target == null)
        {
            if (speechRoutine != null)
                CancelSpeech();
            return;
        }
        FollowHead();
    }

    void FollowHead()
    {
        SpriteRenderer visual = target.VisualRenderer;
        Bounds bounds = visual != null
            ? visual.bounds
            : target.GetComponent<Collider2D>().bounds;
        speechCanvas.transform.position = new Vector3(
            bounds.center.x + headOffset.x,
            bounds.max.y + headOffset.y,
            target.transform.position.z);
        speechCanvas.transform.rotation = Quaternion.identity;
    }

    void CancelSpeech()
    {
        if (speechRoutine != null)
            StopCoroutine(speechRoutine);
        FinishSpeech();
    }

    void FinishSpeech()
    {
        speechRoutine = null;
        target = null;
        if (speechCanvas != null)
            speechCanvas.gameObject.SetActive(false);
        if (activeSpeech == this)
            activeSpeech = null;
    }

    void OnDisable()
    {
        CancelSpeech();
    }

    void OnDrawGizmosSelected()
    {
        BoxCollider2D area = GetComponent<BoxCollider2D>();
        if (area == null)
            return;
        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.12f);
        Gizmos.DrawCube(area.offset, area.size);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(area.offset, area.size);
        Gizmos.matrix = previous;
    }
}

