using UnityEngine;
using UnityEngine.UI;

// Shows Glorb's hearts in Phase 2. PlayerHealth announces when they change.
public class HeartsHUD : MonoBehaviour
{
    [SerializeField] PlayerHealth health;
    [Tooltip("Eight heart images. Only as many as Glorb's max hearts are shown.")]
    [SerializeField] Image[] hearts;
    [SerializeField] Sprite fullHeart;
    [SerializeField] Sprite emptyHeart;

    void OnEnable()
    {
        health.OnHealthChanged += ShowHearts;
    }

    void OnDisable()
    {
        health.OnHealthChanged -= ShowHearts;
    }

    void ShowHearts(int current, int max)
    {
        for (int i = 0; i < hearts.Length; i++)
        {
            hearts[i].gameObject.SetActive(i < max);
            hearts[i].sprite = i < current ? fullHeart : emptyHeart;
        }
    }
}
