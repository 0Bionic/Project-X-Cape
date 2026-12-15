using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class RocketEscapeEnding : MonoBehaviour
{
    public static event Action OnReadyToBoard;
    public static event Action OnRocketBoarded;
    public static event Action OnEscapeCompleted;

    [Header("Ending Sprites")]
    [SerializeField] Sprite emptyRocketSprite;
    [SerializeField] Sprite detachedFaceSprite;

    [Header("Landing & Boarding")]
    [SerializeField] Vector2 safeLandingPosition = new Vector2(8.5f, 3.0f);
    [SerializeField, Min(0.3f)] float landingDuration = 1.35f;
    [SerializeField, Min(1f)] float boardInteractRadius = 4.6f;
    [SerializeField] Key boardKey = Key.E;

    [Header("Blastoff Cutscene")]
    [SerializeField, Min(0.2f)] float rumbleDuration = 0.75f;
    [SerializeField, Min(5f)] float liftoffAcceleration = 34f;
    [SerializeField, Min(10f)] float liftoffMaxSpeed = 62f;
    [SerializeField, Min(0.8f)] float liftoffWatchSeconds = 2.1f;

    [Header("Native Ending Scene Objects")]
    [SerializeField] GameObject detachedFaceObject;
    [SerializeField] GameObject boardBeaconObject;
    [SerializeField] ParticleSystem thrusterExhaust;

    Transform rocketRoot;
    Transform visualTransform;
    SpriteRenderer rocketRenderer;
    Phase1Controller player;
    Phase1CameraFollow cameraFollow;
    bool readyToBoard;
    bool boarded;

    public void BeginDefeatSequence(
        Transform bossRoot,
        Transform bossVisual,
        SpriteRenderer bossRenderer,
        Animator bossAnimator,
        Sprite emptyOverride,
        Sprite faceOverride,
        Vector2 landingPosOverride)
    {
        rocketRoot = bossRoot;
        visualTransform = bossVisual != null ? bossVisual : bossRoot;
        rocketRenderer = bossRenderer;

        if (emptyOverride != null) emptyRocketSprite = emptyOverride;
        if (faceOverride != null) detachedFaceSprite = faceOverride;
        safeLandingPosition = landingPosOverride;

        player = FindAnyObjectByType<Phase1Controller>();
        cameraFollow = FindAnyObjectByType<Phase1CameraFollow>();

        if (bossAnimator != null)
            bossAnimator.enabled = false;

        AchievementManager.Instance?.RecordElonDefeated();
        StartCoroutine(FacePopAndLandRoutine());
    }

    void Update()
    {
        if (!readyToBoard || boarded || player == null || rocketRoot == null)
            return;

        float dist = Vector2.Distance(player.transform.position, rocketRoot.position);
        bool inRange = dist <= boardInteractRadius;

        if (boardBeaconObject != null)
        {
            boardBeaconObject.transform.position = rocketRoot.position + new Vector3(0f, 5.2f, 0f);
            float s = inRange ? 1.18f : 0.92f;
            boardBeaconObject.transform.localScale = Vector3.one * s;
        }

        if (inRange && InputBindings.WasPressedThisFrame(GameAction.Interact))
        {
            StartCoroutine(BoardAndBlastOffRoutine());
        }
    }

    IEnumerator FacePopAndLandRoutine()
    {
        if (rocketRoot == null)
            yield break;

        // Stop boss physics so the rocket can land smoothly
        Rigidbody2D rb = rocketRoot.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }

        // Turn off boss hitboxes so player can walk up to the rocket
        Collider2D[] cols = rocketRoot.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < cols.Length; i++)
            cols[i].enabled = false;

        // Swap to empty rocket sprite and pop Elon face off
        if (rocketRenderer != null && emptyRocketSprite != null)
            rocketRenderer.sprite = emptyRocketSprite;

        LaunchDetachedFace(rocketRoot.position + new Vector3(0.45f, 0.35f, 0f));

        if (cameraFollow != null)
            cameraFollow.Shake(0.6f, 0.45f);

        // Move rocket smoothly to the landing spot
        Vector3 startPos = rocketRoot.position;
        Vector3 endPos = new Vector3(safeLandingPosition.x, safeLandingPosition.y, startPos.z);
        Quaternion startRot = visualTransform != null ? visualTransform.localRotation : Quaternion.identity;

        float elapsed = 0f;
        while (elapsed < landingDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / landingDuration));
            rocketRoot.position = Vector3.Lerp(startPos, endPos, t);
            if (visualTransform != null)
                visualTransform.localRotation = Quaternion.Slerp(startRot, Quaternion.identity, t);
            yield return null;
        }

        rocketRoot.position = endPos;
        if (visualTransform != null)
            visualTransform.localRotation = Quaternion.identity;

        ActivateBoardBeacon();
        readyToBoard = true;
        OnReadyToBoard?.Invoke();
    }

    void LaunchDetachedFace(Vector3 spawnPos)
    {
        if (detachedFaceObject == null)
            return;

        detachedFaceObject.transform.SetParent(null, true);
        detachedFaceObject.transform.position = spawnPos;
        detachedFaceObject.transform.localScale = visualTransform != null ? visualTransform.lossyScale : Vector3.one * 1.85f;

        SpriteRenderer sr = detachedFaceObject.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            if (detachedFaceSprite != null)
                sr.sprite = detachedFaceSprite;
            sr.sortingOrder = rocketRenderer != null ? rocketRenderer.sortingOrder + 4 : 12;
        }

        detachedFaceObject.SetActive(true);

        Rigidbody2D faceRb = detachedFaceObject.GetComponent<Rigidbody2D>();
        if (faceRb != null)
        {
            faceRb.bodyType = RigidbodyType2D.Dynamic;
            faceRb.gravityScale = 3.8f;
            faceRb.linearVelocity = new Vector2(UnityEngine.Random.Range(4.5f, 8.5f), 14.5f);
            faceRb.angularVelocity = -440f;
        }

        Destroy(detachedFaceObject, 5f);
    }

    void ActivateBoardBeacon()
    {
        if (boardBeaconObject == null)
            return;

        boardBeaconObject.transform.position = rocketRoot.position + new Vector3(0f, 5.2f, 0f);
        boardBeaconObject.transform.localScale = Vector3.one * 0.92f;
        boardBeaconObject.SetActive(true);
    }

    IEnumerator BoardAndBlastOffRoutine()
    {
        boarded = true;
        readyToBoard = false;
        OnRocketBoarded?.Invoke();

        if (boardBeaconObject != null)
            boardBeaconObject.SetActive(false);

        // Lock player controls and hop into the rocket
        if (player != null)
        {
            player.SetDeadState(true);
            Phase3PlayerCombat combat = player.GetComponent<Phase3PlayerCombat>();
            if (combat != null) combat.enabled = false;

            Vector3 pStart = player.transform.position;
            Vector3 pScale = player.transform.localScale;
            Vector3 hatchPos = rocketRoot.position + new Vector3(0f, 0.35f, 0f);

            float hopElapsed = 0f;
            const float hopDur = 0.32f;
            while (hopElapsed < hopDur)
            {
                hopElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(hopElapsed / hopDur);
                Vector3 arc = Vector3.Lerp(pStart, hatchPos, t);
                arc.y += Mathf.Sin(t * Mathf.PI) * 2.2f;
                player.transform.position = arc;
                player.transform.localScale = Vector3.Lerp(pScale, Vector3.zero, t);
                yield return null;
            }

            player.gameObject.SetActive(false);
        }

        // Flame under the rocket
        if (thrusterExhaust != null)
        {
            ParticleSystemRenderer pr = thrusterExhaust.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
                pr.sortingOrder = rocketRenderer != null ? rocketRenderer.sortingOrder - 1 : 3;
            thrusterExhaust.Play();
        }

        // Shake before takeoff
        Vector3 launchBasePos = rocketRoot.position;
        if (cameraFollow != null)
            cameraFollow.Shake(0.45f, rumbleDuration + 0.6f);

        float rumbleElapsed = 0f;
        while (rumbleElapsed < rumbleDuration)
        {
            rumbleElapsed += Time.deltaTime;
            rocketRoot.position = launchBasePos + new Vector3(
                UnityEngine.Random.Range(-0.24f, 0.24f),
                UnityEngine.Random.Range(-0.12f, 0.12f),
                0f);
            yield return null;
        }
        rocketRoot.position = launchBasePos;

        // Fly up off the screen
        float speed = 4f;
        float flyElapsed = 0f;
        while (flyElapsed < liftoffWatchSeconds)
        {
            flyElapsed += Time.deltaTime;
            speed = Mathf.MoveTowards(speed, liftoffMaxSpeed, liftoffAcceleration * Time.deltaTime);
            rocketRoot.position += Vector3.up * (speed * Time.deltaTime);

            // Follow the rocket upward with the camera
            if (cameraFollow != null && flyElapsed < liftoffWatchSeconds * 0.65f)
            {
                Vector3 camPos = cameraFollow.transform.position;
                camPos.y = Mathf.Lerp(camPos.y, rocketRoot.position.y, Time.deltaTime * 2.2f);
                cameraFollow.transform.position = camPos;
            }
            yield return null;
        }

        OnEscapeCompleted?.Invoke();
    }
}
