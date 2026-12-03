using UnityEngine;

// A small health bar that floats above a character's head.
//
// It is made of two coloured rectangles:
//   - a dark background that is always full width
//   - a red "fill" on top, whose width shows how much health is left
//
//   [#######-----]   <- fill is 7/12 of the full width = 7/12 health left
//
// Use it from another script:
//   HealthBar bar = HealthBar.Create(transform, 0.25f);   // make it, 0.25 units above our centre
//   bar.SetFraction(health / (float)maxHealth);           // 1 = full, 0 = empty
public class HealthBar : MonoBehaviour
{
    const float Width = 0.3f;   // in world units
    const float Height = 0.04f;

    Transform fill;

    // Makes a new health bar above 'owner'. It is a child of the owner, so it follows them around.
    public static HealthBar Create(Transform owner, float heightAboveCentre)
    {
        GameObject barObject = new GameObject("Health Bar");
        barObject.transform.position = owner.position + Vector3.up * heightAboveCentre;

        // 'true' = keep the bar's world position and size. Our officers are scaled down in the
        // scene, and without this the bar would shrink with them.
        barObject.transform.SetParent(owner, true);

        return barObject.AddComponent<HealthBar>();
    }

    void Awake()
    {
        // A 1x1 unit white square. Its pivot is on the left edge, so when we make the fill
        // narrower it shrinks towards the left (like a real health bar).
        Sprite square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4f);

        CreateRectangle("Background", square, new Color(0.1f, 0.1f, 0.1f, 0.8f), 100);
        fill = CreateRectangle("Fill", square, new Color(0.9f, 0.15f, 0.15f), 101);
    }

    // fraction: 1 = full health, 0.5 = half, 0 = empty.
    public void SetFraction(float fraction)
    {
        fraction = Mathf.Clamp01(fraction);
        fill.localScale = new Vector3(Width * fraction, Height, 1f);
    }

    Transform CreateRectangle(string objectName, Sprite sprite, Color color, int sortingOrder)
    {
        GameObject rectangle = new GameObject(objectName);
        rectangle.transform.SetParent(transform, false);

        // Start at the left end of the bar, so the whole bar is centred above the character.
        rectangle.transform.localPosition = new Vector3(-Width / 2f, 0f, 0f);
        rectangle.transform.localScale = new Vector3(Width, Height, 1f);

        SpriteRenderer spriteRenderer = rectangle.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.color = color;
        spriteRenderer.sortingOrder = sortingOrder; // in front of the characters and buildings

        return rectangle.transform;
    }
}
