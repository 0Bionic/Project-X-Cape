using UnityEngine;

// Plays a sound at the moment a falling spike comes loose.
// FallingSpike switches its Rigidbody2D from Kinematic to Dynamic when it drops,
// so this script only has to watch for that change.
[RequireComponent(typeof(Rigidbody2D))]
public class FallingSpikeSound : MonoBehaviour
{
    [SerializeField] AudioClip fallClip;

    Rigidbody2D body;
    bool wasFalling;

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
    }

    void FixedUpdate()
    {
        bool isFalling = body.bodyType == RigidbodyType2D.Dynamic;

        if (isFalling && !wasFalling)
            UIButtonSFX.PlayClip(fallClip);

        wasFalling = isFalling;
    }
}
