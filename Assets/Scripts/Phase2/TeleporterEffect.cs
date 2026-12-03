using UnityEngine;

// Makes the "SpaceY-Teleport" look like a working teleporter.
// Everything is set up in code when the game starts (Awake):
//   1. The portal (this object's oval sprite) is tinted blue.
//   2. A bright "core" is added in the middle.
//   3. The child particle system is set up so sparks swirl around the edge and get pulled into the centre.
//   4. A trigger collider is added if there isn't one, so PhaseTransition knows when Glorb steps in.
// Then every frame (Update) the portal glows brighter/dimmer and the core grows/shrinks, so it looks alive.
//
// Because it is all done in code, the teleporter only looks like this in Play mode, not in the editor.
[RequireComponent(typeof(SpriteRenderer))]
public class TeleporterEffect : MonoBehaviour
{
    [SerializeField] Color portalColor = new Color(0.2f, 0.65f, 1f, 0.9f);
    [SerializeField] Color coreColor = new Color(0.85f, 0.97f, 1f, 0.95f);
    [Tooltip("How many pulses per second.")]
    [SerializeField, Min(0f)] float pulseSpeed = 1.5f;

    SpriteRenderer portal;
    Transform core;

    void Awake()
    {
        portal = GetComponent<SpriteRenderer>();
        portal.color = portalColor;

        CreateCore();
        SetUpParticles();
        AddTriggerIfMissing();
    }

    void Update()
    {
        // Mathf.Sin moves smoothly between -1 and 1 over and over, which gives a pulsing rhythm.
        float wave = Mathf.Sin(Time.time * pulseSpeed * 2f * Mathf.PI);
        float glow = (wave + 1f) / 2f; // the same rhythm, but between 0 and 1

        portal.color = Color.Lerp(portalColor, coreColor, 0.35f * glow);  // portal gets a bit brighter, then dimmer
        core.localScale = Vector3.one * (0.5f + 0.1f * wave);              // core grows and shrinks
    }

    // A smaller, brighter copy of the portal sprite, drawn on top of it.
    void CreateCore()
    {
        GameObject coreObject = new GameObject("Core");
        coreObject.transform.SetParent(transform, false);
        core = coreObject.transform;

        SpriteRenderer coreRenderer = coreObject.AddComponent<SpriteRenderer>();
        coreRenderer.sprite = portal.sprite;
        coreRenderer.color = coreColor;
        coreRenderer.sortingOrder = portal.sortingOrder + 1;
    }

    void SetUpParticles()
    {
        ParticleSystem particles = GetComponentInChildren<ParticleSystem>();
        if (particles == null)
            return;

        // Some settings can only be changed while the particle system is stopped.
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // Lay the particle object flat and centred on the portal (this is a 2D game).
        particles.transform.localPosition = Vector3.zero;
        particles.transform.localRotation = Quaternion.identity;
        particles.transform.localScale = Vector3.one;

        // Main settings: what each spark looks like and how long it lives.
        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = 0.9f;
        main.startSpeed = 0f;     // the movement comes from "velocity over lifetime" below
        main.startSize = 0.05f;
        main.startColor = new ParticleSystem.MinMaxGradient(portalColor, Color.white); // random colour between the two
        main.simulationSpace = ParticleSystemSimulationSpace.Local;      // sparks stay attached to the portal
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;          // squash the circle into the portal's oval
        main.maxParticles = 100;

        // How many sparks appear per second.
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 40f;

        // Where sparks appear: on the edge of a circle the same size as the portal sprite.
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.5f;          // the circle sprite is 1 unit wide, so its edge is 0.5 from the centre
        shape.radiusThickness = 0f;   // 0 = only on the edge, not inside
        shape.rotation = Vector3.zero;

        // How sparks move: spin around the centre (orbital) and get pulled inwards (negative radial).
        ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.orbitalZ = 2.5f;
        velocity.radial = -0.5f;

        // Fade each spark in quickly, then out slowly, so they don't pop in and out.
        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = fade;

        // Draw the sparks on top of the portal and its core.
        ParticleSystemRenderer particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.material = new Material(Shader.Find("Sprites/Default"));
        particleRenderer.sortingOrder = portal.sortingOrder + 2;

        particles.Play();
    }

    // PhaseTransition needs a trigger collider to notice Glorb walking in.
    void AddTriggerIfMissing()
    {
        Collider2D trigger = GetComponent<Collider2D>();
        if (trigger == null)
        {
            CircleCollider2D circle = gameObject.AddComponent<CircleCollider2D>();
            circle.radius = 0.35f; // a bit smaller than the sprite, so Glorb has to really step into it
            trigger = circle;
        }

        trigger.isTrigger = true; // a trigger reports touches but doesn't block movement
    }
}
