using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Manages the Phase 3-2 Victory Ending Sequence once Elon Musk hits 0 HP:
/// 1. Elon's giant pixel face pops off the rocket and tumbles into the abyss.
/// 2. The empty SpaceX rocket (with glowing cyan hatch) descends upright onto a reachable spot.
/// 3. Glorb walks up and presses [E] to board the rocket.
/// 4. Glorb hops inside, thrusters roar with flame/smoke, and the rocket blasts off into space!
/// 5. Triggers OnEscapeCompleted -> Mission Complete Victory screen.
/// </summary>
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

    Transform rocketRoot;
    Transform visualTransform;
    SpriteRenderer rocketRenderer;
    Phase1Controller player;
    Phase1CameraFollow cameraFollow;
    GameObject boardPromptIndicator;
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

        StartCoroutine(FacePopAndLandRoutine());
    }

    void Update()
    {
        if (!readyToBoard || boarded || player == null || rocketRoot == null)
            return;

        float dist = Vector2.Distance(player.transform.position, rocketRoot.position);
        bool inRange = dist <= boardInteractRadius;

        if (boardPromptIndicator != null)
        {
            float bob = Mathf.Sin(Time.time * 5f) * 0.25f;
            boardPromptIndicator.transform.position = rocketRoot.position + new Vector3(0f, 5.2f + bob, 0f);
            float s = inRange ? 1.18f : 0.92f;
            boardPromptIndicator.transform.localScale = Vector3.one * s;
        }

        Keyboard kb = Keyboard.current;
        if (inRange && kb != null && kb[boardKey].wasPressedThisFrame)
        {
            StartCoroutine(BoardAndBlastOffRoutine());
        }
    }

    IEnumerator FacePopAndLandRoutine()
    {
        if (rocketRoot == null)
            yield break;

        // Freeze physics on boss body so we can smoothly glide it to a clean upright landing
        Rigidbody2D rb = rocketRoot.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }

        // Disable all boss colliders so Glorb can walk freely up to the boarding hatch
        Collider2D[] cols = rocketRoot.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < cols.Length; i++)
            cols[i].enabled = false;

        // Swap rocket to empty SpaceX hull with glowing cyan hatch & pop Elon's angry face off!
        if (rocketRenderer != null && emptyRocketSprite != null)
            rocketRenderer.sprite = emptyRocketSprite;

        SpawnDetachedFallingFace(rocketRoot.position + new Vector3(0.45f, 0.35f, 0f));

        if (cameraFollow != null)
            cameraFollow.Shake(0.6f, 0.45f);

        // Smoothly glide & upright the empty rocket onto the reachable main floor center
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

        SpawnBoardPromptBeacon();
        readyToBoard = true;
        OnReadyToBoard?.Invoke();
    }

    void SpawnDetachedFallingFace(Vector3 spawnPos)
    {
        if (detachedFaceSprite == null)
            return;

        GameObject faceObj = new GameObject("ElonDetachedFace");
        faceObj.transform.position = spawnPos;
        faceObj.transform.localScale = visualTransform != null ? visualTransform.lossyScale : Vector3.one * 1.85f;

        SpriteRenderer sr = faceObj.AddComponent<SpriteRenderer>();
        sr.sprite = detachedFaceSprite;
        sr.sortingOrder = rocketRenderer != null ? rocketRenderer.sortingOrder + 4 : 12;

        Rigidbody2D faceRb = faceObj.AddComponent<Rigidbody2D>();
        faceRb.bodyType = RigidbodyType2D.Dynamic;
        faceRb.gravityScale = 3.8f;
        faceRb.linearVelocity = new Vector2(UnityEngine.Random.Range(4.5f, 8.5f), 14.5f);
        faceRb.angularVelocity = -440f;

        Destroy(faceObj, 5f);
    }

    void SpawnBoardPromptBeacon()
    {
        boardPromptIndicator = new GameObject("RocketBoardBeacon");
        boardPromptIndicator.transform.position = rocketRoot.position + new Vector3(0f, 5.2f, 0f);

        // Glowing cyan arrow/beacon above the empty rocket
        GameObject glow = new GameObject("BeaconGlow");
        glow.transform.SetParent(boardPromptIndicator.transform, false);
        glow.transform.localScale = new Vector3(3.2f, 3.2f, 1f);
        SpriteRenderer gsr = glow.AddComponent<SpriteRenderer>();
        gsr.sprite = ElonMuskController.GetSoftGlowSprite();
        gsr.color = new Color(0.2f, 0.95f, 1f, 0.55f);
        gsr.sortingOrder = 10;

        BossTelegraphVFX.SpawnDropIndicator(rocketRoot.position + new Vector3(0f, 5.2f, 0f), 999f)
            .transform.SetParent(boardPromptIndicator.transform, true);
    }

    IEnumerator BoardAndBlastOffRoutine()
    {
        boarded = true;
        readyToBoard = false;
        OnRocketBoarded?.Invoke();

        if (boardPromptIndicator != null)
            Destroy(boardPromptIndicator);

        // Lock player controls and animate Glorb hopping into the cyan hatch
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

        // Attach fiery rocket thruster exhaust plume
        ParticleSystem exhaust = CreateThrusterExhaust(rocketRoot);
        exhaust.Play();

        // Ignition rumble on launchpad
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

        // Smooth accelerating blastoff straight into space!
        float speed = 4f;
        float flyElapsed = 0f;
        while (flyElapsed < liftoffWatchSeconds)
        {
            flyElapsed += Time.deltaTime;
            speed = Mathf.MoveTowards(speed, liftoffMaxSpeed, liftoffAcceleration * Time.deltaTime);
            rocketRoot.position += Vector3.up * (speed * Time.deltaTime);

            // Gently pan camera upward with rocket before letting it streak off into space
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

    ParticleSystem CreateThrusterExhaust(Transform parent)
    {
        GameObject go = new GameObject("RocketEscapeExhaust");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, -3.2f, 0f);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 20f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.9f);
        main.startColor = new Color(1f, 0.85f, 0.25f, 1f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 240;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 85f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 22f;
        shape.radius = 0.65f;
        shape.rotation = new Vector3(0f, 90f, 0f);

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.96f, 0.65f), 0f),
                new GradientColorKey(new Color(1f, 0.38f, 0.1f), 0.45f),
                new GradientColorKey(new Color(0.75f, 0.78f, 0.82f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = g;

        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.sortingOrder = rocketRenderer != null ? rocketRenderer.sortingOrder - 1 : 3;
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh != null) pr.material = new Material(sh);

        return ps;
    }
}
