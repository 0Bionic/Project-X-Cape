using System.Collections;
using UnityEngine;

public class HitstopRunner : MonoBehaviour
{
    public static HitstopRunner Instance { get; private set; }

    Coroutine activeRoutine;
    float savedTimeScale = 1f;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    void OnDisable()
    {
        RestoreIfInterrupted();
    }

    void OnDestroy()
    {
        RestoreIfInterrupted();
        if (Instance == this)
            Instance = null;
    }

    void RestoreIfInterrupted()
    {
        if (activeRoutine != null)
        {
            if (Mathf.Approximately(Time.timeScale, 0.04f))
                Time.timeScale = savedTimeScale;

            activeRoutine = null;
        }
    }

    public void Trigger(float durationSeconds)
    {
        if (!isActiveAndEnabled || durationSeconds <= 0f || Time.timeScale <= 0.01f || Mathf.Approximately(Time.timeScale, 0.16f) || activeRoutine != null)
            return;

        activeRoutine = StartCoroutine(HitstopRoutine(durationSeconds));
    }

    IEnumerator HitstopRoutine(float durationSeconds)
    {
        savedTimeScale = Time.timeScale;
        if (savedTimeScale <= 0.01f || Mathf.Approximately(savedTimeScale, 0.16f))
        {
            activeRoutine = null;
            yield break;
        }

        Time.timeScale = 0.04f;
        yield return new WaitForSecondsRealtime(durationSeconds);

        // Only restore if Pause (0f) or Death slow-mo (0.16f) did not take over timeScale.
        if (Mathf.Approximately(Time.timeScale, 0.04f))
            Time.timeScale = savedTimeScale;

        activeRoutine = null;
    }
}
